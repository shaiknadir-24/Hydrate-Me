using System;
using System.IO;
using Windows.Media.Core;
using Windows.Media.Playback;

namespace HydrateMe.Desktop.Services
{
    public static class SoundService
    {
        private static readonly object _playerLock = new();
        private static MediaPlayer? _testPlayer;
        private static MediaSource? _testSource;

        public static bool IsMuted
        {
            get
            {
                try
                {
                    if (AppEnvironment.LocalSettings.Values["IsSoundMuted"] is bool m)
                    {
                        return m;
                    }
                }
                catch { }
                return false;
            }
            set
            {
                try
                {
                    AppEnvironment.LocalSettings.Values["IsSoundMuted"] = value;
                }
                catch { }
            }
        }

        public static double Volume
        {
            get
            {
                try
                {
                    if (AppEnvironment.LocalSettings.Values["SoundVolume"] is double d)
                    {
                        return Math.Clamp(d, 0.0, 1.0);
                    }
                    if (AppEnvironment.LocalSettings.Values["SoundVolume"] is int i)
                    {
                        return Math.Clamp(i / 100.0, 0.0, 1.0);
                    }
                }
                catch { }
                return 0.8; // Default 80% volume
            }
            set
            {
                try
                {
                    AppEnvironment.LocalSettings.Values["SoundVolume"] = Math.Clamp(value, 0.0, 1.0);
                }
                catch { }
            }
        }

        public static string GetSoundFilePath()
        {
            return Path.Combine(AppContext.BaseDirectory, "Assets", "notification.mp3");
        }

        public static void ToggleTestSound(Action<bool>? onPlayStateChanged = null)
        {
            try
            {
                bool shouldStart = true;
                lock (_playerLock)
                {
                    if (_testPlayer != null && _testPlayer.PlaybackSession.PlaybackState == MediaPlaybackState.Playing)
                    {
                        DisposePlayerLocked();
                        shouldStart = false;
                    }
                }

                if (!shouldStart)
                {
                    onPlayStateChanged?.Invoke(false);
                    return;
                }

                string path = GetSoundFilePath();
                if (!File.Exists(path))
                {
                    onPlayStateChanged?.Invoke(false);
                    return;
                }

                lock (_playerLock)
                {
                    DisposePlayerLocked();

                    var source = MediaSource.CreateFromUri(new Uri(path));
                    var player = new MediaPlayer
                    {
                        Source = source,
                        Volume = IsMuted ? 0.0 : Volume
                    };

                    player.MediaEnded += (s, e) =>
                    {
                        lock (_playerLock)
                        {
                            if (ReferenceEquals(_testPlayer, player))
                            {
                                DisposePlayerLocked();
                            }
                        }
                        onPlayStateChanged?.Invoke(false);
                    };

                    _testSource = source;
                    _testPlayer = player;
                    _testPlayer.Play();
                }

                onPlayStateChanged?.Invoke(true);
            }
            catch
            {
                StopTestSound();
                onPlayStateChanged?.Invoke(false);
            }
        }

        public static void StopTestSound()
        {
            lock (_playerLock)
            {
                DisposePlayerLocked();
            }
        }

        private static void DisposePlayerLocked()
        {
            try
            {
                if (_testPlayer != null)
                {
                    _testPlayer.Pause();
                    _testPlayer.Source = null;
                    _testPlayer.Dispose();
                    _testPlayer = null;
                }
            }
            catch { }

            try
            {
                _testSource?.Dispose();
                _testSource = null;
            }
            catch { }
        }
    }
}
