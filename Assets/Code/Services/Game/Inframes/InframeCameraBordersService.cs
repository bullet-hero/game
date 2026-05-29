using BH.Core;
using BH.Core.Models.Instances;
using BH.Core.Models.KeyStates;
using BH.Core.Models.States;
using BH.Core.Services;
using BH.Core.Utils;
using BH.Player;
using BH.SDK.Models.Enum;
using BH.SDK.Rules;
using BH.Shared;
using BH.Shared.Transforms;
using Unity.Mathematics;

namespace BH.Services.Game.Inframes
{
    public class InframeCameraBordersService : IInframeService
    {
        private readonly Settings _settings;
        private readonly LevelStateBuilder _builder;
        private readonly LevelStateInframePool _inframePool;
        
        private int _leftObjectId, _rightObjectId;
        private RectTransform2D _leftTransform, _rightTransform;
        public bool Active => _leftObjectId != IdRules.NullObjectId;

        [System.Serializable]
        public class Settings
        {
            public RectTransform2D leftTransform = RectTransform2D.Default;
            public RectTransform2D rightTransform = RectTransform2D.Default;
        }
        
        public InframeCameraBordersService(Settings settings, LevelStateBuilder builder, LevelStateInframePool inframePool)
        {
            _settings = settings;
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
            _leftTransform = new RectTransform2D(new float2(-2f, 2f), defaults.layer, defaults.rotation,
                defaults.size, defaults.scale, defaults.anchor_min, defaults.anchor_max, defaults.pivot);
            _rightTransform = new RectTransform2D(new float2(2f, 2f), defaults.layer, defaults.rotation,
                defaults.size, defaults.scale, defaults.anchor_min, defaults.anchor_max, defaults.pivot);
            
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

        public void Update(ref LevelState levelState, ref LevelFrameState levelFrameState)
        {
            var targetAspect = levelState.Camera.ScreenLimit.GetGameAspect();
            var realAspect = ComponentsMath.GetRealAspect();

            // TODO repair both maths 
            if (realAspect > targetAspect)
            {
                // _leftInstance.Pivot = AlignmentState.RightMiddleState; // (1, 0.5) -> (-0.5, 0.5)
                // _rightInstance.Pivot = AlignmentState.LeftMiddleState; // (0, 0.5) -> (0.5, 0.5)
                // var posLeft = new PosKeyState(new float2(0f, 0f), AlignmentState.LeftMiddleState); // (0, 0.5) -> (0, 0)
                // var posRight = new PosKeyState(new float2(0f, 0f), AlignmentState.RightMiddleState); // (1, 0.5) -> (1, 0)
                /*_leftInstance.Pivot = new AlignmentState(_settings.leftPivot); // (1, 0.5) -> (-0.5, 0.5)
                _rightInstance.Pivot = new AlignmentState(_settings.rightPivot); // (0, 0.5) -> (0.5, 0.5)
                var posLeft = new PosKeyState(new float2(0f, 0f), new AlignmentState(_settings.leftAnchor)); // (0, 0.5) -> (0, 0)
                var posRight = new PosKeyState(new float2(0f, 0f), new AlignmentState(_settings.rightAnchor)); // (1, 0.5) -> (1, 0)
                var scaX = cameraContext.Size.x / targetAspect * (realAspect - targetAspect);
                var scaY = cameraContext.Size.y * 2f;
                var sca = new ScaleKeyState(new float2(scaX, scaY));*/

                levelState.Instances.SetInframe(_leftObjectId, _settings.leftTransform);
                levelState.Instances.SetInframe(_rightObjectId, _settings.rightTransform);
            }
            else if (realAspect < targetAspect)
            {
                /*_leftInstance.Pivot = AlignmentState.CenterTopState;
                _rightInstance.Pivot = AlignmentState.CenterBottomState;
                var posLeft = new PosKeyState(new float2(0f, 0f), AlignmentState.CenterTopState);
                var posRight = new PosKeyState(new float2(0f, 0f), AlignmentState.CenterBottomState);
                var scaX = cameraContext.Size.x * 2f;
                var scaY = cameraContext.Size.y / targetAspect * (targetAspect - realAspect);
                var sca = new ScaleKeyState(new float2(scaX, scaY));
                
                levelState.Instances.Instances[_leftObjectId] = _leftInstance;
                levelState.Instances.Instances[_rightObjectId] = _rightInstance;
                levelState.Instances.Positions.SetElement(_leftObjectId, 0, posLeft);
                levelState.Instances.Positions.SetElement(_rightObjectId, 0, posRight);
                levelState.Instances.Scales.SetElement(_leftObjectId, 0, sca);
                levelState.Instances.Scales.SetElement(_rightObjectId, 0, sca);*/
            }
        }
    }
}