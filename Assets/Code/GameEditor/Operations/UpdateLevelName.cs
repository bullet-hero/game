using BH.Core;
using BH.Core.Extensions;
using BH.Core.Interfaces;
using BH.GameEditor.Values;
using BH.SDK.Models;
using BH.SDK.Models.Values;

namespace BH.GameEditor.Operations
{
    public class UpdateLevelName : ILevelOperation
    {
        public string OperationNameKey => "op_meta_level-name";
        
        private string _levelName;

        private OperationValueCached<string> _levelNameCached;
        
        public void Init(string levelName)
        {
            _levelName = levelName;
        }

        public void Reset()
        {
            _levelName = string.Empty;
            _levelNameCached.Reset();
        }
        public void Dispose()
        {
            
        }
        
        public void Redo(Level level, LevelMeta meta)
        {
            _levelNameCached.Init(meta.LevelName.ToStringItem());
            meta.LevelName = new StringValue(_levelName);
        }
        public void Undo(Level level, LevelMeta meta)
        {
            meta.LevelName = new StringValue(_levelNameCached.Get());
        }
        
        public void Redo(ref LevelState levelState)
        {
            
        }
        public void Undo(ref LevelState levelState)
        {
            
        }
    }
}