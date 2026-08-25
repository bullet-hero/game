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
using BH.Services.GameEditor.Utils;
using BH.Services.Shared;
using System.Collections.Generic;
using UnityEngine.UIElements;
using BH.Shared.Localization;

namespace BH.Services.GameEditor.InspectorKey.Tracks
{
    // THE SHAPE PRESETS BELONG TO PIVOT ALONE, and they used to appear on all four alignment
    // fields. An anchor positions an object inside its PARENT's rect and a camera has no shape at
    // all, so "put this on the pentagon's centre of mass" is not an answer either of those
    // questions has - it is only the Pivot that decides what a shape rotates about.
    public class InspectorKeyPivotView : InspectorKeyValueTrackView<IVector2, AlignmentKey, AlignmentValueView>
    {
        public InspectorKeyPivotView(VisualElement root, EditorSettings settings,
            LevelEditor editor, OperationPool operationPool, GameData gameData, ILocalizedText text)
            : base(root, "keyframe-pivot-foldout",
                new AlignmentValueView(settings.Templates.AlignmentValueView, settings.Templates.Vector2ValueView, settings.Templates.AlignmentPresetsView, gameData.Settings.GameEditor.Interface.DirtyFieldDelay, text, ValueRange.Of(ValueRules.MinAlignment, ValueRules.MaxAlignment), "Pivot",
                    ShapePivotPresetFactory.Build(settings)),
                typeof(OpKeyPivotValue), editor, operationPool, gameData, Names.Pivot) { }

        protected override List<AlignmentKey> GetKeyframes(RectObject obj) => obj.Pivots;
        protected override IVector2 ExtractValue(AlignmentKey keyframe) => keyframe.Value;
        protected override AlignmentKey BuildKeyframe(IVector2 value, int frame, EaseType ease) => new(value, frame, ease);
    }
}
