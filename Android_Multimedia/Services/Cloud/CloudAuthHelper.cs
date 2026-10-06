using Android.App;
using Android.Content;
using System;
using System.Threading.Tasks;

namespace Android_Multimedia.Services.Cloud
{
    public static class CloudAuthHelper
    {
        /// <summary>
        /// Ensure the specified provider has a valid access token, refreshing with a stored refresh token when possible.
        /// Provider values: "GoogleDrive", "Dropbox", "OneDrive" (OneDrive uses MSAL and is handled elsewhere).
        /// </summary>
        public static async Task EnsureTokenAsync(string provider)
        {
            try
            {
                Android.Util.Log.Debug("CloudAuthHelper", "EnsureTokenAsync called for provider: " + provider);
                var ctx = Application.Context;
                var prefs = ctx.GetSharedPreferences(ctx.PackageName + "_preferences", FileCreationMode.Private);

                switch (provider)
                {
                    case "GoogleDrive":
                        Android.Util.Log.Debug("CloudAuthHelper", "Ensuring Google Drive token...");
                        await EnsureGoogleAsync(prefs);
                        Android.Util.Log.Debug("CloudAuthHelper", "Google Drive token ensure completed.");
                        break;
                    case "Dropbox":
                        Android.Util.Log.Debug("CloudAuthHelper", "Ensuring Dropbox token...");
                        await EnsureDropboxAsync(prefs);
                        Android.Util.Log.Debug("CloudAuthHelper", "Dropbox token ensure completed.");
                        break;
                    case "OneDrive":
                        // OneDrive uses MSAL inside OneDriveService; nothing to do here
                        break;
                    default:
                        break;
                }
            }
            catch (Exception ex)
            {
                Android.Util.Log.Warn("CloudAuthHelper", "EnsureTokenAsync failed: " + ex.Message + "\n" + ex);
            }
        }

        static async Task EnsureGoogleAsync(ISharedPreferences prefs)
        {
            var access = prefs.GetString("GoogleDrive_AccessToken", null);
            var exp = prefs.GetLong("GoogleDrive_ExpiresAt", 0);
            var now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
            if (!string.IsNullOrEmpty(access) && exp > 0 && now < exp - 60)
            {
                Android.Util.Log.Debug("CloudAuthHelper", "Google token still valid, expiresAt=" + exp + ", now=" + now);
                return; // still valid
            }

            var refresh = prefs.GetString("GoogleDrive_RefreshToken", null);
            var clientId = Application.Context.Resources.GetString(Resource.String.google_client_id);
            if (string.IsNullOrEmpty(refresh) || string.IsNullOrEmpty(clientId))
            {
                Android.Util.Log.Debug("CloudAuthHelper", "Google refresh skipped: refresh or clientId missing");
                return;
            }

            try
            {
                Android.Util.Log.Debug("CloudAuthHelper", "Attempting Google refresh using stored refresh token");
                using var http = new System.Net.Http.HttpClient();
                var content = new System.Net.Http.FormUrlEncodedContent(new[] {
                    new System.Collections.Generic.KeyValuePair<string,string>("client_id", clientId),
                    new System.Collections.Generic.KeyValuePair<string,string>("grant_type", "refresh_token"),
                    new System.Collections.Generic.KeyValuePair<string,string>("refresh_token", refresh)
                });
                var resp = await http.PostAsync("https://oauth2.googleapis.com/token", content);
                var txt = await resp.Content.ReadAsStringAsync();
                if (!resp.IsSuccessStatusCode)
                {
                    Android.Util.Log.Warn("CloudAuthHelper", "Google refresh failed: " + txt);
                    return;
                }
                using var doc = System.Text.Json.JsonDocument.Parse(txt);
                var root = doc.RootElement;
                if (root.TryGetProperty("access_token", out var at))
                {
                    var newAccess = at.GetString();
                    var edit = prefs.Edit();
                    edit.PutString("GoogleDrive_AccessToken", newAccess);
                    if (root.TryGetProperty("refresh_token", out var rt)) edit.PutString("GoogleDrive_RefreshToken", rt.GetString());
                    if (root.TryGetProperty("expires_in", out var ex))
                    {
                        var expiresIn = ex.GetInt64();
                        var newExp = DateTimeOffset.UtcNow.ToUnixTimeSeconds() + expiresIn;
                        edit.PutLong("GoogleDrive_ExpiresAt", newExp);
                        Android.Util.Log.Info("CloudAuthHelper", "Google refresh succeeded; new expiresAt=" + newExp);
                    }
                    edit.Apply();
                }
            }
            catch (Exception ex)
            {
                Android.Util.Log.Error("CloudAuthHelper", "Google refresh exception: " + ex);
            }
        }

        static async Task EnsureDropboxAsync(ISharedPreferences prefs)
        {
            var access = prefs.GetString("Dropbox_AccessToken", null);
            if (!string.IsNullOrEmpty(access))
            {
                Android.Util.Log.Debug("CloudAuthHelper", "Dropbox access token present; skipping refresh");
                return; // if access present we assume valid
            }

            var refresh = prefs.GetString("Dropbox_RefreshToken", null);
            var clientId = Application.Context.Resources.GetString(Resource.String.dropbox_app_key);
            if (string.IsNullOrEmpty(refresh) || string.IsNullOrEmpty(clientId))
            {
                Android.Util.Log.Debug("CloudAuthHelper", "Dropbox refresh skipped: refresh or clientId missing");
                return;
            }

            try
            {
                Android.Util.Log.Debug("CloudAuthHelper", "Attempting Dropbox refresh using stored refresh token");
                using var http = new System.Net.Http.HttpClient();
                var content = new System.Net.Http.FormUrlEncodedContent(new[] {
                    new System.Collections.Generic.KeyValuePair<string,string>("grant_type", "refresh_token"),
                    new System.Collections.Generic.KeyValuePair<string,string>("refresh_token", refresh),
                    new System.Collections.Generic.KeyValuePair<string,string>("client_id", clientId)
                });
                var resp = await http.PostAsync("https://api.dropbox.com/oauth2/token", content);
                var txt = await resp.Content.ReadAsStringAsync();
                if (!resp.IsSuccessStatusCode)
                {
                    Android.Util.Log.Warn("CloudAuthHelper", "Dropbox refresh failed: " + txt);
                    return;
                }
                using var doc = System.Text.Json.JsonDocument.Parse(txt);
                var root = doc.RootElement;
                if (root.TryGetProperty("access_token", out var at))
                {
                    var newAccess = at.GetString();
                    var edit = prefs.Edit();
                    edit.PutString("Dropbox_AccessToken", newAccess);
                    if (root.TryGetProperty("refresh_token", out var rt)) edit.PutString("Dropbox_RefreshToken", rt.GetString());
                    edit.Apply();
                    Android.Util.Log.Info("CloudAuthHelper", "Dropbox refresh succeeded; updated stored access token.");
                }
            }
            catch (Exception ex)
            {
                Android.Util.Log.Error("CloudAuthHelper", "Dropbox refresh exception: " + ex);
            }
        }
    }
}
