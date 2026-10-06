#if EXOPLAYER
using System;
using Android.App;
using Android.Views;
using Android.Content;
using Android.Net;

// ExoPlayer namespaces from Xamarin binding
using Com.Google.Android.Exoplayer2;
using Com.Google.Android.Exoplayer2.UI;
using Com.Google.Android.Exoplayer2.Source;
using Com.Google.Android.Exoplayer2.Upstream;
// Progressive media source namespace may be provided by the binding as Com.Google.Android.Exoplayer2.Source
using Com.Google.Android.Exoplayer2.Util;

namespace Android_Multimedia.Platforms.Android.ExoPlayer
{
    // Real ExoPlayer implementation - compiled only when EXOPLAYER symbol is defined and binding is present.
    public static class ExoPlayerService
    {
        static SimpleExoPlayer? _player;
        static PlayerView? _playerView;
        static Context? _context;
        static PlayerListener? _listener;

        public static bool IsAvailable => true;

        public static void Initialize(Context context, ViewGroup container)
        {
            _context = context;
            Release();

            // Binding stub may not expose the Builder API; instantiate directly when using the local binding shim.
            _player = new SimpleExoPlayer();

            // Ensure player audio routing and volume are configured so output is audible.
            try
            {
                // Set audio attributes (handles audio focus on supported platforms)
                try
                {
                    // Always set Android.Media.AudioAttributes (available since API 21).
                    var attrs = new global::Android.Media.AudioAttributes.Builder()
                        .SetUsage(global::Android.Media.AudioUsageKind.Media)
                        .SetContentType(global::Android.Media.AudioContentType.Music)
                        .Build();
                    try { _player.SetAudioAttributes(attrs, true); } catch { }
                }
                catch { }

                // Ensure volume is non-zero
                try { _player.SetVolume(1.0f); } catch { }
            }
            catch { }

            // Attach a listener to react to playback state changes so we can show/hide visualizer
            try
            {
                _listener = new PlayerListener();
                _player.AddListener(_listener);
            }
            catch { }

            _playerView = new PlayerView(context);
            _playerView.Player = _player;
            _playerView.LayoutParameters = new ViewGroup.LayoutParams(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.MatchParent);

            container.RemoveAllViews();
            container.AddView(_playerView);
        }

        public static void Play(global::Android.Net.Uri uri)
        {
            if (_player == null || _context == null) return;

            var userAgent = Util.GetUserAgent(_context, "Android_Multimedia");
            var dataSourceFactory = new DefaultDataSourceFactory(_context, userAgent);
            var mediaSource = new ProgressiveMediaSource.Factory(dataSourceFactory).CreateMediaSource(MediaItem.FromUri(global::Android.Net.Uri.Parse(uri.ToString())));

            _player.SetMediaSource(mediaSource);
            _player.Prepare();
            // Ensure volume and audio focus after preparing media
            try
            {
                try { _player.SetVolume(1.0f); } catch { }
                try
                {
                    var am = _context.GetSystemService(Context.AudioService) as global::Android.Media.AudioManager;
                    if (am != null)
                    {
                        try { am.RequestAudioFocus(null, global::Android.Media.Stream.Music, global::Android.Media.AudioFocus.Gain); } catch { }
                        try { global::Android.Util.Log.Debug("ExoPlayerService", "StreamVolume(before)=" + am.GetStreamVolume(global::Android.Media.Stream.Music)); } catch { }
                        // Temporary test: force device music stream to maximum to diagnose silent playback
                        try
                        {
                            int max = am.GetStreamMaxVolume(global::Android.Media.Stream.Music);
                            try { am.SetStreamVolume(global::Android.Media.Stream.Music, max, 0); } catch { }
                            try { global::Android.Util.Log.Debug("ExoPlayerService", "StreamVolume(after)=" + am.GetStreamVolume(global::Android.Media.Stream.Music)); } catch { }
                        }
                        catch { }
                    }
                }
                catch { }
                try { global::Android.Util.Log.Debug("ExoPlayerService", "AudioSessionId=" + _player.GetAudioSessionId()); } catch { }
            }
            catch { }
            _player.PlayWhenReady = true;
            try { global::Android.Util.Log.Debug("ExoPlayerService", "Play requested"); } catch { }
        }

        public static void Pause()
        {
            if (_player == null) return;
            _player.PlayWhenReady = false;
        }

        public static void Stop()
        {
            if (_player == null) return;
            _player.Stop();
            _player.ClearMediaItems();
        }

        public static void Release()
        {
            if (_player != null)
            {
                try { if (_listener != null) _player.RemoveListener(_listener); } catch { }
                _player.Release();
                _player = null;
            }
            if (_playerView != null)
            {
                _playerView.Player = null;
                _playerView.RemoveFromParent();
                _playerView = null;
            }
        }

        // Listener to bridge ExoPlayer state to the app visualizer
        class PlayerListener : Java.Lang.Object, Com.Google.Android.Exoplayer2.Player.IListener
        {
            [System.Diagnostics.CodeAnalysis.SuppressMessage("Performance", "CA1822:Mark members as static", Justification = "Implements Player.IListener; must be instance method")]
            public void OnPlaybackStateChanged(int state)
            {
                try
                {
                    // ExoPlayer states: STATE_IDLE=1, STATE_BUFFERING=2, STATE_READY=3, STATE_ENDED=4
                    if (state == Com.Google.Android.Exoplayer2.Player.StateEnded || state == Com.Google.Android.Exoplayer2.Player.StateIdle)
                    {
                        try { global::Android.Util.Log.Debug("ExoPlayerService", "Playback ended/idle -> hide visualizer"); } catch { }
                        try { Android_Multimedia.VisualizerManager.Hide(); } catch { }
                    }
                }
                catch { }
            }

            public void OnIsPlayingChanged(bool isPlaying)
            {
                try
                {
                    if (isPlaying)
                    {
                        try { global::Android.Util.Log.Debug("ExoPlayerService", "Playback started -> show visualizer"); } catch { }
                        try { Android_Multimedia.VisualizerManager.Show(0); } catch { }
                    }
                    else
                    {
                        try { global::Android.Util.Log.Debug("ExoPlayerService", "Playback paused -> hide visualizer"); } catch { }
                        try { Android_Multimedia.VisualizerManager.Hide(); } catch { }
                    }
                }
                catch { }
            }
        }
    }
}
#endif
