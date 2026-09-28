using System;
using System.Collections.Generic;
using System.Globalization;
using System.Threading;
using BH.Core.Services;
using BH.Core.Utils;
using BH.SDK.Models;
using BH.SDK.Models.Enums.Controls;
using BH.Services.Root.Utils;
using BH.Services.Shared;
using BH.Services.Shared.Controls;
using BH.Shared.Async;
using BH.Shared.Extensions;
using BH.Shared.Localization;
using Cysharp.Threading.Tasks;
using SimpleUITK;
using SimpleUITK.Extensions;
using UniRx;
using UnityEngine.UIElements;

namespace BH.Services.Root.Views
{
    // THE SHORT ROUTE INTO SETTINGS, AND IT OWNS NOTHING. Every row writes fields Settings already has,
    // through QuickSetupPresets, and every lit button is recomputed from the settings on each push - so
    // this screen and the full one can never disagree, and changing a row in Settings is visible here as
    // Custom without anything having been stored to say so.
    //
    // CHANGES APPLY LIVE and are saved the way SettingsView saves: one debounced write, then
    // GameData.SettingsChanged, which is what SettingsApplier listens to. Picking Minimal effects over a
    // running menu background turns them off under the player's eyes, which is the preview.
    //
    // A modal over the menu (ManagedMode.View) rather than a screen: the menu stays visible around it,
    // which is what says "this is a shortcut", not a second settings screen.

    /// <summary> One-screen setup of what matters most: performance, effects, controls, language,
    /// volume. </summary>
    public class QuickSetupView : View
    {
        private const string TitleKey = "settings_quick-setup_title";
        private const string SubtitleKey = "settings_quick-setup_subtitle";
        private const string PerformanceKey = "settings_quick-setup_performance";
        private const string ComfortKey = "settings_quick-setup_comfort";
        private const string ControlsKey = "settings_quick-setup_controls";
        private const string HandednessKey = "settings_quick-setup_handedness";
        private const string LanguageKey = "settings_general_language";
        private const string VolumeKey = "settings_audio_volume";
        private const string CustomNoteKey = "settings_quick-setup_custom-note";
        private const string SystemLanguageKey = "settings_general_language_system";
        private const string AllSettingsKey = "settings_quick-setup_all-settings";
        private const string DoneKey = "settings_quick-setup_done";

        private readonly GameData _gameData;
        private readonly ILocalizedText _text;
        private readonly ControlService _controls;
        private readonly FileLoaderService _fileLoader;
        private readonly KeybindingsService _keybindings;

        private readonly Label _title;
        private readonly Label _subtitle;
        private readonly Button _close;
        private readonly Button _all;
        private readonly Button _done;

        private readonly PresetRow _performance;
        private readonly PresetRow _comfort;
        private readonly PresetRow _controlsRow;

        private readonly VisualElement _handednessRow;
        private readonly Label _handednessTitle;
        private readonly ToggleButtonGroup _handedness;

        private readonly Label _languageTitle;
        private readonly ToggleButtonGroup _language;
        private readonly List<string> _languageCodes = new();

        private readonly Label _volumeTitle;
        private readonly Slider _volume;
        private readonly Label _volumeValue;

        private readonly AsyncRunner _saveRunner;
        private readonly CompositeDisposable _disposables = new(16);
        private IDisposable _cancelDisposable;
        private UniTaskCompletionSource _closed;
        private bool _pushing;

        public QuickSetupView(GameData gameData, ILocalizedText text, ControlService controls,
            FileLoaderService fileLoader, KeybindingsService keybindings, VisualElement root)
            : base(root, ManagedMode.View)
        {
            _gameData = gameData;
            _text = text;
            _controls = controls;
            _fileLoader = fileLoader;
            _keybindings = keybindings;

            _title = Root.Q<Label>("quick-setup-title");
            _subtitle = Root.Q<Label>("quick-setup-subtitle");
            _close = Root.Q<Button>("close");
            _all = Root.Q<Button>("quick-setup-all");
            _done = Root.Q<Button>("quick-setup-done");

            var platform = controls.Platform;
            _performance = new PresetRow(Root.Q("quick-setup-performance"), PerformanceKey,
                QuickSetupPresets.Performance(platform));
            _comfort = new PresetRow(Root.Q("quick-setup-comfort"), ComfortKey, QuickSetupPresets.Comfort());
            _controlsRow = new PresetRow(Root.Q("quick-setup-controls"), ControlsKey,
                QuickSetupPresets.Controls(platform, controls.IsPresent(ControlDevice.DeviceGyro)));

            _handednessRow = Root.Q("quick-setup-handedness");
            _handednessTitle = _handednessRow.Q<Label>("quick-setup-row-title");
            _handedness = _handednessRow.Q<ToggleButtonGroup>("quick-setup-row-options");

            var languageRow = Root.Q("quick-setup-language");
            _languageTitle = languageRow.Q<Label>("quick-setup-row-title");
            _language = languageRow.Q<ToggleButtonGroup>("quick-setup-row-options");

            var volumeRow = Root.Q("quick-setup-volume");
            _volumeTitle = volumeRow.Q<Label>("quick-setup-row-title");
            _volume = volumeRow.Q<Slider>("quick-setup-volume-slider");
            _volumeValue = volumeRow.Q<Label>("quick-setup-volume-value");

            _saveRunner = new AsyncRunner(SaveAsync);
        }

        // Closing must be observable from outside for exactly one caller - the first launch, which
        // shows the tutorial offer only after this is gone. A completion source rather than a
        // Subject, because that caller awaits it once and a close that happened before the await
        // must still count.

        /// <summary> Shows this screen and waits until it closes, by any route. </summary>
        public UniTask ShowAndWaitAsync(CancellationToken token = default)
        {
            _closed ??= new UniTaskCompletionSource();
            var task = _closed.Task;

            Manager.Show<QuickSetupView>();
            return task.AttachExternalCancellation(token);
        }

        protected override void InitializeImpl()
        {
            base.InitializeImpl();

            _close.SubscribeCallback<ClickEvent>(_ => Close()).AddTo(_disposables);
            _done.SubscribeCallback<ClickEvent>(_ => Close()).AddTo(_disposables);
            _all.SubscribeCallback<ClickEvent>(_ => OpenAllSettings()).AddTo(_disposables);
            Root.SubscribeBackdropClose(Close).AddTo(_disposables);

            _performance.Build();
            _comfort.Build();
            _controlsRow.Build();
            BuildHandedness();
            BuildLanguages();

            _performance.Picked.Subscribe(preset => Apply(preset, false)).AddTo(_disposables);
            _comfort.Picked.Subscribe(preset => Apply(preset, false)).AddTo(_disposables);
            _controlsRow.Picked.Subscribe(preset => Apply(preset, true)).AddTo(_disposables);

            _handedness.SubscribeCallbackValue(OnHandednessChanged).AddTo(_disposables);
            _language.SubscribeCallbackValue(OnLanguageChanged).AddTo(_disposables);
            _volume.SubscribeCallbackValue(OnVolumeChanged).AddTo(_disposables);

            _text.LanguageChanged.Subscribe(_ => Push()).AddTo(_disposables);
            _saveRunner.AddTo(_disposables);
        }

        protected override void DisposeImpl()
        {
            base.DisposeImpl();
            _cancelDisposable?.Dispose();
            _disposables.Dispose();
            CompleteClosed();
        }

        protected override void ShowImpl()
        {
            base.ShowImpl();
            Push();
            _cancelDisposable = _keybindings.SubscribeCancelWindow(Close);
        }

        protected override void HideImpl()
        {
            base.HideImpl();
            _cancelDisposable?.Dispose();
            _cancelDisposable = null;
            CompleteClosed();
        }

        private void Close() => Hide();

        // Hidden FIRST, so the Settings screen opens over the menu rather than over this card - and
        // so a first-launch caller waiting on the close moves on while Settings is still up.
        private void OpenAllSettings()
        {
            Hide();
            Manager.Show<SettingsView>();
        }

        private void CompleteClosed()
        {
            var closed = _closed;
            _closed = null;
            closed?.TrySetResult();
        }

        private void Apply(QuickSetupPreset preset, bool controls)
        {
            if (_pushing) return;

            preset.Apply(_gameData.Settings);

            // A new mode is a new control scheme: recency, the cursor and every driver's gesture state
            // are derived from these settings - the rule every Controls panel keeps in MarkChanged.
            if (controls) _controls.ResetSession();

            Push();
            _saveRunner.CallAsync();
        }

        private void Push()
        {
            _pushing = true;
            try
            {
                _title.text = _text.Get(TitleKey);
                _subtitle.text = _text.Get(SubtitleKey);
                _all.text = _text.Get(AllSettingsKey);
                _done.text = _text.Get(DoneKey);

                var settings = _gameData.Settings;
                _performance.Push(_text, settings, CustomNoteKey);
                _comfort.Push(_text, settings, CustomNoteKey);
                _controlsRow.Push(_text, settings, CustomNoteKey);

                PushHandedness();
                PushLanguages();

                _volumeTitle.text = _text.Get(VolumeKey);
                _volume.SetValueWithoutNotify(settings.Audio.Volume);
                PushVolumeValue(settings.Audio.Volume);
            }
            finally
            {
                _pushing = false;
            }
        }

        // ============================================================
        //  Handedness - touch platforms only
        // ============================================================

        // THE ONLY ROW THAT DEPENDS ON ANOTHER ROW: a hand only matters where a thumb lays something
        // out on the screen, i.e. on a platform whose primary device is the touchscreen.
        private bool ShowsHandedness =>
            QuickSetupPresets.PrimaryDevice(_controls.Platform) == ControlDevice.Touchscreen;

        private static readonly Handedness[] HandednessOrder = { Handedness.Left, Handedness.Right };

        private void BuildHandedness()
        {
            _handednessRow.style.display = ShowsHandedness ? DisplayStyle.Flex : DisplayStyle.None;
            foreach (var _ in HandednessOrder)
                _handedness.Add(new Button { focusable = true });
        }

        private void PushHandedness()
        {
            if (!ShowsHandedness) return;

            _handednessTitle.text = _text.Get(HandednessKey);
            var buttons = _handedness.Query<Button>().ToList();
            for (var i = 0; i < HandednessOrder.Length && i < buttons.Count; i++)
                buttons[i].text = _text.Get(EnumKeys.Key(HandednessOrder[i]));

            var index = Array.IndexOf(HandednessOrder, _gameData.Settings.Controls.Touchscreen.Handedness);
            _handedness.SetSingleValueWithoutNotify(Math.Max(0, index), HandednessOrder.Length);
        }

        private void OnHandednessChanged(ChangeEvent<ToggleButtonGroupState> e)
        {
            if (_pushing) return;

            var index = e.newValue.GetFirstActiveValue();
            if (index < 0 || index >= HandednessOrder.Length) return;

            _gameData.Settings.Controls.Touchscreen.Handedness = HandednessOrder[index];
            _controls.ResetSession();
            _saveRunner.CallAsync();
        }

        // ============================================================
        //  Language
        // ============================================================

        // "System" plus every shipped locale, named in its OWN language (English, Русский): the row a
        // player looks for when the game is in a language they cannot read has to be readable to them.
        private void BuildLanguages()
        {
            _languageCodes.Clear();
            _languageCodes.Add(string.Empty);

            var available = _text.AvailableLanguages;
            if (available != null)
                foreach (var code in available)
                    if (!string.IsNullOrEmpty(code)) _languageCodes.Add(code);

            foreach (var _ in _languageCodes)
                _language.Add(new Button { focusable = true });
        }

        private void PushLanguages()
        {
            _languageTitle.text = _text.Get(LanguageKey);

            var buttons = _language.Query<Button>().ToList();
            for (var i = 0; i < _languageCodes.Count && i < buttons.Count; i++)
                buttons[i].text = i == 0 ? _text.Get(SystemLanguageKey) : NativeName(_languageCodes[i]);

            var index = _languageCodes.IndexOf(_gameData.Settings.General.Language ?? string.Empty);
            _language.SetSingleValueWithoutNotify(Math.Max(0, index), _languageCodes.Count);
        }

        private static string NativeName(string code)
        {
            try
            {
                var name = CultureInfo.GetCultureInfo(code).NativeName;
                return string.IsNullOrEmpty(name) ? code : char.ToUpperInvariant(name[0]) + name.Substring(1);
            }
            catch (CultureNotFoundException)
            {
                return code;
            }
        }

        private void OnLanguageChanged(ChangeEvent<ToggleButtonGroupState> e)
        {
            if (_pushing) return;

            var index = e.newValue.GetFirstActiveValue();
            if (index < 0 || index >= _languageCodes.Count) return;

            _gameData.Settings.General.Language = _languageCodes[index];
            _saveRunner.CallAsync();
        }

        // ============================================================
        //  Volume
        // ============================================================

        private void OnVolumeChanged(ChangeEvent<float> e)
        {
            PushVolumeValue(e.newValue);
            if (_pushing) return;

            _gameData.Settings.Audio.Volume = e.newValue;
            _saveRunner.CallAsync();
        }

        private void PushVolumeValue(float volume) =>
            _volumeValue.text = Math.Round(volume * 100f).ToString("0", CultureInfo.InvariantCulture).PadLeft(3) + "%";

        private async UniTask SaveAsync(CancellationToken token)
        {
            await _fileLoader.DebounceSave(BasePathType.PersistentData, FileNames.SettingsFileName,
                _gameData.Settings, token: token);

            _gameData.SettingsChanged();
        }

        // One question on the screen: a caption, the presets as one segmented group, and a note that
        // says what the lit preset changes - or, when none is lit, that the settings are the
        // player's own.
        private sealed class PresetRow
        {
            private readonly Label _title;
            private readonly ToggleButtonGroup _options;
            private readonly Label _note;
            private readonly string _titleKey;
            private readonly IReadOnlyList<QuickSetupPreset> _presets;
            private readonly Subject<QuickSetupPreset> _picked = new();

            public PresetRow(VisualElement root, string titleKey, IReadOnlyList<QuickSetupPreset> presets)
            {
                _title = root.Q<Label>("quick-setup-row-title");
                _options = root.Q<ToggleButtonGroup>("quick-setup-row-options");
                _note = root.Q<Label>("quick-setup-row-note");
                _titleKey = titleKey;
                _presets = presets;

                // Nothing lit is a real answer here - it is Custom - so the group may show none.
                _options.allowEmptySelection = true;
                _options.isMultipleSelection = false;
            }

            public IObservable<QuickSetupPreset> Picked => _picked;

            public void Build()
            {
                foreach (var _ in _presets)
                    _options.Add(new Button { focusable = true });

                _options.RegisterValueChangedCallback(OnChanged);
            }

            public void Push(ILocalizedText text, UserSettings settings, string customNoteKey)
            {
                _title.text = text.Get(_titleKey);

                var buttons = _options.Query<Button>().ToList();
                for (var i = 0; i < _presets.Count && i < buttons.Count; i++)
                    buttons[i].text = text.Get(_presets[i].CaptionKey);

                var match = QuickSetupPresets.IndexOfMatch(_presets, settings);
                _options.SetValueWithoutNotify(match >= 0
                    ? _options.CreateSingleOptions(match, _presets.Count)
                    : new ToggleButtonGroupState(0UL, _presets.Count));

                _note.text = text.Get(match >= 0 ? _presets[match].NoteKey : customNoteKey);
            }

            // A press on the lit button would CLEAR it (empty selection is allowed), which here would
            // mean "become Custom" - a thing a player cannot choose. So a cleared state re-applies the
            // preset that was lit, which the push that follows lights again.
            private void OnChanged(ChangeEvent<ToggleButtonGroupState> e)
            {
                var index = e.newValue.GetFirstActiveValue();
                if (index < 0) index = e.previousValue.GetFirstActiveValue();
                if (index < 0 || index >= _presets.Count) return;

                _picked.OnNext(_presets[index]);
            }
        }
    }
}
