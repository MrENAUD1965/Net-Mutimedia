using Android.Content;
using AndroidX.Core.Content;
using System.Net.Http;

namespace Android_Multimedia.Utils
{
    public static class Downloader
    {
        /// <summary>
        /// Downloads an HTTP/HTTPS resource to the app cache and returns a content:// Uri via FileProvider.
        /// If the sourceUri is already a file:// or content:// uri, it is returned as-is.
        /// </summary>
        public static async Task<Android.Net.Uri> DownloadToCacheAsync(Context ctx, System.Uri sourceUri, string? filename = null)
        {
            if (sourceUri == null) throw new ArgumentNullException(nameof(sourceUri));

            if (sourceUri.Scheme == "file" || sourceUri.Scheme == "content")
            {
                return Android.Net.Uri.Parse(sourceUri.ToString());
            }

            using var client = new HttpClient();
            using var resp = await client.GetAsync(sourceUri, HttpCompletionOption.ResponseHeadersRead);
            resp.EnsureSuccessStatusCode();

            var ext = System.IO.Path.GetExtension(sourceUri.AbsolutePath) ?? string.Empty;
            var name = filename ?? ("dl_" + Guid.NewGuid().ToString() + ext);
            var filePath = System.IO.Path.Combine(ctx.CacheDir.AbsolutePath, name);

            using (var fs = System.IO.File.Create(filePath))
            {
                using var stream = await resp.Content.ReadAsStreamAsync();
                await stream.CopyToAsync(fs);
            }

            var jfile = new Java.IO.File(filePath);
            var uri = FileProvider.GetUriForFile(ctx, ctx.PackageName + ".fileprovider", jfile);
            return uri;
        }
    }
}
