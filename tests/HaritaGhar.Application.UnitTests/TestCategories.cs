using HaritaGhar.Domain.MasterData;

namespace HaritaGhar.Application.UnitTests;

internal static class TestCategories
{
    public static PlantCategory Create(string code) => (PlantCategory)MasterItem.Create(
        MasterList.PlantCategories, code, new MasterItemDetails(code, new Dictionary<string, string>(), null, null, 0), DateTime.UtcNow).Value;
}
