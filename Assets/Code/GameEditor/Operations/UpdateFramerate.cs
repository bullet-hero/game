using BH.Core;
using BH.Core.Interfaces;
using BH.GameEditor.Values;
using BH.SDK.Models;
using BH.SDK.Rules;

namespace BH.GameEditor.Operations
{
    public class UpdateFramerate : ILevelOperation
    {
        public string OperationNameKey => "op_level_settings_framerate";
        
        private int _framerate;

        private OperationValueCached<int> _levelFramerate;
        private OperationValueCached<int> _levelInstanceFramerate;
        
        public void Init(int framerate)
        {
            FrameRules.AssertFramerate(framerate);
            _framerate = framerate;
        }
        public void Reset()
        {
            _framerate = 0;
            
            _levelFramerate.Reset();
            _levelInstanceFramerate.Reset();
        }
        public void Dispose()
        {
            
        }
        
        public void Redo(Level level, LevelMeta meta)
        {
            _levelFramerate.Init(level.Settings.Framerate);
            level.Settings.Framerate = _framerate;
        }
        public void Undo(Level level, LevelMeta meta)
        {
            level.Settings.Framerate = _levelFramerate.Get();
        }
        
        public void Redo(ref LevelState levelState)
        {
            _levelInstanceFramerate.Init(levelState.Settings.Framerate);
            levelState.Settings.Framerate = _framerate;
        }
        public void Undo(ref LevelState levelState)
        {
            levelState.Settings.Framerate = _levelInstanceFramerate.Get();
        }
    }
}