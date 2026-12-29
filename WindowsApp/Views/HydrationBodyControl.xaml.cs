using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using System;
using Windows.Foundation;
using Windows.UI.ViewManagement;

namespace HydrateMe.Desktop.Views
{
    public sealed partial class HydrationBodyControl : UserControl
    {
        // Visual bounds
        private const double FeetY = 462.0; // bottom of feet
        private const double HeadY = 20.0;  // top of head
        private const double HeightSpan = FeetY - HeadY; // 442px fillable height

        // Animation & State
        private DispatcherTimer? _waveTimer;
        private readonly UISettings _uiSettings = new();
        private bool _isLoaded = false;
        private double _wavePhase = 0;
        private double _currentLevelY = FeetY;
        private double _targetLevelY = FeetY;

        // Reusable geometry objects (eliminates per-frame GC allocations)
        private readonly PathFigure _surfaceFigure;
        private readonly QuadraticBezierSegment _surfaceSeg1;
        private readonly QuadraticBezierSegment _surfaceSeg2;
        private readonly LineSegment _surfaceLineRight;
        private readonly LineSegment _surfaceLineLeft;

        private readonly PathFigure _highlightFigure;
        private readonly QuadraticBezierSegment _highlightSeg1;
        private readonly QuadraticBezierSegment _highlightSeg2;

        private readonly PathFigure _backFigure;
        private readonly QuadraticBezierSegment _backSeg1;
        private readonly QuadraticBezierSegment _backSeg2;
        private readonly LineSegment _backLineRight;
        private readonly LineSegment _backLineLeft;

        public double Percentage { get; private set; } = 0;
        public string CurrentStage { get; private set; } = "Stage 1: Seed / Starting";
        public event Action<double, string>? ProgressUpdated;

        public HydrationBodyControl()
        {
            this.InitializeComponent();

            // Pre-allocate wave geometries once and mutate their points in-place
            _surfaceSeg1 = new QuadraticBezierSegment();
            _surfaceSeg2 = new QuadraticBezierSegment();
            _surfaceLineRight = new LineSegment();
            _surfaceLineLeft = new LineSegment();
            _surfaceFigure = new PathFigure { IsClosed = true };
            _surfaceFigure.Segments.Add(_surfaceSeg1);
            _surfaceFigure.Segments.Add(_surfaceSeg2);
            _surfaceFigure.Segments.Add(_surfaceLineRight);
            _surfaceFigure.Segments.Add(_surfaceLineLeft);
            var surfaceGeo = new PathGeometry();
            surfaceGeo.Figures.Add(_surfaceFigure);
            WaveSurface.Data = surfaceGeo;

            _highlightSeg1 = new QuadraticBezierSegment();
            _highlightSeg2 = new QuadraticBezierSegment();
            _highlightFigure = new PathFigure { IsClosed = false };
            _highlightFigure.Segments.Add(_highlightSeg1);
            _highlightFigure.Segments.Add(_highlightSeg2);
            var highlightGeo = new PathGeometry();
            highlightGeo.Figures.Add(_highlightFigure);
            WaveHighlight.Data = highlightGeo;

            _backSeg1 = new QuadraticBezierSegment();
            _backSeg2 = new QuadraticBezierSegment();
            _backLineRight = new LineSegment();
            _backLineLeft = new LineSegment();
            _backFigure = new PathFigure { IsClosed = true };
            _backFigure.Segments.Add(_backSeg1);
            _backFigure.Segments.Add(_backSeg2);
            _backFigure.Segments.Add(_backLineRight);
            _backFigure.Segments.Add(_backLineLeft);
            var backGeo = new PathGeometry();
            backGeo.Figures.Add(_backFigure);
            WaveBackdrop.Data = backGeo;

            this.Loaded += HydrationBodyControl_Loaded;
            this.Unloaded += HydrationBodyControl_Unloaded;

            // Initialize at 0%
            SetHydration(0, animate: false);
        }

        private void HydrationBodyControl_Loaded(object sender, RoutedEventArgs e)
        {
            _isLoaded = true;
            MainWindow.ActivityStateChanged -= MainWindow_ActivityStateChanged;
            MainWindow.ActivityStateChanged += MainWindow_ActivityStateChanged;
            UpdateAnimationRunningState();
        }

        private void HydrationBodyControl_Unloaded(object sender, RoutedEventArgs e)
        {
            _isLoaded = false;
            MainWindow.ActivityStateChanged -= MainWindow_ActivityStateChanged;
            StopWaveAnimation();
        }

        private void MainWindow_ActivityStateChanged(bool isActive)
        {
            UpdateAnimationRunningState();
        }

        private bool ShouldAnimate()
        {
            if (!_isLoaded || !MainWindow.IsWindowActive) return false;

            bool levelMoving = Math.Abs(_targetLevelY - _currentLevelY) > 0.4;
            bool waveVisible = Percentage > 0.0 && Percentage < 100.0;

            if (!_uiSettings.AnimationsEnabled) return levelMoving;
            return levelMoving || waveVisible;
        }

        private void UpdateAnimationRunningState()
        {
            if (ShouldAnimate())
            {
                StartWaveAnimation();
            }
            else
            {
                StopWaveAnimation();
            }
        }

        public void StartWaveAnimation()
        {
            if (!_isLoaded || !MainWindow.IsWindowActive) return;

            if (_waveTimer == null)
            {
                _waveTimer = new DispatcherTimer();
                _waveTimer.Interval = TimeSpan.FromMilliseconds(50); // Smooth 20 FPS, low CPU/GPU usage
                _waveTimer.Tick += WaveTimer_Tick;
            }

            if (!_waveTimer.IsEnabled)
            {
                _waveTimer.Start();
            }
        }

        public void StopWaveAnimation()
        {
            if (_waveTimer != null && _waveTimer.IsEnabled)
            {
                _waveTimer.Stop();
            }
        }

        /// <summary>
        /// Sets the hydration percentage (e.g. 0 to 120+) and animates the rising water.
        /// </summary>
        public void SetHydration(double percentage, bool animate = true)
        {
            Percentage = percentage;
            CurrentStage = CalculateStage(percentage);

            double clamped = Math.Clamp(percentage, 0.0, 100.0);
            _targetLevelY = FeetY - (clamped / 100.0) * HeightSpan;

            if (!animate || !_uiSettings.AnimationsEnabled || !MainWindow.IsWindowActive)
            {
                _currentLevelY = _targetLevelY;
                UpdateWaterClipping(_currentLevelY);
                if (percentage > 0.0 && percentage < 100.0)
                {
                    RenderWaveSurface(_currentLevelY, _wavePhase);
                }
            }

            UpdateAnimationRunningState();
            ProgressUpdated?.Invoke(Percentage, CurrentStage);
        }

        private string CalculateStage(double pct)
        {
            if (pct >= 100.0)
            {
                return "Stage 5: Fully Filled Body (Daily Goal Reached!)";
            }
            if (pct >= 75.0)
            {
                return "Stage 4: Half Body Filled (Almost There)";
            }
            if (pct >= 50.0)
            {
                return "Stage 3: Growing Water Level (Building Progress)";
            }
            if (pct >= 25.0)
            {
                return "Stage 2: Lower Body";
            }
            return "Stage 1: Seed / Starting";
        }

        private void WaveTimer_Tick(object? sender, object e)
        {
            if (!MainWindow.IsWindowActive)
            {
                StopWaveAnimation();
                return;
            }

            // 1. Smoothly interpolate water level towards target
            double diff = _targetLevelY - _currentLevelY;
            if (Math.Abs(diff) > 0.4)
            {
                _currentLevelY += diff * 0.16; // Smooth liquid viscosity easing at 20 FPS
                UpdateWaterClipping(_currentLevelY);
            }
            else if (_currentLevelY != _targetLevelY)
            {
                _currentLevelY = _targetLevelY;
                UpdateWaterClipping(_currentLevelY);
            }

            // Stop timer immediately if nothing left to animate (0% or 100%+ settled)
            if (Percentage <= 0.0 || Percentage >= 100.0 || !_uiSettings.AnimationsEnabled)
            {
                if (Math.Abs(_targetLevelY - _currentLevelY) <= 0.4)
                {
                    StopWaveAnimation();
                }
                WaveCanvas.Visibility = Visibility.Collapsed;
                return;
            }

            // 2. Animate the gentle surface waves
            _wavePhase += 0.14;
            if (_wavePhase > Math.PI * 2) _wavePhase -= Math.PI * 2;

            RenderWaveSurface(_currentLevelY, _wavePhase);
        }

        private void UpdateWaterClipping(double levelY)
        {
            if (Percentage <= 0.0)
            {
                WaterFillPath.Visibility = Visibility.Collapsed;
                WaveCanvas.Visibility = Visibility.Collapsed;
                GlowAura.Opacity = 0.05;
                return;
            }

            WaterFillPath.Visibility = Visibility.Visible;

            // Clip strictly from current water height down to bottom
            double height = Math.Max(0, 480 - levelY);
            WaterClipRect.Rect = new Rect(0, levelY, 260, height);

            if (Percentage >= 100.0)
            {
                // Fully filled - subtle celebratory glow
                WaveCanvas.Visibility = Visibility.Collapsed;
                GlowAura.Opacity = 0.45;
            }
            else
            {
                WaveCanvas.Visibility = Visibility.Visible;
                GlowAura.Opacity = 0.12 + (Percentage / 100.0) * 0.18;
            }
        }

        private void RenderWaveSurface(double levelY, double phase)
        {
            if (Percentage <= 0.0 || Percentage >= 100.0)
            {
                WaveCanvas.Visibility = Visibility.Collapsed;
                return;
            }

            // Estimate body width at the current water height to keep the wave surface clean and compact
            double halfWidth = GetBodyHalfWidthAtY(levelY);
            double leftX = Math.Max(20, 130 - halfWidth);
            double rightX = Math.Min(240, 130 + halfWidth);
            double waveWidth = rightX - leftX;

            if (waveWidth < 10)
            {
                WaveCanvas.Visibility = Visibility.Collapsed;
                return;
            }

            WaveCanvas.Visibility = Visibility.Visible;

            const double amp1 = 3.2;
            const double amp2 = 2.0;

            double midX1 = leftX + waveWidth * 0.33;
            double midX = leftX + waveWidth * 0.5;
            double midX2 = leftX + waveWidth * 0.66;

            double yOffset1 = Math.Sin(phase) * amp1;
            double yOffset2 = Math.Cos(phase) * amp1;
            double yOffsetBack = Math.Sin(phase * 1.3) * amp2;

            // Mutate existing geometries in-place (zero allocations)
            var startPt = new Point(leftX, levelY);
            var ctrl1 = new Point(midX1, levelY + yOffset1);
            var midPt = new Point(midX, levelY);
            var ctrl2 = new Point(midX2, levelY - yOffset2);
            var endPt = new Point(rightX, levelY);

            _surfaceFigure.StartPoint = startPt;
            _surfaceSeg1.Point1 = ctrl1;
            _surfaceSeg1.Point2 = midPt;
            _surfaceSeg2.Point1 = ctrl2;
            _surfaceSeg2.Point2 = endPt;
            _surfaceLineRight.Point = new Point(rightX, levelY + 14);
            _surfaceLineLeft.Point = new Point(leftX, levelY + 14);

            _highlightFigure.StartPoint = startPt;
            _highlightSeg1.Point1 = ctrl1;
            _highlightSeg1.Point2 = midPt;
            _highlightSeg2.Point1 = ctrl2;
            _highlightSeg2.Point2 = endPt;

            double backY = levelY - 1;
            _backFigure.StartPoint = new Point(leftX, backY);
            _backSeg1.Point1 = new Point(midX1, levelY - yOffsetBack);
            _backSeg1.Point2 = new Point(midX, backY);
            _backSeg2.Point1 = new Point(midX2, levelY + yOffsetBack);
            _backSeg2.Point2 = new Point(rightX, backY);
            _backLineRight.Point = new Point(rightX, levelY + 12);
            _backLineLeft.Point = new Point(leftX, levelY + 12);
        }

        /// <summary>
        /// Returns the approximate half-width of the human silhouette at given Y coordinate
        /// so the water surface wave neatly fits the contours of the body.
        /// </summary>
        private static double GetBodyHalfWidthAtY(double y)
        {
            if (y < 20 || y > 465) return 0;
            if (y <= 85) return 30;  // Head
            if (y <= 105) return 16; // Neck
            if (y <= 135) return 56; // Shoulders
            if (y <= 180) return 48; // Chest & arms
            if (y <= 240) return 38; // Waist
            if (y <= 300) return 44; // Hips / Pelvis
            if (y <= 360) return 40; // Thighs
            if (y <= 420) return 34; // Knees / Calves
            return 32;               // Ankles & Feet
        }
    }
}
