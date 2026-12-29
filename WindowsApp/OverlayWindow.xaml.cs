using HydrateMe.Desktop;
using Microsoft.UI;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using System;
using System.Runtime.InteropServices;
using Windows.Media.Core;
using Windows.Media.Playback;
using WinRT.Interop;
using HydrateMe.Desktop.Database;
using HydrateMe.Desktop.Models;

namespace HydrateMe.Desktop
{
    public sealed partial class OverlayWindow : Window
    {
        private const int GWL_EXSTYLE = -20;
        private const int WS_EX_TOOLWINDOW = 0x00000080;
        private const int WS_EX_TOPMOST = 0x00000008;

        [DllImport("user32.dll")] private static extern int GetWindowLong(IntPtr hWnd, int nIndex);
        [DllImport("user32.dll")] private static extern int SetWindowLong(IntPtr hWnd, int nIndex, int dwNewLong);
        [DllImport("user32.dll")][return: MarshalAs(UnmanagedType.Bool)] private static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter, int X, int Y, int cx, int cy, uint uFlags);
        [DllImport("user32.dll")][return: MarshalAs(UnmanagedType.Bool)] private static extern bool GetCursorPos(out POINT lpPoint);

        [StructLayout(LayoutKind.Sequential)] public struct POINT { public int X; public int Y; }
        private static readonly IntPtr HWND_TOPMOST = new IntPtr(-1);
        private const uint SWP_NOSIZE = 0x0001;
        private const uint SWP_NOMOVE = 0x0002;

        private MediaPlayer? _videoPlayer;
        private MediaSource? _videoSource;
        private MediaPlayer? _audioPlayer;
        private MediaSource? _audioSource;
        private bool _mediaCleanedUp;

        public OverlayWindow()
        {
            this.InitializeComponent();
            this.ExtendsContentIntoTitleBar = true;
            this.Closed += OverlayWindow_Closed;

            ConfigureSystemWideOverlay();

            string videoName = MainWindow.SelectedVideo;
            string rootPath = System.IO.Path.Combine(System.AppDomain.CurrentDomain.BaseDirectory, videoName);
            string assetsPath = System.IO.Path.Combine(System.AppDomain.CurrentDomain.BaseDirectory, "Assets", videoName);
            string? resolvedVideoPath = System.IO.File.Exists(rootPath)
                ? rootPath
                : (System.IO.File.Exists(assetsPath) ? assetsPath : null);

            if (resolvedVideoPath != null)
            {
                try
                {
                    _videoSource = MediaSource.CreateFromUri(new Uri(resolvedVideoPath));
                    _videoPlayer = new MediaPlayer
                    {
                        IsLoopingEnabled = true,
                        IsMuted = true,
                        AutoPlay = true
                    };
                    AnimationPlayer.SetMediaPlayer(_videoPlayer);
                    _videoPlayer.Source = _videoSource;
                    _videoPlayer.Play();
                    ErrorText.Text = "";
                }
                catch
                {
                    ErrorText.Text = $"Could not play video: {videoName}";
                }
            }
            else
            {
                ErrorText.Text = $"CRITICAL ERROR: Windows could not find your video! \n\nI am looking for: {videoName}";
            }

            if (!HydrateMe.Desktop.Services.SoundService.IsMuted)
            {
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
        }

        private void OverlayWindow_Closed(object sender, WindowEventArgs args)
        {
            CleanupMedia();
        }

        private void CleanupMedia()
        {
            if (_mediaCleanedUp) return;
            _mediaCleanedUp = true;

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

            try
            {
                if (_videoPlayer != null)
                {
                    _videoPlayer.Pause();
                    _videoPlayer.Source = null;
                }
                AnimationPlayer.SetMediaPlayer(null);
            }
            catch { }

            try { _videoSource?.Dispose(); } catch { }
            _videoSource = null;
            try { _videoPlayer?.Dispose(); } catch { }
            _videoPlayer = null;
        }

        private void ConfigureSystemWideOverlay()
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

            GetCursorPos(out POINT cursorPoint);
            var displayArea = DisplayArea.GetFromPoint(new Windows.Graphics.PointInt32(cursorPoint.X, cursorPoint.Y), DisplayAreaFallback.Primary);

            // Change these numbers to make the window wider!
            int width = 480;
            int height = 850;

            int x = displayArea.WorkArea.X + (displayArea.WorkArea.Width - width) / 2;
            int y = displayArea.WorkArea.Y + (displayArea.WorkArea.Height - height) / 2;

            appWindow.MoveAndResize(new Windows.Graphics.RectInt32(x, y, width, height));
        }

        // Automatically show or hide the Custom Amount box based on which circle is filled
        private void Radio_Checked(object sender, RoutedEventArgs e)
        {
            if (CustomAmountBox == null) return;
            if (CustomRadio != null && CustomRadio.IsChecked == true)
            {
                CustomAmountBox.Visibility = Visibility.Visible;
            }
            else
            {
                CustomAmountBox.Visibility = Visibility.Collapsed;
            }
        }

        private void DrankWater_Click(object sender, RoutedEventArgs e)
        {
            // Default is 250!
            int amount = 250;

            // If they clicked the custom radio, read the number box instead!
            if (CustomRadio.IsChecked == true)
            {
                amount = double.IsNaN(CustomAmountBox.Value) ? 0 : (int)CustomAmountBox.Value;
            }

            if (amount > 0)
            {
                LogWater(amount); // This sends it to the Garden!
            }
        }

        private void LogWater(int amountMl)
        {
            try
            {
                // Log it permanently to SQLite for the Garden to read
                DatabaseService.Instance.SaveWaterIntake(new WaterIntake
                {
                    AmountMl = amountMl,
                    Source = "Reminder Overlay"
                });

                MainWindow.DrinkCount++;
                MainWindow.ResetTimer(MainWindow.ReminderInterval);
                CleanupMedia();
                this.Close();
            }
            catch (Exception)
            {
                ErrorText.Text = "Database busy! Try clicking again.";
            }
        }

        private void Snooze_Click(object sender, RoutedEventArgs e)
        {
            CleanupMedia();
            MainWindow.ResetTimer(TimeSpan.FromMinutes(5));
            this.Close();
        }

        /// <summary>
        /// Opens the main dashboard window, bringing it to the foreground.
        /// Does not close the overlay — user can still interact with it.
        /// </summary>
        private void Dashboard_Click(object sender, RoutedEventArgs e)
        {
            MainWindow.BringToForeground();
        }
    }
}
