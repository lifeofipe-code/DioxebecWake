# Microsoft Store submission – Dioxebec Wake 1.2.0

Copy-paste values for Partner Center (product ID 9P40FMJNCR8L). The Store hosts an
EXE app by linking to your installer, so publish the GitHub release **first**.

## 0. Before you submit

1. **Sign the installer.** The Store requires the installer and the app inside it to be
   signed with a code-signing certificate from a certificate authority in the Microsoft
   Trusted Root Program. Unsigned EXEs are rejected. Options:
   - **Azure Trusted Signing** (cheapest; monthly subscription, identity check by Microsoft), or
   - an OV/EV code-signing certificate from a CA such as DigiCert, Sectigo or SSL.com.

   Then build signed:
   ```powershell
   $env:SIGN_CERT_THUMBPRINT = "<your certificate thumbprint>"
   .\build.ps1
   ```
   (For Azure Trusted Signing, sign `obj\DioxebecWake.exe` and then `dist\DioxebecWakeSetup.exe` with their signtool
   command, or ask Claude to adapt `Invoke-Sign` in `build.ps1`.)
2. **Create GitHub release `v1.2.0`** and attach `dist\DioxebecWakeSetup.exe` (and `dist\SHA256SUMS.txt`).
   Its download link is your Store package URL. Never replace the file in an existing release:
   for a new version, make a new release (v1.2.1, …) and update the URL in Partner Center.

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
- Product declarations: no special hardware, no restricted capabilities

## 3. Age ratings (IARC questionnaire)

Category: **Utility / productivity app**. Answer **No** to every question (no violence,
no user-generated content, no sharing of location or personal info, no purchases, no
unrestricted internet, no chat). Expected rating: **Everyone / 3+**.

## 4. Packages

| Field | Value |
|---|---|
| Package URL | `https://github.com/lifeofipe-code/DioxebecWake/releases/download/v1.2.0/DioxebecWakeSetup.exe` |
| Architecture | **x64** (the app is .NET Framework AnyCPU, so it also runs on x86 and Arm64; add those if Partner Center offers them) |
| App type | **EXE** |
| Installer parameters / silent switch | `/S` |
| Language | English (United States) |

Return codes: the installer returns **0 = success** and **1 = install failed**.
Keep 0 as success, map 1 to the generic "Installation failure" scenario, and leave the
other default codes as they are (the installer never returns them).

The installer is per-user (no admin rights), closes a running copy before upgrading,
creates a Start Menu shortcut and registers an uninstaller in **Settings → Apps**
(`QuietUninstallString` = `DioxebecWake.exe /uninstall /S`).

## 5. Store listing (English)

**Product name**
```
Dioxebec Wake
```

**Short description**
```
Keep your PC awake with one switch, or black out the screen while it keeps running.
```

**Description**
```
Dioxebec Wake keeps your Windows PC awake with one switch.

A small widget sits in the bottom-right corner, above the taskbar, with two switches:

• Keep PC awake – stops Windows from going to sleep and from turning off the screen. Perfect for long downloads, renders, backups, presentations or remote sessions.

• Black screen – turns every monitor black while your PC keeps running. Your mouse pointer and the widget stay visible, and one click anywhere brings the screen back. Moving the mouse or typing won't wake it by accident.

Make it yours:
• Drag the widget anywhere on screen
• Resize it from any corner, or with Ctrl + mouse wheel
• Collapse it to just the two switches, or minimize it to a tiny logo button
• Control everything from the tray icon
• Optionally start it with Windows

Light and private:
• No admin rights needed
• No internet connection, no ads, no tracking, no data collected
• Uses the standard Windows power API, so your power plan is never changed. Turn it off or close the app and Windows goes back to normal.
```

**What's new in this version**
```
• New "buttons only" view: collapse the widget to just the two switches
• Minimize the widget to a small logo button with a status dot
• Resize the widget from any corner or with Ctrl + mouse wheel
• Close button in the widget
• Black screen now wakes only on a mouse click, not on mouse movement
```

**Product features** (one per line in Partner Center)
```
Keep your PC from sleeping with one switch
Black screen mode: display off, PC stays on
Click anywhere to wake the screen
Floating widget that stays on top
Drag, resize, collapse or minimize the widget
Tray icon controls
Optional start with Windows
No admin rights, no internet, no data collected
```

**Search terms** (max 7)
```
keep awake
prevent sleep
caffeine
stay awake
no sleep
screen off
black screen
```

**Copyright and trademark info**
```
© 2026 dioXebec
```

**Screenshots** (Desktop) – upload in this order from `store-assets\screenshots\`:
1. `1-keep-awake.png` – "Keep your PC awake with one switch"
2. `2-views.png` – "Full, buttons only, or tiny"
3. `3-black-screen.png` – "Black screen: display dark, PC on"
4. `4-install.png` – "Quick install, no admin rights"

**Store logos** – from `store-assets\store-art\`:

| Partner Center slot | File |
|---|---|
| 1:1 Box art / Store logo | `box-art-2160x2160.png` (also `box-art-1080x1080.png`, `box-art-300x300.png`) |
| 2:3 Poster art | `poster-art-1440x2160.png` |
| 16:9 Super hero art | `hero-art-3840x2160.png` |

## 6. Submission options

Notes for certification (optional but helps):
```
Free utility. The installer is a per-user EXE that supports silent install with /S.
After install, a widget appears in the bottom-right corner of the screen. "Keep PC awake" prevents sleep
via SetThreadExecutionState. "Black screen" shows a black full-screen window; click anywhere to exit it.
Uninstall from Settings > Apps. No network access, no account, no data collection.
```
