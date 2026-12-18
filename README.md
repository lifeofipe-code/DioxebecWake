<p align="center"><img src="store-assets/banner.png" alt="Dioxebec Wake" width="800"></p>

# Dioxebec Wake

**Keep your PC awake.** A tiny floating widget for Windows with two switches:

- **Keep PC awake** stops Windows from going to sleep and from turning off the screen.
- **Turn off screen** switches the display off while the PC keeps running. Move the mouse or press a key to turn it back on.

<p align="center"><img src="store-assets/screenshots/1-keep-awake.png" width="720"></p>

## Features

- Sits in the bottom-right corner above the taskbar and stays on top. Clicking it never steals focus.
- **Drag** it anywhere and **resize** it from any corner (or Ctrl + mouse wheel).
- Three views: **Full**, **Buttons only** (just the two switches) and **Minimized** (a small tab on the taskbar with a status dot, open and exit buttons; drag it left or right to move it out of the way).
- Tray icon with Show/Hide, Collapse, Minimize, Reset size and position, Start with Windows and Exit.
- Remembers its position, size, view and your Keep awake choice.
- No admin rights, no internet, no data collected. Under 1 MB.

<p align="center"><img src="store-assets/screenshots/2-views.png" width="720"></p>

## Install

Download **DioxebecWakeSetup.exe** from the [latest release](../../releases/latest) and run it, or get it from the Microsoft Store.

It installs for the current user only (no admin prompt) into `%LOCALAPPDATA%\Programs\Dioxebec Wake`, adds a Start Menu shortcut and an entry in **Settings → Apps** for uninstalling.

Command line:

| Command | What it does |
|---|---|
| `DioxebecWakeSetup.exe /S` | Silent install (also `/quiet`, `/silent`). Exit code 0 means success. |
| `DioxebecWakeSetup.exe /S /autostart` | Silent install and start with Windows. |
| `DioxebecWake.exe /uninstall` | Uninstall (with confirmation). |
| `DioxebecWake.exe /uninstall /S` | Silent uninstall. |

Requires Windows 10 or 11 (uses the .NET Framework 4.x that comes with Windows).

## Build from source

No extra tools needed. The build uses the C# compiler that ships with Windows.

```powershell
.\build.ps1          # -> dist\DioxebecWakeSetup.exe and dist\SHA256SUMS.txt
.\make-assets.ps1    # -> store-assets\ (Store logos and screenshots, rendered from the app's own drawing code)
```

To sign the binaries, set `SIGN_CERT_THUMBPRINT` (or `SIGN_PFX` and `SIGN_PFX_PASSWORD`) before running `build.ps1`. Signing needs `signtool.exe` from the Windows SDK.

| Path | Contents |
|---|---|
| `src/DioxebecWake.cs` | App entry point, settings, uninstaller |
| `src/Widget.cs` | The widget, Keep awake and Turn off screen |
| `src/Setup.cs` | Installation wizard and silent installer |
| `src/Shared.cs` | Theme colours, drawing helpers, logo |
| `src/IconGen.cs` | Build tool: makes the .ico from `assets/logo.png` |
| `src/AssetGen.cs` | Build tool: renders Store images |

## How it works

Keep awake uses the Windows `SetThreadExecutionState` API (`ES_SYSTEM_REQUIRED | ES_DISPLAY_REQUIRED`), the same mechanism video players use. When you turn it off or exit the app, Windows goes back to its normal sleep settings. Nothing is changed in your power plan.

Turn off screen sends the standard `SC_MONITORPOWER` command to switch the display off and keeps only `ES_SYSTEM_REQUIRED`, so the PC stays awake. Windows turns the display back on at the next mouse move or key press, and the app flips the switch back off when it sees the display come back.

## Privacy

Dioxebec Wake does not collect, store or send any personal information. See [PRIVACY.md](PRIVACY.md).

## License

Code: [MIT](LICENSE). The Dioxebec name and logo are not covered by the MIT license.
