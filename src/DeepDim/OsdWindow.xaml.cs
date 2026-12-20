using System;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Threading;
using DeepDim.Interop;
using static DeepDim.Interop.NativeMethods;

namespace DeepDim;

/// <summary>Brief level readout when a hotkey is used. Click-through, never steals focus.</summary>
public partial class OsdWindow : Window
{
    readonly DispatcherTimer _hide = new() { Interval = TimeSpan.FromMilliseconds(1400) };

    public OsdWindow()
    {
        InitializeComponent();
        SourceInitialized += (_, _) =>
            AddExStyle(new WindowInteropHelper(this).Handle, WS_EX_TRANSPARENT | WS_EX_NOACTIVATE | WS_EX_TOOLWINDOW);
        _hide.Tick += (_, _) =>
        {
            _hide.Stop();
            Hide();
        };
    }

    public void Flash(int level)
    {
        LevelText.Text = $"{level}%";
        if (!IsVisible)
        {
            Show();
            UpdateLayout();
            var work = SystemParameters.WorkArea;
            Left = work.Left + (work.Width - ActualWidth) / 2;
            Top = work.Bottom - ActualHeight - 90;
        }
        Fill.Width = (ActualWidth - 32) * level / 100.0;
        BringToTop();
        _hide.Stop();
        _hide.Start();
    }

    public void BringToTop()
    {
        if (IsVisible) MakeTopmost(new WindowInteropHelper(this).Handle);
    }
}
