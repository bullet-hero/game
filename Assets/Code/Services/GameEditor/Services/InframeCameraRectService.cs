using BH.Core;
using BH.Core.Models.Instances;
using BH.Core.Services;
using BH.SDK.Rules;
using BH.Services.GameEditor.Models;
using BH.Services.GameEditor.Settings;
using BH.Services.Root.Utils;
using BH.Services.Shared;
using BH.Shared;
using BH.Shared.Transforms;
using Unity.Mathematics;

namespace BH.Services.GameEditor.Services
{
    public class InframeCameraRectService : BaseInframeServiceNoTick
    {
        private readonly EditorSettings _editorSettings;
        private readonly LevelStateBuilder _builder;
        private readonly LevelStateInframePool _inframePool;

        private RectChildrenData _cameraRect;

        public InframeCameraRectService(EditorSettings editorSettings, LevelStateBuilder builder,
            LevelStateInframePool inframePool, GameData gameData) : base(gameData)
        {
            _editorSettings = editorSettings;
            _builder = builder;
            _inframePool = inframePool;
        }

        protected override void Create(ref LevelState levelState)
        {
            _cameraRect = new RectChildrenData(_inframePool);
            
            var thickness = _editorSettings.InframeCameraThickness;
            var color = _editorSettings.InframeCameraColor;
            _cameraRect.Create(thickness, color, IdRules.CameraObjectId, _builder, ref levelState);
        }
        protected override void Destroy(ref LevelState levelState)
        {
            _cameraRect.Destroy(_builder, ref levelState);
            _cameraRect.Dispose(_inframePool);
        }
    }
}