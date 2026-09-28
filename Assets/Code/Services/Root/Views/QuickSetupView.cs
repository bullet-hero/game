using System;
using System.Collections.Generic;
using System.Globalization;
using System.Threading;
using BH.Core.Services;
using BH.Core.Utils;
using BH.SDK.Models;
using BH.Services.Root.Services;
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
    // THE SHORT ROUTE INTO SETTINGS, AND IT OWNS NOTHING. Every answer writes fields Settings already
    // has, through QuickSetupPresets, and every lit answer is recomputed from the settings on each
    // push - so this and the full screen can never disagree, and changing a row in Settings shows here
    // as no answer lit, without anything having been stored to say so.
    //
    // A QUESTIONNAIRE, ONE CATEGORY PER PAGE: language and sound first (a player who cannot read the
    // language cannot answer anything after it), then graphics, then controls - which asks nothing
    // and points at the tutorial, since a scheme is chosen by trying it. Pages are free to visit in
    // any order; Next only suggests one.
    //
    // CHANGES APPLY LIVE and are saved the way SettingsView saves: one debounced write, then
    // GameData.SettingsChanged, which is what SettingsApplier listens to. Picking Minimal effects over
    // a running menu background turns them off under the player's eyes, which is the preview.
    //
    // A modal (ManagedMode.View) rather than a screen: what it was opened over stays visible around
    // it, which is what says "this is a shortcut", not a second settings screen.
    //
    // ONLY A BUTTON CLOSES IT - the cross, or Done on the last page. On a first launch closing it is
    // what hands over to the tutorial offer, so a stray tap on the backdrop or an accidental Back (an
    // Android edge swipe) must not skip the questionnaire: the backdrop has no close handler, and Back
    // is claimed as the topmost window and swallowed - leaving it unclaimed would hand the press to
    // the Settings screen or whatever else lies underneath.

    /// <summary> The Quick Setup questionnaire: language, volume, performance, effects, and the way
    /// to the tutorial. </summary>
    public class QuickSetupView : View
    {
        private const string TitleKey = "settings_quick-setup_title";
        private const string PageLanguageKey = "settings_quick-setup_page-language";
        private const string PageGraphicsKey = "settings_quick-setup_page-graphics";
        private const string PageControlsKey = "settings_quick-setup_page-controls";
        private const string PerformanceKey = "settings_quick-setup_performance";
        private const string ComfortKey = "settings_quick-setup_comfort";
        private const string LanguageKey = "settings_general_language";
        private const string VolumeKey = "settings_audio_volume";
        private const string CustomNoteKey = "settings_quick-setup_custom-note";
        private const string DefaultBadgeKey = "settings_quick-setup_default-badge";
        private const string SystemLanguageKey = "settings_general_language_system";
        private const string ControlsTextKey = "settings_quick-setup_controls-text";
        private const string OpenTutorialKey = "settings_quick-setup_open-tutorial";
        private const string TutorialElsewhereKey = "settings_quick-setup_tutorial-elsewhere";
        private const string AllSettingsKey = "settings_quick-setup_all-settings";
        private const string BackKey = "settings_quick-setup_back";
        private const string NextKey = "settings_quick-setup_next";
        private const string DoneKey = "settings_quick-setup_done";

        private const string SandboxScopeKey = "Sandbox";

        private readonly GameData _gameData;
        private readonly ILocalizedText _text;
        private readonly FileLoaderService _fileLoader;
        private readonly KeybindingsService _keybindings;
        private readonly ScopeManager _scopeManager;

        private readonly Label _title;
        private readonly Button _close;
        private readonly Button _all;
        private readonly Button _back;
        private readonly Button _next;
        private readonly ScrollView _scroll;

        private readonly Button[] _steps;
        private readonly VisualElement[] _pages;
        private readonly string[] _stepKeys = { PageLanguageKey, PageGraphicsKey, PageControlsKey };
        private int _page;

        private readonly Question _language;
        private readonly Question _performance;
        private readonly Question _comfort;
        private readonly List<string> _languageCodes = new();
        private readonly IReadOnlyList<QuickSetupPreset> _performancePresets;
        private readonly IReadOnlyList<QuickSetupPreset> _comfortPresets;

        private readonly Label _volumeTitle;
        private readonly Slider _volume;
        private readonly Label _volumeValue;

        private readonly Label _controlsTitle;
        private readonly Label _controlsText;
        private readonly Button _openTutorial;
        private readonly Label _tutorialNote;

        private readonly Subject<Unit> _closedSubject = new();
        private readonly AsyncRunner _saveRunner;
        private readonly CompositeDisposable _disposables = new(16);
        private IDisposable _cancelDisposable;
        private UniTaskCompletionSource _closed;
        private bool _pushing;

        public QuickSetupView(GameData gameData, ILocalizedText text, ControlService controls,
            FileLoaderService fileLoader, KeybindingsService keybindings, ScopeManager scopeManager,
            VisualElement root)
            : base(root, ManagedMode.View)
        {
            _gameData = gameData;
            _text = text;
            _fileLoader = fileLoader;
            _keybindings = keybindings;
            _scopeManager = scopeManager;

            _title = Root.Q<Label>("quick-setup-title");
            _close = Root.Q<Button>("close");
            _all = Root.Q<Button>("quick-setup-all");
            _back = Root.Q<Button>("quick-setup-back");
            _next = Root.Q<Button>("quick-setup-next");
            _scroll = Root.Q<ScrollView>("quick-setup-pages");

            _steps = new[]
            {
                Root.Q<Button>("quick-setup-step-language"),
                Root.Q<Button>("quick-setup-step-graphics"),
                Root.Q<Button>("quick-setup-step-controls"),
            };
            _pages = new[]
            {
                Root.Q("quick-setup-page-language"),
                Root.Q("quick-setup-page-graphics"),
                Root.Q("quick-setup-page-controls"),
            };

            _performancePresets = QuickSetupPresets.Performance(controls.Platform);
            _comfortPresets = QuickSetupPresets.Comfort();

            _language = new Question(Root.Q("quick-setup-language"), LanguageKey, true);
            _performance = new Question(Root.Q("quick-setup-performance"), PerformanceKey, false);
            _comfort = new Question(Root.Q("quick-setup-comfort"), ComfortKey, false);

            _volumeTitle = Root.Q<Label>("quick-setup-volume-title");
            _volume = Root.Q<Slider>("quick-setup-volume-slider");
            _volumeValue = Root.Q<Label>("quick-setup-volume-value");

            _controlsTitle = Root.Q<Label>("quick-setup-controls-title");
            _controlsText = Root.Q<Label>("quick-setup-controls-text");
            _openTutorial = Root.Q<Button>("quick-setup-open-tutorial");
            _tutorialNote = Root.Q<Label>("quick-setup-tutorial-note");

            _saveRunner = new AsyncRunner(SaveAsync);
        }

        /// <summary> Fires every time this closes, by any route. </summary>
        public IObservable<Unit> Closed => _closedSubject;

        // Closing must be awaitable for exactly one caller - the first launch, which shows the
        // tutorial offer only after this is gone. A completion source rather than the Subject above,
        // because that caller awaits it once and a close that happened before the await must still
        // count.

        /// <summary> Shows this and waits until it closes, by any route. </summary>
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
            _all.SubscribeCallback<ClickEvent>(_ => OpenAllSettings()).AddTo(_disposables);
            _back.SubscribeCallback<ClickEvent>(_ => SelectPage(_page - 1)).AddTo(_disposables);
            _next.SubscribeCallback<ClickEvent>(_ => Next()).AddTo(_disposables);
            _openTutorial.SubscribeCallback<ClickEvent>(_ => OpenTutorial()).AddTo(_disposables);

            for (var i = 0; i < _steps.Length; i++)
            {
                var page = i;
                _steps[i].SubscribeCallback<ClickEvent>(_ => SelectPage(page)).AddTo(_disposables);
            }

            BuildLanguages();
            _performance.Build(_performancePresets.Count);
            _comfort.Build(_comfortPresets.Count);

            _language.Picked.Subscribe(OnLanguagePicked).AddTo(_disposables);
            _performance.Picked.Subscribe(i => Apply(_performancePresets[i])).AddTo(_disposables);
            _comfort.Picked.Subscribe(i => Apply(_comfortPresets[i])).AddTo(_disposables);
            _volume.SubscribeCallbackValue(OnVolumeChanged).AddTo(_disposables);

            _text.LanguageChanged.Subscribe(_ => Push()).AddTo(_disposables);
            _saveRunner.AddTo(_disposables);
            _closedSubject.AddTo(_disposables);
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
            SelectPage(0);
            Push();
            _cancelDisposable = _keybindings.SubscribeCancelWindow(static () => { }); // swallowed, see header
        }

        protected override void HideImpl()
        {
            base.HideImpl();
            _cancelDisposable?.Dispose();
            _cancelDisposable = null;
            CompleteClosed();
            _closedSubject.OnNext(Unit.Default);
        }

        private void Close() => Hide();

        // From Settings the full screen is already underneath, so this only steps aside; from the
        // first launch it is not, and it is opened after this is hidden - so Settings lands over the
        // menu rather than over this card, and the caller waiting on the close moves on meanwhile.
        private void OpenAllSettings()
        {
            Hide();
            if (!Manager.IsVisible<SettingsView>()) Manager.Show<SettingsView>();
        }

        private void CompleteClosed()
        {
            var closed = _closed;
            _closed = null;
            closed?.TrySetResult();
        }

        // ============================================================
        //  Pages
        // ============================================================

        private bool IsLastPage => _page >= _pages.Length - 1;

        private void Next()
        {
            if (IsLastPage) Close();
            else SelectPage(_page + 1);
        }

        private void SelectPage(int page)
        {
            if (page < 0 || page >= _pages.Length) return;

            _page = page;
            for (var i = 0; i < _pages.Length; i++)
            {
                _pages[i].style.display = i == page ? DisplayStyle.Flex : DisplayStyle.None;
                _steps[i].SetCheckedPseudoState(i == page);
            }

            _back.style.visibility = page == 0 ? Visibility.Hidden : Visibility.Visible;
            _next.text = _text.Get(IsLastPage ? DoneKey : NextKey);
            _scroll.scrollOffset = UnityEngine.Vector2.zero;
        }

        private void Push()
        {
            _pushing = true;
            try
            {
                _title.text = _text.Get(TitleKey);
                _all.text = _text.Get(AllSettingsKey);
                _back.text = _text.Get(BackKey);
                _next.text = _text.Get(IsLastPage ? DoneKey : NextKey);
                for (var i = 0; i < _steps.Length; i++)
                    _steps[i].text = (i + 1).ToString(CultureInfo.InvariantCulture) + ". " + _text.Get(_stepKeys[i]);

                var settings = _gameData.Settings;
                PushLanguages();
                _performance.Push(_text, _performancePresets, settings);
                _comfort.Push(_text, _comfortPresets, settings);

                _volumeTitle.text = _text.Get(VolumeKey);
                _volume.SetValueWithoutNotify(settings.Audio.Volume);
                PushVolumeValue(settings.Audio.Volume);

                PushControls();
            }
            finally
            {
                _pushing = false;
            }
        }

        private void Apply(QuickSetupPreset preset)
        {
            if (_pushing) return;

            preset.Apply(_gameData.Settings);
            Push();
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
                    if (!string.IsNullOrEmpty(code))
                        _languageCodes.Add(code);

            _language.Build(_languageCodes.Count);
        }

        private void PushLanguages()
        {
            var captions = new string[_languageCodes.Count];
            for (var i = 0; i < captions.Length; i++)
                captions[i] = i == 0 ? _text.Get(SystemLanguageKey) : NativeName(_languageCodes[i]);

            var index = _languageCodes.IndexOf(_gameData.Settings.General.Language ?? string.Empty);
            _language.Push(_text, captions, null, -1, index);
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

        private void OnLanguagePicked(int index)
        {
            if (_pushing || index < 0 || index >= _languageCodes.Count) return;

            _gameData.Settings.General.Language = _languageCodes[index];
            Push();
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

        // ============================================================
        //  Controls - a pointer to the tutorial
        // ============================================================

        // THE TUTORIAL IS A SCREEN SWAP, so it is offered only where a swap loses nothing: the menu,
        // and the sandbox itself (which it restarts). Over a run or the editor it would throw away the
        // run or an unsaved level, and Settings is reachable from both - there the button stays and
        // says where to find it instead.
        private bool CanOpenTutorial
        {
            get
            {
                var key = _scopeManager.ActiveKey;
                return key == _scopeManager.BootKey || key == SandboxScopeKey;
            }
        }

        private void PushControls()
        {
            _controlsTitle.text = _text.Get(PageControlsKey);
            _controlsText.text = _text.Get(ControlsTextKey);
            _openTutorial.text = _text.Get(OpenTutorialKey);

            var can = CanOpenTutorial;
            _openTutorial.SetEnabled(can);
            _tutorialNote.text = can ? string.Empty : _text.Get(TutorialElsewhereKey);
            _tutorialNote.style.display = can ? DisplayStyle.None : DisplayStyle.Flex;
        }

        // The request is a session flag the sandbox reads on start (GameData.TutorialRequested),
        // because the tutorial is sandbox state and this layer cannot see it. Settings is app-wide and
        // would outlive the swap, so it is put away first.
        private void OpenTutorial()
        {
            if (!CanOpenTutorial) return;

            _gameData.TutorialRequested = true;
            Hide();
            if (Manager.IsVisible<SettingsView>()) Manager.Hide<SettingsView>();
            _scopeManager.Load(SandboxScopeKey);
        }

        private async UniTask SaveAsync(CancellationToken token)
        {
            await _fileLoader.DebounceSave(BasePathType.PersistentData, FileNames.SettingsFileName,
                _gameData.Settings, token: token);

            _gameData.SettingsChanged();
        }

        // ============================================================
        //  Question
        // ============================================================

        // ONE QUESTION: its title, a warning line shown only when no answer is lit, and the answers as
        // cards - caption, an optional "default" badge, and one line of description. The cards are
        // built once, their text is pushed on every change, and a press reports the INDEX; the owner
        // decides what an index means, which is what lets languages and presets share this.
        private sealed class Question
        {
            private readonly VisualElement _root;
            private readonly Label _title;
            private readonly Label _note;
            private readonly VisualElement _options;
            private readonly string _titleKey;
            private readonly List<Card> _cards = new();
            private readonly Subject<int> _picked = new();

            public Question(VisualElement root, string titleKey, bool grid)
            {
                _root = root;
                _titleKey = titleKey;

                _title = new Label();
                _title.AddToClassList("text1");
                _title.AddToClassList("quick-setup-question-title");
                root.Add(_title);

                _note = new Label();
                _note.AddToClassList("text1");
                _note.AddToClassList("quick-setup-question-note");
                root.Add(_note);

                _options = new VisualElement();
                _options.AddToClassList("quick-setup-options");
                if (grid) _options.AddToClassList("quick-setup-options--grid");
                root.Add(_options);
            }

            public IObservable<int> Picked => _picked;

            public void Build(int count)
            {
                for (var i = 0; i < count; i++)
                {
                    var index = i;
                    var card = new Card();
                    card.Button.RegisterCallback<ClickEvent>(_ => _picked.OnNext(index));
                    _options.Add(card.Button);
                    _cards.Add(card);
                }
            }

            public void Push(ILocalizedText text, IReadOnlyList<QuickSetupPreset> presets, UserSettings settings)
            {
                var captions = new string[presets.Count];
                var descriptions = new string[presets.Count];
                var defaultIndex = -1;
                for (var i = 0; i < presets.Count; i++)
                {
                    captions[i] = text.Get(presets[i].CaptionKey);
                    descriptions[i] = text.Get(presets[i].NoteKey);
                    if (presets[i].IsDefault) defaultIndex = i;
                }

                Push(text, captions, descriptions, defaultIndex, QuickSetupPresets.IndexOfMatch(presets, settings));
            }

            public void Push(ILocalizedText text, string[] captions, string[] descriptions, int defaultIndex,
                int selected)
            {
                _title.text = text.Get(_titleKey);
                _note.text = selected < 0 ? text.Get(CustomNoteKey) : string.Empty;
                _note.style.display = selected < 0 ? DisplayStyle.Flex : DisplayStyle.None;

                var badge = text.Get(DefaultBadgeKey);
                for (var i = 0; i < _cards.Count && i < captions.Length; i++)
                {
                    var description = descriptions != null && i < descriptions.Length ? descriptions[i] : null;
                    _cards[i].Set(captions[i], description, i == defaultIndex ? badge : null, i == selected);
                }
            }

            public override string ToString() => _root.name;
        }

        private sealed class Card
        {
            public readonly Button Button;
            private readonly Label _caption;
            private readonly Label _badge;
            private readonly Label _description;

            public Card()
            {
                Button = new Button { focusable = true };
                Button.AddToClassList("btn-check1");
                Button.AddToClassList("quick-setup-option");

                var head = new VisualElement { pickingMode = PickingMode.Ignore };
                head.AddToClassList("quick-setup-option-head");
                Button.Add(head);

                _caption = Text("quick-setup-option-caption");
                head.Add(_caption);

                _badge = Text("quick-setup-option-badge");
                head.Add(_badge);

                _description = Text("quick-setup-option-description");
                Button.Add(_description);
            }

            private static Label Text(string className)
            {
                var label = new Label { pickingMode = PickingMode.Ignore };
                label.AddToClassList("text1");
                label.AddToClassList(className);
                return label;
            }

            public void Set(string caption, string description, string badge, bool selected)
            {
                _caption.text = caption;

                _badge.text = badge ?? string.Empty;
                _badge.style.display = string.IsNullOrEmpty(badge) ? DisplayStyle.None : DisplayStyle.Flex;

                _description.text = description ?? string.Empty;
                _description.style.display = string.IsNullOrEmpty(description) ? DisplayStyle.None : DisplayStyle.Flex;

                Button.SetCheckedPseudoState(selected);
            }
        }
    }
}