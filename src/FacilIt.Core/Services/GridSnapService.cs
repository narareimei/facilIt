namespace FacilIt.Core.Services;

/// <summary>
/// グリッド吸着および微調整配置の座標計算を行うサービス。
/// </summary>
public sealed class GridSnapService : IGridSnapService
{
    /// <inheritdoc />
    public (double X, double Y) ResolvePosition(double rawX, double rawY, double gridSize, bool snapToGrid)
    {
        if (gridSize <= 0 || double.IsNaN(gridSize) || double.IsInfinity(gridSize))
        {
            throw new ArgumentOutOfRangeException(nameof(gridSize), "Grid size must be a positive finite number.");
        }

        if (!snapToGrid)
        {
            return (rawX, rawY);
        }

        var snappedX = Math.Round(rawX / gridSize) * gridSize;
        var snappedY = Math.Round(rawY / gridSize) * gridSize;

        return (snappedX == 0 ? 0.0 : snappedX, snappedY == 0 ? 0.0 : snappedY);
    }
}
