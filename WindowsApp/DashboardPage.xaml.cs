using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Media;
using System;
using Windows.Storage;
using Windows.UI;
using HydrateMe.Desktop.Services;

namespace HydrateMe.Desktop
{
    public sealed partial class DashboardPage : Page
    {
        private DispatcherTimer _uiTimer;
        private int _currentGoal = 8; // Default goal
        private bool _isUpdatingSoundUI = false;
        private bool _isSoundTesting = false;

        public DashboardPage()
        {
            this.InitializeComponent();

            // Load the saved goal from settings if it exists
            if (AppEnvironment.LocalSettings.Values["DailyGoal"] is int savedGoal)
            {
                _currentGoal = savedGoal;
            }

            // Initialize Sound Control values
            InitializeSoundControls();

            _uiTimer = new DispatcherTimer();
            _uiTimer.Interval = TimeSpan.FromSeconds(1);
            _uiTimer.Tick += UiTimer_Tick;

            this.Loaded += DashboardPage_Loaded;
            this.Unloaded += DashboardPage_Unloaded;
            UiTimer_Tick(null, null);
        }

        private void DashboardPage_Loaded(object sender, RoutedEventArgs e)
        {
            MainWindow.ActivityStateChanged -= MainWindow_ActivityStateChanged;
            MainWindow.ActivityStateChanged += MainWindow_ActivityStateChanged;
            UiTimer_Tick(null, null);
            if (MainWindow.IsWindowActive && !_uiTimer.IsEnabled)
            {
                _uiTimer.Start();
            }
        }

        private void DashboardPage_Unloaded(object sender, RoutedEventArgs e)
        {
            MainWindow.ActivityStateChanged -= MainWindow_ActivityStateChanged;
            _uiTimer.Stop();
            SoundService.StopTestSound();
        }

        private void MainWindow_ActivityStateChanged(bool isActive)
        {
            if (isActive)
            {
                UiTimer_Tick(null, null);
                if (!_uiTimer.IsEnabled) _uiTimer.Start();
            }
            else
            {
                _uiTimer.Stop();
            }
        }

        private void InitializeSoundControls()
        {
            _isUpdatingSoundUI = true;

            bool isMuted = SoundService.IsMuted;
            double volume = SoundService.Volume;

            SoundMuteToggle.IsOn = isMuted;
            VolumeSlider.Value = volume * 100.0;
            VolumeValueText.Text = $"{(int)Math.Round(volume * 100)}%";

            UpdateSoundStatusVisuals(isMuted);

            _isUpdatingSoundUI = false;
        }

        private void UpdateSoundStatusVisuals(bool isMuted)
        {
            if (isMuted)
            {
                SoundStatusIcon.Glyph = "\uE74F"; // Mute glyph
                SoundStatusIcon.Foreground = new SolidColorBrush(Color.FromArgb(255, 239, 68, 68)); // Red
                SoundIconContainer.Background = new SolidColorBrush(Color.FromArgb(30, 239, 68, 68));
                SoundStatusSubtitle.Text = "Sounds Muted";

                SoundBadge.Background = new SolidColorBrush(Color.FromArgb(30, 239, 68, 68));
                SoundBadge.BorderBrush = new SolidColorBrush(Color.FromArgb(70, 239, 68, 68));
                SoundBadgeText.Text = "Muted";
                SoundBadgeText.Foreground = new SolidColorBrush(Color.FromArgb(255, 239, 68, 68));

                VolumeSlider.IsEnabled = false;
                VolumeValueText.Opacity = 0.5;
            }
            else
            {
                SoundStatusIcon.Glyph = "\uE767"; // Volume glyph
                SoundStatusIcon.Foreground = new SolidColorBrush(Color.FromArgb(255, 25, 118, 210)); // Blue
                SoundIconContainer.Background = new SolidColorBrush(Color.FromArgb(30, 25, 118, 210));
                SoundStatusSubtitle.Text = "Popup Alert Audio";

                SoundBadge.Background = new SolidColorBrush(Color.FromArgb(30, 76, 175, 80));
                SoundBadge.BorderBrush = new SolidColorBrush(Color.FromArgb(70, 76, 175, 80));
                SoundBadgeText.Text = "Active";
                SoundBadgeText.Foreground = new SolidColorBrush(Color.FromArgb(255, 76, 175, 80));

                VolumeSlider.IsEnabled = true;
                VolumeValueText.Opacity = 1.0;
            }
        }

        private void SoundMuteToggle_Toggled(object sender, RoutedEventArgs e)
        {
            if (_isUpdatingSoundUI) return;

            bool isMuted = SoundMuteToggle.IsOn;
            SoundService.IsMuted = isMuted;

            if (isMuted)
            {
                SoundService.StopTestSound();
                ResetTestButtonUI();
            }

            UpdateSoundStatusVisuals(isMuted);
        }

        private void VolumeSlider_ValueChanged(object sender, Microsoft.UI.Xaml.Controls.Primitives.RangeBaseValueChangedEventArgs e)
        {
            if (_isUpdatingSoundUI) return;

            double volume = e.NewValue / 100.0;
            SoundService.Volume = volume;
            VolumeValueText.Text = $"{(int)Math.Round(e.NewValue)}%";
        }

        private void TestSound_Click(object sender, RoutedEventArgs e)
        {
            if (SoundService.IsMuted)
            {
                // Unmute if user clicks test sound while muted
                SoundMuteToggle.IsOn = false;
            }

            SoundService.ToggleTestSound((isPlaying) =>
            {
                DispatcherQueue.TryEnqueue(() =>
                {
                    _isSoundTesting = isPlaying;
                    if (isPlaying)
                    {
                        TestSoundIcon.Glyph = "\uE71A"; // Stop glyph
                        TestSoundText.Text = "Stop Playing";
                        TestSoundBtn.Background = new SolidColorBrush(Color.FromArgb(30, 25, 118, 210));
                    }
                    else
                    {
                        ResetTestButtonUI();
                    }
                });
            });
        }

        private void ResetTestButtonUI()
        {
            _isSoundTesting = false;
            TestSoundIcon.Glyph = "\uE768"; // Play glyph
            TestSoundText.Text = "Test Reminder Sound";
            TestSoundBtn.ClearValue(Button.BackgroundProperty);
        }

        private void UiTimer_Tick(object? sender, object? e)
        {
            // Safety net just in case the UI is still loading
            if (CountdownText == null || DrinkCountText == null || DrinkRing == null) return;

            // Update the Countdown text
            if (MainWindow.IsPaused)
            {
                CountdownText.Text = "Paused";
            }
            else if (MainWindow.IsOutsideActiveHours())
            {
                CountdownText.Text = "Quiet Hours";
            }
            else
            {
                TimeSpan timeLeft = MainWindow.NextReminderTime - DateTime.Now;
                if (timeLeft.TotalSeconds > 0)
                {
                    // Formats correctly as mm:ss 
                    CountdownText.Text = string.Format("{0:00}:{1:00}", (int)timeLeft.TotalMinutes, timeLeft.Seconds);
                }
                else
                {
                    CountdownText.Text = "00:00";
                }
            }

            // Update Hydration Ring with custom goal
            DrinkCountText.Text = $"{MainWindow.DrinkCount} / {_currentGoal}";
            double percentage = ((double)MainWindow.DrinkCount / _currentGoal) * 100.0;
            if (percentage > 100) percentage = 100;
            DrinkRing.Value = percentage;

            // Highlight the active button
            if (MainWindow.IsPaused)
            {
                PauseBtn.IsEnabled = false;
                ResumeBtn.IsEnabled = true;
            }
            else
            {
                PauseBtn.IsEnabled = true;
                ResumeBtn.IsEnabled = false;
            }
        }

        private void AddWater_Click(object sender, RoutedEventArgs e)
        {
            MainWindow.DrinkCount++;
            try
            {
                HydrateMe.Desktop.Database.DatabaseService.Instance.SaveWaterIntake(new HydrateMe.Desktop.Models.WaterIntake
                {
                    AmountMl = 250,
                    Source = "Dashboard"
                });
            }
            catch { }
            UiTimer_Tick(null, null);
        }

        private void GoalBox_ValueChanged(NumberBox sender, NumberBoxValueChangedEventArgs args)
        {
            if (double.IsNaN(args.NewValue)) return;

            _currentGoal = (int)args.NewValue;
            AppEnvironment.LocalSettings.Values["DailyGoal"] = _currentGoal;
            UiTimer_Tick(null, null);
        }

        private void Pause_Click(object sender, RoutedEventArgs e)
        {
            if (!MainWindow.IsPaused)
            {
                MainWindow.IsPaused = true;
                MainWindow.TimeLeftWhenPaused = MainWindow.NextReminderTime - DateTime.Now;
                if (MainWindow.TimeLeftWhenPaused.TotalSeconds < 0)
                {
                    MainWindow.TimeLeftWhenPaused = TimeSpan.Zero;
                }
            }
        }

        private void Resume_Click(object sender, RoutedEventArgs e)
        {
            if (MainWindow.IsPaused)
            {
                MainWindow.IsPaused = false;
                if (MainWindow.TimeLeftWhenPaused.TotalSeconds <= 0)
                {
                    MainWindow.TimeLeftWhenPaused = MainWindow.ReminderInterval;
                }

                MainWindow.NextReminderTime = DateTime.Now.Add(MainWindow.TimeLeftWhenPaused);
                MainWindow.TimeLeftWhenPaused = TimeSpan.Zero;
            }
        }
    }
}
