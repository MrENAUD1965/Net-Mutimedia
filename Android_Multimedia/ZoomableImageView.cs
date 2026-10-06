using Android.Content;
using Android.Graphics;
using Android.Util;
using Android.Views;
using Android.Widget;
using System;

namespace Android_Multimedia
{
    // Simple Zoomable ImageView using ScaleGestureDetector and GestureDetector for fling
    public class ZoomableImageView : ImageView, ScaleGestureDetector.IOnScaleGestureListener, GestureDetector.IOnGestureListener
    {
        ScaleGestureDetector? scaleDetector;
        GestureDetector? gestureDetector;
        float scaleFactor = 1.0f;
        float focusX = 0f, focusY = 0f;
        float translateX = 0f, translateY = 0f;
        float lastTouchX, lastTouchY;
        int activePointerId = -1;

        public ZoomableImageView(Context context) : base(context) { Init(context); }
        public ZoomableImageView(Context context, IAttributeSet attrs) : base(context, attrs) { Init(context); }
        public ZoomableImageView(Context context, IAttributeSet attrs, int defStyle) : base(context, attrs, defStyle) { Init(context); }

        void Init(Context context)
        {
            scaleDetector = new ScaleGestureDetector(context, this);
            gestureDetector = new GestureDetector(context, this);
            SetScaleType(ScaleType.Matrix);
        }

        public override bool OnTouchEvent(MotionEvent? e)
        {
            if (e == null) return false;
            scaleDetector?.OnTouchEvent(e);
            gestureDetector?.OnTouchEvent(e);

            switch (e.Action & MotionEventActions.Mask)
            {
                case MotionEventActions.Down:
                    lastTouchX = e.GetX();
                    lastTouchY = e.GetY();
                    activePointerId = e.GetPointerId(0);
                    break;
                case MotionEventActions.Move:
                    int pointerIndex = e.FindPointerIndex(activePointerId);
                    if (pointerIndex != -1 && !(scaleDetector?.IsInProgress ?? false))
                    {
                        float x = e.GetX(pointerIndex);
                        float y = e.GetY(pointerIndex);
                        float dx = x - lastTouchX;
                        float dy = y - lastTouchY;
                        translateX += dx;
                        translateY += dy;
                        lastTouchX = x;
                        lastTouchY = y;
                        UpdateMatrix();
                    }
                    break;
                case MotionEventActions.Up:
                case MotionEventActions.Cancel:
                    activePointerId = -1;
                    break;
                case MotionEventActions.PointerUp:
                    int pointerIndexUp = e.ActionIndex;
                    int pointerId = e.GetPointerId(pointerIndexUp);
                    if (pointerId == activePointerId)
                    {
                        int newIndex = pointerIndexUp == 0 ? 1 : 0;
                        lastTouchX = e.GetX(newIndex);
                        lastTouchY = e.GetY(newIndex);
                        activePointerId = e.GetPointerId(newIndex);
                    }
                    break;
            }

            return true;
        }

        void UpdateMatrix()
        {
            try
            {
                // Ensure translation is within allowed bounds before applying
                ClampTranslation();

                var mat = new Matrix();
                mat.PostScale(scaleFactor, scaleFactor, focusX, focusY);
                mat.PostTranslate(translateX, translateY);
                ImageMatrix = mat;
                Invalidate();
            }
            catch (Exception) { }
        }

        // Reset zoom/translation to default (centered, 1x)
        public void ResetTransform()
        {
            try
            {
                scaleFactor = 1.0f;
                // center focus
                focusX = Width / 2f;
                focusY = Height / 2f;
                translateX = 0f;
                translateY = 0f;
                ClampTranslation();
                UpdateMatrix();
            }
            catch (Exception) { }
        }

        void ClampTranslation()
        {
            try
            {
                var d = Drawable;
                if (d == null) return;

                float drawableWidth = d.IntrinsicWidth;
                float drawableHeight = d.IntrinsicHeight;
                if (drawableWidth <= 0 || drawableHeight <= 0) return;

                float viewWidth = Width;
                float viewHeight = Height;

                float scaledWidth = drawableWidth * scaleFactor;
                float scaledHeight = drawableHeight * scaleFactor;

                // Horizontal clamp
                if (scaledWidth <= viewWidth)
                {
                    // Center horizontally
                    translateX = (viewWidth - scaledWidth) / 2f;
                }
                else
                {
                    float minX = viewWidth - scaledWidth;
                    float maxX = 0f;
                    if (translateX < minX) translateX = minX;
                    if (translateX > maxX) translateX = maxX;
                }

                // Vertical clamp
                if (scaledHeight <= viewHeight)
                {
                    // Center vertically
                    translateY = (viewHeight - scaledHeight) / 2f;
                }
                else
                {
                    float minY = viewHeight - scaledHeight;
                    float maxY = 0f;
                    if (translateY < minY) translateY = minY;
                    if (translateY > maxY) translateY = maxY;
                }
            }
            catch (Exception) { }
        }

        // ScaleGestureDetector callbacks
        public bool OnScale(ScaleGestureDetector detector)
        {
            scaleFactor *= detector.ScaleFactor;
            // Limit scale range
            scaleFactor = Math.Max(0.5f, Math.Min(scaleFactor, 5.0f));
            focusX = detector.FocusX;
            focusY = detector.FocusY;
            UpdateMatrix();
            return true;
        }

        public bool OnScaleBegin(ScaleGestureDetector detector)
        {
            return true;
        }

        public void OnScaleEnd(ScaleGestureDetector detector) { }

        // GestureDetector callbacks (basic fling is handled)
        public bool OnDown(MotionEvent e) { return true; }
        public bool OnFling(MotionEvent? e1, MotionEvent? e2, float velocityX, float velocityY)
        {
            // If motion events are null, ignore fling.
            if (e1 == null || e2 == null) return false;
            // Simple fling: translate by a fraction of the velocity
            translateX += velocityX / 1000f * 100f;
            translateY += velocityY / 1000f * 100f;
            UpdateMatrix();
            return true;
        }
        public void OnLongPress(MotionEvent e) { }
        public bool OnScroll(MotionEvent? e1, MotionEvent? e2, float distanceX, float distanceY) { return false; }
        public void OnShowPress(MotionEvent e) { }
        public bool OnSingleTapUp(MotionEvent? e) { return false; }
    }
}
