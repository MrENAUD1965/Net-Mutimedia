using Microsoft.Identity.Client;
using System.Net.Http.Headers;
using System.Text.Json;
using Android.Content;

namespace Android_Multimedia.Services.Cloud
{
    public class OneDriveService : ICloudService
    {
        private IPublicClientApplication? _pca;
        private string[] _scopes = new[] { "Files.Read", "offline_access", "User.Read" };
        private HttpClient _http = new HttpClient();

        public async Task InitializeAsync()
        {
            var ctx = Application.Context;
            var clientId = ctx.Resources.GetString(Resource.String.one_drive_client_id);
            if (string.IsNullOrEmpty(clientId) || clientId.Contains("YOUR_ONEDRIVE_CLIENT_ID"))
                throw new InvalidOperationException("OneDrive client id not configured. Set Resources/values/strings.xml one_drive_client_id to your app's client id.");

            _pca = PublicClientApplicationBuilder.Create(clientId)
                .WithRedirectUri($"msal{clientId}://auth")
                .Build();

            // Attempt silent sign-in to cache account
            try
            {
                var accounts = await _pca.GetAccountsAsync();
                if (!accounts.Any())
                {
                    var activity = MainActivity.Instance;
                    if (activity != null)
                    {
                        await _pca.AcquireTokenInteractive(_scopes).WithParentActivityOrWindow(activity).ExecuteAsync();
                    }
                }
            }
            catch
            {
                // ignore
            }
        }

        async Task<string> GetAccessTokenAsync()
        {
            // Prefer stored token in SharedPreferences if available (set by SettingsActivity)
            var prefs = Application.Context.GetSharedPreferences(Application.Context.PackageName + "_preferences", FileCreationMode.Private);
            var stored = prefs.GetString("OneDrive_AccessToken", null);
            if (!string.IsNullOrEmpty(stored)) return stored;

            if (_pca == null) throw new InvalidOperationException("MSAL not initialized");

            var accounts = await _pca.GetAccountsAsync();
            AuthenticationResult result;
            try
            {
                result = await _pca.AcquireTokenSilent(_scopes, accounts.FirstOrDefault()).ExecuteAsync();
            }
            catch (MsalUiRequiredException)
            {
                var activity = MainActivity.Instance;
                if (activity == null) throw new InvalidOperationException("No activity available for interactive auth.");
                result = await _pca.AcquireTokenInteractive(_scopes).WithParentActivityOrWindow(activity).ExecuteAsync();
            }

            return result.AccessToken;
        }

        public async Task<string[]> ListFilesAsync(string path)
        {
            var token = await GetAccessTokenAsync();
            var req = new HttpRequestMessage(HttpMethod.Get, "https://graph.microsoft.com/v1.0/me/drive/root/children");
            req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);

            var resp = await _http.SendAsync(req);
            resp.EnsureSuccessStatusCode();

            using var s = await resp.Content.ReadAsStreamAsync();
            using var doc = await JsonDocument.ParseAsync(s);
            var list = new List<string>();
            if (doc.RootElement.TryGetProperty("value", out var items))
            {
                foreach (var item in items.EnumerateArray())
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
            var token = await GetAccessTokenAsync();

            // First try to get a direct download URL (useful for streaming/playing without full download)
            try
            {
                var metaUrl = $"https://graph.microsoft.com/v1.0/me/drive/items/{fileId}?select=@microsoft.graph.downloadUrl,name,file";
                var metaReq = new HttpRequestMessage(HttpMethod.Get, metaUrl);
                metaReq.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);

                var metaResp = await _http.SendAsync(metaReq);
                if (metaResp.IsSuccessStatusCode)
                {
                    using var sMeta = await metaResp.Content.ReadAsStreamAsync();
                    using var doc = await JsonDocument.ParseAsync(sMeta);
                    if (doc.RootElement.TryGetProperty("@microsoft.graph.downloadUrl", out var dl))
                    {
                        var downloadUrl = dl.GetString();
                        if (!string.IsNullOrEmpty(downloadUrl))
                        {
                            return new Uri(downloadUrl);
                        }
                    }
                }
            }
            catch
            {
                // ignore and fall back to server-side download
            }

            // Fallback: stream content from Graph and store in a temp file
            var url = $"https://graph.microsoft.com/v1.0/me/drive/items/{fileId}/content";
            var req = new HttpRequestMessage(HttpMethod.Get, url);
            req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);

            var resp = await _http.SendAsync(req);
            resp.EnsureSuccessStatusCode();

            var temp = Path.Combine(Application.Context.CacheDir.AbsolutePath, "od_" + Guid.NewGuid().ToString());
            using (var fs = File.Create(temp))
            {
                using var s = await resp.Content.ReadAsStreamAsync();
                await s.CopyToAsync(fs);
            }

            return new Uri(temp);
        }
    }
}
