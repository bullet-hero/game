using BH.Core;
using BH.Core.Models.Instances;
using BH.Core.Models.Keyframes;
using BH.Core.Models.Values;
using BH.Core.Services;
using BH.Player;
using BH.SDK.Models.Enum;
using BH.SDK.Rules;
using BH.Shared;
using Unity.Mathematics;

namespace BH.Services.Game.Inframes
{
    public class InframeCameraRectService : IInframeService
    {
        private readonly LevelFrameStateSettings _stateSettings;
        private readonly LevelStateBuilder _builder;
        private readonly LevelStateInframePool _inframePool;
        
        private int _lineObjectId1, _lineObjectId2, _lineObjectId3, _lineObjectId4;
        public bool Active => _lineObjectId1 != IdRules.NullObjectId;

        public InframeCameraRectService(LevelFrameStateSettings stateSettings,
            LevelStateBuilder builder, LevelStateInframePool inframePool)
        {
            _stateSettings = stateSettings;
            _builder = builder;
            _inframePool = inframePool;
            
            _lineObjectId1 = IdRules.NullObjectId;
            _lineObjectId2 = IdRules.NullObjectId;
            _lineObjectId3 = IdRules.NullObjectId;
            _lineObjectId4 = IdRules.NullObjectId;
        }

        public void Create(ref LevelState levelState)
        {
            if (Active) return;
            
            _lineObjectId1 = _inframePool.Get();
            _lineObjectId2 = _inframePool.Get();
            _lineObjectId3 = _inframePool.Get();
            _lineObjectId4 = _inframePool.Get();
            
            var instance = new Instance(true, ObjectRules.MaxLayer, AlignmentState.CenterMiddleState, ObjectType.Texture);
            var pos = new PosState(new Vector2State(new float2(3f, 3f)), AlignmentState.CenterMiddleState);
            var rot = new RotState(new FloatState(RotState.Default));
            var sca = new ScaState(new Vector2State(ScaState.Default));
            var clr = new ClrState(new Color4State(color.white));
            
            _builder.AddInframeTexture(_lineObjectId1, IdRules.CameraObjectId,
                instance, TextureInstance.Square, pos, rot, sca, clr, ref levelState);
            _builder.AddInframeTexture(_lineObjectId2, IdRules.CameraObjectId,
                instance, TextureInstance.Square, pos, rot, sca, clr, ref levelState);
            _builder.AddInframeTexture(_lineObjectId3, IdRules.CameraObjectId,
                instance, TextureInstance.Square, pos, rot, sca, clr, ref levelState);
            _builder.AddInframeTexture(_lineObjectId4, IdRules.CameraObjectId,
                instance, TextureInstance.Square, pos, rot, sca, clr, ref levelState);
        }
        public void Destroy(ref LevelState levelState)
        {
            if (!Active) return;
            
            _builder.RemoveInframeTexture(_lineObjectId1, ref levelState);
            _builder.RemoveInframeTexture(_lineObjectId2, ref levelState);
            _builder.RemoveInframeTexture(_lineObjectId3, ref levelState);
            _builder.RemoveInframeTexture(_lineObjectId4, ref levelState);
            
            _lineObjectId1 = IdRules.NullObjectId;
            _lineObjectId2 = IdRules.NullObjectId;
            _lineObjectId3 = IdRules.NullObjectId;
            _lineObjectId4 = IdRules.NullObjectId;
        }

        public void Update(ref LevelState levelState, ref LevelFrameState levelFrameState)
        {
            throw new System.NotImplementedException();
        }
    }
}