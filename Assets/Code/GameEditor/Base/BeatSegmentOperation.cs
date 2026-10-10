using BH.Core;
using BH.GameEditor.Utils;
using BH.GameEditor.Values;
using BH.SDK.Models;
using BH.SDK.Models.Events;
using BH.SDK.Rules;

namespace BH.GameEditor.Base
{
    /// <summary>
    /// One field of one <see cref="BeatSegment"/>, addressed by StartFrame (<see cref="BeatSegmentUtils"/>).
    /// A missing segment makes it a no-op both ways: an undo can replay against a level that lost it.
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
