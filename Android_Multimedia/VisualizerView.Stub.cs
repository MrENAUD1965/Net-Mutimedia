using System;
using Android.Content;
using Android.Views;
using Android.Graphics;
using System.Threading;
using System.Threading.Tasks;

namespace Android_Multimedia
{
    // Lightweight stub of VisualizerView that renders simple bars so the demo shows output.
    // Replace with the real implementation when available.
    public class VisualizerView : View
    {
        public enum VisualizerDisplayMode { Bars, LevelMeter }
        public enum LevelMeterOrientation { Vertical, Horizontal }

        public const int DefaultBands = 24;

        // static styling members used by other visualizer types
        public static Color BaseColor { get; set; } = Color.Black;
        public static Color AccentColor { get; set; } = Color.White;
        public static float CornerRadiusDp { get; set; } = 3f;
        public static float GradientIntensity { get; set; } = 1f;

        public static int BlendColors(Color a, Color b, float t)
        {
            int ia = (int)(255 * t);
            return Color.Argb(ia, (int)(a.R * (1 - t) + b.R * t), (int)(a.G * (1 - t) + b.G * t), (int)(a.B * (1 - t) + b.B * t));
        }

        readonly Paint _bgPaint = new Paint { Color = Color.Black };
        readonly Paint _barPaint = new Paint { Color = Color.Argb(255, 0, 200, 255), AntiAlias = true };
        readonly Paint _meterPaint = new Paint { Color = AccentColor, AntiAlias = true };
        readonly Paint _ledOnPaint = new Paint { Color = AccentColor, AntiAlias = true };
        readonly Paint _ledOffPaint = new Paint { Color = Color.Argb(48, 0, 0, 0), AntiAlias = true };
        readonly object _lock = new object();
        float[] _levels = new float[DefaultBands];

        public VisualizerView(Context context) : base(context)
        {
            // ensure OnDraw is called
            SetWillNotDraw(false);
            // make view visibly distinct for debugging
            SetBackgroundColor(Color.DarkGray);

            // initialize paints with current theme colors
            _bgPaint.Color = BaseColor;
            _meterPaint.Color = AccentColor;
            _ledOnPaint.Color = AccentColor;
            _ledOffPaint.Color = Color.Argb(48, (int)(AccentColor.R), (int)(AccentColor.G), (int)(AccentColor.B));
        }
        public VisualizerView(Context context, Android.Util.IAttributeSet attrs) : base(context, attrs)
        {
            // ensure OnDraw is called
            SetWillNotDraw(false);
            // make view visibly distinct for debugging
            SetBackgroundColor(Color.DarkGray);

            _bgPaint.Color = BaseColor;
            _meterPaint.Color = AccentColor;
            _ledOnPaint.Color = AccentColor;
            _ledOffPaint.Color = Color.Argb(48, (int)(AccentColor.R), (int)(AccentColor.G), (int)(AccentColor.B));
        }

        public VisualizerDisplayMode DisplayMode { get; set; } = VisualizerDisplayMode.Bars;
        public LevelMeterOrientation MeterOrientation { get; set; } = LevelMeterOrientation.Vertical;
        // When true the view will measure itself to the device screen size (pixels)
        // so drawing uses the full device display area. Default true so the visualizer
        // fills the screen when used as the activity content view.
        public bool UseFullScreenSize { get; set; } = true;
        public bool UseFakeInput { get; set; }
        public bool UseLedMode { get; set; }
        public int LedCount { get; set; }
        public bool UseLedZones { get; set; }

        // Control lifecycle for the view. Start will begin a fake input producer when
        // UseFakeInput is true. Stop cancels any running producer.
        CancellationTokenSource? _cts;

        public void Start()
        {
            // if already running, no-op
            if (_cts != null) return;

            if (!UseFakeInput) return;

            _cts = new CancellationTokenSource();
            var token = _cts.Token;

            // Background producer — updates levels and lets VisualizerView post invalidation safely
            Task.Run(async () =>
            {
                var rand = new Random();
                int bands = DefaultBands;
                while (!token.IsCancellationRequested)
                {
                    try
                    {
                        if (rand.NextDouble() < 0.2)
                        {
                            UpdateLevels(new float[] { (float)rand.NextDouble() });
                        }
                        else
                        {
                            var levels = new float[bands];
                            for (int i = 0; i < bands; i++) levels[i] = (float)rand.NextDouble();
                            UpdateLevels(levels);
                        }

                        await Task.Delay(50, token).ConfigureAwait(false);
                    }
                    catch (TaskCanceledException) { break; }
                    catch { /* ignore transient errors */ }
                }
            }, token);
        }

        public void Stop()
        {
            if (_cts == null) return;
            try { _cts.Cancel(); } catch { }
            try { _cts.Dispose(); } catch { }
            _cts = null;
        }

        protected override void OnDetachedFromWindow()
        {
            // ensure background producer is stopped when view is removed
            Stop();
            base.OnDetachedFromWindow();
        }

        public void UpdateLevels(float[] levels)
        {
            if (levels == null) return;
            try { Android.Util.Log.Debug("VisualizerView", $"UpdateLevels len={levels.Length}"); } catch { }
            lock (_lock)
            {
                // If the incoming levels array is a single aggregated VU level, expand it across bands
                if (levels.Length == 1 && _levels.Length > 1)
                {
                    float v = Math.Max(0f, Math.Min(1f, levels[0]));
                    for (int i = 0; i < _levels.Length; i++) _levels[i] = v;
                }
                else
                {
                    int n = Math.Min(levels.Length, _levels.Length);
                    for (int i = 0; i < n; i++) _levels[i] = Math.Max(0f, Math.Min(1f, levels[i]));
                    for (int i = n; i < _levels.Length; i++) _levels[i] = 0f;
                }
            }
            // request redraw on UI thread
            PostInvalidateOnAnimation();
        }

        // Provide a reasonable measured height if the layout uses WrapContent
        protected override void OnMeasure(int widthMeasureSpec, int heightMeasureSpec)
        {
            // If requested, measure to the full device display size so the view draws
            // using the screen pixel dimensions regardless of parent layout.
            if (UseFullScreenSize)
            {
                var dm = Context.Resources.DisplayMetrics;
                int screenW = dm.WidthPixels;
                int screenH = dm.HeightPixels;
                SetMeasuredDimension(screenW, screenH);
                return;
            }

            // if layout height is wrap_content, ensure a sensible default height
            if (LayoutParameters != null && LayoutParameters.Height == ViewGroup.LayoutParams.WrapContent)
            {
                int defaultDp = 120;
                int defaultPx = (int)(defaultDp * Context.Resources.DisplayMetrics.Density);
                int w = MeasureSpec.GetSize(widthMeasureSpec);
                int h = ResolveSize(defaultPx, heightMeasureSpec);
                SetMeasuredDimension(w, h);
                return;
            }
            base.OnMeasure(widthMeasureSpec, heightMeasureSpec);
        }

        protected override void OnDraw(Canvas canvas)
        {
            base.OnDraw(canvas);
            if (canvas == null) return;

            canvas.DrawRect(0, 0, Width, Height, _bgPaint);

            int bands;
            lock (_lock) { bands = _levels?.Length ?? 0; }
            if (bands == 0) return;

            float density = Context.Resources.DisplayMetrics.Density;
            float gap = Math.Max(1f, 4f * density);

            if (DisplayMode == VisualizerDisplayMode.Bars)
            {
                float totalGap = gap * (bands + 1);
                float availableW = Math.Max(1f, Width - totalGap);
                float barW = availableW / bands;

                if (!UseLedMode)
                {
                    for (int i = 0; i < bands; i++)
                    {
                        float level;
                        lock (_lock) { level = _levels[i]; }
                        float x = gap + i * (barW + gap);
                        float barH = level * Height;
                        float top = Height - barH;
                        canvas.DrawRect(x, top, x + barW, Height, _barPaint);
                    }
                }
                else
                {
                    // LED-style bars: draw a vertical LED stack for each band
                    int ledsPerBand = Math.Max(4, LedCount > 0 ? LedCount : 8);
                    float ledGap = Math.Max(1f, 2f * density);
                    float ledAvailableH = Height - (ledGap * (ledsPerBand + 1));
                    float ledH = ledAvailableH / ledsPerBand;

                    for (int i = 0; i < bands; i++)
                    {
                        float level;
                        lock (_lock) { level = _levels[i]; }
                        int lit = (int)Math.Round(level * ledsPerBand);
                        float x = gap + i * (barW + gap);
                        float ledW = barW;
                        for (int l = 0; l < ledsPerBand; l++)
                        {
                            int idx = l; // bottom to top
                            float top = Height - (ledGap + (l + 1) * ledH + l * 0);
                            float left = x;
                            float right = x + ledW;
                            bool on = (l < lit);
                            // LED color zones (green -> yellow -> red)
                            if (on)
                            {
                                float p = (float)l / (ledsPerBand - 1);
                                if (p < 0.6f)
                                    _ledOnPaint.Color = Color.Green;
                                else if (p < 0.85f)
                                    _ledOnPaint.Color = Color.Yellow;
                                else
                                    _ledOnPaint.Color = Color.Red;
                                canvas.DrawRect(left, top, right, top + ledH, _ledOnPaint);
                            }
                            else
                            {
                                canvas.DrawRect(left, top, right, top + ledH, _ledOffPaint);
                            }
                        }
                    }
                }
            }
            else // LevelMeter
            {
                // compute an aggregated level
                float sum = 0f;
                lock (_lock) { for (int i = 0; i < _levels.Length; i++) sum += _levels[i]; }
                float levelAvg = _levels.Length > 0 ? sum / _levels.Length : 0f;

                if (!UseLedMode)
                {
                    if (MeterOrientation == LevelMeterOrientation.Vertical)
                    {
                        float fillH = levelAvg * Height;
                        float top = Height - fillH;
                        canvas.DrawRect(0, top, Width, Height, _meterPaint);
                    }
                    else
                    {
                        float fillW = levelAvg * Width;
                        canvas.DrawRect(0, 0, fillW, Height, _meterPaint);
                    }
                }
                else
                {
                    int leds = Math.Max(4, LedCount > 0 ? LedCount : 16);
                    if (MeterOrientation == LevelMeterOrientation.Vertical)
                    {
                        float ledGap = Math.Max(1f, 2f * density);
                        float ledAvailableH = Height - (ledGap * (leds + 1));
                        float ledH = ledAvailableH / leds;
                        float ledW = Width - 2 * gap;
                        int lit = (int)Math.Round(levelAvg * leds);
                        for (int l = 0; l < leds; l++)
                        {
                            float top = Height - (ledGap + (l + 1) * ledH + l * 0);
                            float left = gap;
                            float right = gap + ledW;
                            bool on = (l < lit);
                            if (on)
                            {
                                float p = (float)l / (leds - 1);
                                if (p < 0.6f) _ledOnPaint.Color = Color.Green; else if (p < 0.85f) _ledOnPaint.Color = Color.Yellow; else _ledOnPaint.Color = Color.Red;
                                canvas.DrawRect(left, top, right, top + ledH, _ledOnPaint);
                            }
                            else
                            {
                                canvas.DrawRect(left, top, right, top + ledH, _ledOffPaint);
                            }
                        }
                    }
                    else
                    {
                        // horizontal LED strip
                        int ledsCount = leds = Math.Max(4, LedCount > 0 ? LedCount : 16);
                        float ledGap = Math.Max(1f, 2f * density);
                        float ledAvailableW = Width - (ledGap * (ledsCount + 1));
                        float ledW = ledAvailableW / ledsCount;
                        float ledH = Height - 2 * gap;
                        int lit = (int)Math.Round(levelAvg * ledsCount);
                        for (int l = 0; l < ledsCount; l++)
                        {
                            float left = ledGap + l * (ledW + ledGap);
                            float top = gap;
                            bool on = (l < lit);
                            if (on)
                            {
                                float p = (float)l / (ledsCount - 1);
                                if (p < 0.6f) _ledOnPaint.Color = Color.Green; else if (p < 0.85f) _ledOnPaint.Color = Color.Yellow; else _ledOnPaint.Color = Color.Red;
                                canvas.DrawRect(left, top, left + ledW, top + ledH, _ledOnPaint);
                            }
                            else
                            {
                                canvas.DrawRect(left, top, left + ledW, top + ledH, _ledOffPaint);
                            }
                        }
                    }
                }
            }
        }
    }
}
