using Microsoft.UI.Xaml;
using System;
#if DEBUG
using System.IO;
#endif

namespace HydrateMe.Desktop
{
    public partial class App : Application
    {
#if DEBUG
        private const string LogPath = @"C:\Users\shaiknadir\app_debug.log";
#endif
        private Window? _window;

        public App()
        {
            Log("App() constructor started");
            InitializeComponent();
            Log("App() InitializeComponent completed");
            this.UnhandledException += App_UnhandledException;
        }

        public static void Log(string msg)
        {
#if DEBUG
            try
            {
                File.AppendAllText(LogPath, $"[{DateTime.Now:HH:mm:ss.fff}] {msg}\r\n");
            }
            catch { }
#endif
        }

        private void App_UnhandledException(object sender, Microsoft.UI.Xaml.UnhandledExceptionEventArgs e)
        {
            Log($"[UNHANDLED XAML EXCEPTION] {e.Message} \n {e.Exception}");
        }

        protected override void OnLaunched(Microsoft.UI.Xaml.LaunchActivatedEventArgs args)
        {
            Log("OnLaunched() called");
            try
            {
                Log("Creating MainWindow");
                _window = new MainWindow();
                Log("Activating MainWindow");
                _window.Activate();
                Log("MainWindow activated successfully");
            }
            catch (Exception ex)
            {
                Log($"[EXCEPTION IN ONLAUNCHED] {ex.Message} \n {ex}");
            }
        }
    }
}
