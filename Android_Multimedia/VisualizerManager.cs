using Android.App;
using Android.Content;
using Android.Views;
using Android.Widget;
using Android.Graphics;
using AndroidX.Core.View;
using Android.Content.PM;
using System.Collections.Generic;
using Android.OS;
using Android.Net;

namespace Android_Multimedia
{
    public static class VisualizerManager
    {
        const string PrefsName = "visualizer_prefs";
        const string PrefKey = "visualizer_mode";

        static View? _currentView;
        static VisualizerType _currentType = VisualizerType.LinearBar;
        static ImageButton? _toggleButton;
        static FrameLayout? _container;
        static Activity? _activity;

        public static void Initialize(Activity activity, FrameLayout container)
        {
            _activity = activity;
            _container = container;
            EnsurePermissions();
            try
            {
                var prefs = activity.GetSharedPreferences(PrefsName, FileCreationMode.Private);
                int saved = prefs.GetInt(PrefKey, (int)VisualizerType.LinearBar);
                _currentType = (VisualizerType)saved;
            }
            catch { _currentType = VisualizerType.RoundedBar; }

            CreateAndAttach(_currentType);
            EnsureToggleButton();
        }

        static void EnsureToggleButton()
        {
            if (_activity == null || _container == null) return;
            if (_toggleButton != null) return;

            _toggleButton = new ImageButton(_activity);
            try { _toggleButton.SetBackgroundColor(Android.Graphics.Color.Transparent); } catch { }
            UpdateToggleIcon();
            var lp = new FrameLayout.LayoutParams(ViewGroup.LayoutParams.WrapContent, ViewGroup.LayoutParams.WrapContent)
            { Gravity = Android.Views.GravityFlags.End | Android.Views.GravityFlags.Bottom };
            int margin = (int)(8 * _activity.Resources.DisplayMetrics.Density);
            lp.SetMargins(margin, margin, margin, margin);
            _toggleButton.LayoutParameters = lp;
            _toggleButton.Click += (s, e) => CycleVisualizer();
            try { _container.AddView(_toggleButton); } catch { }
        }

        static void CycleVisualizer()
        {
            var next = _currentType.Next();
            CreateAndAttach(next);
            SavePreference(next);
            if (_toggleButton != null) UpdateToggleIcon();
        }

        static void SavePreference(VisualizerType t)
        {
            if (_activity == null) return;
            try
            {
                var prefs = _activity.GetSharedPreferences(PrefsName, FileCreationMode.Private);
                prefs.Edit().PutInt(PrefKey, (int)t).Apply();
            }
            catch { }
        }

        static void CreateAndAttach(VisualizerType type)
        {
            if (_activity == null || _container == null) return;

            // Remove old
            try
            {
                if (_currentView != null)
                {
                    try { _container.RemoveView(_currentView); } catch { }
                    AudioVisualizer.Stop();
                    _currentView = null;
                }
            }
            catch { }

            // Create new
            var view = VisualizerFactory.CreateVisualizerView(_activity, type);
            var layoutParams = new FrameLayout.LayoutParams(ViewGroup.LayoutParams.MatchParent, (int)(120 * _activity.Resources.DisplayMetrics.Density)) { Gravity = Android.Views.GravityFlags.Bottom };
            try
            {
                _container.AddView(view, layoutParams);
                // Ensure the visualizer is visible and on top of other content
                try { view.Visibility = ViewStates.Visible; } catch { }
                try { view.BringToFront(); } catch { }
                try { _container.RequestLayout(); _container.Invalidate(); } catch { }
                try { Android.Util.Log.Debug("VisualizerManager", $"Added visualizer {view.GetType().Name} to container"); } catch { }
            }
            catch { }

            _currentView = view;
            _currentType = type;

            // Attach to AudioVisualizer and ensure it is started (log failures)
            try
            {
                AudioVisualizer.Attach(view);
                try { Android.Util.Log.Debug("VisualizerManager", "AudioVisualizer.Attach succeeded"); } catch { }
            }
            catch (System.Exception ex)
            {
                try { Android.Util.Log.Warn("VisualizerManager", "AudioVisualizer.Attach failed: " + ex.Message); } catch { }
            }

            try
            {
                AudioVisualizer.Start(0);
                try { Android.Util.Log.Debug("VisualizerManager", "AudioVisualizer.Start succeeded (session 0)"); } catch { }
            }
            catch (System.Exception ex)
            {
                try { Android.Util.Log.Warn("VisualizerManager", "AudioVisualizer.Start failed: " + ex.Message); } catch { }
            }
            // update icon if button exists
            if (_toggleButton != null) UpdateToggleIcon();
        }

        // Public API to show/hide visualizer programmatically
        public static void Show(int? audioSessionId = null)
        {
            if (_activity == null || _container == null) return;
            try
            {
                if (_currentView == null) CreateAndAttach(_currentType);
                try { if (_currentView != null) { _currentView.Visibility = ViewStates.Visible; _currentView.BringToFront(); } } catch { }
                try { if (_toggleButton != null) _toggleButton.BringToFront(); } catch { }
                try { if (audioSessionId.HasValue) AudioVisualizer.Start(audioSessionId.Value); else AudioVisualizer.Start(0); } catch { }
                // show label if exists inside container
                try { var lbl = _container.FindViewById<TextView>(Resource.Id.visualizerLabel); if (lbl != null) lbl.Visibility = ViewStates.Visible; } catch { }
            }
            catch { }
        }

        public static void Hide()
        {
            try
            {
                if (_currentView != null) try { _currentView.Visibility = ViewStates.Gone; } catch { }
                try { AudioVisualizer.Stop(); } catch { }
                try { if (_container != null) { var lbl = _container.FindViewById<TextView>(Resource.Id.visualizerLabel); if (lbl != null) lbl.Visibility = ViewStates.Gone; } } catch { }
            }
            catch { }
        }

        static void UpdateToggleIcon()
        {
            if (_toggleButton == null) return;
            int res = GetDrawableForType(_currentType);
            try { _toggleButton.SetImageResource(res); } catch { }
            try { _toggleButton.ContentDescription = _currentType.ToString(); } catch { }
            // Attempt to set platform tooltip (API 26+) via ViewCompat; fallback to Toast
            try
            {
                ViewCompat.SetTooltipText(_toggleButton, new Java.Lang.String(_currentType.ToString()));
            }
            catch
            {
                try { Toast.MakeText(_activity, _currentType.ToString(), ToastLength.Short).Show(); } catch { }
            }
            // Tint the icon to match visualizer colors
            try
            {
                Color tintColor = _currentType == VisualizerType.Circular ? VisualizerView.AccentColor : VisualizerView.BaseColor;
                // Use SetColorFilter with color int to avoid Paint.SetColor(long) analyzer complaints; convert Color to int ARGB
                int tintInt = Color.Argb(tintColor.A, tintColor.R, tintColor.G, tintColor.B);
                // Use the SetColorFilter(Color, PorterDuff.Mode?) overload to avoid passing a possibly-null Mode into PorterDuffColorFilter
                _toggleButton.SetColorFilter(new Color(tintInt), PorterDuff.Mode.SrcIn);
            }
            catch { }

        }

        // Permission helpers
        const int RequestStoragePermissionsCode = 1001;

       public static void EnsurePermissions()
        {
            if (_activity == null) return;
            try
            {
                var toRequest = new List<string>();
                var sdk = Build.VERSION.SdkInt;

                // Android 13+ uses READ_MEDIA_* permissions
                if (sdk >= BuildVersionCodes.Tiramisu)
                {
                    try
                    {
                        if (_activity.CheckSelfPermission(Android.Manifest.Permission.ReadMediaAudio) != Permission.Granted)
                            toRequest.Add(Android.Manifest.Permission.ReadMediaAudio);
                        if (_activity.CheckSelfPermission(Android.Manifest.Permission.ReadMediaVideo) != Permission.Granted)
                            toRequest.Add(Android.Manifest.Permission.ReadMediaVideo);
                        if (_activity.CheckSelfPermission(Android.Manifest.Permission.ReadMediaImages) != Permission.Granted)
                            toRequest.Add(Android.Manifest.Permission.ReadMediaImages);
                    }
                    catch { }
                }
                else
                {
                    // Pre-Android 13: use READ_EXTERNAL_STORAGE; write permission only relevant before Q
                    try
                    {
                        if (_activity.CheckSelfPermission(Android.Manifest.Permission.ReadExternalStorage) != Permission.Granted)
                            toRequest.Add(Android.Manifest.Permission.ReadExternalStorage);
                    }
                    catch { }

                    if (sdk < BuildVersionCodes.Q)
                    {
                        try
                        {
                            if (_activity.CheckSelfPermission(Android.Manifest.Permission.WriteExternalStorage) != Permission.Granted)
                                toRequest.Add(Android.Manifest.Permission.WriteExternalStorage);
                        }
                        catch { }
                    }
                }

                // For Android 11+ (R) apps that need broad file access can request Manage External Storage
                if (sdk >= BuildVersionCodes.R)
                {
                    try
                    {
                        if (!Android.OS.Environment.IsExternalStorageManager)
                        {
                            try
                            {
                                var uri = Android.Net.Uri.Parse("package:" + _activity.PackageName);
                                var intent = new Intent(Android.Provider.Settings.ActionManageAppAllFilesAccessPermission, uri);
                                try { intent.AddFlags(ActivityFlags.NewTask); } catch { }
                                _activity.StartActivity(intent);
                            }
                            catch { }
                        }
                    }
                    catch { }
                }

                if (toRequest.Count > 0)
                {
                    try { _activity.RequestPermissions(toRequest.ToArray(), RequestStoragePermissionsCode); } catch { }
                }
            }
            catch { }
        }

        // Verify and (re)start the visualizer; returns true if start succeeded
        public static bool EnsureVisualizerStarted()
        {
            if (_currentView == null)
            {
                try { Android.Util.Log.Debug("VisualizerManager", "EnsureVisualizerStarted: no visualizer view available"); } catch { }
                return false;
            }

            bool ok = true;
            try
            {
                AudioVisualizer.Attach(_currentView);
                try { Android.Util.Log.Debug("VisualizerManager", "EnsureVisualizerStarted: Attach succeeded"); } catch { }
            }
            catch (System.Exception ex)
            {
                try { Android.Util.Log.Warn("VisualizerManager", "EnsureVisualizerStarted: Attach failed: " + ex.Message); } catch { }
                ok = false;
            }

            try
            {
                AudioVisualizer.Start(0);
                try { Android.Util.Log.Debug("VisualizerManager", "EnsureVisualizerStarted: Start succeeded (session 0)"); } catch { }
            }
            catch (System.Exception ex)
            {
                try { Android.Util.Log.Warn("VisualizerManager", "EnsureVisualizerStarted: Start failed: " + ex.Message); } catch { }
                ok = false;
            }

            return ok;
        }

        public static void LogError(string tag, System.Exception ex)
        {
            try { Android.Util.Log.Error(tag, ex.ToString()); } catch { }
        }

        static int GetDrawableForType(VisualizerType t)
        {
            switch (t)
            {
                case VisualizerType.LinearBar: return Resource.Drawable.visualizer_linear;
                case VisualizerType.RoundedBar: return Resource.Drawable.visualizer_rounded;
                case VisualizerType.Circular: return Resource.Drawable.visualizer_circular;
                default: return Resource.Drawable.visualizer_rounded;
            }
        }
    }
}
