namespace Android_Multimedia
{
    public enum VisualizerType
    {
        RoundedBar = 0,
        LinearBar = 1,
        Circular = 2
    }

    public static class VisualizerTypeExtensions
    {
        public static VisualizerType Next(this VisualizerType t)
        {
            return (VisualizerType)(((int)t + 1) % 3);
        }
    }
}
