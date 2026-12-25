using System.Collections.ObjectModel;
using System.ComponentModel;
using System.IO;
using System.Runtime.CompilerServices;
using System.Text.Json;
using FacilIt.Core.Models;
using FacilIt.Core.Ports;
using FacilIt.Core.Services;
using FacilIt.Infrastructure.Persistence;

namespace FacilIt.App.ViewModels;

/// <summary>
/// メイン画面の状態管理とドメイン操作・永続化を仲介する ViewModel。
/// </summary>
public sealed class MainViewModel : INotifyPropertyChanged
{
    private const double NodeWidth = 160.0;
    private const double NodeHeight = 36.0;
    private const int MaxUndoSteps = 50;

    private readonly ITreeService _treeService;
    private readonly IGridSnapService _gridSnapService;
    private readonly IFoldLevelService _foldLevelService;
    private readonly IZoomService _zoomService;
    private readonly IColorValidationService _colorValidationService;
    private readonly IProjectStorage _projectStorage;

    private readonly List<UndoSnapshot> _undoStack = [];
    private readonly List<UndoSnapshot> _redoStack = [];

    private ProjectDocument _document = new();
    private string? _currentFilePath;
    private bool _isDirty;
    private NodeViewModel? _selectedNode;
    private string? _relationSourceNodeId;
    private bool _isRelationMode;
    private bool _showGrid = true;
    private string _statusMessage = "ダブルクリック: 新規ツリー / Enter: 同階層追加 / Shift+Enter: 子ノード追加 / Tab・矢印: 移動 / F2: 編集";

    public MainViewModel()
        : this(
            new TreeService(),
            new GridSnapService(),
            new FoldLevelService(),
            new ZoomService(),
            new ColorValidationService(),
            new JsonProjectStorage())
    {
    }

    public MainViewModel(
        ITreeService treeService,
        IGridSnapService gridSnapService,
        IFoldLevelService foldLevelService,
        IZoomService zoomService,
        IColorValidationService colorValidationService,
        IProjectStorage projectStorage)
    {
        _treeService = treeService;
        _gridSnapService = gridSnapService;
        _foldLevelService = foldLevelService;
        _zoomService = zoomService;
        _colorValidationService = colorValidationService;
        _projectStorage = projectStorage;
    }

    public ObservableCollection<NodeViewModel> Nodes { get; } = [];
    public ObservableCollection<EdgeViewModel> Edges { get; } = [];

    public string WindowTitle
    {
        get
        {
            var fileName = string.IsNullOrEmpty(_currentFilePath)
                ? "無題のプロジェクト"
                : Path.GetFileName(_currentFilePath);
            var dirtyMark = _isDirty ? " *" : string.Empty;
            return $"FacilIt - {fileName}{dirtyMark}";
        }
    }

    public string? CurrentFilePath
    {
        get => _currentFilePath;
        private set
        {
            if (SetField(ref _currentFilePath, value))
            {
                OnPropertyChanged(nameof(WindowTitle));
            }
        }
    }

    public bool IsDirty
    {
        get => _isDirty;
        private set
        {
            if (SetField(ref _isDirty, value))
            {
                OnPropertyChanged(nameof(WindowTitle));
            }
        }
    }

    public double ZoomScale
    {
        get => _document.Rendering.ZoomScale;
        private set
        {
            if (Math.Abs(_document.Rendering.ZoomScale - value) < 1e-9)
            {
                return;
            }

            _document.Rendering.ZoomScale = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(ZoomPercentageText));
        }
    }

    public string ZoomPercentageText => $"{Math.Round(ZoomScale * 100)}%";

    public bool SnapToGrid
    {
        get => _document.Rendering.DefaultSnapToGrid;
        set
        {
            if (_document.Rendering.DefaultSnapToGrid == value)
            {
                return;
            }

            _document.Rendering.DefaultSnapToGrid = value;
            OnPropertyChanged();
            MarkDirty();
            StatusMessage = value ? "グリッド吸着: ON" : "グリッド吸着: OFF（微調整モード）";
        }
    }

    public double GridSize => _document.Rendering.GridSize;

    public bool ShowGrid
    {
        get => _showGrid;
        set
        {
            if (SetField(ref _showGrid, value))
            {
                StatusMessage = value ? "グリッド線: 表示" : "グリッド線: 非表示";
            }
        }
    }

    public NodeViewModel? SelectedNode
    {
        get => _selectedNode;
        set
        {
            if (_selectedNode == value)
            {
                return;
            }

            if (_selectedNode is not null)
            {
                _selectedNode.IsSelected = false;
            }

            _selectedNode = value;

            if (_selectedNode is not null)
            {
                _selectedNode.IsSelected = true;
            }

            OnPropertyChanged();
        }
    }

    public bool IsRelationMode
    {
        get => _isRelationMode;
        private set => SetField(ref _isRelationMode, value);
    }

    public bool CanUndo => _undoStack.Count > 0;
    public bool CanRedo => _redoStack.Count > 0;

    public string StatusMessage
    {
        get => _statusMessage;
        set => SetField(ref _statusMessage, value);
    }

    public NodeViewModel CreateTreeAt(double rawX, double rawY, string initialText = "新しい思考", bool startEditing = true)
    {
        PushUndoSnapshot();
        var (x, y) = _gridSnapService.ResolvePosition(rawX, rawY, _document.Rendering.GridSize, SnapToGrid);
        var tree = _treeService.CreateTree(_document, initialText, x, y);
        _document.Rendering.TreeExpandLevels[tree.TreeId] = 0;

        MarkDirty();
        RebuildVisualCollections(selectNodeId: tree.Root.NodeId, startEditing: startEditing);
        StatusMessage = "新規ツリーを作成しました（Enterで確定、Shift+Enterで子ノード追加）。";
        return Nodes.First(n => n.NodeId == tree.Root.NodeId);
    }

    public NodeViewModel? AddChildToSelected(string initialText = "子アイデア", bool startEditing = true)
    {
        if (SelectedNode is null)
        {
            return null;
        }

        PushUndoSnapshot();
        var parentId = SelectedNode.NodeId;
        var treeId = SelectedNode.TreeId;
        var nextDepth = SelectedNode.Depth + 1;

        var child = _treeService.AddChildNode(_document, parentId, initialText);

        if (_document.Rendering.NodeStyles.TryGetValue(child.NodeId, out var style))
        {
            var (sx, sy) = _gridSnapService.ResolvePosition(style.X, style.Y, _document.Rendering.GridSize, SnapToGrid);
            style.X = sx;
            style.Y = sy;
            style.IsGridSnapped = SnapToGrid;
        }

        var currentLevel = _document.Rendering.TreeExpandLevels.TryGetValue(treeId, out var lvl) ? lvl : 0;
        if (currentLevel < nextDepth)
        {
            _document.Rendering.TreeExpandLevels[treeId] = nextDepth;
        }

        MarkDirty();
        RebuildVisualCollections(selectNodeId: child.NodeId, startEditing: startEditing);
        StatusMessage = "子ノードを追加しました。";
        return Nodes.FirstOrDefault(n => n.NodeId == child.NodeId);
    }

    public NodeViewModel? AddSiblingOrCreateTreeAtSelected(string initialText = "次の思考", bool startEditing = true)
    {
        if (SelectedNode is null)
        {
            return CreateTreeAt(100.0, 100.0, initialText, startEditing);
        }

        if (!string.IsNullOrEmpty(SelectedNode.ParentNodeId))
        {
            PushUndoSnapshot();
            var parentId = SelectedNode.ParentNodeId;
            var treeId = SelectedNode.TreeId;
            var depth = SelectedNode.Depth;
            var sibling = _treeService.AddChildNode(_document, parentId, initialText);

            if (_document.Rendering.NodeStyles.TryGetValue(sibling.NodeId, out var style))
            {
                var (sx, sy) = _gridSnapService.ResolvePosition(style.X, style.Y, _document.Rendering.GridSize, SnapToGrid);
                style.X = sx;
                style.Y = sy;
                style.IsGridSnapped = SnapToGrid;
            }

            var currentLevel = _document.Rendering.TreeExpandLevels.TryGetValue(treeId, out var lvl) ? lvl : 0;
            if (currentLevel < depth)
            {
                _document.Rendering.TreeExpandLevels[treeId] = depth;
            }

            MarkDirty();
            RebuildVisualCollections(selectNodeId: sibling.NodeId, startEditing: startEditing);
            StatusMessage = "同階層ノードを追加しました。";
            return Nodes.FirstOrDefault(n => n.NodeId == sibling.NodeId);
        }

        return CreateTreeAt(SelectedNode.X, SelectedNode.Y + 80.0, initialText, startEditing);
    }

    public void MoveSelectionLinear(int step)
    {
        if (Nodes.Count == 0)
        {
            return;
        }

        if (SelectedNode is null)
        {
            SelectedNode = step >= 0 ? Nodes[0] : Nodes[^1];
            return;
        }

        var currentIndex = Nodes.IndexOf(SelectedNode);
        if (currentIndex < 0)
        {
            SelectedNode = Nodes[0];
            return;
        }

        var nextIndex = (currentIndex + step) % Nodes.Count;
        if (nextIndex < 0)
        {
            nextIndex += Nodes.Count;
        }

        SelectedNode = Nodes[nextIndex];
        StatusMessage = $"選択中: {SelectedNode.Text}";
    }

    public void MoveSelectionByDirection(string direction)
    {
        if (Nodes.Count == 0)
        {
            return;
        }

        if (SelectedNode is null)
        {
            SelectedNode = Nodes[0];
            return;
        }

        switch (direction)
        {
            case "Left":
                if (!string.IsNullOrEmpty(SelectedNode.ParentNodeId))
                {
                    var parent = Nodes.FirstOrDefault(n => n.NodeId == SelectedNode.ParentNodeId);
                    if (parent is not null)
                    {
                        SelectedNode = parent;
                    }
                }
                else
                {
                    MoveSelectionLinear(-1);
                }
                break;

            case "Right":
                var firstChild = Nodes.FirstOrDefault(n => n.ParentNodeId == SelectedNode.NodeId);
                if (firstChild is not null)
                {
                    SelectedNode = firstChild;
                }
                else
                {
                    var selectedId = SelectedNode.NodeId;
                    var treeId = SelectedNode.TreeId;
                    var targetDepth = SelectedNode.Depth + 1;
                    var currentLevel = _document.Rendering.TreeExpandLevels.TryGetValue(treeId, out var lvl) ? lvl : 0;
                    if (currentLevel < targetDepth)
                    {
                        _document.Rendering.TreeExpandLevels[treeId] = targetDepth;
                        RebuildVisualCollections(selectNodeId: selectedId);
                        var revealedChild = Nodes.FirstOrDefault(n => n.ParentNodeId == selectedId);
                        if (revealedChild is not null)
                        {
                            SelectedNode = revealedChild;
                        }
                    }
                }
                break;

            case "Up":
            case "Down":
                var step = direction == "Down" ? 1 : -1;
                var siblings = Nodes.Where(n => n.ParentNodeId == SelectedNode.ParentNodeId).ToList();
                var siblingIdx = siblings.IndexOf(SelectedNode);
                if (siblingIdx >= 0 && siblingIdx + step >= 0 && siblingIdx + step < siblings.Count)
                {
                    SelectedNode = siblings[siblingIdx + step];
                }
                else
                {
                    MoveSelectionLinear(step);
                }
                break;
        }

        if (SelectedNode is not null)
        {
            StatusMessage = $"選択中: {SelectedNode.Text}";
        }
    }

    public void CommitNodeText(string nodeId, string newText)
    {
        if (string.IsNullOrWhiteSpace(newText))
        {
            RebuildVisualCollections(selectNodeId: nodeId);
            StatusMessage = "空白のみのテキストは設定できません。元の内容を維持しました。";
            return;
        }

        var domainNode = FindThoughtNode(_document, nodeId);
        var trimmed = newText.Trim();
        if (domainNode is not null && string.Equals(domainNode.Text, trimmed, StringComparison.Ordinal))
        {
            var existingVm = Nodes.FirstOrDefault(n => n.NodeId == nodeId);
            if (existingVm is not null)
            {
                existingVm.Text = trimmed;
                existingVm.IsEditing = false;
            }
            return;
        }

        PushUndoSnapshot();
        _treeService.UpdateNodeText(_document, nodeId, newText);
        var nodeVm = Nodes.FirstOrDefault(n => n.NodeId == nodeId);
        if (nodeVm is not null)
        {
            nodeVm.Text = newText.Trim();
            nodeVm.IsEditing = false;
        }

        MarkDirty();
        StatusMessage = $"ノード「{newText.Trim()}」を更新しました。";
    }

    public void DeleteSelectedNode()
    {
        if (SelectedNode is null)
        {
            return;
        }

        PushUndoSnapshot();
        var targetId = SelectedNode.NodeId;
        var nextSelectId = FindNextSelectionAfterDelete(SelectedNode);
        if (_relationSourceNodeId == targetId)
        {
            CancelRelationMode();
        }

        _treeService.DeleteNode(_document, targetId);
        MarkDirty();
        RebuildVisualCollections(selectNodeId: nextSelectId);
        StatusMessage = SelectedNode is not null
            ? $"ノードを削除しました（選択中: {SelectedNode.Text} / Ctrl+Zで元に戻す）。"
            : "ノードを削除しました（Ctrl+Zで元に戻す）。";
    }

    public void BeginDragUndoSnapshot()
    {
        PushUndoSnapshot();
    }

    public void MoveNode(NodeViewModel node, double rawX, double rawY, bool forceFreeMove, bool includeDescendants = false)
    {
        var snap = SnapToGrid && !forceFreeMove;
        var (x, y) = _gridSnapService.ResolvePosition(rawX, rawY, _document.Rendering.GridSize, snap);

        if (!_document.Rendering.NodeStyles.TryGetValue(node.NodeId, out var style))
        {
            style = new NodeRenderStyle();
            _document.Rendering.NodeStyles[node.NodeId] = style;
        }

        var dx = x - node.X;
        var dy = y - node.Y;

        style.X = x;
        style.Y = y;
        style.IsGridSnapped = snap;

        node.X = x;
        node.Y = y;

        if (includeDescendants && (Math.Abs(dx) > 1e-9 || Math.Abs(dy) > 1e-9))
        {
            var domainNode = FindThoughtNode(_document, node.NodeId);
            if (domainNode is not null)
            {
                var descendantIds = new HashSet<string>(StringComparer.Ordinal);
                CollectDescendantIds(domainNode, descendantIds);
                foreach (var descId in descendantIds)
                {
                    if (_document.Rendering.NodeStyles.TryGetValue(descId, out var descStyle))
                    {
                        descStyle.X += dx;
                        descStyle.Y += dy;
                        descStyle.IsGridSnapped = snap;
                    }

                    var descVm = Nodes.FirstOrDefault(n => n.NodeId == descId);
                    if (descVm is not null)
                    {
                        descVm.X += dx;
                        descVm.Y += dy;
                    }
                }
            }
        }

        RebuildEdges();
        MarkDirty();
    }

    public void StartOrCompleteRelation(NodeViewModel targetNode)
    {
        if (!IsRelationMode || string.IsNullOrEmpty(_relationSourceNodeId))
        {
            _relationSourceNodeId = targetNode.NodeId;
            IsRelationMode = true;
            foreach (var n in Nodes)
            {
                n.IsRelationSource = n.NodeId == _relationSourceNodeId;
            }

            StatusMessage = $"関連付け元「{targetNode.Text}」を選択中。接続先のノードをクリックしてください（Escで解除）。";
            return;
        }

        var sourceId = _relationSourceNodeId;
        CancelRelationMode();

        if (sourceId == targetNode.NodeId)
        {
            StatusMessage = "同一ノード自身への関連付けはできません。";
            return;
        }

        try
        {
            PushUndoSnapshot();
            _treeService.AddRelation(_document, sourceId, targetNode.NodeId);
            MarkDirty();
            RebuildEdges();
            StatusMessage = $"「{targetNode.Text}」への関連を作成しました。";
        }
        catch (InvalidOperationException)
        {
            if (_undoStack.Count > 0)
            {
                _undoStack.RemoveAt(_undoStack.Count - 1);
                NotifyUndoRedoChanged();
            }
            StatusMessage = "同じペアの関連付けはすでに存在します。";
        }
    }

    public void BeginRelationFromSelected()
    {
        if (SelectedNode is null)
        {
            StatusMessage = "関連付け元となるノードを先に選択してください。";
            return;
        }

        if (IsRelationMode)
        {
            CancelRelationMode();
            return;
        }

        StartOrCompleteRelation(SelectedNode);
    }

    public void CancelRelationMode()
    {
        _relationSourceNodeId = null;
        IsRelationMode = false;
        foreach (var n in Nodes)
        {
            n.IsRelationSource = false;
        }
    }

    public void RemoveRelation(string relationId)
    {
        PushUndoSnapshot();
        _treeService.RemoveRelation(_document, relationId);
        MarkDirty();
        RebuildEdges();
        StatusMessage = "関連付けを削除しました。";
    }

    public IReadOnlyList<(string RelationId, string OtherNodeText)> GetRelationsForNode(string nodeId)
    {
        var result = new List<(string RelationId, string OtherNodeText)>();
        foreach (var relation in _document.Data.Relations)
        {
            string? otherId = null;
            if (string.Equals(relation.SourceNodeId, nodeId, StringComparison.Ordinal))
            {
                otherId = relation.TargetNodeId;
            }
            else if (string.Equals(relation.TargetNodeId, nodeId, StringComparison.Ordinal))
            {
                otherId = relation.SourceNodeId;
            }

            if (otherId is null)
            {
                continue;
            }

            var otherText = FindThoughtNode(_document, otherId)?.Text ?? "(不明)";
            result.Add((relation.RelationId, otherText));
        }

        return result;
    }

    public void AdjustZoom(double stepDelta)
    {
        var next = _zoomService.AdjustZoom(ZoomScale, stepDelta);
        if (Math.Abs(next - ZoomScale) < 1e-9)
        {
            return;
        }

        ZoomScale = next;
        MarkDirty();
        StatusMessage = $"表示倍率: {ZoomPercentageText}";
    }

    public void ResetZoom()
    {
        ZoomScale = 1.0;
        MarkDirty();
        StatusMessage = "表示倍率を 100% にリセットしました。";
    }

    public void AdjustFoldLevel(string? targetTreeId, int scrollDelta)
    {
        if (!string.IsNullOrEmpty(targetTreeId))
        {
            var tree = _document.Data.Trees.FirstOrDefault(t => t.TreeId == targetTreeId);
            if (tree is null)
            {
                return;
            }

            var current = _document.Rendering.TreeExpandLevels.TryGetValue(tree.TreeId, out var lvl)
                ? lvl
                : GetTreeMaxDepth(tree.Root);

            var next = _foldLevelService.AdjustTreeExpandLevel(tree, current, scrollDelta);
            _document.Rendering.TreeExpandLevels[tree.TreeId] = next;
            MarkDirty();
            RebuildVisualCollections(selectNodeId: SelectedNode?.NodeId);
            StatusMessage = $"選択ツリーの展開レベル: {next}";
        }
        else
        {
            var nextLevels = _foldLevelService.AdjustGlobalExpandLevel(_document, scrollDelta);
            foreach (var (treeId, level) in nextLevels)
            {
                _document.Rendering.TreeExpandLevels[treeId] = level;
            }

            MarkDirty();
            RebuildVisualCollections(selectNodeId: SelectedNode?.NodeId);
            StatusMessage = scrollDelta > 0 ? "全ツリーを1段階展開しました。" : "全ツリーを1段階折りたたみました。";
        }
    }

    public void ApplyNodeColors(string? foregroundHex, string? backgroundHex)
    {
        if (SelectedNode is null)
        {
            StatusMessage = "着色するノードを選択してください。";
            return;
        }

        PushUndoSnapshot();
        var normalizedFg = _colorValidationService.NormalizeOrFallback(foregroundHex);
        var normalizedBg = _colorValidationService.NormalizeOrFallback(backgroundHex);

        if (!_document.Rendering.NodeStyles.TryGetValue(SelectedNode.NodeId, out var style))
        {
            style = new NodeRenderStyle();
            _document.Rendering.NodeStyles[SelectedNode.NodeId] = style;
        }

        style.ForegroundColorHex = normalizedFg;
        style.BackgroundColorHex = normalizedBg;

        SelectedNode.ForegroundHex = normalizedFg;
        SelectedNode.BackgroundHex = normalizedBg;

        MarkDirty();
        StatusMessage = "ノードの配色を更新しました。";
    }

    public void ApplyForegroundColor(string? foregroundHex)
    {
        if (SelectedNode is null)
        {
            StatusMessage = "着色するノードを選択してください。";
            return;
        }

        ApplyNodeColors(foregroundHex, SelectedNode.BackgroundHex);
    }

    public void ApplyBackgroundColor(string? backgroundHex)
    {
        if (SelectedNode is null)
        {
            StatusMessage = "着色するノードを選択してください。";
            return;
        }

        ApplyNodeColors(SelectedNode.ForegroundHex, backgroundHex);
    }

    public void ResetSelectedNodeColors()
    {
        ApplyNodeColors(null, null);
        StatusMessage = "ノードの色を標準に戻しました。";
    }

    public void NewProject()
    {
        _document = new ProjectDocument();
        ClearUndoHistory();
        CurrentFilePath = null;
        IsDirty = false;
        CancelRelationMode();
        SelectedNode = null;
        OnPropertyChanged(nameof(ZoomScale));
        OnPropertyChanged(nameof(ZoomPercentageText));
        OnPropertyChanged(nameof(SnapToGrid));
        RebuildVisualCollections();
        StatusMessage = "新規プロジェクトを作成しました。";
    }

    public async Task SaveToAsync(string filePath)
    {
        await _projectStorage.SaveAsync(filePath, _document);
        CurrentFilePath = filePath;
        IsDirty = false;
        StatusMessage = $"保存しました: {Path.GetFileName(filePath)}";
    }

    public async Task LoadFromAsync(string filePath)
    {
        var result = await _projectStorage.LoadAsync(filePath);
        _document = result.Document;
        ClearUndoHistory();
        CurrentFilePath = filePath;
        IsDirty = false;
        CancelRelationMode();
        SelectedNode = null;

        OnPropertyChanged(nameof(ZoomScale));
        OnPropertyChanged(nameof(ZoomPercentageText));
        OnPropertyChanged(nameof(SnapToGrid));
        RebuildVisualCollections();

        StatusMessage = result.UsedRenderingFallback
            ? $"読込完了（表示状態が欠損していたためデフォルト設定で復元しました）: {Path.GetFileName(filePath)}"
            : $"読み込みました: {Path.GetFileName(filePath)}";
    }

    public bool Undo()
    {
        if (_undoStack.Count == 0)
        {
            StatusMessage = "元に戻せる操作はありません。";
            return false;
        }

        var current = CaptureSnapshot();
        _redoStack.Add(current);

        var previous = _undoStack[^1];
        _undoStack.RemoveAt(_undoStack.Count - 1);
        RestoreSnapshot(previous);
        NotifyUndoRedoChanged();
        StatusMessage = "直前の操作を元に戻しました。";
        return true;
    }

    public bool Redo()
    {
        if (_redoStack.Count == 0)
        {
            StatusMessage = "やり直せる操作はありません。";
            return false;
        }

        var current = CaptureSnapshot();
        _undoStack.Add(current);

        var next = _redoStack[^1];
        _redoStack.RemoveAt(_redoStack.Count - 1);
        RestoreSnapshot(next);
        NotifyUndoRedoChanged();
        StatusMessage = "操作をやり直しました。";
        return true;
    }

    private string? FindNextSelectionAfterDelete(NodeViewModel deleting)
    {
        var siblings = Nodes.Where(n => n.ParentNodeId == deleting.ParentNodeId).ToList();
        var idx = siblings.IndexOf(deleting);
        if (idx >= 0)
        {
            if (idx + 1 < siblings.Count)
            {
                return siblings[idx + 1].NodeId;
            }

            if (idx - 1 >= 0)
            {
                return siblings[idx - 1].NodeId;
            }
        }

        if (!string.IsNullOrEmpty(deleting.ParentNodeId))
        {
            return deleting.ParentNodeId;
        }

        var deletingTreeId = deleting.TreeId;
        return Nodes.FirstOrDefault(n => n.TreeId != deletingTreeId)?.NodeId;
    }

    private UndoSnapshot CaptureSnapshot()
    {
        var json = JsonSerializer.Serialize(_document);
        return new UndoSnapshot(json, SelectedNode?.NodeId, _isDirty);
    }

    private void PushUndoSnapshot()
    {
        _undoStack.Add(CaptureSnapshot());
        if (_undoStack.Count > MaxUndoSteps)
        {
            _undoStack.RemoveAt(0);
        }

        _redoStack.Clear();
        NotifyUndoRedoChanged();
    }

    private void RestoreSnapshot(UndoSnapshot snapshot)
    {
        var restored = JsonSerializer.Deserialize<ProjectDocument>(snapshot.DocumentJson);
        if (restored is null)
        {
            return;
        }

        _document = restored;
        CancelRelationMode();
        IsDirty = snapshot.WasDirty;

        OnPropertyChanged(nameof(ZoomScale));
        OnPropertyChanged(nameof(ZoomPercentageText));
        OnPropertyChanged(nameof(SnapToGrid));

        RebuildVisualCollections(selectNodeId: snapshot.SelectedNodeId);
        if (SelectedNode is null && Nodes.Count > 0)
        {
            SelectedNode = Nodes[0];
        }
    }

    private void ClearUndoHistory()
    {
        _undoStack.Clear();
        _redoStack.Clear();
        NotifyUndoRedoChanged();
    }

    private void NotifyUndoRedoChanged()
    {
        OnPropertyChanged(nameof(CanUndo));
        OnPropertyChanged(nameof(CanRedo));
    }

    private sealed record UndoSnapshot(string DocumentJson, string? SelectedNodeId, bool WasDirty);

    private void MarkDirty()
    {
        IsDirty = true;
    }

    private void RebuildVisualCollections(string? selectNodeId = null, bool startEditing = false)
    {
        Nodes.Clear();

        foreach (var tree in _document.Data.Trees)
        {
            if (tree.Root is null)
            {
                continue;
            }

            var maxVisibleDepth = _document.Rendering.TreeExpandLevels.TryGetValue(tree.TreeId, out var level)
                ? level
                : _document.Rendering.GlobalMaxVisibleDepth ?? GetTreeMaxDepth(tree.Root);

            CollectVisibleNodes(tree.TreeId, tree.Root, parentNodeId: null, depth: 0, maxVisibleDepth);
        }

        RebuildEdges();

        if (!string.IsNullOrEmpty(selectNodeId))
        {
            var match = Nodes.FirstOrDefault(n => n.NodeId == selectNodeId);
            SelectedNode = match;
            if (match is not null && startEditing)
            {
                match.IsEditing = true;
            }
        }
        else if (SelectedNode is not null)
        {
            SelectedNode = Nodes.FirstOrDefault(n => n.NodeId == SelectedNode.NodeId);
        }
    }

    private void CollectVisibleNodes(
        string treeId,
        ThoughtNode node,
        string? parentNodeId,
        int depth,
        int maxVisibleDepth)
    {
        if (depth > maxVisibleDepth)
        {
            return;
        }

        _document.Rendering.NodeStyles.TryGetValue(node.NodeId, out var style);
        var vm = new NodeViewModel
        {
            NodeId = node.NodeId,
            TreeId = treeId,
            ParentNodeId = parentNodeId,
            Depth = depth,
            Text = node.Text,
            X = style?.X ?? 40.0,
            Y = style?.Y ?? 40.0,
            ForegroundHex = _colorValidationService.NormalizeOrFallback(style?.ForegroundColorHex),
            BackgroundHex = _colorValidationService.NormalizeOrFallback(style?.BackgroundColorHex),
            IsRelationSource = node.NodeId == _relationSourceNodeId
        };

        Nodes.Add(vm);

        foreach (var child in node.Children)
        {
            CollectVisibleNodes(treeId, child, node.NodeId, depth + 1, maxVisibleDepth);
        }
    }

    private void RebuildEdges()
    {
        Edges.Clear();
        var nodeMap = Nodes.ToDictionary(n => n.NodeId, StringComparer.Ordinal);

        foreach (var node in Nodes)
        {
            if (string.IsNullOrEmpty(node.ParentNodeId))
            {
                continue;
            }

            if (nodeMap.TryGetValue(node.ParentNodeId, out var parent))
            {
                Edges.Add(new EdgeViewModel
                {
                    RelationId = null,
                    X1 = parent.X + NodeWidth / 2.0,
                    Y1 = parent.Y + NodeHeight / 2.0,
                    X2 = node.X + NodeWidth / 2.0,
                    Y2 = node.Y + NodeHeight / 2.0
                });
            }
        }

        foreach (var relation in _document.Data.Relations)
        {
            if (nodeMap.TryGetValue(relation.SourceNodeId, out var src) &&
                nodeMap.TryGetValue(relation.TargetNodeId, out var dst))
            {
                Edges.Add(new EdgeViewModel
                {
                    RelationId = relation.RelationId,
                    X1 = src.X + NodeWidth / 2.0,
                    Y1 = src.Y + NodeHeight / 2.0,
                    X2 = dst.X + NodeWidth / 2.0,
                    Y2 = dst.Y + NodeHeight / 2.0
                });
            }
        }
    }

    private static void CollectDescendantIds(ThoughtNode parent, HashSet<string> ids)
    {
        foreach (var child in parent.Children)
        {
            if (!string.IsNullOrEmpty(child.NodeId))
            {
                ids.Add(child.NodeId);
            }

            CollectDescendantIds(child, ids);
        }
    }

    private static ThoughtNode? FindThoughtNode(ProjectDocument doc, string nodeId)
    {
        foreach (var tree in doc.Data.Trees)
        {
            if (tree.Root is null)
            {
                continue;
            }

            var stack = new Stack<ThoughtNode>();
            stack.Push(tree.Root);
            while (stack.Count > 0)
            {
                var current = stack.Pop();
                if (string.Equals(current.NodeId, nodeId, StringComparison.Ordinal))
                {
                    return current;
                }

                foreach (var child in current.Children)
                {
                    stack.Push(child);
                }
            }
        }

        return null;
    }

    private static int GetTreeMaxDepth(ThoughtNode? root)
    {
        if (root is null || root.Children.Count == 0)
        {
            return 0;
        }

        var maxDepth = 0;
        var stack = new Stack<(ThoughtNode Node, int Depth)>();
        stack.Push((root, 0));
        while (stack.Count > 0)
        {
            var (node, depth) = stack.Pop();
            if (depth > maxDepth)
            {
                maxDepth = depth;
            }

            foreach (var child in node.Children)
            {
                stack.Push((child, depth + 1));
            }
        }

        return maxDepth;
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    private bool SetField<T>(ref T field, T value, [CallerMemberName] string? propertyName = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value))
        {
            return false;
        }

        field = value;
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        return true;
    }

    private void OnPropertyChanged([CallerMemberName] string? propertyName = null)
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }
}
