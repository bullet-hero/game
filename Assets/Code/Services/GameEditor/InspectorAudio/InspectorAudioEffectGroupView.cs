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
using BH.Shared.Localization;
using BH.Shared.Extensions;
using UniRx;
using UnityEngine;
using UnityEngine.UIElements;

namespace BH.Services.GameEditor.InspectorAudio
{
    // The DSP captions here stay ENGLISH on purpose ("Dry Mix", "Cutoff Freq", the effect titles): they are
    // the names every mixer and plugin uses, so they stay findable. SENTENCES (toggle, mix level) are
    // translated.

    /// <summary>
    /// Generic host for one effect group's Foldout: a FieldSpec[] plus shared MixLevel and Enabled toggle
    /// drive all 11 groups; each commits the WHOLE group as one op from a private copy.
    /// </summary>
    public abstract class InspectorAudioEffectGroupView<TOp, TValue> : IDisposable
        where TOp : AudioTrackFieldOperation<TValue>
        where TValue : AudioEffect, ICopyable<TValue>, new()
    {
        // Hint keys are whole literals, never composed: LocalizationKeyAudit scans source for literals only.
        // The 11 EFFECT keys are WINDOW hints in EditorScreen.uxml (a window resolves the _header/_body pair,
        // see LocalizationKeyAudit.CollectWindowHintKeys).

        /// <summary> One float field of an effect: what it is called, what it may hold, what it
        /// falls back to, and the hint that explains it. </summary>
        public readonly struct FieldSpec
        {
            public readonly string Label;
            public readonly float Min;
            public readonly float Max;

            /// <summary> What the row's reset writes - the SDK's own value for this field. </summary>
            public readonly float Default;

            /// <summary> The FULL `hint_` key of this field's tooltip. Never a tail something prefixes. </summary>
            public readonly string HintKey;

            public readonly Func<TValue, float> Get;
            public readonly Action<TValue, float> Set;

            public FieldSpec(string label, float min, float max, float defaultValue, string hintKey,
                Func<TValue, float> get, Action<TValue, float> set)
            {
                Label = label;
                Min = min;
                Max = max;
                Default = defaultValue;
                HintKey = hintKey;
                Get = get;
                Set = set;
            }
        }

        // One key for all 11 groups: the toggle and the wet fader mean the same thing in every effect.
        private const string EnabledHintKey = "hint_editor_inspector-audio_enabled";
        private const string MixLevelHintKey = "hint_editor_inspector-audio_mix-level";

        private const string FoldoutNameSuffix = "-foldout";
        private const string ResetNameSuffix = "-reset";
        private const string ActionsNameSuffix = "-actions";

        // Foldout caption words; the FALLBACK is "on"/"off" so a missing table key never puts the key on
        // screen (the word is a READOUT). The effect's own name stays an English literal: the SDK's term
        // (AudioRules).
        private const string EnabledOnKey = "editor_inspector-audio_enabled-on";
        private const string EnabledOffKey = "editor_inspector-audio_enabled-off";

        private readonly ILocalizedText _loc;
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
            ILocalizedText loc, Func<LevelTrackEffects, TValue> getGroup, FieldSpec[] specs)
        {
            _loc = loc;
            _editor = editor;
            _operationPool = operationPool;
            _gameData = gameData;
            _getGroup = getGroup;
            _specs = specs;

            _title = title;
            _foldout = root.Q<Foldout>(foldoutName);
            SetFoldoutText(false);

            // The group's own ? and reset row is authored in EditorScreen.uxml and MOVED into the foldout's
            // header (InspectorRowActions); both names derive from foldoutName.
            var stem = foldoutName.Substring(0, foldoutName.Length - FoldoutNameSuffix.Length);
            var actions = InspectorRowActions.MoveActionsIntoHeader(_foldout, stem + ActionsNameSuffix);

            // The `?` needs no wiring at all - HintWindowButton raises its own bubbling event.
            var groupReset = actions?.Q<Button>(stem + ResetNameSuffix);
            if (groupReset != null)
                groupReset.SubscribeCallback<ClickEvent>(_ => ResetGroup()).AddTo(_disposables);

            // The two controls EVERY effect group has are prose and translate; the DSP parameters
            // below them are the names listed in the file header and stay English.
            _enabledToggle = CreateToggle(settings.Templates.AudioEffectToggle,
                _loc.Get("field_common_enabled"), _foldout);
            _enabledToggle.SubscribeCallbackValue<bool>(OnEnabledToggled).AddTo(_disposables);
            _loc.LanguageChanged.Subscribe(_ => SetFoldoutText(_enabledShown)).AddTo(_disposables);

            _mixLevelSlider = CreateSlider(settings.Templates.AudioEffectSlider,
                _loc.Get("field_common_mix-level"),
                AudioRules.MixLevel_Disabled, AudioRules.MixLevel_Enabled, _foldout,
                MixLevelHintKey, ResetMixLevel);
            _mixLevelSlider.SubscribeCallbackValue<float>(_ => OnFieldChanged()).AddTo(_disposables);

            _fields = new Slider[specs.Length];
            for (var i = 0; i < specs.Length; i++)
            {
                var index = i;
                var slider = CreateSlider(settings.Templates.AudioEffectSlider, specs[i].Label,
                    specs[i].Min, specs[i].Max, _foldout, specs[i].HintKey, () => ResetField(index));
                slider.SubscribeCallbackValue<float>(_ => OnFieldChanged()).AddTo(_disposables);
                _fields[i] = slider;
            }

            _foldout.style.display = DisplayStyle.None;
        }

        private Slider CreateSlider(VisualTreeAsset template, string label, float min, float max,
            VisualElement parent, string hintKey, Action onReset)
        {
            var container = new VisualElement { style = { flexGrow = 1 } };
            if (template != null) template.CloneTree(container);
            var slider = container.Q<Slider>("value");
            slider.label = $"{label} [{min:0.##}..{max:0.##}]";
            slider.lowValue = min;
            slider.highValue = max;
            InspectorRowActions.Wrap(container, parent, hintKey, onReset, _disposables);
            return slider;
        }

        private Toggle CreateToggle(VisualTreeAsset template, string label, VisualElement parent)
        {
            var container = new VisualElement { style = { flexGrow = 1 } };
            if (template != null) template.CloneTree(container);
            var toggle = container.Q<Toggle>("value");
            toggle.label = label;
            InspectorRowActions.Wrap(container, parent, EnabledHintKey, null, _disposables);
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

            // AN ABSENT EFFECT IS SHOWN AS ITS DEFAULT, which is the off state - the slot is null
            // until the author touches it, and CopyValue would have nothing to copy. Any edit
            // commits _current, so the first one is what puts a real object in the chain.
            _current = CopyValue(_getGroup(track.Effects) ?? new TValue());
            PushToControls(_current);
        }

        // Split out of Refresh so a reset can show what it just committed without a LevelTrack to
        // read it back from - the group reset's source is the SDK's own constructor, not the model.
        private void PushToControls(TValue value)
        {
            var enabled = AudioRules.IsActiveMixLevel(value.MixLevel);
            _enabledToggle.SetValueWithoutNotify(enabled);
            _mixLevelSlider.SetValueWithoutNotify(value.MixLevel);
            _mixLevelSlider.SetEnabled(enabled);
            SetFoldoutText(enabled);

            for (var i = 0; i < _specs.Length; i++)
                _fields[i].SetValueWithoutNotify(_specs[i].Get(value));
        }

        // Held so a language change can rebuild the caption, which nothing else would: the text is
        // COMPOSED from a name and a state, so LocalizedBinder - which writes one entry into one
        // property - has nothing it could bind here.
        private bool _enabledShown;

        private void SetFoldoutText(bool enabled)
        {
            _enabledShown = enabled;
            var state = enabled
                ? _loc.GetOr(EnabledOnKey, "on")
                : _loc.GetOr(EnabledOffKey, "off");
            _foldout.text = $"{_title} ({state})";
        }

        public void Unbind()
        {
            if (!IsBind) return;
            IsBind = false;
            _audioId = AudioId.Null;
            _audioIds.Clear();
            _foldout.style.display = DisplayStyle.None;
        }

        // MixLevel_Disabled is not "active" (AudioRules.IsActiveMixLevel is a strict >), so committing a
        // slider still at the floor would snap the toggle back off: bump to MixLevel_Enabled HERE, not in
        // OnFieldChanged (a manual drag to exactly -80 must stay -80).
        private void OnEnabledToggled(ChangeEvent<bool> evt)
        {
            if (evt.newValue && !AudioRules.IsActiveMixLevel(_mixLevelSlider.value))
                _mixLevelSlider.SetValueWithoutNotify(AudioRules.MixLevel_Enabled);
            OnFieldChanged();
        }

        /// <summary> Puts one field back to what the SDK's own constructor would give it. </summary>
        private void ResetField(int index)
        {
            if (!IsBind) return;
            _fields[index].SetValueWithoutNotify(_specs[index].Default);
            OnFieldChanged();
        }

        // The toggle is written FIRST and the slider second, because OnFieldChanged reads the
        // toggle to decide what MixLevel commits as - writing the slider alone would leave a still
        // ticked toggle pushing the default straight back up to MixLevel_Enabled.

        /// <summary> Puts the wet level back to the SDK default, which is the disabled floor. </summary>
        private void ResetMixLevel()
        {
            if (!IsBind) return;
            _enabledToggle.SetValueWithoutNotify(AudioRules.IsActiveMixLevel(AudioRules.MixLevel_Default));
            _mixLevelSlider.SetValueWithoutNotify(AudioRules.MixLevel_Default);
            OnFieldChanged();
        }

        // Bypasses OnFieldChanged: the value comes from the SDK constructor and the controls follow it.
        // Necessarily turns the effect OFF - MixLevel_Default IS MixLevel_Disabled.

        /// <summary> Puts the whole effect back to what `new TValue()` builds. </summary>
        private void ResetGroup()
        {
            if (!IsBind) return;

            _current = new TValue();
            PushToControls(_current);
            Commit();
        }

        private void OnFieldChanged()
        {
            if (!IsBind) return;

            var enabled = _enabledToggle.value;
            _mixLevelSlider.SetEnabled(enabled);
            // Off forces MixLevel_Disabled but keeps the slider position, so On restores it; On commits the
            // slider as-is (OnEnabledToggled steers it away from the floor).
            _current.MixLevel = enabled
                ? Mathf.Clamp(_mixLevelSlider.value, AudioRules.MixLevel_Disabled, AudioRules.MixLevel_Enabled)
                : AudioRules.MixLevel_Disabled;

            for (var i = 0; i < _specs.Length; i++)
            {
                var clamped = Mathf.Clamp(_fields[i].value, _specs[i].Min, _specs[i].Max);
                _specs[i].Set(_current, clamped);
                _fields[i].SetValueWithoutNotify(clamped);
            }

            SetFoldoutText(AudioRules.IsActiveMixLevel(_current.MixLevel));
            Commit();
        }

        // One operation per bound track, as a single undo step - and a FRESH copy of the value
        // per track, because AudioEffect is a reference type and one shared instance would put
        // the same object into several tracks.
        private void Commit() =>
            _editor.ExecuteForEach<TOp, AudioId>(_operationPool, _gameData, _audioIds,
                (operation, audioId) => operation.Init(audioId, CopyValue(_current)));

        // Cast via ICopyable<TValue>: a bare .Copy() binds to the class constraint's non-virtual
        // AudioEffect.Copy() (leaves hide it with new), returning a plain AudioEffect and throwing
        // InvalidCastException.
        private static TValue CopyValue(TValue value) => ((ICopyable<TValue>)value).Copy();

        public void Dispose() => _disposables.Dispose();
    }
}