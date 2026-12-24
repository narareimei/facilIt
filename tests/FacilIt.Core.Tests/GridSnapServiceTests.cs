using FacilIt.Core.Services;

namespace FacilIt.Core.Tests;

public class GridSnapServiceTests
{
    private readonly IGridSnapService _sut = new GridSnapService();

    [Theory]
    [InlineData(40.0, 60.0, 20.0, 40.0, 60.0)]
    [InlineData(28.0, 32.0, 20.0, 20.0, 40.0)]
    [InlineData(9.9, 10.1, 20.0, 0.0, 20.0)]
    [InlineData(10.0, 30.0, 20.0, 0.0, 40.0)] // Math.Round midpoint to even: 0.5 -> 0, 1.5 -> 2
    [InlineData(-28.0, -32.0, 20.0, -20.0, -40.0)]
    [InlineData(0.0, 0.0, 20.0, 0.0, 0.0)]
    public void ResolvePosition_SnapEnabled_RoundsToNearestGridMultiple(
        double rawX,
        double rawY,
        double gridSize,
        double expectedX,
        double expectedY)
    {
        var (x, y) = _sut.ResolvePosition(rawX, rawY, gridSize, snapToGrid: true);

        Assert.Equal(expectedX, x);
        Assert.Equal(expectedY, y);
    }

    [Theory]
    [InlineData(23.45, 67.89, 20.0)]
    [InlineData(-13.7, 0.5, 15.0)]
    public void ResolvePosition_SnapDisabled_ReturnsRawCoordinatesUnchanged(
        double rawX,
        double rawY,
        double gridSize)
    {
        var (x, y) = _sut.ResolvePosition(rawX, rawY, gridSize, snapToGrid: false);

        Assert.Equal(rawX, x);
        Assert.Equal(rawY, y);
    }

    [Theory]
    [InlineData(0.0)]
    [InlineData(-1.0)]
    [InlineData(-20.0)]
    public void ResolvePosition_NonPositiveGridSize_ThrowsArgumentOutOfRangeException(double invalidGridSize)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            _sut.ResolvePosition(10.0, 10.0, invalidGridSize, snapToGrid: true));
    }
}
