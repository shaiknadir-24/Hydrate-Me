using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml;
using System;
using Windows.Storage;

namespace HydrateMe.Desktop
{
    public sealed partial class SettingsPage : Page
    {
        private LocalSettingsContainer _localSettings = AppEnvironment.LocalSettings;
        private bool _isLoading = true;

        public SettingsPage()
        {
            this.InitializeComponent();

            // Populate current reminder interval into Minutes/Seconds inputs
            int totalSeconds = (int)MainWindow.ReminderInterval.TotalSeconds;
            if (MinutesBox != null) MinutesBox.Value = totalSeconds / 60;
            if (SecondsBox != null) SecondsBox.Value = totalSeconds % 60;

            // Load saved Active Hours
            if (_localSettings.Values["StartHour"] != null)
                StartTimePicker.SelectedTime = (TimeSpan)_localSettings.Values["StartHour"];
            else
                StartTimePicker.SelectedTime = new TimeSpan(8, 0, 0);

            if (_localSettings.Values["EndHour"] != null)
                EndTimePicker.SelectedTime = (TimeSpan)_localSettings.Values["EndHour"];
            else
                EndTimePicker.SelectedTime = new TimeSpan(22, 0, 0);

            // Load the Master Enable switch state (Default is ON)
            if (_localSettings.Values["MasterEnable"] != null)
                MasterEnableToggle.IsOn = (bool)_localSettings.Values["MasterEnable"];
            else
                MasterEnableToggle.IsOn = true;

            // Load the Active Hours toggle state
            if (_localSettings.Values["ActiveHoursEnabled"] != null)
                ActiveHoursToggle.IsOn = (bool)_localSettings.Values["ActiveHoursEnabled"];
            else
                ActiveHoursToggle.IsOn = false;

            _isLoading = false;

            if (StartTimePicker != null && EndTimePicker != null)
            {
                StartTimePicker.IsEnabled = ActiveHoursToggle.IsOn;
                EndTimePicker.IsEnabled = ActiveHoursToggle.IsOn;
            }
        }

        private void ActiveHoursToggle_Toggled(object sender, RoutedEventArgs e)
        {
            if (_isLoading) return;

            _localSettings.Values["ActiveHoursEnabled"] = ActiveHoursToggle.IsOn;

            if (StartTimePicker != null && EndTimePicker != null)
            {
                StartTimePicker.IsEnabled = ActiveHoursToggle.IsOn;
                EndTimePicker.IsEnabled = ActiveHoursToggle.IsOn;
            }
        }

        private void MasterEnableToggle_Toggled(object sender, RoutedEventArgs e)
        {
            if (_isLoading) return;

            _localSettings.Values["MasterEnable"] = MasterEnableToggle.IsOn;

            if (MainWindow.LiveTimer != null)
            {
                if (MasterEnableToggle.IsOn) MainWindow.LiveTimer.Start();
                else MainWindow.LiveTimer.Stop();
            }
        }

        private void ActiveHours_Changed(TimePicker sender, TimePickerSelectedValueChangedEventArgs args)
        {
            if (_isLoading) return;

            if (StartTimePicker.SelectedTime != null)
                _localSettings.Values["StartHour"] = StartTimePicker.SelectedTime.Value;

            if (EndTimePicker.SelectedTime != null)
                _localSettings.Values["EndHour"] = EndTimePicker.SelectedTime.Value;
        }

        private void UpdateTimer_Click(object sender, RoutedEventArgs e)
        {
            double mins = double.IsNaN(MinutesBox.Value) ? 0 : MinutesBox.Value;
            double secs = double.IsNaN(SecondsBox.Value) ? 0 : SecondsBox.Value;

            var newInterval = TimeSpan.FromMinutes(mins) + TimeSpan.FromSeconds(secs);
            if (newInterval.TotalSeconds < 5) newInterval = TimeSpan.FromSeconds(5);

            MainWindow.SetReminderInterval(newInterval);

            if (sender is Button btn)
            {
                btn.Content = "Updated!";
            }
        }
    }
}
