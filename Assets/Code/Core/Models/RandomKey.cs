using System.Runtime.CompilerServices;
using BH.Shared.Utils;

namespace BH.Core.Models
{
    // Channels give one value several independent draws (x/y, colour components, radius/angle). A channel is
    // NOT a counter: nothing advances. Ranges are per-track; Radius/Angle may reuse 0/1 (X/Y never runs with
    // it).

    /// <summary>
    /// A fully addressed random draw: a <see cref="RandomSource"/> plus which track and which
    /// keyframe frame. Resolve one value out of it with <see cref="Next"/>.
    /// </summary>
    public readonly struct RandomKey
    {
        public readonly uint Seed;
        public readonly int Layer;
        public readonly int StartFrame;
        public readonly int Track;
        public readonly int Frame;

        public RandomKey(in RandomSource source, int track, int frame)
        {
            Seed = source.Seed;
            Layer = source.Layer;
            StartFrame = source.StartFrame;
            Track = track;
            Frame = frame;
        }

        /// <summary> Same key, different field. </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public RandomKey WithTrack(int track) => new(new RandomSource(Seed, Layer, StartFrame), track, Frame);

        /// <summary> Uniform in [0, 1). </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public float Next(int channel) => HashRandom.ToFloat01(NextUInt(channel));

        /// <summary> Uniform in [-1, 1). </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public float NextM11(int channel) => HashRandom.ToFloatM11(NextUInt(channel));

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public uint NextUInt(int channel) => HashRandom.Hash(Seed, Frame, Layer, StartFrame, Track, channel);
    }
}
