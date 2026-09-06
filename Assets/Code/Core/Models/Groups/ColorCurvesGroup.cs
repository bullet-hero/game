using System;
using System.Collections.Generic;
using BH.Core.Extensions;
using BH.SDK.Models.PostProcessing;
using BH.SDK.Models.Values;
using UnityEngine;

namespace BH.Core.Models.Groups
{
    // Where a ColorCurves keyframe's eight curves live, and it is a group of its own for exactly
    // CurvesGroup's reason: BuildPostProcessingJob takes PostProcessingGroup as a field, so that
    // group has to stay unmanaged, and an AnimationCurve is not. LevelState never enters a job, so
    // it carries this one at no cost. ColorCurvesKeyState therefore kept only frame/time/ease/active
    // - the numbers the blend is computed FROM - and holds no curve data at all.
    //
    // Keyed by the keyframe's own FRAME, which is legal because PostProcessingEvents.ColorCurveses
    // is RuleCollectionUnique(Frame) and the runtime mirror is a NativeSortedList keyed the same
    // way. Moving a keyframe therefore moves its entry, which is why the editor operations that can
    // move one re-key this too rather than leaving the frame behind.
    //
    // NULL IS RESOLVED ON THE WAY IN, not on the way out: an unauthored curve is stored as the
    // shared neutral for its channel, so nothing downstream ever branches on null and no per-entry
    // neutral is allocated. The two shared curves are never mutated - they are read by Evaluate and
    // by nothing else - and handing the same instance to every entry is what makes a level with no
    // grading cost eight references rather than eight curves per keyframe.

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

        // The wrap mode is OVERRIDDEN rather than carried over, and ColorCurvesKey's own header is
        // where the reasoning lives: a colour curve is sampled on exactly 0..1 and nothing asks what
        // lies outside, while WrapMode.Default answers a sample at exactly the last key time by
        // wrapping to the first. The curve editor still shows the field, because CurveValue is
        // shared with effects, where both modes mean something.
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
