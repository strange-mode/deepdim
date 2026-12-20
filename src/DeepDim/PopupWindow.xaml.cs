using System;
using System.Windows;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using DeepDim.Interop;

namespace DeepDim;

/// <summary>Tray flyout. Sits above the overlays, so it's only ever dimmed by the backlight.</summary>
public partial class PopupWindow : Window
{
    readonly DimmerController _controller;
    bool _syncing;
    DateTime _hiddenAt;

    bool _trackDragging;

    internal PopupWindow(DimmerController controller, string fullHotkey)
    {
        InitializeComponent();
        _controller = controller;

        LevelSlider.ValueChanged += (_, e) =>
        {
            if (!_syncing) _controller.SetLevel((int)Math.Round(e.NewValue));
        };
        LevelSlider.PreviewMouseWheel += (_, e) =>
        {
            _controller.SetLevel(_controller.Level + Math.Sign(e.Delta) * 2);
            e.Handled = true;
        };
        // WPF's IsMoveToPointEnabled jumps the thumb but won't start a drag, so do it by hand:
        // press anywhere on the track → jump there and keep following the mouse until release.
        LevelSlider.PreviewMouseLeftButtonDown += (_, e) =>
        {
            if (IsInsideThumb(e.OriginalSource as DependencyObject)) return; // Thumb drags itself
            _trackDragging = LevelSlider.CaptureMouse();
            SetFromMouse(e);
            e.Handled = true;
        };
        LevelSlider.PreviewMouseMove += (_, e) =>
        {
            if (_trackDragging) SetFromMouse(e);
        };
        LevelSlider.PreviewMouseLeftButtonUp += (_, _) => EndTrackDrag();
        LevelSlider.LostMouseCapture += (_, _) => _trackDragging = false;
        FullButton.Click += (_, _) => _controller.SetLevel(100);
        FullButton.ToolTip = fullHotkey;
        Deactivated += (_, _) => HideNow();
        PreviewKeyDown += (_, e) =>
        {
            if (e.Key == Key.Escape) HideNow();
        };
        Sync(controller.Level);
    }

    internal void Sync(int level)
    {
        _syncing = true;
        LevelSlider.Value = level;
        _syncing = false;
        LevelText.Text = $"{level}%";
        DetailText.Text = _controller.Describe();
    }

    public void Toggle()
    {
        // Clicking the tray icon deactivates us first; don't immediately re-open.
        if (IsVisible || (DateTime.UtcNow - _hiddenAt).TotalMilliseconds < 300)
        {
            HideNow();
            return;
        }
        Show();
        UpdateLayout();
        var work = SystemParameters.WorkArea;
        Left = work.Right - ActualWidth - 12;
        Top = work.Bottom - ActualHeight - 12;
        Activate();
        var hwnd = new WindowInteropHelper(this).Handle;
        NativeMethods.SetForegroundWindow(hwnd);
        LevelSlider.Focus();
        BringToTop();
    }

    public void BringToTop()
    {
        if (IsVisible) NativeMethods.MakeTopmost(new WindowInteropHelper(this).Handle);
    }

    void SetFromMouse(MouseEventArgs e)
    {
        if (LevelSlider.Template.FindName("PART_Track", LevelSlider) is not Track track) return;
        _controller.SetLevel((int)Math.Round(track.ValueFromPoint(e.GetPosition(track))));
    }

    void EndTrackDrag()
    {
        if (!_trackDragging) return;
        _trackDragging = false;
        LevelSlider.ReleaseMouseCapture();
    }

    static bool IsInsideThumb(DependencyObject? d)
    {
        for (; d is not null; d = d is Visual ? VisualTreeHelper.GetParent(d) : LogicalTreeHelper.GetParent(d))
            if (d is Thumb) return true;
        return false;
    }

    void HideNow()
    {
        if (!IsVisible) return;
        Hide();
        _hiddenAt = DateTime.UtcNow;
    }
}
