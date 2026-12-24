using FacilIt.Core.Services;

namespace FacilIt.Core.Tests;

public class ColorValidationServiceTests
{
    private readonly IColorValidationService _sut = new ColorValidationService();

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void NormalizeOrFallback_NullOrEmpty_ReturnsNull(string? input)
    {
        var result = _sut.NormalizeOrFallback(input);

        Assert.Null(result);
    }

    [Theory]
    [InlineData("#112233", "#112233")]
    [InlineData("#ffaa00", "#FFAA00")]
    [InlineData("#AbCdEf", "#ABCDEF")]
    [InlineData("#80ff00aa", "#80FF00AA")]
    [InlineData("#FFFFFFFF", "#FFFFFFFF")]
    public void NormalizeOrFallback_ValidHex_ReturnsNormalizedUppercase(string input, string expected)
    {
        var result = _sut.NormalizeOrFallback(input);

        Assert.Equal(expected, result);
    }

    [Theory]
    [InlineData("FF0000")]
    [InlineData("#FFF")]
    [InlineData("#12345")]
    [InlineData("#1234567")]
    [InlineData("#123456789")]
    [InlineData("#GGGGGG")]
    [InlineData("#12345Z")]
    [InlineData("red")]
    public void NormalizeOrFallback_InvalidFormat_ReturnsNull(string input)
    {
        var result = _sut.NormalizeOrFallback(input);

        Assert.Null(result);
    }
}
