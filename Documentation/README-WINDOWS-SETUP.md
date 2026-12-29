# Hydrate Me - Windows Ecosystem Setup Guide

Because you need to install Visual Studio 2022 to compile the native Windows ecosystem, I have pre-written the essential C# logic and modified the Chrome Extension to be ready. 

Once you install Visual Studio 2022, follow these steps to build the ecosystem!

## Step 1: Install Visual Studio
1. Download **Visual Studio 2022 Community**.
2. During installation, check **.NET desktop development**.
3. On the right-side Installation details panel, ensure **Windows App SDK C# Templates** is checked.

## Step 2: Compile the Native Messaging Host (The Bridge)
1. Open the `HydrateMe.NativeHost` folder in Visual Studio or VS Code.
2. Build the project to generate the `.exe` file.
3. Chrome and Edge require a registry key to know this `.exe` exists.
   - Open Command Prompt as Administrator and run for **Chrome**:
   ```cmd
   REG ADD "HKCU\Software\Google\Chrome\NativeMessagingHosts\com.hydrateme.desktop" /ve /t REG_SZ /d "C:\Users\shaiknadir\OneDrive\Desktop\Water Reminder\com.hydrateme.desktop.json" /f
   ```
   - Run for **Microsoft Edge**:
   ```cmd
   REG ADD "HKCU\Software\Microsoft\Edge\NativeMessagingHosts\com.hydrateme.desktop" /ve /t REG_SZ /d "C:\Users\shaiknadir\OneDrive\Desktop\Water Reminder\com.hydrateme.desktop.json" /f
   ```

## Step 3: Create the WinUI 3 App (The Brain)
1. Open Visual Studio 2022 -> **Create a new project**.
2. Search for **Blank App, Packaged (WinUI 3 in Desktop)**.
3. Name it `HydrateMe.Desktop`.
4. Copy the code from `HydrateMe.Desktop\CoreEngine.cs` (which I just generated for you) into this new project.
5. In your `App.xaml.cs` or `MainWindow.xaml.cs`, call the engine when the app starts:
   ```csharp
   var engine = new CoreEngine();
   engine.Start();
   ```
6. Install the required NuGet packages via Visual Studio:
   - `Microsoft.Data.Sqlite`
   - `Microsoft.Windows.AppNotifications.Builder`

## How it works now
- When you open Chrome, the extension automatically connects to `HydrateMe.NativeHost.exe`.
- `HydrateMe.NativeHost.exe` connects to your WinUI 3 app via Named Pipes.
- When your WinUI 3 timer hits 0, it sends a native Windows Notification (so you see it over MS Word) AND it commands Chrome to play the Spiderman animation!
