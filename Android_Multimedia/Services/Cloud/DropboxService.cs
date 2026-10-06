using Dropbox.Api;
using Android.Content;

namespace Android_Multimedia.Services.Cloud
{
    public class DropboxService : ICloudService
    {
        DropboxClient? _client;

        public async Task InitializeAsync()
        {
            var ctx = Application.Context;
            var appKey = ctx.Resources.GetString(Resource.String.dropbox_app_key);
            // Prefer stored token in SharedPreferences; fallback to strings.xml
            var prefs = ctx.GetSharedPreferences(ctx.PackageName + "_preferences", FileCreationMode.Private);
            var accessToken = prefs.GetString("Dropbox_AccessToken", null) ?? ctx.Resources.GetString(Resource.String.dropbox_access_token);

            if (string.IsNullOrEmpty(accessToken) || accessToken.Contains("YOUR_DROPBOX_ACCESS_TOKEN"))
            {
                // Try to refresh using a stored refresh token if available
                var refreshToken = prefs.GetString("Dropbox_RefreshToken", null);
                if (!string.IsNullOrEmpty(refreshToken) && !string.IsNullOrEmpty(appKey))
                {
                    var refreshed = await RefreshTokenAsync(appKey, refreshToken, prefs);
                    if (refreshed)
                        accessToken = prefs.GetString("Dropbox_AccessToken", null);
                }
            }

            if (string.IsNullOrEmpty(accessToken) || accessToken.Contains("YOUR_DROPBOX_ACCESS_TOKEN"))
            {
                throw new InvalidOperationException("Dropbox access token not configured. Set Resources/values/strings.xml dropbox_access_token or configure via Settings.");
            }

            _client = new DropboxClient(accessToken);
            await Task.CompletedTask;
        }

        // Exchange refresh token for new access token using Dropbox token endpoint
        private async Task<bool> RefreshTokenAsync(string clientId, string refreshToken, ISharedPreferences prefs)
        {
            try
            {
                using var http = new System.Net.Http.HttpClient();
                var content = new System.Net.Http.FormUrlEncodedContent(new[] {
                    new KeyValuePair<string,string>("grant_type", "refresh_token"),
                    new KeyValuePair<string,string>("refresh_token", refreshToken),
                    new KeyValuePair<string,string>("client_id", clientId)
                });

                var resp = await http.PostAsync("https://api.dropbox.com/oauth2/token", content);
                var txt = await resp.Content.ReadAsStringAsync();
                if (!resp.IsSuccessStatusCode)
                {
                    Android.Util.Log.Warn("DropboxService", "Refresh token failed: " + txt);
                    return false;
                }

                using var doc = System.Text.Json.JsonDocument.Parse(txt);
                var root = doc.RootElement;
                if (root.TryGetProperty("access_token", out var at))
                {
                    var access = at.GetString();
                    prefs.Edit().PutString("Dropbox_AccessToken", access).Apply();
                    if (root.TryGetProperty("refresh_token", out var rt)) prefs.Edit().PutString("Dropbox_RefreshToken", rt.GetString()).Apply();
                    return true;
                }
            }
            catch (Exception ex)
            {
                Android.Util.Log.Error("DropboxService", ex.ToString());
            }
            return false;
        }

        public async Task<string[]> ListFilesAsync(string path)
        {
            // Ensure token is valid/refresh if needed (centralized helper)
            await CloudAuthHelper.EnsureTokenAsync("Dropbox");
            var prefs = Application.Context.GetSharedPreferences(Application.Context.PackageName + "_preferences", FileCreationMode.Private);
            var accessToken = prefs.GetString("Dropbox_AccessToken", null) ?? Application.Context.Resources.GetString(Resource.String.dropbox_access_token);
            // Recreate client with latest token
            _client = new Dropbox.Api.DropboxClient(accessToken);
            if (_client == null) throw new InvalidOperationException("DropboxService not initialized.");

            var list = await _client.Files.ListFolderAsync(path ?? string.Empty);
            var arr = new System.Collections.Generic.List<string>();
            foreach (var entry in list.Entries)
            {
                arr.Add($"{entry.PathLower}|{entry.Name}");
            }
            return arr.ToArray();
        }

        public async Task<Uri> GetStreamUriAsync(string fileId)
        {
            // Ensure token is valid/refresh if needed (centralized helper)
            await CloudAuthHelper.EnsureTokenAsync("Dropbox");
            var prefs = Application.Context.GetSharedPreferences(Application.Context.PackageName + "_preferences", FileCreationMode.Private);
            var accessToken = prefs.GetString("Dropbox_AccessToken", null) ?? Application.Context.Resources.GetString(Resource.String.dropbox_access_token);
            // Recreate client with latest token
            _client = new Dropbox.Api.DropboxClient(accessToken);
            if (_client == null) throw new InvalidOperationException("DropboxService not initialized.");

            // fileId is path_lower in this implementation. Create temporary link
            var link = await _client.Files.GetTemporaryLinkAsync(fileId);
            return new Uri(link.Link);
        }
    }
}
