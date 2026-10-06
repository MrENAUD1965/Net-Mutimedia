using System;
using System.Threading.Tasks;
using Android.Graphics;
using Android.Widget;
using Android.Util;
using Android.Runtime;
using Android.App;
using Android.Content;
using System.Collections.Concurrent;
using Android.Content.Res;

namespace Android_Multimedia
{
    // Lightweight image loader with an in-memory LRU cache. Mimics basic Glide behavior.
    public static class ImageLoader
    {
        static readonly int maxMemory = (int)(Java.Lang.Runtime.GetRuntime().MaxMemory() / 1024);
        // Use 1/8th of the available memory for cache
        static readonly int cacheSize = maxMemory / 8;

        static readonly Android.Util.LruCache cache = new Android.Util.LruCache(cacheSize);

        // Simple method to load an image uri into an ImageView asynchronously
        public static void Load(Activity? activity, Android.Net.Uri? uri, ImageView? imageView)
        {
            if (activity == null || uri == null || imageView == null) return;
            string key = uri.ToString();
            imageView.Tag = key;

            // Try cache
            var cached = GetBitmapFromMemCache(key);
            if (cached != null)
            {
                imageView.SetImageBitmap(cached);
                return;
            }

            // Set placeholder
            imageView.SetImageResource(Android.Resource.Drawable.IcMenuReportImage);

            // Load async
            Task.Run(() =>
            {
                try
                {
                    using var stream = activity.ContentResolver.OpenInputStream(uri);
                    if (stream == null) return;

                    // Decode bounds first
                    var opts = new BitmapFactory.Options { InJustDecodeBounds = true };
                    BitmapFactory.DecodeStream(stream, null, opts);

                    int reqWidth = activity.Resources.DisplayMetrics.WidthPixels / 3;
                    int reqHeight = reqWidth;

                    int inSample = 1;
                    while ((opts.OutWidth / inSample) > reqWidth * 2 || (opts.OutHeight / inSample) > reqHeight * 2)
                        inSample *= 2;

                    stream.Close();
                    using var stream2 = activity.ContentResolver.OpenInputStream(uri);
                    var decodeOpts = new BitmapFactory.Options { InSampleSize = inSample };
                    var bmp = BitmapFactory.DecodeStream(stream2, null, decodeOpts);
                    if (bmp == null) return;

                    AddBitmapToMemoryCache(key, bmp);

                    activity.RunOnUiThread(() =>
                    {
                        // Ensure the ImageView wasn't recycled for another uri
                        if (imageView.Tag?.ToString() != key) return;
                        imageView.SetImageBitmap(bmp);
                    });
                }
                catch (Exception ex)
                {
                    Android.Util.Log.Warn("ImageLoader", ex.ToString());
                }
            });
        }

        static void AddBitmapToMemoryCache(string key, Bitmap bitmap)
        {
            if (GetBitmapFromMemCache(key) == null)
            {
                cache.Put(key, bitmap);
            }
        }

        static Bitmap? GetBitmapFromMemCache(string key)
        {
            try
            {
                return cache.Get(key) as Bitmap;
            }
            catch { return null; }
        }
    }
}
