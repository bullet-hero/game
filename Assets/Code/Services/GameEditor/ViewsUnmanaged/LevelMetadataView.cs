using System;
using System.Collections.Generic;
using BH.GameEditor;
using BH.GameEditor.Base;
using BH.GameEditor.Composites.Values;
using BH.GameEditor.Operations;
using BH.GameEditor.Services;
using BH.SDK.Models.Enums.Meta;
using BH.SDK.Models.Enums.Resources;
using BH.SDK.Models.Interfaces.Values;
using BH.SDK.Models.Meta;
using BH.SDK.Models.Primitives.Resources;
using BH.SDK.Rules;
using BH.SDK.Utils.Performance;
using BH.Services.GameEditor.Agent;
using BH.Services.GameEditor.Inspector.Contextual;
using BH.Services.GameEditor.Services;
using BH.Services.GameEditor.Settings;
using BH.Services.GameEditor.Utils;
using BH.Services.Shared;
using BH.Services.Shared.Levels;
using BH.Services.Shared.Performance;
using BH.Services.Root.Services;
using BH.Services.Shared.Progress;
using BH.Shared.Extensions;
using SimpleUITK;
using BH.Services.Shared.UI;
using BH.Services.Shared.ViewsUnmanaged;
using Unity.Mathematics;
using UniRx;
using UnityEngine.UIElements;
using BH.Shared.Localization;

namespace BH.Services.GameEditor.ViewsUnmanaged
{
    // The level-wide half of metadata.json. Per-resource attribution is edited on its resource's row
    // (BaseLevelResourceView); only the COVER is opened here (ResourceType.LevelLogo). One commit is one
    // operation on the whole field or list (OpMetaLevelAuthors). Timeline shape: LevelCoreView.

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

        // A button over the shared context menu, not a DropdownField: its popup draws no picture per row.
        private readonly Button _difficulty;
        private readonly DifficultyIcon _difficultyIcon;
        private readonly ContextMenuView _contextMenu;

        private readonly DropdownField _aiGenerated;
        private readonly LocalizedEnumDropdown<AiGeneration> _aiGeneratedChoices;

        // A file beside the level (ai/manifest.json), never an operation: Undo does not touch it.
        private readonly Toggle _aiShare;
        private readonly AiContextFolder _aiFolder;

        private readonly LevelLogoService _logoService;
        private readonly BusyGateService _busy;
        private readonly Image _logoPreview;
        private readonly Label _logoStatus;
        private readonly Button _logoBrowse;
        private readonly Button _logoRemove;
        private readonly Button _logoMetadata;
        private readonly ResourceMetaEditorView _metaEditor;

        private readonly CompositeDisposable _disposables;

        private readonly ILocalizedText _text;

        private readonly DeviceProfileService _deviceProfiles;
        private readonly LevelDemandMeasureService _demands;
        private readonly Label _performanceLabel;
        private readonly Label _performance;

        public LevelMetadataView(GameData gameData, LevelEditor levelEditor, OperationPool operationPool,
            StringLocalizedEditorView localizedEditor, EditorSettings editorSettings,
            LevelLogoService logoService, ILocalizedText text, BusyGateService busy,
            ResourceMetaEditorView metaEditor, AiContextFolder aiFolder, ContextMenuView contextMenu,
            DeviceProfileService deviceProfiles, LevelDemandMeasureService demands,
            VisualElement root) : base(root)
        {
            _deviceProfiles = deviceProfiles;
            _demands = demands;
            _performanceLabel = root.Q<Label>("metadata-level-performance-label");
            _performance = root.Q<Label>("metadata-level-performance-value");
            _contextMenu = contextMenu;
            _text = text;
            _aiFolder = aiFolder;
            _gameData = gameData;
            _levelEditor = levelEditor;
            _operationPool = operationPool;
            _localizedEditor = localizedEditor;
            _logoService = logoService;
            _busy = busy;
            _metaEditor = metaEditor;

            _levelName = new StringValueView(root.Q<VisualElement>("metadata-level-name-value"), _text);
            _levelDescription = new StringValueView(root.Q<VisualElement>("metadata-level-description-value"), _text);
            _levelLicense = new LicenseValueView(root.Q<VisualElement>("metadata-level-license"), _text,
                editorSettings.LicenseInfo);
            _levelAuthors = new AuthorsEditorView(root.Q<VisualElement>("metadata-level-authors-list"),
                root.Q<Button>("metadata-level-authors-add"), editorSettings.Templates.AuthorItem,
                localizedEditor, _text);

            _logoPreview = root.Q<Image>("metadata-level-logo-preview");
            _logoStatus = root.Q<Label>("metadata-level-logo-status");
            _logoBrowse = root.Q<Button>("metadata-level-logo-browse");
            _logoRemove = root.Q<Button>("metadata-level-logo-remove");
            _logoMetadata = root.Q<Button>("metadata-level-logo-metadata");

            _tags = root.Q<TextField>("metadata-level-tags-value");
            _ageRating = root.Q<DropdownField>("metadata-level-age-rating");
            _ageRatingChoices = new LocalizedEnumDropdown<AgeRating>(_ageRating, text);
            _difficulty = root.Q<Button>("metadata-level-difficulty");
            _difficultyIcon = root.Q<DifficultyIcon>("metadata-level-difficulty-icon");
            _aiGenerated = root.Q<DropdownField>("metadata-level-ai-generated");
            _aiGeneratedChoices = new LocalizedEnumDropdown<AiGeneration>(_aiGenerated, text);
            _aiShare = root.Q<Toggle>("metadata-level-ai-share");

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
            _difficulty.SubscribeCallback<ClickEvent>(_ => OpenDifficultyMenu()).AddTo(_disposables);
            _text.LanguageChanged.Subscribe(_ => RefreshDifficulty()).AddTo(_disposables);
            _aiGeneratedChoices.Register().AddTo(_disposables);
            _aiGenerated.SubscribeCallbackValue(OnAiGeneratedChanged).AddTo(_disposables);

            _logoBrowse.SubscribeCallback<ClickEvent>(OnLogoBrowseClicked).AddTo(_disposables);
            _logoRemove.SubscribeCallback<ClickEvent>(OnLogoRemoveClicked).AddTo(_disposables);
            _logoMetadata.SubscribeCallback<ClickEvent>(OnLogoMetadataClicked).AddTo(_disposables);
            _logoBrowse.SetEnabled(_logoService.CanBrowse);
            _logoService.Changed.Subscribe(LogoChanged).AddTo(_disposables);

            _tags.SubscribeCallbackValue(ApplyTags).AddTo(_disposables);
            var refreshGate = new HiddenRefreshGate(Root, RefreshFields).AddTo(_disposables);
            _levelEditor.AnyApplied.Subscribe(_ => refreshGate.Request()).AddTo(_disposables);
            _demands.Changed.Subscribe(_ => refreshGate.Request()).AddTo(_disposables);

            _aiShare.SubscribeCallbackValue(OnAiShareChanged).AddTo(_disposables);
            _aiFolder.Changed.Subscribe(_ => refreshGate.Request()).AddTo(_disposables);

            return;
            void LogoChanged(Unit _) => RefreshLogo();
            void NameRequested(Unit _) => OnEditLocalizedNameRequested();
            void DescriptionRequested(Unit _) => OnEditLocalizedDescriptionRequested();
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

        // A tab: ButtonMaskGroupWrapper hides it whenever another one is picked, so it leaves the
        // panel while unselected, and anything it schedules waits for the next show.
        // Docs/Plans/UI_PANEL_COST_PLAN_COMPLETED.md sets the conditions.
        protected override bool DetachWhenHidden => true;

        protected override void ShowImpl()
        {
            base.ShowImpl();
            RefreshFields();
        }

        private static string JoinTags(List<string> tags)
            => tags == null ? string.Empty : string.Join(", ", tags);

        // Trimmed, emptied, de-duplicated; case is preserved but compared case-insensitively, or "Boss" and
        // "boss" become two chips.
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
            RefreshDifficulty();
            _aiGeneratedChoices.SetValueWithoutNotify(meta.LevelAiGenerated);

            RefreshLogo();
            RefreshAiShare();
            RefreshPerformance();
        }

        private const int HottestShown = 3;
        private const string PerformancePrefix = "level_performance_";

        // Read-only and measured at save: this device first, then every reference device that has been
        // measured, then the heaviest windows on this device as timestamps.
        private void RefreshPerformance()
        {
            if (_performance == null) return;

            if (_performanceLabel != null)
                _performanceLabel.text = _text.GetOr(PerformancePrefix + "title", "Performance");

            var demand = _demands.Resolve(_gameData.MetaInfo.Meta);
            var settings = _gameData.Settings;
            var builder = new System.Text.StringBuilder();

            var own = _deviceProfiles.Score(demand, settings);
            builder.Append(_text.GetOr(PerformancePrefix + "this-device", "This device")).Append(": ")
                .Append(PerformanceText.Describe(_text, own));
            if (own.Known) builder.Append(" - ").Append(PerformanceText.Bound(_text, own.GpuBound));

            foreach (var device in ReferenceDeviceProfiles.All)
            {
                var result = DeviceProfileService.ScoreOn(device, demand, settings);
                if (!result.Known) continue;

                builder.Append('\n').Append(DeviceName(device)).Append(": ")
                    .Append(PerformanceText.Describe(_text, result));
            }

            var hottest = Hottest(demand);
            if (hottest.Length > 0)
                builder.Append('\n').Append(_text.GetOr(PerformancePrefix + "hottest", "Heaviest moments"))
                    .Append(": ").Append(hottest);

            _performance.text = builder.ToString();
        }

        private string Hottest(LevelDemand demand)
        {
            var profile = _deviceProfiles.Active;
            if (profile == null || !LevelDemand.IsCurrent(demand)) return string.Empty;

            var score = DeviceProfileService.ScoreSettingsOf(_gameData.Settings);
            var windows = new List<DemandWindow>(demand.Windows);
            windows.Sort((a, b) => PerformanceScore.WindowTime(b, profile, score)
                .CompareTo(PerformanceScore.WindowTime(a, profile, score)));

            var parts = new List<string>(HottestShown);
            for (var i = 0; i < windows.Count && i < HottestShown; i++)
                parts.Add(LevelBrowserView.FormatDuration(windows[i].Start) ?? "0:00");
            return string.Join(", ", parts);
        }

        private string DeviceName(ReferenceDevice device) => device switch
        {
            ReferenceDevice.WeakAndroid => _text.GetOr(PerformancePrefix + "device-weak-android", "Weak Android phone"),
            ReferenceDevice.MidAndroid => _text.GetOr(PerformancePrefix + "device-mid-android", "Mid-range Android phone"),
            ReferenceDevice.Pc => _text.GetOr(PerformancePrefix + "device-pc", "Desktop PC"),
            _ => _text.GetOr(PerformancePrefix + "device-laptop", "Laptop, integrated graphics"),
        };

        // Only a level that already has an ai folder offers the choice; no manifest reads as "not shared",
        // the archive builder's own answer.
        private void RefreshAiShare()
        {
            var folder = LevelFolder();
            var exists = AiContextFolder.Exists(folder);
            _aiShare.style.display = exists ? DisplayStyle.Flex : DisplayStyle.None;
            if (exists) _aiShare.SetValueWithoutNotify(AiContextFolder.ReadShare(folder) == true);
        }

        private string LevelFolder()
        {
            var metaInfo = _gameData.MetaInfo;
            return _gameData.ValidLevel && metaInfo.IsValid() ? metaInfo.LevelDirectory?.FullName : null;
        }

        // Writes the level folder, so it takes the busy slot; a taken slot puts the toggle back.
        private void OnAiShareChanged(ChangeEvent<bool> evt)
        {
            var folder = LevelFolder();
            if (!AiContextFolder.Exists(folder) || !_busy.TryEnter(out var slot))
            {
                _aiShare.SetValueWithoutNotify(evt.previousValue);
                return;
            }

            using (slot)
                AiContextFolder.WriteShare(folder, evt.newValue);

            _aiFolder.NotifyChanged();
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
            _logoMetadata.SetEnabled(!string.IsNullOrWhiteSpace(uri));

            _logoStatus.text = !metaInfo.IsValid()
                ? _text.Get("editor_metadata-logo_no-level")
                : string.IsNullOrWhiteSpace(uri)
                    ? _text.Get("settings_level-settings_metadata-level-logo-status")
                    : hasFile
                        ? _text.Get("editor_metadata-logo_loaded", uri, metaInfo.Logo.width, metaInfo.Logo.height)
                        : _text.Get("editor_metadata-logo_missing", uri);
        }

        // Both write the level folder, so both take the busy slot. No BusyButtonView: Refresh already writes
        // `_logoRemove.SetEnabled`, and two writers of one flag overwrite each other.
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

        // The cover's record is opened like any resource's, keyed by its type alone, and committed as
        // the same whole-list swap - so one Apply is one undo step, exactly as on a resource row.
        private void OnLogoMetadataClicked(ClickEvent evt)
        {
            if (!_gameData.ValidLevel) return;

            var meta = _gameData.MetaInfo.Meta;
            _metaEditor.Open(ResourceMetaSync.TryFindLogo(meta, out var record) ? record : null,
                ResourceType.LevelLogo, TypedResourceId.Null, CommitLogoRecord, RemoveLogoRecord);
        }

        private void CommitLogoRecord(ResourceMeta committed)
            => ExecuteRecords(ResourceMetaSync.WithReplaced(_gameData.MetaInfo.Meta, ResourceType.LevelLogo,
                TypedResourceId.Null, committed));

        private void RemoveLogoRecord()
            => ExecuteRecords(ResourceMetaSync.WithRemoved(_gameData.MetaInfo.Meta, ResourceType.LevelLogo,
                TypedResourceId.Null));

        private void ExecuteRecords(List<ResourceMeta> records)
        {
            var operation = _operationPool.Get<OpMetaResourcesMeta>();
            operation.Init(records);
            _levelEditor.Execute(operation, _gameData);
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

        // The button names the STORED number (the author's own value, 47 included); a row names its tier's.
        private void RefreshDifficulty()
        {
            if (!_gameData.ValidLevel) return;

            var stored = _gameData.MetaInfo.Meta.LevelDifficulty;
            _difficultyIcon.Value = stored;
            _difficulty.text = DifficultyLabel(stored, DifficultyRules.Read(stored));
        }

        private string DifficultyLabel(int number, DifficultyTier tier)
            => $"{number} · {_text.GetOr(EnumKeys.Key(tier), tier.ToString())}";

        private void OpenDifficultyMenu()
        {
            if (!_gameData.ValidLevel) return;

            var items = new List<ContextMenuItem>();
            foreach (DifficultyTier tier in Enum.GetValues(typeof(DifficultyTier)))
            {
                var captured = tier;
                items.Add(ContextMenuItem.Of(DifficultyLabel((int)tier, tier), () => OnDifficultyPicked(captured),
                    iconClass: tier == DifficultyTier.Undefined ? null : DifficultyIcon.ClassOf(tier)));
            }

            var corner = _difficulty.worldBound;
            var at = new float2(corner.xMin, corner.yMax);
            _contextMenu.Open(new ContextMenuAnchor(at, at), items);
        }

        // Picking the tier the stored value already reads as writes nothing, so a stored value above the
        // scale is never collapsed onto its top.

        private void OnDifficultyPicked(DifficultyTier tier)
        {
            if (!_gameData.ValidLevel) return;
            if (tier == DifficultyRules.Read(_gameData.MetaInfo.Meta.LevelDifficulty)) return;

            var operation = _operationPool.Get<OpMetaLevelDifficulty>();
            operation.Init((int)tier);
            _levelEditor.Execute(operation, _gameData);
        }

        private void OnAiGeneratedChanged(ChangeEvent<string> evt)
        {
            if (!_gameData.ValidLevel) return;
            var value = _aiGeneratedChoices.Value.Value;
            if (value == _gameData.MetaInfo.Meta.LevelAiGenerated) return;

            var operation = _operationPool.Get<OpMetaLevelAiGenerated>();
            operation.Init(value);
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