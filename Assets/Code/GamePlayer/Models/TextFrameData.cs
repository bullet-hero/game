using BH.Core.Models;
using BH.SDK.Models.Enums.Text;
using BH.SDK.Models.Primitives.Resources;
using Unity.Mathematics;

namespace BH.GamePlayer.Models
{
    public struct TextFrameData
    {
        public float4 Color;
        public FontResourceId FontResourceId;

        // Always BOTH edges, never a size plus two optional bounds. A plain key resolves to a
        // zero-width band, so the two members below are meaningful whatever AutoSize says and
        // nothing downstream has to branch to read the size being drawn - it is FontSizeMax either
        // way (auto sizing only ever shrinks from the ceiling, never grows past it).

        /// <summary> Whether the renderer fits the text into the band or just draws at its ceiling. </summary>
        public bool AutoSize;

        /// <summary> Floor of the band; equal to <see cref="FontSizeMax"/> when AutoSize is off. </summary>
        public float FontSizeMin;

        /// <summary> Size the text is drawn at while it fits, and what auto sizing starts down from. </summary>
        public float FontSizeMax;

        public bool WordWrap;
        public TextObjectHorizontalAlignment HorizontalAlignment;
        public TextObjectVerticalAlignment VerticalAlignment;

        /// <summary> Fraction of the text written this frame. </summary>
        public float Fillment;

        /// <summary> Fraction of the characters hidden behind the mask this frame. </summary>
        public float Appearing;

        public TextFillDirection FillDirection;
        public TextAppearingMode AppearingMode;

        // Carried per text rather than derived where it is used, because only BuildInstancesJob can
        // build it: the effective layer needs the parent chain (LayerMath.GetGlobalLayer over the
        // model's Id2ParentId), and TextComposeJob has no access to the model at all. Same shape as
        // EffectControlData.RandomSeed reaching EffectsProvider - the frame carries the key, not the
        // means to compute it.

        /// <summary> The object's random key material, for the per-character appearing draws. </summary>
        public RandomSource Random;
    }
}