using System;
using System.IO;
using System.Threading;
using Microsoft.UI.Xaml;

namespace HydrateMe.Desktop
{
    public static class Program
    {
        private const string MutexName = @"Local\HydrateMe.Desktop.SingleInstance";
        private const string ShowEventName = @"Local\HydrateMe.Desktop.ShowWindow";

        public static EventWaitHandle? ShowWindowEvent { get; private set; }

#if DEBUG
        private const string LogPath = @"C:\Users\shaiknadir\app_debug.log";
#endif

        [STAThread]
        static void Main(string[] args)
        {
            using var singleInstanceMutex = new Mutex(true, MutexName, out bool createdNew);
            if (!createdNew)
            {
                // Another instance is already running — ask it to show its window and exit.
                try
                {
                    if (EventWaitHandle.TryOpenExisting(ShowEventName, out var existingEvent))
                    {
                        using (existingEvent)
                        {
                            existingEvent.Set();
                        }
                    }
                }
                catch { }
                return;
            }

            try
            {
                ShowWindowEvent = new EventWaitHandle(false, EventResetMode.AutoReset, ShowEventName);
            }
            catch { }

#if DEBUG
            try { File.AppendAllText(LogPath, $"[{DateTime.Now:HH:mm:ss.fff}] Program.Main started\r\n"); } catch { }

            AppDomain.CurrentDomain.UnhandledException += (s, e) =>
            {
                try { File.AppendAllText(LogPath, $"[{DateTime.Now:HH:mm:ss.fff}] [APPDOMAIN CRASH] {e.ExceptionObject}\r\n"); } catch { }
            };
#endif

            try
            {
                WinRT.ComWrappersSupport.InitializeComWrappers();
#if DEBUG
                try { File.AppendAllText(LogPath, $"[{DateTime.Now:HH:mm:ss.fff}] ComWrappers initialized\r\n"); } catch { }
#endif

                Application.Start((p) =>
                {
#if DEBUG
                    try { File.AppendAllText(LogPath, $"[{DateTime.Now:HH:mm:ss.fff}] Application.Start callback\r\n"); } catch { }
#endif
                    var context = new Microsoft.UI.Dispatching.DispatcherQueueSynchronizationContext(Microsoft.UI.Dispatching.DispatcherQueue.GetForCurrentThread());
                    SynchronizationContext.SetSynchronizationContext(context);
                    new App();
                });
            }
            catch (Exception ex)
            {
#if DEBUG
                try { File.AppendAllText(LogPath, $"[{DateTime.Now:HH:mm:ss.fff}] [MAIN EXCEPTION] {ex}\r\n"); } catch { }
#else
                _ = ex;
#endif
            }
            finally
            {
                ShowWindowEvent?.Dispose();
                ShowWindowEvent = null;
            }
        }
    }
}
