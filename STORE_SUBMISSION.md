# Microsoft Store submission – Dioxebec Wake 1.2.0

Copy-paste values for Partner Center (product ID 9P40FMJNCR8L). This product is an
**MSIX** product: you upload `store\DioxebecWake_1.3.1.0_x64.msix`. The Store signs MSIX
packages itself, so no code-signing certificate is needed. (The GitHub release keeps the
EXE installer with the wizard.)

## 0. Before you submit

1. Copy **Package/Identity/Name**, **Package/Identity/Publisher** and
   **Package/Properties/PublisherDisplayName** from **Product management > Product Identity**
   into `msix\identity.psd1`.
2. Build the package:
   ```powershell
   .\make-msix.ps1
   ```
3. For each Store update, raise `Version` in `msix\identity.psd1` (1.2.1.0, 1.3.0.0, ...;
   the last number must stay 0).

## 1. Pricing and availability

- Price: **Free**
- Markets: all (default)
- Visibility: Public

## 2. Properties

- Category: **Utilities + tools**
- Subcategory: leave empty (neither "Backup + manage" nor "File managers" fits)
- Secondary category: **Productivity**
- Personal information question: **No**
- Privacy policy URL: link to `PRIVACY.md` in the GitHub repo, e.g.
  `https://github.com/lifeofipe-code/DioxebecWake/blob/main/PRIVACY.md`
- Website: `https://dioxebec.com/`
- Support contact: your support email or the repo's Issues page
- Product declarations: leave defaults

## 3. Age ratings (IARC questionnaire)

Category: **Utility / productivity app**. Answer **No** to every question (no violence,
no user-generated content, no sharing of location or personal info, no purchases, no
unrestricted internet, no chat). Expected rating: **Everyone / 3+**.

## 4. Packages

1. Delete any earlier upload first.
2. Drag `store\DioxebecWake_1.3.1.0_x64.msix` onto the upload box.
3. Device family availability: tick **Windows 10/11 Desktop** only.

## Submission options – restricted capability

Paste this into "Why do you need the runFullTrust capability":
```
Dioxebec Wake is a Win32 desktop app (.NET Framework) packaged as MSIX. runFullTrust is required to run its desktop executable. It shows an always-on-top widget and a tray icon, calls the Windows SetThreadExecutionState API to keep the PC awake, and can turn the display off (SC_MONITORPOWER) while the PC stays awake. The app does not access the network, files or any user data.
```

The Store version starts with Windows only if the user enables it in
**Settings > Apps > Startup** (the tray menu's "Start with Windows..." opens that page).

## 5. Store listing (English)

**Product name**
```
Dioxebec Wake
```

**Short description**
```
Keep your PC awake with one switch, or turn the screen off while it keeps running.
```

**Description**
```
Dioxebec Wake keeps your PC awake with one switch.

A small widget sits above the taskbar with two switches:

• Keep PC awake – stops Windows from sleeping or turning off the screen. Great for downloads, renders and presentations.

• Turn off screen – switches the display off while the PC keeps running. Move the mouse or press a key to turn it back on.

Drag it anywhere, resize it, or collapse it to just the switches. No ads, no tracking, no data collected.
```

**What's new in this version**
```
• New "Turn off screen" switch: display off, PC stays awake
• Collapse the widget to just the two switches, or minimize it to a small tab on the taskbar that you can slide out of the way
• Resize the widget from any corner or with Ctrl + mouse wheel
• Close button in the widget
```

**Product features** (one per line in Partner Center)
```
Keep your PC from sleeping with one switch
Turn the screen off while the PC stays awake
Floating widget that stays on top
Drag, resize, collapse or minimize the widget
Tray icon controls
Optional start with Windows
No ads, no tracking, no data collected
```

**Search terms** (max 7)
```
keep awake
prevent sleep
caffeine
stay awake
no sleep
screen off
turn off screen
```

**Copyright and trademark info**
```
© 2026 dioXebec
```

**Screenshots** (Desktop) – upload in this order from `store-assets\screenshots\`:
1. `1-keep-awake.png` – "Keep your PC awake with one switch"
2. `2-views.png` – "Full, buttons only, or tiny"
3. `3-screen-off.png` – "Screen off, PC on"

(`4-install.png` shows the GitHub installer, which Store customers never see – leave it out.)

**Store display images** – from `store-assets\store-art\`:

| Partner Center slot | File |
|---|---|
| 1:1 App tile icon 300 x 300 | `app-tile-300x300.png` |
| 1:1 150 x 150 | `app-tile-150x150.png` |
| 1:1 71 x 71 | `app-tile-71x71.png` |
| 2:3 Poster art (optional) | `poster-art-1440x2160.png` |
| 1:1 Box art (optional) | `box-art-2160x2160.png` |
| 16:9 Super hero art (optional) | `hero-art-3840x2160.png` |

## 6. Notes for certification (optional)

```
Free utility. After launch, a widget appears in the bottom-right corner of the screen. "Keep PC awake" prevents sleep via SetThreadExecutionState. "Turn off screen" turns the display off while the PC stays awake; move the mouse or press a key to turn it back on. No network access, no account, no data collection.
```
