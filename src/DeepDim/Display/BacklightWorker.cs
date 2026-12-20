using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;

namespace DeepDim.Display;

/// <summary>
/// DDC/CI writes take tens of milliseconds each and block, so they run on their own thread
/// with latest-value-wins semantics: dragging the slider never queues up a backlog.
/// </summary>
internal sealed class BacklightWorker : IDisposable
{
    readonly object _gate = new();   // guards _pending/_force
    readonly object _io = new();     // held while touching monitor handles
    readonly AutoResetEvent _signal = new(false);
    readonly Thread _thread;
    IReadOnlyList<DdcMonitor> _monitors = [];
    double? _pending;
    bool _force;
    volatile bool _stop;

    public BacklightWorker()
    {
        _thread = new Thread(Run) { IsBackground = true, Name = "DeepDim DDC/CI" };
        _thread.Start();
    }

    /// <summary>Swap monitor set; <paramref name="afterSwap"/> runs once no write is using the old handles.</summary>
    public void ReplaceMonitors(IEnumerable<DdcMonitor> monitors, Action? afterSwap)
    {
        lock (_io)
        {
            _monitors = monitors.ToList();
            afterSwap?.Invoke();
        }
    }

    /// <param name="force">Write even if we think the monitor already has this value (after wake, etc.).</param>
    public void Request(double fraction, bool force = false)
    {
        lock (_gate)
        {
            _pending = Math.Clamp(fraction, 0, 1);
            _force |= force;
        }
        _signal.Set();
    }

    void Run()
    {
        while (true)
        {
            _signal.WaitOne();
            if (_stop) return;

            double fraction;
            bool force;
            lock (_gate)
            {
                if (_pending is null) continue;
                fraction = _pending.Value;
                force = _force;
                _pending = null;
                _force = false;
            }

            lock (_io)
            {
                foreach (var m in _monitors)
                {
                    var value = (uint)Math.Round(fraction * m.Max);
                    if (!force && m.LastWritten == value) continue;
                    m.TryWrite(value);
                    if (_stop) return;
                }
            }
        }
    }

    public void Dispose()
    {
        _stop = true;
        _signal.Set();
        _thread.Join(TimeSpan.FromSeconds(2));
    }
}
