using Android.App;
using Android.Content;
using Android.OS;
using Android.Widget;
using Android.Preferences;
using Android.Util;
using Android.Views;
using Android.Media;
using Android.Content.PM;
using Android.Net;
using Android_Multimedia.Services.Cloud;
using Microsoft.Identity.Client;
using System.Linq;
using AndroidX.AppCompat.App;

namespace Android_Multimedia
{
    [Activity(Label = "Cloud Settings", Exported = true, Theme = "@style/AppTheme")]
    public class SettingsActivity : AppCompatActivity
    {
        Button? btnOneDriveSignIn;
        Button? btnPickFile;
        TextView? tvStatus;

        // File picker / playback
        const int RequestPickFile = 1001;
        MediaPlayer? _player;
        VideoView? _videoView;
        const string LastPickedUriKey = "last_picked_uri";

        protected override void OnCreate(Bundle? savedInstanceState)
        {
            base.OnCreate(savedInstanceState);

            SetContentView(Resource.Layout.activity_settings);

            Android.Util.Log.Debug("SettingsActivity", "Resource.Id.btnOneDriveSignIn=" + Resource.Id.btnOneDriveSignIn + ", btnPickFile=" + Resource.Id.btnPickFile + ", tvCloudStatus=" + Resource.Id.tvCloudStatus);
            btnOneDriveSignIn = this.SafeFindViewById<Button>(Resource.Id.btnOneDriveSignIn);
            btnPickFile = this.SafeFindViewById<Button>(Resource.Id.btnPickFile);
            tvStatus = this.SafeFindViewById<TextView>(Resource.Id.tvCloudStatus);

            Android.Util.Log.Debug("SettingsActivity", "btnOneDriveSignIn found=" + (btnOneDriveSignIn != null) + ", btnPickFile found=" + (btnPickFile != null) + ", tvStatus found=" + (tvStatus != null));

            // Guard against missing views in the layout to avoid NullReferenceException
            if (btnOneDriveSignIn != null)
            {
                btnOneDriveSignIn.Click += BtnOneDriveSignIn_Click;
            }
            else
            {
                Log.Error("SettingsActivity", "btnOneDriveSignIn not found in activity_settings layout");
                Toast.MakeText(this, "UI error: missing sign-in button", ToastLength.Long).Show();
            }

            if (btnPickFile != null)
            {
                // Configure picker to allow PDF, TeX and DOCX files
                btnPickFile.Click += (s, e) => LaunchFilePicker(new[] { "application/pdf", "application/vnd.openxmlformats-officedocument.wordprocessingml.document", "application/x-tex", "text/x-tex" });
            }
            else
            {
                Log.Warn("SettingsActivity", "btnPickFile not found in activity_settings layout");
            }

            if (tvStatus != null)
            {
                UpdateStatus();
            }
            else
            {
                Log.Error("SettingsActivity", "tvCloudStatus not found in activity_settings layout");
                Toast.MakeText(this, "UI error: missing status text", ToastLength.Long).Show();
            }

            // Apply runtime visibility rules for optional provider buttons
            try { ApplyProviderButtonVisibility(); } catch { }
        }

        protected override void OnStart()
        {
            base.OnStart();
            // Wire up Dropbox and Google buttons dynamically if visible
            var btnDropbox = this.SafeFindViewById<Button>(Resource.Id.btnDropboxSignIn);
            var btnGoogle = this.SafeFindViewById<Button>(Resource.Id.btnGoogleSignIn);
            if (btnDropbox != null && btnDropbox.Visibility == ViewStates.Visible) btnDropbox.Click += BtnDropbox_Click;
            if (btnGoogle != null && btnGoogle.Visibility == ViewStates.Visible) btnGoogle.Click += BtnGoogle_Click;
        }

        protected override void OnStop()
        {
            base.OnStop();
            var btnDropbox = this.SafeFindViewById<Button>(Resource.Id.btnDropboxSignIn);
            var btnGoogle = this.SafeFindViewById<Button>(Resource.Id.btnGoogleSignIn);
            if (btnDropbox != null) btnDropbox.Click -= BtnDropbox_Click;
            if (btnGoogle != null) btnGoogle.Click -= BtnGoogle_Click;
            // Cleanup media resources when stopping
            try { ReleasePlayer(); } catch { }
            try { if (_videoView != null && _videoView.IsPlaying) _videoView.StopPlayback(); } catch { }
        }

        // Show or hide provider buttons based on configured client IDs or saved tokens
        void ApplyProviderButtonVisibility()
        {
            try
            {
                var btnDropbox = this.SafeFindViewById<Button>(Resource.Id.btnDropboxSignIn);
                var btnGoogle = this.SafeFindViewById<Button>(Resource.Id.btnGoogleSignIn);

                bool dropboxConfigured = false;
                bool googleConfigured = false;

                try
                {
                    var dropboxId = Application.Context.Resources.GetString(Resource.String.dropbox_app_key);
                    dropboxConfigured = !string.IsNullOrEmpty(dropboxId) && !dropboxId.Contains("YOUR_");
                }
                catch { }

                try
                {
                    var googleId = Application.Context.Resources.GetString(Resource.String.google_client_id);
                    googleConfigured = !string.IsNullOrEmpty(googleId) && !googleId.Contains("YOUR_");
                }
                catch { }

                // Also consider saved manual tokens
                try
                {
                    var prefs = GetSharedPreferences(PackageName + "_preferences", FileCreationMode.Private);
                    var dbToken = prefs.GetString("Dropbox_AccessToken", null);
                    var gdToken = prefs.GetString("GoogleDrive_AccessToken", null);
                    if (!string.IsNullOrEmpty(dbToken)) dropboxConfigured = true;
                    if (!string.IsNullOrEmpty(gdToken)) googleConfigured = true;
                }
                catch { }

                if (btnDropbox != null)
                    btnDropbox.Visibility = dropboxConfigured ? ViewStates.Visible : ViewStates.Gone;
                if (btnGoogle != null)
                    btnGoogle.Visibility = googleConfigured ? ViewStates.Visible : ViewStates.Gone;
            }
            catch (System.Exception ex)
            {
                Android.Util.Log.Warn("SettingsActivity", "ApplyProviderButtonVisibility failed: " + ex.Message);
            }
        }

        void UpdateStatus()
        {
            ISharedPreferences prefs = GetSharedPreferences(PackageName + "_preferences", FileCreationMode.Private);
            var oneToken = prefs.GetString("OneDrive_AccessToken", null);
            var dbToken = prefs.GetString("Dropbox_AccessToken", null);
            var gdToken = prefs.GetString("GoogleDrive_AccessToken", null);
            if (tvStatus != null)
            {
                tvStatus.Text = $"OneDrive: {(string.IsNullOrEmpty(oneToken) ? "Not signed in" : "Signed in")}; Dropbox: {(string.IsNullOrEmpty(dbToken) ? "Not configured" : "Configured")}; Google: {(string.IsNullOrEmpty(gdToken) ? "Not configured" : "Configured")}";
            }
            else
            {
                Log.Warn("SettingsActivity", "UpdateStatus called but tvStatus is null");
            }
        }

        // OneDrive interactive sign-in using MSAL
        async void BtnOneDriveSignIn_Click(object? sender, EventArgs e)
        {
            try
            {
                var ctx = Application.Context;
                var clientId = ctx.Resources.GetString(Resource.String.one_drive_client_id);
                if (string.IsNullOrEmpty(clientId) || clientId.Contains("YOUR_ONEDRIVE_CLIENT_ID"))
                {
                    Toast.MakeText(this, "OneDrive client id not configured in strings.xml", ToastLength.Long).Show();
                    return;
                }

                var app = Microsoft.Identity.Client.PublicClientApplicationBuilder.Create(clientId)
                    .WithRedirectUri($"msal{clientId}://auth")
                    .Build();

                var scopes = new[] { "Files.Read", "offline_access", "User.Read" };
                var accounts = await app.GetAccountsAsync();
                AuthenticationResult result;
                try
                {
                    result = await app.AcquireTokenSilent(scopes, accounts.FirstOrDefault()).ExecuteAsync();
                }
                catch (Microsoft.Identity.Client.MsalUiRequiredException)
                {
                    result = await app.AcquireTokenInteractive(scopes).WithParentActivityOrWindow(this).ExecuteAsync();
                }

                if (result != null && !string.IsNullOrEmpty(result.AccessToken))
                {
                    var prefs = GetSharedPreferences(PackageName + "_preferences", FileCreationMode.Private);
                    prefs.Edit().PutString("OneDrive_AccessToken", result.AccessToken).Apply();
                    RunOnUiThread(() => Toast.MakeText(this, "OneDrive signed in", ToastLength.Short).Show());
                    UpdateStatus();
                }
            }
            catch (Exception ex)
            {
                Android.Util.Log.Error("SettingsActivity", ex.ToString());
                RunOnUiThread(() => Toast.MakeText(this, "OneDrive sign-in failed: " + ex.Message, ToastLength.Long).Show());
            }
        }

        // Dropbox: prompt user to paste an access token (manual) or open instructions
        void BtnDropbox_Click(object? sender, EventArgs e)
        {
            try
            {
                // Offer interactive PKCE sign-in or manual paste
                var builder = new Android.App.AlertDialog.Builder(this);
                builder.SetTitle("Configure Dropbox");
                builder.SetItems(new[] { "Sign in (Dropbox)", "Paste token", "Open console" }, (s, args) =>
                {
                    switch (args.Which)
                    {
                        case 0: StartPkceAuth("Dropbox"); break;
                        case 1: ShowPasteTokenDialog("Dropbox"); break;
                        case 2:
                            var url = "https://www.dropbox.com/developers/apps";
                            StartActivity(new Intent(Intent.ActionView, Android.Net.Uri.Parse(url)));
                            break;
                    }
                });
                builder.Show();
            }
            catch (Exception ex) { Android.Util.Log.Error("SettingsActivity", ex.ToString()); }
        }

        void BtnGoogle_Click(object? sender, EventArgs e)
        {
            try
            {
                var builder = new Android.App.AlertDialog.Builder(this);
                builder.SetTitle("Configure Google Drive");
                builder.SetItems(new[] { "Sign in (Google)", "Paste token", "Open console" }, (s, args) =>
                {
                    switch (args.Which)
                    {
                        case 0: StartPkceAuth("GoogleDrive"); break;
                        case 1: ShowPasteTokenDialog("GoogleDrive"); break;
                        case 2:
                            var url = "https://console.cloud.google.com/apis/credentials";
                            StartActivity(new Intent(Intent.ActionView, Android.Net.Uri.Parse(url)));
                            break;
                    }
                });
                builder.Show();
            }
            catch (Exception ex) { Android.Util.Log.Error("SettingsActivity", ex.ToString()); }
        }

        void StartPkceAuth(string provider)
        {
            try
            {
                var (verifier, challenge) = Android_Multimedia.Utils.OAuthPkce.CreatePkcePair();
                var nonce = Guid.NewGuid().ToString("N");
                var state = provider + ":" + nonce;
                var prefs = GetSharedPreferences(PackageName + "_preferences", FileCreationMode.Private);
                prefs.Edit().PutString($"oauth_code_verifier_{provider}", verifier).PutString($"oauth_state_{provider}", state).Apply();

                string redirectUri = "com.companyname.androidmultimedia://oauth2redirect";
                string authUrl = null;
                if (provider == "Dropbox")
                {
                    var clientId = Application.Context.Resources.GetString(Resource.String.dropbox_app_key);
                    authUrl = $"https://www.dropbox.com/oauth2/authorize?response_type=code&client_id={System.Uri.EscapeDataString(clientId)}&redirect_uri={System.Uri.EscapeDataString(redirectUri)}&code_challenge={System.Uri.EscapeDataString(challenge)}&code_challenge_method=S256&state={System.Uri.EscapeDataString(state)}&token_access_type=offline";
                }
                else if (provider == "GoogleDrive")
                {
                    var clientId = Application.Context.Resources.GetString(Resource.String.google_client_id);
                    var scope = "https://www.googleapis.com/auth/drive.readonly";
                    authUrl = $"https://accounts.google.com/o/oauth2/v2/auth?client_id={System.Uri.EscapeDataString(clientId)}&redirect_uri={System.Uri.EscapeDataString(redirectUri)}&response_type=code&scope={System.Uri.EscapeDataString(scope)}&code_challenge={System.Uri.EscapeDataString(challenge)}&code_challenge_method=S256&access_type=offline&prompt=consent&state={System.Uri.EscapeDataString(state)}";
                }

                if (!string.IsNullOrEmpty(authUrl))
                {
                    StartActivity(new Intent(Intent.ActionView, Android.Net.Uri.Parse(authUrl)));
                }
            }
            catch (Exception ex)
            {
                Android.Util.Log.Error("SettingsActivity", ex.ToString());
                Toast.MakeText(this, "Failed to start auth: " + ex.Message, ToastLength.Long).Show();
            }
        }

        void ShowPasteTokenDialog(string provider)
        {
            try
            {
                var input = new EditText(this) { Hint = "Paste access token here" };
                var dlg = new Android.App.AlertDialog.Builder(this);
                dlg.SetTitle($"Paste {provider} token");
                dlg.SetView(input);
                dlg.SetPositiveButton("Save", (s, e) => {
                    var token = input.Text ?? string.Empty;
                    if (!string.IsNullOrEmpty(token))
                    {
                        var prefs = GetSharedPreferences(PackageName + "_preferences", FileCreationMode.Private);
                        if (provider == "Dropbox") prefs.Edit().PutString("Dropbox_AccessToken", token).Apply();
                        else if (provider == "GoogleDrive") prefs.Edit().PutString("GoogleDrive_AccessToken", token).Apply();
                        RunOnUiThread(() => Toast.MakeText(this, provider + " token saved", ToastLength.Short).Show());
                        UpdateStatus();
                    }
                });
                dlg.SetNegativeButton("Cancel", (s, e) => { });
                dlg.Show();
            }
            catch (Exception ex) { Android.Util.Log.Error("SettingsActivity", ex.ToString()); }
        }

        // Launch the system picker requesting persistable read permission
        void LaunchFilePicker(string[] mimeTypes)
        {
            var intent = new Intent(Intent.ActionOpenDocument);
            intent.AddCategory(Intent.CategoryOpenable);

            if (mimeTypes == null || mimeTypes.Length == 0)
            {
                intent.SetType("*/*");
            }
            else if (mimeTypes.Length == 1)
            {
                intent.SetType(mimeTypes[0]);
            }
            else
            {
                // When requesting multiple specific mime types, set a generic type and supply EXTRA_MIME_TYPES
                intent.SetType("*/*");
                intent.PutExtra(Intent.ExtraMimeTypes, mimeTypes);
            }

            intent.AddFlags(ActivityFlags.GrantReadUriPermission | ActivityFlags.GrantPersistableUriPermission);
            StartActivityForResult(intent, RequestPickFile);
        }

        // Handle picker result, persist permission and play
        protected override void OnActivityResult(int requestCode, Result resultCode, Intent? data)
        {
            base.OnActivityResult(requestCode, resultCode, data);

            if (requestCode != RequestPickFile || resultCode != Result.Ok || data?.Data == null)
                return;

            var uri = data.Data;
            Android.Util.Log.Debug("Picker", $"Picked URI: {uri}");

            // Persist grant flags (read/write) so URI can be used across reboots
            ActivityFlags takeFlags = (ActivityFlags)((int)data.Flags & (int)(ActivityFlags.GrantReadUriPermission | ActivityFlags.GrantWriteUriPermission));
            try
            {
                ContentResolver.TakePersistableUriPermission(uri, takeFlags);
            }
            catch (System.Exception ex)
            {
                Android.Util.Log.Warn("Picker", "Could not persist URI permission: " + ex);
            }

            // Save picked URI for later use
            ISharedPreferences prefs = GetSharedPreferences(PackageName + "_preferences", FileCreationMode.Private);
            prefs.Edit().PutString(LastPickedUriKey, uri.ToString()).Apply();

            // Decide how to open the picked file by MIME (try ContentResolver.GetType)
            var mime = ContentResolver.GetType(uri) ?? string.Empty;
            try
            {
                if (mime.StartsWith("video"))
                {
                    PlayVideoUri(uri);
                }
                else if (mime.StartsWith("audio"))
                {
                    PlayAudioUri(uri);
                }
                else if (mime.Equals("application/pdf", StringComparison.OrdinalIgnoreCase)
                      || mime.Equals("application/vnd.openxmlformats-officedocument.wordprocessingml.document", StringComparison.OrdinalIgnoreCase)
                      || mime.Equals("application/x-tex", StringComparison.OrdinalIgnoreCase)
                      || mime.Equals("text/x-tex", StringComparison.OrdinalIgnoreCase))
                {
                    // Open document in app preview activity
                    try
                    {
                        var previewIntent = new Intent(this, typeof(DocumentPreviewActivity));
                        previewIntent.PutExtra("uri", uri.ToString());
                        previewIntent.PutExtra("mime", mime ?? string.Empty);
                        previewIntent.AddFlags(ActivityFlags.GrantReadUriPermission);
                        StartActivity(previewIntent);
                    }
                    catch (Exception ex)
                    {
                        Android.Util.Log.Warn("SettingsActivity", "Unable to open document preview: " + ex.Message);
                        Toast.MakeText(this, "Cannot open document: " + ex.Message, ToastLength.Long).Show();
                    }
                }
                else
                {
                    // Fallback: try to open with ACTION_VIEW or treat as audio
                    try
                    {
                        var viewIntent = new Intent(Intent.ActionView);
                        viewIntent.SetDataAndType(uri, mime != string.Empty ? mime : "*/*");
                        viewIntent.AddFlags(ActivityFlags.GrantReadUriPermission);
                        StartActivity(viewIntent);
                    }
                    catch (Exception ex)
                    {
                        Android.Util.Log.Warn("SettingsActivity", "Unhandled file type, fallback failed: " + ex.Message);
                        Toast.MakeText(this, "Picked file saved but cannot be opened: " + ex.Message, ToastLength.Long).Show();
                    }
                }
            }
            catch (Exception ex)
            {
                Android.Util.Log.Warn("SettingsActivity", "Error handling picked file: " + ex.Message);
            }
        }

        // Play audio using MediaPlayer + ParcelFileDescriptor (works with content:// URIs)
        void PlayAudioUri(Android.Net.Uri uri)
        {
            ReleasePlayer();

            try
            {
                _player = new MediaPlayer();
                _player.SetAudioStreamType(global::Android.Media.Stream.Music);

                // Attach handlers before preparing to avoid race conditions
                _player.Prepared += (s, e) => _player?.Start();
                _player.Error += (s, e) =>
                {
                    Android.Util.Log.Error("Player", $"MediaPlayer error: {e.What}");
                    Toast.MakeText(this, "Playback error", ToastLength.Long).Show();
                    ReleasePlayer();
                };

                // Use the Uri-based SetDataSource overload so we don't need to keep a ParcelFileDescriptor
                _player.SetDataSource(this, uri);
                _player.PrepareAsync();
            }
            catch (System.Exception ex)
            {
                Android.Util.Log.Error("Player", ex.ToString());
                Toast.MakeText(this, "Playback error: " + ex.Message, ToastLength.Long).Show();
                ReleasePlayer();
            }
        }

        // Play video using VideoView (simplest) — make sure your layout includes a VideoView with id videoView if you want inline video playback
        void PlayVideoUri(Android.Net.Uri uri)
        {
            try
            {
                _videoView ??= this.SafeFindViewById<VideoView>(Resource.Id.videoView);

                if (_videoView != null)
                {
                    var controller = new MediaController(this);
                    controller.SetAnchorView(_videoView);
                    _videoView.SetMediaController(controller);
                    _videoView.SetVideoURI(uri);
                    _videoView.RequestFocus();
                    _videoView.Start();
                    return;
                }

                Toast.MakeText(this, "No VideoView in layout; add one or play as audio.", ToastLength.Long).Show();
            }
            catch (System.Exception ex)
            {
                Android.Util.Log.Error("Player", ex.ToString());
                Toast.MakeText(this, "Playback error: " + ex.Message, ToastLength.Long).Show();
            }
        }

        // Use a persisted URI later (open descriptor or play)
        void UsePersistedUri()
        {
            ISharedPreferences prefs = GetSharedPreferences(PackageName + "_preferences", FileCreationMode.Private);
            var uriString = prefs.GetString(LastPickedUriKey, null);
            if (string.IsNullOrEmpty(uriString)) return;

            var uri = Android.Net.Uri.Parse(uriString);
            var mime = ContentResolver.GetType(uri) ?? "";
            if (mime.StartsWith("video"))
                PlayVideoUri(uri);
            else
                PlayAudioUri(uri);
        }

        // Release MediaPlayer resources
        void ReleasePlayer()
        {
            try
            {
                if (_player != null)
                {
                    _player.Stop();
                    _player.Reset();
                    _player.Release();
                    _player = null;
                }
            }
            catch { /* ignore cleanup errors */ }
        }

        // Duplicate sign-in handler removed; MSAL-based sign-in implemented earlier in the file.

        // End of activity methods
    }
}
