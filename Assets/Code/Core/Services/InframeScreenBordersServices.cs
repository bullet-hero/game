using BH.SDK.Models.Enum;
using BH.SDK.Models.Interfaces.Values;
using BH.SDK.Rules;
using BH.Shared;
using Core.Models.Instances;
using Core.Models.Keyframes;
using Core.Models.Values;
using Unity.Mathematics;

namespace Core.Services
{
    public class InframeScreenBordersServices
    {
        private readonly LevelStateBuilder _builder;
        private readonly LevelStateInframePool _inframePool;
        
        private int _leftObjectId, _rightObjectId;

        public InframeScreenBordersServices(LevelStateBuilder builder, LevelStateInframePool inframePool)
        {
            _builder = builder;
            _inframePool = inframePool;
        }

        public void Create(ref LevelState levelState)
        {
            _leftObjectId = _inframePool.Get();
            _rightObjectId = _inframePool.Get();

            var instance = new Instance(true, ObjectRules.MaxLayer, AlignmentState.MiddleCenterState, ObjectType.Texture);
            var posLeft = new PosState(new Vector2State(new float2(-2f, 2f)), AlignmentState.MiddleCenterState);
            var posRight = new PosState(new Vector2State(new float2(2f, 2f)), AlignmentState.MiddleCenterState);
            var rot = new RotState(new FloatState(RotState.Default));
            var sca = new ScaState(new Vector2State(ScaState.Default));
            var clr = new ClrState(new Color4State(color.black));
            
            _builder.AddInframeTexture(_leftObjectId, instance, TextureInstance.Square, posLeft, rot, sca, clr, ref levelState);
            _builder.AddInframeTexture(_rightObjectId, instance, TextureInstance.Square, posRight, rot, sca, clr, ref levelState);
        }
        public void Destroy(ref LevelState levelState)
        {
            _builder.RemoveInframeTexture(_leftObjectId, ref levelState);
            _builder.RemoveInframeTexture(_rightObjectId, ref levelState);

            _leftObjectId = IdRules.NullObjectId;
            _rightObjectId = IdRules.NullObjectId;
        }

        public void Update(IScreenLimit screenLimit)
        {
            
        }
    }
}