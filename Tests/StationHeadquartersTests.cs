using SpaceFrontier.Stations;
using Xunit;

namespace SpaceFrontier.Tests;

public sealed class StationHeadquartersTests
{
    [Fact]
    public void HqDimensions_MatchRequestedSpecs()
    {
        Assert.Equal(8064.5f, StationHeadquarters.TotalLength);
        Assert.Equal(840f, StationHeadquarters.MainCylinderDiameter);
        Assert.Equal(420f, StationHeadquarters.MainCylinderRadius);
        Assert.Equal(1600f, StationHeadquarters.RadiatorOuterDiameter);
        Assert.Equal(800f, StationHeadquarters.RadiatorTipRadius);
        Assert.Equal(380f, StationHeadquarters.RadiatorExtension);
    }

    [Fact]
    public void HqSectionRatios_SumToTotalLength()
    {
        Assert.Equal(8064.5f * 0.20f, StationHeadquarters.FrontSectionLength, 3);
        Assert.Equal(8064.5f * 0.55f, StationHeadquarters.RotatingLength, 3);
        Assert.Equal(8064.5f * 0.25f, StationHeadquarters.RearSectionLength, 3);
        Assert.Equal(StationHeadquarters.TotalLength,
            StationHeadquarters.FrontSectionLength + StationHeadquarters.RotatingLength +
            StationHeadquarters.RearSectionLength, 3);
    }

    [Fact]
    public void GravityModules_RotateInsideMainCylinder()
    {
        Assert.True(StationHeadquarters.GravityModuleRingRadius < StationHeadquarters.MainCylinderRadius);
        Assert.True(StationHeadquarters.GravityModuleRingRadius > 0f);
        Assert.True(StationHeadquarters.RotatingLength > 4000f);
    }

    [Fact]
    public void DockingApproach_LiesInFrontOfStation()
    {
        // Station extends along -Z from docking tip at origin -> approach point must be +Z.
        Assert.True(StationState.DockingApproachPoint.Z > 0f);
        Assert.Equal(0f, StationState.DockingApproachPoint.X);
    }
}
