using System.Text.Json;
using HaritaGhar.Domain.MasterData;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace HaritaGhar.Infrastructure.Persistence.Configurations;

internal abstract class MasterItemConfiguration<TItem>(string table) : IEntityTypeConfiguration<TItem>
    where TItem : MasterItem
{
    private static readonly ValueConverter<IReadOnlyDictionary<string, string>, string> TranslationsConverter = new(
        names => JsonSerializer.Serialize(names, JsonSerializerOptions.Default),
        json => JsonSerializer.Deserialize<Dictionary<string, string>>(json, JsonSerializerOptions.Default)!);

    // The dictionary is always replaced as a whole, so comparing by content is enough to spot a change.
    private static readonly ValueComparer<IReadOnlyDictionary<string, string>> TranslationsComparer = new(
        (left, right) => left!.Count == right!.Count && !left.Except(right).Any(),
        names => names.Aggregate(0, (hash, entry) => hash ^ HashCode.Combine(entry.Key, entry.Value)),
        names => names);

    public void Configure(EntityTypeBuilder<TItem> builder)
    {
        builder.ToTable(table, Schemas.MasterData);
        builder.HasKey(item => item.Id);

        // A key rather than a unique index, so other tables can reference an entry by its readable code.
        builder.HasAlternateKey(item => item.Code);

        builder.Property(item => item.Code).HasMaxLength(MasterItem.CodeMaxLength);
        builder.Property(item => item.Name).HasMaxLength(MasterItem.NameMaxLength).IsRequired();
        builder.Property(item => item.Translations).HasColumnType("jsonb").HasConversion(TranslationsConverter, TranslationsComparer).IsRequired();
        builder.Property(item => item.Group).HasColumnName("item_group").HasMaxLength(MasterItem.GroupMaxLength);
        builder.Property(item => item.ImageUrl).HasMaxLength(MasterItem.ImageUrlMaxLength);
        builder.Property<uint>("xmin").IsRowVersion();
    }
}

internal sealed class PlantCategoryConfiguration() : MasterItemConfiguration<PlantCategory>("plant_categories");

internal sealed class UnitConfiguration() : MasterItemConfiguration<Unit>("units");

internal sealed class EquipmentTypeConfiguration() : MasterItemConfiguration<EquipmentType>("equipment_types");

internal sealed class WorkerSkillConfiguration() : MasterItemConfiguration<WorkerSkill>("worker_skills");

internal sealed class CareServiceConfiguration() : MasterItemConfiguration<CareService>("care_services");

internal sealed class LandTypeConfiguration() : MasterItemConfiguration<LandType>("land_types");

internal sealed class SoilTypeConfiguration() : MasterItemConfiguration<SoilType>("soil_types");

internal sealed class CropConfiguration() : MasterItemConfiguration<Crop>("crops");

internal sealed class ReasonConfiguration() : MasterItemConfiguration<Reason>("reasons");
