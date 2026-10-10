using System;
using System.Collections.Generic;
using BH.GameEditor.Base;
using BH.SDK.Models.Interfaces;
using BH.Services.GameEditor.Utils;

namespace BH.Services.GameEditor.InspectorKey.Tracks
{
    // Gathering SKIPS a target it cannot resolve (a selection outlives its key after an Undo or a Move).
    // Fanning out builds a FRESH keyframe per target: a shared one would collapse every key onto one Frame.
    // Docs/Editor/INSPECTOR.md, "KeyTrackMultiEdit".

    public static class KeyTrackMultiEdit
    {
        /// <summary> Binary search over a track's frame-sorted keyframe list. </summary>
        public static int FindIndexByFrame<TKey>(List<TKey> list, int frame) where TKey : IFrame
        {
            if (list == null) return -1;

            var lo = 0;
            var hi = list.Count - 1;
            while (lo <= hi)
            {
                var mid = (lo + hi) / 2;
                var midFrame = list[mid].Frame;
                if (midFrame == frame) return mid;
                if (midFrame < frame) lo = mid + 1;
                else hi = mid - 1;
            }
            return -1;
        }

        /// <summary>
        /// Resolves <paramref name="frames"/> against one level-global track, dropping any that no
        /// longer exist. <paramref name="outFrames"/> and <paramref name="outKeys"/> come back the
        /// same length and in step.
        /// </summary>
        public static void Collect<TKey>(List<TKey> list, IReadOnlyList<int> frames,
            List<int> outFrames, List<TKey> outKeys) where TKey : IFrame
        {
            outFrames.Clear();
            outKeys.Clear();
            if (list == null || frames == null) return;

            for (var i = 0; i < frames.Count; i++)
            {
                var index = FindIndexByFrame(list, frames[i]);
                if (index < 0) continue;
                outFrames.Add(frames[i]);
                outKeys.Add(list[index]);
            }
        }

        /// <summary>
        /// Resolves <paramref name="targets"/> against a per-owner track, dropping any that no
        /// longer exist. <paramref name="outTargets"/> and <paramref name="outKeys"/> come back the
        /// same length and in step.
        /// </summary>
        public static void Collect<TTarget, TKey>(IReadOnlyList<TTarget> targets,
            Func<TTarget, List<TKey>> selectList, Func<TTarget, int> selectFrame,
            List<TTarget> outTargets, List<TKey> outKeys) where TKey : IFrame
        {
            outTargets.Clear();
            outKeys.Clear();
            if (targets == null) return;

            for (var i = 0; i < targets.Count; i++)
            {
                var list = selectList(targets[i]);
                var index = FindIndexByFrame(list, selectFrame(targets[i]));
                if (index < 0) continue;
                outTargets.Add(targets[i]);
                outKeys.Add(list[index]);
            }
        }

        // ==================== Fan-out ====================

        /// <summary> One level-global value edit per bound frame, added to a shared undo step. </summary>
        public static void AddEventEdits(GroupBuilder builder, Type operationType,
            IReadOnlyList<int> frames, Func<int, IFrame> build)
        {
            for (var i = 0; i < frames.Count; i++)
            {
                var operation = (ILevelKeyframeValueOperation)builder.Add(operationType);
                operation.Init(frames[i], build(frames[i]));
            }
        }
        public static void AddEventEdits<TOperation>(GroupBuilder builder,
            IReadOnlyList<int> frames, Func<int, IFrame> build)
            where TOperation : LevelEditorOperation, ILevelKeyframeValueOperation
        {
            for (var i = 0; i < frames.Count; i++)
                builder.Add<TOperation>().Init(frames[i], build(frames[i]));
        }

        /// <summary> One per-object value edit per bound target, added to a shared undo step. </summary>
        public static void AddObjectEdits(GroupBuilder builder, Type operationType,
            IReadOnlyList<ObjectKeyTarget> targets, Func<ObjectKeyTarget, IKeyframe> build)
        {
            for (var i = 0; i < targets.Count; i++)
            {
                var operation = (IKeyframeValueOperation)builder.Add(operationType);
                operation.Init(targets[i].ObjectId, targets[i].Frame, build(targets[i]));
            }
        }

        /// <summary> One per-track value edit per bound target, added to a shared undo step. </summary>
        public static void AddAudioEdits(GroupBuilder builder, Type operationType,
            IReadOnlyList<AudioKeyTarget> targets, Func<AudioKeyTarget, IKeyframe> build)
        {
            for (var i = 0; i < targets.Count; i++)
            {
                var operation = (IAudioKeyframeValueOperation)builder.Add(operationType);
                operation.Init(targets[i].AudioId, targets[i].Frame, build(targets[i]));
            }
        }
    }
}
