using HaritaGhar.Domain.MasterData;
using HaritaGhar.Domain.Partners;
using HaritaGhar.Domain.Taxes;
using HaritaGhar.Infrastructure.Persistence.Migrations.SeedData;
using Microsoft.VisualBasic.FileIO;

namespace HaritaGhar.Infrastructure.Tests;

// The seed goes in as plain SQL and so skips the domain rules. These tests hold it to them, without
// needing a database.
public sealed class MasterDataSeedTests
{
    [Fact]
    public void Every_district_has_a_known_state_and_at_least_one_city()
    {
        var states = Read("states").Select(row => row[0]).ToHashSet();
        var districts = Read("districts");
        var cityDistricts = Read("cities").Select(row => row[0]).ToHashSet();

        states.Count.ShouldBe(36);
        districts.ShouldAllBe(row => states.Contains(row[1]));
        districts.Where(row => !cityDistricts.Contains(row[0])).ShouldBeEmpty();
    }

    [Fact]
    public void Every_city_and_postal_code_points_at_a_known_district()
    {
        var districts = Read("districts").Select(row => row[0]).ToHashSet();

        Read("cities").Where(row => !districts.Contains(row[0])).ShouldBeEmpty();
        Read("postal_codes").Where(row => !districts.Contains(row[1])).ShouldBeEmpty();
    }

    [Theory]
    [InlineData("411001", "490")]
    [InlineData("799001", "272")]
    [InlineData("673310", "599")]
    public void Well_known_postal_codes_are_in_the_right_district(string code, string lgdCode) =>
        Read("postal_codes").First(row => row[0] == code)[1].ShouldBe(lgdCode);

    [Fact]
    public void Master_items_follow_the_domain_rules()
    {
        foreach (var row in Read("master_items"))
        {
            var details = new MasterItemDetails(row[2], new Dictionary<string, string> { ["hi"] = row[3] }, row[4], null, 0);

            MasterItem.Create(Enum.Parse<MasterList>(row[0]), row[1], details, DateTime.UtcNow).IsSuccess.ShouldBeTrue(string.Join(",", row));
            row[3].ShouldNotBeNullOrWhiteSpace();
        }
    }

    [Fact]
    public void Tax_rules_follow_the_domain_rules()
    {
        foreach (var row in Read("tax_rules"))
        {
            TaxRule.Create(row[0], row[1], int.Parse(row[2]), Enum.Parse<TaxTreatment>(row[3]), Enum.Parse<TaxAppliesTo>(row[4]), DateTime.UtcNow)
                .IsSuccess.ShouldBeTrue(row[0]);
        }
    }

    [Fact]
    public void Partner_types_match_the_ones_the_seed_writes() =>
        KycPolicy.PartnerTypes.Select(type => type.ToString())
            .ShouldBe(["PlantSeller", "Gardener", "EquipmentOwner", "FarmWorker", "LandOwner"]);

    private static List<string[]> Read(string file)
    {
        using var stream = typeof(MasterDataSeed).Assembly.GetManifestResourceStream(typeof(MasterDataSeed), $"{file}.csv")!;
        using var parser = new TextFieldParser(stream) { Delimiters = [","], HasFieldsEnclosedInQuotes = true };
        parser.ReadFields();

        List<string[]> rows = [];
        while (parser.ReadFields() is { } row)
        {
            rows.Add(row);
        }

        return rows;
    }
}
