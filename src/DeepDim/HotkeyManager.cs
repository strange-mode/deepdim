using System;
using System.Collections.Generic;
using System.Windows.Input;
using System.Windows.Interop;
using static DeepDim.Interop.NativeMethods;

namespace DeepDim;

/// <summary>System-wide hotkeys via RegisterHotKey on a message-only window.</summary>
internal sealed class HotkeyManager : IDisposable
{
    static readonly IntPtr HWND_MESSAGE = new(-3);
    readonly HwndSource _source;
    readonly Dictionary<int, Action> _actions = [];
    int _nextId = 1;

    public HotkeyManager()
    {
        _source = new HwndSource(new HwndSourceParameters("DeepDimHotkeys")
        {
            ParentWindow = HWND_MESSAGE, WindowStyle = 0, Width = 0, Height = 0,
        });
        _source.AddHook(WndProc);
    }

    /// <summary>Gesture like "Ctrl+Alt+PageUp". Returns an error message, or null on success.</summary>
    public string? Register(string gesture, Action action)
    {
        KeyGesture kg;
        try
        {
            kg = (KeyGesture)new KeyGestureConverter().ConvertFromInvariantString(gesture)!;
        }
        catch (Exception)
        {
            return $"'{gesture}' isn't a valid shortcut";
        }

        uint mods = 0;
        if (kg.Modifiers.HasFlag(ModifierKeys.Alt)) mods |= MOD_ALT;
        if (kg.Modifiers.HasFlag(ModifierKeys.Control)) mods |= MOD_CONTROL;
        if (kg.Modifiers.HasFlag(ModifierKeys.Shift)) mods |= MOD_SHIFT;
        if (kg.Modifiers.HasFlag(ModifierKeys.Windows)) mods |= MOD_WIN;

        var id = _nextId++;
        // No MOD_NOREPEAT: holding the key keeps stepping, which is what you want for brightness.
        if (!RegisterHotKey(_source.Handle, id, mods, (uint)KeyInterop.VirtualKeyFromKey(kg.Key)))
            return $"{gesture} is already taken by another app";
        _actions[id] = action;
        return null;
    }

    IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg == WM_HOTKEY && _actions.TryGetValue(wParam.ToInt32(), out var action))
        {
            action();
            handled = true;
        }
        return IntPtr.Zero;
    }

    public void Dispose()
    {
        foreach (var id in _actions.Keys) UnregisterHotKey(_source.Handle, id);
        _source.Dispose();
    }
}
