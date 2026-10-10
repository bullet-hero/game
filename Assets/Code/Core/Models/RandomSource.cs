using System.Runtime.CompilerServices;

namespace BH.Core.Models
{
    // Addressed by (effective layer, start frame), not ObjectId (invisible in the editor, unstable across
    // paste): reparenting rerolls a subtree, and two objects sharing both draw the same numbers, by design.

    /// <summary>
    /// The per-object/per-track half of a random key: everything that stays constant for one
    /// object or audio track across the whole level.
    /// </summary>
    public readonly struct RandomSource
    {
        public readonly uint Seed;

        /// <summary> Effective layer - the object's own plus every ancestor's, as computed by
        /// <see cref="Utils.LayerMath.GetGlobalLayer(SDK.Models.Primitives.ObjectId, in Unity.Collections.NativeHashMap{SDK.Models.Primitives.ObjectId, SDK.Models.Primitives.ObjectId}, in Unity.Collections.NativeHashMap{SDK.Models.Primitives.ObjectId, float})"/>. </summary>
        public readonly int Layer;

        public readonly int StartFrame;

        public RandomSource(uint seed, int layer, int startFrame)
        {
            Seed = seed;
            Layer = layer;
            StartFrame = startFrame;
        }

        /// <summary> For a RectObject and its subtypes - its effective layer plus its span start. </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static RandomSource ForObject(uint seed, int layer, int startFrame) => new(seed, layer, startFrame);

        /// <summary> For an audio track - LevelTrack.AudioLayer plus its span's start. </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static RandomSource ForTrack(uint seed, int audioLayer, int startFrame) => new(seed, audioLayer, startFrame);

        /// <summary> For level-global event tracks (camera, post-processing, background), which have
        /// neither a layer nor a start frame - the track id alone separates them, and a frame is
        /// unique within one track. </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static RandomSource Global(uint seed) => new(seed, 0, 0);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public RandomKey Key(int track, int frame) => new(this, track, frame);
    }
}
