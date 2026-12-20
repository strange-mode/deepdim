using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using DeepDim.Interop;
using WinForms = System.Windows.Forms;

namespace DeepDim;

internal sealed class TrayIcon : IDisposable
{
    readonly WinForms.NotifyIcon _icon;
    readonly Icon _image;
    readonly WinForms.ToolStripMenuItem _startup;

    public event Action? Clicked;
    public event Action? FullRequested;
    public event Action? BrighterRequested;
    public event Action? DimmerRequested;
    public event Action? ExitRequested;
    public event Action<bool>? StartupToggled;

    public TrayIcon(bool startupEnabled, string brighterKeys, string dimmerKeys, string fullKeys)
    {
        _image = DrawIcon();
        _startup = new WinForms.ToolStripMenuItem("Start with Windows") { Checked = startupEnabled, CheckOnClick = true };
        _startup.CheckedChanged += (_, _) => StartupToggled?.Invoke(_startup.Checked);

        // Shortcut text renders right-aligned in its own column, like any Windows menu.
        WinForms.ToolStripMenuItem Item(string text, string keys, Action? action) =>
            new(text, null, (_, _) => action?.Invoke()) { ShortcutKeyDisplayString = keys };

        var menu = new WinForms.ContextMenuStrip();
        menu.Items.Add("Open", null, (_, _) => Clicked?.Invoke());
        menu.Items.Add(new WinForms.ToolStripSeparator());
        menu.Items.Add(Item("Brighter", brighterKeys, () => BrighterRequested?.Invoke()));
        menu.Items.Add(Item("Dimmer", dimmerKeys, () => DimmerRequested?.Invoke()));
        menu.Items.Add(Item("Full brightness", fullKeys, () => FullRequested?.Invoke()));
        menu.Items.Add(new WinForms.ToolStripSeparator());
        menu.Items.Add(_startup);
        menu.Items.Add(new WinForms.ToolStripSeparator());
        menu.Items.Add("Exit", null, (_, _) => ExitRequested?.Invoke());

        _icon = new WinForms.NotifyIcon { Icon = _image, Text = "DeepDim", ContextMenuStrip = menu, Visible = true };
        _icon.MouseClick += (_, e) =>
        {
            if (e.Button == WinForms.MouseButtons.Left) Clicked?.Invoke();
        };
    }

    public void SetLevel(int level) => _icon.Text = $"DeepDim – {level}%";

    public void Balloon(string title, string text) =>
        _icon.ShowBalloonTip(4000, title, text, WinForms.ToolTipIcon.Warning);

    /// <summary>Half-filled circle: "partly dimmed". Drawn at runtime so there are no asset files.</summary>
    static Icon DrawIcon()
    {
        using var bmp = new Bitmap(32, 32);
        using (var g = Graphics.FromImage(bmp))
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using var pen = new Pen(Color.White, 3f);
            g.DrawEllipse(pen, 3, 3, 26, 26);
            using var path = new GraphicsPath();
            path.AddPie(3, 3, 26, 26, 90, 180);
            g.FillPath(Brushes.White, path);
        }
        var h = bmp.GetHicon();
        var icon = (Icon)Icon.FromHandle(h).Clone();
        NativeMethods.DestroyIcon(h);
        return icon;
    }

    public void Dispose()
    {
        _icon.Visible = false;
        _icon.Dispose();
        _image.Dispose();
    }
}
