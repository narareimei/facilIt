using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using FacilIt.App.ViewModels;
using Microsoft.Win32;

namespace FacilIt.App;

/// <summary>
/// Interaction logic for MainWindow.xaml
/// </summary>
public partial class MainWindow : Window
{
    private const string FileDialogFilter =
        "FacilIt プロジェクト (*.facilit.json)|*.facilit.json|JSON ファイル (*.json)|*.json|すべてのファイル (*.*)|*.*";

    private readonly MainViewModel _viewModel;

    private NodeViewModel? _draggingNode;
    private Point _dragStartMousePos;
    private double _dragStartNodeX;
    private double _dragStartNodeY;
    private bool _isDragging;
    private bool _dragSnapshotCaptured;

    private bool _isLeftPanCandidate;
    private bool _isLeftPanning;
    private Point _leftPanStartScreenPos;
    private double _leftPanStartHOffset;
    private double _leftPanStartVOffset;

    public MainWindow()
    {
        InitializeComponent();
        _viewModel = new MainViewModel();
        DataContext = _viewModel;
    }

    private void NewProject_Click(object sender, RoutedEventArgs e)
    {
        _viewModel.NewProject();
    }

    private async void OpenProject_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog
        {
            Filter = FileDialogFilter,
            Title = "プロジェクトを開く"
        };

        if (dialog.ShowDialog(this) != true)
        {
            return;
        }

        try
        {
            await _viewModel.LoadFromAsync(dialog.FileName);
        }
        catch (Exception ex)
        {
            MessageBox.Show(
                this,
                $"プロジェクトの読み込みに失敗しました。\n{ex.Message}",
                "読込エラー",
                MessageBoxButton.OK,
                MessageBoxImage.Error);
        }
    }

    private async void SaveProject_Click(object sender, RoutedEventArgs e)
    {
        await SaveCurrentOrPromptAsync(forceSaveAs: false);
    }

    private async void SaveAsProject_Click(object sender, RoutedEventArgs e)
    {
        await SaveCurrentOrPromptAsync(forceSaveAs: true);
    }

    private async Task SaveCurrentOrPromptAsync(bool forceSaveAs)
    {
        var targetPath = _viewModel.CurrentFilePath;
        if (forceSaveAs || string.IsNullOrWhiteSpace(targetPath))
        {
            var dialog = new SaveFileDialog
            {
                Filter = FileDialogFilter,
                DefaultExt = ".facilit.json",
                FileName = string.IsNullOrWhiteSpace(targetPath)
                    ? "thought-project.facilit.json"
                    : System.IO.Path.GetFileName(targetPath),
                Title = "プロジェクトを保存"
            };

            if (dialog.ShowDialog(this) != true)
            {
                return;
            }

            targetPath = dialog.FileName;
        }

        try
        {
            await _viewModel.SaveToAsync(targetPath);
        }
        catch (Exception ex)
        {
            MessageBox.Show(
                this,
                $"プロジェクトの保存に失敗しました。\n{ex.Message}",
                "保存エラー",
                MessageBoxButton.OK,
                MessageBoxImage.Error);
        }
    }

    private void AddTree_Click(object sender, RoutedEventArgs e)
    {
        var offset = _viewModel.Nodes.Count(n => n.Depth == 0) * 40.0;
        _viewModel.CreateTreeAt(100.0 + offset, 100.0 + offset);
    }

    private void AddChild_Click(object sender, RoutedEventArgs e)
    {
        _viewModel.AddChildToSelected();
    }

    private void DeleteNode_Click(object sender, RoutedEventArgs e)
    {
        _viewModel.DeleteSelectedNode();
        ZoomContainer.Focus();
    }

    private void Undo_Click(object sender, RoutedEventArgs e)
    {
        _viewModel.Undo();
        ZoomContainer.Focus();
    }

    private void Redo_Click(object sender, RoutedEventArgs e)
    {
        _viewModel.Redo();
        ZoomContainer.Focus();
    }

    private void ToggleRelationMode_Click(object sender, RoutedEventArgs e)
    {
        _viewModel.BeginRelationFromSelected();
    }

    private void CollapseAll_Click(object sender, RoutedEventArgs e)
    {
        _viewModel.AdjustFoldLevel(targetTreeId: null, scrollDelta: -120);
    }

    private void ExpandAll_Click(object sender, RoutedEventArgs e)
    {
        _viewModel.AdjustFoldLevel(targetTreeId: null, scrollDelta: 120);
    }

    private void ZoomOut_Click(object sender, RoutedEventArgs e)
    {
        _viewModel.AdjustZoom(-0.25);
    }

    private void ResetZoom_Click(object sender, RoutedEventArgs e)
    {
        _viewModel.ResetZoom();
    }

    private void ZoomIn_Click(object sender, RoutedEventArgs e)
    {
        _viewModel.AdjustZoom(0.25);
    }

    private void SetFgColor_Click(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement element && element.Tag is string hex)
        {
            _viewModel.ApplyForegroundColor(hex);
        }
    }

    private void SetBgColor_Click(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement element && element.Tag is string hex)
        {
            _viewModel.ApplyBackgroundColor(hex);
        }
    }

    private void ResetColors_Click(object sender, RoutedEventArgs e)
    {
        _viewModel.ResetSelectedNodeColors();
    }

    private void Canvas_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (!ReferenceEquals(e.OriginalSource, ZoomContainer))
        {
            return;
        }

        if (e.ClickCount == 2)
        {
            var pos = e.GetPosition(ZoomContainer);
            _viewModel.CreateTreeAt(pos.X, pos.Y);
            e.Handled = true;
            return;
        }

        _viewModel.SelectedNode = null;
        if (_viewModel.IsRelationMode)
        {
            _viewModel.CancelRelationMode();
        }
        ZoomContainer.Focus();

        _isLeftPanCandidate = true;
        _isLeftPanning = false;
        _leftPanStartScreenPos = e.GetPosition(WorkspaceScrollViewer);
        _leftPanStartHOffset = WorkspaceScrollViewer.HorizontalOffset;
        _leftPanStartVOffset = WorkspaceScrollViewer.VerticalOffset;
    }

    private void Canvas_PreviewMouseWheel(object sender, MouseWheelEventArgs e)
    {
        if (Keyboard.Modifiers.HasFlag(ModifierKeys.Control))
        {
            var delta = e.Delta > 0 ? 0.1 : -0.1;
            _viewModel.AdjustZoom(delta);
            e.Handled = true;
            return;
        }

        var hoveredNode = FindNodeDataContext(e.OriginalSource as DependencyObject);
        _viewModel.AdjustFoldLevel(hoveredNode?.TreeId, e.Delta);
        e.Handled = true;
    }

    private static NodeViewModel? FindNodeDataContext(DependencyObject? current)
    {
        while (current is not null)
        {
            if (current is FrameworkElement fe && fe.DataContext is NodeViewModel node)
            {
                return node;
            }

            current = current is Visual
                ? VisualTreeHelper.GetParent(current)
                : LogicalTreeHelper.GetParent(current);
        }

        return null;
    }

    private void Node_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (sender is not Border border || border.DataContext is not NodeViewModel node)
        {
            return;
        }

        if (_viewModel.IsRelationMode)
        {
            _viewModel.StartOrCompleteRelation(node);
            e.Handled = true;
            return;
        }

        _viewModel.SelectedNode = node;

        if (e.ClickCount == 2)
        {
            node.IsEditing = true;
            e.Handled = true;
            return;
        }

        if (node.IsEditing)
        {
            return;
        }

        ZoomContainer.Focus();
        _draggingNode = node;
        _dragStartMousePos = e.GetPosition(ZoomContainer);
        _dragStartNodeX = node.X;
        _dragStartNodeY = node.Y;
        _isDragging = true;
        _dragSnapshotCaptured = false;
        border.CaptureMouse();
        e.Handled = true;
    }

    private void Node_MouseMove(object sender, MouseEventArgs e)
    {
        if (!_isDragging || _draggingNode is null)
        {
            return;
        }

        var currentPos = e.GetPosition(ZoomContainer);
        if (!_dragSnapshotCaptured && (Math.Abs(currentPos.X - _dragStartMousePos.X) > 1.0 || Math.Abs(currentPos.Y - _dragStartMousePos.Y) > 1.0))
        {
            _viewModel.BeginDragUndoSnapshot();
            _dragSnapshotCaptured = true;
        }
        var rawX = _dragStartNodeX + (currentPos.X - _dragStartMousePos.X);
        var rawY = _dragStartNodeY + (currentPos.Y - _dragStartMousePos.Y);
        var forceFreeMove = Keyboard.Modifiers.HasFlag(ModifierKeys.Alt);
        var includeDescendants = Keyboard.Modifiers.HasFlag(ModifierKeys.Shift);

        _viewModel.MoveNode(_draggingNode, rawX, rawY, forceFreeMove, includeDescendants);
    }

    private void Node_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        if (!_isDragging)
        {
            return;
        }

        _isDragging = false;
        _draggingNode = null;
        if (sender is Border border)
        {
            border.ReleaseMouseCapture();
        }
    }

    private void Node_MouseRightButtonUp(object sender, MouseButtonEventArgs e)
    {
        if (sender is not Border border || border.DataContext is not NodeViewModel node || node.IsEditing)
        {
            return;
        }

        _viewModel.SelectedNode = node;
        ZoomContainer.Focus();

        var menu = new ContextMenu();

        var startRelItem = new MenuItem { Header = "このノードから関連付けを開始" };
        startRelItem.Click += (_, _) => _viewModel.StartOrCompleteRelation(node);
        menu.Items.Add(startRelItem);

        var relations = _viewModel.GetRelationsForNode(node.NodeId);
        menu.Items.Add(new Separator());
        if (relations.Count == 0)
        {
            menu.Items.Add(new MenuItem
            {
                Header = "関連付けはありません",
                IsEnabled = false
            });
        }
        else
        {
            foreach (var (relationId, otherText) in relations)
            {
                var delItem = new MenuItem { Header = $"関連を削除: 「{otherText}」" };
                delItem.Click += (_, _) => _viewModel.RemoveRelation(relationId);
                menu.Items.Add(delItem);
            }
        }

        menu.PlacementTarget = border;
        menu.IsOpen = true;
        e.Handled = true;
    }

    private void WorkspaceScrollViewer_PreviewMouseMove(object sender, MouseEventArgs e)
    {
        if (!_isLeftPanCandidate || e.LeftButton != MouseButtonState.Pressed)
        {
            return;
        }

        var currentPos = e.GetPosition(WorkspaceScrollViewer);
        var dx = currentPos.X - _leftPanStartScreenPos.X;
        var dy = currentPos.Y - _leftPanStartScreenPos.Y;

        if (!_isLeftPanning)
        {
            if (Math.Abs(dx) < 4.0 && Math.Abs(dy) < 4.0)
            {
                return;
            }

            _isLeftPanning = true;
            WorkspaceScrollViewer.Cursor = Cursors.ScrollAll;
            WorkspaceScrollViewer.CaptureMouse();
        }

        WorkspaceScrollViewer.ScrollToHorizontalOffset(_leftPanStartHOffset - dx);
        WorkspaceScrollViewer.ScrollToVerticalOffset(_leftPanStartVOffset - dy);
        e.Handled = true;
    }

    private void WorkspaceScrollViewer_PreviewMouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        if (!_isLeftPanCandidate)
        {
            return;
        }

        var wasPanning = _isLeftPanning;
        _isLeftPanCandidate = false;
        _isLeftPanning = false;
        WorkspaceScrollViewer.Cursor = null;

        if (WorkspaceScrollViewer.IsMouseCaptured)
        {
            WorkspaceScrollViewer.ReleaseMouseCapture();
        }

        if (wasPanning)
        {
            e.Handled = true;
        }
    }

    private void NodeEditBox_Loaded(object sender, RoutedEventArgs e)
    {
        if (sender is TextBox textBox && textBox.IsVisible)
        {
            FocusAndSelectTextBox(textBox);
        }
    }

    private void NodeEditBox_IsVisibleChanged(object sender, DependencyPropertyChangedEventArgs e)
    {
        if (sender is TextBox textBox && textBox.IsVisible)
        {
            FocusAndSelectTextBox(textBox);
        }
    }

    private void FocusAndSelectTextBox(TextBox textBox)
    {
        Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Input, () =>
        {
            if (!textBox.IsVisible)
            {
                return;
            }

            textBox.Focus();
            Keyboard.Focus(textBox);
            textBox.SelectAll();
        });
    }

    private void NodeEditBox_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (sender is not TextBox textBox || textBox.DataContext is not NodeViewModel node)
        {
            return;
        }

        if (e.Key == Key.Enter && Keyboard.Modifiers.HasFlag(ModifierKeys.Shift))
        {
            _viewModel.CommitNodeText(node.NodeId, textBox.Text);
            _viewModel.AddChildToSelected();
            e.Handled = true;
        }
        else if (e.Key == Key.Enter)
        {
            _viewModel.CommitNodeText(node.NodeId, textBox.Text);
            ZoomContainer.Focus();
            e.Handled = true;
        }
        else if (e.Key == Key.Tab)
        {
            _viewModel.CommitNodeText(node.NodeId, textBox.Text);
            var step = Keyboard.Modifiers.HasFlag(ModifierKeys.Shift) ? -1 : 1;
            _viewModel.MoveSelectionLinear(step);
            ZoomContainer.Focus();
            e.Handled = true;
        }
        else if (e.Key == Key.Escape)
        {
            node.IsEditing = false;
            _viewModel.CommitNodeText(node.NodeId, node.Text);
            ZoomContainer.Focus();
            e.Handled = true;
        }
    }

    private void NodeEditBox_LostFocus(object sender, RoutedEventArgs e)
    {
        if (sender is TextBox textBox && textBox.DataContext is NodeViewModel node && node.IsEditing)
        {
            _viewModel.CommitNodeText(node.NodeId, textBox.Text);
        }
    }

    private async void Window_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        var modifiers = Keyboard.Modifiers;

        if (modifiers == ModifierKeys.Control && e.Key == Key.N)
        {
            _viewModel.NewProject();
            e.Handled = true;
            return;
        }

        if (modifiers == ModifierKeys.Control && e.Key == Key.O)
        {
            OpenProject_Click(this, new RoutedEventArgs());
            e.Handled = true;
            return;
        }

        if (modifiers == ModifierKeys.Control && e.Key == Key.S)
        {
            await SaveCurrentOrPromptAsync(forceSaveAs: false);
            e.Handled = true;
            return;
        }

        if (modifiers == (ModifierKeys.Control | ModifierKeys.Shift) && e.Key == Key.S)
        {
            await SaveCurrentOrPromptAsync(forceSaveAs: true);
            e.Handled = true;
            return;
        }

        if (Keyboard.FocusedElement is TextBox)
        {
            return;
        }

        if (modifiers == ModifierKeys.Control && e.Key == Key.Z)
        {
            _viewModel.Undo();
            ZoomContainer.Focus();
            e.Handled = true;
            return;
        }

        if ((modifiers == ModifierKeys.Control && e.Key == Key.Y) ||
            (modifiers == (ModifierKeys.Control | ModifierKeys.Shift) && e.Key == Key.Z))
        {
            _viewModel.Redo();
            ZoomContainer.Focus();
            e.Handled = true;
            return;
        }

        if (e.Key == Key.Tab)
        {
            var step = modifiers.HasFlag(ModifierKeys.Shift) ? -1 : 1;
            _viewModel.MoveSelectionLinear(step);
            ZoomContainer.Focus();
            e.Handled = true;
        }
        else if (e.Key is Key.Up or Key.Down or Key.Left or Key.Right)
        {
            _viewModel.MoveSelectionByDirection(e.Key.ToString());
            ZoomContainer.Focus();
            e.Handled = true;
        }
        else if (e.Key == Key.Enter && modifiers.HasFlag(ModifierKeys.Shift) && _viewModel.SelectedNode is not null)
        {
            _viewModel.AddChildToSelected();
            e.Handled = true;
        }
        else if (e.Key == Key.Enter && _viewModel.SelectedNode is not null)
        {
            _viewModel.AddSiblingOrCreateTreeAtSelected();
            e.Handled = true;
        }
        else if (e.Key == Key.F2 && _viewModel.SelectedNode is not null)
        {
            _viewModel.SelectedNode.IsEditing = true;
            e.Handled = true;
        }
        else if (e.Key == Key.Delete && _viewModel.SelectedNode is not null)
        {
            _viewModel.DeleteSelectedNode();
            ZoomContainer.Focus();
            e.Handled = true;
        }
        else if (e.Key == Key.Escape && _viewModel.IsRelationMode)
        {
            _viewModel.CancelRelationMode();
            _viewModel.StatusMessage = "関連付けモードを解除しました。";
            e.Handled = true;
        }
    }
}
