using System;
using BH.SDK.Models.Hints;
using Unity.Mathematics;

namespace BH.GamePlayer.Models
{
    /// <summary>
    /// How many slots every per-frame buffer family holds. Each family has its own capacity on
    /// purpose: instance slots are a few hundred bytes of native memory each, while an effect or a
    /// text slot also owns a real GameObject (VFX graph instance / UniTextWorld), so growing them
    /// in lockstep with the instance count would instantiate thousands of objects nobody needs.
    /// </summary>
    [Serializable]
#if BH_NO_CHECKS
    [Unity.IL2CPP.CompilerServices.Il2CppSetOption(Unity.IL2CPP.CompilerServices.Option.NullChecks, false)]
    [Unity.IL2CPP.CompilerServices.Il2CppSetOption(Unity.IL2CPP.CompilerServices.Option.ArrayBoundsChecks, false)]
#endif
    public struct FrameCapacities : IEquatable<FrameCapacities>
    {
        public int Instances;

        // Shapes are two families rather than one because they render through two entity pools with
        // different archetypes - the transparent one carries Entities Graphics' DepthSorted_Tag, the
        // opaque one deliberately does not - and an archetype is fixed when its prototype is created.
        // A shape therefore cannot move between pools at runtime, only be assigned to one at build
        // time, which means neither pool can lend the other a slot and each has to be sized alone.
        //
        // ShapesTotal is the size of the SHARED dense index space the two pools partition: opaque
        // occupies [0, ShapesOpaque) and transparent [ShapesOpaque, ShapesTotal). Anything sizing a
        // per-shape frame buffer wants ShapesTotal, not either half.

        public int ShapesOpaque;
        public int ShapesTransparent;
        public int Effects;
        public int Texts;
        public int Tracks;

        /// <summary> Combined size of the shape index space both pools live in. </summary>
        public readonly int ShapesTotal => ShapesOpaque + ShapesTransparent;

        // Frame index 0 is the reserved camera slot (see FrameIndex.Reserved), so a usable frame
        // needs at least one slot on top of it. Everything else needs at least one slot to be
        // indexable at all - a zero-length buffer would make the capacity math degenerate.
        public static readonly FrameCapacities Min = new(2, 1, 1, 1, 1, 1);

        public FrameCapacities(int instances, int shapesOpaque, int shapesTransparent,
            int effects, int texts, int tracks)
        {
            Instances = instances;
            ShapesOpaque = shapesOpaque;
            ShapesTransparent = shapesTransparent;
            Effects = effects;
            Texts = texts;
            Tracks = tracks;
        }

        /// <summary> Reads a level's advisory capacity hint. Null (an old level, or one written by a
        /// tool that doesn't know the field) reads as all zeroes - see LevelHints.Limits. </summary>
        public static FrameCapacities FromHint(LimitHints hint) => hint == null
            ? default
            : new FrameCapacities(hint.Instances, hint.ShapesOpaque, hint.ShapesTransparent,
                hint.Effects, hint.Texts, hint.Tracks);

        public readonly LimitHints ToHint() =>
            new(Instances, ShapesOpaque, ShapesTransparent, Effects, Texts, Tracks);

        public static FrameCapacities operator +(FrameCapacities a, FrameCapacities b) => new(
            a.Instances + b.Instances,
            a.ShapesOpaque + b.ShapesOpaque,
            a.ShapesTransparent + b.ShapesTransparent,
            a.Effects + b.Effects,
            a.Texts + b.Texts,
            a.Tracks + b.Tracks);

        public static FrameCapacities Max(FrameCapacities a, FrameCapacities b) => new(
            math.max(a.Instances, b.Instances),
            math.max(a.ShapesOpaque, b.ShapesOpaque),
            math.max(a.ShapesTransparent, b.ShapesTransparent),
            math.max(a.Effects, b.Effects),
            math.max(a.Texts, b.Texts),
            math.max(a.Tracks, b.Tracks));

        public static FrameCapacities Clamp(FrameCapacities value, FrameCapacities min, FrameCapacities max) => new(
            math.clamp(value.Instances, min.Instances, math.max(min.Instances, max.Instances)),
            math.clamp(value.ShapesOpaque, min.ShapesOpaque, math.max(min.ShapesOpaque, max.ShapesOpaque)),
            math.clamp(value.ShapesTransparent, min.ShapesTransparent, math.max(min.ShapesTransparent, max.ShapesTransparent)),
            math.clamp(value.Effects, min.Effects, math.max(min.Effects, max.Effects)),
            math.clamp(value.Texts, min.Texts, math.max(min.Texts, max.Texts)),
            math.clamp(value.Tracks, min.Tracks, math.max(min.Tracks, max.Tracks)));

        public static FrameCapacities Scale(FrameCapacities value, float factor) => new(
            ScaleComponent(value.Instances, factor),
            ScaleComponent(value.ShapesOpaque, factor),
            ScaleComponent(value.ShapesTransparent, factor),
            ScaleComponent(value.Effects, factor),
            ScaleComponent(value.Texts, factor),
            ScaleComponent(value.Tracks, factor));

        private static int ScaleComponent(int value, float factor)
        {
            // Never scale below the input - a factor <= 1 (or an int overflow on a huge demand)
            // would otherwise turn "grow" into "shrink" and loop the reallocation forever.
            var scaled = (long)math.ceil(value * (double)factor);
            return (int)math.clamp(scaled, value, int.MaxValue);
        }

        /// <summary> Is any single family bigger here than in <paramref name="other"/>? </summary>
        public readonly bool AnyGreater(FrameCapacities other) => Instances > other.Instances
                                                         || ShapesOpaque > other.ShapesOpaque
                                                         || ShapesTransparent > other.ShapesTransparent
                                                         || Effects > other.Effects
                                                         || Texts > other.Texts
                                                         || Tracks > other.Tracks;

        public readonly long GetTotalBytes(FrameCapacities bytesPerElement) =>
            (long)Instances * bytesPerElement.Instances
            + (long)ShapesOpaque * bytesPerElement.ShapesOpaque
            + (long)ShapesTransparent * bytesPerElement.ShapesTransparent
            + (long)Effects * bytesPerElement.Effects
            + (long)Texts * bytesPerElement.Texts
            + (long)Tracks * bytesPerElement.Tracks;

        public readonly bool Equals(FrameCapacities other) => Instances == other.Instances
                                                      && ShapesOpaque == other.ShapesOpaque
                                                      && ShapesTransparent == other.ShapesTransparent
                                                      && Effects == other.Effects
                                                      && Texts == other.Texts
                                                      && Tracks == other.Tracks;
        public override readonly bool Equals(object obj) => obj is FrameCapacities other && Equals(other);
        public override readonly int GetHashCode() => HashCode.Combine(Instances, ShapesOpaque,
            ShapesTransparent, Effects, Texts, Tracks);

        public static bool operator ==(FrameCapacities a, FrameCapacities b) => a.Equals(b);
        public static bool operator !=(FrameCapacities a, FrameCapacities b) => !a.Equals(b);

        public override readonly string ToString() =>
            $"instances:{Instances}, shapes_opaque:{ShapesOpaque}, " +
            $"shapes_transparent:{ShapesTransparent}, effects:{Effects}, " +
            $"texts:{Texts}, tracks:{Tracks}";
    }
}
