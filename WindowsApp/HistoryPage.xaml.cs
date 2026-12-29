using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml;
using System;

namespace HydrateMe.Desktop
{
    public sealed partial class HistoryPage : Page
    {
        private readonly DispatcherTimer _historyTimer;
        private int _lastDrinkCount = -1;

        public HistoryPage()
        {
            this.InitializeComponent();

            _historyTimer = new DispatcherTimer();
            _historyTimer.Interval = TimeSpan.FromSeconds(1);
            _historyTimer.Tick += HistoryTimer_Tick;

            this.Loaded += HistoryPage_Loaded;
            this.Unloaded += HistoryPage_Unloaded;
        }

        private void HistoryPage_Loaded(object sender, RoutedEventArgs e)
        {
            MainWindow.ActivityStateChanged -= MainWindow_ActivityStateChanged;
            MainWindow.ActivityStateChanged += MainWindow_ActivityStateChanged;
            HistoryTimer_Tick(null, null);
            if (MainWindow.IsWindowActive && !_historyTimer.IsEnabled)
            {
                _historyTimer.Start();
            }
        }

        private void HistoryPage_Unloaded(object sender, RoutedEventArgs e)
        {
            MainWindow.ActivityStateChanged -= MainWindow_ActivityStateChanged;
            _historyTimer.Stop();
        }

        private void MainWindow_ActivityStateChanged(bool isActive)
        {
            if (isActive)
            {
                HistoryTimer_Tick(null, null);
                if (!_historyTimer.IsEnabled) _historyTimer.Start();
            }
            else
            {
                _historyTimer.Stop();
            }
        }

        private void HistoryTimer_Tick(object? sender, object? e)
        {
            // Safety check
            if (LiveDailyText == null || LiveTodayBar == null) return;

            int currentCount = MainWindow.DrinkCount;
            if (currentCount == _lastDrinkCount) return;
            _lastDrinkCount = currentCount;

            // 1. Live Today Total
            LiveDailyText.Text = currentCount.ToString();

            // 2. Make the blue chart bar grow physically taller based on today's drinks!
            double barHeight = 20 + (currentCount * 20);
            if (barHeight > 200) barHeight = 200; // Stop it from escaping the chart box

            LiveTodayBar.Height = barHeight;
        }
    }
}
