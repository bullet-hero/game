using System.Collections.Generic;
using BH.GameEditor;
using BH.GameEditor.Composites.Fields;
using BH.GameEditor.Composites.Values;
using BH.GameEditor.Operations.KeyframeValues;
using BH.GameEditor.Services;
using BH.SDK.Models;
using BH.SDK.Models.Enums;
using BH.SDK.Models.Enums.Keyframes;
using BH.SDK.Models.Interfaces;
using BH.SDK.Models.Interfaces.Keyframes;
using BH.SDK.Models.Interfaces.Values;
using BH.SDK.Models.Keyframes;
using BH.SDK.Models.Objects;
using BH.SDK.Models.Primitives;
using BH.SDK.Models.Values;
using BH.SDK.Rules;
using BH.Services.GameEditor.Inspector;
using BH.Services.GameEditor.Models;
using BH.Services.GameEditor.Settings;
using BH.Services.GameEditor.Utils;
using BH.Services.Shared;
using BH.Shared.Extensions;
using BH.Shared.Localization;
using UniRx;
using UnityEngine.UIElements;

namespace BH.Services.GameEditor.InspectorKey.Tracks
{
    /// <summary>
    /// Font-size track - the KEYFRAME CLASS itself is polymorphic (FontSizeKeyType: a size, or a
    /// band to fit the text into), not just its payload, so this is hand-rolled for the same reason
    /// InspectorKeyColorView is rather than deriving from InspectorKeyValueTrackView.
    /// </summary>
    public class InspectorKeyFontSizeView : IInspectorKeyTrackView
    {
        private readonly Foldout _foldout;
        private readonly Toggle _autoToggle;
        private readonly FloatValueView _value;
        private readonly Label _minLabel;
        private readonly FloatValueView _min;
        private readonly Label _maxLabel;
        private readonly FloatValueView _max;

        private readonly LevelEditor _editor;
        private readonly OperationPool _operationPool;
        private readonly GameData _gameData;
        private readonly OverrideToggle _overrideToggle;
        private readonly CompositeDisposable _disposables = new(4);

        private readonly List<ObjectKeyTarget> _targets = new();
        private readonly List<IFontSizeKey> _keyframes = new();
        private readonly List<ObjectId> _overrideIds = new();

        // THE ONE THING SWITCHING THE TOGGLE CANNOT CARRY, kept here and nowhere else. Turning auto
        // sizing on moves the plain value onto the ceiling, and turning it off moves the ceiling
        // back - so a round trip loses only the FLOOR, which the plain form has no room for. This is
        // deliberately editor-side and session-only: the model holds exactly one of the two classes,
        // and a level file that remembered the other one would be storing an editor undo.
        private readonly Dictionary<(ObjectId Owner, int Frame), IFloat> _rememberedMin = new();
        private object _memoryLevel;

        private EaseType _ease;
        private bool _auto;
        private IFloat _currentValue;
        private IFloat _currentMin;
        private IFloat _currentMax;

        public bool IsBind => _targets.Count > 0;

        // Null once the bound keyframes disagree - the Ease button shows a dash rather than one of
        // them, and picking still applies the choice to every one.
        public EaseType? CurrentEase { get; private set; }

        public InspectorKeyFontSizeView(VisualElement root, EditorSettings settings,
            LevelEditor editor, OperationPool operationPool, GameData gameData,
            ILocalizedText loc, LocalizedBinder binder)
        {
            _foldout = root.Q<Foldout>("keyframe-fontsize-foldout");
            _foldout.Clear();
            _foldout.style.display = DisplayStyle.None; // hidden until Bind() - only the selected key's track shows

            _autoToggle = new Toggle(loc.Get("field_common_auto-size"));
            binder.BindLabel(_autoToggle, "field_common_auto-size");
            _autoToggle.AddToClassList("toggle1");
            _foldout.Add(_autoToggle);

            var range = ValueRange.Of(TextRules.MinFontSize, TextRules.MaxFontSize);
            var delay = gameData.Settings.GameEditor.Interface.DirtyFieldDelay;

            _value = Build(settings, delay, loc, range, "FontSize");
            _foldout.Add(_value);

            // The two headers are what tells the band's edges apart, and they are also what fills
            // the space between the fields - a FloatValueView is a type dropdown plus its own row,
            // so two of them stacked bare read as one control with a hole in it.
            _minLabel = Header(loc, binder, "field_common_min");
            _min = Build(settings, delay, loc, range, "FontSize.Min");
            _foldout.Add(_minLabel);
            _foldout.Add(_min);

            _maxLabel = Header(loc, binder, "field_common_max");
            _max = Build(settings, delay, loc, range, "FontSize.Max");
            _foldout.Add(_maxLabel);
            _foldout.Add(_max);

            var overrideToggle = new Toggle { label = "Override" };
            _foldout.Add(overrideToggle);
            _overrideToggle = new OverrideToggle(editor, operationPool, gameData, overrideToggle, ModificationFields.FontSizes);

            _editor = editor;
            _operationPool = operationPool;
            _gameData = gameData;

            _autoToggle.SubscribeCallbackValue(OnAutoChanged).AddTo(_disposables);
            _value.ValueChanged.Subscribe(OnValueChanged).AddTo(_disposables);
            _min.ValueChanged.Subscribe(OnMinChanged).AddTo(_disposables);
            _max.ValueChanged.Subscribe(OnMaxChanged).AddTo(_disposables);
        }

        private static Label Header(ILocalizedText loc, LocalizedBinder binder, string key)
        {
            var label = new Label(loc.Get(key));
            binder.BindText(label, key);
            label.AddToClassList("text1");
            return label;
        }

        private static FloatValueView Build(EditorSettings settings, float delay,
            ILocalizedText loc, ValueRange range, string fieldPath)
        {
            var view = new FloatValueView(settings.Templates.FloatValueView, delay, loc, range, fieldPath);
            view.style.flexGrow = 1; // stretch to the Foldout's full width (VisualElements don't grow by default)
            return view;
        }

        public void Bind(IReadOnlyList<ObjectKeyTarget> targets)
        {
            KeyTrackMultiEdit.Collect(targets, t => ((TextObject)t.Object).FontSizes, t => t.Frame,
                _targets, _keyframes);
            if (_targets.Count == 0)
            {
                Unbind();
                return;
            }

            ForgetIfLevelChanged();

            var keyframe = _keyframes[0];
            _ease = keyframe.Ease;
            CurrentEase = MixedValue.TryGetCommon(_keyframes, k => k.Ease, out var commonEase)
                ? commonEase : null;
            _auto = keyframe.GetModelType() == FontSizeKeyType.Auto;

            // The representative supplies whichever half it carries; the other half is reconstructed
            // exactly as the toggle would reconstruct it, so switching after binding shows what was
            // already on screen rather than a number that appeared from nowhere.
            if (keyframe is AutoFontSizeKey auto)
            {
                _currentMin = auto.MinValue;
                _currentMax = auto.MaxValue;
                _currentValue = auto.MaxValue;
            }
            else
            {
                _currentValue = ((FontSizeKey)keyframe).Value;
                _currentMax = _currentValue;
                _currentMin = RecallMin(_targets[0]);
            }

            _foldout.style.display = DisplayStyle.Flex;
            MixedValueUI.Write(_autoToggle, !AllSameKind(), _auto);
            ApplyShape();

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
            _value.Unbind();
            _min.Unbind();
            _max.Unbind();
        }

        // ==================== Shape ====================

        private void ApplyShape()
        {
            _value.style.display = _auto ? DisplayStyle.None : DisplayStyle.Flex;
            _minLabel.style.display = _auto ? DisplayStyle.Flex : DisplayStyle.None;
            _min.style.display = _auto ? DisplayStyle.Flex : DisplayStyle.None;
            _maxLabel.style.display = _auto ? DisplayStyle.Flex : DisplayStyle.None;
            _max.style.display = _auto ? DisplayStyle.Flex : DisplayStyle.None;

            if (_auto)
            {
                _min.Bind(_currentMin);
                _min.SetMixed(MixedMask(MinOf));
                _max.Bind(_currentMax);
                _max.SetMixed(MixedMask(MaxOf));
                return;
            }

            _value.Bind(_currentValue);
            _value.SetMixed(MixedMask(ValueOf));
        }

        // A key of the OTHER kind contributes nothing rather than counting as a disagreement: the
        // toggle already shows that the selection is mixed in kind, and marking every field mixed on
        // top of it would hide the one thing the fields can still say honestly.
        private ValueMixedMask MixedMask(System.Func<IFontSizeKey, IFloat> select)
        {
            IFloat first = null;
            for (var i = 0; i < _keyframes.Count; i++)
            {
                var value = select(_keyframes[i]);
                if (value == null) continue;
                if (first == null) first = value;
                else if (!first.Equals(value)) return ValueMixedMask.All;
            }
            return ValueMixedMask.None;
        }
        private bool AllSameKind()
        {
            var kind = _keyframes[0].GetModelType();
            for (var i = 1; i < _keyframes.Count; i++)
                if (_keyframes[i].GetModelType() != kind) return false;
            return true;
        }

        private static IFloat ValueOf(IFontSizeKey keyframe) => (keyframe as FontSizeKey)?.Value;
        private static IFloat MinOf(IFontSizeKey keyframe) => (keyframe as AutoFontSizeKey)?.MinValue;
        private static IFloat MaxOf(IFontSizeKey keyframe) => (keyframe as AutoFontSizeKey)?.MaxValue;

        // ==================== Memory ====================

        private void ForgetIfLevelChanged()
        {
            var level = _gameData.ValidLevel ? _gameData.Level : null;
            if (ReferenceEquals(level, _memoryLevel)) return;
            _rememberedMin.Clear();
            _memoryLevel = level;
        }
        private void RememberMin()
        {
            if (!_auto || _currentMin == null) return;
            for (var i = 0; i < _targets.Count; i++)
                _rememberedMin[(_targets[i].ObjectId, _targets[i].Frame)] = _currentMin.Copy();
        }
        private IFloat RecallMin(ObjectKeyTarget target)
            => _rememberedMin.TryGetValue((target.ObjectId, target.Frame), out var value)
                ? value
                : new FloatValue(TextRules.AutoFontSize_Min_Default);

        // ==================== Edits ====================

        public void AddSetEase(GroupBuilder builder, EaseType ease)
        {
            if (!IsBind) return;
            _ease = ease;
            CurrentEase = ease;
            AddEdits(builder);
        }

        // Switching the toggle is a whole-keyframe replacement, which OpKeyTextFontSizeValue already
        // is - so there is no operation of its own for it, and undo puts the previous KIND back
        // along with its values.
        private void OnAutoChanged(ChangeEvent<bool> evt)
        {
            if (!IsBind) return;

            RememberMin();
            _auto = evt.newValue;

            // Both directions carry the size through the CEILING, because that is the size the text
            // is drawn at in either mode while it fits - so nothing on screen jumps at the click.
            if (_auto)
            {
                _currentMax = _currentValue;
                _currentMin = RecallMin(_targets[0]);
            }
            else _currentValue = _currentMax;

            ApplyShape();
            Commit();
        }

        private void OnValueChanged(IFloat value)
        {
            _currentValue = value;
            _currentMax = value;
            if (IsBind) Commit();
        }
        private void OnMinChanged(IFloat value)
        {
            _currentMin = value;
            if (IsBind) Commit();
        }
        private void OnMaxChanged(IFloat value)
        {
            _currentMax = value;
            _currentValue = value;
            if (IsBind) Commit();
        }

        private void Commit()
        {
            using var group = _editor.BeginGroup(_operationPool, _gameData);
            AddEdits(group);
            group.Commit();
        }

        // A fresh keyframe per bound target, never one shared instance: a keyframe carries its own
        // Frame, so reusing one would move every selected key onto the representative's. The values
        // are copied for the same reason - two keyframes sharing one IFloat would edit as one.
        private void AddEdits(GroupBuilder builder)
        {
            KeyTrackMultiEdit.AddObjectEdits(builder, typeof(OpKeyTextFontSizeValue), _targets,
                target => _auto
                    ? new AutoFontSizeKey(_currentMin.Copy(), _currentMax.Copy(), target.Frame, _ease)
                    : (IKeyframe)new FontSizeKey(_currentValue.Copy(), target.Frame, _ease));
        }

        public void Dispose()
        {
            _disposables.Dispose();
            _value.Dispose();
            _min.Dispose();
            _max.Dispose();
        }
    }
}
