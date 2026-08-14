using System.Collections.Generic;
using BH.GameEditor;
using BH.GameEditor.Composites.Values;
using BH.GameEditor.Operations.LevelKeyframeValues;
using BH.GameEditor.Services;
using BH.SDK.Models;
using BH.SDK.Models.Enums;
using BH.SDK.Models.Interfaces.Values;
using BH.SDK.Models.Keyframes;
using BH.Services.GameEditor.Settings;
using BH.Services.Shared;
using UnityEngine.UIElements;

namespace BH.Services.GameEditor.InspectorKey.Tracks
{
    public class InspectorEventKeyCameraZoomView : InspectorEventKeyValueTrackView<IFloat, ZoomKey, FloatValueView>
    {
        public InspectorEventKeyCameraZoomView(VisualElement root, EditorSettings settings,
            LevelEditor editor, OperationPool operationPool, GameData gameData)
            : base(root, "keyframe-camerazoom-foldout",
                new FloatValueView(settings.FloatValueViewTemplate, settings.DirtyFieldDelay),
                typeof(OpCameraKeyZoomValue), editor, operationPool, gameData) { }

        protected override List<ZoomKey> GetKeyframes(Level level) => level.Game.CameraEvents.Zooms;
        protected override IFloat ExtractValue(ZoomKey keyframe) => keyframe.Zoom;
        protected override ZoomKey BuildKeyframe(IFloat value, int frame, EaseType ease) => new(value, frame, ease);
    }
}
