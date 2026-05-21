using BH.GameEditor.Operations.Values;
using BH.SDK.Models;
using BH.SDK.Rules;
using BH.Shared.Utils;
using Core;
using Core.Interfaces;
using Core.Models;

namespace BH.GameEditor.Operations
{
    public class UpdateFramerate : ILevelOperation
    {
        private int _framerate;

        private ObjectOperationValue<int> _levelFramerate;
        private ObjectOperationValue<int> _levelInstanceFramerate;
        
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
        
        public void Redo(Level model)
        {
            _levelFramerate.Init(model.Settings.Framerate);
            model.Settings.Framerate = _framerate;
        }
        public void Undo(Level model)
        {
            model.Settings.Framerate = _levelFramerate.Get();
        }
        
        public void Redo(LevelState model)
        {
            _levelInstanceFramerate.Init(model.Settings.Framerate);
            model.Settings.Framerate = _framerate;
        }
        public void Undo(LevelState model)
        {
            model.Settings.Framerate = _levelInstanceFramerate.Get();
        }
    }
}