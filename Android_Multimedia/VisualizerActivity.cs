using System;
using System.Threading;
using System.Threading.Tasks;
using Android.App;
using Android.Content;
using Android.OS;
using Android.Views;
using Android.Widget;


namespace Android_Multimedia
{
    [Activity(Label = "Visualizer", Theme = "@style/Theme.AppCompat.Light.NoActionBar")]
    public class VisualizerActivity : Activity
    {
        VisualizerView _visualizer;
        VisualizerAudioController? _audioController;
        Android.Media.MediaPlayer? _mediaPlayer;
        CancellationTokenSource? _cts;

        protected override void OnCreate(Bundle? savedInstanceState)
        {
            base.OnCreate(savedInstanceState);
            // Allow the activity to follow the device's physical orientation (phone rotation)
            // Sensor lets the system choose orientation based on device sensors so the view
            // will rotate with the phone. This is safer than fixing orientation in the Manifest.
            RequestedOrientation = Android.Content.PM.ScreenOrientation.Sensor;

            _visualizer = new VisualizerView(this)
            {
                // optional instance settings
                UseFakeInput = true,
                LayoutParameters = new ViewGroup.LayoutParams(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.MatchParent)
            };

            SetContentView(_visualizer);
            // Ensure activity has an options menu for selecting visualizer types
            // (will call OnCreateOptionsMenu / OnOptionsItemSelected)
            this.InvalidateOptionsMenu();
        }

        public override bool OnCreateOptionsMenu(IMenu menu)
        {
            base.OnCreateOptionsMenu(menu);
            menu.Clear();

            // Try to inflate XML menu resource if available at runtime; Resource.Menu may not be generated
            int menuRes = Resources.GetIdentifier("visualizer_menu", "menu", PackageName);
            const int FB_BARS = 10001, FB_LEVELV = 10002, FB_LEVELH = 10003, FB_TOGGLE_LED = 10004, FB_TOGGLE_FAKE = 10005;
            if (menuRes != 0)
            {
                MenuInflater.Inflate(menuRes, menu);
                // Update dynamic titles for toggle items (use resource ids if present)
                int ledId = Resources.GetIdentifier("menu_toggle_led", "id", PackageName);
                int fakeId = Resources.GetIdentifier("menu_toggle_fakeinput", "id", PackageName);
                var ledItem = (ledId != 0) ? menu.FindItem(ledId) : null;
                if (ledItem != null) ledItem.SetTitle(_visualizer.UseLedMode ? "Disable LED" : "Enable LED");
                var fakeItem = (fakeId != 0) ? menu.FindItem(fakeId) : null;
                if (fakeItem != null) fakeItem.SetTitle(_visualizer.UseFakeInput ? "Stop Fake Input" : "Start Fake Input");
            }
            else
            {
                // fallback: create menu programmatically with stable ids
                menu.Add(Menu.None, FB_BARS, Menu.None, "Bars");
                menu.Add(Menu.None, FB_LEVELV, Menu.None, "Level Meter (Vertical)");
                menu.Add(Menu.None, FB_LEVELH, Menu.None, "Level Meter (Horizontal)");
                menu.Add(Menu.None, FB_TOGGLE_LED, Menu.None, _visualizer.UseLedMode ? "Disable LED" : "Enable LED");
                menu.Add(Menu.None, FB_TOGGLE_FAKE, Menu.None, _visualizer.UseFakeInput ? "Stop Fake Input" : "Start Fake Input");
            }

            return true;
        }

        public override bool OnOptionsItemSelected(IMenuItem item)
        {
            // Resolve resource ids if the XML menu exists; otherwise fall back to hardcoded ids used above
            int idBars = Resources.GetIdentifier("menu_bars", "id", PackageName);
            int idLevelV = Resources.GetIdentifier("menu_levelmeter_vertical", "id", PackageName);
            int idLevelH = Resources.GetIdentifier("menu_levelmeter_horizontal", "id", PackageName);
            int idToggleLed = Resources.GetIdentifier("menu_toggle_led", "id", PackageName);
            int idToggleFake = Resources.GetIdentifier("menu_toggle_fakeinput", "id", PackageName);

            const int FB_BARS = 10001, FB_LEVELV = 10002, FB_LEVELH = 10003, FB_TOGGLE_LED = 10004, FB_TOGGLE_FAKE = 10005;
            if (idBars == 0) idBars = FB_BARS;
            if (idLevelV == 0) idLevelV = FB_LEVELV;
            if (idLevelH == 0) idLevelH = FB_LEVELH;
            if (idToggleLed == 0) idToggleLed = FB_TOGGLE_LED;
            if (idToggleFake == 0) idToggleFake = FB_TOGGLE_FAKE;

            int itemId = item.ItemId;
            if (itemId == idBars)
            {
                _visualizer.DisplayMode = VisualizerView.VisualizerDisplayMode.Bars;
                _visualizer.MeterOrientation = VisualizerView.LevelMeterOrientation.Vertical;
                _visualizer.Invalidate();
                Toast.MakeText(this, "Visualizer: Bars", ToastLength.Short).Show();
                return true;
            }
            if (itemId == idLevelV)
            {
                _visualizer.DisplayMode = VisualizerView.VisualizerDisplayMode.LevelMeter;
                _visualizer.MeterOrientation = VisualizerView.LevelMeterOrientation.Vertical;
                _visualizer.Invalidate();
                Toast.MakeText(this, "Visualizer: Level Meter (Vertical)", ToastLength.Short).Show();
                return true;
            }
            if (itemId == idLevelH)
            {
                _visualizer.DisplayMode = VisualizerView.VisualizerDisplayMode.LevelMeter;
                _visualizer.MeterOrientation = VisualizerView.LevelMeterOrientation.Horizontal;
                _visualizer.Invalidate();
                Toast.MakeText(this, "Visualizer: Level Meter (Horizontal)", ToastLength.Short).Show();
                return true;
            }
            if (itemId == idToggleLed)
            {
                _visualizer.UseLedMode = !_visualizer.UseLedMode;
                Toast.MakeText(this, _visualizer.UseLedMode ? "LED Mode Enabled" : "LED Mode Disabled", ToastLength.Short).Show();
                InvalidateOptionsMenu();
                return true;
            }
            if (itemId == idToggleFake)
            {
                _visualizer.UseFakeInput = !_visualizer.UseFakeInput;
                if (_visualizer.UseFakeInput) _visualizer.Start(); else _visualizer.Stop();
                Toast.MakeText(this, _visualizer.UseFakeInput ? "Fake Input Started" : "Fake Input Stopped", ToastLength.Short).Show();
                InvalidateOptionsMenu();
                return true;
            }

            return base.OnOptionsItemSelected(item);
        }

        public override void OnConfigurationChanged(Android.Content.Res.Configuration newConfig)
        {
            base.OnConfigurationChanged(newConfig);
            // Ensure the view fills the new display area after orientation change
            if (_visualizer != null)
            {
                _visualizer.LayoutParameters = new ViewGroup.LayoutParams(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.MatchParent);
                _visualizer.RequestLayout();
            }
        }

        protected override void OnResume()
        {
            base.OnResume();

            // For now, always use the view's built-in fake input producer.
            // If you add a raw audio resource (Resources/raw/sample_audio) you can restore MediaPlayer playback here.
            _visualizer.UseFakeInput = true;
            _visualizer.Start();
        }

        protected override void OnPause()
        {
            // stop any view producer and audio capture
            _visualizer.Stop();
            if (_audioController != null) { _audioController.Dispose(); _audioController = null; }
            if (_mediaPlayer != null) { _mediaPlayer.Stop(); _mediaPlayer.Release(); _mediaPlayer = null; }
            base.OnPause();
        }

        protected override void OnDestroy()
        {
            StopFakeInputLoop();
            if (_audioController != null) { _audioController.Dispose(); _audioController = null; }
            if (_mediaPlayer != null) { _mediaPlayer.Stop(); _mediaPlayer.Release(); _mediaPlayer = null; }
            base.OnDestroy();
        }

       public void StartFakeInputLoop()
        {
            if (_cts != null) return;
            _cts = new CancellationTokenSource();
            var token = _cts.Token;

            // Background producer — updates levels and lets VisualizerView post invalidation safely
            Task.Run(async () =>
            {
                var rand = new Random();
                int bands = VisualizerView.DefaultBands;
                while (!token.IsCancellationRequested)
                {
                    // example: produce either a single VU value or full-band random values
                    if (rand.NextDouble() < 0.2)
                    {
                        // single aggregated VU (will be expanded by UpdateLevels)
                        _visualizer.UpdateLevels(new float[] { (float)rand.NextDouble() });
                    }
                    else
                    {
                        var levels = new float[bands];
                        for (int i = 0; i < bands; i++)
                            levels[i] = (float)rand.NextDouble();
                        _visualizer.UpdateLevels(levels);
                    }

                    try { await Task.Delay(50, token).ConfigureAwait(false); } catch { break; }
                }
            }, token);
        }


      public  void StopFakeInputLoop()
        {
            if (_cts == null) return;
            _cts.Cancel();
            _cts.Dispose();
            _cts = null;
        }

        // Helper to start the activity from another Context
        public static void Show(Context context)
        {
            var intent = new Intent(context, typeof(VisualizerActivity));
            intent.AddFlags(ActivityFlags.NewTask);
            context.StartActivity(intent);
        }
    }
}
