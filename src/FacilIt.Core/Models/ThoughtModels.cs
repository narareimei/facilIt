namespace FacilIt.Core.Models;

/// <summary>
/// 1画面単位の思考プロジェクト全体を表すルートドキュメント。
/// コアデータ（Data）と表示状態・見た目属性（Rendering）を明確に分離して保持する。
/// </summary>
public sealed class ProjectDocument
{
    public int SchemaVersion { get; set; } = 1;
    public ThoughtData Data { get; set; } = new();
    public RenderingState Rendering { get; set; } = new();
}

/// <summary>
/// プラットフォーム非依存のコアデータ（言葉・階層構造・横断関係）。
/// </summary>
public sealed class ThoughtData
{
    public List<ThoughtTree> Trees { get; set; } = new();
    public List<NodeRelation> Relations { get; set; } = new();
}

/// <summary>
/// 単一のルートノードを起点とする思考ツリー。
/// </summary>
public sealed class ThoughtTree
{
    public string TreeId { get; set; } = string.Empty;
    public ThoughtNode Root { get; set; } = new();
}

/// <summary>
/// ツリー内の1つの思考（言葉）ノード。
/// </summary>
public sealed class ThoughtNode
{
    public string NodeId { get; set; } = string.Empty;
    public string Text { get; set; } = string.Empty;
    public List<ThoughtNode> Children { get; set; } = new();
}

/// <summary>
/// 異なるまたは同一ツリー内のノード同士を結ぶ横断的関連。
/// </summary>
public sealed class NodeRelation
{
    public string RelationId { get; set; } = string.Empty;
    public string SourceNodeId { get; set; } = string.Empty;
    public string TargetNodeId { get; set; } = string.Empty;
}
