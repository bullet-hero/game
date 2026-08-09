using System.Runtime.CompilerServices;

namespace BH.Core.Models
{
    // What an author can actually point at. The whole reason randomness is addressed by (layer,
    // start frame) rather than by ObjectId is that an id is invisible in the editor and unstable
    // across a copy/paste - an author who wants a specific roll back has no way to ask for it. A
    // layer and a start frame are two numbers they type themselves, so a run is reproducible by
    // reproducing the layout, which is the point.
    //
    // The layer is the EFFECTIVE one (own plus every ancestor's), which is what an author actually
    // sees an object drawn at and what makes two children of different parents differ even when
    // both carry the same local number. It follows that reparenting a subtree rerolls it - a
    // reparent moves the whole thing in draw order, so its randomness moving with it is consistent
    // rather than surprising.
    //
    // The remaining consequence is deliberate and worth knowing: two objects sharing an effective
    // layer AND a start frame draw the same numbers from the same track. Layer is already almost
    // unique in practice (it IS the draw order), and separating them is one keystroke.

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
