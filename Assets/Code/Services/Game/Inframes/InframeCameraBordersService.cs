using BH.Core;
using BH.Core.Models.Instances;
using BH.Core.Models.Keyframes;
using BH.Core.Models.Values;
using BH.Core.Services;
using BH.Core.Utils;
using BH.Player;
using BH.SDK.Models.Enum;
using BH.SDK.Rules;
using BH.Shared;
using Unity.Mathematics;

namespace BH.Services.Game.Inframes
{
    public class InframeCameraBordersService : IInframeService
    {
        private readonly LevelStateBuilder _builder;
        private readonly LevelStateInframePool _inframePool;
        
        private int _leftObjectId, _rightObjectId;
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

            var instance = new Instance(true, ObjectRules.MaxLayer, AlignmentState.MiddleCenterState, ObjectType.Texture);
            var posLeft = new PosState(new float2(-2f, 2f));
            var posRight = new PosState(new float2(2f, 2f));
            var rot = new RotState(RotState.Default);
            var sca = new ScaState(ScaState.Default);
            var clr = new ClrState(color.black);
            
            _builder.AddInframeTexture(_leftObjectId, IdRules.CameraObjectId, 
                instance, TextureInstance.Square, posLeft, rot, sca, clr, ref levelState);
            _builder.AddInframeTexture(_rightObjectId, IdRules.CameraObjectId, 
                instance, TextureInstance.Square, posRight, rot, sca, clr, ref levelState);
        }
        public void Destroy(ref LevelState levelState)
        {
            if (!Active) return;
            
            // TODO fix borders
            _builder.RemoveInframeTexture(_leftObjectId, ref levelState);
            _builder.RemoveInframeTexture(_rightObjectId, ref levelState);

            _leftObjectId = IdRules.NullObjectId;
            _rightObjectId = IdRules.NullObjectId;
        }

        public void Update(ref LevelState levelState, ref LevelFrameState levelFrameState)
        {
            var cameraContext = levelFrameState.FrameCamera.Value;
            var targetAspect = levelState.Camera.ScreenLimit.GetGameAspect();
            var realAspect = cameraContext.Aspect;

            // TODO repair both maths
            if (realAspect > targetAspect)
            {
                var posLeft = new PosState(new float2(0f, 0f), AlignmentState.MiddleLeftState);
                var posRight = new PosState(new float2(0f, 0f), AlignmentState.MiddleRightState);
                var scaX = cameraContext.ScreenSize.x / targetAspect * (realAspect - targetAspect);
                var sca = new ScaState(new float2(scaX, cameraContext.ScreenSize.y));
                
                levelState.Instances.PosStates.SetElement(_leftObjectId, 0, posLeft);
                levelState.Instances.PosStates.SetElement(_rightObjectId, 0, posRight);
                levelState.Instances.ScaStates.SetElement(_leftObjectId, 0, sca);
                levelState.Instances.ScaStates.SetElement(_rightObjectId, 0, sca);
            }
            else if (realAspect < targetAspect)
            {
                var posLeft = new PosState(new float2(0f, 0f), AlignmentState.TopCenterState);
                var posRight = new PosState(new float2(0f, 0f), AlignmentState.BottomCenterState);
                var scaY = cameraContext.ScreenSize.y / targetAspect * (targetAspect - realAspect);
                var sca = new ScaState(new float2(cameraContext.ScreenSize.x, scaY));
                
                levelState.Instances.PosStates.SetElement(_leftObjectId, 0, posLeft);
                levelState.Instances.PosStates.SetElement(_rightObjectId, 0, posRight);
                levelState.Instances.ScaStates.SetElement(_leftObjectId, 0, sca);
                levelState.Instances.ScaStates.SetElement(_rightObjectId, 0, sca);
            }
        }
    }
}