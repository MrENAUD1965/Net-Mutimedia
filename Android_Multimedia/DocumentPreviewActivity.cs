using Android.App;
using Android.Content;
using Android.OS;
using Android.Widget;
using AndroidX.AppCompat.App;
using Android.Views;
using Android.Net;
using System;
using Android.Webkit;
using AndroidX.Core.Content;
using Android.Graphics;
using System.IO;

namespace Android_Multimedia
{
    [Activity(Label = "Document Preview", Exported = true, Theme = "@style/AppTheme")]
    public class DocumentPreviewActivity : AppCompatActivity
    {
        VUMeterView? vuMeter;
        WebView? webView;
        Android.Widget.LinearLayout? pdfPreviewContainer;
        ImageView? pdfImageView;
        Button? btnPrevPage;
        Button? btnNextPage;
        TextView? tvPageIndicator;

        Android.OS.ParcelFileDescriptor? parcelDescriptor;
        Android.Graphics.Pdf.PdfRenderer? pdfRenderer;
        Android.Graphics.Pdf.PdfRenderer.Page? currentPdfPage;
        int currentPageIndex = 0;

        protected override void OnCreate(Bundle? savedInstanceState)
        {
            base.OnCreate(savedInstanceState);
            SetContentView(Resource.Layout.activity_document_preview);

            // Add a lightweight VU meter overlay at the bottom of the activity (no-op).
            try
            {
                var content = FindViewById<Android.Widget.FrameLayout>(global::Android.Resource.Id.Content);
                if (content != null)
                {
                    vuMeter = new VUMeterView(this);
                    var lp = new Android.Widget.FrameLayout.LayoutParams(ViewGroup.LayoutParams.MatchParent, (int)(150 * Resources.DisplayMetrics.Density));
                    lp.Gravity = GravityFlags.Bottom;
                    vuMeter.SetBackgroundColor(Android.Graphics.Color.Transparent);
                    content.AddView(vuMeter, lp);
                }
            }
            catch (Exception ex)
            {
                Android.Util.Log.Warn("DocumentPreview", "Failed to add VU meter: " + ex.Message);
            }

            // Defensive resolver to avoid passing invalid ids to FindViewById
            T? SafeFindViewByName<T>(string name) where T : View
            {
                try
                {
                    int id = Resources.GetIdentifier(name, "id", PackageName);
                    Android.Util.Log.Debug("DocumentPreview", name + " id=" + id);
                    if (id == 0)
                    {
                        Android.Util.Log.Warn("DocumentPreview", $"Resource id lookup failed for '{name}'");
                        return null;
                    }
                    var v = FindViewById<T>(id);
                    if (v == null) Android.Util.Log.Warn("DocumentPreview", $"FindViewById returned null for '{name}' (id={id})");
                    return v;
                }
                catch (Exception ex)
                {
                    Android.Util.Log.Warn("DocumentPreview", $"SafeFindViewByName({name}) failed: {ex.Message}");
                    return null;
                }
            }

            webView = SafeFindViewByName<WebView>("webViewPreview");
            pdfPreviewContainer = SafeFindViewByName<Android.Widget.LinearLayout>("pdfPreviewContainer");
            pdfImageView = SafeFindViewByName<ImageView>("pdfImageView");
            btnPrevPage = SafeFindViewByName<Button>("btnPrevPage");
            btnNextPage = SafeFindViewByName<Button>("btnNextPage");
            tvPageIndicator = SafeFindViewByName<TextView>("tvPageIndicator");

            Android.Util.Log.Debug("DocumentPreview", "webView=" + (webView != null) + ", pdfPreviewContainer=" + (pdfPreviewContainer != null) + ", pdfImageView=" + (pdfImageView != null) + ", btnPrevPage=" + (btnPrevPage != null) + ", btnNextPage=" + (btnNextPage != null) + ", tvPageIndicator=" + (tvPageIndicator != null));

            try
            {
                var uriString = Intent?.GetStringExtra("uri");
                var mime = Intent?.GetStringExtra("mime") ?? string.Empty;
                if (string.IsNullOrEmpty(uriString))
                {
                    Toast.MakeText(this, "No document provided", ToastLength.Long).Show();
                    Finish();
                    return;
                }

                Android.Net.Uri? uri = null;
                try
                {
                    uri = Android.Net.Uri.Parse(uriString);
                }
                catch (Exception) { uri = null; }
                if (uri == null)
                {
                    Toast.MakeText(this, "Invalid document URI", ToastLength.Long).Show();
                    Finish();
                    return;
                }

                // Decide preview mode
                if (mime.Equals("application/pdf", StringComparison.OrdinalIgnoreCase))
                {
                    // Show PDF preview container
                    if (pdfPreviewContainer == null || pdfImageView == null)
                    {
                        Toast.MakeText(this, "PDF preview UI missing", ToastLength.Long).Show();
                        Finish();
                        return;
                    }

                    pdfPreviewContainer.Visibility = ViewStates.Visible;
                    if (webView != null) webView.Visibility = ViewStates.Gone;

                    // Prepare temp file for PdfRenderer
                    var tempPath = System.IO.Path.Combine(CacheDir.AbsolutePath, "preview_doc.pdf");
                    try
                    {
                        using var input = ContentResolver.OpenInputStream(uri);
                        if (input == null)
                            throw new Exception("Cannot open input stream for PDF");

                        using var fs = System.IO.File.Create(tempPath);
                        input.CopyTo(fs);
                    }
                    catch (Exception ex)
                    {
                        Android.Util.Log.Warn("DocumentPreview", "Failed to copy PDF to cache: " + ex.Message);
                        Toast.MakeText(this, "Cannot preview PDF: " + ex.Message, ToastLength.Long).Show();
                        Finish();
                        return;
                    }

                    try
                    {
                        var jfile = new Java.IO.File(tempPath);
                        parcelDescriptor = Android.OS.ParcelFileDescriptor.Open(jfile, Android.OS.ParcelFileMode.ReadOnly);
                        if (parcelDescriptor == null)
                            throw new Exception("ParcelFileDescriptor.Open returned null");

                        pdfRenderer = new Android.Graphics.Pdf.PdfRenderer(parcelDescriptor);
                        currentPageIndex = 0;
                        RenderPdfPage(currentPageIndex);
                    }
                    catch (Exception ex)
                    {
                        Android.Util.Log.Error("DocumentPreview", ex.ToString());
                        Toast.MakeText(this, "PDF preview error: " + ex.Message, ToastLength.Long).Show();
                        Finish();
                        return;
                    }

                    // Wire navigation
                    // Keep explicit wiring for PDF page controls.
                    btnPrevPage?.SetOnClickListener(new ViewClickListener(() => { ShowPdfPage(currentPageIndex - 1); }));
                    btnNextPage?.SetOnClickListener(new ViewClickListener(() => { ShowPdfPage(currentPageIndex + 1); }));
                }
                else if (mime.Equals("application/vnd.openxmlformats-officedocument.wordprocessingml.document", StringComparison.OrdinalIgnoreCase))
                {
                    // DOCX: fallback to WebView viewer (Google Docs) if available
                    if (webView == null)
                    {
                        Toast.MakeText(this, "No viewer available for DOCX", ToastLength.Long).Show();
                        Finish();
                        return;
                    }
                    webView.Settings.AllowFileAccess = true;
                    webView.Settings.JavaScriptEnabled = false;
                    webView.SetBackgroundColor(Color.White);
                    var url = "https://docs.google.com/gview?embedded=true&url=" + System.Uri.EscapeDataString(uri.ToString());
                    webView.LoadUrl(url);
                    webView.Visibility = ViewStates.Visible;
                }
                else if (mime.Equals("application/x-tex", StringComparison.OrdinalIgnoreCase) || mime.Equals("text/x-tex", StringComparison.OrdinalIgnoreCase))
                {
                    if (webView == null)
                    {
                        Toast.MakeText(this, "No viewer available for TeX", ToastLength.Long).Show();
                        Finish();
                        return;
                    }
                    try
                    {
                        using var stream = ContentResolver.OpenInputStream(uri);
                        if (stream != null)
                        {
                            using var reader = new StreamReader(stream);
                            var text = reader.ReadToEnd();
                            var html = "<html><body><pre>" + System.Net.WebUtility.HtmlEncode(text) + "</pre></body></html>";
                            webView.LoadDataWithBaseURL(null, html, "text/html", "utf-8", null);
                            webView.Visibility = ViewStates.Visible;
                        }
                        else
                        {
                            Toast.MakeText(this, "Cannot open TeX file", ToastLength.Long).Show();
                            Finish();
                        }
                    }
                    catch (Exception ex)
                    {
                        Android.Util.Log.Warn("DocumentPreview", "Failed to load TeX: " + ex.Message);
                        Toast.MakeText(this, "Cannot preview TeX: " + ex.Message, ToastLength.Long).Show();
                        Finish();
                    }
                }
                else
                {
                    // Fallback attempt: try loading via content URL in WebView
                    if (webView == null)
                    {
                        Toast.MakeText(this, "No viewer available", ToastLength.Long).Show();
                        Finish();
                        return;
                    }
                    try
                    {
                        webView.LoadUrl(uri.ToString());
                        webView.Visibility = ViewStates.Visible;
                    }
                    catch (Exception ex)
                    {
                        Android.Util.Log.Warn("DocumentPreview", "Fallback preview failed: " + ex.Message);
                        Toast.MakeText(this, "Cannot preview document: " + ex.Message, ToastLength.Long).Show();
                        Finish();
                    }
                }
            }
            catch (Exception ex)
            {
                Android.Util.Log.Error("DocumentPreview", ex.ToString());
                Toast.MakeText(this, "Preview error: " + ex.Message, ToastLength.Long).Show();
                Finish();
            }
        }

        void ShowPdfPage(int index)
        {
            if (pdfRenderer == null) return;
            if (index < 0) index = 0;
            if (index >= pdfRenderer.PageCount) index = pdfRenderer.PageCount - 1;
            if (index == currentPageIndex) return;
            currentPageIndex = index;
            RenderPdfPage(currentPageIndex);
        }

        void RenderPdfPage(int index)
        {
            if (pdfRenderer == null || pdfImageView == null) return;
            try
            {
                currentPdfPage?.Close();
                currentPdfPage = pdfRenderer.OpenPage(index);
                int width = Resources.DisplayMetrics.WidthPixels;
                int height = (int)(currentPdfPage.Height * (width / (float)currentPdfPage.Width));
                var bmp = Bitmap.CreateBitmap(width, height, Bitmap.Config.Argb8888);
                currentPdfPage.Render(bmp, null, null, Android.Graphics.Pdf.PdfRenderMode.ForDisplay);
                RunOnUiThread(() => {
                    pdfImageView.SetImageBitmap(bmp);
                    // Reset zoom/translation when page changes
                    if (pdfImageView is ZoomableImageView ziv)
                    {
                        ziv.ResetTransform();
                    }
                });
                tvPageIndicator?.SetText($"Page {index + 1}/{pdfRenderer.PageCount}", TextView.BufferType.Normal);
            }
            catch (Exception ex)
            {
                Android.Util.Log.Warn("DocumentPreview", "RenderPdfPage failed: " + ex.Message);
            }
        }

        protected override void OnDestroy()
        {
            try
            {
                currentPdfPage?.Close();
                pdfRenderer?.Close();
                parcelDescriptor?.Close();
                // VUMeterView is lightweight and has no native resources to release in this build.
                // If you implement a native Visualizer-based VUMeter, release it here.
            }
            catch (Exception ex)
            {
                Android.Util.Log.Warn("DocumentPreview", "Cleanup failed: " + ex.Message);
            }
            base.OnDestroy();
        }

        // If an audio playback component (MediaPlayer / AudioTrack) is available, attach its audio session
        // so the embedded VU meter can display levels. Example usage from elsewhere:
        // var mp = new MediaPlayer(); ... mp.SetAudioSessionId(...); AttachAudioSession(mp.AudioSessionId);
        public void AttachAudioSession(int audioSessionId)
        {
            // This project ships a simple VUMeterView that is driven by callers via SetLevel(float).
            // Automatic attachment to Android.Media.Visualizer is not implemented here to keep
            // the view free of native dependencies across target frameworks.
            // If you have a MediaPlayer, compute an instantaneous amplitude and call:
            //    var dp = (DocumentPreviewActivity) this; dp.vuMeter?.SetLevel(amplitude);
        }
    }
}
