# Hydrate Me 💧

A lightweight **Windows desktop hydration reminder** app built with **WinUI 3, C# / .NET 8, XAML, and SQLite**.

Stay hydrated with customizable popup reminders, an animated **Hydration Body** progress tracker, scheduled **Note Reminders**, sound/volume controls, and optional **Chrome & Edge** browser extensions.

---

## Download & Install (Windows 10 / 11, 64-bit)

👉 **[Download `HydrateMe_Setup.exe` from Releases](https://github.com/shaiknadir-24/Hydrate-Me/releases/latest)**

1. Download **`HydrateMe_Setup.exe`** from the latest release.
2. Double-click the installer and follow the setup wizard.
   - *Windows SmartScreen note:* Because this is an indie app without a paid EV code-signing certificate, Windows may show *"Windows protected your PC"*. Click **More info** → **Run anyway**.
3. No Visual Studio or .NET runtime installation is required — everything is bundled inside the installer.

---

## Features

- **Hydration Body Visualization** — Transparent gender-neutral human silhouette that fills smoothly from feet to head with gentle animated water waves based on your real daily SQLite intake.
- **Smart Water Reminders** — Customizable reminder intervals, active/quiet hours, Pause/Resume controls, and animated reminder popups (Quick Log 250 ml, Custom Amount, or Snooze 5 min).
- **Note Reminders** — Schedule personal note alerts with date/time, countdowns, popup notifications, and sound chimes.
- **Sound Control** — Dedicated dashboard card to mute/unmute alerts, adjust volume (0–100%), and preview reminder sounds.
- **History & Local SQLite Storage** — All hydration logs and notes stay privately on your computer in `%LocalAppData%\HydrateMe\`.
- **Single-Instance & Low Resource Usage** — Prevents duplicate instances on Windows startup, disposes media handles cleanly when popups close, and pauses UI animations/timers automatically when minimized or unfocused.
- **Optional Browser Extensions** — Unpacked extensions included for Microsoft Edge (`BrowserExtension/edge`) and Google Chrome (`BrowserExtension/chrome`).

---

## Optional: Browser Extension Setup

1. Open `edge://extensions/` (Edge) or `chrome://extensions/` (Chrome).
2. Enable **Developer mode**.
3. Click **Load unpacked** and select `BrowserExtension/edge` or `BrowserExtension/chrome`.

---

## Build from Source

**Requirements:** Windows 10/11, [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0), and (optionally) [Inno Setup 6](https://jrsoftware.org/isdl.php) to build the installer.

```powershell
# Restore & publish self-contained x64 Release build
dotnet publish WindowsApp\HydrateMe.Desktop.csproj -c Release -r win-x64 --self-contained true -p:WindowsPackageType=None
```

To generate `Output\HydrateMe_Setup.exe`, open [HydrateMe_Installer.iss](HydrateMe_Installer.iss) in **Inno Setup** and compile (**F9**).

---

## Project Structure

- `WindowsApp/` — Main WinUI 3 desktop application (`HydrateMe.Desktop`)
- `BrowserExtension/` — Chrome & Edge extensions
- `NativeHost/` & `HydrateMe.NativeHost/` — Native messaging bridge files
- `Documentation/` — Architecture and setup notes
- `HydrateMe_Installer.iss` — Inno Setup installer script
