using System;
using BH.Core;
using BH.SDK.Models;

namespace BH.GameEditor.Base
{
    public abstract class LevelEditorOperation : IDisposable
    {
        public LevelStateBuilder StateBuilder { get; internal set; }
        
        internal void Construct(LevelStateBuilder builder)
        {
            StateBuilder = builder;
        }

        public virtual bool AffectLevelData => true; // TODO implement it like it should
        public abstract string OperationNameKey { get; }

        public virtual void Reset()
        {
            
        }
        public virtual void Dispose()
        {
            Reset();
        }
        
        public abstract void Redo(Level level, LevelMeta meta, ref LevelState levelState);
        public abstract void Undo(Level level, LevelMeta meta, ref LevelState levelState);
    }
}