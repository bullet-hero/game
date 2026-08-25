using System;
using System.Collections.Generic;
using BH.GameEditor;
using BH.GameEditor.Composites.Fields;
using BH.GameEditor.Composites.Values;
using BH.GameEditor.Services;
using BH.SDK.Models;
using BH.SDK.Models.Enums;
using BH.SDK.Models.Interfaces.Values;
using BH.SDK.Models.Keyframes;
using BH.Services.GameEditor.Settings;
using BH.Services.Shared;
using UnityEngine.UIElements;
using BH.Shared.Localization;

namespace BH.Services.GameEditor.InspectorKey.Tracks
{
    /// <summary>
    /// Shared leaf for PlayerEvents.Sizes/Speeds - both tracks are a plain <see cref="FloatKey"/>
    /// multiplier with the same floor and no ceiling, so one class is instantiated twice by
    /// InspectorKeyView (foldout + accessor + op Type per instance) rather than two near-identical
    /// files, exactly like <see cref="InspectorEventKeyBoolTrackView"/> is for the three switches.
    /// </summary>
    public class InspectorEventKeyPlayerFloatTrackView
        : InspectorEventKeyValueTrackView<IFloat, FloatKey, FloatValueView>
    {
        private readonly Func<Level, List<FloatKey>> _getKeyframes;

        // Floored but not capped, because the format is not capped either (see ValueRules' note on
        // MinPlayerSize): a level asking for a player ten times its own size is content, not an
        // error, and a ceiling invented here would only be a number the field disagrees with the
        // runtime about.
        public InspectorEventKeyPlayerFloatTrackView(VisualElement root, string foldoutName,
            string valueName, float minValue, Func<Level, List<FloatKey>> getKeyframes,
            Type operationType, EditorSettings settings, LevelEditor editor,
            OperationPool operationPool, GameData gameData, ILocalizedText text)
            : base(root, foldoutName,
                new FloatValueView(settings.Templates.FloatValueView, gameData.Settings.GameEditor.Interface.DirtyFieldDelay, text,
                    ValueRange.Of(minValue, float.PositiveInfinity), valueName),
                operationType, editor, operationPool, gameData)
        {
            _getKeyframes = getKeyframes;
        }

        protected override List<FloatKey> GetKeyframes(Level level) => _getKeyframes(level);
        protected override IFloat ExtractValue(FloatKey keyframe) => keyframe.Value;
        protected override FloatKey BuildKeyframe(IFloat value, int frame, EaseType ease)
            => new(value, frame, ease);
    }
}
