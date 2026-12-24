using FacilIt.Core.Models;

namespace FacilIt.Core.Services;

/// <summary>
/// [重要領域] 複数ツリー・階層構造・クロスツリー関連付けの整合性を管理するサービス契約。
/// </summary>
public interface ITreeService
{
    ThoughtTree CreateTree(ProjectDocument doc, string rootText, double x, double y);
    ThoughtNode AddChildNode(ProjectDocument doc, string parentNodeId, string text);
    void UpdateNodeText(ProjectDocument doc, string nodeId, string newText);
    void DeleteNode(ProjectDocument doc, string nodeId);
    NodeRelation AddRelation(ProjectDocument doc, string sourceNodeId, string targetNodeId);
    void RemoveRelation(ProjectDocument doc, string relationId);
}

/// <summary>
/// [通常領域 / リファレンス] グリッド吸着および微調整配置の座標計算契約。
/// </summary>
public interface IGridSnapService
{
    (double X, double Y) ResolvePosition(double rawX, double rawY, double gridSize, bool snapToGrid);
}

/// <summary>
/// [通常領域] プロジェクト全体およびツリー単位の展開・折りたたみレベル制御契約。
/// </summary>
public interface IFoldLevelService
{
    int AdjustTreeExpandLevel(ThoughtTree tree, int currentLevel, int scrollDelta);
    IReadOnlyDictionary<string, int> AdjustGlobalExpandLevel(ProjectDocument doc, int scrollDelta);
}

/// <summary>
/// [通常領域] プロジェクト全体表示の拡大・縮小倍率制御契約。
/// </summary>
public interface IZoomService
{
    double AdjustZoom(double currentZoom, double stepDelta);
}

/// <summary>
/// [通常領域] ノード前景色・背景色の検証およびフォールバック契約。
/// </summary>
public interface IColorValidationService
{
    string? NormalizeOrFallback(string? colorHex);
}
