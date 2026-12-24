namespace FacilIt.Core.Models;

/// <summary>
/// プロジェクトのレンダリング属性およびその時点の表示状態。
/// コアデータとは分離して管理され、欠損時は安全なデフォルト値へフォールバックできる。
/// </summary>
public sealed class RenderingState
{
    public double ZoomScale { get; set; } = 1.0;
    public double GridSize { get; set; } = 20.0;
    public bool DefaultSnapToGrid { get; set; } = true;
    public int? GlobalMaxVisibleDepth { get; set; }
    public Dictionary<string, int> TreeExpandLevels { get; set; } = new();
    public Dictionary<string, NodeRenderStyle> NodeStyles { get; set; } = new();
}

/// <summary>
/// ノード単位の配置座標・微調整状態・着色属性。
/// </summary>
public sealed class NodeRenderStyle
{
    public double X { get; set; }
    public double Y { get; set; }
    public bool IsGridSnapped { get; set; } = true;
    public string? ForegroundColorHex { get; set; }
    public string? BackgroundColorHex { get; set; }
}
