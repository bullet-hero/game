namespace BH.GamePlayer.Models
{
    /// <summary>
    /// Which per-frame buffer families were actually reallocated by an EnsureCapacity call. Anything
    /// holding a copy of those native containers (rather than reading them through a ref every call)
    /// has to rebind - RenderInstancesSystem is the one place in the codebase that does that.
    /// </summary>
    public readonly struct FrameCapacityChange
    {
        public readonly bool Instances;
        public readonly bool ShapesOpaque;
        public readonly bool ShapesTransparent;
        public readonly bool Effects;
        public readonly bool Texts;
        public readonly bool Tracks;

        // The two shape pools share one dense index space, so growing EITHER of them reallocates the
        // per-shape frame buffers and shifts where the transparent range starts. Consumers that care
        // about "did the shape buffers move" must test Shapes, not one half - testing ShapesOpaque
        // alone would leave RenderInstancesSystem reading freed memory after a transparent-only grow.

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
