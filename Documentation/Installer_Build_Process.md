# Hydrate Me - Build & Installation Guide

## 1. The Build Process
Now that all the C# and XAML code is completely organized in the `WindowsApp/` folder, the final step to create the distributable `.exe` is to compile the code.

Because this is a native WinUI 3 application, it should be built using the `.NET 8 SDK`.

**Terminal Command:**
```powershell
cd WindowsApp
dotnet publish -c Release -r win-x64 --self-contained true
```
This command compiles the entire Windows application into a single folder containing your `.exe` and all its required `.dll` dependencies. It is now completely portable and ready to be packaged!

## 2. Creating the Windows Installer
To distribute this app to other users, you need a standard Windows Installer (`.exe` or `.msi`). The easiest way to achieve this is using **Inno Setup**, a free, industry-standard Windows installer creator.

Here is the blueprint for your `HydrateMe_Installer.iss` script that satisfies all your installation requirements:

```pascal
[Setup]
AppName=Hydrate Me
AppVersion=1.0.0
DefaultDirName={pf}\HydrateMe
DefaultGroupName=Hydrate Me
OutputBaseFilename=HydrateMe_Setup
UninstallDisplayIcon={app}\HydrateMe.Desktop.exe

[Files]
; Install the compiled Windows App files
Source: "WindowsApp\bin\Release\net8.0-windows10.0.19041.0\win-x64\publish\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs
; Copy the Native Messaging Manifest
Source: "WindowsApp\NativeMessaging\com.hydrateme.desktop.json"; DestDir: "{app}\NativeMessaging"

[Registry]
; 1. Register Native Messaging Host for Google Chrome
Root: HKCU; Subkey: "Software\Google\Chrome\NativeMessagingHosts\com.hydrateme.desktop"; ValueType: string; ValueData: "{app}\NativeMessaging\com.hydrateme.desktop.json"; Flags: uninsdeletekey

; 2. Register Native Messaging Host for Microsoft Edge
Root: HKCU; Subkey: "Software\Microsoft\Edge\NativeMessagingHosts\com.hydrateme.desktop"; ValueType: string; ValueData: "{app}\NativeMessaging\com.hydrateme.desktop.json"; Flags: uninsdeletekey

; 3. Create Windows Startup Configuration (Runs hidden)
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Run"; ValueType: string; ValueName: "HydrateMe"; ValueData: """{app}\HydrateMe.Desktop.exe"" --hidden"; Flags: uninsdeletevalue

[Icons]
; Create Start Menu Shortcut
Name: "{group}\Hydrate Me"; Filename: "{app}\HydrateMe.Desktop.exe"
; Create Desktop Shortcut (Optional)
Name: "{userdesktop}\Hydrate Me"; Filename: "{app}\HydrateMe.Desktop.exe"; Tasks: desktopicon

[Tasks]
Name: "desktopicon"; Description: "Create a &desktop shortcut"; GroupDescription: "Additional icons:"
```

### What this installer does:
1. Installs the `HydrateMe.Desktop.exe` into `C:\Program Files\`.
2. Automatically adds the Registry keys for **Chrome** and **Edge** so they can talk to the background engine instantly.
3. Automatically sets up the **Windows Startup** Registry key so the app boots silently in the background on startup.
4. Creates a Start Menu and Desktop shortcut.
5. Deletes all registry keys and files cleanly if the user ever Uninstalls.
