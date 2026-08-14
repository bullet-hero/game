using BH.Core.Models;
using BH.SDK.Models.Enums.Text;
using BH.SDK.Models.Primitives.Resources;
using Unity.Mathematics;

namespace BH.GamePlayer.Models
{
    public struct TextFrameData
    {
        public float4 Color;
        public float FontSize;
        public FontResourceId FontResourceId;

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
