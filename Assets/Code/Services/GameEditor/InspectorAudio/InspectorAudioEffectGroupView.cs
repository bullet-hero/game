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
    // THE DSP CAPTIONS IN THIS FOLDER STAY ENGLISH, decided with the author rather than skipped.
    // "Dry Mix", "Cutoff Freq", "Decay HF Ratio" and the effect titles beside them are the names
    // every mixer, plugin and tutorial uses; a Russian calque of them names nothing an author can
    // look up, and the words are what makes the parameter findable outside this editor. Everything
    // this folder says in SENTENCES - the enabled toggle, the mix level - is translated as usual.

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
    /// Every row carries a trailing `?` and a reset, and the group's own pair is authored in
    /// EditorScreen.uxml and moved into the Foldout's header - both through `Utils`'
    /// InspectorRowActions, which is also what the effect inspector uses, so the two panels'
    /// icon columns cannot drift apart.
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
        // A row's trailing pair is a per-FIELD affordance, so the hint key belongs to the field's
        // own declaration rather than to a table beside it. Every key is spelled out in full and
        // never composed from the group's name, and that is a requirement rather than a
        // preference: LocalizationKeyAudit scans C# for whole key LITERALS, so a key assembled out
        // of pieces is invisible to it and could be missing from the string table forever with
        // nothing failing. The 11 EFFECT keys go the other way and are authored in
        // EditorScreen.uxml, because those are WINDOW hints - a window resolves `_header`/`_body`
        // and never the bare key, and only the UXML scan knows to ask for the pair (see
        // LocalizationKeyAudit.CollectWindowHintKeys).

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

        // One key each across all 11 groups: the toggle and the wet fader mean exactly the same
        // thing in every effect, and 11 entries saying so would be 11 chances to say it
        // differently. Sharing a key between buttons of the SAME kind is legal and already done -
        // hint_menu_level-bot stands in two files.
        private const string EnabledHintKey = "hint_editor_inspector-audio_enabled";
        private const string MixLevelHintKey = "hint_editor_inspector-audio_mix-level";

        private const string FoldoutNameSuffix = "-foldout";
        private const string ResetNameSuffix = "-reset";
        private const string ActionsNameSuffix = "-actions";

        // The two words in the foldout caption. They were placeholders reading "on"/"off" in every
        // language, which is what this keeps as the FALLBACK rather than as the text: a key missing
        // from the table leaves the caption in the state it shipped in instead of putting the key
        // itself on screen, and that matters more here than anywhere - the word is a READOUT, so a
        // long miss reads as a value rather than as a fault.
        //
        // The effect's own name beside it is still an English literal, and deliberately out of scope
        // here: it is the SDK's own term for the effect (Lowpass, ParamEQ), spelled the same way in
        // AudioRules and in every level file.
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

            // The group's own `?` and reset are authored as one row in EditorScreen.uxml and MOVED
            // into the foldout's header - see InspectorRowActions. Both names are derived rather
            // than passed down: they are one row per foldout, and two more constructor arguments
            // spelling "-actions" and "-reset" eleven times say nothing.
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

        // Goes around OnFieldChanged on purpose: that one ASSEMBLES the value out of the controls,
        // and here the value comes from the SDK's constructor and the controls are what has to
        // follow it. Note this necessarily turns the effect OFF - MixLevel_Default IS
        // MixLevel_Disabled, and "back to the SDK default" is exactly what the button promises.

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

            SetFoldoutText(AudioRules.IsActiveMixLevel(_current.MixLevel));
            Commit();
        }

        // One operation per bound track, as a single undo step - and a FRESH copy of the value
        // per track, because AudioEffect is a reference type and one shared instance would put
        // the same object into several tracks.
        private void Commit() =>
            _editor.ExecuteForEach<TOp, AudioId>(_operationPool, _gameData, _audioIds,
                (operation, audioId) => operation.Init(audioId, CopyValue(_current)));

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