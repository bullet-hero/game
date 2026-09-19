using System.Collections.Generic;
using BH.Core.Models;
using BH.Core.Models.KeyStates;
using BH.SDK.Models.Enums;
using BH.SDK.Models.Enums.Values;
using BH.SDK.Models.Objects;
using BH.SDK.Models.Primitives;
using Unity.Collections;
using Unity.Mathematics;

namespace BH.Core.Utils
{
    /// <summary>
    /// Decides which render path a <see cref="ShapeObject"/> takes when its
    /// <see cref="ShaderType"/> is <see cref="ShaderType.Auto"/>.
    /// </summary>
    public static class ShapeShaderResolver
    {
        // The contract is one sentence: Auto NEVER changes how a level looks. An object goes opaque
        // only when every alpha it can possibly resolve to is exactly 1, and anything this function
        // cannot prove is treated as transparent. Being wrong towards transparent costs performance;
        // being wrong towards opaque silently makes an authored fade solid, which is a content bug the
        // author has no way to explain.
        //
        // Almost everything is decidable without running a frame: a literal colour carries its own
        // alpha, a RandomMinMax carries both ends, and even a ThemeRef is decidable because the themes
        // are authored data too - the slot's alpha is checked across EVERY theme the level can switch
        // to, not just the active one. The single genuinely undecidable input is the texture's own
        // alpha, which is why textureOpaque comes in from outside.
        //
        // Two conditions are easy to miss and both would break the contract:
        //   - a non-empty UV track. _BaseMap_ST is fully overridden per instance by
        //     FrameMath.GetGlobalUV, so a UV keyframe lets the shape sample anywhere in the atlas,
        //     including a neighbouring cell's transparent padding.
        //   - an empty colour track is OPAQUE, not unknown. Empty keyframe collections are valid data
        //     project-wide and mean "use defaults", and the default colour's alpha is 1.

        /// <summary> Resolves the authored ShaderType into the opaque/transparent decision. </summary>
        public static bool ResolveOpaque(ShapeObject shapeObject, bool textureOpaque,
            in NativeHashMap<ThemeId, ThemeMatrix> themes)
        {
            if (shapeObject == null) return false;

            switch (shapeObject.ShaderType)
            {
                case ShaderType.Opaque: return true;
                case ShaderType.Transparent: return false;
            }

            if (!textureOpaque) return false;
            if (shapeObject.UVs != null && shapeObject.UVs.Count > 0) return false;

            return AreColorsOpaque(shapeObject.Colors, themes);
        }

        private static bool AreColorsOpaque(IReadOnlyList<BH.SDK.Models.Interfaces.Keyframes.IColor4X4Key> colors,
            in NativeHashMap<ThemeId, ThemeMatrix> themes)
        {
            if (colors == null || colors.Count == 0) return true;

            for (var i = 0; i < colors.Count; i++)
            {
                var key = colors[i];
                if (key == null) return false;

                var state = new Color4X4KeyState(key, 1);
                if (!IsCornerOpaque(state.typeBL, state.valueBL1, state.valueBL2, state.additionalBL, themes)) return false;
                if (!IsCornerOpaque(state.typeBR, state.valueBR1, state.valueBR2, state.additionalBR, themes)) return false;
                if (!IsCornerOpaque(state.typeTL, state.valueTL1, state.valueTL2, state.additionalTL, themes)) return false;
                if (!IsCornerOpaque(state.typeTR, state.valueTR1, state.valueTR2, state.additionalTR, themes)) return false;
            }
            return true;
        }

        private static bool IsCornerOpaque(ColorType type, float4 value1, float4 value2, int additional,
            in NativeHashMap<ThemeId, ThemeMatrix> themes)
        {
            switch (type)
            {
                case ColorType.Value:
                    return IsOpaque(value1.w);

                case ColorType.RandomMinMax:
                case ColorType.RandomMinMaxUniform:
                    // Both ends, because any draw between them is possible and only a range that is
                    // opaque at both ends is opaque for every roll. The uniform form draws from the
                    // same two ends - sharing one roll narrows WHICH colours can come out, never
                    // which alphas - so the two answer this identically.
                    return IsOpaque(value1.w) && IsOpaque(value2.w);

                case ColorType.ThemeRef:
                    return IsThemeSlotOpaque(additional, themes);

                default:
                    // A colour kind this function has not been taught about is not proof of anything.
                    return false;
            }
        }

        // Every reachable theme, not the active one: ThemeKeyframe can switch themes mid-level, so an
        // object opaque under one theme and translucent under another must be transparent throughout -
        // the pool it lives in is fixed for its whole lifetime.
        private static bool IsThemeSlotOpaque(int slot, in NativeHashMap<ThemeId, ThemeMatrix> themes)
        {
            if (!themes.IsCreated || themes.IsEmpty) return false;
            if (slot < 0 || slot >= ThemeMatrix.Length) return false;

            foreach (var pair in themes)
            {
                var matrix = pair.Value;
                if (!IsOpaque(matrix[slot].w)) return false;
            }
            return true;
        }

        // Exactly 1, within float noise. No tolerance band on purpose: "almost opaque" is a value the
        // author typed, and rounding it up is precisely the silent appearance change Auto must not do.
        private static bool IsOpaque(float alpha) => alpha >= 1f - 1e-5f;
    }
}
