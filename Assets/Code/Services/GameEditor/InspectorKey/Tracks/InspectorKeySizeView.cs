using System.Collections.Generic;
using BH.GameEditor;
using BH.GameEditor.Composites.Values;
using BH.GameEditor.Operations.KeyframeValues;
using BH.GameEditor.Services;
using BH.SDK.Models;
using BH.SDK.Models.Enums;
using BH.SDK.Models.Interfaces.Values;
using BH.SDK.Models.Keyframes;
using BH.SDK.Models.Objects;
using BH.Services.GameEditor.Settings;
using BH.Services.Shared;
using UnityEngine.UIElements;

namespace BH.Services.GameEditor.InspectorKey.Tracks
{
    public class InspectorKeySizeView : InspectorKeyValueTrackView<IVector2, ScaKey, Vector2ValueView>
    {
        public InspectorKeySizeView(VisualElement root, EditorSettings settings,
            LevelEditor editor, OperationPool operationPool, GameData gameData)
            : base(root, "keyframe-size-foldout",
                new Vector2ValueView(settings.Vector2ValueViewTemplate, settings.DirtyFieldDelay),
                typeof(OpKeySizeValue), editor, operationPool, gameData, Names.Size) { }

        protected override List<ScaKey> GetKeyframes(RectObject obj) => obj.Sizes;
        protected override IVector2 ExtractValue(ScaKey keyframe) => keyframe.Scale;
        protected override ScaKey BuildKeyframe(IVector2 value, int frame, EaseType ease) => new(value, frame, ease);
    }
}
