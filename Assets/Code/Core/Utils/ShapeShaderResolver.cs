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
        // Auto NEVER changes how a level looks: opaque only when every alpha provably resolves to 1, anything
        // unproven is transparent. Contract in full: SHAPE_GEOMETRY.md (Docs), "The render path".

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
                case ColorType.RandomLerp:
                    // Both ends: only a range opaque at both is opaque for every roll. The uniform (Lerp)
                    // form draws from the same two ends - it narrows WHICH colours come out, never which
                    // alphas.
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
