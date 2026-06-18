using System;
using BH.SDK.Models;

namespace BH.Core.Interfaces
{
    public interface ILevelOperation : IDisposable
    {
        public void Reset();
        
        public void Redo(Level level);
        public void Undo(Level model);
        
        public void Redo(ref LevelState levelState);
        public void Undo(ref LevelState levelState);
    }
}