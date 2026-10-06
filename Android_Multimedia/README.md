Android Multimedia - Minimal implementation

What this adds:
- Activity with VideoView playback using Storage Access Framework (pick files from internal/external storage and persist read permission)
- ID3 (MP3) tag reading using TagLibSharp (file copied to cache then read)
- Placeholder cloud service interfaces for OneDrive and Dropbox integration (SDKs added to project via PackageReference)
- Playback UI and landscape orientation during playback

Notes and next steps:
- Full OneDrive and Dropbox integration requires registering apps and implementing OAuth flows. Use Microsoft Graph (MSAL) for OneDrive.
- For broader codec/container support consider integrating ExoPlayer (native Android) or FFmpeg-based players. ExoPlayer NuGet binding may be added and a platform service implemented.
- This is a minimal local playback and tag-reader implementation intended to be extended.

Build:
- Open solution in Visual Studio 2026 and build. Ensure Android SDKs are installed.

