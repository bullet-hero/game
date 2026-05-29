using BH.Core;
using BH.Core.Models.Instances;
using BH.Core.Models.KeyStates;
using BH.Core.Services;
using BH.Core.Utils;
using BH.GamePlayer;
using BH.SDK.Models.Enum;
using BH.SDK.Rules;
using BH.Shared;
using BH.Shared.Transforms;
using Unity.Mathematics;

namespace BH.Services.Game.Inframes
{
    public class InframeCameraBordersService : IInframeService
    {
        private readonly LevelStateBuilder _builder;
        private readonly LevelStateInframePool _inframePool;
        
        private int _leftObjectId, _rightObjectId;
        private RectTransform2D _leftTransform, _rightTransform;
        public bool Active => _leftObjectId != IdRules.NullObjectId;

        public InframeCameraBordersService(LevelStateBuilder builder, LevelStateInframePool inframePool)
        {
            _builder = builder;
            _inframePool = inframePool;
            
            _leftObjectId = IdRules.NullObjectId;
            _rightObjectId = IdRules.NullObjectId;
        }

        public void Create(ref LevelState levelState)
        {
            if (Active) return;
            
            _leftObjectId = _inframePool.Get();
            _rightObjectId = _inframePool.Get();
            
            var instance = new Instance(true, ObjectType.Texture);
            _leftTransform = new RectTransform2D(defaults.position, ValueRules.MaxLayer, defaults.rotation,
                float2.zero, defaults.scale, defaults.anchor_min, defaults.anchor_max, defaults.pivot);
            _rightTransform = new RectTransform2D(defaults.position, ValueRules.MaxLayer, defaults.rotation,
                float2.zero, defaults.scale, defaults.anchor_min, defaults.anchor_max, defaults.pivot);
            
            var black = new ColorKeyState(color.black);
            
            _builder.AddInframeTexture(_leftObjectId, IdRules.CameraObjectId, 
                instance, TextureInstance.Square, _leftTransform, black, ref levelState);
            _builder.AddInframeTexture(_rightObjectId, IdRules.CameraObjectId, 
                instance, TextureInstance.Square, _rightTransform, black, ref levelState);
        }
        public void Destroy(ref LevelState levelState)
        {
            if (!Active) return;
            
            _builder.RemoveInframeTexture(_leftObjectId, ref levelState);
            _builder.RemoveInframeTexture(_rightObjectId, ref levelState);

            _leftObjectId = IdRules.NullObjectId;
            _rightObjectId = IdRules.NullObjectId;
        }

        // TODO camera update faster than calls this Update, try to fast zoom out, borders don't update instantly
        // TODO maybe it updates, but data is wrong and somehow camera and Update receive different CameraTransform
        public void Update(ref LevelState levelState, ref LevelFrameState levelFrameState)
        {
            var targetAspect = levelState.Camera.ScreenLimit.GetGameAspect();
            var realAspect = ComponentsMath.GetRealAspect();
            var cameraTransform = levelFrameState.FrameInstances.CameraTransform;

            const float buffer = 1f;
            if (realAspect < targetAspect)
            {
                var y = cameraTransform.HalfSize.y;
                var scaY = y / realAspect * targetAspect - y;
                
                _leftTransform.size = new float2(buffer, scaY + buffer);
                _leftTransform.anchorMin = new float2(0f, 1f);
                _leftTransform.anchorMax = new float2(1f, 1f);
                _leftTransform.pivot = alignment.center_bottom;
                
                _rightTransform.size = new float2(buffer, scaY + buffer);
                _rightTransform.anchorMin = new float2(0f, 0f);
                _rightTransform.anchorMax = new float2(1f, 0f);
                _rightTransform.pivot = alignment.center_top;
                
                levelState.Instances.SetInframe(_leftObjectId, _leftTransform);
                levelState.Instances.SetInframe(_rightObjectId, _rightTransform);
                // levelState.Instances.SetInframe(_leftObjectId, _settings.leftTransform);
                // levelState.Instances.SetInframe(_rightObjectId, _settings.rightTransform);
            }
            else if (realAspect > targetAspect)
            {
                var scaX = cameraTransform.HalfSize.x / targetAspect * (realAspect - targetAspect);
                
                _leftTransform.size = new float2(scaX + buffer, buffer);
                _leftTransform.anchorMin = new float2(0f, 0f);
                _leftTransform.anchorMax = new float2(0f, 1f);
                _leftTransform.pivot = alignment.right_middle;
                
                _rightTransform.size = new float2(scaX + buffer, buffer);
                _rightTransform.anchorMin = new float2(1f, 0f);
                _rightTransform.anchorMax = new float2(1f, 1f);
                _rightTransform.pivot = alignment.left_middle;
                
                levelState.Instances.SetInframe(_leftObjectId, _leftTransform);
                levelState.Instances.SetInframe(_rightObjectId, _rightTransform);
                // levelState.Instances.SetInframe(_leftObjectId, _settings.leftTransform);
                // levelState.Instances.SetInframe(_rightObjectId, _settings.rightTransform);
            }
            else
            {
                _leftTransform.size = float2.zero;
                _rightTransform.size = float2.zero;
                
                levelState.Instances.SetInframe(_leftObjectId, _leftTransform);
                levelState.Instances.SetInframe(_rightObjectId, _rightTransform);
            }
        }
    }
}