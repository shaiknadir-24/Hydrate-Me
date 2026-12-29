using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using System;
using System.IO.Pipes;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using WinRT.Interop;
using HydrateMe.Desktop.Database;
using HydrateMe.Desktop.Services;

namespace HydrateMe.Desktop
{
    public sealed partial class MainWindow : Window
    {
        // =====================================================
        // Master Water Reminder State & Unified Timer
        // =====================================================
        public static DispatcherTimer? LiveTimer;
        public static string SelectedVideo = "boyAnimation.mp4";

        public static TimeSpan ReminderInterval = TimeSpan.FromMinutes(20);
        public static DateTime NextReminderTime;
        public static int DrinkCount = 0;

        public static bool IsPaused = false;
        public static TimeSpan TimeLeftWhenPaused = TimeSpan.Zero;
        public static bool IsOverlayOpen = false;

        // Window activity state used to pause animations & UI timers when inactive/minimized
        public static bool IsWindowActive { get; private set; } = true;
        public static event Action<bool>? ActivityStateChanged;

        private bool _isFocused = true;
        private bool _isMinimized = false;
        private CancellationTokenSource _shutdownCts = new();

        public static void SetReminderInterval(TimeSpan newInterval)
        {
            if (newInterval.TotalSeconds < 5) newInterval = TimeSpan.FromSeconds(5);
            ReminderInterval = newInterval;
            try
            {
                AppEnvironment.LocalSettings.Values["ReminderIntervalSeconds"] = (int)newInterval.TotalSeconds;
            }
            catch { }
            ResetTimer();
        }

        public static void ResetTimer(TimeSpan? customInterval = null)
        {
            var interval = customInterval ?? ReminderInterval;
            NextReminderTime = DateTime.Now.Add(interval);
            IsPaused = false;
            TimeLeftWhenPaused = TimeSpan.Zero;
        }

        public static bool IsReminderEnabled()
        {
            try
            {
                if (AppEnvironment.LocalSettings.Values["MasterEnable"] is bool enabled)
                {
                    return enabled;
                }
            }
            catch { }
            return true; // Default enabled
        }

        public static bool IsOutsideActiveHours()
        {
            try
            {
                var localSettings = AppEnvironment.LocalSettings;
                if (localSettings.Values["ActiveHoursEnabled"] is bool enabled && enabled)
                {
                    TimeSpan start = new TimeSpan(8, 0, 0);
                    if (localSettings.Values["StartHour"] is TimeSpan s) start = s;

                    TimeSpan end = new TimeSpan(22, 0, 0);
                    if (localSettings.Values["EndHour"] is TimeSpan e) end = e;

                    TimeSpan now = DateTime.Now.TimeOfDay;
                    return (start <= end) ? (now < start || now > end) : (now < start && now > end);
                }
            }
            catch { }
            return false;
        }

        // =====================================================
        // Static Instance + Navigation (for Note Reminder & Overlays)
        // =====================================================
        public static MainWindow? Instance { get; private set; }

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool SetForegroundWindow(IntPtr hWnd);

        private const int SW_RESTORE = 9;

        /// <summary>
        /// Brings the MainWindow to the foreground, restoring it if minimized.
        /// </summary>
        public static void BringToForeground()
        {
            if (Instance == null) return;
            Instance.DispatcherQueue?.TryEnqueue(() =>
            {
                try
                {
                    var hWnd = WindowNative.GetWindowHandle(Instance);
                    ShowWindow(hWnd, SW_RESTORE);
                    SetForegroundWindow(hWnd);
                    Instance.Activate();
                }
                catch { }
            });
        }

        /// <summary>
        /// Brings MainWindow to foreground and navigates to NoteReminderPage.
        /// Optionally opens a specific reminder in edit mode.
        /// </summary>
        public static void NavigateToNoteReminder(string? editReminderId = null)
        {
            if (Instance == null) return;

            Instance.DispatcherQueue?.TryEnqueue(() =>
            {
                BringToForeground();
                Instance.ContentFrame.Navigate(typeof(NoteReminderPage), editReminderId);

                // Update the selected NavigationView item
                foreach (var item in Instance.NavView.MenuItems)
                {
                    if (item is NavigationViewItem navItem && navItem.Tag?.ToString() == "NoteReminder")
                    {
                        Instance.NavView.SelectedItem = navItem;
                        break;
                    }
                }
            });
        }

        // =====================================================
        // Constructor
        // =====================================================
        public MainWindow()
        {
            App.Log("MainWindow constructor entered");
            Instance = this;
            this.InitializeComponent();
            App.Log("MainWindow InitializeComponent finished");

            try
            {
                string iconPath = System.IO.Path.Combine(System.AppContext.BaseDirectory, "Assets", "app_icon.ico");
                if (System.IO.File.Exists(iconPath))
                {
                    this.AppWindow.SetIcon(iconPath);
                }
            }
            catch { }

            // Load saved reminder interval (default to 20 mins if unset)
            try
            {
                if (AppEnvironment.LocalSettings.Values["ReminderIntervalSeconds"] is int savedSec && savedSec >= 5)
                {
                    ReminderInterval = TimeSpan.FromSeconds(savedSec);
                }
                else
                {
                    ReminderInterval = TimeSpan.FromMinutes(20);
                }
            }
            catch
            {
                ReminderInterval = TimeSpan.FromMinutes(20);
            }

            // Load today's drink count from SQLite
            try
            {
                DrinkCount = DatabaseService.Instance.GetTodayIntakeCount();
            }
            catch { }

            NextReminderTime = DateTime.Now.Add(ReminderInterval);

            // Track window activation & minimize state to pause UI animations/timers when idle
            this.Activated += MainWindow_Activated;
            this.Closed += MainWindow_Closed;
            try
            {
                this.AppWindow.Changed += AppWindow_Changed;
            }
            catch { }

            // 1-second Master Clock: lightweight timestamp check (keeps reminders accurate even when minimized)
            LiveTimer = new DispatcherTimer();
            LiveTimer.Interval = TimeSpan.FromSeconds(1);
            LiveTimer.Tick += LiveTimer_Tick;
            if (IsReminderEnabled())
            {
                LiveTimer.Start();
            }

            StartPipeServer(_shutdownCts.Token);
            StartShowWindowListener(_shutdownCts.Token);

            // Initialize Note Reminder Scheduler
            NoteReminderScheduler.Instance.Initialize(this.DispatcherQueue);

            // Configure Windows Startup on boot (default enabled, single registry entry)
            try
            {
                if (AppEnvironment.LocalSettings.Values["AutoStartWithWindows"] is bool userPref)
                {
                    StartupService.SetAutoStart(userPref);
                }
                else
                {
                    StartupService.SetAutoStart(true);
                    AppEnvironment.LocalSettings.Values["AutoStartWithWindows"] = true;
                }
            }
            catch { }
        }

        private void MainWindow_Activated(object sender, WindowActivatedEventArgs args)
        {
            _isFocused = args.WindowActivationState != WindowActivationState.Deactivated;
            UpdateWindowActivityState();
        }

        private void AppWindow_Changed(AppWindow sender, AppWindowChangedEventArgs args)
        {
            try
            {
                if (sender.Presenter is OverlappedPresenter presenter)
                {
                    bool minimized = presenter.State == OverlappedPresenterState.Minimized;
                    if (_isMinimized != minimized)
                    {
                        _isMinimized = minimized;
                        UpdateWindowActivityState();
                    }
                }
            }
            catch { }
        }

        private void UpdateWindowActivityState()
        {
            bool active = _isFocused && !_isMinimized;
            if (IsWindowActive == active) return;
            IsWindowActive = active;
            ActivityStateChanged?.Invoke(active);
        }

        private void MainWindow_Closed(object sender, WindowEventArgs args)
        {
            IsWindowActive = false;
            ActivityStateChanged?.Invoke(false);

            try
            {
                _shutdownCts.Cancel();
                _shutdownCts.Dispose();
            }
            catch { }

            if (LiveTimer != null)
            {
                LiveTimer.Stop();
                LiveTimer.Tick -= LiveTimer_Tick;
            }

            try
            {
                this.Activated -= MainWindow_Activated;
                this.AppWindow.Changed -= AppWindow_Changed;
            }
            catch { }

            NoteReminderScheduler.Instance.Dispose();
            SoundService.StopTestSound();
        }

        private void StartShowWindowListener(CancellationToken cancellationToken)
        {
            var showEvent = Program.ShowWindowEvent;
            if (showEvent == null) return;

            Task.Run(() =>
            {
                var waitHandles = new WaitHandle[] { showEvent, cancellationToken.WaitHandle };
                while (!cancellationToken.IsCancellationRequested)
                {
                    try
                    {
                        int signaled = WaitHandle.WaitAny(waitHandles);
                        if (signaled == 0)
                        {
                            BringToForeground();
                        }
                        else
                        {
                            break;
                        }
                    }
                    catch
                    {
                        break;
                    }
                }
            }, cancellationToken);
        }

        // =====================================================
        // Pipe Server (Named Pipe for Browser Extension Sync)
        // =====================================================
        private void StartPipeServer(CancellationToken cancellationToken)
        {
            Task.Run(async () =>
            {
                while (!cancellationToken.IsCancellationRequested)
                {
                    try
                    {
                        using (var pipeServer = new NamedPipeServerStream(
                            "HydrateMePipe", 
                            PipeDirection.InOut, 
                            NamedPipeServerStream.MaxAllowedServerInstances, 
                            PipeTransmissionMode.Byte, 
                            PipeOptions.Asynchronous))
                        {
                            await pipeServer.WaitForConnectionAsync(cancellationToken);

                            while (pipeServer.IsConnected && !cancellationToken.IsCancellationRequested)
                            {
                                try
                                {
                                    byte[] lengthBytes = new byte[4];
                                    int read = await pipeServer.ReadAsync(lengthBytes, 0, 4, cancellationToken);
                                    if (read == 0) break;

                                    int length = BitConverter.ToInt32(lengthBytes, 0);
                                    if (length <= 0 || length > 1024 * 64) break;

                                    byte[] buffer = new byte[length];
                                    int totalRead = 0;
                                    while (totalRead < length)
                                    {
                                        int chunk = await pipeServer.ReadAsync(buffer, totalRead, length - totalRead, cancellationToken);
                                        if (chunk == 0) break;
                                        totalRead += chunk;
                                    }
                                    if (totalRead < length) break;

                                    string msg = System.Text.Encoding.UTF8.GetString(buffer);

                                    if (msg.Contains("drank_water"))
                                    {
                                        DispatcherQueue?.TryEnqueue(() => { 
                                            DrinkCount++; 
                                            ResetTimer();
                                        });
                                    }
                                    else if (msg.Contains("toggle_session"))
                                    {
                                        DispatcherQueue?.TryEnqueue(() => {
                                            if (IsPaused)
                                            {
                                                IsPaused = false;
                                                if (TimeLeftWhenPaused.TotalSeconds <= 0) TimeLeftWhenPaused = ReminderInterval;
                                                NextReminderTime = DateTime.Now.Add(TimeLeftWhenPaused);
                                            }
                                            else
                                            {
                                                IsPaused = true;
                                                TimeLeftWhenPaused = NextReminderTime - DateTime.Now;
                                            }
                                        });
                                    }

                                    long msLeft = 0;
                                    if (!IsPaused)
                                    {
                                        msLeft = (long)(NextReminderTime - DateTime.Now).TotalMilliseconds;
                                        if (msLeft < 0) msLeft = 0;
                                    }
                                    else
                                    {
                                        msLeft = (long)TimeLeftWhenPaused.TotalMilliseconds;
                                    }

                                    string reply = $"{{\"action\":\"sync_data\",\"next\":{msLeft},\"count\":{DrinkCount}}}";
                                    byte[] replyBytes = System.Text.Encoding.UTF8.GetBytes(reply);
                                    byte[] replyLen = BitConverter.GetBytes(replyBytes.Length);

                                    await pipeServer.WriteAsync(replyLen, 0, 4, cancellationToken);
                                    await pipeServer.WriteAsync(replyBytes, 0, replyBytes.Length, cancellationToken);
                                    await pipeServer.FlushAsync(cancellationToken);
                                }
                                catch (OperationCanceledException) { return; }
                                catch { break; }
                            }
                        }
                    }
                    catch (OperationCanceledException)
                    {
                        return;
                    }
                    catch
                    {
                        // Delay before retrying pipe server in case of temporary system lock
                        try { await Task.Delay(2000, cancellationToken); } catch (OperationCanceledException) { return; }
                    }
                }
            }, cancellationToken);
        }

        // =====================================================
        // Master Timer Tick (1-second precision)
        // =====================================================
        private void LiveTimer_Tick(object? sender, object e)
        {
            if (!IsReminderEnabled() || IsPaused || IsOverlayOpen || IsOutsideActiveHours()) return;

            // Trigger overlay ONLY when the timer hits 00:00!
            if (DateTime.Now >= NextReminderTime)
            {
                IsOverlayOpen = true;
                OverlayWindow overlay = new OverlayWindow();
                overlay.Closed += (s, args) =>
                {
                    IsOverlayOpen = false;
                    // If overlay was closed without action, reset next cycle
                    if (DateTime.Now >= NextReminderTime)
                    {
                        ResetTimer();
                    }
                };
                overlay.Activate();
            }
        }

        // =====================================================
        // Navigation (existing + NoteReminder case)
        // =====================================================
        private void NavView_Loaded(object sender, RoutedEventArgs e)
        {
            NavView.SelectedItem = NavView.MenuItems[0];
            ContentFrame.Navigate(typeof(DashboardPage));
        }

        private void NavView_SelectionChanged(NavigationView sender, NavigationViewSelectionChangedEventArgs args)
        {
            if (args.SelectedItem is NavigationViewItem item && item.Tag != null)
            {
                switch (item.Tag.ToString())
                {
                    case "Dashboard": ContentFrame.Navigate(typeof(DashboardPage)); break;
                    case "Garden": ContentFrame.Navigate(typeof(GardenPage)); break;
                    case "NoteReminder": ContentFrame.Navigate(typeof(NoteReminderPage)); break;
                    case "History": ContentFrame.Navigate(typeof(HistoryPage)); break;
                    case "Animations": ContentFrame.Navigate(typeof(AnimationsPage)); break;
                    case "Reminders":
                    case "ReminderSettings":
                        ContentFrame.Navigate(typeof(SettingsPage)); 
                        break;
                    case "Settings":
                    case "NormalSettings":
                        ContentFrame.Navigate(typeof(NormalSettingsPage)); 
                        break;
                }
            }
        }
    }
}
