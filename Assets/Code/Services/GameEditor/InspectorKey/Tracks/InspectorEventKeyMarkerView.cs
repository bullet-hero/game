using BH.GameEditor.Composites.Fields;
using System.Collections.Generic;
using System.Threading;
using BH.GameEditor;
using BH.GameEditor.Composites.Values;
using BH.GameEditor.Operations.LevelKeyframeValues;
using BH.GameEditor.Services;
using BH.SDK.Models;
using BH.SDK.Models.Enums;
using BH.SDK.Models.Events;
using BH.SDK.Models.Values;
using BH.Services.GameEditor.Settings;
using BH.Shared.Localization;
using BH.Services.GameEditor.Utils;
using BH.Services.Shared;
using BH.Shared.Async;
using BH.Shared.Extensions;
using BH.Shared.UI;
using Cysharp.Threading.Tasks;
using UniRx;
using UnityEngine;
using UnityEngine.UIElements;

namespace BH.Services.GameEditor.InspectorKey.Tracks
{
    /// <summary>
    /// Hand-rolled leaf for GameEvents.Markers - Marker is IFrame only (no Ease, HasEase false),
    /// and never makes it into LevelState at all (see OpGameKeyMarker/OpGameKeyMarkerValue's own
    /// doc comments) so this reads/writes level.Game.Events.Markers directly, not via a TKeyState
    /// group. Marker.Color is a concrete ColorValue (not the polymorphic IColor most other Color
    /// fields use), so this edits it via a standalone ColorWheelView (same wheel Color4ValueView
    /// wraps) instead of the full Color4ValueView composite - same "concrete field, no type
    /// dropdown" reasoning as InspectorKeyUVView's Vector2Fields.
    /// </summary>
    public class InspectorEventKeyMarkerView : IInspectorEventKeyTrackView
    {
        private readonly Foldout _foldout;
        private readonly TextField _name;
        private readonly Label _descriptionLabel;
        private readonly TextField _description;
        private readonly Label _colorLabel;
        private readonly ColorWheelView _color;

        private readonly LevelEditor _editor;
        private readonly OperationPool _operationPool;
        private readonly GameData _gameData;
        private readonly AsyncRunner<ChangeEvent<string>> _textRunner;
        private readonly CompositeDisposable _disposables = new(6);

        private readonly List<int> _frames = new();
        private readonly List<Marker> _keyframes = new();

        private Color4Value _currentColor4;

        public bool IsBind => _frames.Count > 0;
        public bool HasEase => false;

        // A Marker has no Ease at all (it is an IFrame, not an IKeyframe), so there is nothing for
        // the picker to read - null is the same answer it gets from a disagreeing selection.
        public EaseType? CurrentEase => null;

        public InspectorEventKeyMarkerView(VisualElement root, EditorSettings settings,
            LevelEditor editor, OperationPool operationPool, GameData gameData,
            ILocalizedText loc, LocalizedBinder binder)
        {
            _foldout = root.Q<Foldout>("keyframe-marker-foldout");
            _foldout.Clear();
            _foldout.style.display = DisplayStyle.None;

            _name = new TextField(loc.Get("field_common_name")) { isDelayed = true };
            binder.BindLabel(_name, "field_common_name");
            _name.AddToClassList("field1");

            _descriptionLabel = new Label(loc.Get("field_common_description"));
            binder.BindText(_descriptionLabel, "field_common_description");
            _descriptionLabel.AddToClassList("text1");

            // Multiline text area, same shape as LevelMetadataView's metadata-level-description-field.
            _description = new TextField(string.Empty)
            {
                isDelayed = true, multiline = true,
                verticalScrollerVisibility = ScrollerVisibility.AlwaysVisible,
                style = { height = 150 },
            };
            _description.AddToClassList("field-description1");

            _colorLabel = new Label(loc.Get("field_common_color"));
            binder.BindText(_colorLabel, "field_common_color");
            _colorLabel.AddToClassList("text1");
            _color = new ColorWheelView(settings.Templates.ColorWheelView, includeAlpha: true);

            _foldout.Add(_name);
            _foldout.Add(_descriptionLabel);
            _foldout.Add(_description);
            _foldout.Add(_colorLabel);
            _foldout.Add(_color);

            _editor = editor;
            _operationPool = operationPool;
            _gameData = gameData;

            _textRunner = new AsyncRunner<ChangeEvent<string>>(OnTextChanged, gameData.Settings.GameEditor.Interface.DirtyFieldDelay);
            _name.SubscribeCallbackValue(_textRunner.CallAsync).AddTo(_disposables);
            _description.SubscribeCallbackValue(_textRunner.CallAsync).AddTo(_disposables);
            // Committed rather than live: this writes an operation (see ColorWheelView).
            _color.ColorCommitted.Subscribe(OnColorChanged).AddTo(_disposables);
        }

        public void Bind(IReadOnlyList<int> frames)
        {
            KeyTrackMultiEdit.Collect(_gameData.Level.Game.Events.Markers, frames, _frames, _keyframes);
            if (_frames.Count == 0)
            {
                Unbind();
                return;
            }

            var keyframe = _keyframes[0];
            _currentColor4 = keyframe.Color4;
            _foldout.style.display = DisplayStyle.Flex;

            MixedValueUI.Write(_name, !MixedValue.AllEqual(_keyframes, k => k.Name), keyframe.Name);
            MixedValueUI.Write(_description, !MixedValue.AllEqual(_keyframes, k => k.Description), keyframe.Description);
            _color.SetColor(new Color(keyframe.Color4.R, keyframe.Color4.G, keyframe.Color4.B, keyframe.Color4.A));
            _color.SetMixed(!MixedValue.AllEqual(_keyframes, k => k.Color4));
        }
        public void Unbind()
        {
            _frames.Clear();
            _keyframes.Clear();
            _foldout.style.display = DisplayStyle.None;
        }

        // Marker has no Ease - no-op, guarded by InspectorKeyView checking HasEase before calling this.
        public void AddSetEase(GroupBuilder builder, EaseType ease) { }

        private void OnColorChanged(Color color)
        {
            if (!IsBind) return;

            _currentColor4 = new Color4Value(color.r, color.g, color.b, color.a);
            Execute();
        }
        private UniTask OnTextChanged(ChangeEvent<string> evt, CancellationToken token)
        {
            if (!IsBind) return UniTask.CompletedTask;
            Execute();
            return UniTask.CompletedTask;
        }
        private void Execute()
        {
            if (!IsBind) return;

            using var group = _editor.BeginGroup(_operationPool, _gameData);
            // A fresh Marker per bound frame, never one shared instance: a Marker carries its own
            // Frame, so reusing one would move every selected marker onto the representative's.
            KeyTrackMultiEdit.AddEventEdits<OpGameKeyMarkerValue>(group, _frames,
                frame => new Marker(_name.value, _description.value, _currentColor4, frame));
            group.Commit();
        }

        public void Dispose()
        {
            _disposables.Dispose();
            _textRunner.Dispose();
            _color.Dispose();
        }
    }
}
