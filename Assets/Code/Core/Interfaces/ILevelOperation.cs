using System;
using BH.SDK.Models;

namespace BH.Core.Interfaces
{
    public interface ILevelOperation : IDisposable
    {
        public string OperationNameKey { get; }
        
        public void Reset();
        
        public void Redo(Level level, LevelMeta meta);
        public void Undo(Level level, LevelMeta meta);
        
        public void Redo(ref LevelState levelState);
        public void Undo(ref LevelState levelState);
    }
}