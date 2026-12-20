using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading;
using DeepDim.Interop;
using static DeepDim.Interop.NativeMethods;

namespace DeepDim.Display;

/// <summary>A physical monitor reachable over DDC/CI.</summary>
internal sealed class DdcMonitor
{
    public const byte VcpBrightness = 0x10;

    public required IntPtr Handle { get; init; }
    public required string Description { get; init; }
    public bool Supported { get; init; }
    public uint Max { get; init; }
    public uint InitialValue { get; init; }

    /// <summary>Last value we successfully wrote; lets the worker skip redundant (slow) writes.</summary>
    public uint? LastWritten { get; set; }

    public static DdcMonitor Probe(PHYSICAL_MONITOR pm)
    {
        // DDC/CI is flaky; first read after wake commonly fails.
        for (var attempt = 0; attempt < 3; attempt++)
        {
            if (GetVCPFeatureAndVCPFeatureReply(pm.hPhysicalMonitor, VcpBrightness, out _, out var cur, out var max) && max > 0)
                return new DdcMonitor
                {
                    Handle = pm.hPhysicalMonitor, Description = pm.szPhysicalMonitorDescription,
                    Supported = true, Max = max, InitialValue = Math.Min(cur, max),
                };
            Thread.Sleep(40);
        }
        return new DdcMonitor { Handle = pm.hPhysicalMonitor, Description = pm.szPhysicalMonitorDescription };
    }

    public bool TryWrite(uint value)
    {
        for (var attempt = 0; attempt < 2; attempt++)
        {
            if (SetVCPFeature(Handle, VcpBrightness, value))
            {
                LastWritten = value;
                return true;
            }
            Thread.Sleep(30);
        }
        return false;
    }
}

/// <summary>One Windows display (HMONITOR): its desktop bounds and the physical monitor(s) behind it.</summary>
internal sealed class DisplayInfo
{
    public required IntPtr HMonitor { get; init; }
    public required string DeviceName { get; init; }
    public required RECT Bounds { get; init; }
    public required IReadOnlyList<DdcMonitor> Ddc { get; init; }
    public bool HasBacklight => Ddc.Any(d => d.Supported);
}

/// <summary>Snapshot of all displays. Owns the physical-monitor handles; dispose to release them.</summary>
internal sealed class DisplaySet : IDisposable
{
    readonly List<PHYSICAL_MONITOR[]> _handles = [];

    public IReadOnlyList<DisplayInfo> Displays { get; private set; } = [];
    public IEnumerable<DdcMonitor> AllDdc => Displays.SelectMany(d => d.Ddc).Where(d => d.Supported);

    /// <summary>Slow-ish (DDC round trips): call off the UI thread.</summary>
    public static DisplaySet Enumerate()
    {
        var hMonitors = new List<IntPtr>();
        EnumDisplayMonitors(IntPtr.Zero, IntPtr.Zero, (IntPtr h, IntPtr _, ref RECT _, IntPtr _) =>
        {
            hMonitors.Add(h);
            return true;
        }, IntPtr.Zero);

        var set = new DisplaySet();
        var displays = new List<DisplayInfo>();
        foreach (var h in hMonitors)
        {
            var info = new MONITORINFOEX { cbSize = System.Runtime.InteropServices.Marshal.SizeOf<MONITORINFOEX>() };
            if (!GetMonitorInfo(h, ref info)) continue;

            var ddc = new List<DdcMonitor>();
            if (GetNumberOfPhysicalMonitorsFromHMONITOR(h, out var count) && count > 0)
            {
                var pms = new PHYSICAL_MONITOR[count];
                if (GetPhysicalMonitorsFromHMONITOR(h, count, pms))
                {
                    set._handles.Add(pms);
                    ddc.AddRange(pms.Select(DdcMonitor.Probe));
                }
            }
            displays.Add(new DisplayInfo { HMonitor = h, DeviceName = info.szDevice, Bounds = info.rcMonitor, Ddc = ddc });
        }
        set.Displays = displays;
        return set;
    }

    public string Describe()
    {
        var sb = new StringBuilder();
        foreach (var d in Displays)
        {
            sb.AppendLine($"{d.DeviceName}  bounds {d.Bounds}");
            if (d.Ddc.Count == 0) sb.AppendLine("  (no physical monitor handles; overlay only)");
            foreach (var m in d.Ddc)
                sb.AppendLine(m.Supported
                    ? $"  DDC/CI OK   '{m.Description}' brightness {m.InitialValue}/{m.Max}"
                    : $"  DDC/CI none '{m.Description}' (overlay only)");
        }
        return sb.ToString();
    }

    public void Dispose()
    {
        foreach (var pms in _handles) DestroyPhysicalMonitors((uint)pms.Length, pms);
        _handles.Clear();
    }
}
