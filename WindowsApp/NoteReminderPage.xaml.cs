using System;
using System.Collections.Generic;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;
using HydrateMe.Desktop.Database;
using HydrateMe.Desktop.Models;

namespace HydrateMe.Desktop
{
    public sealed partial class NoteReminderPage : Page
    {
        private static readonly Microsoft.UI.Xaml.Media.SolidColorBrush OverdueBrush =
            new(Microsoft.UI.ColorHelper.FromArgb(255, 255, 82, 82));
        private static readonly Microsoft.UI.Xaml.Media.SolidColorBrush PendingBrush =
            new(Microsoft.UI.ColorHelper.FromArgb(255, 76, 175, 80));
        private static readonly Microsoft.UI.Xaml.Media.SolidColorBrush MutedTextBrush =
            new(Microsoft.UI.ColorHelper.FromArgb(255, 150, 150, 150));
        private static readonly Microsoft.UI.Xaml.Media.SolidColorBrush WhiteBrush =
            new(Microsoft.UI.Colors.White);
        private static readonly Microsoft.UI.Xaml.Media.SolidColorBrush BadgeBgBrush =
            new(Microsoft.UI.ColorHelper.FromArgb(30, 255, 255, 255));
        private static readonly Microsoft.UI.Xaml.Media.SolidColorBrush EditBgBrush =
            new(Microsoft.UI.ColorHelper.FromArgb(255, 25, 118, 210));
        private static readonly Microsoft.UI.Xaml.Media.SolidColorBrush DeleteBgBrush =
            new(Microsoft.UI.ColorHelper.FromArgb(40, 255, 82, 82));

        private DispatcherTimer _countdownTimer;
        private DispatcherTimer? _statusTimer;
        private string? _editingReminderId = null;
        private DatabaseService _db;

        public NoteReminderPage()
        {
            this.InitializeComponent();
            _db = DatabaseService.Instance;

            // Set default date/time to now + 1 hour
            ReminderDatePicker.Date = DateTimeOffset.Now;
            ReminderTimePicker.Time = DateTime.Now.AddHours(1).TimeOfDay;

            // Update countdown labels every 10s (displays minutes/hours/days, no need for 1s polling)
            _countdownTimer = new DispatcherTimer();
            _countdownTimer.Interval = TimeSpan.FromSeconds(10);
            _countdownTimer.Tick += CountdownTimer_Tick;

            this.Unloaded += NoteReminderPage_Unloaded;
            this.Loaded += NoteReminderPage_Loaded;
        }

        private void NoteReminderPage_Loaded(object sender, RoutedEventArgs e)
        {
            MainWindow.ActivityStateChanged -= MainWindow_ActivityStateChanged;
            MainWindow.ActivityStateChanged += MainWindow_ActivityStateChanged;
            DatabaseService.NoteRemindersChanged -= OnNoteRemindersChanged;
            DatabaseService.NoteRemindersChanged += OnNoteRemindersChanged;
            LoadReminders();
            if (MainWindow.IsWindowActive && !_countdownTimer.IsEnabled)
            {
                _countdownTimer.Start();
            }
        }

        private void NoteReminderPage_Unloaded(object sender, RoutedEventArgs e)
        {
            MainWindow.ActivityStateChanged -= MainWindow_ActivityStateChanged;
            DatabaseService.NoteRemindersChanged -= OnNoteRemindersChanged;
            _countdownTimer.Stop();
            _statusTimer?.Stop();
        }

        private void MainWindow_ActivityStateChanged(bool isActive)
        {
            if (isActive)
            {
                CountdownTimer_Tick(null, EventArgs.Empty);
                if (!_countdownTimer.IsEnabled) _countdownTimer.Start();
            }
            else
            {
                _countdownTimer.Stop();
            }
        }

        private void OnNoteRemindersChanged()
        {
            DispatcherQueue.TryEnqueue(() => LoadReminders());
        }

        protected override void OnNavigatedTo(NavigationEventArgs e)
        {
            base.OnNavigatedTo(e);

            // If navigated with a reminder ID, enter edit mode
            if (e.Parameter is string reminderId && !string.IsNullOrEmpty(reminderId))
            {
                EnterEditMode(reminderId);
            }
        }

        // =====================================================
        // Reminder List Management
        // =====================================================

        private void LoadReminders()
        {
            RemindersListPanel.Children.Clear();

            List<NoteReminder> reminders = _db.GetPendingNoteReminders();

            if (reminders.Count == 0)
            {
                EmptyListText.Visibility = Visibility.Visible;
                return;
            }

            EmptyListText.Visibility = Visibility.Collapsed;

            foreach (var reminder in reminders)
            {
                RemindersListPanel.Children.Add(CreateReminderCard(reminder));
            }
        }

        private Border CreateReminderCard(NoteReminder reminder)
        {
            // Main card border
            var card = new Border
            {
                Background = (Microsoft.UI.Xaml.Media.Brush)Application.Current.Resources["CardBackgroundFillColorDefaultBrush"],
                BorderBrush = (Microsoft.UI.Xaml.Media.Brush)Application.Current.Resources["CardStrokeColorDefaultBrush"],
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(10),
                Padding = new Thickness(20),
                Tag = reminder.Id
            };

            var outerStack = new StackPanel { Spacing = 12 };

            // Row 1: Note text
            var noteText = new TextBlock
            {
                Text = reminder.NoteText,
                TextWrapping = TextWrapping.Wrap,
                FontSize = 15,
                FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
                MaxLines = 3,
                TextTrimming = TextTrimming.CharacterEllipsis,
                Foreground = WhiteBrush
            };
            outerStack.Children.Add(noteText);

            // Row 2: Date, Time, and Remaining info
            var infoGrid = new Grid();
            infoGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Auto) });
            infoGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            infoGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Auto) });

            // Date + Time stack
            var dateTimeStack = new StackPanel { Spacing = 2 };
            dateTimeStack.Children.Add(new TextBlock
            {
                Text = reminder.ScheduledAt.ToString("dddd, dd MMMM yyyy"),
                FontSize = 13,
                Foreground = MutedTextBrush
            });
            dateTimeStack.Children.Add(new TextBlock
            {
                Text = reminder.ScheduledAt.ToString("h:mm tt"),
                FontSize = 13,
                Foreground = MutedTextBrush
            });
            Grid.SetColumn(dateTimeStack, 0);
            infoGrid.Children.Add(dateTimeStack);

            // Remaining time badge
            var remainingText = new TextBlock
            {
                Text = FormatRemainingTime(reminder.ScheduledAt),
                FontSize = 13,
                FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
                VerticalAlignment = VerticalAlignment.Center,
                Tag = reminder.ScheduledAt.ToString("o") // Store scheduled time for countdown updates
            };

            remainingText.Foreground = reminder.ScheduledAt <= DateTime.Now ? OverdueBrush : PendingBrush;

            var remainingBorder = new Border
            {
                Child = remainingText,
                Padding = new Thickness(10, 5, 10, 5),
                CornerRadius = new CornerRadius(6),
                Background = BadgeBgBrush
            };
            Grid.SetColumn(remainingBorder, 2);
            infoGrid.Children.Add(remainingBorder);

            outerStack.Children.Add(infoGrid);

            // Row 3: Action buttons
            var buttonStack = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Spacing = 10,
                HorizontalAlignment = HorizontalAlignment.Right
            };

            var editButton = new Button
            {
                Content = "Edit",
                Tag = reminder.Id,
                CornerRadius = new CornerRadius(6),
                Padding = new Thickness(16, 6, 16, 6),
                FontSize = 13,
                Background = EditBgBrush,
                Foreground = WhiteBrush
            };
            editButton.Click += EditReminder_Click;

            var deleteButton = new Button
            {
                Content = "Delete",
                Tag = reminder.Id,
                CornerRadius = new CornerRadius(6),
                Padding = new Thickness(16, 6, 16, 6),
                FontSize = 13,
                Background = DeleteBgBrush,
                Foreground = OverdueBrush
            };
            deleteButton.Click += DeleteReminder_Click;

            buttonStack.Children.Add(editButton);
            buttonStack.Children.Add(deleteButton);
            outerStack.Children.Add(buttonStack);

            card.Child = outerStack;
            return card;
        }

        // =====================================================
        // Countdown Timer
        // =====================================================

        private void CountdownTimer_Tick(object? sender, object e)
        {
            // Update all remaining-time TextBlocks in the list
            foreach (var child in RemindersListPanel.Children)
            {
                if (child is Border card && card.Child is StackPanel outerStack)
                {
                    UpdateCardCountdown(outerStack);
                }
            }
        }

        private void UpdateCardCountdown(StackPanel outerStack)
        {
            // Find the remaining time TextBlock (it's inside a Border inside a Grid)
            foreach (var element in outerStack.Children)
            {
                if (element is Grid infoGrid)
                {
                    foreach (var gridChild in infoGrid.Children)
                    {
                        if (gridChild is Border remainingBorder && remainingBorder.Child is TextBlock remainingText && remainingText.Tag is string isoDate)
                        {
                            if (DateTime.TryParse(isoDate, out DateTime scheduledAt))
                            {
                                remainingText.Text = FormatRemainingTime(scheduledAt);
                                remainingText.Foreground = scheduledAt <= DateTime.Now ? OverdueBrush : PendingBrush;
                            }
                        }
                    }
                }
            }
        }

        // =====================================================
        // Save / Edit / Delete Handlers
        // =====================================================

        private void SaveReminder_Click(object sender, RoutedEventArgs e)
        {
            // Validate note text
            string noteText = NoteTextBox.Text?.Trim() ?? "";
            if (string.IsNullOrEmpty(noteText))
            {
                ShowStatus("Please enter a note for your reminder.", InfoBarSeverity.Warning);
                return;
            }

            // Build the scheduled DateTime from DatePicker + TimePicker
            DateTimeOffset? selectedDate = ReminderDatePicker.Date;
            TimeSpan selectedTime = ReminderTimePicker.Time;

            if (!selectedDate.HasValue)
            {
                ShowStatus("Please select a date.", InfoBarSeverity.Warning);
                return;
            }

            DateTime scheduledAt = selectedDate.Value.Date + selectedTime;

            // Validate: must be in the future (unless editing an overdue reminder)
            if (_editingReminderId == null && scheduledAt <= DateTime.Now)
            {
                ShowStatus("Please select a future date and time.", InfoBarSeverity.Warning);
                return;
            }

            try
            {
                if (_editingReminderId != null)
                {
                    // Update existing reminder
                    _db.UpdateNoteReminder(_editingReminderId, noteText, scheduledAt);
                    ShowStatus("Reminder updated successfully!", InfoBarSeverity.Success);
                    ExitEditMode();
                }
                else
                {
                    // Create new reminder
                    var reminder = new NoteReminder
                    {
                        NoteText = noteText,
                        ScheduledAt = scheduledAt
                    };
                    _db.SaveNoteReminder(reminder);
                    ShowStatus("Reminder saved successfully!", InfoBarSeverity.Success);
                }

                // Clear form
                NoteTextBox.Text = "";
                ReminderDatePicker.Date = DateTimeOffset.Now;
                ReminderTimePicker.Time = DateTime.Now.AddHours(1).TimeOfDay;

                // Refresh list
                LoadReminders();

                // Notify scheduler to refresh
                NoteReminderScheduler.Instance.Refresh();
            }
            catch (Exception ex)
            {
                ShowStatus($"Error saving reminder: {ex.Message}", InfoBarSeverity.Error);
            }
        }

        private void EditReminder_Click(object sender, RoutedEventArgs e)
        {
            if (sender is Button btn && btn.Tag is string reminderId)
            {
                EnterEditMode(reminderId);
            }
        }

        private void DeleteReminder_Click(object sender, RoutedEventArgs e)
        {
            if (sender is Button btn && btn.Tag is string reminderId)
            {
                try
                {
                    _db.DeleteNoteReminder(reminderId);
                    ShowStatus("Reminder deleted.", InfoBarSeverity.Informational);
                    LoadReminders();

                    // If we were editing this reminder, exit edit mode
                    if (_editingReminderId == reminderId)
                    {
                        ExitEditMode();
                    }
                }
                catch (Exception ex)
                {
                    ShowStatus($"Error deleting reminder: {ex.Message}", InfoBarSeverity.Error);
                }
            }
        }

        private void CancelEdit_Click(object sender, RoutedEventArgs e)
        {
            ExitEditMode();
        }

        // =====================================================
        // Edit Mode
        // =====================================================

        private void EnterEditMode(string reminderId)
        {
            var reminder = _db.GetNoteReminderById(reminderId);
            if (reminder == null)
            {
                ShowStatus("Reminder not found.", InfoBarSeverity.Warning);
                return;
            }

            _editingReminderId = reminderId;

            // Pre-fill the form
            NoteTextBox.Text = reminder.NoteText;
            ReminderDatePicker.Date = new DateTimeOffset(reminder.ScheduledAt.Date);
            ReminderTimePicker.Time = reminder.ScheduledAt.TimeOfDay;

            // Update UI to reflect edit mode
            FormTitle.Text = "Edit Reminder";
            SaveButton.Content = "Update Reminder";
            CancelEditButton.Visibility = Visibility.Visible;
        }

        private void ExitEditMode()
        {
            _editingReminderId = null;
            NoteTextBox.Text = "";
            ReminderDatePicker.Date = DateTimeOffset.Now;
            ReminderTimePicker.Time = DateTime.Now.AddHours(1).TimeOfDay;

            FormTitle.Text = "Create a Reminder";
            SaveButton.Content = "Save Reminder";
            CancelEditButton.Visibility = Visibility.Collapsed;
        }

        // =====================================================
        // Helpers
        // =====================================================

        private void ShowStatus(string message, InfoBarSeverity severity)
        {
            StatusInfoBar.Message = message;
            StatusInfoBar.Severity = severity;
            StatusInfoBar.IsOpen = true;

            // Auto-close success messages after 4 seconds using a single reusable timer
            _statusTimer?.Stop();
            if (severity == InfoBarSeverity.Success || severity == InfoBarSeverity.Informational)
            {
                if (_statusTimer == null)
                {
                    _statusTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(4) };
                    _statusTimer.Tick += (s, e) =>
                    {
                        _statusTimer.Stop();
                        StatusInfoBar.IsOpen = false;
                    };
                }
                _statusTimer.Start();
            }
        }

        private static string FormatRemainingTime(DateTime scheduledAt)
        {
            TimeSpan remaining = scheduledAt - DateTime.Now;

            if (remaining.TotalSeconds <= 0)
                return "Overdue";

            if (remaining.TotalDays >= 1)
            {
                int days = (int)remaining.TotalDays;
                int hours = remaining.Hours;
                string dayStr = days == 1 ? "1 day" : $"{days} days";
                if (hours > 0)
                {
                    string hourStr = hours == 1 ? "1 hour" : $"{hours} hours";
                    return $"{dayStr}, {hourStr}";
                }
                return dayStr;
            }
            else if (remaining.TotalHours >= 1)
            {
                int hours = (int)remaining.TotalHours;
                int minutes = remaining.Minutes;
                string hourStr = hours == 1 ? "1 hour" : $"{hours} hours";
                if (minutes > 0)
                {
                    string minStr = minutes == 1 ? "1 minute" : $"{minutes} minutes";
                    return $"{hourStr}, {minStr}";
                }
                return hourStr;
            }
            else
            {
                int minutes = Math.Max(1, (int)remaining.TotalMinutes);
                return minutes == 1 ? "1 minute" : $"{minutes} minutes";
            }
        }
    }
}
