using SpaceFrontier.Stations;
using Xunit;

namespace SpaceFrontier.Tests;

public sealed class StationModuleInfoTests
{
    [Fact]
    public void EveryModuleType_HasUnlockDescriptionAndDetails()
    {
        foreach (ModuleType type in Enum.GetValues<ModuleType>())
        {
            string unlock = StationModuleInfo.Unlocks(type);
            Assert.False(string.IsNullOrWhiteSpace(unlock), $"{type} braucht eine Freischaltungs-Beschreibung");
            string details = StationModuleInfo.Details(type);
            Assert.Contains(unlock, details);
            Assert.Contains(StationModules.Catalog[type].DisplayName, details);
        }
    }
}
