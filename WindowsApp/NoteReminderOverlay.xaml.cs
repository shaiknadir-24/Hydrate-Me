using System;
using System.Runtime.InteropServices;
using Microsoft.UI;
using Microsoft.UI.Xaml;
using Microsoft.UI.Windowing;
using Windows.Media.Core;
using Windows.Media.Playback;
using WinRT.Interop;
using HydrateMe.Desktop.Models;

namespace HydrateMe.Desktop
{
    public sealed partial class NoteReminderOverlay : Window
    {
        private const int GWL_EXSTYLE = -20;
        private const int WS_EX_TOOLWINDOW = 0x00000080;
        private const int WS_EX_TOPMOST = 0x00000008;

        [DllImport("user32.dll")] private static extern int GetWindowLong(IntPtr hWnd, int nIndex);
        [DllImport("user32.dll")] private static extern int SetWindowLong(IntPtr hWnd, int nIndex, int dwNewLong);
        [DllImport("user32.dll")][return: MarshalAs(UnmanagedType.Bool)] private static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter, int X, int Y, int cx, int cy, uint uFlags);
        [DllImport("user32.dll")][return: MarshalAs(UnmanagedType.Bool)] private static extern bool GetCursorPos(out POINT lpPoint);
        [DllImport("user32.dll")] private static extern uint GetDpiForWindow(IntPtr hWnd);

        [StructLayout(LayoutKind.Sequential)] public struct POINT { public int X; public int Y; }
        private static readonly IntPtr HWND_TOPMOST = new IntPtr(-1);
        private const uint SWP_NOSIZE = 0x0001;
        private const uint SWP_NOMOVE = 0x0002;

        private readonly NoteReminder _reminder;
        private MediaPlayer? _audioPlayer;
        private MediaSource? _audioSource;
        private bool _audioCleanedUp;

        public NoteReminderOverlay(NoteReminder reminder)
        {
            _reminder = reminder;
            this.InitializeComponent();
            this.Closed += NoteReminderOverlay_Closed;

            ConfigureOverlay();
            PopulateContent();
            PlayReminderSound();
        }

        private void NoteReminderOverlay_Closed(object sender, WindowEventArgs args)
        {
            StopAudio();
        }

        private void ConfigureOverlay()
        {
            IntPtr hWnd = WindowNative.GetWindowHandle(this);
            var windowId = Win32Interop.GetWindowIdFromWindow(hWnd);
            var appWindow = AppWindow.GetFromWindowId(windowId);

            var presenter = (OverlappedPresenter)appWindow.Presenter;
            presenter.SetBorderAndTitleBar(false, false);
            presenter.IsAlwaysOnTop = true;
            presenter.IsResizable = false;

            int exStyle = GetWindowLong(hWnd, GWL_EXSTYLE);
            SetWindowLong(hWnd, GWL_EXSTYLE, exStyle | WS_EX_TOOLWINDOW | WS_EX_TOPMOST);
            SetWindowPos(hWnd, HWND_TOPMOST, 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE);

            // Get display where mouse is currently located
            GetCursorPos(out POINT cursorPoint);
            var displayArea = DisplayArea.GetFromPoint(
                new Windows.Graphics.PointInt32(cursorPoint.X, cursorPoint.Y),
                DisplayAreaFallback.Primary);

            // Calculate DPI scaling to avoid clipping on high-DPI displays (125%, 150%, etc.)
            uint dpi = GetDpiForWindow(hWnd);
            float scale = dpi > 0 ? (float)dpi / 96f : 1.0f;

            int width = (int)Math.Round(450 * scale);
            int height = (int)Math.Round(450 * scale);

            int x = displayArea.WorkArea.X + (displayArea.WorkArea.Width - width) / 2;
            int y = displayArea.WorkArea.Y + (displayArea.WorkArea.Height - height) / 2;

            appWindow.MoveAndResize(new Windows.Graphics.RectInt32(x, y, width, height));
        }

        private void PopulateContent()
        {
            NoteText.Text = _reminder.NoteText;

            string dateStr = _reminder.ScheduledAt.ToString("ddd, dd MMM yyyy");
            string timeStr = _reminder.ScheduledAt.ToString("h:mm tt");

            if (_reminder.ScheduledAt <= DateTime.Now)
            {
                ScheduleText.Text = $"{dateStr} • {timeStr} (Overdue)";
            }
            else
            {
                ScheduleText.Text = $"{dateStr} • {timeStr}";
            }
        }

        private void PlayReminderSound()
        {
            if (HydrateMe.Desktop.Services.SoundService.IsMuted) return;

            try
            {
                string audioPath = HydrateMe.Desktop.Services.SoundService.GetSoundFilePath();
                if (System.IO.File.Exists(audioPath))
                {
                    _audioSource = MediaSource.CreateFromUri(new Uri(audioPath));
                    _audioPlayer = new MediaPlayer
                    {
                        Volume = HydrateMe.Desktop.Services.SoundService.Volume,
                        AutoPlay = true
                    };
                    AudioPlayer.SetMediaPlayer(_audioPlayer);
                    _audioPlayer.Source = _audioSource;
                    _audioPlayer.Play();
                }
            }
            catch { }
        }

        private void StopAudio()
        {
            if (_audioCleanedUp) return;
            _audioCleanedUp = true;

            try
            {
                if (_audioPlayer != null)
                {
                    _audioPlayer.Pause();
                    _audioPlayer.Source = null;
                }
                AudioPlayer.SetMediaPlayer(null);
            }
            catch { }

            try { _audioSource?.Dispose(); } catch { }
            _audioSource = null;
            try { _audioPlayer?.Dispose(); } catch { }
            _audioPlayer = null;
        }

        private void OK_Click(object sender, RoutedEventArgs e)
        {
            StopAudio();
            NoteReminderScheduler.Instance.AcknowledgeReminder(_reminder.Id);
            this.Close();
        }

        private void EditSchedule_Click(object sender, RoutedEventArgs e)
        {
            StopAudio();
            // Navigate the main window to NoteReminderPage in edit mode
            MainWindow.NavigateToNoteReminder(_reminder.Id);

            // Mark as acknowledged so it doesn't re-fire while editing
            NoteReminderScheduler.Instance.AcknowledgeReminder(_reminder.Id);
            this.Close();
        }
    }
}
