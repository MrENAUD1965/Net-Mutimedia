namespace Android_Multimedia.Services
{
    public static class PlaybackService
    {
        static VideoView? videoView;

        public static void RegisterVideoView(VideoView? vv)
        {
            videoView = vv;
        }

        public static void Play(Android.Net.Uri? uri)
        {
            if (videoView == null || uri == null) return;
            try
            {
                videoView.SetVideoURI(uri);
                videoView.Start();
            }
            catch (Exception ex)
            {
                Android.Util.Log.Warn("PlaybackService", "Play failed: " + ex.Message);
            }
        }

        public static void Pause()
        {
            if (videoView == null) return;
            if (videoView.IsPlaying) {
                videoView.Pause();
                try { Android_Multimedia.AudioVisualizer.Stop(); } catch (Exception ex) { Android.Util.Log.Warn("PlaybackService", "AudioVisualizer.Stop failed: " + ex.Message); }
                try { Android_Multimedia.VisualizerManager.Hide(); } catch { }
            }
        }

        public static void Stop()
        {
            if (videoView == null) return;
            videoView.StopPlayback();
        }
    }
}
