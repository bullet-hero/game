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
        private readonly Settings _settings;
        private readonly LevelStateBuilder _builder;
        private readonly LevelStateInframePool _inframePool;
        
        private int _leftObjectId, _rightObjectId;
        private Instance _leftInstance, _rightInstance;
        public bool Active => _leftObjectId != IdRules.NullObjectId;

        [System.Serializable]
        public class Settings
        {
            public float2 leftPivot = AlignmentState.RightMiddle;
            public float2 rightPivot = AlignmentState.LeftMiddle;
            public float2 leftAnchor = AlignmentState.LeftMiddle;
            public float2 rightAnchor = AlignmentState.RightMiddle;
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

            _leftInstance = new Instance(true, ObjectRules.MaxLayer, AlignmentState.CenterMiddleState, ObjectType.Texture);
            _rightInstance = new Instance(true, ObjectRules.MaxLayer, AlignmentState.CenterMiddleState, ObjectType.Texture);
            var posLeft = new PosState(new float2(-2f, 2f));
            var posRight = new PosState(new float2(2f, 2f));
            var rot = new RotState(RotState.Default);
            var sca = new ScaState(ScaState.Default);
            var clr = new ClrState(color.black);
            
            _builder.AddInframeTexture(_leftObjectId, IdRules.CameraObjectId, 
                _leftInstance, TextureInstance.Square, posLeft, rot, sca, clr, ref levelState);
            _builder.AddInframeTexture(_rightObjectId, IdRules.CameraObjectId, 
                _rightInstance, TextureInstance.Square, posRight, rot, sca, clr, ref levelState);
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
            var cameraContext = levelFrameState.FrameCamera.Value;
            var targetAspect = levelState.Camera.ScreenLimit.GetGameAspect();
            var realAspect = ComponentsMath.GetRealAspect();

            // TODO repair both maths 
            if (realAspect > targetAspect)
            {
                // _leftInstance.Pivot = AlignmentState.RightMiddleState; // (1, 0.5) -> (-0.5, 0.5)
                // _rightInstance.Pivot = AlignmentState.LeftMiddleState; // (0, 0.5) -> (0.5, 0.5)
                // var posLeft = new PosState(new float2(0f, 0f), AlignmentState.LeftMiddleState); // (0, 0.5) -> (0, 0)
                // var posRight = new PosState(new float2(0f, 0f), AlignmentState.RightMiddleState); // (1, 0.5) -> (1, 0)
                _leftInstance.Pivot = new AlignmentState(_settings.leftPivot); // (1, 0.5) -> (-0.5, 0.5)
                _rightInstance.Pivot = new AlignmentState(_settings.rightPivot); // (0, 0.5) -> (0.5, 0.5)
                var posLeft = new PosState(new float2(0f, 0f), new AlignmentState(_settings.leftAnchor)); // (0, 0.5) -> (0, 0)
                var posRight = new PosState(new float2(0f, 0f), new AlignmentState(_settings.rightAnchor)); // (1, 0.5) -> (1, 0)
                var scaX = cameraContext.Size.x / targetAspect * (realAspect - targetAspect);
                var scaY = cameraContext.Size.y * 2f;
                var sca = new ScaState(new float2(scaX, scaY));

                levelState.Instances.Instances[_leftObjectId] = _leftInstance;
                levelState.Instances.Instances[_rightObjectId] = _rightInstance;
                levelState.Instances.PosStates.SetElement(_leftObjectId, 0, posLeft);
                levelState.Instances.PosStates.SetElement(_rightObjectId, 0, posRight);
                levelState.Instances.ScaStates.SetElement(_leftObjectId, 0, sca);
                levelState.Instances.ScaStates.SetElement(_rightObjectId, 0, sca);
            }
            else if (realAspect < targetAspect)
            {
                _leftInstance.Pivot = AlignmentState.CenterTopState;
                _rightInstance.Pivot = AlignmentState.CenterBottomState;
                var posLeft = new PosState(new float2(0f, 0f), AlignmentState.CenterTopState);
                var posRight = new PosState(new float2(0f, 0f), AlignmentState.CenterBottomState);
                var scaX = cameraContext.Size.x * 2f;
                var scaY = cameraContext.Size.y / targetAspect * (targetAspect - realAspect);
                var sca = new ScaState(new float2(scaX, scaY));
                
                levelState.Instances.Instances[_leftObjectId] = _leftInstance;
                levelState.Instances.Instances[_rightObjectId] = _rightInstance;
                levelState.Instances.PosStates.SetElement(_leftObjectId, 0, posLeft);
                levelState.Instances.PosStates.SetElement(_rightObjectId, 0, posRight);
                levelState.Instances.ScaStates.SetElement(_leftObjectId, 0, sca);
                levelState.Instances.ScaStates.SetElement(_rightObjectId, 0, sca);
            }
        }
    }
}