using System;
using System.ComponentModel;
using System.Runtime.InteropServices;
using DeepDim.Interop;
using static DeepDim.Interop.NativeMethods;

namespace DeepDim.Display;

/// <summary>
/// Raw Win32 black layered window over one monitor. Click-through, never activates, not in Alt+Tab.
/// Plain Win32 rather than WPF so per-monitor DPI rescaling can't nudge it off the exact pixel bounds.
/// </summary>
internal sealed class OverlayWindow : IDisposable
{
    const string ClassName = "DeepDimOverlay";
    static readonly WndProc Proc = DefWindowProc; // static: must outlive every window
    static bool _registered;

    readonly IntPtr _hwnd;
    byte _alpha;
    bool _visible;

    public OverlayWindow(RECT bounds)
    {
        EnsureClass();
        _hwnd = CreateWindowEx(
            WS_EX_LAYERED | WS_EX_TRANSPARENT | WS_EX_TOPMOST | WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE,
            ClassName, "DeepDim overlay", WS_POPUP,
            bounds.Left, bounds.Top, bounds.Width, bounds.Height,
            IntPtr.Zero, IntPtr.Zero, GetModuleHandle(null), IntPtr.Zero);
        if (_hwnd == IntPtr.Zero) throw new Win32Exception(Marshal.GetLastWin32Error());
        SetLayeredWindowAttributes(_hwnd, 0, 0, LWA_ALPHA);
    }

    public bool IsVisible => _visible;

    public void SetOpacity(double opacity)
    {
        var alpha = (byte)Math.Round(Math.Clamp(opacity, 0, 1) * 255);
        if (alpha == 0)
        {
            if (_visible) ShowWindow(_hwnd, SW_HIDE);
            _visible = false;
            _alpha = 0;
            return;
        }
        if (alpha != _alpha) SetLayeredWindowAttributes(_hwnd, 0, alpha, LWA_ALPHA);
        _alpha = alpha;
        if (!_visible)
        {
            ShowWindow(_hwnd, SW_SHOWNOACTIVATE);
            _visible = true;
        }
    }

    public void BringToTop()
    {
        if (_visible) MakeTopmost(_hwnd);
    }

    static void EnsureClass()
    {
        if (_registered) return;
        var wc = new WNDCLASSEX
        {
            cbSize = (uint)Marshal.SizeOf<WNDCLASSEX>(),
            lpfnWndProc = Marshal.GetFunctionPointerForDelegate(Proc),
            hInstance = GetModuleHandle(null),
            hbrBackground = GetStockObject(BLACK_BRUSH),
            lpszClassName = ClassName,
        };
        if (RegisterClassEx(ref wc) == 0) throw new Win32Exception(Marshal.GetLastWin32Error());
        _registered = true;
    }

    public void Dispose() => DestroyWindow(_hwnd);
}
