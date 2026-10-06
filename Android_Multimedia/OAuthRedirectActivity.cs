using Android.App;
using Android.Content;
using Android.OS;
using Android.Util;
using Android.Widget;
using System;
using System.Net.Http;
using System.Threading.Tasks;
using AndroidX.AppCompat.App;
using Android.Content.PM;
using Android.Net;

namespace Android_Multimedia
{
    [Activity(Label = "OAuth Redirect", Exported = true, Theme = "@style/AppTheme")]
    [IntentFilter(new[] { Intent.ActionView }, Categories = new[] { Intent.CategoryDefault, Intent.CategoryBrowsable }, DataSchemes = new[] { "com.companyname.androidmultimedia" }, DataHosts = new[] { "oauth2redirect" })]
    public class OAuthRedirectActivity : AppCompatActivity
    {
        protected override void OnCreate(Bundle? savedInstanceState)
        {
            base.OnCreate(savedInstanceState);
            try
            {
                var data = Intent?.Data;
                if (data == null)
                {
                    Finish();
                    return;
                }

                var code = data.GetQueryParameter("code");
                var state = data.GetQueryParameter("state");
                if (string.IsNullOrEmpty(code) || string.IsNullOrEmpty(state))
                {
                    Toast.MakeText(this, "OAuth callback missing code/state", ToastLength.Long).Show();
                    Finish();
                    return;
                }

                // state format: provider:nonce
                var parts = state.Split(':');
                if (parts.Length < 1)
                {
                    Toast.MakeText(this, "Invalid OAuth state", ToastLength.Long).Show();
                    Finish();
                    return;
                }

                var provider = parts[0];

                // Retrieve stored verifier and expected state
                var prefs = Application.Context.GetSharedPreferences(Application.Context.PackageName + "_preferences", FileCreationMode.Private);
                var storedState = prefs.GetString($"oauth_state_{provider}", null);
                var verifier = prefs.GetString($"oauth_code_verifier_{provider}", null);
                if (storedState == null || verifier == null || storedState != state)
                {
                    Toast.MakeText(this, "OAuth state mismatch or missing verifier", ToastLength.Long).Show();
                    Finish();
                    return;
                }

                _ = Task.Run(async () =>
                {
                    try
                    {
                        var success = await ExchangeCodeForTokenAsync(provider, code, verifier);
                        RunOnUiThread(() => Toast.MakeText(this, success ? $"{provider} sign-in succeeded" : $"{provider} sign-in failed", ToastLength.Long).Show());
                    }
                    catch (Exception ex)
                    {
                        Android.Util.Log.Error("OAuthRedirect", ex.ToString());
                        RunOnUiThread(() => Toast.MakeText(this, "OAuth exchange failed: " + ex.Message, ToastLength.Long).Show());
                    }
                    finally
                    {
                        // Clean up stored verifier/state
                        try { prefs.Edit().Remove($"oauth_code_verifier_{provider}").Remove($"oauth_state_{provider}").Apply(); } catch { }
                        // Return to SettingsActivity
                        var intent = new Intent(this, typeof(SettingsActivity));
                        intent.SetFlags(ActivityFlags.ClearTop | ActivityFlags.NewTask);
                        StartActivity(intent);
                        Finish();
                    }
                });
            }
            catch (Exception ex)
            {
                Android.Util.Log.Error("OAuthRedirect", ex.ToString());
                Toast.MakeText(this, "OAuth handling error: " + ex.Message, ToastLength.Long).Show();
                Finish();
            }
        }

        async Task<bool> ExchangeCodeForTokenAsync(string provider, string code, string codeVerifier)
        {
            var prefs = Application.Context.GetSharedPreferences(Application.Context.PackageName + "_preferences", FileCreationMode.Private);
            using var client = new HttpClient();
            string redirectUri = "com.companyname.androidmultimedia://oauth2redirect";

            if (provider.Equals("Dropbox", StringComparison.OrdinalIgnoreCase))
            {
                var clientId = Application.Context.Resources.GetString(Resource.String.dropbox_app_key);
                var url = "https://api.dropboxapi.com/oauth2/token";
                var content = new FormUrlEncodedContent(new[] {
                    new KeyValuePair<string,string>("code", code),
                    new KeyValuePair<string,string>("grant_type", "authorization_code"),
                    new KeyValuePair<string,string>("client_id", clientId),
                    new KeyValuePair<string,string>("redirect_uri", redirectUri),
                    new KeyValuePair<string,string>("code_verifier", codeVerifier)
                });

                var resp = await client.PostAsync(url, content);
                var txt = await resp.Content.ReadAsStringAsync();
                if (!resp.IsSuccessStatusCode) { Android.Util.Log.Error("OAuthDropbox", txt); return false; }

                using var doc = System.Text.Json.JsonDocument.Parse(txt);
                var root = doc.RootElement;
                if (root.TryGetProperty("access_token", out var at))
                {
                    var access = at.GetString();
                    prefs.Edit().PutString("Dropbox_AccessToken", access).Apply();
                    if (root.TryGetProperty("refresh_token", out var rt)) prefs.Edit().PutString("Dropbox_RefreshToken", rt.GetString()).Apply();
                    return true;
                }
                return false;
            }
            else if (provider.Equals("GoogleDrive", StringComparison.OrdinalIgnoreCase) || provider.Equals("Google", StringComparison.OrdinalIgnoreCase))
            {
                var clientId = Application.Context.Resources.GetString(Resource.String.google_client_id);
                var url = "https://oauth2.googleapis.com/token";
                var content = new FormUrlEncodedContent(new[] {
                    new KeyValuePair<string,string>("code", code),
                    new KeyValuePair<string,string>("client_id", clientId),
                    new KeyValuePair<string,string>("redirect_uri", redirectUri),
                    new KeyValuePair<string,string>("grant_type", "authorization_code"),
                    new KeyValuePair<string,string>("code_verifier", codeVerifier)
                });
                var resp = await client.PostAsync(url, content);
                var txt = await resp.Content.ReadAsStringAsync();
                if (!resp.IsSuccessStatusCode) { Android.Util.Log.Error("OAuthGoogle", txt); return false; }

                using var doc = System.Text.Json.JsonDocument.Parse(txt);
                var root = doc.RootElement;
                if (root.TryGetProperty("access_token", out var at))
                {
                    var access = at.GetString();
                    prefs.Edit().PutString("GoogleDrive_AccessToken", access).Apply();
                    if (root.TryGetProperty("refresh_token", out var rt)) prefs.Edit().PutString("GoogleDrive_RefreshToken", rt.GetString()).Apply();
                    return true;
                }
                return false;
            }

            return false;
        }
    }
}
