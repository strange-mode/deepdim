using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using DeepDim.Core;
using DeepDim.Display;

namespace DeepDim;

/// <summary>
/// One level for every monitor. Owns the overlays (UI thread) and the DDC/CI worker.
/// </summary>
internal sealed class DimmerController : IDisposable
{
    readonly AppSettings _settings;
    readonly BacklightWorker _worker = new();
    DisplaySet _displays;
    List<OverlayWindow> _overlays = [];

    public event Action<int>? LevelChanged;

    public DimmerController(AppSettings settings, DisplaySet displays)
    {
        _settings = settings;
        _displays = displays;
        _overlays = displays.Displays.Select(d => new OverlayWindow(d.Bounds)).ToList();
        _worker.ReplaceMonitors(displays.AllDdc, null);
        Level = settings.Level;
    }

    public int Level { get; private set; }
    public DisplaySet Displays => _displays;
    public bool AnyBacklight => _displays.Displays.Any(d => d.HasBacklight);

    public void SetLevel(int level, bool force = false)
    {
        level = Math.Clamp(level, 0, 100);
        var changed = level != Level;
        Level = level;
        _settings.Level = level;
        Apply(force);
        if (changed || force) LevelChanged?.Invoke(level);
    }

    public void Step(int direction) => SetLevel(Level + direction * _settings.Step);

    /// <summary>Re-sends everything, e.g. after the monitors wake and may have forgotten.</summary>
    public void Reapply() => SetLevel(Level, force: true);

    public string Describe()
    {
        var t = DimCurve.For(Level, AnyBacklight, _settings.MaxOverlayOpacity);
        return AnyBacklight
            ? $"Backlight {t.Backlight:P0}  ·  Overlay {t.Overlay:P0}"
            : $"Overlay {t.Overlay:P0}  (no DDC/CI monitors found)";
    }

    public void BringOverlaysToTop()
    {
        foreach (var o in _overlays) o.BringToTop();
    }

    /// <summary>Monitors plugged/unplugged/rearranged: re-probe and rebuild overlays.</summary>
    public async Task RebuildAsync()
    {
        var fresh = await Task.Run(DisplaySet.Enumerate);
        foreach (var o in _overlays) o.Dispose();
        _overlays = fresh.Displays.Select(d => new OverlayWindow(d.Bounds)).ToList();
        var old = _displays;
        _displays = fresh;
        _worker.ReplaceMonitors(fresh.AllDdc, old.Dispose);
        Reapply();
    }

    void Apply(bool force)
    {
        for (var i = 0; i < _overlays.Count; i++)
        {
            var t = DimCurve.For(Level, _displays.Displays[i].HasBacklight, _settings.MaxOverlayOpacity);
            _overlays[i].SetOpacity(t.Overlay);
        }
        // Same backlight fraction for every DDC monitor: one level, one brightness.
        _worker.Request(DimCurve.For(Level, true, _settings.MaxOverlayOpacity).Backlight, force);
    }

    public void Dispose()
    {
        _worker.Dispose();
        foreach (var o in _overlays) o.Dispose();
        _displays.Dispose();
    }
}
