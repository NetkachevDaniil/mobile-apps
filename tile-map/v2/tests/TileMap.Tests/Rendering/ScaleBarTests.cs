using TileMap.Core.Rendering;

namespace TileMap.Tests.Rendering;

/// <summary>Проверки масштабной линейки: круглые значения и попадание в ширину.</summary>
public class ScaleBarTests
{
    [Fact]
    public void Line_Fits_Into_Allowed_Width()
    {
        ScaleBar bar = ScaleBar.Compute(20, 120);

        Assert.True(bar.Pixels <= 120);
        Assert.True(bar.Pixels > 0);
    }

    [Fact]
    public void Distance_Is_A_Round_Number()
    {
        ScaleBar bar = ScaleBar.Compute(3.3, 100);

        Assert.Contains(bar.Meters, new[] { 100.0, 200.0, 250.0, 300.0 });
    }

    [Fact]
    public void Label_Uses_Meters_And_Kilometers()
    {
        Assert.Contains("м", ScaleBar.Compute(2, 100).Label);
        Assert.Contains("км", ScaleBar.Compute(200, 100).Label);
        Assert.Contains("km", ScaleBar.Compute(200, 100, useMetricSuffixes: false).Label);
    }

    [Fact]
    public void Zoom_In_Makes_Line_Shorter_In_Meters()
    {
        double close = ScaleBar.Compute(1, 100).Meters;
        double far = ScaleBar.Compute(100, 100).Meters;

        Assert.True(close < far);
    }

    [Fact]
    public void Bad_Input_Gives_Empty_Line()
    {
        ScaleBar bar = ScaleBar.Compute(0, 100);

        Assert.Equal(0, bar.Pixels);
        Assert.Empty(bar.Label);
    }
}
