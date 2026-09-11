using System.Runtime.CompilerServices;

namespace BH.Core.Utils
{
    // These numbers are part of what a level LOOKS like, not an implementation detail: a value's
    // random draw is addressed by (seed, frame, layer, start frame, TRACK, channel), so renumbering
    // a track silently reshuffles every random value on it in every existing level. The constants
    // below are therefore append-only.
    //
    // The bands are spaced so a whole family can grow without colliding with the next one, and the
    // effect band is computed rather than listed: an effect property already has an index in
    // EffectGameStatic (which the VFX graph itself is keyed by), so restating fifty of them here
    // would be a second list to keep in lockstep with the first. That band is the one place the
    // append-only rule is NOT enforced by this file: EffectGameStatic's Index_* constants are
    // grouped for readability and the author may renumber them, which reshuffles the random values
    // of effect resource fields - and only those - in levels authored before the change.
    //
    // The bands, written down because a new family must take the next FREE one rather than the one
    // that reads as its neighbour: 0x01 per-object, 0x02 camera, 0x03 post-processing, 0x04 audio,
    // 0x05 effect properties (computed), 0x06 the VFX graph seed, 0x07 player. The player band was
    // 0x04 until it was noticed sitting exactly on top of the audio one - identical track ids,
    // separated only by the two families drawing from different RandomSource shapes (Global's
    // layer 0 / frame 0 against ForTrack's layer and span start, and a span start is never below
    // FrameRules.MinFrame). That is an accident, not a design: give an audio track a global source,
    // or any future family a frame-0 anchor, and two unrelated tracks draw identical numbers with
    // nothing to report it. Renumbering the player band cost one corpus re-baseline because no
    // level had shipped; after release it would have been frozen. RandomTracksTests pins the
    // uniqueness so the next family cannot repeat it.

    /// <summary>
    /// Track ids every random-tagged value is drawn against - the "which field" part of a random key.
    /// </summary>
    public static class RandomTracks
    {
        // Per-object keyframe tracks

        public const int Object_Position = 0x0101;
        public const int Object_Rotation = 0x0102;
        public const int Object_Scale = 0x0103;
        public const int Object_Size = 0x0104;
        public const int Object_AnchorMin = 0x0105;
        public const int Object_AnchorMax = 0x0106;
        public const int Object_Pivot = 0x0107;
        public const int Object_ShapeColor = 0x0108;
        public const int Object_ShapeUV = 0x0109;
        public const int Object_TextColor = 0x010A;

        public const int Object_TextFontSize = 0x010B;
        // The two below are not keyframe tracks - nothing on them is authored. The text job draws
        // against them once per CHARACTER, with the keyframe frame pinned to 0, so which characters
        // hide behind the appearing mask is a property of the object rather than of the playhead.
        // Frame-dependent would mean the mask reshuffling every frame, which reads as noise instead
        // of as text resolving out of it.

        /// <summary> Per-character draw deciding whether a character is hidden. </summary>
        public const int Object_TextAppearingOrder = 0x010C;

        /// <summary> Per-character draw picking which mask character a hidden one shows. </summary>
        public const int Object_TextAppearingGlyph = 0x010D;

        // Level-global camera tracks

        public const int Camera_Position = 0x0201;
        public const int Camera_Rotation = 0x0202;
        public const int Camera_Zoom = 0x0203;
        public const int Camera_Pivot = 0x0204;
        public const int Camera_Shake = 0x0205;
        public const int Camera_Background = 0x0206;

        // Level-global player tracks - band 0x07, not the 0x04 the reading order suggests; see the
        // band map at the top of this file.

        public const int Player_Size = 0x0701;
        public const int Player_Speed = 0x0702;

        /// <summary> A checkpoint's respawn offset - the one player track that is not a keyframe,
        /// so its "keyframe frame" is the checkpoint's own. </summary>
        public const int Player_CheckpointPosition = 0x0703;

        // Level-global post-processing tracks - only the tagged sub-fields appear here; a plain
        // float like Bloom's intensity has nothing to draw.

        public const int PostProcessing_BloomColor = 0x0301;
        public const int PostProcessing_VignetteColor = 0x0302;
        public const int PostProcessing_VignetteCenter = 0x0303;
        public const int PostProcessing_LensDistortionMultiplier = 0x0304;
        public const int PostProcessing_LensDistortionCenter = 0x0305;
        public const int PostProcessing_LiftColor = 0x0306;
        public const int PostProcessing_GammaColor = 0x0307;
        public const int PostProcessing_GainColor = 0x0308;
        public const int PostProcessing_ShadowsColor = 0x0309;
        public const int PostProcessing_MidtonesColor = 0x030A;
        public const int PostProcessing_HighlightsColor = 0x030B;
        public const int PostProcessing_ShadowLimits = 0x030C;
        public const int PostProcessing_HighlightLimits = 0x030D;

        // Audio track keyframes

        public const int Audio_Volume = 0x0401;
        public const int Audio_StereoPan = 0x0402;

        // Effect resource fields

        /// <summary> The seed a VFX graph itself runs on - not a field of any effect resource, which
        /// is why it sits in its own band rather than inside the computed one below. </summary>
        public const int Effect_Graph = 0x0600;

        private const int EffectBase = 0x0500;

        /// <summary> Track for one effect property, keyed by its EffectGameStatic.Index_ constant. </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static int Effect(int propertyIndex) => EffectBase + propertyIndex;
    }
}