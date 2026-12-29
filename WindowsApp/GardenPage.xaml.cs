using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using System;
using System.Linq;
using HydrateMe.Desktop.Database;

namespace HydrateMe.Desktop
{
    public sealed partial class GardenPage : Page
    {
        private readonly DatabaseService _db = DatabaseService.Instance;
        private readonly DispatcherTimer _dayRolloverTimer;
        private DateTime _lastLoadedDate = DateTime.Today;
        private bool _isTestMode = false;
        private bool _isUpdatingSlider = false;

        public GardenPage()
        {
            this.InitializeComponent();

            // Event-driven updates replace 1-second SQLite polling
            _dayRolloverTimer = new DispatcherTimer
            {
                Interval = TimeSpan.FromMinutes(1)
            };
            _dayRolloverTimer.Tick += DayRolloverTimer_Tick;

            this.Loaded += GardenPage_Loaded;
            this.Unloaded += GardenPage_Unloaded;
        }

        private void GardenPage_Loaded(object sender, RoutedEventArgs e)
        {
            DatabaseService.IntakeChanged -= OnIntakeChanged;
            DatabaseService.IntakeChanged += OnIntakeChanged;
            MainWindow.ActivityStateChanged -= MainWindow_ActivityStateChanged;
            MainWindow.ActivityStateChanged += MainWindow_ActivityStateChanged;

            if (MainWindow.IsWindowActive && !_dayRolloverTimer.IsEnabled)
            {
                _dayRolloverTimer.Start();
            }

            if (!_isTestMode)
            {
                LoadHydrationData();
            }
        }

        private void GardenPage_Unloaded(object sender, RoutedEventArgs e)
        {
            DatabaseService.IntakeChanged -= OnIntakeChanged;
            MainWindow.ActivityStateChanged -= MainWindow_ActivityStateChanged;
            _dayRolloverTimer.Stop();
        }

        private void MainWindow_ActivityStateChanged(bool isActive)
        {
            if (isActive)
            {
                if (!_dayRolloverTimer.IsEnabled) _dayRolloverTimer.Start();
                if (!_isTestMode)
                {
                    LoadHydrationData();
                }
            }
            else
            {
                _dayRolloverTimer.Stop();
            }
        }

        private void OnIntakeChanged()
        {
            if (_isTestMode) return;
            DispatcherQueue.TryEnqueue(() =>
            {
                if (!_isTestMode)
                {
                    LoadHydrationData();
                }
            });
        }

        private void DayRolloverTimer_Tick(object? sender, object e)
        {
            if (!_isTestMode && DateTime.Today != _lastLoadedDate)
            {
                LoadHydrationData();
            }
        }

        // Backward compatibility for legacy callers
        private void LoadGarden() => LoadHydrationData();

        private void LoadHydrationData()
        {
            try
            {
                DateTimeOffset now = DateTimeOffset.Now;
                _lastLoadedDate = now.Date;
                DateTimeOffset startOfDay = new DateTimeOffset(now.Year, now.Month, now.Day, 0, 0, 0, now.Offset);
                DateTimeOffset endOfDay = startOfDay.AddDays(1).AddTicks(-1);

                // Fetch today's intake from SQLite
                var intakes = _db.GetIntakeForTimeRange(startOfDay.ToUnixTimeSeconds(), endOfDay.ToUnixTimeSeconds());
                int totalMl = intakes.Sum(i => i.AmountMl);

                // Calculate Daily Goal (default 2000 ml, or glasses * 250)
                int goalMl = 2000;
                if (AppEnvironment.LocalSettings.Values["DailyGoal"] is int goalGlasses && goalGlasses > 0)
                {
                    goalMl = goalGlasses * 250;
                }

                UpdateDisplay(totalMl, goalMl);
            }
            catch
            {
                // Database lock / busy tolerance
            }
        }

        private void UpdateDisplay(int recordedMl, int goalMl)
        {
            double percentage = goalMl > 0 ? ((double)recordedMl / goalMl) * 100.0 : 0;
            int remainingMl = Math.Max(0, goalMl - recordedMl);

            // Update Body Visual
            BodyVisual.SetHydration(percentage, animate: true);

            // Update UI Labels
            RecordedMlText.Text = $"{recordedMl:N0} ml";
            DailyGoalMlText.Text = $"{goalMl:N0} ml";
            RemainingMlText.Text = $"{remainingMl:N0} ml";

            BodyPercentageText.Text = $"{Math.Round(percentage)}%";
            LinearProgress.Value = Math.Min(100, percentage);

            // Stage details & motivational text
            UpdateStageInfo(percentage);

            // Backward compatibility updates
            if (HydrationProgress != null) HydrationProgress.Value = Math.Min(100, percentage);
            if (ProgressText != null) ProgressText.Text = BodyPercentageText.Text;
            if (GoalText != null) GoalText.Text = DailyGoalMlText.Text;
            if (GardenStatusText != null) GardenStatusText.Text = StageDescriptionText.Text;
            if (MotivationText != null) MotivationText.Text = MotivationMessageText.Text;
            if (PlantEmoji != null) PlantEmoji.Text = "💧";

            // Sync Slider position if not in active manual test mode
            if (!_isTestMode)
            {
                _isUpdatingSlider = true;
                TestSlider.Value = Math.Min(120, percentage);
                _isUpdatingSlider = false;
            }
        }

        private void UpdateStageInfo(double pct)
        {
            if (pct >= 100.0)
            {
                StageBadgeText.Text = "Daily Goal Reached! 🎉";
                StageDescriptionText.Text = "Fully Filled Body";
                MotivationMessageText.Text = "Outstanding job! Your body is fully hydrated today!";
            }
            else if (pct >= 75.0)
            {
                StageBadgeText.Text = "Stage 4: Almost There";
                StageDescriptionText.Text = "Half Body Filled";
                MotivationMessageText.Text = "Water is filling up your torso. Just a little more to go!";
            }
            else if (pct >= 50.0)
            {
                StageBadgeText.Text = "Stage 3: Building Progress";
                StageDescriptionText.Text = "Growing Water Level";
                MotivationMessageText.Text = "Halfway there! Your body is feeling energized and fresh.";
            }
            else if (pct >= 25.0)
            {
                StageBadgeText.Text = "Stage 2: Lower Body";
                StageDescriptionText.Text = "Lower Body Filled";
                MotivationMessageText.Text = "Water has reached your knees and lower legs. Keep drinking!";
            }
            else
            {
                StageBadgeText.Text = "Stage 1: Seed / Starting";
                StageDescriptionText.Text = "Starting Stage";
                MotivationMessageText.Text = "Take your first glass of water to begin filling your body.";
            }
        }

        private void TestStage_Click(object sender, RoutedEventArgs e)
        {
            if (sender is Button btn && btn.Tag is string tag)
            {
                if (tag == "live")
                {
                    _isTestMode = false;
                    LoadHydrationData();
                }
                else if (double.TryParse(tag, out double testPct))
                {
                    _isTestMode = true;
                    int goalMl = 2000;
                    int simulatedRecorded = (int)Math.Round((testPct / 100.0) * goalMl);
                    UpdateDisplay(simulatedRecorded, goalMl);

                    _isUpdatingSlider = true;
                    TestSlider.Value = testPct;
                    _isUpdatingSlider = false;
                }
            }
        }

        private void TestSlider_ValueChanged(object sender, Microsoft.UI.Xaml.Controls.Primitives.RangeBaseValueChangedEventArgs e)
        {
            if (_isUpdatingSlider) return;

            _isTestMode = true;
            double testPct = e.NewValue;
            int goalMl = 2000;
            int simulatedRecorded = (int)Math.Round((testPct / 100.0) * goalMl);
            UpdateDisplay(simulatedRecorded, goalMl);
        }
    }
}
