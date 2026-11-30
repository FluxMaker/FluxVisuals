# ❄️ DeepVisuals

New Year visual effects for Windows 10/11: realistic snow that falls over your screen, piles up on window edges, the taskbar and desktop icons — and can be rolled into snowballs and snowmen.

## Features

- **Falling snow** over the whole screen (click-through overlay, doesn't steal focus).
- **Snow on windows** – lies on the top edge of every app window, follows the window when you move it, hidden where another window covers it.
- **Snow on the taskbar** and **on desktop icons**.
- **Transparent taskbar mode** – snow lands on the taskbar icons, grows up to a fixed height, the rest falls past the icons to the bottom of the screen.
- **Snowballs & snowmen** – scoop snow from any pile, roll it, stack 2–3 balls.

## Controls

| Action | How |
|---|---|
| Make a snowball | Hold **Ctrl+Alt**, press **LMB** on a snow pile and **drag along it**: the ball rolls and grows only while you move over snow (holding still does nothing). |
| Drop the ball | Release LMB – it falls and lands on whatever is below. |
| Build a snowman | Drop a **smaller ball** (≤ 85 % of the lower one's size) onto another ball. Up to 3 balls: head gets a face, 3 balls get a hat and arms. |
| Pick a ball up again | Ctrl+Alt+LMB on the top ball of a stack. |
| Max ball size | 52 px (`MaxR` in `Engine.cs`). Too-big balls roll off instead of stacking. |
| Transparent taskbar, snowplow, clear snow, exit | Tray icon menu. *Clear all snow* blows the snow away in a wave; *Call snowplow* sends a plow along the taskbar that clears the snow on and under the icons. |

## Build & run

Requires the [.NET 8 SDK](https://dotnet.microsoft.com/download) on Windows.

```
dotnet run -c Release
dotnet publish -c Release -r win-x64 --self-contained -p:PublishSingleFile=true
```

## Tuning

`Engine.cs`: `Deposit` (how fast snow piles up), `MaxR` (max ball size), flake count in the constructor.
`Overlay.cs` → `Scan.Run`: pile height limits (`Cap`) for windows (13 px), taskbar (9), icons (8–10).

## Known limitations

- Primary monitor only; taskbar assumed at the bottom.
- Taskbar icon positions come from UI Automation, desktop icon positions from Explorer's list view.
- Transparent taskbar uses the undocumented `SetWindowCompositionAttribute` (same trick as TranslucentTB); it is restored on exit.

## Roadmap

Multi-monitor, settings file, wind/intensity hotkeys, ice/frost on window corners, sounds.

## License

MIT
