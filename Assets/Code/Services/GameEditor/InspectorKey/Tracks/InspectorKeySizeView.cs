using BH.GameEditor.Composites.Fields;
using BH.GameEditor.Composites.Values;
using BH.GameEditor.Operations.KeyframeValues;
using BH.GameEditor.Services;
using BH.GameEditor;
using BH.SDK.Models.Enums;
using BH.SDK.Models.Interfaces.Values;
using BH.SDK.Models.Keyframes;
using BH.SDK.Models.Objects;
using BH.SDK.Models;
using BH.SDK.Rules;
using BH.Services.GameEditor.Settings;
using BH.Services.Shared;
using System.Collections.Generic;
using UnityEngine.UIElements;
using BH.Shared.Localization;

namespace BH.Services.GameEditor.InspectorKey.Tracks
{
    public class InspectorKeySizeView : InspectorKeyValueTrackView<IVector2, ScaKey, Vector2ValueView>
    {
        public InspectorKeySizeView(VisualElement root, EditorSettings settings,
            LevelEditor editor, OperationPool operationPool, GameData gameData, ILocalizedText text)
            : base(root, "keyframe-size-foldout",
                new Vector2ValueView(settings.Templates.Vector2ValueView, gameData.Settings.GameEditor.Interface.DirtyFieldDelay, text, ValueRange.Of(ValueRules.MinSca, ValueRules.MaxSca), "Size"),
                typeof(OpKeySizeValue), editor, operationPool, gameData, ModificationFields.Sizes, text) { }

        protected override List<ScaKey> GetKeyframes(RectObject obj) => obj.Sizes;
        protected override IVector2 ExtractValue(ScaKey keyframe) => keyframe.Scale;
        protected override ScaKey BuildKeyframe(IVector2 value, int frame, EaseType ease) => new(value, frame, ease);
    }
}
