using System.Collections.Generic;
using System;
using BH.Core;
using BH.GameEditor;
using BH.GameEditor.Base;
using BH.GameEditor.Services;
using BH.SDK.Models.Audio;
using BH.SDK.Models.AudioEffects;
using BH.SDK.Models.Interfaces;
using BH.SDK.Models.Primitives;
using BH.SDK.Rules;
using BH.Services.GameEditor.Settings;
using BH.Services.GameEditor.Utils;
using BH.Services.Shared;
using BH.Shared.Extensions;
using UniRx;
using UnityEngine;
using UnityEngine.UIElements;

namespace BH.Services.GameEditor.InspectorAudio
{
    /// <summary>
    /// Generic host for one LevelTrackEffects.Xxx group's Foldout (Lowpass..ParamEQ) - covers all
    /// 11 groups, which unlike EffectObject's Shape/Angle/Scale/Color are all plain-float models
    /// with no polymorphic/dropdown variants (see AudioEffects/*.cs - every field is just a float
    /// with an AudioRules min/max), so a declarative field list (FieldSpec[]) plus a shared
    /// MixLevel field (every AudioEffect subclass has one) is enough to drive all of them without
    /// duplicating the Foldout/field-wiring/commit boilerplate 11 times.
    ///
    /// Fields are Sliders built from EditorSettings.Templates.AudioEffectSlider (Assets/UI Toolkit/
    /// UXML/Values/AudioEffectSliderView.uxml) - same "CloneTree into a wrapper, Q by name" idiom
    /// FloatValueView uses for its own template. MixLevel gets an extra Enabled Toggle
    /// (EditorSettings.Templates.AudioEffectToggle) right next to it: AudioRules.MixLevel_Disabled
    /// (-80dB) is this codebase's "effect off" convention (see AudioRules.IsActiveMixLevel), so the
    /// toggle is the explicit UI for that - off always commits MixLevel_Disabled regardless of
    /// where the slider sits, on commits the slider's own value (see OnFieldChanged).
    ///
    /// Same "one op per group, not per sub-field" granularity EffectObject's Shape/Angle/Scale/
    /// Color groups use. Field edits mutate a private working copy (_current, obtained via
    /// ICopyable.Copy() so it's never the same reference the model/operation cache holds - see
    /// AudioTrackFieldOperation's Undo-cache comment) and commit the WHOLE group on any change.
    /// </summary>
    public abstract class InspectorAudioEffectGroupView<TOp, TValue> : IDisposable
        where TOp : AudioTrackFieldOperation<TValue>
        where TValue : AudioEffect, ICopyable<TValue>, new()
    {
        public readonly struct FieldSpec
        {
            public readonly string Label;
            public readonly float Min;
            public readonly float Max;
            public readonly Func<TValue, float> Get;
            public readonly Action<TValue, float> Set;

            public FieldSpec(string label, float min, float max, Func<TValue, float> get, Action<TValue, float> set)
            {
                Label = label;
                Min = min;
                Max = max;
                Get = get;
                Set = set;
            }
        }

        // Placeholder until this hooks into the real localization system - keep both strings here
        // (not inlined into the interpolation below) so they're the single spot to swap for a
        // localized lookup later.
        private static readonly string EnabledOnLabel = "on";
        private static readonly string EnabledOffLabel = "off";

        private readonly LevelEditor _editor;
        private readonly OperationPool _operationPool;
        private readonly GameData _gameData;
        private readonly Func<LevelTrackEffects, TValue> _getGroup;
        private readonly FieldSpec[] _specs;
        private readonly string _title;

        private readonly Foldout _foldout;
        private readonly Toggle _enabledToggle;
        private readonly Slider _mixLevelSlider;
        private readonly Slider[] _fields;

        private readonly CompositeDisposable _disposables = new(16);

        private TValue _current = new();
        // The representative track - what every READ shows. _audioIds is what edits fan out over.
        private AudioId _audioId = AudioId.Null;
        private readonly List<AudioId> _audioIds = new();
        public bool IsBind { get; private set; }

        protected InspectorAudioEffectGroupView(VisualElement root, string foldoutName, string title,
            EditorSettings settings, LevelEditor editor, OperationPool operationPool, GameData gameData,
            Func<LevelTrackEffects, TValue> getGroup, FieldSpec[] specs)
        {
            _editor = editor;
            _operationPool = operationPool;
            _gameData = gameData;
            _getGroup = getGroup;
            _specs = specs;

            _title = title;
            _foldout = root.Q<Foldout>(foldoutName);
            SetFoldoutText(false);

            _enabledToggle = CreateToggle(settings.Templates.AudioEffectToggle, "Enabled", _foldout);
            _enabledToggle.SubscribeCallbackValue<bool>(OnEnabledToggled).AddTo(_disposables);

            _mixLevelSlider = CreateSlider(settings.Templates.AudioEffectSlider, "Mix Level",
                AudioRules.MixLevel_Disabled, AudioRules.MixLevel_Enabled, _foldout);
            _mixLevelSlider.SubscribeCallbackValue<float>(_ => OnFieldChanged()).AddTo(_disposables);

            _fields = new Slider[specs.Length];
            for (var i = 0; i < specs.Length; i++)
            {
                var slider = CreateSlider(settings.Templates.AudioEffectSlider, specs[i].Label, specs[i].Min, specs[i].Max, _foldout);
                slider.SubscribeCallbackValue<float>(_ => OnFieldChanged()).AddTo(_disposables);
                _fields[i] = slider;
            }

            _foldout.style.display = DisplayStyle.None;
        }

        private static Slider CreateSlider(VisualTreeAsset template, string label, float min, float max, VisualElement parent)
        {
            var container = new VisualElement { style = { flexGrow = 1 } };
            if (template != null) template.CloneTree(container);
            var slider = container.Q<Slider>("value");
            slider.label = $"{label} [{min:0.##}..{max:0.##}]";
            slider.lowValue = min;
            slider.highValue = max;
            parent.Add(container);
            return slider;
        }
        private static Toggle CreateToggle(VisualTreeAsset template, string label, VisualElement parent)
        {
            var container = new VisualElement { style = { flexGrow = 1 } };
            if (template != null) template.CloneTree(container);
            var toggle = container.Q<Toggle>("value");
            toggle.label = label;
            parent.Add(container);
            return toggle;
        }

        public void Bind(IReadOnlyList<AudioId> audioIds, LevelTrack track)
        {
            _audioIds.Clear();
            if (audioIds != null) _audioIds.AddRange(audioIds);
            _audioId = _audioIds.Count > 0 ? _audioIds[0] : AudioId.Null;

            IsBind = _audioIds.Count > 0;
            _foldout.style.display = IsBind ? DisplayStyle.Flex : DisplayStyle.None;
            if (IsBind) Refresh(track);
        }
        public void Refresh(LevelTrack track)
        {
            if (!IsBind) return;

            _current = CopyValue(_getGroup(track.Effects));

            var enabled = AudioRules.IsActiveMixLevel(_current.MixLevel);
            _enabledToggle.SetValueWithoutNotify(enabled);
            _mixLevelSlider.SetValueWithoutNotify(_current.MixLevel);
            _mixLevelSlider.SetEnabled(enabled);
            SetFoldoutText(enabled);

            for (var i = 0; i < _specs.Length; i++)
                _fields[i].SetValueWithoutNotify(_specs[i].Get(_current));
        }
        private void SetFoldoutText(bool enabled) =>
            _foldout.text = $"{_title} ({(enabled ? EnabledOnLabel : EnabledOffLabel)})";
        public void Unbind()
        {
            if (!IsBind) return;
            IsBind = false;
            _audioId = AudioId.Null;
            _audioIds.Clear();
            _foldout.style.display = DisplayStyle.None;
        }

        // Only fires on a genuine user click of the Enabled toggle, never on a slider drag (see
        // OnFieldChanged). MixLevel_Disabled itself doesn't count as "active"
        // (AudioRules.IsActiveMixLevel is a strict >), so if the slider is still sitting at the
        // floor (e.g. a fresh effect, whose MixLevel defaults to MixLevel_Disabled) when the
        // toggle flips on, committing the slider's value as-is would silently no-op - the next
        // Refresh() would immediately read it back as still-inactive and snap the toggle back
        // off. Bump it up to MixLevel_Enabled here so flipping the toggle on always actually
        // turns the effect on - deliberately NOT done in OnFieldChanged itself, or dragging the
        // slider down to exactly -80 by hand would get silently forced back to 0 too.
        private void OnEnabledToggled(ChangeEvent<bool> evt)
        {
            if (evt.newValue && !AudioRules.IsActiveMixLevel(_mixLevelSlider.value))
                _mixLevelSlider.SetValueWithoutNotify(AudioRules.MixLevel_Enabled);
            OnFieldChanged();
        }

        private void OnFieldChanged()
        {
            if (!IsBind) return;

            var enabled = _enabledToggle.value;
            _mixLevelSlider.SetEnabled(enabled);
            // Off always forces MixLevel_Disabled, ignoring wherever the slider currently sits -
            // its position is kept (not reset) so turning back on restores that same level. On
            // commits the slider's own value as-is, including exactly MixLevel_Disabled if the
            // author deliberately dragged it there - see OnEnabledToggled for the one case that
            // needs to steer away from that value instead of committing it.
            _current.MixLevel = enabled
                ? Mathf.Clamp(_mixLevelSlider.value, AudioRules.MixLevel_Disabled, AudioRules.MixLevel_Enabled)
                : AudioRules.MixLevel_Disabled;

            for (var i = 0; i < _specs.Length; i++)
            {
                var clamped = Mathf.Clamp(_fields[i].value, _specs[i].Min, _specs[i].Max);
                _specs[i].Set(_current, clamped);
                _fields[i].SetValueWithoutNotify(clamped);
            }

            // One operation per bound track, as a single undo step - and a FRESH copy of the value
            // per track, because AudioEffect is a reference type and one shared instance would put
            // the same object into several tracks.
            _editor.ExecuteForEach<TOp, AudioId>(_operationPool, _gameData, _audioIds,
                (operation, audioId) => operation.Init(audioId, CopyValue(_current)));
        }

        // AudioEffect (the class constraint) declares its OWN non-virtual Copy() (via
        // ICopyable<AudioEffect>), which every AudioXxx leaf then hides with `new AudioXxx Copy()`
        // (its own ICopyable<AudioXxx> implementation) rather than overriding - so calling
        // .Copy() directly on a bare TValue resolves to the CLASS constraint's AudioEffect.Copy()
        // (class constraints take priority over interface constraints in generic member lookup),
        // silently returning a plain AudioEffect instead of the real TValue and throwing
        // InvalidCastException on the (TValue) cast. Casting to ICopyable<TValue> first forces
        // the interface dispatch, which correctly resolves to the leaf's own Copy().
        private static TValue CopyValue(TValue value) => ((ICopyable<TValue>)value).Copy();

        public void Dispose() => _disposables.Dispose();
    }
}
