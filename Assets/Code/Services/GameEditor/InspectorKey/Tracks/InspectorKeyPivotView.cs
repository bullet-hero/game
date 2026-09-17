using BH.GameEditor.Composites.Fields;
using BH.GameEditor.Composites.Values;
using BH.GameEditor.Operations.KeyframeValues;
using BH.GameEditor.Services;
using BH.GameEditor;
using BH.SDK.Models.Data;
using BH.SDK.Models.Enums;
using BH.SDK.Models.Interfaces.Values;
using BH.SDK.Models.Keyframes;
using BH.SDK.Models.Objects;
using BH.SDK.Models.Primitives;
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
        private readonly EditorSettings _settings;
        private readonly GameData _gameData;
        private readonly List<RectObject> _objects = new(8);
        private readonly List<CompositeShape> _shapes = new(4);
        private readonly List<ShapeId> _lastShapeIds = new(4);

        public InspectorKeyPivotView(VisualElement root, EditorSettings settings,
            LevelEditor editor, OperationPool operationPool, GameData gameData, ILocalizedText text)
            : base(root, "keyframe-pivot-foldout",
                new AlignmentValueView(settings.Templates.AlignmentValueView, settings.Templates.Vector2ValueView, settings.Templates.AlignmentPresetsView, gameData.Settings.GameEditor.Interface.DirtyFieldDelay, text, ValueRange.Of(ValueRules.MinAlignment, ValueRules.MaxAlignment), "Pivot",
                    ShapePivotPresetFactory.Build(settings)),
                typeof(OpKeyPivotValue), editor, operationPool, gameData, ModificationFields.Pivots, text)
        {
            _settings = settings;
            _gameData = gameData;
        }

        // THE LEVEL'S OWN SHAPES ARE ONLY WORTH A BUTTON WHILE ONE IS SELECTED, which is why
        // this is refreshed per Bind rather than built once like the form column beside it. A
        // level may carry hundreds of shapes and a column holding all of them would answer a
        // question nobody asked; the shapes the selection actually uses are the ones an author
        // is about to pivot.
        //
        // Guarded on the resulting id list rather than rebuilt unconditionally: Bind runs on
        // every selection change and every re-select of the same key, and each rebuild throws
        // away a ShapePreviewCanvas per button.

        /// <summary> Refreshes the shape column against the selection, then binds. </summary>
        public override void Bind(IReadOnlyList<ObjectKeyTarget> targets)
        {
            RefreshShapePresets(targets);
            base.Bind(targets);
        }

        private void RefreshShapePresets(IReadOnlyList<ObjectKeyTarget> targets)
        {
            _objects.Clear();
            if (targets != null)
                for (var i = 0; i < targets.Count; i++)
                    if (targets[i].Object != null) _objects.Add(targets[i].Object);

            ShapePivotPresetFactory.CollectPivotShapes(_objects, _gameData.Level?.Resources, _shapes);
            if (SameShapesAsLast()) return;

            _lastShapeIds.Clear();
            for (var i = 0; i < _shapes.Count; i++) _lastShapeIds.Add(_shapes[i].ShapeId);
            ValueView.SetShapePresets(ShapePivotPresetFactory.Build(_settings, _shapes));
        }

        private bool SameShapesAsLast()
        {
            if (_shapes.Count != _lastShapeIds.Count) return false;
            for (var i = 0; i < _shapes.Count; i++)
                if (_shapes[i].ShapeId != _lastShapeIds[i]) return false;
            return true;
        }

        protected override List<AlignmentKey> GetKeyframes(RectObject obj) => obj.Pivots;
        protected override IVector2 ExtractValue(AlignmentKey keyframe) => keyframe.Value;
        protected override AlignmentKey BuildKeyframe(IVector2 value, int frame, EaseType ease) => new(value, frame, ease);
    }
}
