using System.Collections.Generic;
using System.Threading;
using BH.GameEditor;
using BH.GameEditor.Operations.LevelKeyframeValues;
using BH.GameEditor.Services;
using BH.SDK.Models;
using BH.SDK.Models.Enum;
using BH.SDK.Models.Events;
using BH.SDK.Models.Values;
using BH.Services.GameEditor.Settings;
using BH.Services.GameEditor.Utils;
using BH.Services.Shared;
using BH.Shared.Async;
using BH.Shared.Extensions;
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
    /// fields use), so this edits it as a plain clamped-[0,1] Vector4Field (RGBA) instead of the
    /// full Color4ValueView composite - same "concrete field, no type dropdown" reasoning as
    /// InspectorKeyUVView's Vector2Fields.
    /// </summary>
    public class InspectorEventKeyMarkerView : IInspectorEventKeyTrackView
    {
        private readonly Foldout _foldout;
        private readonly TextField _name;
        private readonly Label _descriptionLabel;
        private readonly TextField _description;
        private readonly Vector4Field _color;

        private readonly LevelEditor _editor;
        private readonly OperationPool _operationPool;
        private readonly GameData _gameData;
        private readonly AsyncRunner<ChangeEvent<string>> _textRunner;
        private readonly AsyncRunner<ChangeEvent<Vector4>> _colorRunner;
        private readonly CompositeDisposable _disposables = new(6);

        private int _frame;
        private Color4Value _currentColor4;

        public bool IsBind { get; private set; }
        public bool HasEase => false;
        public EaseType CurrentEase => EaseType.Linear;

        public InspectorEventKeyMarkerView(VisualElement root, EditorSettings settings,
            LevelEditor editor, OperationPool operationPool, GameData gameData)
        {
            _foldout = root.Q<Foldout>("keyframe-marker-foldout");
            _foldout.Clear();
            _foldout.style.display = DisplayStyle.None;

            _name = new TextField("Name") { isDelayed = true };
            _name.AddToClassList("field1");

            _descriptionLabel = new Label("Description");
            _descriptionLabel.AddToClassList("text1");

            // Multiline text area, same shape as LevelMetadataView's metadata-level-description-field.
            _description = new TextField(string.Empty)
            {
                isDelayed = true, multiline = true,
                verticalScrollerVisibility = ScrollerVisibility.AlwaysVisible,
                style = { height = 150 },
            };
            _description.AddToClassList("field-description1");

            _color = new Vector4Field("Color");
            _color.AddToClassList("field1");

            _foldout.Add(_name);
            _foldout.Add(_descriptionLabel);
            _foldout.Add(_description);
            _foldout.Add(_color);

            _editor = editor;
            _operationPool = operationPool;
            _gameData = gameData;

            _textRunner = new AsyncRunner<ChangeEvent<string>>(OnTextChanged, settings.DirtyFieldDelay);
            _colorRunner = new AsyncRunner<ChangeEvent<Vector4>>(OnColorFieldChanged, settings.DirtyFieldDelay);
            _name.SubscribeCallbackValue(_textRunner.CallAsync).AddTo(_disposables);
            _description.SubscribeCallbackValue(_textRunner.CallAsync).AddTo(_disposables);
            _color.SubscribeCallbackValue(_colorRunner.CallAsync).AddTo(_disposables);
        }

        public void Bind(int frame)
        {
            var list = _gameData.Level.Game.Events.Markers;
            var index = FindIndexByFrame(list, frame);
            if (index < 0) return;

            var keyframe = list[index];
            _frame = frame;
            _currentColor4 = keyframe.Color4;
            IsBind = true;
            _foldout.style.display = DisplayStyle.Flex;
            _name.SetValueWithoutNotify(keyframe.Name);
            _description.SetValueWithoutNotify(keyframe.Description);
            _color.SetValueWithoutNotify(ToVector4(keyframe.Color4));
        }
        public void Unbind()
        {
            if (!IsBind) return;
            IsBind = false;
            _foldout.style.display = DisplayStyle.None;
        }

        // Marker has no Ease - no-op, guarded by InspectorKeyView checking HasEase before calling this.
        public void SetEase(EaseType ease) { }

        private static Vector4 ToVector4(Color4Value value) => new(value.R, value.G, value.B, value.A);
        private static Vector4 Clamp01(Vector4 value) => new(
            Mathf.Clamp01(value.x), Mathf.Clamp01(value.y), Mathf.Clamp01(value.z), Mathf.Clamp01(value.w));

        private UniTask OnColorFieldChanged(ChangeEvent<Vector4> evt, CancellationToken token)
        {
            if (!IsBind) return UniTask.CompletedTask;

            var clamped = Clamp01(_color.value);
            _color.SetValueWithoutNotify(clamped);
            _currentColor4 = new Color4Value(clamped.x, clamped.y, clamped.z, clamped.w);
            Execute();
            return UniTask.CompletedTask;
        }
        private UniTask OnTextChanged(ChangeEvent<string> evt, CancellationToken token)
        {
            if (!IsBind) return UniTask.CompletedTask;
            Execute();
            return UniTask.CompletedTask;
        }
        private void Execute()
        {
            var marker = new Marker(_name.value, _description.value, _currentColor4, _frame);
            var operation = _operationPool.Get<OpGameKeyMarkerValue>();
            operation.Init(_frame, marker);
            _editor.Execute(operation, _gameData);
        }

        private static int FindIndexByFrame(List<Marker> list, int frame)
        {
            var lo = 0;
            var hi = list.Count - 1;
            while (lo <= hi)
            {
                var mid = (lo + hi) / 2;
                var midFrame = list[mid].Frame;
                if (midFrame == frame) return mid;
                if (midFrame < frame) lo = mid + 1;
                else hi = mid - 1;
            }
            return -1;
        }

        public void Dispose()
        {
            _disposables.Dispose();
            _textRunner.Dispose();
            _colorRunner.Dispose();
        }
    }
}
