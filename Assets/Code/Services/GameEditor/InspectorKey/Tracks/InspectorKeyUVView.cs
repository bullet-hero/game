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
using BH.Shared.Localization;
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
        private readonly Label _tillingLabel;
        private readonly Label _offsetLabel;
        private readonly Vector2Fields _tilling;
        private readonly Vector2Fields _offset;
        private readonly LevelEditor _editor;
        private readonly OperationPool _operationPool;
        private readonly GameData _gameData;
        private readonly OverrideToggle _overrideToggle;
        private readonly CompositeDisposable _disposables = new(4);

        private readonly List<ObjectKeyTarget> _targets = new();
        private readonly List<UVKey> _keyframes = new();
        private readonly List<ObjectId> _overrideIds = new();

        private EaseType _ease;

        public bool IsBind => _targets.Count > 0;

        // Null once the bound keyframes disagree - the Ease button shows a dash rather than one of
        // them, and picking still applies the choice to every one.
        public EaseType? CurrentEase { get; private set; }

        public InspectorKeyUVView(VisualElement root, EditorSettings settings,
            LevelEditor editor, OperationPool operationPool, GameData gameData,
            ILocalizedText loc, LocalizedBinder binder)
        {
            _foldout = root.Q<Foldout>("keyframe-uv-foldout");
            _foldout.Clear();
            _foldout.style.display = DisplayStyle.None; // hidden until Bind() - only the selected key's track shows

            _tilling = new Vector2Fields(settings.Templates.Vector2Fields, gameData.Settings.GameEditor.Interface.DirtyFieldDelay,
                ValueRange.Of(ValueRules.MinUv, ValueRules.MaxUv), "UV.Tilling");
            _offset = new Vector2Fields(settings.Templates.Vector2Fields, gameData.Settings.GameEditor.Interface.DirtyFieldDelay,
                ValueRange.Of(ValueRules.MinUv, ValueRules.MaxUv), "UV.Offset");
            _tilling.style.flexGrow = 1; // stretch to the Foldout's full width (VisualElements don't grow by default)
            _offset.style.flexGrow = 1;
            _tillingLabel = new Label(loc.Get("field_common_tilling"));
            binder.BindText(_tillingLabel, "field_common_tilling");
            _tillingLabel.AddToClassList("text1");
            _foldout.Add(_tillingLabel);
            _foldout.Add(_tilling);
            _offsetLabel = new Label(loc.Get("field_common_offset"));
            binder.BindText(_offsetLabel, "field_common_offset");
            _offsetLabel.AddToClassList("text1");
            _foldout.Add(_offsetLabel);
            _foldout.Add(_offset);

            var overrideToggle = new Toggle { label = "Override" };
            _foldout.Add(overrideToggle);
            _overrideToggle = new OverrideToggle(editor, operationPool, gameData, overrideToggle, ModificationFields.UVs);

            _editor = editor;
            _operationPool = operationPool;
            _gameData = gameData;

            _tilling.ValueChanged.Subscribe(_ => OnChanged()).AddTo(_disposables);
            _offset.ValueChanged.Subscribe(_ => OnChanged()).AddTo(_disposables);
        }

        public void Bind(IReadOnlyList<ObjectKeyTarget> targets)
        {
            KeyTrackMultiEdit.Collect(targets, t => ((ShapeObject)t.Object).UVs, t => t.Frame, _targets, _keyframes);
            if (_targets.Count == 0)
            {
                Unbind();
                return;
            }

            var keyframe = _keyframes[0];
            _ease = keyframe.Ease;
            CurrentEase = MixedValue.TryGetCommon(_keyframes, k => k.Ease, out var commonEase)
                ? commonEase : null;

            _foldout.style.display = DisplayStyle.Flex;

            _tilling.SetValue(keyframe.Tiling.X, keyframe.Tiling.Y);
            _tilling.SetMixed(MixedValue.Mask(_keyframes, k => k.Tiling.X, k => k.Tiling.Y));
            _offset.SetValue(keyframe.Offset.X, keyframe.Offset.Y);
            _offset.SetMixed(MixedValue.Mask(_keyframes, k => k.Offset.X, k => k.Offset.Y));

            _overrideIds.Clear();
            for (var i = 0; i < _targets.Count; i++) _overrideIds.Add(_targets[i].ObjectId);
            _overrideToggle.Refresh(_overrideIds);
        }
        public void Unbind()
        {
            _targets.Clear();
            _keyframes.Clear();
            CurrentEase = null;
            _foldout.style.display = DisplayStyle.None;
        }

        public void AddSetEase(GroupBuilder builder, EaseType ease)
        {
            if (!IsBind) return;
            _ease = ease;
            CurrentEase = ease;
            AddEdits(builder);
        }

        private void OnChanged()
        {
            if (!IsBind) return;

            using var group = _editor.BeginGroup(_operationPool, _gameData);
            AddEdits(group);
            group.Commit();
        }

        // A fresh UVKey per bound target, never one shared instance: a keyframe carries its own
        // Frame, so reusing one would move every selected key onto the representative's.
        private void AddEdits(GroupBuilder builder)
        {
            var (tx, ty) = _tilling.GetValue();
            var (ox, oy) = _offset.GetValue();
            KeyTrackMultiEdit.AddObjectEdits(builder, typeof(OpKeyShapeUVValue), _targets,
                target => new UVKey(new Vector2Value(tx, ty), new Vector2Value(ox, oy), target.Frame, _ease));
        }

        public void Dispose()
        {
            _disposables.Dispose();
            _tilling.Dispose();
            _offset.Dispose();
        }
    }
}
