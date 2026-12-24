using FacilIt.Core.Services;

namespace FacilIt.Core.Tests;

public class ZoomServiceTests
{
    private readonly IZoomService _sut = new ZoomService();

    [Theory]
    [InlineData(1.0, 0.25, 1.25)]
    [InlineData(1.0, -0.25, 0.75)]
    [InlineData(1.5, 0.0, 1.5)]
    [InlineData(0.25, -0.1, 0.25)] // Clamped at lower bound 0.25
    [InlineData(0.3, -0.5, 0.25)]  // Clamped at lower bound 0.25
    [InlineData(3.0, 0.1, 3.0)]    // Clamped at upper bound 3.00
    [InlineData(2.9, 0.5, 3.0)]    // Clamped at upper bound 3.00
    public void AdjustZoom_AdjustsAndClampsToValidRange(
        double currentZoom,
        double stepDelta,
        double expectedZoom)
    {
        var result = _sut.AdjustZoom(currentZoom, stepDelta);

        Assert.Equal(expectedZoom, result, precision: 6);
    }
}
