using System.Text.Json;
using HaritaGhar.Domain.MasterData;
using HaritaGhar.Domain.Partners;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.VisualBasic.FileIO;

namespace HaritaGhar.Infrastructure.Persistence.Migrations.SeedData;

// Loads the starting master data as part of the AddMasterData migration. A migration runs exactly once per
// database, so whatever admins change or hide afterwards is never put back by a later deployment.
// The CSV files belong to that migration: once it is released, correct the data with a new migration
// instead of editing them, otherwise old and new databases would no longer agree.
internal static class MasterDataSeed
{
    private const int RowsPerStatement = 2_000;

    public static void Apply(MigrationBuilder migrationBuilder)
    {
        // Ids are derived from the natural key, so a state or city has the same id in every environment.
        // Rows an admin already created by hand are kept and only get the new columns filled in.
        Insert(migrationBuilder, "states", "code, name, gst_code, is_union_territory", """
            INSERT INTO locations.states (id, name, code, gst_code, is_union_territory, is_active)
            SELECT md5('state:' || v.code)::uuid, v.name, v.code, v.gst_code, v.is_union_territory::boolean, true
            FROM (VALUES {0}) AS v (code, name, gst_code, is_union_territory)
            ON CONFLICT (code) DO UPDATE SET gst_code = excluded.gst_code, is_union_territory = excluded.is_union_territory
            """);

        Insert(migrationBuilder, "districts", "lgd_code, state_code, name", """
            INSERT INTO locations.districts (id, state_id, name, lgd_code)
            SELECT md5('district:' || v.lgd_code)::uuid, state.id, v.name, v.lgd_code::integer
            FROM (VALUES {0}) AS v (lgd_code, state_code, name)
            JOIN locations.states AS state ON state.code = v.state_code
            """);

        Insert(migrationBuilder, "cities", "district_lgd_code, name, latitude, longitude", """
            INSERT INTO locations.cities (id, state_id, district_id, name, centre_latitude, centre_longitude, is_active)
            SELECT md5('city:' || v.lgd_code || ':' || v.name)::uuid, district.state_id, district.id, v.name, v.latitude::numeric, v.longitude::numeric, true
            FROM (VALUES {0}) AS v (lgd_code, name, latitude, longitude)
            JOIN locations.districts AS district ON district.lgd_code = v.lgd_code::integer
            ON CONFLICT (state_id, name) DO UPDATE SET district_id = excluded.district_id
            """);

        Insert(migrationBuilder, "postal_codes", "code, district_lgd_code, post_offices, latitude, longitude", """
            INSERT INTO locations.postal_code_areas (id, code, district_id, post_offices, centre_latitude, centre_longitude)
            SELECT md5('postal-code:' || v.code || ':' || v.lgd_code)::uuid, v.code, district.id, v.post_offices::integer, v.latitude::numeric, v.longitude::numeric
            FROM (VALUES {0}) AS v (code, lgd_code, post_offices, latitude, longitude)
            JOIN locations.districts AS district ON district.lgd_code = v.lgd_code::integer
            """);

        Insert(migrationBuilder, "tax_rules", "name, hsn_or_sac_code, rate_basis_points, treatment, applies_to", """
            INSERT INTO taxes.tax_rules (id, name, hsn_or_sac_code, rate_basis_points, treatment, applies_to, is_active, created_at_utc, updated_at_utc)
            SELECT md5('tax-rule:' || v.name)::uuid, v.name, v.hsn_or_sac_code, v.rate_basis_points::integer, v.treatment, v.applies_to, true, now(), now()
            FROM (VALUES {0}) AS v (name, hsn_or_sac_code, rate_basis_points, treatment, applies_to)
            ON CONFLICT (name) DO NOTHING
            """);

        InsertMasterItems(migrationBuilder);
        InsertKycRequirements(migrationBuilder);
    }

    private static void InsertMasterItems(MigrationBuilder migrationBuilder)
    {
        foreach (var list in Read("master_items", "list, code, name, name_hi, item_group").GroupBy(row => row[0]))
        {
            // Gaps of ten leave room to slot a new entry in between without renumbering the rest.
            var rows = list.Select((row, index) => (string[])
                [row[1], row[2], JsonSerializer.Serialize(new Dictionary<string, string> { ["hi"] = row[3] }), row[4], $"{(index + 1) * 10}"]);

            migrationBuilder.Sql($"""
                INSERT INTO masterdata.{TableOf(Enum.Parse<MasterList>(list.Key))} (id, code, name, translations, item_group, sort_order, is_active, created_at_utc, updated_at_utc)
                SELECT md5('{list.Key}:' || v.code)::uuid, v.code, v.name, v.translations::jsonb, v.item_group, v.sort_order::integer, true, now(), now()
                FROM (VALUES {ToValues(rows)}) AS v (code, name, translations, item_group, sort_order)
                """);
        }
    }

    // Starts every partner type on the four documents the code required until now.
    private static void InsertKycRequirements(MigrationBuilder migrationBuilder)
    {
        string[] types = ["PlantSeller", "Gardener", "EquipmentOwner", "FarmWorker", "LandOwner"];
        string[] documents = [nameof(DocumentType.Aadhaar), nameof(DocumentType.Pan), nameof(DocumentType.BankAccount), nameof(DocumentType.Selfie)];
        var rows = types.SelectMany(type => documents.Select(document => (string[])[type, document]));

        migrationBuilder.Sql($"""
            INSERT INTO partners.kyc_requirements (id, capability, document_type)
            SELECT md5('kyc:' || v.capability || ':' || v.document_type)::uuid, v.capability, v.document_type
            FROM (VALUES {ToValues(rows)}) AS v (capability, document_type)
            """);
    }

    private static string TableOf(MasterList list) => list switch
    {
        MasterList.PlantCategories => "plant_categories",
        MasterList.Units => "units",
        MasterList.EquipmentTypes => "equipment_types",
        MasterList.WorkerSkills => "worker_skills",
        MasterList.CareServices => "care_services",
        MasterList.LandTypes => "land_types",
        MasterList.SoilTypes => "soil_types",
        MasterList.Crops => "crops",
        MasterList.Reasons => "reasons",
        _ => throw new ArgumentOutOfRangeException(nameof(list), list, "Unknown master list.")
    };

    private static void Insert(MigrationBuilder migrationBuilder, string file, string columns, string statement)
    {
        foreach (var rows in Read(file, columns).Chunk(RowsPerStatement))
        {
            migrationBuilder.Sql(statement.Replace("{0}", ToValues(rows)));
        }
    }

    private static List<string[]> Read(string file, string expectedColumns)
    {
        using var stream = typeof(MasterDataSeed).Assembly.GetManifestResourceStream(typeof(MasterDataSeed), $"{file}.csv")
            ?? throw new InvalidOperationException($"Seed file {file}.csv is not embedded in the assembly.");
        using var parser = new TextFieldParser(stream) { Delimiters = [","], HasFieldsEnclosedInQuotes = true };

        var header = string.Join(", ", parser.ReadFields() ?? []);
        if (header != expectedColumns)
        {
            throw new InvalidOperationException($"Seed file {file}.csv has columns \"{header}\" instead of \"{expectedColumns}\".");
        }

        List<string[]> rows = [];
        while (parser.ReadFields() is { } row)
        {
            rows.Add(row);
        }

        return rows;
    }

    // Everything is sent as text and cast by the statement, which spares each column its own formatting.
    private static string ToValues(IEnumerable<string[]> rows) =>
        string.Join(",\n", rows.Select(row => $"({string.Join(", ", row.Select(ToLiteral))})"));

    private static string ToLiteral(string value) => value.Length == 0 ? "NULL" : $"'{value.Replace("'", "''")}'";
}
