using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using HydrateMe.Desktop.Database;
using HydrateMe.Desktop.Models;

namespace HydrateMe.Desktop
{
    /// <summary>
    /// Manages scheduling and firing of note reminders.
    /// Uses a single DispatcherTimer to periodically trigger off-thread DB checks.
    /// Handles overdue detection, queuing, and system sleep/resume.
    /// </summary>
    public class NoteReminderScheduler
    {
        public static NoteReminderScheduler Instance { get; } = new NoteReminderScheduler();

        private DispatcherTimer? _checkTimer;
        private DispatcherQueue? _dispatcherQueue;
        private readonly Queue<NoteReminder> _overdueQueue = new();
        private readonly HashSet<string> _queuedIds = new();
        private bool _isShowingPopup = false;
        private bool _initialized = false;
        private int _isChecking = 0;

        private NoteReminderScheduler() { }

        /// <summary>
        /// Initialize the scheduler. Must be called from the UI thread (e.g., MainWindow constructor).
        /// </summary>
        public void Initialize(DispatcherQueue dispatcherQueue)
        {
            if (_initialized) return;
            _initialized = true;
            _dispatcherQueue = dispatcherQueue;

            _checkTimer = new DispatcherTimer();
            _checkTimer.Interval = TimeSpan.FromSeconds(30);
            _checkTimer.Tick += CheckTimer_Tick;
            _checkTimer.Start();

            // Register for system power events (sleep/resume)
            try
            {
                Microsoft.Win32.SystemEvents.PowerModeChanged += OnPowerModeChanged;
            }
            catch { /* May fail in some sandboxed environments */ }

            // Check for overdue reminders at startup
            CheckDueReminders();
        }

        private void CheckTimer_Tick(object? sender, object e)
        {
            CheckDueReminders();
        }

        /// <summary>
        /// Query DB off the UI thread for all pending reminders that are due (ScheduledAt <= now).
        /// Enqueue any new ones and attempt to show the next popup on the UI thread.
        /// </summary>
        public void CheckDueReminders()
        {
            if (Interlocked.Exchange(ref _isChecking, 1) == 1) return;

            Task.Run(() =>
            {
                try
                {
                    var dueReminders = DatabaseService.Instance.GetDueNoteReminders(DateTime.Now);
                    if (dueReminders.Count > 0)
                    {
                        _dispatcherQueue?.TryEnqueue(() =>
                        {
                            foreach (var reminder in dueReminders)
                            {
                                if (_queuedIds.Add(reminder.Id))
                                {
                                    _overdueQueue.Enqueue(reminder);
                                }
                            }
                            ShowNextPopup();
                        });
                    }
                }
                catch { }
                finally
                {
                    Interlocked.Exchange(ref _isChecking, 0);
                }
            });
        }

        private void ShowNextPopup()
        {
            if (_isShowingPopup || _overdueQueue.Count == 0) return;

            var reminder = _overdueQueue.Dequeue();
            _queuedIds.Remove(reminder.Id);

            // Verify off the UI thread that it's still pending (user may have acknowledged or deleted it)
            Task.Run(() =>
            {
                try
                {
                    var current = DatabaseService.Instance.GetNoteReminderById(reminder.Id);
                    if (current == null || current.Status != "Pending")
                    {
                        _dispatcherQueue?.TryEnqueue(() => ShowNextPopup());
                        return;
                    }
                }
                catch
                {
                    _dispatcherQueue?.TryEnqueue(() => ShowNextPopup());
                    return;
                }

                _dispatcherQueue?.TryEnqueue(() =>
                {
                    if (_isShowingPopup)
                    {
                        if (_queuedIds.Add(reminder.Id))
                            _overdueQueue.Enqueue(reminder);
                        return;
                    }

                    _isShowingPopup = true;

                    try
                    {
                        var overlay = new NoteReminderOverlay(reminder);
                        overlay.Closed += (s, e) =>
                        {
                            _isShowingPopup = false;
                            _dispatcherQueue?.TryEnqueue(() => ShowNextPopup());
                        };
                        overlay.Activate();
                    }
                    catch
                    {
                        _isShowingPopup = false;
                    }
                });
            });
        }

        private void OnPowerModeChanged(object? sender, Microsoft.Win32.PowerModeChangedEventArgs e)
        {
            if (e.Mode == Microsoft.Win32.PowerModes.Resume)
            {
                // System woke from sleep — check for overdue reminders
                CheckDueReminders();
            }
        }

        /// <summary>
        /// Called when a reminder popup's OK button is clicked.
        /// </summary>
        public void AcknowledgeReminder(string id)
        {
            Task.Run(() =>
            {
                try
                {
                    DatabaseService.Instance.UpdateNoteReminderStatus(id, "Acknowledged", DateTime.Now);
                }
                catch { }
            });
        }

        /// <summary>
        /// Force a refresh of due reminders (e.g., after saving or editing a reminder).
        /// </summary>
        public void Refresh()
        {
            CheckDueReminders();
        }

        public void Dispose()
        {
            if (_checkTimer != null)
            {
                _checkTimer.Stop();
                _checkTimer.Tick -= CheckTimer_Tick;
            }
            try
            {
                Microsoft.Win32.SystemEvents.PowerModeChanged -= OnPowerModeChanged;
            }
            catch { }
            _initialized = false;
        }
    }
}
