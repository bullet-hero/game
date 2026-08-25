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
using BH.Shared.Localization;

namespace BH.Services.GameEditor.InspectorKey.Tracks
{
    public class InspectorEventKeyBackgroundView : InspectorEventKeyValueTrackView<IColor3, Color3Key, Color3ValueView>
    {
        public InspectorEventKeyBackgroundView(VisualElement root, EditorSettings settings,
            LevelEditor editor, OperationPool operationPool, GameData gameData, IThemeRefPicker themeRefPicker, ILocalizedText text)
            : base(root, "keyframe-background-foldout",
                new Color3ValueView(settings.Templates.Color3ValueView, settings.Templates.ColorWheelView, themeRefPicker, text),
                typeof(OpGameKeyBackgroundValue), editor, operationPool, gameData) { }

        protected override List<Color3Key> GetKeyframes(Level level) => level.Game.Events.Backgrounds;
        protected override IColor3 ExtractValue(Color3Key keyframe) => keyframe.Value;
        protected override Color3Key BuildKeyframe(IColor3 value, int frame, EaseType ease) => new(value, frame, ease);
    }
}
