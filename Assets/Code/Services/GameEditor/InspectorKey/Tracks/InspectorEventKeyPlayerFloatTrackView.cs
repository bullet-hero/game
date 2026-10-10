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
    /// Shared leaf for PlayerEvents Sizes/Speeds (a plain FloatKey multiplier, floor and no ceiling),
    /// instantiated per track like <see cref="InspectorEventKeyBoolTrackView"/>.
    /// </summary>
    public class InspectorEventKeyPlayerFloatTrackView
        : InspectorEventKeyValueTrackView<IFloat, FloatKey, FloatValueView>
    {
        private readonly Func<Level, List<FloatKey>> _getKeyframes;

        // Floored but not capped, as the format is (ValueRules, MinPlayerSize): ten times the player's size
        // is content, and a ceiling here would disagree with the runtime.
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
