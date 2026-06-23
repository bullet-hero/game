using System;
using BH.Core;
using BH.SDK.Models;

namespace BH.GameEditor.Base
{
    public interface ILevelOperation : IDisposable
    {
        public string OperationNameKey { get; }
        
        public void Reset();
        
        public bool ActiveLevel { get; }
        public void Redo(Level level);
        public void Undo(Level level);
        
        public bool ActiveMeta { get; }
        public void Redo(LevelMeta meta);
        public void Undo(LevelMeta meta);
        
        public bool ActiveLevelState { get; }
        public void Redo(ref LevelState levelState);
        public void Undo(ref LevelState levelState);
    }
}