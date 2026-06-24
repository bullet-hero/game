using BH.Core;
using BH.Core.Models.Instances;
using BH.Core.Services;
using BH.GamePlayer;
using BH.SDK.Rules;
using BH.Services.Root.Services;
using BH.Services.Root.Utils;
using BH.Services.Shared;
using BH.Shared;
using BH.Shared.Transforms;
using Unity.Mathematics;

namespace BH.Services.GameEditor.Inframes
{
    public class InframeCameraRectService : BaseInframeServiceNoTick
    {
        private readonly EditorSettings _editorSettings;
        private readonly LevelStateBuilder _builder;
        private readonly LevelStateInframePool _inframePool;
        
        private int _lineId1, _lineId2, _lineId3, _lineId4;

        public InframeCameraRectService(EditorSettings editorSettings, LevelStateBuilder builder,
            LevelStateInframePool inframePool, GameData gameData) : base(gameData)
        {
            _editorSettings = editorSettings;
            _builder = builder;
            _inframePool = inframePool;
            
            _lineId1 = IdRules.NullObjectId;
            _lineId2 = IdRules.NullObjectId;
            _lineId3 = IdRules.NullObjectId;
            _lineId4 = IdRules.NullObjectId;
            
        }

        protected override void Create(ref LevelState levelState)
        {
            _lineId1 = _inframePool.Get();
            _lineId2 = _inframePool.Get();
            _lineId3 = _inframePool.Get();
            _lineId4 = _inframePool.Get();

            var thickness = _editorSettings.InframeCameraThickness;
            var wSizeThickness = new float2(thickness * 2f, thickness);
            var hSizeThickness = new float2(thickness, thickness * 2f);
            
            var transformUp = new RectTransform2D(defaults.position,
                ValueRules.MaxLayer, defaults.rotation, wSizeThickness, defaults.scale,
                new float2(0f, 1f), new float2(1f, 1f), new float2(0.5f, 0f));
            var transformRight = new RectTransform2D(defaults.position,
                ValueRules.MaxLayer, defaults.rotation, hSizeThickness, defaults.scale,
                new float2(1f, 0f), new float2(1f, 1f), new float2(0f, 0.5f));
            var transformDown = new RectTransform2D(defaults.position,
                ValueRules.MaxLayer, defaults.rotation, wSizeThickness, defaults.scale,
                new float2(0f, 0f), new float2(1f, 0f), new float2(0.5f, 1f));
            var transformLeft = new RectTransform2D(defaults.position,
                ValueRules.MaxLayer, defaults.rotation, hSizeThickness, defaults.scale, 
                new float2(0f, 0f), new float2(0f, 1f), new float2(1f, 0.5f));
            
            _builder.AddInframeTexture(_lineId1, IdRules.CameraObjectId,
                true, TextureInstance.Square, transformUp, _editorSettings.InframeCameraColor, ref levelState);
            _builder.AddInframeTexture(_lineId2, IdRules.CameraObjectId,
                true, TextureInstance.Square, transformRight, _editorSettings.InframeCameraColor, ref levelState);
            _builder.AddInframeTexture(_lineId3, IdRules.CameraObjectId,
                true, TextureInstance.Square, transformDown, _editorSettings.InframeCameraColor, ref levelState);
            _builder.AddInframeTexture(_lineId4, IdRules.CameraObjectId,
                true, TextureInstance.Square, transformLeft, _editorSettings.InframeCameraColor, ref levelState);
        }
        protected override void Destroy(ref LevelState levelState)
        {
            _builder.RemoveInframeTexture(_lineId1, ref levelState);
            _builder.RemoveInframeTexture(_lineId2, ref levelState);
            _builder.RemoveInframeTexture(_lineId3, ref levelState);
            _builder.RemoveInframeTexture(_lineId4, ref levelState);
            
            _inframePool.Return(_lineId4);
            _inframePool.Return(_lineId3);
            _inframePool.Return(_lineId2);
            _inframePool.Return(_lineId1);
        }
    }
}