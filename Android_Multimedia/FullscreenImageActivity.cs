using System;
using Android.App;
using Android.Content;
using Android.OS;
using Android.Views;
using Android.Widget;
using Android.Graphics;

namespace Android_Multimedia
{
    [Activity(Label = "FullscreenImageActivity", Theme = "@android:style/Theme.Black.NoTitleBar.Fullscreen")]
    public class FullscreenImageActivity : Activity
    {
        const string UriExtra = "image_uri";
        ImageView imageView = null!;
        Android.Net.Uri? uri;

        ScaleGestureDetector? scaleDetector;
        float scaleFactor = 1f;

        protected override void OnCreate(Bundle? savedInstanceState)
        {
            base.OnCreate(savedInstanceState);
            Window.AddFlags(WindowManagerFlags.Fullscreen);
            SetContentView(Resource.Layout.activity_fullscreen_image);

            Android.Util.Log.Debug("FullscreenImageActivity", "Resource.Id.fullscreenImageView=" + Resource.Id.fullscreenImageView);
            var iv = this.SafeFindViewById<ImageView>(Resource.Id.fullscreenImageView);
            if (iv == null)
            {
                Android.Util.Log.Error("FullscreenImageActivity", "Missing view: fullscreenImageView");
                Toast.MakeText(this, "UI error: fullscreen image view missing", ToastLength.Long).Show();
                // Continue but guard usage
                imageView = new ImageView(this);
            }
            else
            {
                imageView = iv;
                Android.Util.Log.Debug("FullscreenImageActivity", "fullscreen image view found=" + (imageView != null));
            }

            var uriString = Intent.GetStringExtra(UriExtra);
            if (!string.IsNullOrEmpty(uriString))
                uri = Android.Net.Uri.Parse(uriString);

            if (uri != null)
                LoadAndShow(uri);

            // Setup pinch-to-zoom
            scaleDetector = new ScaleGestureDetector(this, new ScaleListener(this));
            imageView.SetOnTouchListener(new ViewTouchListener(scaleDetector));

            // Tap to exit
            imageView.Click += (s, e) => Finish();
        }

        void LoadAndShow(Android.Net.Uri uri)
        {
            try
            {
                using var stream = ContentResolver.OpenInputStream(uri);
                if (stream == null)
                {
                    Toast.MakeText(this, "Unable to open image", ToastLength.Short).Show();
                    return;
                }

                var options = new BitmapFactory.Options { InJustDecodeBounds = true };
                stream.Position = 0;
                BitmapFactory.DecodeStream(stream, null, options);

                int reqWidth = Resources.DisplayMetrics.WidthPixels;
                int reqHeight = Resources.DisplayMetrics.HeightPixels;

                int inSampleSize = 1;
                while ((options.OutWidth / inSampleSize) > reqWidth * 2 || (options.OutHeight / inSampleSize) > reqHeight * 2)
                    inSampleSize *= 2;

                stream.Close();
                using var stream2 = ContentResolver.OpenInputStream(uri);
                var decodeOptions = new BitmapFactory.Options { InSampleSize = inSampleSize };
                var bmp = BitmapFactory.DecodeStream(stream2, null, decodeOptions);
                if (bmp == null)
                {
                    Toast.MakeText(this, "Unable to decode image", ToastLength.Short).Show();
                    return;
                }

                // Use matrix scale type so we can apply scaling transforms
                imageView.SetScaleType(ImageView.ScaleType.Matrix);
                imageView.SetImageBitmap(bmp);
            }
            catch (Exception ex)
            {
                Toast.MakeText(this, "Image error: " + ex.Message, ToastLength.Long).Show();
            }
        }

        // Expose a method for the scale listener to apply the scale
        internal void ApplyScale(float scale)
        {
            scaleFactor = Math.Max(0.25f, Math.Min(scale, 8f));
            imageView.ScaleX = scaleFactor;
            imageView.ScaleY = scaleFactor;
        }

        class ScaleListener : ScaleGestureDetector.SimpleOnScaleGestureListener
        {
            readonly WeakReference<FullscreenImageActivity> parentRef;
            public ScaleListener(FullscreenImageActivity parent) => parentRef = new WeakReference<FullscreenImageActivity>(parent);

            public override bool OnScale(ScaleGestureDetector detector)
            {
                if (parentRef.TryGetTarget(out var parent))
                {
                    var newScale = parent.scaleFactor * detector.ScaleFactor;
                    parent.ApplyScale(newScale);
                    return true;
                }
                return false;
            }
        }

        class ViewTouchListener : Java.Lang.Object, View.IOnTouchListener
        {
            readonly ScaleGestureDetector? scaleDetector;
            public ViewTouchListener(ScaleGestureDetector? sd) { scaleDetector = sd; }
            public bool OnTouch(View v, MotionEvent e)
            {
                try { scaleDetector?.OnTouchEvent(e); } catch (Exception ex) { Android.Util.Log.Warn("FullscreenImageActivity", "OnTouch failed: " + ex.Message); }
                // Return false so normal click events still fire
                return false;
            }
        }
    }
}
