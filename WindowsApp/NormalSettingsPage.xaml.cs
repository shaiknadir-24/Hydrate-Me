using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using System;
using Windows.Storage;

namespace HydrateMe.Desktop
{
    public sealed partial class NormalSettingsPage : Page
    {
        private LocalSettingsContainer _localSettings = AppEnvironment.LocalSettings;
        private bool _isLoading = true;

        public NormalSettingsPage()
        {
            this.InitializeComponent();

            if (_localSettings.Values["DarkMode"] != null)
                ThemeToggle.IsOn = (bool)_localSettings.Values["DarkMode"];
            else
                ThemeToggle.IsOn = false;

            // Initialize Startup toggle
            StartupToggle.IsOn = HydrateMe.Desktop.Services.StartupService.IsAutoStartEnabled();

            _isLoading = false;
        }

        private void ThemeToggle_Toggled(object sender, RoutedEventArgs e)
        {
            if (_isLoading) return;
            _localSettings.Values["DarkMode"] = ThemeToggle.IsOn;

            if (this.XamlRoot != null && this.XamlRoot.Content is FrameworkElement rootElement)
            {
                rootElement.RequestedTheme = ThemeToggle.IsOn ? ElementTheme.Dark : ElementTheme.Light;
            }
        }

        private void StartupToggle_Toggled(object sender, RoutedEventArgs e)
        {
            if (_isLoading) return;
            HydrateMe.Desktop.Services.StartupService.SetAutoStart(StartupToggle.IsOn);
            _localSettings.Values["AutoStartWithWindows"] = StartupToggle.IsOn;
        }

        // NEW: Perfectly inside the class!
        private async void ResetData_Click(object sender, RoutedEventArgs e)
        {
            // 1. Ask for confirmation first!
            ContentDialog dialog = new ContentDialog
            {
                Title = "Reset All Data",
                Content = "Are you sure you want to completely erase all your hydration history and reset your Garden? This cannot be undone.",
                PrimaryButtonText = "Yes, erase everything",
                CloseButtonText = "Cancel",
                XamlRoot = this.XamlRoot
            };

            var result = await dialog.ShowAsync();

            if (result == ContentDialogResult.Primary)
            {
                // 2. Show the "Data is clearing" alert you asked for!
                ContentDialog clearingDialog = new ContentDialog
                {
                    Title = "Clearing Data...",
                    Content = "Your data is clearing. Please wait.",
                    XamlRoot = this.XamlRoot
                };

                // Show the alert but don't wait for the user to close it
                var clearTask = clearingDialog.ShowAsync();

                // 3. Perform the actual reset
                HydrateMe.Desktop.Database.DatabaseService.Instance.ClearAllData();

                // 4. Reset today's Drink Count in memory
                MainWindow.DrinkCount = 0;

                // 5. Wait a quick 2 seconds so the user actually sees the alert, then hide it!
                await System.Threading.Tasks.Task.Delay(2000);
                clearingDialog.Hide();
            }
        }
    }
}

