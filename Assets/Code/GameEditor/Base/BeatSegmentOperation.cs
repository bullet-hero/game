using BH.Core;
using BH.GameEditor.Utils;
using BH.GameEditor.Values;
using BH.SDK.Models;
using BH.SDK.Models.Events;
using BH.SDK.Rules;

namespace BH.GameEditor.Base
{
    /// <summary>
    /// One field of one <see cref="BeatSegment"/> - the beat-grid counterpart of
    /// <see cref="AudioTrackFieldOperation{TValue}"/>, minus its LevelState half: beat segments are
    /// editor-only data and never make it into <see cref="LevelState"/> at all (same as
    /// GameEvents.Markers, see OpGameKeyMarker), so there is no runtime mirror to keep in lockstep.
    ///
    /// The segment is addressed by its StartFrame - see <see cref="BeatSegmentUtils"/> for why that
    /// is an identity rather than a coordinate. A segment that isn't there any more makes the
    /// operation a no-op in both directions rather than a crash: an undo stack can legitimately be
    /// replayed against a level whose segment was since removed by an operation below it.
    /// </summary>
    public abstract class BeatSegmentOperation<TValue> : LevelEditorOperation
    {
        /// <summary> Which segment - its own span's start frame. </summary>
        public int StartFrame;
        public TValue Value;

        private OperationValueCached<TValue> _cachedValue;

        public virtual void Init(int startFrame, TValue value)
        {
            StartFrame = startFrame;
            Value = value;
        }
        public override void Reset()
        {
            StartFrame = FrameRules.NoFrame;
            Value = default;
            _cachedValue.Reset();
        }

        public override void Redo(Level level, LevelMeta meta, ref LevelState levelState)
        {
            if (!BeatSegmentUtils.TryFind(level.Game.Events.Beats, StartFrame, out var segment)) return;

            _cachedValue.Set(GetValue(segment)); // save
            SetValue(segment, Value);
        }
        public override void Undo(Level level, LevelMeta meta, ref LevelState levelState)
        {
            if (!_cachedValue.Initialized) return;
            if (!BeatSegmentUtils.TryFind(level.Game.Events.Beats, StartFrame, out var segment)) return;

            SetValue(segment, _cachedValue.Get()); // return
        }

        protected abstract TValue GetValue(BeatSegment segment);
        protected abstract void SetValue(BeatSegment segment, TValue value);
    }
}
