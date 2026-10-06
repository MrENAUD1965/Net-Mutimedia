using System;

namespace Android_Multimedia
{
    // Minimal interface for visualizer views so AudioVisualizer can target multiple implementations
    public interface IVisualizer
    {
        // newLevels: values in 0..1 representing band magnitudes
        void UpdateLevels(float[]? newLevels);
    }
}
