using Android.App;
using Android.OS;
using Android.Util;
using Android.Views;
using Android.Widget;
using Android.Content;
using Android.Net;
using Com.Google.Android.Exoplayer2.UI;
using Android_Multimedia.Platforms.Android;
using Android_Multimedia.Platforms.Android; // ensure ExoPlayerManager type is available via namespace
using System;
using System.Linq;
using System.Threading;
using Android_Multimedia; // <--- add this if VisualizerView is declared in Android_Multimedia

namespace Android_Multimedia.Demo
{
    [Activity(Label = "VisualizerDemoActivity")]
    public partial class VisualizerDemoActivity : Activity
    {
        Android.Views.View vis = null!;
        PlayerView? _playerView;
        ExoPlayerManager? _exoManager;
        Timer? updateTimer;
        Timer? toggleTimer;
        readonly Random rnd = new Random();
        const int PickAudioRequestCode = 1001;
        const string SessionUpdateAction = "com.companyname.AUDIO_SESSION_UPDATED";
        BroadcastReceiver? _sessionReceiver;
        CheckBox? _nativeCheckbox;

        // Called by SessionReceiver when a session id is received
        public void OnSessionIdReceived(int sid)
        {
            try
            {
                var prefs = GetSharedPreferences("visualizer_prefs", FileCreationMode.Private);
                prefs.Edit().PutString("visualizer_session_id", sid.ToString()).PutBoolean("visualizer_native", true).Apply();
                if (_nativeCheckbox != null) RunOnUiThread(() => _nativeCheckbox.Checked = true);
                try { AudioVisualizer.Attach(vis); AudioVisualizer.Start(sid); Toast.MakeText(this, $"Native capture started (session {sid})", ToastLength.Short).Show(); } catch (Exception ex) { Android.Util.Log.Warn("VisualizerDemo", "OnSessionIdReceived start failed: " + ex.Message); }
            }
            catch (Exception ex) { Android.Util.Log.Warn("VisualizerDemo", "OnSessionIdReceived failed: " + ex.Message); }
        }

        protected override void OnCreate(Bundle? savedInstanceState)
        {
            base.OnCreate(savedInstanceState);

            var layout = new LinearLayout(this) { Orientation = Orientation.Vertical };
            SetContentView(layout);

            // Create a checkbox to enable native audio capture (when available)
            _nativeCheckbox = new CheckBox(this) { Text = "Use native audio capture" };
            layout.AddView(_nativeCheckbox);

            // Create a selector (Spinner) to choose visualizer type
            var spinner = new Spinner(this);
            var types = new[] { VisualizerType.RoundedBar.ToString(), VisualizerType.LinearBar.ToString(), VisualizerType.Circular.ToString() };
            var adapter = new ArrayAdapter<string>(this, Android.Resource.Layout.SimpleSpinnerItem, types);
            adapter.SetDropDownViewResource(Android.Resource.Layout.SimpleSpinnerDropDownItem);
            spinner.Adapter = adapter;

            // Read persisted selection (SharedPreferences)
            var prefs = GetSharedPreferences("visualizer_prefs", FileCreationMode.Private);
            int savedMode = (int)VisualizerType.RoundedBar;
            try { savedMode = prefs.GetInt("visualizer_mode", (int)VisualizerType.RoundedBar); } catch { }
            var initialType = (VisualizerType)Math.Max(0, Math.Min(2, savedMode));

            // Create initial VisualizerView (wrapped via factory) and add to layout
            int heightDp = 160;
            vis = VisualizerFactory.CreateVisualizerView(this, initialType);
            vis.LayoutParameters = new LinearLayout.LayoutParams(
                ViewGroup.LayoutParams.MatchParent,
                (int)TypedValue.ApplyDimension(ComplexUnitType.Dip, heightDp, Resources.DisplayMetrics));
            // add spinner then visualizer so control order is: checkbox, selector, visualizer
            layout.AddView(spinner);
            layout.AddView(vis);

            // Attach visualizer to AudioVisualizer for possible native capture
            try { AudioVisualizer.Attach(vis); } catch { }

            // Restore persisted audio session id if available and auto-start native capture when a session id was detected
            string savedSession = "0";
            try { savedSession = prefs.GetString("visualizer_session_id", "0") ?? "0"; } catch { }
            bool savedNative = false;
            try { savedNative = prefs.GetBoolean("visualizer_native", false); } catch { }

            // If we have a detected session id (from MediaPlayer) auto-enable native capture
            if (int.TryParse(savedSession, out int detectedSid) && detectedSid > 0)
            {
                if (_nativeCheckbox != null) _nativeCheckbox.Checked = true;
                try { prefs.Edit().PutBoolean("visualizer_native", true).Apply(); } catch { }
                try { AudioVisualizer.Start(detectedSid); } catch (Exception ex) { Android.Util.Log.Warn("VisualizerDemo", "Auto-start native visualizer failed: " + ex.Message); }
            }
            else if (savedNative)
            {
                // no detected session id but user had native mode enabled previously; restore checkbox and try with saved session (may be 0)
                if (_nativeCheckbox != null) _nativeCheckbox.Checked = true;
                try
                {
                    if (int.TryParse(savedSession, out int sid)) AudioVisualizer.Start(sid);
                    else AudioVisualizer.Start(0);
                }
                catch (Exception ex) { Android.Util.Log.Warn("VisualizerDemo", "Start native visualizer failed: " + ex.Message); }
            }

            // UI to input audio session id manually
            var sessionLabel = new TextView(this) { Text = "Audio session id:" };
            var sessionInput = new EditText(this) { Hint = "0 (try 0 for output mix)" };
            sessionInput.InputType = Android.Text.InputTypes.ClassNumber;
            try { sessionInput.Text = savedSession; } catch { }
            var applyBtn = new Button(this) { Text = "Apply Session ID" };
            try
            {
                // Apply glass button drawable and preserve text casing
                applyBtn.SetBackgroundResource(Resource.Drawable.glass_button);
                applyBtn.SetAllCaps(false);
            }
            catch { }
            layout.AddView(sessionLabel);
            layout.AddView(sessionInput);
            layout.AddView(applyBtn);

            // Add a PlayerView and ExoPlayer manager to play picked files (supports FLAC/progressive)
            _playerView = new PlayerView(this);
            _playerView.LayoutParameters = new LinearLayout.LayoutParams(
                ViewGroup.LayoutParams.MatchParent,
                (int)TypedValue.ApplyDimension(ComplexUnitType.Dip, 200, Resources.DisplayMetrics));
            try { layout.AddView(_playerView); } catch { }
            _exoManager = new ExoPlayerManager(this, _playerView);
            // Subscribe to audio session events so visualizer can attach when available
            try
            {
                // Ensure applyBtn is enabled and visible
                applyBtn.Enabled = true;
                applyBtn.Clickable = true;
                applyBtn.BringToFront();
                Android.Util.Log.Info("VisualizerDemo", "applyBtn created and enabled");

                // In the click handler, add a log line so you can confirm the handler is reached
                applyBtn.Click += (s, e) =>
                {
                    Android.Util.Log.Info("VisualizerDemo", "applyBtn clicked");
                    try
                    {
                        var txt = sessionInput.Text ?? "0";
                        if (!int.TryParse(txt, out int sid)) sid = 0;
                        try { prefs.Edit().PutString("visualizer_session_id", txt).Apply(); } catch { }
                        try { AudioVisualizer.Attach(vis); AudioVisualizer.Start(sid); Toast.MakeText(this, $"Requested session id: {sid}", ToastLength.Short).Show(); } catch (Exception ex) { Android.Util.Log.Warn("VisualizerDemo", "Apply session failed: " + ex.Message); Toast.MakeText(this, "Start native failed", ToastLength.Short).Show(); }
                    }
                    catch (Exception ex) { Android.Util.Log.Warn("VisualizerDemo", "Apply button error: " + ex.Message); }
                };

                // Subscribe to the ExoPlayerManager event when available
                if (_exoManager != null)
                {
                    _exoManager.AudioSessionIdAvailable += sid =>
                    {
                        try
                        {
                            RunOnUiThread(() =>
                            {
                                if (sid > 0 && _nativeCheckbox != null && _nativeCheckbox.Checked)
                                {
                                    try { AudioVisualizer.Attach(vis); AudioVisualizer.Start(sid); Toast.MakeText(this, $"Native capture started (session {sid})", ToastLength.Short).Show(); } catch (Exception ex) { Android.Util.Log.Warn("VisualizerDemo", "Attach on audio session available failed: " + ex.Message); }
                                }
                            });
                        }
                        catch { }
                    };
                }
            }
            catch { }

            var pickBtn = new Button(this) { Text = "Pick & Play File" };
            try { pickBtn.SetBackgroundResource(Resource.Drawable.glass_button); pickBtn.SetAllCaps(false); } catch { }
            layout.AddView(pickBtn);
            pickBtn.Click += (s, e) =>
            {
                try
                {
                    var intent = new Intent(Intent.ActionGetContent);
                    intent.SetType("*/*");
                    intent.AddCategory(Intent.CategoryOpenable);
                    StartActivityForResult(Intent.CreateChooser(intent, "Select audio or media"), PickAudioRequestCode);
                }
                catch (Exception ex) { Android.Util.Log.Warn("VisualizerDemo", "Pick file failed: " + ex.Message); }
            };

            applyBtn.Click += (s, e) =>
            {
                try
                {
                    var txt = sessionInput.Text ?? "0";
                    if (!int.TryParse(txt, out int sid)) sid = 0;
                    try { prefs.Edit().PutString("visualizer_session_id", txt).Apply(); } catch { }
                    // attach current visualizer and start native capture with given session id
                    try { AudioVisualizer.Attach(vis); AudioVisualizer.Start(sid); Toast.MakeText(this, $"Requested session id: {sid}", ToastLength.Short).Show(); } catch (Exception ex) { Android.Util.Log.Warn("VisualizerDemo", "Apply session failed: " + ex.Message); Toast.MakeText(this, "Start native failed", ToastLength.Short).Show(); }
                }
                catch (Exception ex) { Android.Util.Log.Warn("VisualizerDemo", "Apply button error: " + ex.Message); }
            };

            // If the created view supports VisualizerView APIs, configure it
            if (vis is VisualizerView vv)
            {
                vv.DisplayMode = VisualizerView.VisualizerDisplayMode.Bars;
                vv.UseFakeInput = false; // we'll push synthetic frames from timer
                vv.Start();
            }

            // Spinner selection: replace visualizer view
            // Attach handler after initial view is created to avoid handling the programmatic initial selection
            spinner.ItemSelected += (s, e) =>
            {
                try
                {
                    var sel = (VisualizerType)e.Position;
                    // persist selection
                    try { prefs.Edit().PutInt("visualizer_mode", (int)sel).Apply(); } catch { }
                    // Remove old view
                    try { layout.RemoveView(vis); } catch { }
                    // Stop previous if applicable
                    if (vis is VisualizerView oldV) try { oldV.Stop(); } catch { }

                    // Create new and attach
                    var newView = VisualizerFactory.CreateVisualizerView(this, sel);
                    newView.LayoutParameters = new LinearLayout.LayoutParams(
                        ViewGroup.LayoutParams.MatchParent,
                        (int)TypedValue.ApplyDimension(ComplexUnitType.Dip, heightDp, Resources.DisplayMetrics));
                    layout.AddView(newView);
                    vis = newView;
                    // Attach to AudioVisualizer and start native capture if requested
                    try { AudioVisualizer.Attach(vis); } catch { }
                    if (_nativeCheckbox != null && _nativeCheckbox.Checked)
                    {
                        try
                        {
                            // read persisted session id, fallback to 0
                            var ssv = prefs.GetString("visualizer_session_id", "0") ?? "0";
                            if (int.TryParse(ssv, out int sid)) AudioVisualizer.Start(sid);
                            else AudioVisualizer.Start(0);
                        }
                        catch (Exception ex) { Android.Util.Log.Warn("VisualizerDemo", "Start native visualizer failed: " + ex.Message); }
                    }
                    if (vis is VisualizerView newV)
                    {
                        newV.UseFakeInput = false;
                        newV.Start();
                    }
                }
                catch (Exception ex) { Android.Util.Log.Warn("VisualizerDemo", "Spinner selection failed: " + ex.Message); }
            };

            // Toggle native audio capture
            _nativeCheckbox.CheckedChange += (s, e) =>
            {
                try
                {
                    prefs.Edit().PutBoolean("visualizer_native", e.IsChecked).Apply();
                }
                catch { }
                if (_nativeCheckbox != null && _nativeCheckbox.Checked)
                {
                    try { AudioVisualizer.Attach(vis); AudioVisualizer.Start(0); } catch (Exception ex) { Android.Util.Log.Warn("VisualizerDemo", "Enable native failed: " + ex.Message); }
                }
                else
                {
                    try { AudioVisualizer.Stop(); } catch (Exception ex) { Android.Util.Log.Warn("VisualizerDemo", "Disable native failed: " + ex.Message); }
                }
            };

            // Register broadcast receiver for immediate session ID updates
            try
            {
                _sessionReceiver = new SessionReceiver(this);
                RegisterReceiver(_sessionReceiver, new IntentFilter(SessionUpdateAction));
            }
            catch { }

            // Update loop: push synthetic band levels (runs on background thread)
            int bands = VisualizerView.DefaultBands;
            updateTimer = new System.Threading.Timer(_ =>
            {
                var levels = Enumerable.Range(0, bands).Select(i => (float)rnd.NextDouble()).ToArray();
                try { vis.Post(() => { (vis as IVisualizer)?.UpdateLevels(levels); }); } catch { }
            }, null, 0, 50); // every 50 ms

            // Toggle display mode every 5 seconds to demonstrate both modes
            toggleTimer = new System.Threading.Timer(_ =>
            {
                RunOnUiThread(() =>
                {
                    if (vis is VisualizerView vvv)
                    {
                        if (vvv.DisplayMode == VisualizerView.VisualizerDisplayMode.Bars)
                        {
                            vvv.DisplayMode = VisualizerView.VisualizerDisplayMode.LevelMeter;
                            vvv.MeterOrientation = VisualizerView.LevelMeterOrientation.Horizontal;
                            vvv.UseLedMode = true;
                            vvv.LedCount = 24;
                            vvv.UseLedZones = true;
                        }
                        else
                        {
                            vvv.DisplayMode = VisualizerView.VisualizerDisplayMode.Bars;
                        }
                    }
                });
            }, null, 5000, 5000);
        }

        protected override void OnDestroy()
        {
            base.OnDestroy();
            updateTimer?.Dispose();
            toggleTimer?.Dispose();
            if (vis is VisualizerView v) v.Stop();
            try { _exoManager?.Release(); } catch { }
            try { if (_sessionReceiver != null) UnregisterReceiver(_sessionReceiver); } catch { }
        }
    }

    // Receive picked file result and forward to ExoPlayerManager
    public partial class VisualizerDemoActivity
    {
        protected override void OnActivityResult(int requestCode, Result resultCode, Intent? data)
        {
            base.OnActivityResult(requestCode, resultCode, data);
            try
            {
                if (requestCode == PickAudioRequestCode && resultCode == Result.Ok && data?.Data != null)
                {
                    Android.Net.Uri uri = data.Data;
                    try
                    {
                        _exoManager?.Play(uri);
                        Toast.MakeText(this, $"Playing: {uri}", ToastLength.Short).Show();
                        // attempt to attach visualizer to player's audio session id
                        var sid = _exoManager?.GetAudioSessionId() ?? 0;
                        if (sid > 0 && _nativeCheckbox != null && _nativeCheckbox.Checked)
                        {
                            try { AudioVisualizer.Attach(vis); AudioVisualizer.Start(sid); Toast.MakeText(this, $"Native capture started (session {sid})", ToastLength.Short).Show(); } catch { }
                        }
                    }
                    catch (Exception ex) { Android.Util.Log.Warn("VisualizerDemo", "Play picked file failed: " + ex.Message); }
                }
            }
            catch (Exception ex) { Android.Util.Log.Warn("VisualizerDemo", "OnActivityResult failed: " + ex.Message); }
        }
    }

    // Receiver to handle immediate audio session id broadcasts
    class SessionReceiver : BroadcastReceiver
    {
        readonly VisualizerDemoActivity _owner;
        public SessionReceiver(VisualizerDemoActivity owner) { _owner = owner; }
        public override void OnReceive(Context? context, Intent? intent)
        {
            if (intent == null) return;
            try
            {
                int sid = intent.GetIntExtra("session_id", -1);
                if (sid >= 0)
                {
                    try { _owner.OnSessionIdReceived(sid); } catch (Exception ex) { Android.Util.Log.Warn("VisualizerDemo", "SessionReceiver start failed: " + ex.Message); }
                }
            }
            catch (Exception ex) { Android.Util.Log.Warn("VisualizerDemo", "SessionReceiver OnReceive failed: " + ex.Message); }
        }
    }

    // The real VisualizerView from the Android_Multimedia namespace is used.
    // If you need a lightweight stub for testing without the real implementation,
    // add it in a separate file or conditionally compile it to avoid name shadowing.
}
