using System.Drawing;
using System.Windows.Forms;
using MyNotepad.Services;
using Xunit;

namespace MyNotepad.Tests;

public sealed class UiScaleServiceTests
{
    [Theory]
    [InlineData(0, 100)]
    [InlineData(-50, 100)]
    [InlineData(50, 75)]
    [InlineData(75, 75)]
    [InlineData(100, 100)]
    [InlineData(125, 125)]
    [InlineData(200, 200)]
    [InlineData(300, 200)]
    public void NormalizeClampsOutOfRangeAndDefaultsNonPositive(int input, int expected)
    {
        Assert.Equal(expected, UiScaleService.Normalize(input));
    }

    [Fact]
    public void StepUpAndStepDownRespectBounds()
    {
        Assert.Equal(110, UiScaleService.StepUp(100));
        Assert.Equal(200, UiScaleService.StepUp(195));
        Assert.Equal(200, UiScaleService.StepUp(200));

        Assert.Equal(90, UiScaleService.StepDown(100));
        Assert.Equal(75, UiScaleService.StepDown(80));
        Assert.Equal(75, UiScaleService.StepDown(75));
    }

    [Fact]
    public void ScaleHelpersProduceExpectedValues()
    {
        Assert.Equal(150, UiScaleService.ScaleInt(100, 150));
        Assert.Equal(1.25f, UiScaleService.GetFactor(125));
        Assert.Equal(UiScaleService.MinFontPointSize, UiScaleService.ScaleFontSize(4f, 75));
        Assert.Equal(13.5f, UiScaleService.ScaleFontSize(9f, 150));
        Assert.Equal(new Size(125, 63), UiScaleService.ScaleSize(new Size(100, 50), 125));
        Assert.Equal(new Padding(0, 15, 0, 8), UiScaleService.ScalePadding(new Padding(0, 10, 0, 5), 150));
    }
}
