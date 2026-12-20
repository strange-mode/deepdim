using DeepDim.Core;

namespace DeepDim.Tests;

public class AppSettingsTests
{
    [Fact]
    public void Normalize_clamps_out_of_range_values()
    {
        var s = new AppSettings { Level = 400, MaxOverlayOpacity = 3, Step = 0 };
        s.Normalize();
        Assert.Equal(100, s.Level);
        Assert.Equal(DimCurve.HardMaxOverlay, s.MaxOverlayOpacity);
        Assert.Equal(1, s.Step);
    }

    [Fact]
    public void Round_trips_through_json_file()
    {
        var path = Path.Combine(Path.GetTempPath(), $"deepdim-{Guid.NewGuid():N}.json");
        try
        {
            new AppSettings { Level = 23, HotkeyDimmer = "Ctrl+Shift+F1" }.Save(path);
            var (loaded, existed) = AppSettings.Load(path);
            Assert.True(existed);
            Assert.Equal(23, loaded.Level);
            Assert.Equal("Ctrl+Shift+F1", loaded.HotkeyDimmer);
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public void Corrupt_file_falls_back_to_defaults()
    {
        var path = Path.Combine(Path.GetTempPath(), $"deepdim-{Guid.NewGuid():N}.json");
        try
        {
            File.WriteAllText(path, "{ not json");
            var (loaded, existed) = AppSettings.Load(path);
            Assert.False(existed);
            Assert.Equal(100, loaded.Level);
        }
        finally { File.Delete(path); }
    }
}
