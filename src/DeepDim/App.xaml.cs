using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Threading;
using DeepDim.Core;
using DeepDim.Display;
using Microsoft.Win32;

namespace DeepDim;

public partial class App : Application
{
    Mutex? _singleInstance;
    AppSettings _settings = new();
    DimmerController? _controller;
    HotkeyManager? _hotkeys;
    TrayIcon? _tray;
    PopupWindow? _popup;
    OsdWindow? _osd;

    readonly DispatcherTimer _saveTimer = new() { Interval = TimeSpan.FromSeconds(1) };
    readonly DispatcherTimer _topmostTimer = new() { Interval = TimeSpan.FromSeconds(1) };
    readonly DispatcherTimer _rebuildTimer = new() { Interval = TimeSpan.FromSeconds(1.5) };
    readonly DispatcherTimer _reapplyTimer = new() { Interval = TimeSpan.FromSeconds(3) };

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        DispatcherUnhandledException += (_, ex) => LogError(ex.Exception);

        // `DeepDim.exe --diag out.txt`: report what monitors/DDC support we can see, change nothing.
        if (e.Args is ["--diag", var diagPath])
        {
            using var probe = DisplaySet.Enumerate();
            File.WriteAllText(diagPath, probe.Describe());
            Shutdown();
            return;
        }

        _singleInstance = new Mutex(true, @"Local\DeepDim.SingleInstance", out var first);
        if (!first)
        {
            Shutdown();
            return;
        }

        (_settings, var existed) = AppSettings.Load(AppSettings.DefaultPath);
        var displays = DisplaySet.Enumerate();
        if (!existed)
        {
            // First run: start wherever the monitors already are rather than blasting them to 100%.
            var ddc = displays.AllDdc.ToList();
            _settings.Level = ddc.Count > 0
                ? DimCurve.LevelFromBacklight(ddc.Average(m => (double)m.InitialValue / m.Max))
                : 100;
        }

        _controller = new DimmerController(_settings, displays);
        _osd = new OsdWindow();
        _popup = new PopupWindow(_controller, Pretty(_settings.HotkeyFull));
        _tray = new TrayIcon(StartupRegistration.IsEnabled(),
            Pretty(_settings.HotkeyBrighter), Pretty(_settings.HotkeyDimmer), Pretty(_settings.HotkeyFull));

        _controller.LevelChanged += level =>
        {
            _popup.Sync(level);
            _tray.SetLevel(level);
            _saveTimer.Stop();
            _saveTimer.Start();
        };

        _tray.Clicked += () => _popup.Toggle();
        _tray.FullRequested += () => _controller.SetLevel(100);
        _tray.BrighterRequested += () => _controller.Step(+1);
        _tray.DimmerRequested += () => _controller.Step(-1);
        _tray.StartupToggled += StartupRegistration.Set;
        _tray.ExitRequested += ExitApp;

        RegisterHotkeys();

        _saveTimer.Tick += (_, _) => { _saveTimer.Stop(); SaveSettings(); };

        // Taskbar and other topmost windows can climb above us; keep overlays on top,
        // then our own UI above the overlays so it's never hidden under the dimming.
        _topmostTimer.Tick += (_, _) =>
        {
            _controller.BringOverlaysToTop();
            _popup.BringToTop();
            _osd.BringToTop();
        };
        _topmostTimer.Start();

        _rebuildTimer.Tick += async (_, _) => { _rebuildTimer.Stop(); await _controller.RebuildAsync(); };
        _reapplyTimer.Tick += (_, _) => { _reapplyTimer.Stop(); _controller.Reapply(); };
        SystemEvents.DisplaySettingsChanged += OnDisplaySettingsChanged;
        SystemEvents.PowerModeChanged += OnPowerModeChanged;
        SystemEvents.SessionSwitch += OnSessionSwitch;

        _controller.SetLevel(_settings.Level, force: true);
    }

    void RegisterHotkeys()
    {
        _hotkeys = new HotkeyManager();
        var errors = new List<string>();
        void Add(string gesture, Action action)
        {
            if (_hotkeys.Register(gesture, action) is { } err) errors.Add(err);
        }

        Add(_settings.HotkeyBrighter, () => { _controller!.Step(+1); _osd!.Flash(_controller.Level); });
        Add(_settings.HotkeyDimmer, () => { _controller!.Step(-1); _osd!.Flash(_controller.Level); });
        Add(_settings.HotkeyFull, () => { _controller!.SetLevel(100); _osd!.Flash(100); });

        if (errors.Count > 0)
            _tray!.Balloon("DeepDim: some shortcuts unavailable",
                string.Join("\n", errors) + "\nChange them in " + AppSettings.DefaultPath);
    }

    static string Pretty(string gesture) => gesture.Replace("PageUp", "PgUp").Replace("PageDown", "PgDn");

    void OnDisplaySettingsChanged(object? sender, EventArgs e) =>
        Dispatcher.BeginInvoke(() => { _rebuildTimer.Stop(); _rebuildTimer.Start(); });

    void OnPowerModeChanged(object? sender, PowerModeChangedEventArgs e)
    {
        if (e.Mode == PowerModes.Resume) ScheduleReapply();
    }

    void OnSessionSwitch(object? sender, SessionSwitchEventArgs e)
    {
        if (e.Reason is SessionSwitchReason.SessionUnlock or SessionSwitchReason.ConsoleConnect) ScheduleReapply();
    }

    // Monitors coming out of standby often ignore DDC/CI for a few seconds.
    void ScheduleReapply() => Dispatcher.BeginInvoke(() => { _reapplyTimer.Stop(); _reapplyTimer.Start(); });

    void SaveSettings()
    {
        try { _settings.Save(AppSettings.DefaultPath); }
        catch (Exception ex) { LogError(ex); }
    }

    void ExitApp()
    {
        SystemEvents.DisplaySettingsChanged -= OnDisplaySettingsChanged;
        SystemEvents.PowerModeChanged -= OnPowerModeChanged;
        SystemEvents.SessionSwitch -= OnSessionSwitch;
        _topmostTimer.Stop();
        SaveSettings();
        _hotkeys?.Dispose();
        _tray?.Dispose();
        _controller?.Dispose();
        _singleInstance?.ReleaseMutex();
        Shutdown();
    }

    static void LogError(Exception ex)
    {
        try
        {
            var path = Path.Combine(Path.GetDirectoryName(AppSettings.DefaultPath)!, "error.log");
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.AppendAllText(path, $"[{DateTime.Now:u}] {ex}\n\n");
        }
        catch
        {
            // nowhere left to report it
        }
    }
}
