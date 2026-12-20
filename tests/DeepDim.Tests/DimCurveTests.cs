using DeepDim.Core;

namespace DeepDim.Tests;

public class DimCurveTests
{
    const double Max = 0.9;

    [Fact]
    public void Full_level_is_full_backlight_and_no_overlay()
    {
        var t = DimCurve.For(100, hasBacklight: true, Max);
        Assert.Equal(1.0, t.Backlight, 6);
        Assert.Equal(0.0, t.Overlay, 6);
    }

    [Fact]
    public void Midpoint_is_backlight_minimum_with_no_overlay()
    {
        var t = DimCurve.For(DimCurve.BacklightFloorLevel, hasBacklight: true, Max);
        Assert.Equal(0.0, t.Backlight, 6);
        Assert.Equal(0.0, t.Overlay, 6);
    }

    [Fact]
    public void Zero_level_is_backlight_minimum_with_max_overlay()
    {
        var t = DimCurve.For(0, hasBacklight: true, Max);
        Assert.Equal(0.0, t.Backlight, 6);
        Assert.Equal(Max, t.Overlay, 6);
    }

    [Fact]
    public void Upper_half_only_moves_backlight()
    {
        for (var level = 50; level <= 100; level++)
            Assert.Equal(0.0, DimCurve.For(level, true, Max).Overlay, 6);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Each_step_down_is_never_brighter(bool hasBacklight)
    {
        var prev = Transmitted(DimCurve.For(100, hasBacklight, Max));
        for (var level = 99; level >= 0; level--)
        {
            var cur = Transmitted(DimCurve.For(level, hasBacklight, Max));
            Assert.True(cur <= prev + 1e-9, $"level {level} brighter than {level + 1}");
            prev = cur;
        }
    }

    [Fact]
    public void Overlay_steps_are_perceptually_even()
    {
        // Geometric luminance: each level step multiplies light through the overlay by the same ratio.
        var ratios = new List<double>();
        for (var level = 49; level >= 0; level--)
        {
            var a = 1 - DimCurve.For(level + 1, true, Max).Overlay;
            var b = 1 - DimCurve.For(level, true, Max).Overlay;
            ratios.Add(b / a);
        }
        Assert.All(ratios, r => Assert.Equal(ratios[0], r, 6));
    }

    [Fact]
    public void Without_backlight_overlay_covers_the_whole_range()
    {
        Assert.Equal(0.0, DimCurve.For(100, false, Max).Overlay, 6);
        Assert.Equal(Max, DimCurve.For(0, false, Max).Overlay, 6);
        Assert.True(DimCurve.For(75, false, Max).Overlay > 0);
    }

    [Theory]
    [InlineData(1.0)]
    [InlineData(5.0)]
    public void Overlay_never_exceeds_hard_safety_cap(double requestedMax)
    {
        Assert.Equal(DimCurve.HardMaxOverlay, DimCurve.For(0, true, requestedMax).Overlay, 6);
    }

    [Theory]
    [InlineData(-20, 0)]
    [InlineData(150, 100)]
    public void Level_is_clamped(int level, int equivalent)
    {
        Assert.Equal(DimCurve.For(equivalent, true, Max), DimCurve.For(level, true, Max));
    }

    [Theory]
    [InlineData(0.0, 50)]
    [InlineData(0.5, 75)]
    [InlineData(1.0, 100)]
    public void Level_from_backlight_inverts_upper_half(double fraction, int level)
    {
        Assert.Equal(level, DimCurve.LevelFromBacklight(fraction));
    }

    static double Transmitted(DimTarget t) => (0.2 + 0.8 * t.Backlight) * (1 - t.Overlay);
}
