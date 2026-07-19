using BH.Core;
using BH.GameEditor.Values;
using BH.SDK.Models;
using BH.SDK.Models.Audio;
using BH.SDK.Models.Primitives;

namespace BH.GameEditor.Base
{
    /// <summary>
    /// LevelTrack counterpart of EditObjectOperation&lt;TValue, TObject&gt; - same
    /// ActiveLevel/ActiveState dual-target shape (a field that only lives on the SDK model, e.g.
    /// AudioLayer, overrides ActiveLevel only; one with a runtime mirror, e.g. an effect group,
    /// overrides both). Level.Audio.Tracks is a Dictionary&lt;AudioId, LevelTrack&gt;, so the
    /// lookup is a plain indexer, same as Level.Game.Objects.
    /// </summary>
    public abstract class AudioTrackFieldOperation<TValue> : LevelEditorOperation
    {
        public AudioId AudioId;
        public TValue Value;

        private OperationValueCached<TValue> _cachedValueLevel;
        private OperationValueCached<TValue> _cachedValueLevelState;

        public virtual void Init(AudioId audioId, TValue value)
        {
            AudioId = audioId;
            Value = value;
        }
        public override void Reset()
        {
            AudioId = AudioId.Null;
            Value = default;

            _cachedValueLevel.Reset();
            _cachedValueLevelState.Reset();
        }

        public override void Redo(Level level, LevelMeta meta, ref LevelState levelState)
        {
            if (ActiveLevel) Redo(level);
            if (ActiveState) Redo(ref levelState);
        }
        public override void Undo(Level level, LevelMeta meta, ref LevelState levelState)
        {
            if (ActiveLevel) Undo(level);
            if (ActiveState) Undo(ref levelState);
        }

        public void Redo(Level level)
        {
            var track = level.Audio.Tracks[AudioId];
            var value = GetValue(track);
            _cachedValueLevel.Set(value); // save
            SetValue(track, Value);
        }
        public void Undo(Level level)
        {
            var track = level.Audio.Tracks[AudioId];
            SetValue(track, _cachedValueLevel.Get()); // return
        }

        public virtual bool ActiveLevel => false;
        protected virtual TValue GetValue(LevelTrack track) => throw new NotImplementedOperation();
        protected virtual void SetValue(LevelTrack track, TValue value) => throw new NotImplementedOperation();

        public void Redo(ref LevelState levelState)
        {
            var value = GetValue(ref levelState);
            _cachedValueLevelState.Set(value); // save
            SetValue(ref levelState, Value);
        }
        public void Undo(ref LevelState levelState)
        {
            SetValue(ref levelState, _cachedValueLevelState.Get()); // return
        }

        public virtual bool ActiveState => false;
        protected virtual TValue GetValue(ref LevelState levelState) => throw new NotImplementedOperation();
        protected virtual void SetValue(ref LevelState levelState, TValue value) => throw new NotImplementedOperation();
    }
}
