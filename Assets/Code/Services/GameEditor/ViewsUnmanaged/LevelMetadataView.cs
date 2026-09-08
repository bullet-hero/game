using System;
using System.Collections.Generic;
using BH.Core.Utils;
using BH.GameEditor;
using BH.GameEditor.Base;
using BH.GameEditor.Composites.Values;
using BH.GameEditor.Operations;
using BH.GameEditor.Services;
using BH.SDK.Models.Enums.Meta;
using BH.SDK.Models.Interfaces.Values;
using BH.SDK.Models.Meta;
using BH.Services.GameEditor.Inspector.Contextual;
using BH.Services.GameEditor.Services;
using BH.Services.GameEditor.Settings;
using BH.Services.GameEditor.Utils;
using BH.Services.Shared;
using BH.Services.Shared.Progress;
using BH.Shared.Extensions;
using SimpleUITK;
using UniRx;
using UnityEngine.UIElements;
using BH.Shared.Localization;

namespace BH.Services.GameEditor.ViewsUnmanaged
{
    // The level-wide half of metadata.json: identity (name/description), the terms it is published
    // under, what it contains, and who made it. Per-resource attribution is NOT here - a
    // ResourceMeta record is about exactly one resource, so it is edited from that resource's own
    // row on the Textures/Audios/Fonts tabs (see BaseLevelResourceView), where it cannot drift out
    // of step with the resources that actually exist.
    //
    // Every commit is one operation on the whole field/list (see OpMetaLevelAuthors' own comment on
    // why lists are replaced rather than patched), so one edit is one undo step.
    //
    // The level's own timeline shape (Level.Settings, level.json) is deliberately NOT here - it is
    // a different aggregate entirely and lives on the Core tab next to this one (LevelCoreView).

    public class LevelMetadataView : View
    {
        private readonly GameData _gameData;
        private readonly LevelEditor _levelEditor;
        private readonly OperationPool _operationPool;
        private readonly StringLocalizedEditorView _localizedEditor;

        private readonly StringValueView _levelName;
        private readonly StringValueView _levelDescription;
        private readonly LicenseValueView _levelLicense;
        private readonly AuthorsEditorView _levelAuthors;

        // Comma-separated, and the SPLIT is this view's job rather than the model's: LevelMeta
        // holds a list, and how a person types a list is a UI decision that a file format has no
        // business knowing.
        private readonly TextField _tags;

        private readonly DropdownField _ageRating;
        private readonly LocalizedEnumDropdown<AgeRating> _ageRatingChoices;
        private readonly VisualElement _descriptors;
        private readonly Dictionary<ContentDescriptor, Toggle> _descriptorToggles = new();

        private readonly LevelLogoService _logoService;
        private readonly BusyGateService _busy;
        private readonly Image _logoPreview;
        private readonly Label _logoStatus;
        private readonly Button _logoBrowse;
        private readonly Button _logoRemove;

        private readonly CompositeDisposable _disposables;

        private readonly ILocalizedText _text;

        public LevelMetadataView(GameData gameData, LevelEditor levelEditor, OperationPool operationPool,
            StringLocalizedEditorView localizedEditor, EditorSettings editorSettings,
            LevelLogoService logoService, ILocalizedText text, BusyGateService busy,
            VisualElement root) : base(root)
        {
            _text = text;
            _gameData = gameData;
            _levelEditor = levelEditor;
            _operationPool = operationPool;
            _localizedEditor = localizedEditor;
            _logoService = logoService;
            _busy = busy;

            _levelName = new StringValueView(root.Q<VisualElement>("metadata-level-name-value"), _text);
            _levelDescription = new StringValueView(root.Q<VisualElement>("metadata-level-description-value"), _text);
            _levelLicense = new LicenseValueView(root.Q<VisualElement>("metadata-level-license"), _text, editorSettings.LicenseInfo);
            _levelAuthors = new AuthorsEditorView(root.Q<VisualElement>("metadata-level-authors-list"),
                root.Q<Button>("metadata-level-authors-add"), editorSettings.Templates.AuthorItem,
                localizedEditor, _text);

            _logoPreview = root.Q<Image>("metadata-level-logo-preview");
            _logoStatus = root.Q<Label>("metadata-level-logo-status");
            _logoBrowse = root.Q<Button>("metadata-level-logo-browse");
            _logoRemove = root.Q<Button>("metadata-level-logo-remove");

            _tags = root.Q<TextField>("metadata-level-tags-value");
            _ageRating = root.Q<DropdownField>("metadata-level-age-rating");
            _descriptors = root.Q<VisualElement>("metadata-level-descriptors");
            _ageRatingChoices = new LocalizedEnumDropdown<AgeRating>(_ageRating, text);

            _disposables = new CompositeDisposable(16);
        }

        protected override void InitializeImpl()
        {
            base.InitializeImpl();

            _levelName.ValueChanged.Subscribe(OnLevelNameChanged).AddTo(_disposables);
            _levelName.EditLocalizedRequested.Subscribe(NameRequested).AddTo(_disposables);
            _levelDescription.ValueChanged.Subscribe(OnLevelDescriptionChanged).AddTo(_disposables);
            _levelDescription.EditLocalizedRequested.Subscribe(DescriptionRequested).AddTo(_disposables);
            _levelLicense.ValueChanged.Subscribe(OnLevelLicenseChanged).AddTo(_disposables);
            _levelAuthors.Changed.Subscribe(OnLevelAuthorsChanged).AddTo(_disposables);
            _ageRatingChoices.Register().AddTo(_disposables);
            _ageRating.SubscribeCallbackValue(OnAgeRatingChanged).AddTo(_disposables);

            _logoBrowse.SubscribeCallback<ClickEvent>(OnLogoBrowseClicked).AddTo(_disposables);
            _logoRemove.SubscribeCallback<ClickEvent>(OnLogoRemoveClicked).AddTo(_disposables);
            _logoBrowse.SetEnabled(_logoService.CanBrowse);
            _logoService.Changed.Subscribe(LogoChanged).AddTo(_disposables);

            BuildDescriptorToggles();

            _tags.SubscribeCallbackValue(ApplyTags).AddTo(_disposables);
            _levelEditor.AnyApplied.Subscribe(AnyApplied).AddTo(_disposables);

            return;
            void LogoChanged(Unit _) => RefreshLogo();
            void NameRequested(Unit _) => OnEditLocalizedNameRequested();
            void DescriptionRequested(Unit _) => OnEditLocalizedDescriptionRequested();
            void AnyApplied(LevelEditorOperation _) => RefreshFields();
        }
        protected override void DisposeImpl()
        {
            base.DisposeImpl();
            _disposables.Dispose();
            _levelName.Dispose();
            _levelDescription.Dispose();
            _levelLicense.Dispose();
            _levelAuthors.Dispose();
        }
        protected override void ShowImpl()
        {
            base.ShowImpl();
            RefreshFields();
        }

        // Toggles are generated from the enum rather than spelled out in UXML, so a new descriptor
        // is one enum member and nothing else.
        private void BuildDescriptorToggles()
        {
            foreach (ContentDescriptor descriptor in Enum.GetValues(typeof(ContentDescriptor)))
            {
                if (descriptor == ContentDescriptor.None) continue;

                // The caption is the descriptor's own enum key, so a new descriptor is one enum
                // member and one table row - the toggle names itself either way, falling back to the
                // humanized member name when nobody has written the row yet.
                var toggle = new Toggle(_text.GetOr(EnumKeys.Key(descriptor),
                    LicensingDisplayUtils.GetDescriptorLabel(descriptor)));
                toggle.AddToClassList("toggle1");
                _descriptors.Add(toggle);
                _descriptorToggles.Add(descriptor, toggle);

                toggle.SubscribeCallbackValue(_ => OnDescriptorsChanged()).AddTo(_disposables);
            }
        }

        private static string JoinTags(List<string> tags)
            => tags == null ? string.Empty : string.Join(", ", tags);

        // Trimmed, emptied and de-duplicated on the way in, so what the browser groups by is what
        // the author sees rather than whatever spacing they typed. Case is PRESERVED - a tag is
        // shown exactly as written - but compared case-insensitively, or "Boss" and "boss" become
        // two chips for one idea.
        private static List<string> SplitTags(string text)
        {
            var result = new List<string>();
            if (string.IsNullOrWhiteSpace(text)) return result;

            foreach (var raw in text.Split(','))
            {
                var tag = raw.Trim();
                if (tag.Length == 0) continue;

                var duplicate = false;
                foreach (var existing in result)
                {
                    if (!string.Equals(existing, tag, System.StringComparison.CurrentCultureIgnoreCase))
                        continue;

                    duplicate = true;
                    break;
                }

                if (!duplicate) result.Add(tag);
            }

            return result;
        }

        private void ApplyTags(ChangeEvent<string> e)
        {
            if (!_gameData.ValidLevel) return;

            var operation = _operationPool.Get<OpMetaLevelTags>();
            operation.Init(SplitTags(e.newValue));
            _levelEditor.Execute(operation, _gameData);

            // Rewritten from what was stored, so the field shows the normalised form rather than
            // the raw typing - otherwise "a,,b " looks accepted as written.
            RefreshFields();
        }

        private void RefreshFields()
        {
            if (!_gameData.ValidLevel) return;

            var meta = _gameData.MetaInfo.Meta;
            _levelName.Bind(meta.LevelName);
            _levelDescription.Bind(meta.LevelDescription);
            _levelLicense.Bind(meta.LevelLicense);
            _levelAuthors.Bind(meta.LevelAuthors);

            _tags.SetValueWithoutNotify(JoinTags(meta.LevelTags));
            _ageRatingChoices.SetValueWithoutNotify(meta.LevelAgeRating);
            foreach (var (descriptor, toggle) in _descriptorToggles)
                toggle.SetValueWithoutNotify((meta.LevelContentDescriptors & descriptor) != 0);

            RefreshLogo();
        }

        // Reads GameData.MetaInfo rather than the model alone: the model only says WHERE the logo
        // is, and "points at a file that isn't there" has to read differently from "no logo set".
        private void RefreshLogo()
        {
            var metaInfo = _gameData.MetaInfo;
            var uri = metaInfo.IsValid() ? metaInfo.Meta.LevelLogo?.Uri : null;
            var hasFile = metaInfo.IsValid() && metaInfo.Logo != null;

            _logoPreview.image = hasFile ? metaInfo.Logo : null;
            _logoPreview.style.display = hasFile ? DisplayStyle.Flex : DisplayStyle.None;
            _logoRemove.SetEnabled(!string.IsNullOrWhiteSpace(uri));

            _logoStatus.text = !metaInfo.IsValid()
                ? _text.Get("editor_metadata-logo_no-level")
                : string.IsNullOrWhiteSpace(uri)
                    ? _text.Get("settings_level-settings_metadata-level-logo-status")
                    : hasFile
                        ? _text.Get("editor_metadata-logo_loaded", uri, metaInfo.Logo.width, metaInfo.Logo.height)
                        : _text.Get("editor_metadata-logo_missing", uri);
        }

        // BOTH WRITE THE LEVEL FOLDER, so both take the single busy slot. Neither may carry a
        // BusyButtonView instead: Refresh already writes `_logoRemove.SetEnabled` off whether there
        // is a logo at all, and a second writer of the same flag is the trap BusyButtonView's own
        // header records - the two would overwrite each other in both directions.
        private async void OnLogoBrowseClicked(ClickEvent evt)
        {
            var path = await _logoService.PickFileAsync();
            if (string.IsNullOrEmpty(path)) return;

            if (!_busy.TryEnter(out var slot)) return;
            using var _ = slot;

            await _logoService.SetFromFile(path);
        }
        private async void OnLogoRemoveClicked(ClickEvent evt)
        {
            if (!_busy.TryEnter(out var slot)) return;
            using var _ = slot;

            await _logoService.Clear();
        }

        private void OnLevelNameChanged(IString value)
        {
            var operation = _operationPool.Get<OpMetaLevelName>();
            operation.Init(value);
            _levelEditor.Execute(operation, _gameData);
        }
        private void OnLevelDescriptionChanged(IString value)
        {
            var operation = _operationPool.Get<OpMetaLevelDescription>();
            operation.Init(value);
            _levelEditor.Execute(operation, _gameData);
        }
        private void OnLevelLicenseChanged(ILicense value)
        {
            var operation = _operationPool.Get<OpMetaLevelLicense>();
            operation.Init(value);
            _levelEditor.Execute(operation, _gameData);
        }
        private void OnLevelAuthorsChanged(List<Author> value)
        {
            var operation = _operationPool.Get<OpMetaLevelAuthors>();
            operation.Init(value);
            _levelEditor.Execute(operation, _gameData);
        }
        private void OnAgeRatingChanged(ChangeEvent<string> evt)
        {
            if (!_gameData.ValidLevel) return;
            var rating = _ageRatingChoices.Value.Value;
            if (rating == _gameData.MetaInfo.Meta.LevelAgeRating) return;

            var operation = _operationPool.Get<OpMetaLevelAgeRating>();
            operation.Init(rating);
            _levelEditor.Execute(operation, _gameData);
        }
        private void OnDescriptorsChanged()
        {
            if (!_gameData.ValidLevel) return;

            var descriptors = ContentDescriptor.None;
            foreach (var (descriptor, toggle) in _descriptorToggles)
            {
                if (toggle.value) descriptors |= descriptor;
            }

            var operation = _operationPool.Get<OpMetaLevelContentDescriptors>();
            operation.Init(descriptors);
            _levelEditor.Execute(operation, _gameData);
        }

        private void OnEditLocalizedNameRequested()
        {
            _localizedEditor.Open(_gameData.MetaInfo.Meta.LevelName, OnLevelNameChanged);
        }
        private void OnEditLocalizedDescriptionRequested()
        {
            _localizedEditor.Open(_gameData.MetaInfo.Meta.LevelDescription, OnLevelDescriptionChanged);
        }
    }
}
