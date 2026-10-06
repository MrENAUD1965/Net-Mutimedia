using Android.Content;
using System.Threading.Tasks;
using System.IO;


namespace Android_Multimedia.Services
{
    public static class TagReaderService
    {
        public static async Task<(string title, string[] artists, string album)> ReadTagsFromUriAsync(Context? context, Android.Net.Uri? uri)
        {
            if (context == null || uri == null) return ("", new string[0], "");
            var cacheDir = context.CacheDir;
            if (cacheDir == null) return ("", new string[0], "");
            string temp = Path.Combine(cacheDir.AbsolutePath, "tmp_tag");
            using var stream = context.ContentResolver.OpenInputStream(uri);
            if (stream == null)
            {
                return ("", new string[0], "");
            }

            using (var fs = File.Create(temp))
            {
                await stream.CopyToAsync(fs);
            }

            try
            {
                var file = TagLib.File.Create(temp);
                var title = file.Tag.Title ?? "";
                var artists = file.Tag.Performers ?? new string[0];
                var album = file.Tag.Album ?? "";
                return (title, artists, album);
            }
            catch
            {
                return ("", new string[0], "");
            }
        }
    }
}
