using System;
using Android.Content;
using Android.Graphics;
using Android.Views;
using Android.Util;

namespace Android_Multimedia
{
    // Lightweight VU meter view without native Visualizer dependency.
    // Call SetLevel(float 0..1) from audio playback code to drive the display.
    public class VUMeterView : View
    {
        Paint barPaint = new Paint(PaintFlags.AntiAlias);
        Paint bgPaint = new Paint();
        float[] levels;
        int bars = 8;

        public VUMeterView(Context context) : base(context)
        {
            Init();
        }

        // Added constructors to support inflation from XML layouts
        public VUMeterView(Context context, IAttributeSet attrs) : base(context, attrs)
        {
            Init();
        }

        public VUMeterView(Context context, IAttributeSet attrs, int defStyle) : base(context, attrs, defStyle)
        {
            Init();
        }

        void Init()
        {
            barPaint.Color = Color.Argb(255, 0, 200, 83); // green
            bgPaint.Color = Color.Argb(48, 0, 0, 0);
            levels = new float[bars];
        }

        // External callers should call this with a normalized level between 0 and 1.
        public void SetLevel(float level)
        {
            if (level < 0) level = 0; if (level > 1) level = 1;
            // smooth by shifting
            for (int i = levels.Length - 1; i > 0; i--)
                levels[i] = levels[i - 1] * 0.85f;
            levels[0] = Math.Max(levels[0] * 0.6f, level);
            PostInvalidateOnAnimation();
        }

        protected override void OnDraw(Canvas canvas)
        {
            base.OnDraw(canvas);
            int w = Width;
            int h = Height;
            if (w <= 0 || h <= 0) return;

            canvas.DrawRect(0, 0, w, h, bgPaint);

            int gap = Math.Max(4, w / 100);
            int barWidth = (w - gap * (bars + 1)) / bars;
            for (int i = 0; i < bars; i++)
            {
                float lv = levels[i];
                float barH = lv * h;
                float left = gap + i * (barWidth + gap);
                float top = h - barH;
                canvas.DrawRoundRect(new RectF(left, top, left + barWidth, h), 6, 6, barPaint);
            }
        }
    }
}
