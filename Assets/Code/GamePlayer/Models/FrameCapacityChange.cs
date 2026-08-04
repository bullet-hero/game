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
        public readonly bool Textures;
        public readonly bool Effects;
        public readonly bool Texts;
        public readonly bool Tracks;

        public bool Any => Instances || Textures || Effects || Texts || Tracks;

        public FrameCapacityChange(bool instances, bool textures, bool effects, bool texts, bool tracks)
        {
            Instances = instances;
            Textures = textures;
            Effects = effects;
            Texts = texts;
            Tracks = tracks;
        }

        public override string ToString() => $"instances:{Instances}, textures:{Textures}, " +
                                             $"effects:{Effects}, texts:{Texts}, tracks:{Tracks}";
    }
}
