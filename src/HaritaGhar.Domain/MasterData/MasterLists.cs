namespace HaritaGhar.Domain.MasterData;

public enum MasterList
{
    PlantCategories = 1,
    Units = 2,
    EquipmentTypes = 3,
    WorkerSkills = 4,
    CareServices = 5,
    LandTypes = 6,
    SoilTypes = 7,
    Crops = 8,
    Reasons = 9
}

public sealed class PlantCategory : MasterItem
{
    protected override IReadOnlyList<string> AllowedGroups => [];
}

// How something is counted or charged for: per piece, per hour, per acre.
public sealed class Unit : MasterItem
{
    protected override IReadOnlyList<string> AllowedGroups => ["Count", "Weight", "Volume", "Time", "Area", "Length"];
}

public sealed class EquipmentType : MasterItem
{
    protected override IReadOnlyList<string> AllowedGroups =>
        ["LandPreparation", "Sowing", "CropCare", "Irrigation", "Harvesting", "Garden", "Transport"];
}

public sealed class WorkerSkill : MasterItem
{
    protected override IReadOnlyList<string> AllowedGroups => ["Farm", "Garden", "Machine"];
}

// What a gardener does on a visit under a maintenance contract.
public sealed class CareService : MasterItem
{
    protected override IReadOnlyList<string> AllowedGroups => [];
}

public sealed class LandType : MasterItem
{
    protected override IReadOnlyList<string> AllowedGroups => [];
}

public sealed class SoilType : MasterItem
{
    protected override IReadOnlyList<string> AllowedGroups => [];
}

// Grouped by growing season. Kharif is sown with the monsoon, Rabi in winter and Zaid in between.
public sealed class Crop : MasterItem
{
    protected override IReadOnlyList<string> AllowedGroups => ["Kharif", "Rabi", "Zaid", "YearRound", "Perennial"];
}

public sealed class Reason : MasterItem
{
    protected override IReadOnlyList<string> AllowedGroups => ["CancelOrder", "RejectDocument", "RefundOrder", "SuspendPartner"];
}
