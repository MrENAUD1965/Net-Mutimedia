using Android.Content;
using Android.Graphics;
using Android.Util;
using Android.Views;

namespace Android_Multimedia
{
    // CircularVisualizerView draws radial bars arranged around a circle.
    public class CircularVisualizerView : View, IVisualizer
    {
        readonly Paint barPaint = new Paint(PaintFlags.AntiAlias | PaintFlags.FilterBitmap);
        readonly Paint peakPaint = new Paint(PaintFlags.AntiAlias) { Color = Color.White };

        float[] levels = new float[0];
        float[] peaks = new float[0];

        static float _decayOnDown = 0.92f;
        static float _peakDecay = 0.88f;
        public static float DecayOnDown { get => _decayOnDown; set => _decayOnDown = Math.Max(0.5f, Math.Min(0.995f, value)); }
        public static float PeakDecay { get => _peakDecay; set => _peakDecay = Math.Max(0.6f, Math.Min(0.995f, value)); }

        // color tuning uses global VisualizerView colors and gradient intensity
        public static Color PrimaryColor { get => VisualizerView.BaseColor; set => VisualizerView.BaseColor = value; }
        public static Color SecondaryColor { get => VisualizerView.AccentColor; set => VisualizerView.AccentColor = value; }

        // Preferred band count if caller wants to set it; otherwise derived from input
        public int Bands { get; set; } = VisualizerView.DefaultBands;

        public CircularVisualizerView(Context context) : base(context) { Init(); }
        public CircularVisualizerView(Context context, IAttributeSet attrs) : base(context, attrs) { Init(); }

        void Init()
        {
            barPaint.SetStyle(Paint.Style.Fill);
            peakPaint.SetStyle(Paint.Style.Fill);
            barPaint.Color = Color.Rgb(33, 150, 243);
        }

        public void UpdateLevels(float[]? newLevels)
        {
            if (newLevels == null) newLevels = new float[0];
            if (levels.Length != newLevels.Length)
            {
                levels = new float[newLevels.Length];
                peaks = new float[newLevels.Length];
            }

            for (int i = 0; i < newLevels.Length; i++)
            {
                float v = Math.Max(0f, Math.Min(1f, newLevels[i]));
                if (v >= levels[i]) levels[i] = v; else levels[i] = levels[i] * DecayOnDown + v * (1 - DecayOnDown);
                if (levels[i] >= peaks[i]) peaks[i] = levels[i]; else { peaks[i] *= PeakDecay; if (peaks[i] < 0.01f) peaks[i] = 0f; }
            }

            Invalidate();
        }

        protected override void OnDraw(Canvas canvas)
        {
            base.OnDraw(canvas);
            if (levels == null || levels.Length == 0) return;

            int w = Width;
            int h = Height;
            int count = levels.Length;
            if (count == 0) return;

            float cx = w / 2f;
            float cy = h / 2f;
            float radius = Math.Min(cx, cy) * 0.55f;
            float barMax = Math.Min(cx, cy) - radius - 8f;

            for (int i = 0; i < count; i++)
            {
                float t = (float)i / count;
                float angle = t * 360f;
                float val = Math.Max(0f, Math.Min(1f, levels[i]));
                float len = val * barMax;

                float rad = (float)(angle * Math.PI / 180.0);
                float sx = cx + (float)Math.Cos(rad) * radius;
                float sy = cy + (float)Math.Sin(rad) * radius;
                float ex = cx + (float)Math.Cos(rad) * (radius + len);
                float ey = cy + (float)Math.Sin(rad) * (radius + len);

                // line width based on count
                float stroke = Math.Max(1f, 6f - (count / 8f));
                barPaint.StrokeWidth = stroke;
                barPaint.SetStyle(Paint.Style.Stroke);
                // color blend using global gradient intensity
                float blend = (float)i / Math.Max(1, count - 1);
                float tint = Math.Min(1f, blend * VisualizerView.GradientIntensity);
                int col = VisualizerView.BlendColors(VisualizerView.BaseColor, VisualizerView.AccentColor, tint);
                barPaint.Color = new Color(col);
                canvas.DrawLine(sx, sy, ex, ey, barPaint);

                // draw peak as a small circle at end
                float p = Math.Max(0f, Math.Min(1f, peaks[i]));
                float px = cx + (float)Math.Cos(rad) * (radius + p * barMax);
                float py = cy + (float)Math.Sin(rad) * (radius + p * barMax);
                peakPaint.Color = Color.Argb(200, 255, 255, 255);
                canvas.DrawCircle(px, py, stroke, peakPaint);
            }
        }
    }
}
