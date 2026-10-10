namespace BH.GamePlayer.Models
{
    /// <summary>
    /// Which per-frame buffer families an EnsureCapacity call reallocated. A holder of copies of those native
    /// containers must rebind - RenderInstancesSystem is the one place that does.
    /// </summary>
    public readonly struct FrameCapacityChange
    {
        public readonly bool Instances;
        public readonly bool ShapesOpaque;
        public readonly bool ShapesTransparent;
        public readonly bool Effects;
        public readonly bool Texts;
        public readonly bool Tracks;

        // The shape pools share one index space, so growing EITHER reallocates the per-shape buffers: test
        // Shapes, not ShapesOpaque alone, or RenderInstancesSystem reads freed memory after a transparent
        // grow.

        /// <summary> Did either shape pool move? </summary>
        public bool Shapes => ShapesOpaque || ShapesTransparent;

        public bool Any => Instances || Shapes || Effects || Texts || Tracks;

        public FrameCapacityChange(bool instances, bool shapesOpaque, bool shapesTransparent,
            bool effects, bool texts, bool tracks)
        {
            Instances = instances;
            ShapesOpaque = shapesOpaque;
            ShapesTransparent = shapesTransparent;
            Effects = effects;
            Texts = texts;
            Tracks = tracks;
        }

        public override string ToString() =>
            $"instances:{Instances}, shapes_opaque:{ShapesOpaque}, " +
            $"shapes_transparent:{ShapesTransparent}, effects:{Effects}, " +
            $"texts:{Texts}, tracks:{Tracks}";
    }
}
