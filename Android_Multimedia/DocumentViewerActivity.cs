using Android.App;
using Android.Content;
using Android.Graphics;
using Android.OS;
using Android.Widget;
using Android.Graphics.Pdf;
// ParcelFileDescriptor is used via ContentResolver.OpenFileDescriptor return type

namespace Android_Multimedia
{
    [Activity(Label = "DocumentViewerActivity", Exported = false)]
    public class DocumentViewerActivity : Activity
    {
        ImageView imageView = null!;

        protected override void OnCreate(Bundle? savedInstanceState)
        {
            base.OnCreate(savedInstanceState);
            SetContentView(Resource.Layout.activity_document_viewer);

            imageView = FindViewById<ImageView>(Resource.Id.docImageView)!;

            var uriString = Intent.GetStringExtra("document_uri");
            if (!string.IsNullOrEmpty(uriString))
            {
                try
                {
                    var uri = Android.Net.Uri.Parse(uriString);
                    ShowPdfFirstPage(uri);
                }
                catch (Exception ex)
                {
                    Android.Util.Log.Error("DocumentViewer", ex.ToString());
                    Toast.MakeText(this, "Could not open document: " + ex.Message, ToastLength.Long).Show();
                }
            }
        }

        void ShowPdfFirstPage(Android.Net.Uri uri)
        {
            try
            {
                var pfd = ContentResolver.OpenFileDescriptor(uri, "r");
                if (pfd == null) throw new InvalidOperationException("Could not open descriptor");

                using (pfd)
                using (var renderer = new PdfRenderer(pfd))
                {
                    if (renderer.PageCount <= 0) throw new InvalidOperationException("PDF has no pages");
                    using (var page = renderer.OpenPage(0))
                    {
                        var width = Resources.DisplayMetrics.WidthPixels;
                        var height = (int)(page.Height * (width / (float)page.Width));
                        var bmp = Bitmap.CreateBitmap(width, height, Bitmap.Config.Argb8888);
                        page.Render(bmp, null, null, PdfRenderMode.ForDisplay);
                        RunOnUiThread(() => imageView.SetImageBitmap(bmp));
                    }
                }
            }
            catch (Exception ex)
            {
                Android.Util.Log.Error("DocumentViewer", ex.ToString());
                RunOnUiThread(() => Toast.MakeText(this, "PDF render failed: " + ex.Message, ToastLength.Long).Show());
            }
        }
    }
}
