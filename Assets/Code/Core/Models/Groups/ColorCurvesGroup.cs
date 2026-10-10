using System;
using System.Collections.Generic;
using BH.Core.Extensions;
using BH.SDK.Models.PostProcessing;
using BH.SDK.Models.Values;
using UnityEngine;

namespace BH.Core.Models.Groups
{
    // A group of its own for CurvesGroup's reason (PostProcessingGroup must stay unmanaged). Keyed by the
    // keyframe's FRAME, so operations that move a key re-key it. Null becomes a shared neutral curve on the
    // way IN.

    /// <summary>
    /// Per-keyframe colour grading curves, keyed by frame, in the engine form the provider samples.
    /// </summary>
    public struct ColorCurvesGroup : IDisposable
    {
        private static readonly AnimationCurve NeutralMapping = BuildNeutral(true);
        private static readonly AnimationCurve NeutralOffset = BuildNeutral(false);

        private readonly Dictionary<int, AnimationCurve[]> _entries;

        public ColorCurvesGroup(int capacity)
        {
            _entries = new Dictionary<int, AnimationCurve[]>(capacity);
        }

        /// <summary> How many ColorCurves keyframes currently have curves resolved. </summary>
        public int Count => _entries.Count;

        /// <summary> One keyframe's eight curves, indexed by ColorCurveChannel. Never null, and
        /// never holding a null - a keyframe that authored nothing reads back as eight neutrals. </summary>
        public AnimationCurve[] Get(int frame)
            => _entries.TryGetValue(frame, out var curves) ? curves : null;

        /// <summary> The neutral every unauthored curve of this channel resolves to. </summary>
        public static AnimationCurve Neutral(ColorCurveChannel channel)
            => ColorCurveChannels.IsMapping(channel) ? NeutralMapping : NeutralOffset;

        public void Add(IReadOnlyList<ColorCurvesKey> keys)
        {
            if (keys == null) return;
            for (var i = 0; i < keys.Count; i++)
            {
                var key = keys[i];
                if (key != null) Set(key.Frame, key);
            }
        }

        public void Set(int frame, ColorCurvesKey key)
        {
            if (key == null)
            {
                Remove(frame);
                return;
            }

            if (!_entries.TryGetValue(frame, out var curves))
            {
                curves = new AnimationCurve[ColorCurveChannels.Count];
                _entries[frame] = curves;
            }

            curves[(int)ColorCurveChannel.Master] = Resolve(key.Master, ColorCurveChannel.Master);
            curves[(int)ColorCurveChannel.Red] = Resolve(key.Red, ColorCurveChannel.Red);
            curves[(int)ColorCurveChannel.Green] = Resolve(key.Green, ColorCurveChannel.Green);
            curves[(int)ColorCurveChannel.Blue] = Resolve(key.Blue, ColorCurveChannel.Blue);
            curves[(int)ColorCurveChannel.HueVsHue] = Resolve(key.HueVsHue, ColorCurveChannel.HueVsHue);
            curves[(int)ColorCurveChannel.HueVsSat] = Resolve(key.HueVsSat, ColorCurveChannel.HueVsSat);
            curves[(int)ColorCurveChannel.SatVsSat] = Resolve(key.SatVsSat, ColorCurveChannel.SatVsSat);
            curves[(int)ColorCurveChannel.LumVsSat] = Resolve(key.LumVsSat, ColorCurveChannel.LumVsSat);
        }

        /// <summary> Moves one keyframe's curves to another frame, for the editor's Move - the entry
        /// is addressed by frame, so a move that only touched the model would strand it. </summary>
        public void Move(int fromFrame, int toFrame)
        {
            if (fromFrame == toFrame) return;
            if (!_entries.Remove(fromFrame, out var curves)) return;
            _entries[toFrame] = curves;
        }

        public void Remove(int frame) => _entries.Remove(frame);

        public void Clear() => _entries.Clear();

        public void Dispose() => _entries?.Clear();

        // The wrap mode is OVERRIDDEN (see ColorCurvesKey): a colour curve is sampled on exactly 0..1, and
        // WrapMode.Default wraps a sample at the last key time to the first. CurveValue is shared with
        // effects.
        private static AnimationCurve Resolve(CurveValue value, ColorCurveChannel channel)
        {
            if (value?.KeyFrames == null || value.KeyFrames.Count == 0) return Neutral(channel);

            var curve = value.ToCurve();
            curve.preWrapMode = WrapMode.ClampForever;
            curve.postWrapMode = WrapMode.ClampForever;
            return curve;
        }

        private static AnimationCurve BuildNeutral(bool mapping)
        {
            var curve = mapping ? ColorCurvesKey.CreateIdentity() : ColorCurvesKey.CreateNeutral();
            return curve.ToCurve();
        }
    }
}
