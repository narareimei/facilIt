using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace FacilIt.App.ViewModels;

/// <summary>
/// キャンバス上の1ノードを表す表示用 ViewModel。
/// </summary>
public sealed class NodeViewModel : INotifyPropertyChanged
{
    private string _text = string.Empty;
    private double _x;
    private double _y;
    private string? _foregroundHex;
    private string? _backgroundHex;
    private bool _isSelected;
    private bool _isEditing;
    private bool _isRelationSource;

    public required string NodeId { get; init; }
    public required string TreeId { get; init; }
    public string? ParentNodeId { get; init; }
    public int Depth { get; init; }

    public string Text
    {
        get => _text;
        set => SetField(ref _text, value);
    }

    public double X
    {
        get => _x;
        set => SetField(ref _x, value);
    }

    public double Y
    {
        get => _y;
        set => SetField(ref _y, value);
    }

    public string? ForegroundHex
    {
        get => _foregroundHex;
        set => SetField(ref _foregroundHex, value);
    }

    public string? BackgroundHex
    {
        get => _backgroundHex;
        set => SetField(ref _backgroundHex, value);
    }

    public bool IsSelected
    {
        get => _isSelected;
        set => SetField(ref _isSelected, value);
    }

    public bool IsEditing
    {
        get => _isEditing;
        set => SetField(ref _isEditing, value);
    }

    public bool IsRelationSource
    {
        get => _isRelationSource;
        set => SetField(ref _isRelationSource, value);
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    private void SetField<T>(ref T field, T value, [CallerMemberName] string? propertyName = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value))
        {
            return;
        }

        field = value;
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }
}

/// <summary>
/// キャンバス上の親子線またはノード間関連線を表す表示用 ViewModel。
/// </summary>
public sealed class EdgeViewModel
{
    public string? RelationId { get; init; }
    public bool IsRelation => RelationId is not null;
    public double X1 { get; init; }
    public double Y1 { get; init; }
    public double X2 { get; init; }
    public double Y2 { get; init; }
}
