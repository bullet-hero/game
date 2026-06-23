using System;
using BH.Core;
using BH.GameEditor.Base;
using BH.GameEditor.Values;
using BH.SDK.Models;
using BH.SDK.Models.Objects;
using BH.SDK.Rules;
using BH.Shared.Utils;
using Unity.Mathematics;

namespace BH.GameEditor.Operations
{
    public class OpGameCreateTextureObject : ILevelOperation
    {
        public string OperationNameKey => "op_level_game_create-texture-object";
        
        private int _startFrame;
        private int _parentId;
        private const float SecondsExists = 1f;
        
        private OperationValueCached<TextureObject> _objectCache;
        
        public void Init(int startFrame, int parentId)
        {
            _startFrame = startFrame;
            _parentId = parentId;
        }
        public void Reset()
        {
            _startFrame = 0;
            _parentId = IdRules.NullObjectId;
        }
        public void Dispose()
        {
            Reset();
        }

        public bool ActiveLevel => true;
        public void Redo(Level level)
        {
            var frameLength = FrameUtils.ToFrame(SecondsExists, level.Settings.Framerate);
            // frameLength = math.min(frameLength, level.Settings.FrameLength);
            var endFrame = math.min(level.Settings.FrameLength, _startFrame + frameLength);
            var startFrame = math.max(_startFrame, endFrame - frameLength);
            var objectId = level.Settings.GetNextObjectId();
            
            var texture = new TextureObject
            {
                ObjectId = objectId,
                Name = $"Tex_{objectId}",
                StartFrame = startFrame,
                EndFrame = endFrame,
            };

            level.Game.Objects.Add(texture);
        }
        public void Undo(Level level)
        {
            throw new System.NotImplementedException();
        }

        public bool ActiveMeta => false;
        public void Redo(LevelMeta meta) => throw new NotImplementedOperation();
        public void Undo(LevelMeta meta) => throw new NotImplementedOperation();

        public bool ActiveLevelState => true;
        public void Redo(ref LevelState levelState)
        {
            throw new System.NotImplementedException();
        }
        public void Undo(ref LevelState levelState)
        {
            throw new System.NotImplementedException();
        }
    }
}