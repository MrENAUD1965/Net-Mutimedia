using Android.Content;
using Android.Views;

namespace Android_Multimedia
{
    public static class VisualizerFactory
    {
        public static View CreateVisualizerView(Context ctx, VisualizerType type)
        {
            switch (type)
            {
                case VisualizerType.LinearBar:
                    // Use VisualizerView but force corner radius to 0 for linear look
                    VisualizerView.CornerRadiusDp = 0f;
                    return new VisualizerView(ctx);
                case VisualizerType.RoundedBar:
                    VisualizerView.CornerRadiusDp = 3f;
                    return new VisualizerView(ctx);
                case VisualizerType.Circular:
                    return new CircularVisualizerView(ctx);
                default:
                    VisualizerView.CornerRadiusDp = 3f;
                    return new VisualizerView(ctx);
            }
        }
    }
}
