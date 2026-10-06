using Android.App;
using Android.Content;
using Android.Content.PM;
using Android.OS;
using Android.Views;
using Android.Media;
using Android.Preferences;
using Android.Text;
using Android.Text.Style;
using Android.Graphics;
using Android.Widget;
using System;
using System.Threading;
using System.Threading.Tasks;
using System.Collections.Generic;
// ExoPlayer service namespace (will compile if ExoPlayer binding present)
using Android_Multimedia.Platforms.Android.ExoPlayer;
using Android_Multimedia.Services;
using Android_Multimedia.Services.Cloud;
using AndroidX.Core.Content;
using AndroidX.AppCompat.App;
using AndroidX.AppCompat.Widget;
using AndroidX.Activity.Result;
using AndroidX.Activity.Result.Contract;

namespace Android_Multimedia
{
    [Activity(Label = "Android_Multimedia", MainLauncher = true, Icon = "@mipmap/ic_launcher", Theme = "@style/AppTheme", ConfigurationChanges = ConfigChanges.ScreenSize | ConfigChanges.Orientation)]
    public class MainActivity : AppCompatActivity
    {
        public static Activity? Instance { get; private set; }

        const int PickFileRequestCode = 1001;

        VideoView videoView = null!;
        ImageView photoView = null!;
        Button btnPickFile = null!;
        Button btnPlayPause = null!;
        Button btnCloud = null!;
        Button btnGallery = null!;
        // Temporary test button was removed
        TextView tagsView = null!;
        Spinner actionsSpinner = null!;
        EventHandler? photoClickHandler;

        FrameLayout exoContainer = null!;

        bool isPlaying = false;
        global::Android.Net.Uri? currentUri = null;

        // ActivityResult launcher for modern picker, nullable so assignments from possibly-null URIs do not warn
        ActivityResultLauncher? getContentLauncher;

        // Helper class implementing the AndroidX activity result callback that forwards a Uri to an Action
        private class UriActivityResultCallback : Java.Lang.Object, AndroidX.Activity.Result.IActivityResultCallback
        {
            private readonly Action<Android.Net.Uri?> callback;
            public UriActivityResultCallback(Action<Android.Net.Uri?> cb) { callback = cb; }
            public void OnActivityResult(Java.Lang.Object result)
            {
                try
                {
                    var uri = result as Android.Net.Uri;
                    callback?.Invoke(uri);
                }
                catch (Exception ex)
                {
                    Android.Util.Log.Warn("MainActivity", "UriActivityResultCallback failed: " + ex.Message);
                }
            }
        }

        public override bool OnCreateOptionsMenu(IMenu menu)
        {
            try
            {
                MenuInflater.Inflate(Resource.Menu.main_menu, menu);
                return true;
            }
            catch (Exception ex)
            {
                Android.Util.Log.Warn("MainActivity", "OnCreateOptionsMenu failed: " + ex.Message);
                return base.OnCreateOptionsMenu(menu);
            }
        }

        public override bool OnOptionsItemSelected(IMenuItem item)
        {
            try
            {
                int id = item.ItemId;
                if (id == Resource.Id.menu_pick_file)
                {
                    try { RunOnUiThread(() => btnPickFile?.PerformClick()); } catch { }
                    return true;
                }
                if (id == Resource.Id.menu_play_pause)
                {
                    try { RunOnUiThread(() => btnPlayPause?.PerformClick()); } catch { }
                    return true;
                }
                if (id == Resource.Id.menu_settings)
                {
                    try { StartActivity(typeof(SettingsActivity)); } catch (Exception ex) { Android.Util.Log.Warn("MainActivity", "StartSettings failed: " + ex.Message); }
                    return true;
                }
                if (id == Resource.Id.menu_gallery)
                {
                    try { StartActivity(typeof(GalleryActivity)); } catch (Exception ex) { Android.Util.Log.Warn("MainActivity", "StartGallery failed: " + ex.Message); }
                    return true;
                }
                if (id == Resource.Id.menu_visualizer)
                {
                    try { StartActivity(typeof(VisualizerActivity)); } catch (Exception ex) { Android.Util.Log.Warn("MainActivity", "StartVisualizer failed: " + ex.Message); }
                    return true;
                }
            }
            catch (Exception ex) { Android.Util.Log.Warn("MainActivity", "OnOptionsItemSelected error: " + ex.Message); }

            return base.OnOptionsItemSelected(item);
        }

        protected override void OnCreate(Bundle? savedInstanceState)
        {
            base.OnCreate(savedInstanceState);
            Android.Util.Log.Debug("MainActivity", "OnCreate invoked");

            // Make activity occupy the full device screen area (immersive fullscreen)
            try
            {
                Window.AddFlags(WindowManagerFlags.Fullscreen);
                // Use SystemUiFlags property to avoid the obsolete SystemUiVisibility
                Window.DecorView.SystemUiFlags =
                    SystemUiFlags.HideNavigation | SystemUiFlags.Fullscreen | SystemUiFlags.ImmersiveSticky;
            }
            catch (Exception) { }

            try
            {
                Instance = this;

                // Set our view from the "main" layout resource early so inflation issues are caught
                SetContentView(global::Android_Multimedia.Resource.Layout.activity_main);

                // Wire up the toolbar as the activity app bar so options menu shows in the bar
                try
                {
                    var toolbar = FindViewById<AndroidX.AppCompat.Widget.Toolbar>(Resource.Id.toolbar);
                    if (toolbar != null) SetSupportActionBar(toolbar);
                }
                catch (Exception ex) { Android.Util.Log.Warn("MainActivity", "SetSupportActionBar failed: " + ex.Message); }

                // Register Activity Result launcher for file picking (GetContent)
                try
                {
                    // Use a small IActivityResultCallback adapter to receive the Java.Lang.Object result
                    getContentLauncher = RegisterForActivityResult(new ActivityResultContracts.GetContent(), new UriActivityResultCallback((resultUri) =>
                    {
                        try
                        {
                            if (resultUri != null) HandlePickedUriFromLauncher(resultUri);
                        }
                        catch (Exception ex) { Android.Util.Log.Warn("MainActivity", "GetContent callback failed: " + ex.Message); }
                    }));
                }
                catch (Exception ex)
                {
                    Android.Util.Log.Warn("MainActivity", "RegisterForActivityResult failed: " + ex.Message);
                }

                // Confirm UI inflated
                }
                // custom adapter defined below
                catch (Exception ex)
                {
                    // Log and surface the error so we can diagnose blank UI / inflation failures
                    Android.Util.Log.Error("MainActivity", ex.ToString());
                    Toast.MakeText(this, "UI error: " + ex.Message, ToastLength.Long).Show();
                    // Rethrow if desired or continue with minimal behavior
                }
                // Resolve and assign UI elements defensively using centralized helper
                var exoContainerView = this.SafeFindViewByName<FrameLayout>("exoContainer");
                if (exoContainerView == null) Android.Util.Log.Error("MainActivity", "Missing view: exoContainer"); else exoContainer = exoContainerView;

                var vv = this.SafeFindViewByName<VideoView>("videoView");
                if (vv == null) Android.Util.Log.Error("MainActivity", "Missing view: videoView"); else videoView = vv;

                var bPick = this.SafeFindViewByName<Button>("btnPickFile");
                if (bPick == null) Android.Util.Log.Error("MainActivity", "Missing view: btnPickFile"); else btnPickFile = bPick;

                var bPlay = this.SafeFindViewByName<Button>("btnPlayPause");
                if (bPlay == null) Android.Util.Log.Error("MainActivity", "Missing view: btnPlayPause"); else btnPlayPause = bPlay;

                var bCloud = this.SafeFindViewByName<Button>("btnCloud");
                if (bCloud == null) Android.Util.Log.Error("MainActivity", "Missing view: btnCloud"); else btnCloud = bCloud;
            // Keep cloud button enabled so it can open SettingsActivity to configure providers
            try { btnCloud.Enabled = true; } catch (Exception ex) { Android.Util.Log.Warn("MainActivity", "Enable btnCloud failed: " + ex.Message); }
            var bGallery = this.SafeFindViewByName<Button>("btnGallery");
            if (bGallery == null) Android.Util.Log.Error("MainActivity", "Missing view: btnGallery"); else btnGallery = bGallery;
            // Test stream button removed
            var tv = this.SafeFindViewByName<TextView>("tagsView");
            if (tv == null) Android.Util.Log.Error("MainActivity", "Missing view: tagsView"); else tagsView = tv;

            var pv = this.SafeFindViewByName<ImageView>("photoView");
            if (pv == null) Android.Util.Log.Error("MainActivity", "Missing view: photoView"); else photoView = pv;

            var sp = this.SafeFindViewByName<Spinner>("spinnerActions");
            if (sp == null) Android.Util.Log.Error("MainActivity", "Missing view: spinnerActions"); else actionsSpinner = sp;

            var mediaController = new MediaController(this);
            mediaController.SetAnchorView(videoView);
            videoView.SetMediaController(mediaController);

            // Try to initialize ExoPlayer; if it fails, fallback to VideoView
            try
            {
                ExoPlayerService.Initialize(this, exoContainer);
                videoView.Visibility = ViewStates.Gone;
            }
            catch (Exception ex)
            {
                // ExoPlayer not available; keep VideoView visible and log the error
                Android.Util.Log.Warn("MainActivity", "ExoPlayer init failed: " + ex.Message);
                videoView.Visibility = ViewStates.Visible;
                if (exoContainer != null) exoContainer.RemoveAllViews();
            }

            // Register video view with playback service
            PlaybackService.RegisterVideoView(videoView);

            // Add a simple music visualizer overlay to the exoContainer and expose mode toggle
            try
            {
                if (exoContainer != null)
                {
                    VisualizerManager.Initialize(this, exoContainer);
                }
                // Attach visualizer label control so AudioVisualizer can show status
                try
                {
                    var visLabel = this.SafeFindViewByName<TextView>("visualizerLabel");
                    if (visLabel != null) AudioVisualizer.AttachLabel(visLabel);
                }
                catch (Exception lblEx) { Android.Util.Log.Warn("MainActivity", "AttachLabel failed: " + lblEx.Message); }
            }
            catch (Exception visualEx) { Android.Util.Log.Warn("MainActivity", "Visualizer init failed: " + visualEx.Message); }

            if (btnPickFile != null)
                btnPickFile.Click += BtnPickFile_Click;
            else
                Android.Util.Log.Warn("MainActivity", "btnPickFile is null");

            if (btnPlayPause != null)
                btnPlayPause.Click += BtnPlayPause_Click;
            else
                Android.Util.Log.Warn("MainActivity", "btnPlayPause is null");

            if (btnCloud != null)
                btnCloud.Click += BtnCloud_Click;
            else
                Android.Util.Log.Warn("MainActivity", "btnCloud is null");

            if (btnGallery != null)
                btnGallery.Click += BtnGallery_Click;
            else
                Android.Util.Log.Warn("MainActivity", "btnGallery is null");

            // Diagnostic: log stored cloud preference tokens at startup
            try { LogCloudPreferences(); } catch (Exception prefEx) { Android.Util.Log.Warn("MainActivity", "LogCloudPreferences failed: " + prefEx.Message); }


            // Populate actions spinner with a non-actionable placeholder at index 0
            var actions = new[] { "Select action...", "Pick File", "Play/Pause", "Cloud", "Gallery", "Open Fullscreen" };
            var spinnerAdapter = new ActionSpinnerAdapter(this, Android.Resource.Layout.SimpleSpinnerItem, actions);
            spinnerAdapter.SetDropDownViewResource(Android.Resource.Layout.SimpleSpinnerDropDownItem);
            actionsSpinner.Adapter = spinnerAdapter;
            actionsSpinner.ItemSelected += (s, ev) =>
            {
                var pos = actionsSpinner.SelectedItemPosition;
                // Ignore placeholder
                if (pos <= 0) return;

                var choice = actions[pos];
                try
                {
                    switch (choice)
                    {
                        case "Pick File":
                            BtnPickFile_Click(btnPickFile, EventArgs.Empty);
                            break;
                        case "Play/Pause":
                            BtnPlayPause_Click(btnPlayPause, EventArgs.Empty);
                            break;
                        case "Cloud":
                            BtnCloud_Click(btnCloud, EventArgs.Empty);
                            break;
                        case "Gallery":
                            BtnGallery_Click(btnGallery, EventArgs.Empty);
                            break;
                        case "Open Fullscreen":
                            if (currentUri != null && IsImageUri(currentUri))
                            {
                                var intent = new Intent(this, typeof(FullscreenImageActivity));
                                intent.PutExtra("image_uri", currentUri.ToString());
                                // Grant temporary read permission for content:// URIs (FileProvider)
                                intent.AddFlags(ActivityFlags.GrantReadUriPermission);
                                StartActivity(intent);
                            }
                            else
                            {
                                Toast.MakeText(this, "No image to open fullscreen", ToastLength.Short).Show();
                            }
                            break;
                    }
                }
                catch (Exception ex)
                {
                    Android.Util.Log.Error("MainActivity", ex.ToString());
                    RunOnUiThread(() => Toast.MakeText(this, "Action error: " + ex.Message, ToastLength.Short).Show());
                }
                finally
                {
                    // Reset spinner selection to placeholder
                    actionsSpinner.SetSelection(0);
                }
            };

        // Handle Uri returned by ActivityResultContract GetContent
        void HandlePickedUriFromLauncher(Android.Net.Uri uri)
        {
            try
            {
                Android.Util.Log.Debug("MainActivity", "HandlePickedUriFromLauncher: " + uri.ToString());
                currentUri = uri;
                try
                {
                    // Attempt to take persistable permission where possible
                    ContentResolver.TakePersistableUriPermission(uri, ActivityFlags.GrantReadUriPermission | ActivityFlags.GrantWriteUriPermission);
                }
                catch (Exception ex) { Android.Util.Log.Warn("MainActivity", "Could not take persistable permission: " + ex.Message); }

                try
                {
                    ISharedPreferences prefs = GetSharedPreferences(PackageName + "_preferences", FileCreationMode.Private);
                    prefs.Edit().PutString("last_picked_uri", uri.ToString()).Apply();
                }
                catch (Exception ex) { Android.Util.Log.Warn("MainActivity", "Could not save picked uri: " + ex.Message); }

                try { Toast.MakeText(this, "Picked: " + uri.ToString(), ToastLength.Short).Show(); } catch (Exception ex) { Android.Util.Log.Warn("MainActivity", "Toast failed: " + ex.Message); }
            }
            catch (Exception ex) { Android.Util.Log.Warn("MainActivity", "HandlePickedUriFromLauncher failed: " + ex.Message); }
        }

            // custom adapter defined below
        }

        private bool IsCloudConfigured()
        {
            try
            {
                ISharedPreferences prefs = GetSharedPreferences(PackageName + "_preferences", FileCreationMode.Private);
                var one = prefs.GetString("OneDrive_AccessToken", null);
                var drop = prefs.GetString("Dropbox_AccessToken", null);
                return !string.IsNullOrEmpty(one) || !string.IsNullOrEmpty(drop);
            }
            catch { return false; }
        }

        private class ActionSpinnerAdapter : ArrayAdapter<string>
        {
            Activity ctx;
            string[] arr;
            public ActionSpinnerAdapter(Activity context, int resource, string[] objects) : base(context, resource, objects)
            {
                ctx = context;
                arr = objects;
            }

            public override bool IsEnabled(int position)
            {
                return position != 0;
            }

            public override View GetDropDownView(int position, View? convertView, ViewGroup? parent)
            {
                var view = base.GetDropDownView(position, convertView, parent);
                try
                {
                    var tv = view.FindViewById<TextView>(Android.Resource.Id.Text1);
                    if (tv != null)
                        tv.SetTextColor(position == 0 ? Android.Graphics.Color.Gray : Android.Graphics.Color.Black);
                }
                catch (Exception ex) { Android.Util.Log.Warn("MainActivity", "BtnCloud pre-check failed: " + ex.Message); }
                return view;
            }

            public override View GetView(int position, View? convertView, ViewGroup? parent)
            {
                var view = base.GetView(position, convertView, parent);
                try
                {
                    var tv = view.FindViewById<TextView>(Android.Resource.Id.Text1);
                    if (tv != null)
                        tv.SetTextColor(position == 0 ? Android.Graphics.Color.Gray : Android.Graphics.Color.Black);
                }
                catch (Exception ex) { Android.Util.Log.Warn("MainActivity", "ShowPickerDialogAsync failed: " + ex.Message); }
                return view;
            }
        }

        private async void BtnCloud_Click(object? sender, EventArgs e)
        {
            // If cloud is not configured, open SettingsActivity so user can sign in
            if (!IsCloudConfigured())
            {
                try
                {
                    var intent = new Intent(this, typeof(SettingsActivity));
                    StartActivity(intent);
                }
                catch (Exception ex) { Android.Util.Log.Warn("MainActivity", "svc.GetStreamUriAsync or picker handling failed: " + ex.Message); }
                return;
            }

            // Preserve original button text for restoration; guard against null
            string originalText = btnCloud?.Text ?? string.Empty;
            if (btnCloud != null)
            {
                btnCloud.Enabled = false;
                btnCloud.Text = "Loading...";
            }
            else
            {
                Android.Util.Log.Warn("MainActivity", "btnCloud is null in BtnCloud_Click");
            }

            try
            {
                var providers = new[] { "OneDrive", "Dropbox", "Google Drive" };
                var providerChoice = await ShowPickerDialogAsync("Select cloud provider", providers);
                if (providerChoice == null)
                    return;

                var providerName = providers[providerChoice.Value];
                ICloudService svc = CloudServiceFactory.Create(providerName);

                await svc.InitializeAsync();
                var files = await svc.ListFilesAsync(null);
                if (files == null || files.Length == 0)
                {
                    Toast.MakeText(this, $"No files found in {providerName}.", ToastLength.Long).Show();
                    return;
                }

                var ids = new List<string>();
                var names = new List<string>();
                foreach (var entry in files)
                {
                    var parts = entry.Split('|');
                    if (parts.Length >= 2)
                    {
                        ids.Add(parts[0]);
                        names.Add(parts[1]);
                    }
                    else
                    {
                        ids.Add(entry);
                        names.Add(entry);
                    }
                }

                var fileChoice = await ShowPickerDialogAsync(providerName + " files", names.ToArray());
                if (fileChoice == null)
                    return;

                var fileId = ids[fileChoice.Value];
                var fileName = names[fileChoice.Value];
                var streamUri = await svc.GetStreamUriAsync(fileId); // System.Uri
                if (streamUri == null)
                {
                    RunOnUiThread(() => Toast.MakeText(this, "Could not retrieve file stream.", ToastLength.Long).Show());
                    return;
                }
                var androidUri = Android.Net.Uri.Parse(streamUri.ToString());
                await ShowCloudActionDialog(androidUri, providerName, fileName, originalText);
            }
            catch (Exception ex)
            {
                Android.Util.Log.Error("MainActivity", ex.ToString());
                Toast.MakeText(this, "Cloud error: " + ex.Message, ToastLength.Long).Show();
            }
            finally
            {
                RunOnUiThread(() => {
                    if (btnCloud != null) { btnCloud.Enabled = true; btnCloud.Text = originalText; }
                });
            }
        }

        private Task<int?> ShowPickerDialogAsync(string title, string[] items)
        {
            var tcs = new TaskCompletionSource<int?>();
            RunOnUiThread(() =>
            {
                try
                {
                var builder = new Android.App.AlertDialog.Builder(this);
                    builder.SetTitle(title);
                    builder.SetItems(items, (s, args) => tcs.TrySetResult(args.Which));
                    builder.SetNegativeButton("Cancel", (s, args) => tcs.TrySetResult(null));
                    builder.Show();
                }
                catch (Exception ex)
                {
                    tcs.TrySetException(ex);
                }
            });
            return tcs.Task;
        }

        private async Task ShowCloudActionDialog(Android.Net.Uri androidStreamUri, string providerName, string fileName, string originalText)
        {
            try
            {
                var options = new System.Collections.Generic.List<string>();
                bool isHttp = androidStreamUri != null && (androidStreamUri.Scheme == "http" || androidStreamUri.Scheme == "https");
                bool canStream = isHttp && ExoPlayerService.IsAvailable;
                if (canStream) options.Add("Stream (ExoPlayer)");
                // Offer embedded open for PDFs
                if (!string.IsNullOrEmpty(fileName) && fileName.EndsWith(".pdf", StringComparison.OrdinalIgnoreCase))
                    options.Add("Open (Embedded)");
                options.Add("Open");
                options.Add("Download");

                var tcs = new TaskCompletionSource<bool>();
                RunOnUiThread(() =>
                {
                    try
                    {
                        var optDialog = new Android.App.AlertDialog.Builder(this);
                        optDialog.SetTitle(providerName + " - choose action");
                        optDialog.SetItems(options.ToArray(), (s4, args4) =>
                        {
                            var choice = options[args4.Which];
                            _ = HandleCloudChoiceAsync(choice, androidStreamUri, providerName, originalText);
                            tcs.TrySetResult(true);
                        });
                        optDialog.SetNegativeButton("Cancel", (ss, ee) => tcs.TrySetResult(true));
                        optDialog.Show();
                    }
                    catch (Exception ex)
                    {
                        Android.Util.Log.Error("MainActivity", ex.ToString());
                        tcs.TrySetException(ex);
                    }
                });

                await tcs.Task;
            }
            catch (Exception ex)
            {
                Android.Util.Log.Error("MainActivity", ex.ToString());
                RunOnUiThread(() => Toast.MakeText(this, "Action dialog error: " + ex.Message, ToastLength.Long).Show());
            }
        }

        private async Task HandleCloudChoiceAsync(string choice, Android.Net.Uri androidUri, string providerName, string originalText)
        {
            try
            {
                if (choice.StartsWith("Stream") && androidUri != null && (androidUri.Scheme == "http" || androidUri.Scheme == "https"))
                {
                    try
                    {
                        RunOnUiThread(() => PlayUri(androidUri));
                    }
                    catch (Exception exPlay)
                    {
                        Android.Util.Log.Error("MainActivity", exPlay.ToString());
                        RunOnUiThread(() => Toast.MakeText(this, "Playback error: " + exPlay.Message, ToastLength.Long).Show());
                    }
                    finally
                    {
                        RunOnUiThread(() => { btnCloud.Enabled = true; btnCloud.Text = originalText; });
                    }
                    return;
                }

                if (choice == "Open (Embedded)")
                {
                    Android.Net.Uri documentUri = androidUri;
                    try
                    {
                        if (androidUri != null && (androidUri.Scheme == "http" || androidUri.Scheme == "https"))
                        {
                            var downloadedPath = await DownloadToTempFileWithProgressAsync(
                                new Uri(androidUri.ToString()),
                                providerName,
                                new Progress<int>(_ => { }),
                                System.Threading.CancellationToken.None);

                            var file = new Java.IO.File(downloadedPath);
                            try
                            {
                                documentUri = FileProvider.GetUriForFile(this, PackageName + ".fileprovider", file);
                            }
                            catch
                            {
                                documentUri = Android.Net.Uri.FromFile(file);
                            }
                        }

                        RunOnUiThread(() =>
                        {
                            var intent = new Intent(this, typeof(DocumentViewerActivity));
                            intent.PutExtra("document_uri", documentUri.ToString());
                            intent.AddFlags(ActivityFlags.GrantReadUriPermission);
                            StartActivity(intent);
                        });
                    }
                    catch (Exception ex)
                    {
                        Android.Util.Log.Error("MainActivity", ex.ToString());
                        RunOnUiThread(() => Toast.MakeText(this, "Embedded open error: " + ex.Message, ToastLength.Long).Show());
                    }
                    finally
                    {
                        RunOnUiThread(() => { btnCloud.Enabled = true; btnCloud.Text = originalText; });
                    }

                    return;
                }

                if (choice == "Open")
                {
                    Android.Net.Uri openUri = androidUri;
                    // If file:// style, ensure we have a content URI via FileProvider when possible
                    if (androidUri.Scheme == "file")
                    {
                        try
                        {
                            var path = androidUri.Path;
                            if (!string.IsNullOrEmpty(path))
                            {
                                var file = new Java.IO.File(path);
                                openUri = FileProvider.GetUriForFile(this, PackageName + ".fileprovider", file);
                            }
                            else
                            {
                                Android.Util.Log.Warn("MainActivity", "androidUri.Path is null for file:// uri");
                            }
                        }
                        catch (Exception ex)
                        {
                            Android.Util.Log.Warn("MainActivity", "FileProvider fallback: " + ex.Message);
                        }
                    }

                    try
                    {
                        if (IsImageUri(openUri))
                        {
                            RunOnUiThread(() =>
                            {
                                var fi = new Intent(this, typeof(FullscreenImageActivity));
                                fi.PutExtra("image_uri", openUri.ToString());
                                fi.AddFlags(ActivityFlags.GrantReadUriPermission);
                                StartActivity(fi);
                            });
                        }
                        else
                        {
                            RunOnUiThread(() =>
                            {
                                try
                                {
                                    var mime = ContentResolver.GetType(openUri) ?? "*/*";
                                    var playIntent = new Intent(Intent.ActionView);
                                    playIntent.SetDataAndType(openUri, mime);
                                    playIntent.AddFlags(ActivityFlags.GrantReadUriPermission);
                                    StartActivity(playIntent);
                                }
                                catch (Exception ex)
                                {
                                    Android.Util.Log.Warn("MainActivity", ex.ToString());
                                    // Fallback to in-app playback
                                    PlayUri(openUri);
                                }
                            });
                        }
                    }
                    catch (Exception exLocal)
                    {
                        Android.Util.Log.Error("MainActivity", exLocal.ToString());
                        RunOnUiThread(() => Toast.MakeText(this, "Open error: " + exLocal.Message, ToastLength.Long).Show());
                    }
                    finally
                    {
                        RunOnUiThread(() => { btnCloud.Enabled = true; btnCloud.Text = originalText; });
                    }

                    return;
                }

                if (choice == "Download")
                {
                    var cts = new System.Threading.CancellationTokenSource();
                    Android.App.AlertDialog progressDialog = null;
                    ProgressBar progBar = null;
                    TextView progText = null;

                    try
                    {
                        var ll = new LinearLayout(this) { Orientation = Android.Widget.Orientation.Vertical };
                        int pad = (int)(16 * Resources.DisplayMetrics.Density);
                        ll.SetPadding(pad, pad, pad, pad);
                        RunOnUiThread(() =>
                        {
                            progBar = new ProgressBar(this, null, Android.Resource.Attribute.ProgressBarStyleHorizontal) { Indeterminate = false };
                            progBar.Max = 100;
                            progText = new TextView(this) { Text = "0%" };
                            ll.AddView(progBar, new ViewGroup.LayoutParams(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.WrapContent));
                            ll.AddView(progText, new ViewGroup.LayoutParams(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.WrapContent));

                            var pdBuilder = new Android.App.AlertDialog.Builder(this);
                            pdBuilder.SetTitle("Downloading...");
                            pdBuilder.SetView(ll);
                            pdBuilder.SetCancelable(false);
                            pdBuilder.SetNegativeButton("Cancel", (ss, ee) => { cts.Cancel(); });
                            progressDialog = pdBuilder.Create();
                            progressDialog.Show();
                        });

                        var progress = new Progress<int>(p =>
                        {
                            try
                            {
                                if (progBar != null) progBar.Progress = p;
                                if (progText != null) progText.Text = p + "%";
                            }
                            catch (Exception ex) { Android.Util.Log.Warn("MainActivity", "PlayUri fallback failed: " + ex.Message); }
                        });

                        string localPath = null;
                        try
                        {
                            localPath = await DownloadToTempFileWithProgressAsync(new Uri(androidUri.ToString()), providerName, progress, cts.Token);
                        }
                        catch (Exception exDl)
                        {
                            Android.Util.Log.Error("MainActivity", exDl.ToString());
                            RunOnUiThread(() => Toast.MakeText(this, "Download error: " + exDl.Message, ToastLength.Long).Show());
                        }
                        finally
                        {
                            try { RunOnUiThread(() => progressDialog?.Dismiss()); } catch (Exception ex) { Android.Util.Log.Warn("MainActivity", "Dismiss progress dialog failed: " + ex.Message); }
                        }

                        if (!string.IsNullOrEmpty(localPath))
                        {
                            var file = new Java.IO.File(localPath);
                            Android.Net.Uri resultUri = null;
                            try
                            {
                                resultUri = FileProvider.GetUriForFile(this, PackageName + ".fileprovider", file);
                            }
                            catch
                            {
                                resultUri = Android.Net.Uri.FromFile(file);
                            }

                            try
                            {
                                if (IsImageUri(resultUri))
                                {
                                    RunOnUiThread(() =>
                                    {
                                        var fi = new Intent(this, typeof(FullscreenImageActivity));
                                        fi.PutExtra("image_uri", resultUri.ToString());
                                        fi.AddFlags(ActivityFlags.GrantReadUriPermission);
                                        StartActivity(fi);
                                    });
                                }
                                else
                                {
                                    RunOnUiThread(() =>
                                    {
                                        try
                                        {
                                            var mime = ContentResolver.GetType(resultUri) ?? "*/*";
                                            var playIntent = new Intent(Intent.ActionView);
                                            playIntent.SetDataAndType(resultUri, mime);
                                            playIntent.AddFlags(ActivityFlags.GrantReadUriPermission);
                                            StartActivity(playIntent);
                                        }
                                        catch
                                        {
                                            PlayUri(resultUri);
                                        }
                                    });
                                }
                            }
                            catch (Exception exLocal)
                            {
                                Android.Util.Log.Error("MainActivity", exLocal.ToString());
                                RunOnUiThread(() => Toast.MakeText(this, "Open error: " + exLocal.Message, ToastLength.Long).Show());
                            }
                            finally
                            {
                                RunOnUiThread(() => { btnCloud.Enabled = true; btnCloud.Text = originalText; });
                            }
                        }
                    }


                    catch (Exception ex)
                    {
                        Android.Util.Log.Error("MainActivity", ex.ToString());
                        RunOnUiThread(() => Toast.MakeText(this, "Download error: " + ex.Message, ToastLength.Long).Show());
                        RunOnUiThread(() => { btnCloud.Enabled = true; btnCloud.Text = originalText; });
                    }

                    return;
                }
            }
            catch (Exception ex)
            {
                Android.Util.Log.Error("MainActivity", ex.ToString());
                RunOnUiThread(() => Toast.MakeText(this, "Handler error: " + ex.Message, ToastLength.Long).Show());
                RunOnUiThread(() => { btnCloud.Enabled = true; btnCloud.Text = originalText; });
            }
        }

        private void BtnGallery_Click(object? sender, EventArgs e)
        {
            try
            {
                var intent = new Intent(this, typeof(GalleryActivity));
                StartActivity(intent);
            }
            catch (Exception ex)
            {
                Toast.MakeText(this, "Unable to open gallery: " + ex.Message, ToastLength.Short).Show();
            }
        }

        private void BtnPlayPause_Click(object? sender, EventArgs e)
        {
            Android.Util.Log.Debug("MainActivity", "BtnPlayPause_Click invoked; currentUri=" + (currentUri == null ? "(null)" : currentUri.ToString()));
            // If no currentUri (e.g., user picked file in SettingsActivity), try persisted last-picked URI
            if (currentUri == null)
            {
                try
                {
                    Android.Util.Log.Debug("MainActivity", "No in-memory uri; checking persisted prefs for last_picked_uri");
                    ISharedPreferences prefs = GetSharedPreferences(PackageName + "_preferences", FileCreationMode.Private);
                    var uriString = prefs.GetString("last_picked_uri", null);
                    Android.Util.Log.Debug("MainActivity", "Persisted last_picked_uri=" + (string.IsNullOrEmpty(uriString) ? "(null/empty)" : uriString));
                    if (!string.IsNullOrEmpty(uriString))
                    {
                        currentUri = Android.Net.Uri.Parse(uriString!);
                        Android.Util.Log.Debug("MainActivity", "Loaded persisted currentUri=" + currentUri);
                    }
                }
                catch (Exception ex) { Android.Util.Log.Warn("MainActivity", "DownloadToTempFile failed: " + ex.Message); }
            }

            if (currentUri == null)
            {
                Toast.MakeText(this, "No file selected", ToastLength.Short).Show();
                return;
            }

            // If ExoPlayer initialized use it, otherwise VideoView
            try
            {
                if (ExoPlayerService.IsAvailable)
                {
                    // Toggle ExoPlayer playback using local isPlaying state
                    if (isPlaying)
                    {
                        ExoPlayerService.Pause();
                        isPlaying = false;
                        btnPlayPause.Text = "Play";
                        try { VisualizerManager.Hide(); } catch { }
                    }
                    else
                    {
                        ExoPlayerService.Play(currentUri);
                        isPlaying = true;
                        btnPlayPause.Text = "Pause";
                        try
                        {
                            bool started = VisualizerManager.EnsureVisualizerStarted();
                            Android.Util.Log.Debug("MainActivity", "EnsureVisualizerStarted after ExoPlayer.Play returned: " + started);
                        }
                        catch (Exception ex) { Android.Util.Log.Warn("MainActivity", "EnsureVisualizerStarted call failed: " + ex.Message); }
                    }
                }
                else
                {
                    if (videoView.IsPlaying)
                    {
                        videoView.Pause();
                        try { AudioVisualizer.Stop(); } catch (Exception ex) { Android.Util.Log.Warn("MainActivity", "AudioVisualizer.Stop failed: " + ex.Message); }
                        try { VisualizerManager.Hide(); } catch { }
                        btnPlayPause.Text = "Play";
                    }
                    else
                    {
                        videoView.Start();
                        try
                        {
                            bool started = VisualizerManager.EnsureVisualizerStarted();
                            Android.Util.Log.Debug("MainActivity", "EnsureVisualizerStarted after VideoView.Start returned: " + started);
                        }
                        catch (Exception ex) { Android.Util.Log.Warn("MainActivity", "EnsureVisualizerStarted call failed: " + ex.Message); }
                        btnPlayPause.Text = "Pause";
                    }
                }
            }
            catch
            {
                // fallback toggling VideoView
                if (videoView.IsPlaying)
                {
                    videoView.Pause();
                    try { AudioVisualizer.Stop(); } catch (Exception ex) { Android.Util.Log.Warn("MainActivity", "AudioVisualizer.Stop failed: " + ex.Message); }
                    btnPlayPause.Text = "Play";
                }
                else
                {
                    videoView.Start();
                    btnPlayPause.Text = "Pause";
                }
            }
        }

        private void BtnPickFile_Click(object? sender, EventArgs e)
        {
            Android.Util.Log.Debug("MainActivity", "BtnPickFile_Click invoked");
            // Legacy picker
            {
                // Fallback to the legacy picker
                Intent intent = new Intent(Intent.ActionOpenDocument);
                intent.AddCategory(Intent.CategoryOpenable);
                intent.SetType("*/*");
                // Request persistent read permission so we can keep access after the picker closes
                intent.AddFlags(ActivityFlags.GrantReadUriPermission | ActivityFlags.GrantPersistableUriPermission);
                // Allow multiple mime types? We'll keep it simple
                StartActivityForResult(intent, PickFileRequestCode);
            }
        }

        protected override void OnActivityResult(int requestCode, Result resultCode, Intent? data)
        {
            base.OnActivityResult(requestCode, resultCode, data);

            Android.Util.Log.Debug("MainActivity", $"OnActivityResult request={requestCode} result={resultCode} data={(data == null ? "null" : data.Data?.ToString() ?? "has-data-no-uri")}");
            Android.Util.Log.Debug("MainActivity", "OnActivityResult: checking picked uri and clipdata");
            if (requestCode == PickFileRequestCode && resultCode == Result.Ok && data != null)
            {
                // Some pickers return a single Data URI, others set ClipData for multi-select; handle both
                var picked = data.Data;
                if (picked == null && data.ClipData != null && data.ClipData.ItemCount > 0)
                {
                    try { picked = data.ClipData.GetItemAt(0).Uri; } catch { picked = null; }
                }

                currentUri = picked;
                Android.Util.Log.Debug("MainActivity", $"Picked URI: {currentUri}");
                try { Toast.MakeText(this, "Picked: " + (currentUri?.ToString() ?? "(null)"), ToastLength.Short).Show(); } catch (Exception ex) { Android.Util.Log.Warn("MainActivity", "Toast failed: " + ex.Message); }

                if (currentUri != null)
                {
                    // Persist permission: request persistable URI permission directly from the Activity flags
                    try
                    {
                        var grantFlags = data.Flags & (ActivityFlags.GrantReadUriPermission | ActivityFlags.GrantWriteUriPermission);
                        if (grantFlags != 0)
                            ContentResolver.TakePersistableUriPermission(currentUri, grantFlags);
                    }
                    catch (Exception ex) { Android.Util.Log.Warn("MainActivity", "ClipData pick failed: " + ex.Message); }

                    // Save picked URI so other activities (SettingsActivity) and future sessions can use it
                    try
                    {
                        ISharedPreferences prefs = GetSharedPreferences(PackageName + "_preferences", FileCreationMode.Private);
                        prefs.Edit().PutString("last_picked_uri", currentUri.ToString()).Apply();
                    }
                    catch (Exception ex) { Android.Util.Log.Warn("MainActivity", "Could not save last_picked_uri: " + ex.Message); }

                    // Decide how to handle the picked URI based on its mime type
                    if (IsImageUri(currentUri))
                    {
                        ShowImageFromUri(currentUri);
                        tagsView?.SetText("", TextView.BufferType.Normal);
                    }
                    else
                    {
                        PlayUri(currentUri);
                        // Ensure visualizer shown when playback starts
                        try { VisualizerManager.Show(); } catch { }
                        ReadTagsFromUri(currentUri);
                    }
                }
            }
        }

        protected override void OnResume()
        {
            base.OnResume();

            // If activity resumed without an in-memory currentUri, try to load any persisted last-picked URI
            try
            {
                if (currentUri == null)
                {
                    ISharedPreferences prefs = GetSharedPreferences(PackageName + "_preferences", FileCreationMode.Private);
                    var uriString = prefs.GetString("last_picked_uri", null);
                    if (!string.IsNullOrEmpty(uriString))
                    {
                        try { currentUri = Android.Net.Uri.Parse(uriString); } catch (Exception ex) { Android.Util.Log.Warn("MainActivity", "Parse persisted uri failed: " + ex.Message); }
                    }
                }
            }
            catch (Exception ex) { Android.Util.Log.Warn("MainActivity", "OnResume prefs load failed: " + ex.Message); }
        }

        void PlayUri(global::Android.Net.Uri uri)
        {
            try
            {
                // Hide photo view when playing media
                try { photoView.Visibility = ViewStates.Gone; } catch (Exception ex) { Android.Util.Log.Warn("MainActivity", "Hide photoView failed: " + ex.Message); }
                if (ExoPlayerService.IsAvailable)
                {
                    ExoPlayerService.Play(uri);
                    // Attempt to start visualizer for ExoPlayer output mix (session id may be unavailable)
                    try { AudioVisualizer.Start(0); } catch (Exception ex) { Android.Util.Log.Warn("MainActivity", "Start AudioVisualizer for ExoPlayer failed: " + ex.Message); }
                    // mark ExoPlayer as playing
                    isPlaying = true;
                }
                else
                {
                    // Ensure the VideoView is visible when using the platform player
                    try { videoView.Visibility = ViewStates.Visible; } catch (Exception ex) { Android.Util.Log.Warn("MainActivity", "Show videoView failed: " + ex.Message); }
                    // Prepare video view and hook prepared listener to start audio visualizer
                    try
                    {
                        // Request a prepared listener so we can obtain the MediaPlayer audio session id (no-op touch)
                        try { videoView.SetOnPreparedListener(new MediaPreparedListener()); } catch (Exception ex) { Android.Util.Log.Warn("MainActivity", "SetOnPreparedListener failed: " + ex.Message); }
                        videoView.SetVideoURI(uri);
                        videoView.RequestFocus();
                        videoView.Start();
                    }
                    catch { videoView.SetVideoURI(uri); videoView.Start(); }
                }

                btnPlayPause.Text = "Pause";

                // Force landscape while playing
                if (RequestedOrientation != Android.Content.PM.ScreenOrientation.Landscape)
                {
                    RequestedOrientation = Android.Content.PM.ScreenOrientation.Landscape;
                }
            }
            catch (Exception ex)
            {
                Toast.MakeText(this, "Unable to play file: " + ex.Message, ToastLength.Long).Show();
            }
        }

        bool IsImageUri(global::Android.Net.Uri? uri)
        {
            if (uri == null) return false;
            try
            {
                var type = ContentResolver.GetType(uri);
                if (!string.IsNullOrEmpty(type) && type.StartsWith("image/"))
                    return true;

                // Fallback: check file extension from path
                var path = uri.Path;
                if (!string.IsNullOrEmpty(path))
                {
                    var ext = System.IO.Path.GetExtension(path).ToLowerInvariant();
                    return ext == ".jpg" || ext == ".jpeg" || ext == ".png" || ext == ".gif" || ext == ".bmp" || ext == ".webp";
                }
            }
            catch (Exception ex) { Android.Util.Log.Warn("MainActivity", "IsImageUri failed: " + ex.Message); }
            return false;
        }

        // Listener to start audio visualizer when MediaPlayer is prepared
        private class MediaPreparedListener : Java.Lang.Object, Android.Media.MediaPlayer.IOnPreparedListener
        {
            public void OnPrepared(Android.Media.MediaPlayer? mp)
            {
                try
                {
                    if (mp == null) return;
                    int sessionId = mp.AudioSessionId;
                    // Persist the audio session id so other activities (visualizer UI) can pre-populate it
                    try
                    {
                        var ctx = Android.App.Application.Context;
                        var prefs = ctx.GetSharedPreferences("visualizer_prefs", FileCreationMode.Private);
                        prefs.Edit().PutString("visualizer_session_id", sessionId.ToString()).Apply();
                    }
                    catch (Exception exPrefs) { Android.Util.Log.Warn("MainActivity", "Save session id failed: " + exPrefs.Message); }

                    // Broadcast session id so other activities (visualizer UI) can react immediately
                    try
                    {
                        var intent = new Intent("com.companyname.AUDIO_SESSION_UPDATED");
                        intent.PutExtra("session_id", sessionId);
                        Android.App.Application.Context.SendBroadcast(intent);
                    }
                    catch (Exception exBroadcast) { Android.Util.Log.Warn("MainActivity", "Broadcast session id failed: " + exBroadcast.Message); }

                    AudioVisualizer.Start(sessionId);
                    try { VisualizerManager.Show(sessionId); } catch { }
                }
                catch (Exception ex) { Android.Util.Log.Warn("MainActivity", "MediaPreparedListener.OnPrepared failed: " + ex.Message); }
            }
        }

        void ShowImageFromUri(global::Android.Net.Uri uri)
        {
            try
            {
                // Release any player
                try { ExoPlayerService.Pause(); ExoPlayerService.Release(); } catch (Exception ex) { Android.Util.Log.Warn("MainActivity", "ExoPlayer pause/release failed: " + ex.Message); }
                try { AudioVisualizer.Stop(); } catch (Exception ex) { Android.Util.Log.Warn("MainActivity", "AudioVisualizer.Stop failed: " + ex.Message); }
                try { VisualizerManager.Hide(); } catch { }
                try { videoView.Pause(); } catch (Exception ex) { Android.Util.Log.Warn("MainActivity", "videoView.Pause failed: " + ex.Message); }

                // Decode bitmap with downsampling to avoid OOM on large images
                using var stream = ContentResolver.OpenInputStream(uri);
                if (stream == null)
                {
                    Toast.MakeText(this, "Unable to open image", ToastLength.Short).Show();
                    return;
                }

                // Read into memory-safe bitmap
                var options = new Android.Graphics.BitmapFactory.Options { InJustDecodeBounds = true };
                stream.Position = 0;
                Android.Graphics.BitmapFactory.DecodeStream(stream, null, options);

                int reqWidth = Resources.DisplayMetrics.WidthPixels;
                int reqHeight = Resources.DisplayMetrics.HeightPixels;

                int inSampleSize = 1;
                while ((options.OutWidth / inSampleSize) > reqWidth * 2 || (options.OutHeight / inSampleSize) > reqHeight * 2)
                {
                    inSampleSize *= 2;
                }

                // Re-open stream for actual decode
                stream.Close();
                using var stream2 = ContentResolver.OpenInputStream(uri);
                var decodeOptions = new Android.Graphics.BitmapFactory.Options { InSampleSize = inSampleSize };
                var bmp = Android.Graphics.BitmapFactory.DecodeStream(stream2, null, decodeOptions);
                if (bmp == null)
                {
                    Toast.MakeText(this, "Unable to decode image", ToastLength.Short).Show();
                    return;
                }

                // Show the image
                photoView.SetImageBitmap(bmp);
                photoView.Visibility = ViewStates.Visible;
                videoView.Visibility = ViewStates.Gone;

                // Wire tap to open fullscreen viewer. Replace previous handler if any.
                try
                {
                    if (photoClickHandler != null)
                        photoView.Click -= photoClickHandler;
                }
                catch (Exception ex) { Android.Util.Log.Warn("MainActivity", "Playback stop fallback failed: " + ex.Message); }

                photoClickHandler = (s, e) =>
                {
                    try
                    {
                    var intent = new Intent(this, typeof(FullscreenImageActivity));
                    intent.PutExtra("image_uri", uri.ToString());
                    // Grant temporary read permission for content URIs passed between activities
                    intent.AddFlags(ActivityFlags.GrantReadUriPermission);
                    StartActivity(intent);
                    }
                    catch (Exception ex)
                    {
                        Toast.MakeText(this, "Unable to open fullscreen: " + ex.Message, ToastLength.Short).Show();
                    }
                };
                photoView.Click += photoClickHandler;

                // Force portrait for images
                if (RequestedOrientation != Android.Content.PM.ScreenOrientation.Portrait)
                    RequestedOrientation = Android.Content.PM.ScreenOrientation.Portrait;
            }
            catch (Exception ex)
            {
                Toast.MakeText(this, "Image error: " + ex.Message, ToastLength.Long).Show();
            }
        }

        void ReadTagsFromUri(Android.Net.Uri uri)
        {
            try
            {
                // Open input stream from content resolver and copy to temp file for TagLib
                using var stream = ContentResolver.OpenInputStream(uri);
                if (stream == null)
                {
                    tagsView.Text = "Cannot read tags";
                    return;
                }

                string temp = System.IO.Path.Combine(CacheDir.AbsolutePath, "tmp_media");
                using (var fs = System.IO.File.Create(temp))
                {
                    stream.CopyTo(fs);
                }

                var file = TagLib.File.Create(temp);
                var title = file.Tag.Title ?? "";
                var artists = file.Tag.JoinedPerformers ?? "";
                var album = file.Tag.Album ?? "";

                // Build a SpannableStringBuilder to make labels bold (Title:, Artist:, Album:)
                var sb = new SpannableStringBuilder();
                void AppendLabelValue(string label, string value)
                {
                    int start = sb.Length();
                    sb.Append(label);
                    int end = start + label.Length;
                    // Apply bold style to the label only
                    sb.SetSpan(new StyleSpan(TypefaceStyle.Bold), start, end, SpanTypes.ExclusiveExclusive);
                    // Apply color to the label using color resource (colorPrimary)
                    int labelColor = ContextCompat.GetColor(this, Resource.Color.colorPrimary);
                    // Some Xamarin bindings expose only the Parcel-based constructor for spans.
                    // Create a Parcel, write the color, and construct the span from it.
                    var _parcel = Parcel.Obtain();
                    _parcel.WriteInt(labelColor);
                    _parcel.SetDataPosition(0);
                    var colorSpan = new ForegroundColorSpan(_parcel);
                    _parcel.Recycle();
                    sb.SetSpan(colorSpan, start, end, SpanTypes.ExclusiveExclusive);
                    sb.Append(" ");
                    sb.Append(value ?? "");
                    sb.Append("\n");
                }

                AppendLabelValue("Title:", title);
                AppendLabelValue("Artist:", artists);
                AppendLabelValue("Album:", album);

                // Remove trailing newline if present
                if (sb.Length() > 0 && sb.CharAt(sb.Length() - 1) == '\n')
                    sb.Delete(sb.Length() - 1, sb.Length());

                tagsView?.SetText(sb, TextView.BufferType.Spannable);
            }
            catch (Exception ex)
            {
                tagsView?.SetText("Tag read error: " + ex.Message, TextView.BufferType.Normal);
            }
        }

        protected override void OnPause()
        {
            base.OnPause();
            try { ExoPlayerService.Pause(); } catch (Exception ex) { Android.Util.Log.Warn("MainActivity", "ExoPlayer.Pause failed in OnPause: " + ex.Message); }
            if (videoView.IsPlaying)
            {
                videoView.Pause();
                try { AudioVisualizer.Stop(); } catch (Exception ex) { Android.Util.Log.Warn("MainActivity", "AudioVisualizer.Stop failed in OnPause: " + ex.Message); }
                try { VisualizerManager.Hide(); } catch { }
            }
        }

        protected override void OnDestroy()
        {
            base.OnDestroy();
            try { ExoPlayerService.Release(); } catch (Exception ex) { Android.Util.Log.Warn("MainActivity", "ExoPlayer.Release failed in OnDestroy: " + ex.Message); }
            try { AudioVisualizer.Stop(); } catch (Exception ex) { Android.Util.Log.Warn("MainActivity", "AudioVisualizer.Stop failed in OnDestroy: " + ex.Message); }
            try { VisualizerManager.Hide(); } catch { }
            // Reset orientation when leaving
            RequestedOrientation = Android.Content.PM.ScreenOrientation.Unspecified;
        }

        public override void OnWindowFocusChanged(bool hasFocus)
        {
            base.OnWindowFocusChanged(hasFocus);
            if (hasFocus)
            {
                try
                {
                    Window.DecorView.SystemUiFlags =
                        SystemUiFlags.HideNavigation | SystemUiFlags.Fullscreen | SystemUiFlags.ImmersiveSticky;
                }
                catch (Exception ex) { Android.Util.Log.Warn("MainActivity", "Unknown error: " + ex.Message); }
            }
        }

        // Diagnostic helper: log stored cloud preference tokens at startup
        private void LogCloudPreferences()
        {
            try
            {
                ISharedPreferences prefs = GetSharedPreferences(PackageName + "_preferences", FileCreationMode.Private);
                var all = prefs.All;
                if (all == null || all.Count == 0)
                {
                    Android.Util.Log.Debug("MainActivity", "No cloud preferences found.");
                    return;
                }

                foreach (var entry in all)
                {
                    try
                    {
                        var key = entry.Key;
                        var value = entry.Value?.ToString() ?? "<null>";
                        // Only log non-sensitive keys in production; this is diagnostic only
                        Android.Util.Log.Debug("MainActivity", $"Pref {key} = {value}");
                    }
                    catch (Exception exInner)
                    {
                        Android.Util.Log.Error("MainActivity", "Error reading pref entry: " + exInner);
                    }
                }
            }
            catch (Exception ex)
            {
                Android.Util.Log.Error("MainActivity", "LogCloudPreferences error: " + ex);
            }
        }

        // Download helper moved to class level to avoid nested member syntax errors
        private async Task<string> DownloadToTempFileWithProgressAsync(System.Uri uri, string providerName, IProgress<int> progress, System.Threading.CancellationToken cancellationToken)
        {
            using var client = new System.Net.Http.HttpClient();
            using var resp = await client.GetAsync(uri, System.Net.Http.HttpCompletionOption.ResponseHeadersRead, cancellationToken);
            resp.EnsureSuccessStatusCode();

            var total = resp.Content.Headers.ContentLength ?? -1L;
            var tempPath = System.IO.Path.Combine(CacheDir.AbsolutePath, providerName.ToLowerInvariant() + "_" + Guid.NewGuid().ToString());
            using (var fs = System.IO.File.Create(tempPath))
            {
                using var stream = await resp.Content.ReadAsStreamAsync(cancellationToken);
                var buffer = new byte[81920];
                long read = 0;
                int len;
                while ((len = await stream.ReadAsync(buffer, 0, buffer.Length, cancellationToken)) > 0)
                {
                    await fs.WriteAsync(buffer, 0, len, cancellationToken);
                    read += len;
                    if (total > 0)
                    {
                        int percent = (int)((read * 100L) / total);
                        progress?.Report(percent);
                    }
                }
            }
            return tempPath;
        }
    }
}
