namespace FacilIt.Core.Services;

/// <summary>
/// プロジェクト全体表示の拡大・縮小倍率を制御するサービス。
/// </summary>
public sealed class ZoomService : IZoomService
{
    public const double MinZoom = 0.25;
    public const double MaxZoom = 3.00;

    /// <inheritdoc />
    public double AdjustZoom(double currentZoom, double stepDelta)
    {
        var nextZoom = currentZoom + stepDelta;
        return Math.Clamp(nextZoom, MinZoom, MaxZoom);
    }
}
