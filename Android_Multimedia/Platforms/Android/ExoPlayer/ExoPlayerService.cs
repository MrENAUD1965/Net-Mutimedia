#if !EXOPLAYER
using Android.Content;
using Android.Views;

namespace Android_Multimedia.Platforms.Android.ExoPlayer
{
    // Stub implementation compiled when EXOPLAYER binding is not present.
    // To enable real ExoPlayer integration:
    // 1) Add an ExoPlayer Xamarin Android binding package to the project.
    // 2) Define the EXOPLAYER compilation symbol and provide the implementation in ExoPlayerService.Exo.cs
    public static class ExoPlayerService
    {
        public static bool IsAvailable => false;

        public static void Initialize(Context context, ViewGroup container)
        {
            throw new NotSupportedException("ExoPlayer integration is not enabled. Add the ExoPlayer binding and define EXOPLAYER symbol to enable.");
        }

        public static void Play(global::Android.Net.Uri uri)
        {
            throw new NotSupportedException("ExoPlayer integration is not enabled.");
        }

        public static void Pause() { }
        public static void Stop() { }
        public static void Release() { }
    }
}
#endif
