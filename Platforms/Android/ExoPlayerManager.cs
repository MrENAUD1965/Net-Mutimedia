using System;
using Android.Content;
using Android.Net;

namespace Android_Multimedia.Platforms.Android
{
    // This file provides a real ExoPlayer-backed implementation when the project
    // includes ExoPlayer bindings and EXOPLAYER_IMPLEMENTATION is defined.
    // When those bindings are not available we fall back to a no-op stub so the
    // app builds and functionality can be enabled later.
#if EXOPLAYER_BINDINGS
    // Real implementation must live here; define EXOPLAYER_IMPLEMENTATION in your
    // build when the Com.Google.Android.Exoplayer2 bindings are available.
    using Com.Google.Android.Exoplayer2;
    using Com.Google.Android.Exoplayer2.Source;
    using Com.Google.Android.Exoplayer2.Source.Dash;
    using Com.Google.Android.Exoplayer2.Source.Hls;
    using Com.Google.Android.Exoplayer2.Source.Smoothstreaming;
    using Com.Google.Android.Exoplayer2.Source.Progressive;
    using Com.Google.Android.Exoplayer2.Upstream;
    using Com.Google.Android.Exoplayer2.Extractor;
    using Com.Google.Android.Exoplayer2.UI;
    using Com.Google.Android.Exoplayer2.Audio;
    using Com.Google.Android.Exoplayer2.Util;

    using System.Threading.Tasks;

    public class ExoPlayerManager : IDisposable
    {
        readonly Context _context;
        SimpleExoPlayer? _player;
        PlayerView? _playerView;
        // Raised when a non-zero audio session id is available from the player
        public event Action<int>? AudioSessionIdAvailable;

        public ExoPlayerManager(Context context, PlayerView? playerView = null)
        {
            _context = context.ApplicationContext ?? context;
            _playerView = playerView;
        }

        void EnsurePlayer()
        {
            if (_player != null) return;
            _player = new SimpleExoPlayer.Builder(_context).Build();
            var attrs = new AudioAttributes.Builder()
                .SetContentType(C.ContentTypeMusic)
                .SetUsage(C.UsageMedia)
                .Build();
            _player.SetAudioAttributes(attrs, true);
            _player.Volume = 1f;
            if (_playerView != null) _playerView.Player = _player;
        }

        public void Play(global::Android.Net.Uri uri)
        {
            EnsurePlayer();
            if (_player == null) return;
            var userAgent = Util.GetUserAgent(_context, "Android_Multimedia");
            var dataSourceFactory = new DefaultDataSourceFactory(_context, userAgent);
            var mediaItem = MediaItem.FromUri(uri);
            var path = (uri.LastPathSegment ?? uri.ToString()).ToLowerInvariant();
            IMediaSource mediaSource;
            try
            {
                if (path.EndsWith(".m3u8") || path.Contains(".m3u8"))
                    mediaSource = new HlsMediaSource.Factory(dataSourceFactory).CreateMediaSource(mediaItem);
                else if (path.EndsWith(".mpd"))
                    mediaSource = new DashMediaSource.Factory(new DefaultDashChunkSource.Factory(dataSourceFactory), dataSourceFactory).CreateMediaSource(mediaItem);
                else if (path.EndsWith(".ism") || path.EndsWith(".isml"))
                    mediaSource = new SsMediaSource.Factory(dataSourceFactory).CreateMediaSource(mediaItem);
                else
                {
                    var extractorsFactory = new DefaultExtractorsFactory();
                    mediaSource = new ProgressiveMediaSource.Factory(dataSourceFactory, extractorsFactory).CreateMediaSource(mediaItem);
                }

                _player.SetMediaSource(mediaSource);
                _player.Prepare();
                _player.PlayWhenReady = true;

                // Try to detect audio session id shortly after prepare and notify listeners.
                _ = Task.Run(async () =>
                {
                    for (int i = 0; i < 10; i++)
                    {
                        try
                        {
                            var sid = _player?.AudioComponent?.AudioSessionId ?? 0;
                            if (sid > 0)
                            {
                                AudioSessionIdAvailable?.Invoke(sid);
                                break;
                            }
                        }
                        catch { }
                        await Task.Delay(100).ConfigureAwait(false);
                    }
                });
            }
            catch (Exception ex) { Android.Util.Log.Warn("ExoPlayerManager", "Play failed: " + ex.Message); }
        }

        public void Pause() => _player?.Pause();

        public void Stop()
        {
            if (_player == null) return;
            try { _player.Stop(); _player.ClearMediaItems(); } catch (Exception ex) { Android.Util.Log.Warn("ExoPlayerManager", "Stop failed: " + ex.Message); }
        }

        public int GetAudioSessionId() => _player?.AudioComponent?.AudioSessionId ?? 0;

        public void Release()
        {
            try { if (_player == null) return; _player.Release(); _player = null; if (_playerView != null) _playerView.Player = null; } catch (Exception ex) { Android.Util.Log.Warn("ExoPlayerManager", "Release failed: " + ex.Message); }
        }

        public void Dispose() => Release();
    }
#else
    // Fallback implementation using Android.Media.MediaPlayer so playback works
    // even when ExoPlayer bindings are not present. This provides basic support
    // for many common audio sources and exposes an audio session id for the
    // native visualizer integration.
    public class ExoPlayerManager : IDisposable
    {
        readonly Context _context;
        global::Android.Media.MediaPlayer? _player;
        // Keep the same event available so callers can subscribe safely
        public event Action<int>? AudioSessionIdAvailable;

        public ExoPlayerManager(Context context, object? playerView = null) { _context = context.ApplicationContext ?? context; }

        public void Play(global::Android.Net.Uri uri)
        {
            try
            {
                if (_player == null)
                {
                    _player = new global::Android.Media.MediaPlayer();
                }
                else
                {
                    _player.Reset();
                }

                // Use ContentResolver for content:// Uris, otherwise use SetDataSource overloads
                if (uri.Scheme == "content" || uri.Scheme == "file")
                {
                    try
                    {
                        using var afd = _context.ContentResolver.OpenAssetFileDescriptor(uri, "r");
                        if (afd != null)
                            _player.SetDataSource(afd.FileDescriptor, afd.StartOffset, afd.Length);
                        else
                            _player.SetDataSource(uri.ToString());
                    }
                    catch
                    {
                        _player.SetDataSource(uri.ToString());
                    }
                }
                else
                {
                    // Handles http(s) and other schemes
                    _player.SetDataSource(_context, uri);
                }

                _player.SetAudioStreamType(global::Android.Media.Stream.Music);
                _player.Prepare();
                _player.Start();

                try
                {
                    var sid = _player.AudioSessionId;
                    if (sid > 0) AudioSessionIdAvailable?.Invoke(sid);
                }
                catch { }
            }
            catch (Exception ex) { global::Android.Util.Log.Warn("ExoPlayerManager", "Play failed (MediaPlayer): " + ex.Message); }
        }

        public void Pause() => _player?.Pause();

        public void Stop()
        {
            try { _player?.Stop(); _player?.Reset(); } catch (Exception ex) { global::Android.Util.Log.Warn("ExoPlayerManager", "Stop failed: " + ex.Message); }
        }

        public int GetAudioSessionId() => _player?.AudioSessionId ?? 0;

        public void Release()
        {
            try { if (_player == null) return; _player.Release(); _player = null; } catch (Exception ex) { global::Android.Util.Log.Warn("ExoPlayerManager", "Release failed: " + ex.Message); }
        }

        public void Dispose() => Release();
    }
#endif
}
