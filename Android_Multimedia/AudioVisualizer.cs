using System;
using Android.Views;
using Android.Widget;
using System.Timers;
#if NATIVE_VISUALIZER
using Android.Media;
#endif

namespace Android_Multimedia
{
    // AudioVisualizer supports two modes:
    // - When NATIVE_VISUALIZER is defined at compile time, attempt to use
    //   Android.Media.Visualizer with the provided audio session id.
    // - Otherwise, use a safe timer-driven animated fallback that works
    //   across Xamarin/Mono bindings without the Visualizer API.
    public static class AudioVisualizer
    {
        // The UI view instance used for posting updates/visibility operations.
        static Android.Views.View? _view;
        // The visualizer interface used to provide band updates
        static IVisualizer? _viz;
        static System.Timers.Timer? _timer;
        static double _phase;
        static TextView? _label;

#if NATIVE_VISUALIZER
        static Visualizer? _nativeVis;
        static NativeCaptureListener? _nativeListener;
    class NativeCaptureListener : Java.Lang.Object, Visualizer.IOnDataCaptureListener
        {
            readonly Android.Views.View? _view;
            readonly IVisualizer? _viz;
            public NativeCaptureListener(Android.Views.View? view)
            {
                _view = view;
                _viz = view as IVisualizer;
            }
            public void OnFftDataCapture(Visualizer visualizer, byte[] fft, int samplingRate)
            {
                if (_view == null || fft == null || fft.Length < 4) return;
                try
                {
                    // Compute overall magnitude as a single VU level
                    double sum = 0;
                    int count = (fft.Length / 2) - 1;
                    for (int k = 1; k <= count && 2 * k + 1 < fft.Length; k++)
                    {
                        float re = fft[2 * k];
                        float im = fft[2 * k + 1];
                        double mag = Math.Sqrt(re * re + im * im);
                        sum += mag;
                    }
                    float level = count > 0 ? (float)Math.Min(1.0, (sum / count) / 128.0) : 0f;
                    var view = AudioVisualizer._view;
                    var viz = AudioVisualizer._viz;
                    if (view != null) view.Post(() => viz?.UpdateLevels(new float[] { level }));
                }
                catch (Exception ex) { Android.Util.Log.Warn("AudioVisualizer", "OnFftDataCapture failed: " + ex.Message); }
            }
            public void OnWaveFormDataCapture(Visualizer visualizer, byte[] waveform, int samplingRate)
            {
                if (_view == null || waveform == null || waveform.Length == 0) return;
                try
                {
                    double sum = 0;
                    for (int i = 0; i < waveform.Length; i++) sum += Math.Abs((sbyte)waveform[i]);
                    float level = waveform.Length > 0 ? (float)Math.Min(1.0, (sum / waveform.Length) / 128.0) : 0f;
                    var view = AudioVisualizer._view;
                    var viz = AudioVisualizer._viz;
                    if (view != null) view.Post(() => viz?.UpdateLevels(new float[] { level }));
                }
                catch (Exception ex) { Android.Util.Log.Warn("AudioVisualizer", "OnWaveFormDataCapture failed: " + ex.Message); }
            }
        }
#endif

        public static void Attach(Android.Views.View? view)
        {
            _view = view;
            _viz = view as IVisualizer;
            var v = _view;
            try
            {
                if (v != null)
                {
                    // hide until audio starts; ensure view is allowed to draw
                    v.Visibility = ViewStates.Gone;
                    try { v.SetWillNotDraw(false); } catch { }
                    try { Android.Util.Log.Debug("AudioVisualizer", $"Attach view: {v.GetType().Name}, visibility set to Gone"); } catch { }
                }
                else
                {
                    try { Android.Util.Log.Debug("AudioVisualizer", "Attach called with null view"); } catch { }
                }
                // Configure preferred bands based on the attached view so fallback generates the correct number of bars
                try
                {
                    PreferredBands = (view is VisualizerView) ? VisualizerView.DefaultBands : 1;
                    Android.Util.Log.Debug("AudioVisualizer", "PreferredBands set to " + PreferredBands);
                }
                catch { }
            }
            catch (Exception ex) { Android.Util.Log.Warn("AudioVisualizer", "Set view gone failed: " + ex.Message); }
        }

        public static void AttachLabel(TextView? label)
        {
            _label = label;
            var lbl = _label;
            try { if (lbl != null) lbl.Visibility = ViewStates.Gone; } catch (Exception ex) { Android.Util.Log.Warn("AudioVisualizer", "Set label gone failed: " + ex.Message); }
        }

        // Preferred number of bands used by fallback; we only keep a single VU level now
        public static int PreferredBands { get; set; } = 1;

        public static void ConfigureMediaPlayer(Android.Media.MediaPlayer? mediaPlayer)
        {
            if (mediaPlayer == null) return;
            // Use AudioAttributes on API 26+; fall back to SetAudioStreamType for older devices.
            // Use OperatingSystem.IsAndroidVersionAtLeast to satisfy CA1422 platform analyzer.
            if (OperatingSystem.IsAndroidVersionAtLeast(26))
            {
                var attrs = new Android.Media.AudioAttributes.Builder()
                    .SetUsage(Android.Media.AudioUsageKind.Media)
                    .SetContentType(Android.Media.AudioContentType.Music)
                    .Build();
                mediaPlayer.SetAudioAttributes(attrs);
            }
            else
            {
#pragma warning disable CS0618 // Type or member is obsolete
                mediaPlayer.SetAudioStreamType(Android.Media.Stream.Music);
#pragma warning restore CS0618
            }
        }

        public static void Start(int audioSessionId)
        {
            Stop();
            // No-op change to trigger build.
#if NATIVE_VISUALIZER
            // Try native Visualizer when available and when a valid session id is provided.
            // Accept 0 as a potential global output mix session on some devices.
            if (audioSessionId >= 0)
            {
                try
                {
                    // The Visualizer constructor can throw Java.Lang.IllegalArgumentException
                    // on some devices when the audio session id is not valid for capture.
                    // Catch Java exceptions explicitly to avoid an unhandled Java-side crash
                    // and fall back to the synthetic visualizer.
                    try
                    {
                        _nativeVis = new Visualizer(audioSessionId);
                    }
                    catch (Java.Lang.IllegalArgumentException jex)
                    {
                        Android.Util.Log.Warn("AudioVisualizer", "Native Visualizer rejected audio session id: " + jex.Message);
                        _nativeVis = null;
                        throw new Exception("Native Visualizer init aborted", jex);
                    }
                    int[] range = Visualizer.GetCaptureSizeRange();
                    int size = range.Length >= 2 ? range[1] : 256;
                    try { _nativeVis.SetCaptureSize(size); } catch (Exception ex) { Android.Util.Log.Warn("AudioVisualizer", "SetCaptureSize failed: " + ex.Message); }
                    _nativeListener = new NativeCaptureListener(_view);
                    try { _nativeVis.SetDataCaptureListener(_nativeListener, Visualizer.GetMaxCaptureRate() / 2, true, true); } catch (Exception ex) { Android.Util.Log.Warn("AudioVisualizer", "SetDataCaptureListener failed: " + ex.Message); }
                    try { _nativeVis.Enabled = true; } catch (Exception ex) { Android.Util.Log.Warn("AudioVisualizer", "Enable native visualizer failed: " + ex.Message); }
                    var view = _view;
                    var lbl = _label;
                    try { if (view != null) view.Visibility = ViewStates.Visible; } catch (Exception ex) { Android.Util.Log.Warn("AudioVisualizer", "Show view failed: " + ex.Message); }
                    try { if (lbl != null) lbl.Visibility = ViewStates.Visible; } catch (Exception ex) { Android.Util.Log.Warn("AudioVisualizer", "Show label failed: " + ex.Message); }
                    // Post a test frame and ensure the view is on top so the visualizer is visible immediately
                    try
                    {
                        var v = _view;
                        var viz = _viz;
                        if (v != null)
                        {
                            v.Post(() =>
                            {
                                try
                                {
                                    v.Visibility = ViewStates.Visible;
                                    v.BringToFront();
                                    v.RequestLayout();
                                    var testLevels = new float[PreferredBands > 0 ? PreferredBands : 1];
                                    for (int i = 0; i < testLevels.Length; i++) testLevels[i] = 0.8f;
                                    viz?.UpdateLevels(testLevels);
                                }
                                catch (Exception ex) { Android.Util.Log.Warn("AudioVisualizer", "Post test frame failed: " + ex.Message); }
                            });
                        }
                    }
                    catch { }
                    return;
                }
                catch (Exception ex) { Android.Util.Log.Warn("AudioVisualizer", "Native Visualizer init failed: " + ex.Message); try { _nativeVis?.Release(); _nativeVis = null; _nativeListener = null; } catch (Exception relEx) { Android.Util.Log.Warn("AudioVisualizer", "Release failed: " + relEx.Message); } }
            }
#endif

            // Fallback animated visualizer
            try
            {
                _phase = 0;
                _timer = new System.Timers.Timer(50);
                _timer.Elapsed += (s, e) =>
                {
                    var view = _view;
                    if (view == null) return;
                    // Generate a single synthetic VU level (0..1)
                    double p = _phase;
                    float level = (float)(0.5 + 0.5 * Math.Sin(p));
                    _phase += 0.2;
                    var viz = _viz;
                    view.Post(() => viz?.UpdateLevels(new float[] { level }));
                    var lbl = _label;
                    if (lbl != null) lbl.Post(() => lbl.Visibility = ViewStates.Visible);
                };
                _timer.Start();
                try { var v = _view; if (v != null) v.Visibility = ViewStates.Visible; } catch (Exception ex) { Android.Util.Log.Warn("AudioVisualizer", "Show view failed: " + ex.Message); }
                // Post a test frame and ensure the view is on top so the visualizer is visible immediately
                try
                {
                    var v = _view;
                    var viz = _viz;
                    if (v != null)
                    {
                        v.Post(() =>
                        {
                            try
                            {
                                v.Visibility = ViewStates.Visible;
                                v.BringToFront();
                                v.RequestLayout();
                                var testLevels = new float[PreferredBands > 0 ? PreferredBands : 1];
                                for (int i = 0; i < testLevels.Length; i++) testLevels[i] = 0.8f;
                                viz?.UpdateLevels(testLevels);
                            }
                            catch (Exception ex) { Android.Util.Log.Warn("AudioVisualizer", "Post test frame failed: " + ex.Message); }
                        });
                    }
                }
                catch { }
            }
            catch (Exception ex) { Android.Util.Log.Warn("AudioVisualizer", "Fallback visualizer setup failed: " + ex.Message); }
        }

        public static void Stop()
        {
            try { if (_timer != null) { _timer.Stop(); _timer.Dispose(); _timer = null; } } catch (Exception ex) { Android.Util.Log.Warn("AudioVisualizer", "Timer stop failed: " + ex.Message); }
#if NATIVE_VISUALIZER
            try { if (_nativeVis != null) { try { _nativeVis.Enabled = false; } catch (Exception ex) { Android.Util.Log.Warn("AudioVisualizer", "Disabling native visualizer failed: " + ex.Message); } try { _nativeVis.Release(); } catch (Exception ex) { Android.Util.Log.Warn("AudioVisualizer", "Release native visualizer failed: " + ex.Message); } _nativeVis = null; } } catch (Exception ex) { Android.Util.Log.Warn("AudioVisualizer", "Cleanup native visualizer failed: " + ex.Message); }
            _nativeListener = null;
#endif
            try { var view = _view; if (view != null) { view.Post(() => _viz?.UpdateLevels(new float[] { 0f })); view.Visibility = ViewStates.Gone; } } catch (Exception ex) { Android.Util.Log.Warn("AudioVisualizer", "Hide view failed: " + ex.Message); }
            try { var lbl = _label; if (lbl != null) lbl.Post(() => lbl.Visibility = ViewStates.Gone); } catch (Exception ex) { Android.Util.Log.Warn("AudioVisualizer", "Hide label failed: " + ex.Message); }
        }
    }
}
