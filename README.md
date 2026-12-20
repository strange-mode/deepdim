# DeepDim

A Windows tray app with one slider that dims all your monitors further than they'll go on their own.

Most monitors are still fairly bright at 0% backlight. DeepDim does two things with a single control:

| Slider | What happens |
| --- | --- |
| **100 → 50** | Turns down each monitor's real backlight over DDC/CI |
| **50 → 0** | Backlight stays at its minimum while a click-through black overlay fades in |

Every monitor always gets the same level. The overlay is on a geometric curve, so each step looks about as big as the last. A linear fade barely changes at first and then drops off a cliff.

## Requirements

- Windows 10 or 11
- [.NET 10 Desktop Runtime](https://dotnet.microsoft.com/download/dotnet/10.0) (or the SDK, to build it)
- Monitors with **DDC/CI** turned on (usually a setting in the monitor's own menu). Monitors without it still work, but they only get the overlay.

## Build and run

```powershell
git clone https://github.com/strange-mode/deepdim.git
cd deepdim
dotnet build -c Release
.\src\DeepDim\bin\Release\net10.0-windows\DeepDim.exe
```

Run the tests with `dotnet test`.

## Using it

- **Left-click** the tray icon to open the slider. Drag it, click the track, use the mouse wheel or the arrow keys. Esc closes it.
- **Right-click** the tray icon for Brighter, Dimmer, Full brightness, Start with Windows and Exit.

### Shortcuts

| Keys | Action |
| --- | --- |
| `Ctrl+Alt+PgUp` | Brighter (hold to keep going) |
| `Ctrl+Alt+PgDn` | Dimmer |
| `Ctrl+Alt+Home` | Straight back to full brightness |

A small level readout appears on screen while you use them.

## Safety

You shouldn't be able to dim yourself into a corner:

- DeepDim's own popup and level readout always sit above the overlay, so only the backlight dims them.
- `Ctrl+Alt+Home` always brings everything back to 100%.
- The overlay is hard-capped at 95% black, whatever the settings file says.
- If the app exits or crashes, the overlay goes with it. Only the backlight level stays where it was.

## Settings

Settings live in `%APPDATA%\DeepDim\settings.json`. Edit the file while the app isn't running.

```json
{
  "Level": 100,
  "MaxOverlayOpacity": 0.9,
  "Step": 5,
  "HotkeyBrighter": "Ctrl+Alt+PageUp",
  "HotkeyDimmer": "Ctrl+Alt+PageDown",
  "HotkeyFull": "Ctrl+Alt+Home"
}
```

- `MaxOverlayOpacity` is how dark the overlay gets at level 0, from 0 to 0.95.
- `Step` is how far each shortcut press moves the level.
- Shortcuts use WPF's key names, such as `Ctrl+Shift+F9` or `Win+Alt+Down`. If another app already owns one, a tray notification tells you.

Errors are logged to `%APPDATA%\DeepDim\error.log`.

## Diagnostics

```powershell
DeepDim.exe --diag report.txt
```

This lists each display and whether it answers over DDC/CI, along with its current brightness. It changes nothing.

## Known limitations

- **Mouse pointer:** the overlay doesn't darken it, so it stays at full brightness.
- **Exclusive-fullscreen games and the Start menu** draw above the overlay. Borderless-windowed games are dimmed normally.
- **Other dimming apps** (Twinkle Tray, Pangolin and similar) will fight over the backlight and over which overlay stays on top. Run one at a time.
- **DDC/CI is slow**, around 50 ms per command. The backlight trails the slider slightly, but it never builds up a queue.

## How it works

- `Core/DimCurve.cs` converts a level into a backlight fraction and an overlay opacity. It's plain code with unit tests.
- `Display/DisplaySet.cs` and `Display/BacklightWorker.cs` handle the backlight: they find each monitor and send brightness commands (VCP code 0x10) through `dxva2.dll` on a background thread, where the newest value always replaces any waiting one.
- `Display/OverlayWindow.cs` is the overlay: one raw Win32 black window per monitor, positioned in physical pixels. It ignores clicks, never takes focus and stays out of Alt+Tab.
- `App.xaml.cs` ties it together: tray icon, shortcuts, rebuilding when monitors change, and re-sending the level after sleep or unlock.

## License

[MIT](LICENSE)
