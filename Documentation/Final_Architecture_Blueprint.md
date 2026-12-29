# Hydrate Me - Native Ecosystem Architecture (V2)

## 1. Offline-First Design (Version 1 Core)
The primary directive of Hydrate Me is to function flawlessly **without an internet connection**. 
The entire ecosystem runs locally on the user's machine:
- **Timer & Reminders**: Handled natively by `CoreEngine.cs` using Windows threading.
- **Animations & Overlay**: Rendered natively by `OverlayWindow.xaml` over any application (Word, Excel, Netflix).
- **Dashboard & Statistics**: Driven by WinUI 3 XAML.
- **Database**: `HydrationRepository` uses a local SQLite file (`HydrateMe_Local.db`) to ensure the user never loses history, even if Chrome/Edge is uninstalled or closed.
- **System Tray**: Bound to the native Windows shell (explorer.exe).
- **Chrome/Edge Communication**: Powered by the Native Messaging Host (`com.hydrateme.desktop`), which uses highly-secure local Standard I/O pipes—requiring zero network or localhost port polling.

## 2. Cloud-Ready Architecture (Future-Proofing for Firebase)
While Version 1 is strictly offline, the architecture is specifically prepared for an easy Firebase integration in Version 2.

### Data Model Design
If we used auto-incrementing SQL IDs (1, 2, 3), syncing offline data to the cloud later would cause massive ID collisions across different devices. 
To prevent this, the data models (`DataModels.cs`) use:
1. **UUIDs (GUIDs)**: Every `WaterIntake` log generates a globally unique string ID immediately.
2. **Unix Epoch Timestamps**: Universal long integers that bypass messy time-zone parsing issues.

### The DAL (Data Access Layer) Abstraction
Currently, the UI only talks to the `DatabaseService` class. It has no idea that SQLite is running underneath. 
When Firebase is added later, you simply implement a synchronization method inside `DatabaseService` that runs quietly in the background:
```csharp
// Conceptual Future Code
public async Task SyncWithFirebaseAsync()
{
    var unsyncedLogs = SQLite.GetUnsyncedLogs();
    await FirebaseApp.Firestore.Collection("water_intake").Add(unsyncedLogs);
    SQLite.MarkAsSynced(unsyncedLogs);
}
```
Because of this abstraction layer, **Firebase will never be mandatory for the core app to function.** The app will always read/write locally instantly, and sync quietly when the internet is available!
