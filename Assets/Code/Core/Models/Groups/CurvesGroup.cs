using System;
using System.Collections.Generic;
using BH.Core.Extensions;
using BH.Core.Utils;
using BH.SDK.Models.Data;
using BH.SDK.Models.Effects;
using BH.SDK.Models.Interfaces.Effects;
using BH.SDK.Models.Primitives;
using BH.SDK.Models.Values;
using UnityEngine;

namespace BH.Core.Models.Groups
{
    // A group of its own: EffectInstancesGroup goes into a job and must stay unmanaged, an AnimationCurve is
    // not. Each entry holds BOTH forms (SDK values edited and saved, Unity objects handed to the graph).

    /// <summary>
    /// Per-effect curves and gradient, keyed by EffectId, in both their authored (SDK) and engine
    /// (AnimationCurve/Gradient) forms.
    /// </summary>
    public struct CurvesGroup : IDisposable
    {
        private readonly Dictionary<EffectId, Entry> _entries;

        public CurvesGroup(int capacity)
        {
            _entries = new Dictionary<EffectId, Entry>(capacity);
        }

        /// <summary> How many effects currently carry curve or gradient content. </summary>
        public int Count => _entries.Count;

        /// <summary> One effect's curve content. The SDK halves may be null - an effect whose scale
        /// is a plain value has no curve at all, and that is ordinary. </summary>
        public readonly struct Entry
        {
            public readonly CurveValue ScaleXValue;
            public readonly CurveValue ScaleYValue;
            public readonly CurveValue AngleValue;
            public readonly GradientValue ColorValue;

            public readonly AnimationCurve ScaleX;
            public readonly AnimationCurve ScaleY;
            public readonly AnimationCurve Angle;
            public readonly Gradient Color;

            public Entry(CurveValue scaleX, CurveValue scaleY, CurveValue angle, GradientValue color)
            {
                ScaleXValue = scaleX;
                ScaleYValue = scaleY;
                AngleValue = angle;
                ColorValue = color;

                ScaleX = scaleX?.ToCurve();
                ScaleY = scaleY?.ToCurve();
                Angle = angle?.ToCurve();
                Color = color?.ToGradient();
            }
        }

        // Writes

        /// <summary> Pulls the curve content straight out of an authored EffectData. </summary>
        public void Set(EffectId effectId, EffectData effectData)
        {
            Extract(effectData, out var scaleX, out var scaleY, out var angle, out var color);
            Set(effectId, scaleX, scaleY, angle, color);
        }

        /// <summary> Writes curve content assembled by hand - the inframe path, which has no
        /// EffectData behind it. </summary>
        public void Set(EffectId effectId, CurveValue scaleX, CurveValue scaleY,
            CurveValue angle, GradientValue color)
            => _entries[effectId] = new Entry(scaleX, scaleY, angle, color);

        // An operation edits one sub-shape at a time, so it rewrites one part without knowing the other two.

        /// <summary> Rewrites just the scale curves, keeping the angle curve and the gradient. </summary>
        public void SetScaleCurves(EffectId effectId, CurveValue scaleX, CurveValue scaleY)
        {
            _entries.TryGetValue(effectId, out var entry);
            _entries[effectId] = new Entry(scaleX, scaleY, entry.AngleValue, entry.ColorValue);
        }

        /// <summary> Rewrites just the angle curve. </summary>
        public void SetAngleCurve(EffectId effectId, CurveValue angle)
        {
            _entries.TryGetValue(effectId, out var entry);
            _entries[effectId] = new Entry(entry.ScaleXValue, entry.ScaleYValue, angle, entry.ColorValue);
        }

        /// <summary> Rewrites just the gradient. </summary>
        public void SetColorGradient(EffectId effectId, GradientValue color)
        {
            _entries.TryGetValue(effectId, out var entry);
            _entries[effectId] = new Entry(entry.ScaleXValue, entry.ScaleYValue, entry.AngleValue, color);
        }

        public void Remove(EffectId effectId) => _entries.Remove(effectId);

        // Null-tolerant for the reason TextsGroup.Clear is, and it is the same one line of
        // LevelState.Dispose that reaches both: this group is disposed immediately after that one, so
        // fixing only Texts would have moved the crash rather than removed it.
        /// <summary> Drops every entry, e.g. on level unload. </summary>
        public void Clear() => _entries?.Clear();

        // Reads

        public bool TryGet(EffectId effectId, out Entry entry) => _entries.TryGetValue(effectId, out entry);
        public bool Contains(EffectId effectId) => _entries.ContainsKey(effectId);

        /// <summary> The engine curve behind one of EffectGameStatic's curve property indexes. False
        /// when the effect has no entry, or none for that property - both ordinary. </summary>
        public bool TryGetCurve(EffectId effectId, int propertyIndex, out AnimationCurve curve)
        {
            curve = null;
            if (!_entries.TryGetValue(effectId, out var entry)) return false;

            curve = propertyIndex switch
            {
                EffectGameStatic.Index_ScaleCurveX => entry.ScaleX,
                EffectGameStatic.Index_ScaleCurveY => entry.ScaleY,
                EffectGameStatic.Index_AngleCurve => entry.Angle,
                _ => null,
            };
            return curve != null;
        }

        /// <summary> The engine gradient. False when the effect has no entry or no gradient. </summary>
        public bool TryGetGradient(EffectId effectId, out Gradient gradient)
        {
            gradient = null;
            if (!_entries.TryGetValue(effectId, out var entry)) return false;

            gradient = entry.Color;
            return gradient != null;
        }

        // Content hash

        // EffectInstancesGroup versions a state by hashing its bytes; curves no longer live in them, so their
        // hash is folded back in (EffectState.curvesHash) or a curve edit would move no version.

        /// <summary> A content hash of one effect's curve set, for EffectState.curvesHash. </summary>
        public static uint GetContentHash(EffectData effectData)
        {
            Extract(effectData, out var scaleX, out var scaleY, out var angle, out var color);
            return GetContentHash(scaleX, scaleY, angle, color);
        }

        public static uint GetContentHash(CurveValue scaleX, CurveValue scaleY,
            CurveValue angle, GradientValue color)
            => unchecked((uint)HashCode.Combine(scaleX, scaleY, angle, color));

        /// <summary> The hash of whatever this effect currently holds - what an editor operation
        /// stamps into EffectState.curvesHash after a partial write. </summary>
        public uint GetContentHash(EffectId effectId)
        {
            _entries.TryGetValue(effectId, out var entry);
            return GetContentHash(entry.ScaleXValue, entry.ScaleYValue, entry.AngleValue, entry.ColorValue);
        }

        // Sub-shape extraction, for the editor: an operation edits one of the three polymorphic
        // sub-shapes and needs the curve out of the variant it was handed, without repeating the
        // type switch at every call site.

        public static void ExtractScale(IEffectScale scale, out CurveValue curveX, out CurveValue curveY)
        {
            switch (scale)
            {
                case EffectScaleCurvesOverLife overLife:
                    curveX = overLife.CurveX;
                    curveY = overLife.CurveY;
                    break;
                case EffectScaleCurvesBySpeed bySpeed:
                    curveX = bySpeed.CurveX;
                    curveY = bySpeed.CurveY;
                    break;
                default:
                    curveX = null;
                    curveY = null;
                    break;
            }
        }
        public static CurveValue ExtractAngle(IEffectAngle angle) => angle switch
        {
            EffectAngleCurvesOverLife overLife => overLife.Curve,
            EffectAngleCurvesBySpeed bySpeed => bySpeed.Curve,
            _ => null,
        };
        public static GradientValue ExtractColor(IEffectColor color) => color switch
        {
            EffectColorGradientOverLife overLife => overLife.Gradient,
            EffectColorGradientBySpeed bySpeed => bySpeed.Gradient,
            EffectColorGradientRandom random => random.Gradient,
            _ => null,
        };

        // Utils

        // Matched by concrete type, not the SDK discriminator enum: a rename then fails to compile instead of
        // silently returning null.
        private static void Extract(EffectData effectData, out CurveValue scaleX, out CurveValue scaleY,
            out CurveValue angle, out GradientValue color)
        {
            if (effectData == null)
            {
                scaleX = null;
                scaleY = null;
                angle = null;
                color = null;
                return;
            }

            ExtractScale(effectData.Scale, out scaleX, out scaleY);
            angle = ExtractAngle(effectData.Angle);
            color = ExtractColor(effectData.Color);
        }

        public void Dispose() => Clear();
    }
}
