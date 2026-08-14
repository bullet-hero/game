using System;
using System.Collections.Generic;
using BH.GameEditor;
using BH.GameEditor.Composites.Fields;
using BH.GameEditor.Composites.Values;
using BH.GameEditor.Operations.KeyframeValues;
using BH.GameEditor.Services;
using BH.SDK.Models;
using BH.SDK.Models.Enums;
using BH.SDK.Models.Keyframes;
using BH.SDK.Models.Objects;
using BH.SDK.Rules;
using BH.SDK.Models.Primitives;
using BH.SDK.Models.Values;
using BH.Services.GameEditor.Inspector;
using BH.Services.GameEditor.Models;
using BH.Services.GameEditor.Settings;
using BH.Services.GameEditor.Utils;
using BH.Services.Shared;
using UniRx;
using UnityEngine.UIElements;

namespace BH.Services.GameEditor.InspectorKey.Tracks
{
    /// <summary>
    /// UV track - UVKey.Tilling/Offset are concrete Vector2Value fields (no polymorphic type,
    /// unlike every other track), so this uses 2 plain Vector2Fields directly instead of the
    /// generic Vector2ValueView + its type dropdown.
    /// </summary>
    public class InspectorKeyUVView : IInspectorKeyTrackView
    {
        private readonly Foldout _foldout;
        private readonly Vector2Fields _tilling;
        private readonly Vector2Fields _offset;
        private readonly LevelEditor _editor;
        private readonly OperationPool _operationPool;
        private readonly GameData _gameData;
        private readonly OverrideToggle _overrideToggle;
        private readonly CompositeDisposable _disposables = new(4);

        private ObjectId _objectId;
        private int _frame;
        private EaseType _ease;

        public bool IsBind { get; private set; }
        public EaseType CurrentEase => _ease;

        public InspectorKeyUVView(VisualElement root, EditorSettings settings,
            LevelEditor editor, OperationPool operationPool, GameData gameData)
        {
            _foldout = root.Q<Foldout>("keyframe-uv-foldout");
            _foldout.Clear();
            _foldout.style.display = DisplayStyle.None; // hidden until Bind() - only the selected key's track shows

            _tilling = new Vector2Fields(settings.Vector2FieldsTemplate, settings.DirtyFieldDelay,
                ValueRange.Of(ValueRules.MinUv, ValueRules.MaxUv), "UV.Tilling");
            _offset = new Vector2Fields(settings.Vector2FieldsTemplate, settings.DirtyFieldDelay,
                ValueRange.Of(ValueRules.MinUv, ValueRules.MaxUv), "UV.Offset");
            _tilling.style.flexGrow = 1; // stretch to the Foldout's full width (VisualElements don't grow by default)
            _offset.style.flexGrow = 1;
            _foldout.Add(new Label("Tilling"));
            _foldout.Add(_tilling);
            _foldout.Add(new Label("Offset"));
            _foldout.Add(_offset);

            var overrideToggle = new Toggle { label = "Override" };
            _foldout.Add(overrideToggle);
            _overrideToggle = new OverrideToggle(editor, operationPool, gameData, overrideToggle, Names.UV);

            _editor = editor;
            _operationPool = operationPool;
            _gameData = gameData;

            _tilling.ValueChanged.Subscribe(_ => OnChanged()).AddTo(_disposables);
            _offset.ValueChanged.Subscribe(_ => OnChanged()).AddTo(_disposables);
        }

        public void Bind(RectObject obj, int frame)
        {
            var list = ((ShapeObject)obj).UVs;
            var index = FindIndexByFrame(list, frame);
            if (index < 0) return;

            var keyframe = list[index];
            _objectId = obj.ObjectId;
            _frame = frame;
            _ease = keyframe.Ease;
            IsBind = true;
            _foldout.style.display = DisplayStyle.Flex;

            _tilling.SetValue(keyframe.Tilling.X, keyframe.Tilling.Y);
            _offset.SetValue(keyframe.Offset.X, keyframe.Offset.Y);
            _overrideToggle.Refresh(_objectId);
        }
        public void Unbind()
        {
            if (!IsBind) return;
            IsBind = false;
            _foldout.style.display = DisplayStyle.None;
        }

        /// <summary> Re-executes the currently bound Tilling/Offset under a new Ease (InspectorKeyView's Ease picker button). </summary>
        public void SetEase(EaseType ease)
        {
            if (!IsBind) return;
            _ease = ease;
            OnChanged();
        }

        private void OnChanged()
        {
            if (!IsBind) return;

            var (tx, ty) = _tilling.GetValue();
            var (ox, oy) = _offset.GetValue();
            var keyframe = new UVKey(new Vector2Value(tx, ty), new Vector2Value(ox, oy), _frame, _ease);

            var operation = _operationPool.Get<OpKeyShapeUVValue>();
            operation.Init(_objectId, _frame, keyframe);
            _editor.Execute(operation, _gameData);
        }

        private static int FindIndexByFrame(List<UVKey> list, int frame)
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
            _tilling.Dispose();
            _offset.Dispose();
        }
    }
}
