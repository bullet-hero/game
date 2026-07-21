using BH.Core;
using BH.Core.Models.Instances;
using BH.Core.Services;
using BH.Core.Utils;
using BH.GamePlayer;
using BH.SDK.Models.Primitives;
using BH.SDK.Models.Primitives.Resources;
using BH.SDK.Rules;
using BH.Services.Root.Services;
using BH.Services.Root.Utils;
using BH.Services.Shared;
using BH.Shared;
using BH.Shared.Transforms;
using Unity.Mathematics;

namespace BH.Services.Game.Services
{
    public class InframeCameraBordersService : BaseLevelInframeService
    {
        private readonly LevelStateBuilder _builder;
        private readonly LevelStateInframePool _inframePool;

        private ObjectId _leftObjectId, _rightObjectId;
        private RectTransform2D _leftTransform, _rightTransform;

        public InframeCameraBordersService(LevelStateBuilder builder, LevelStateInframePool inframePool,
            PlayerService playerService, GameData gameData, LevelPlayer player) : base(playerService, gameData, player)
        {
            _builder = builder;
            _inframePool = inframePool;

            _leftObjectId = ObjectId.Null;
            _rightObjectId = ObjectId.Null;
        }

        protected override void Create(ref LevelState levelState)
        {
            _leftObjectId = _inframePool.Get();
            _rightObjectId = _inframePool.Get();
            
            _leftTransform = new RectTransform2D(defaults.position, ValueRules.MaxLayer, defaults.rotation,
                float2.zero, defaults.scale, defaults.anchor_min, defaults.anchor_max, defaults.pivot);
            _rightTransform = new RectTransform2D(defaults.position, ValueRules.MaxLayer, defaults.rotation,
                float2.zero, defaults.scale, defaults.anchor_min, defaults.anchor_max, defaults.pivot);
            
            _builder.AddInframeTexture(_leftObjectId, ObjectId.Camera, 
                true, TextureResourceId.Square, _leftTransform, color.black, ref levelState);
            _builder.AddInframeTexture(_rightObjectId, ObjectId.Camera, 
                true, TextureResourceId.Square, _rightTransform, color.black, ref levelState);
        }
        protected override void Destroy(ref LevelState levelState)
        {
            _builder.RemoveInframeTexture(_leftObjectId, ref levelState);
            _builder.RemoveInframeTexture(_rightObjectId, ref levelState);

            _leftObjectId = ObjectId.Null;
            _rightObjectId = ObjectId.Null;
        }

        // TODO camera update faster than calls this Update, try to fast zoom out, borders don't update instantly
        // TODO maybe it updates, but data is wrong and somehow camera and Update receive different CameraTransform
        protected override void Update(ref LevelState levelState, ref LevelFrameState levelFrameState)
        {
            var targetAspect = levelFrameState.FrameInstances.CameraTransform.Aspect;
            var realAspect = CameraMath.GetRealAspect();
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
            }
            else
            {
                _leftTransform.size = float2.zero;
                _rightTransform.size = float2.zero;
            }

            levelState.Instances.SetInframe(_leftObjectId, _leftTransform);
            levelState.Instances.SetInframe(_rightObjectId, _rightTransform);
            // levelState.RectInstances.SetInframe(_leftObjectId, _settings.leftTransform);
            // levelState.RectInstances.SetInframe(_rightObjectId, _settings.rightTransform);
        }
    }
}