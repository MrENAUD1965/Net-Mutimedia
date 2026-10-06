using System;
using System.Collections.Generic;
using Android.App;
using Android.Content;
using Android.OS;
using Android.Views;
using Android.Widget;
using Android.Provider;
using Android.Database;

namespace Android_Multimedia
{
    [Activity(Label = "Gallery")]
    public class GalleryActivity : Activity
    {
        const int RequestReadExt = 2001;
        const int RequestReadVideo = 2002;
        GridView? grid;
        List<Android.Net.Uri> images = new List<Android.Net.Uri>();

        protected override void OnCreate(Bundle? savedInstanceState)
        {
            base.OnCreate(savedInstanceState);
            SetContentView(Resource.Layout.activity_gallery);

            Android.Util.Log.Debug("GalleryActivity", "Resource.Id.galleryGrid=" + Resource.Id.galleryGrid);
            grid = this.SafeFindViewById<GridView>(Resource.Id.galleryGrid);
            if (grid == null)
            {
                Android.Util.Log.Error("GalleryActivity", "Missing view: galleryGrid");
                Toast.MakeText(this, "UI error: gallery grid missing", ToastLength.Long).Show();
            }
            else
            {
                Android.Util.Log.Debug("GalleryActivity", "gallery grid found=" + (grid != null));
            }

            // Choose appropriate permission depending on Android version
            string permissionToRequest = Android.OS.Build.VERSION.SdkInt >= Android.OS.BuildVersionCodes.Tiramisu
                ? "android.permission.READ_MEDIA_IMAGES"
                : Android.Manifest.Permission.ReadExternalStorage;

            // Request with rationale when needed
            RequestPermissionWithRationale(permissionToRequest, RequestReadExt,
                "Permission needed",
                "This app needs access to your images to display the gallery. Please grant the permission so images can be shown.",
                () => LoadImages());
        }

        void LoadImages()
        {
            images.Clear();

            // Query recent images from MediaStore.
            var uri = Android.Provider.MediaStore.Images.Media.ExternalContentUri;
            string[] projection = { Android.Provider.MediaStore.Images.Media.InterfaceConsts.Id };
            // Use IMediaColumns.DateAdded constant to avoid obsolete MediaColumns type
            var sort = Android.Provider.MediaStore.IMediaColumns.DateAdded + " DESC";

            using ICursor? cursor = ContentResolver.Query(uri, projection, null, null, sort);
            if (cursor != null)
            {
                int idIndex = cursor.GetColumnIndex(Android.Provider.MediaStore.Images.Media.InterfaceConsts.Id);
                int count = 0;
                while (cursor.MoveToNext() && count < 500)
                {
                    long id = cursor.GetLong(idIndex);
                    var contentUri = Android.Content.ContentUris.WithAppendedId(Android.Provider.MediaStore.Images.Media.ExternalContentUri, id);
                    if (contentUri != null) images.Add(contentUri);
                    count++;
                }
            }

            // Use GridView with an image-loading adapter for better memory handling
            if (grid != null)
            {
                grid.Adapter = new ImageAdapter(this, images);
                grid.OnItemClickListener = new AdapterViewItemClickListener(images);
            }
        }

        /// <summary>
        /// Helper to request a permission with an explanatory rationale dialog when appropriate.
        /// onGranted will be invoked if the permission is already granted or after the user grants it.
        /// </summary>
        void RequestPermissionWithRationale(string permission, int requestCode, string title, string message, Action onGranted)
        {
            if (CheckSelfPermission(permission) == Android.Content.PM.Permission.Granted)
            {
                onGranted?.Invoke();
                return;
            }

            try
            {
                if (ShouldShowRequestPermissionRationale(permission))
                {
                    new AlertDialog.Builder(this)
                        .SetTitle(title)
                        .SetMessage(message)
                        .SetPositiveButton("Allow", (sender, args) =>
                        {
                            RequestPermissions(new[] { permission }, requestCode);
                        })
                        .SetNegativeButton("Cancel", (sender, args) =>
                        {
                            Toast.MakeText(this, "Permission denied", ToastLength.Short).Show();
                        })
                        .Show();
                }
                else
                {
                    RequestPermissions(new[] { permission }, requestCode);
                }
            }
            catch (Exception ex)
            {
                Android.Util.Log.Warn("GalleryActivity", "RequestPermissionWithRationale failed: " + ex.Message);
                // Fallback to direct request
                RequestPermissions(new[] { permission }, requestCode);
            }
        }

        // Public helper to request video permission with rationale; can be called from UI when needed
        public void RequestVideoPermission()
        {
            string perm = Android.OS.Build.VERSION.SdkInt >= Android.OS.BuildVersionCodes.Tiramisu
                ? "android.permission.READ_MEDIA_VIDEO"
                : Android.Manifest.Permission.ReadExternalStorage;

            RequestPermissionWithRationale(perm, RequestReadVideo,
                "Permission needed",
                "This app needs access to your videos to play them in the gallery. Please grant the permission to view videos.",
                () => { /* granted action: load images/videos if implemented */ LoadImages(); });
        }

        public override void OnRequestPermissionsResult(int requestCode, string[] permissions, Android.Content.PM.Permission[] grantResults)
        {
            base.OnRequestPermissionsResult(requestCode, permissions, grantResults);
            if (requestCode == RequestReadExt || requestCode == RequestReadVideo)
            {
                if (grantResults.Length > 0 && grantResults[0] == Android.Content.PM.Permission.Granted)
                {
                    LoadImages();
                }
                else
                {
                    var deniedPermission = (permissions != null && permissions.Length > 0)
                        ? permissions[0]
                        : Android.Manifest.Permission.ReadExternalStorage;

                    if (!ShouldShowRequestPermissionRationale(deniedPermission))
                    {
                        try
                        {
                            new AlertDialog.Builder(this)
                                .SetTitle("Permission required")
                                .SetMessage("Permission to access media was denied permanently. Open app settings to grant the permission.")
                                .SetPositiveButton("Open settings", (sender, args) =>
                                {
                                    try
                                    {
                                        var intent = new Intent(Android.Provider.Settings.ActionApplicationDetailsSettings);
                                        var uri = Android.Net.Uri.Parse("package:" + PackageName);
                                        intent.SetData(uri);
                                        StartActivity(intent);
                                    }
                                    catch (Exception ex)
                                    {
                                        Toast.MakeText(this, "Unable to open settings: " + ex.Message, ToastLength.Short).Show();
                                    }
                                })
                                .SetNegativeButton("Cancel", (sender, args) => { Toast.MakeText(this, "Permission denied", ToastLength.Short).Show(); })
                                .Show();
                        }
                        catch
                        {
                            Toast.MakeText(this, "Permission required to display gallery", ToastLength.Long).Show();
                        }
                    }
                    else
                    {
                        Toast.MakeText(this, "Permission required to display gallery", ToastLength.Long).Show();
                    }
                }
            }
        }

        class ImageAdapter : BaseAdapter<Android.Net.Uri>
        {
            readonly Activity ctx;
            readonly List<Android.Net.Uri> items;

            public ImageAdapter(Activity c, List<Android.Net.Uri> list)
            {
                ctx = c;
                items = list;
            }

            public override Android.Net.Uri this[int position] => items[position];
            public override int Count => items.Count;
            public override long GetItemId(int position) => position;

            public override View GetView(int position, View convertView, ViewGroup parent)
            {
                ImageView img;
                if (convertView == null)
                {
                    img = new ImageView(ctx);
                    int size = (int)(ctx.Resources.DisplayMetrics.WidthPixels / 3f);
                    img.LayoutParameters = new GridView.LayoutParams(size, size);
                    img.SetScaleType(ImageView.ScaleType.CenterCrop);
                    img.SetPadding(2, 2, 2, 2);
                }
                else
                {
                    img = (ImageView)convertView;
                }

                try
                {
                    var uri = items[position];
                    // Use ImageLoader for async decode and caching
                    ImageLoader.Load(ctx, uri, img);
                }
                catch (Exception ex) { Android.Util.Log.Warn("GalleryActivity", "Image load failed: " + ex.Message); img.SetImageResource(Android.Resource.Drawable.IcMenuReportImage); }

                return img;
            }
        }

        class AdapterViewItemClickListener : Java.Lang.Object, AdapterView.IOnItemClickListener
        {
            readonly List<Android.Net.Uri> items;
            public AdapterViewItemClickListener(List<Android.Net.Uri> items) { this.items = items; }
            public void OnItemClick(AdapterView parent, View view, int position, long id)
            {
                try
                {
                    var ctx = parent.Context as Activity;
                    var intent = new Intent(ctx, typeof(FullscreenImageActivity));
                    intent.PutExtra("image_uri", items[position].ToString());
                    ctx.StartActivity(intent);
                }
                catch (Exception ex) { Android.Util.Log.Warn("GalleryActivity", "OnItemClick failed: " + ex.Message); }
            }
        }
    }
}
