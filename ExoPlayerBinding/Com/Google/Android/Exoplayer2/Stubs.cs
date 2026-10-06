using System;
using Android.Content;
using Android.Views;
using Android.Views.Animations;
using Android.Net;
using Android.Runtime;
using Android.Util;

namespace Com.Google.Android.Exoplayer2
{
    public class SimpleExoPlayer
    {
        public bool PlayWhenReady { get; set; }
        // Listener management to match ExoPlayer API used in the app
        public void AddListener(Player.IListener listener) { }
        public void RemoveListener(Player.IListener listener) { }
        // Audio attributes for routing and focus
        public void SetAudioAttributes(global::Android.Media.AudioAttributes attrs, bool handleAudioFocus) { }
        // Return a non-zero session id for native visualizer capture when possible.
        // In a real binding this would forward to ExoPlayer's audio session. For testing,
        // return a synthetic but non-zero id so Visualizer attempts may succeed on some devices.
        public int GetAudioSessionId() => 1;
        public void SetVolume(float volume) { }
        public void SetMediaSource(object mediaSource) { }
        public void Prepare() { }
        public void Stop() { }
        public void ClearMediaItems() { }
        public void Release() { }
    }

    public class MediaItem
    {
        public static MediaItem FromUri(global::Android.Net.Uri uri) => new MediaItem();
    }

    // Minimal Player class to expose state constants and listener interface
    public static class Player
    {
        public const int StateIdle = 1;
        public const int StateBuffering = 2;
        public const int StateReady = 3;
        public const int StateEnded = 4;

        public interface IListener { }
    }
}

namespace Com.Google.Android.Exoplayer2.UI
{
    public class PlayerView : View
    {
        public PlayerView(Context context) : base(context) { }
        public PlayerView(Context context, IAttributeSet attrs) : base(context, attrs) { }
        public PlayerView(Context context, IAttributeSet attrs, int defStyleAttr) : base(context, attrs, defStyleAttr) { }
        protected PlayerView(IntPtr javaReference, JniHandleOwnership transfer) : base(javaReference, transfer) { }
        public SimpleExoPlayer Player { get; set; }
        public void RemoveFromParent()
        {
            if (this.Parent is ViewGroup vg)
            {
                vg.RemoveView(this);
            }
        }
    }
}

namespace Com.Google.Android.Exoplayer2.Source
{
    public class MediaSource { }

    public class ProgressiveMediaSource
    {
        public class Factory
        {
            public Factory(object dataSourceFactory) { }
            public MediaSource CreateMediaSource(MediaItem item) => new MediaSource();
        }
    }
}

namespace Com.Google.Android.Exoplayer2.Upstream
{
    public class DefaultDataSourceFactory
    {
        public DefaultDataSourceFactory(Context ctx, string userAgent) { }
    }
}

namespace Com.Google.Android.Exoplayer2.Util
{
    public static class Util
    {
        public static string GetUserAgent(Context ctx, string name) => name + "/1.0";
    }
}
