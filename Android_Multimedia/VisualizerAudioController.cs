using System;
namespace Android_Multimedia
{
    // Portable implementation: avoid Android.Media.Visualizer dependency.
    public class VisualizerAudioController : IDisposable
    {
        readonly VisualizerView _view;

        public VisualizerAudioController(VisualizerView view, int bands = VisualizerView.DefaultBands)
        {
            _view = view ?? throw new ArgumentNullException(nameof(view));
        }

        public void Start(int audioSessionId)
        {
            _view.UseFakeInput = true;
            _view.Start();
        }

        public void Stop()
        {
            _view.Stop();
        }

        public void Dispose() => Stop();
    }
}
