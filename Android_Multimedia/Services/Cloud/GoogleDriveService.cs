using System.Net.Http.Headers;
using System.Text.Json;
using Android.Content;

namespace Android_Multimedia.Services.Cloud
{
    public class GoogleDriveService : ICloudService
    {
        private HttpClient _http = new HttpClient();
        private string? _accessToken;
        private long _expiresAt = 0; // epoch seconds

        public async Task InitializeAsync()
        {
            var ctx = Application.Context;
            var prefs = ctx.GetSharedPreferences(ctx.PackageName + "_preferences", FileCreationMode.Private);
            _accessToken = prefs.GetString("GoogleDrive_AccessToken", null) ?? ctx.Resources.GetString(Resource.String.google_drive_access_token);
            _expiresAt = prefs.GetLong("GoogleDrive_ExpiresAt", 0);
            if (string.IsNullOrEmpty(_accessToken) || _accessToken.Contains("YOUR_GOOGLE"))
            {
                var refresh = prefs.GetString("GoogleDrive_RefreshToken", null);
                var clientId = ctx.Resources.GetString(Resource.String.google_client_id);
                if (!string.IsNullOrEmpty(refresh) && !string.IsNullOrEmpty(clientId))
                {
                    var ok = await RefreshTokenAsync(clientId, refresh, prefs);
                    if (ok) _accessToken = prefs.GetString("GoogleDrive_AccessToken", null);
                }
            }
            if (string.IsNullOrEmpty(_accessToken) || _accessToken.Contains("YOUR_GOOGLE"))
                throw new InvalidOperationException("Google Drive access token not configured. Set Resources/values/strings.xml google_drive_access_token or implement OAuth.");
            await Task.CompletedTask;
        }

        private async Task<bool> RefreshTokenAsync(string clientId, string refreshToken, ISharedPreferences prefs)
        {
            try
            {
                var content = new System.Net.Http.FormUrlEncodedContent(new[] {
                    new KeyValuePair<string,string>("client_id", clientId),
                    new KeyValuePair<string,string>("grant_type", "refresh_token"),
                    new KeyValuePair<string,string>("refresh_token", refreshToken)
                });
                var resp = await _http.PostAsync("https://oauth2.googleapis.com/token", content);
                var txt = await resp.Content.ReadAsStringAsync();
                if (!resp.IsSuccessStatusCode)
                {
                    Android.Util.Log.Warn("GoogleDriveService", "Refresh failed: " + txt);
                    return false;
                }
                using var doc = System.Text.Json.JsonDocument.Parse(txt);
                var root = doc.RootElement;
                if (root.TryGetProperty("access_token", out var at))
                {
                    var access = at.GetString();
                    prefs.Edit().PutString("GoogleDrive_AccessToken", access).Apply();
                    if (root.TryGetProperty("refresh_token", out var rt)) prefs.Edit().PutString("GoogleDrive_RefreshToken", rt.GetString()).Apply();
                    if (root.TryGetProperty("expires_in", out var ex))
                    {
                        var now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
                        var expiresIn = ex.GetInt64();
                        prefs.Edit().PutLong("GoogleDrive_ExpiresAt", now + expiresIn).Apply();
                    }
                    return true;
                }
            }
            catch (Exception ex)
            {
                Android.Util.Log.Error("GoogleDriveService", ex.ToString());
            }
            return false;
        }

        private async Task EnsureAccessTokenAsync()
        {
            var ctx = Application.Context;
            var prefs = ctx.GetSharedPreferences(ctx.PackageName + "_preferences", FileCreationMode.Private);
            if (!string.IsNullOrEmpty(_accessToken))
            {
                var now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
                var exp = prefs.GetLong("GoogleDrive_ExpiresAt", 0);
                if (exp > 0 && now < exp - 60) return; // still valid
            }

            // try refresh if refresh token is available
            var refresh = prefs.GetString("GoogleDrive_RefreshToken", null);
            var clientId = ctx.Resources.GetString(Resource.String.google_client_id);
            if (!string.IsNullOrEmpty(refresh) && !string.IsNullOrEmpty(clientId))
            {
                var ok = await RefreshTokenAsync(clientId, refresh, prefs);
                if (ok)
                {
                    _accessToken = prefs.GetString("GoogleDrive_AccessToken", null);
                    _expiresAt = prefs.GetLong("GoogleDrive_ExpiresAt", 0);
                }
            }
        }

        public async Task<string[]> ListFilesAsync(string path)
        {
            // Ensure token is valid/refresh if needed (centralized helper)
            await CloudAuthHelper.EnsureTokenAsync("GoogleDrive");
            var prefs = Application.Context.GetSharedPreferences(Application.Context.PackageName + "_preferences", FileCreationMode.Private);
            _accessToken = prefs.GetString("GoogleDrive_AccessToken", _accessToken);
            if (string.IsNullOrEmpty(_accessToken)) throw new InvalidOperationException("GoogleDriveService not initialized.");

            var req = new HttpRequestMessage(HttpMethod.Get, "https://www.googleapis.com/drive/v3/files?fields=files(id,name)");
            req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _accessToken);

            var resp = await _http.SendAsync(req);
            resp.EnsureSuccessStatusCode();

            using var s = await resp.Content.ReadAsStreamAsync();
            using var doc = await JsonDocument.ParseAsync(s);
            var list = new List<string>();
            if (doc.RootElement.TryGetProperty("files", out var files))
            {
                foreach (var item in files.EnumerateArray())
                {
                    var id = item.GetProperty("id").GetString();
                    var name = item.GetProperty("name").GetString();
                    list.Add($"{id}|{name}");
                }
            }
            return list.ToArray();
        }

        public async Task<Uri> GetStreamUriAsync(string fileId)
        {
            await CloudAuthHelper.EnsureTokenAsync("GoogleDrive");
            var prefs = Application.Context.GetSharedPreferences(Application.Context.PackageName + "_preferences", FileCreationMode.Private);
            _accessToken = prefs.GetString("GoogleDrive_AccessToken", _accessToken);
            if (string.IsNullOrEmpty(_accessToken)) throw new InvalidOperationException("GoogleDriveService not initialized.");

            try
            {
                var metaUrl = $"https://www.googleapis.com/drive/v3/files/{fileId}?fields=webContentLink";
                var metaReq = new HttpRequestMessage(HttpMethod.Get, metaUrl);
                metaReq.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _accessToken);
                var metaResp = await _http.SendAsync(metaReq);
                if (metaResp.IsSuccessStatusCode)
                {
                    using var s = await metaResp.Content.ReadAsStreamAsync();
                    using var doc = await JsonDocument.ParseAsync(s);
                    if (doc.RootElement.TryGetProperty("webContentLink", out var link))
                    {
                        var webLink = link.GetString();
                        if (!string.IsNullOrEmpty(webLink))
                            return new Uri(webLink);
                    }
                }
            }
            catch
            {
                // fallback to download
            }

            var downloadUrl = $"https://www.googleapis.com/drive/v3/files/{fileId}?alt=media";
            var dlReq = new HttpRequestMessage(HttpMethod.Get, downloadUrl);
            dlReq.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _accessToken);
            var dlResp = await _http.SendAsync(dlReq);
            dlResp.EnsureSuccessStatusCode();

            var temp = Path.Combine(Application.Context.CacheDir.AbsolutePath, "gd_" + Guid.NewGuid().ToString());
            using (var fs = File.Create(temp))
            {
                using var s = await dlResp.Content.ReadAsStreamAsync();
                await s.CopyToAsync(fs);
            }

            return new Uri(temp);
        }
    }
}
