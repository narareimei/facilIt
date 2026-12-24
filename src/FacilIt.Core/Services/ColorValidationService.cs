namespace FacilIt.Core.Services;

/// <summary>
/// ノード前景色・背景色の16進数カラーコード検証および正規化を行うサービス。
/// </summary>
public sealed class ColorValidationService : IColorValidationService
{
    /// <inheritdoc />
    public string? NormalizeOrFallback(string? colorHex)
    {
        if (string.IsNullOrWhiteSpace(colorHex))
        {
            return null;
        }

        var trimmed = colorHex.Trim();
        if (trimmed[0] != '#' || (trimmed.Length != 7 && trimmed.Length != 9))
        {
            return null;
        }

        for (var i = 1; i < trimmed.Length; i++)
        {
            if (!char.IsAsciiHexDigit(trimmed[i]))
            {
                return null;
            }
        }

        return trimmed.ToUpperInvariant();
    }
}
