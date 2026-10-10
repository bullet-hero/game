using System.Collections.Generic;
using System.IO;
using System.Threading;
using BH.SDK.Generators;
using BH.SDK.Generators.External;
using BH.SDK.Generators.Import;
using BH.SDK.Interop;
using BH.Core.Services;
using BH.Core.Utils;
using BH.SDK.Models.Enums.Resources;
using BH.SDK.Services.Archive;
using BH.SDK.Services.LevelArchive;
using BH.SDK.Versions;
using BH.Services.GameEditor.Services;
using BH.Services.GameEditor.Utils;
using BH.Services.GameEditor.Views;
using BH.Services.Root.Services;
using BH.Shared.Localization;
using BH.Services.Shared;
using BH.Services.Shared.Progress;
using BH.Services.Shared.UI;
using BH.Services.Shared.Storage;
using BH.Services.Shared.ViewsUnmanaged;
using BH.Shared.Async;
using BH.Shared.Extensions;
using Cysharp.Threading.Tasks;
using SimpleUITK;
using UnityEngine;
using UniRx;
using UnityEngine.UIElements;

namespace BH.Services.GameEditor.ViewsUnmanaged
{
    // Every Level-kind generator is a preset with a reflection-built form; a new preset is a
    // BaseLevelGenerator subclass in the SDK. The file-format dropdowns stay hand-written: they describe how
    // the level is WRITTEN, start on GameEditorSettings.Serialization.LevelMode and stay overridable.

    /// <summary> The Create Level screen: pick a level generator, fill its form, write the files. </summary>
    public class EditorCreateLevelView : View
    {
        private readonly EditorService _editorService;
        private readonly ViewManager _manager;
        private readonly GeneratorFormBuilder _formBuilder;
        private readonly FileSystemService _fileSystem;
        private readonly LevelArchiveService _archives;
        private readonly PrefabMaterializer _prefabMaterializer;
        private readonly UserLogger _userLogger;
        private readonly GameData _gameData;

        private readonly VisualElement _presets;
        private readonly VisualElement _parameters;
        private readonly Button _createLevel;
        private readonly DropdownField _levelFormat;
        private readonly DropdownField _metadataFormat;

        private readonly UnsavedChangesGuard _unsavedChanges;
        private readonly ExternalInputSlot _externalInputs;

        private readonly AsyncRunner<ClickEvent> _createLevelRunner;
        private readonly BusyButtonView _createLevelBusy;
        private readonly CompositeDisposable _disposables;

        private readonly Dictionary<string, object> _parametersByKey = new();
        private readonly List<(ILevelGenerator generator, Button button)> _presetButtons = new();

        private readonly InteropReportView _interopReport;
        private readonly ILocalizedText _loc;

        private ILevelGenerator _current;
        private GeneratorForm _form;

        // The last archive that was read, kept because its FILES are needed one step later than its
        // documents are: the level has to exist before there is a folder to copy them into.
        private LevelImportOutcome _archive;

        private readonly UpdateRequiredView _updateRequired;

        public EditorCreateLevelView(EditorService editorService, ViewManager manager,
            GeneratorFormBuilder formBuilder, FileSystemService fileSystem, LevelArchiveService archives,
            PrefabMaterializer prefabMaterializer, UserLogger userLogger, GameData gameData,
            InteropReportView interopReport, ILocalizedText loc, BusyGateService busy,
            UnsavedChangesGuard unsavedChanges, UpdateRequiredView updateRequired, VisualElement root) : base(root)
        {
            _updateRequired = updateRequired;
            _unsavedChanges = unsavedChanges;
            _loc = loc;
            _interopReport = interopReport;
            _editorService = editorService;
            _manager = manager;
            _formBuilder = formBuilder;
            _fileSystem = fileSystem;
            _archives = archives;
            _prefabMaterializer = prefabMaterializer;
            _userLogger = userLogger;
            _gameData = gameData;

            _presets = root.Q<VisualElement>("create-level-presets");
            _parameters = root.Q<VisualElement>("create-level-parameters");
            _createLevel = root.Q<Button>("create-level");
            _levelFormat = root.Q<DropdownField>("create-level-format");
            _metadataFormat = root.Q<DropdownField>("create-metadata-format");

            _externalInputs = new ExternalInputSlot(_parameters);

            _createLevelRunner = new AsyncRunner<ClickEvent>(OnCreateLevel);

            // Creating takes the same busy slot as a save, so the button greys during ANY write. Availability
            // is handed to BusyButtonView: two writers of it overwrite each other.
            _createLevelBusy = new BusyButtonView(busy, _createLevel, () => _presetButtons.Count > 0);

            _disposables = new CompositeDisposable(8);
        }

        // A tab: ButtonMaskGroupWrapper hides it whenever another one is picked, so it leaves the
        // panel while unselected, and anything it schedules waits for the next show.
        // Docs/Plans/UI_PANEL_COST_PLAN.md sets the conditions.
        protected override bool DetachWhenHidden => true;

        protected override void InitializeImpl()
        {
            base.InitializeImpl();

            _createLevel.SubscribeCallback<ClickEvent>(_createLevelRunner.CallAsync).AddTo(_disposables);
            _createLevelRunner.AddTo(_disposables);
            _createLevelBusy.Register().AddTo(_disposables);

            var defaultFormat = SerializationModeUtils.ToIndex(_gameData.Settings.GameEditor.Serialization.LevelMode);
            _levelFormat.index = defaultFormat;
            _metadataFormat.index = defaultFormat;

            RebuildPresets();
        }

        protected override void DisposeImpl()
        {
            base.DisposeImpl();
            _form?.Dispose();
            _form = null;
            _disposables.Dispose();
        }

        private void RebuildPresets()
        {
            _presets.Clear();
            _presetButtons.Clear();

            ILevelGenerator first = null;
            foreach (var generator in GeneratorRegistry.OfKind(GeneratorKind.Level))
            {
                if (generator is not ILevelGenerator levelGenerator) continue;
                first ??= levelGenerator;

                var button = new Button { text = GeneratorTextService.GeneratorLabel(generator, _loc) };
                button.AddToClassList("btn-check1");
                button.clicked += () => Select(levelGenerator);
                _presets.Add(button);
                _presetButtons.Add((levelGenerator, button));
            }

            if (first != null) Select(first);
            _createLevelBusy.Refresh();
        }

        // Created once per generator and kept, so a preset the author walks away from and comes back
        // to still carries what they typed into it.
        private object ParametersOf(ILevelGenerator generator)
        {
            if (_parametersByKey.TryGetValue(generator.NameKey, out var parameters)) return parameters;

            parameters = generator.CreateDefaultParameters();
            _parametersByKey[generator.NameKey] = parameters;
            return parameters;
        }

        private void Select(ILevelGenerator generator)
        {
            _form?.Dispose();
            _current = generator;

            var parameters = ParametersOf(generator);

            _form = _formBuilder.Build(generator, parameters, _parameters);

            // After Build, because Build CLEARS the container - and into the slot, because the file
            // or folder the level is made FROM outranks every value describing it.
            _externalInputs.Reset();
            AddExternalInputControls(parameters);
            RefreshPresetHighlight();
        }

        // The host half of GeneratorRequirements.ExternalAnalysis: the audio file, picked natively. Its
        // length is read AT PICK TIME (AudioDurationReader; .mp3 yields 0 = unknown, so the generator's
        // default), since creation moves a staged file.
        private void AddExternalInputControls(object parameters)
        {
            AddArchiveControl(parameters);

            if (parameters is not IAudioFileInput audio) return;
            if (!_fileSystem.CanPickFile) return;

            var row = new VisualElement { style = { flexGrow = 1 } };
            row.AddToClassList("inspector-fields");

            var label = new Label(AudioLabel(audio));
            label.AddToClassList("text1");
            label.style.flexGrow = 1;

            var button = new Button { text = _loc.Get("editor_create-level_audio-choose") };
            button.AddToClassList("btn1");
            button.clicked += async () =>
            {
                var path = await _fileSystem.OpenFileAsync(_loc.Get("editor_create-level_audio-dialog"), "ogg,mp3,wav");
                if (string.IsNullOrEmpty(path)) return;

                // A picked song is STAGED when the path is not real: a content:// grant lasts until restart,
                // so the bytes are copied out now and CommitStagedAudio moves them into the level's folder as
                // a LevelPath resource (Docs/Architecture/ANDROID_STORAGE.md).
                if (!_fileSystem.CanUseRawPaths)
                {
                    path = StageAudio(path);
                    if (string.IsNullOrEmpty(path)) return;
                }

                audio.AudioPath = path;
                audio.UriType = ResourceUriType.AbsolutePath;
                audio.DurationSeconds = AudioDurationReader.TryReadSeconds(path);
                label.text = AudioLabel(audio);
            };

            row.Add(label);
            row.Add(button);
            _externalInputs.Add(row);
        }

        // A CHOSEN FILE'S LABEL IS ITS PATH, which is the one half of every row here that is not
        // localizable - a path is a path in any language. Only the "nothing chosen yet" half is a
        // sentence, and that is the half these three labels translate.
        private string AudioLabel(IAudioFileInput audio)
            => string.IsNullOrEmpty(audio.AudioPath) ? _loc.Get("editor_create-level_audio-none") : audio.AudioPath;

        // STAGING IS ONLY FOR PLATFORMS WHERE A PICKER'S ANSWER IS NOT A PATH. On desktop the
        // author's own file is referenced where it lies, exactly as it always was, and neither of
        // these two methods does anything.

        /// <summary> Copies a picked document into the OS cache and returns the local path, so a
        /// generator that takes a path has one. Null when the copy failed. </summary>
        private string StageAudio(string location)
        {
            var fileName = PickedLocationStores.DisplayName(location);
            if (string.IsNullOrEmpty(fileName)) return null;

            var staged = Path.Combine(Application.temporaryCachePath, "import", fileName);
            if (!PickedLocationStores.CopyToFile(location, staged))
            {
                _userLogger.ErrorKey("editor_create-level_audio-unreadable", location);
                return null;
            }

            return staged;
        }

        // The LEVEL is repointed, not the parameters: a generator copies the path by value into a
        // ResourceKey, and `meta` exists only inside Create. The sweep covers every audio resource, so any
        // generator that stages a file is handled.

        /// <summary> Moves a staged song into the level's own folder and repoints both the level's
        /// resource and the parameters at it. Does nothing for a song that was never staged. </summary>
        private void CommitStagedAudio(object parameters, BH.SDK.Models.Level level,
            BH.SDK.Models.LevelMeta meta)
        {
            if (parameters is not IAudioFileInput audio) return;
            if (string.IsNullOrEmpty(audio.AudioPath)) return;
            if (audio.UriType != ResourceUriType.AbsolutePath) return;

            var stagingRoot = Path.Combine(Application.temporaryCachePath, "import");
            if (!audio.AudioPath.StartsWith(stagingRoot, System.StringComparison.Ordinal)) return;

            var levelDirectory = PathUtils.GetLevelDirectoryInfo(meta.LevelId);
            var stagedPath = audio.AudioPath;
            var fileName = Path.GetFileName(stagedPath);
            var destination = Path.Combine(levelDirectory.FullName, fileName);

            try
            {
                levelDirectory.Create();
                File.Copy(stagedPath, destination, overwrite: true);
                File.Delete(stagedPath);
            }
            catch (System.IO.IOException exception)
            {
                _userLogger.ErrorKey("editor_create-level_audio-move-failed", exception.Message);
                return;
            }

            audio.AudioPath = fileName;
            audio.UriType = ResourceUriType.LevelPath;
            RepointStagedAudio(level, stagedPath, fileName);
        }

        /// <summary> Rewrites every resource key naming the staged file into a LevelPath one. </summary>
        private static void RepointStagedAudio(BH.SDK.Models.Level level, string stagedPath, string fileName)
        {
            if (level?.Resources?.Audios == null) return;

            foreach (var resource in level.Resources.Audios.Values)
            {
                if (resource?.Sources == null) continue;

                foreach (var source in resource.Sources)
                {
                    if (source == null) continue;
                    if (source.UriType != ResourceUriType.AbsolutePath) continue;
                    if (!string.Equals(source.Uri, stagedPath, System.StringComparison.Ordinal)) continue;

                    source.UriType = ResourceUriType.LevelPath;
                    source.Uri = fileName;
                }
            }
        }

        // The archive import's external input: one file or folder, read whole. The passphrase is NOT a
        // generator parameter (a preset serializes them: a password on disk). A protected archive is ASKED
        // about and re-read without reopening the picker.
        private void AddArchiveControl(object parameters)
        {
            if (parameters is not ILevelArchiveInput archive) return;
            if (!_archives.IsSupported) return;

            var row = new VisualElement { style = { flexGrow = 1 } };
            row.AddToClassList("inspector-fields");

            var passphrase = new TextField { isPasswordField = true, style = { flexGrow = 1 } };
            passphrase.AddToClassList("field1");
            passphrase.textEdition.placeholder = _loc.Get("settings_level-settings_archive-passphrase");

            var label = new Label(ArchiveLabel(archive));
            label.AddToClassList("text1");
            label.style.flexGrow = 1;

            var button = new Button { text = _loc.Get("editor_create-level_archive-choose") };
            button.AddToClassList("btn1");
            button.clicked += () => PickArchive(archive, passphrase, label).Forget();

            row.Add(passphrase);
            row.Add(button);
            _externalInputs.Add(row);
            _externalInputs.Add(label);
        }

        private async UniTaskVoid PickArchive(ILevelArchiveInput archive, TextField passphrase, Label label)
        {
            var typed = string.IsNullOrEmpty(passphrase.value) ? null : passphrase.value.ToCharArray();

            // Re-reading the SAME file when a passphrase has just been typed, and only opening the
            // picker when there is nothing to re-read.
            var outcome = _archive.NeedsPassphrase && !string.IsNullOrEmpty(_archive.SourcePath)
                ? await _archives.ReadAsync(archive, _archive.SourcePath, typed)
                : await _archives.PickAndReadAsync(archive, typed);

            if (outcome.WasCancelled) return;

            _archive = outcome;
            label.text = ArchiveLabel(outcome);
            RefreshEstimate();
        }

        private string ArchiveLabel(ILevelArchiveInput archive) =>
            archive.LevelBytes == null || archive.LevelBytes.Length == 0
                ? _loc.Get("editor_create-level_archive-none")
                : archive.SourcePath;

        // The path and the verdict are joined HERE rather than inside each entry, so no translation
        // has to carry a "{0} - {1}" shape of its own - every one of these six is the verdict alone.
        private string ArchiveLabel(LevelImportOutcome outcome)
        {
            var verdict = outcome.Result switch
            {
                LevelArchiveOpenResult.Ok => _loc.Get("editor_create-level_archive-files", outcome.FileCount),
                LevelArchiveOpenResult.PassphraseRequired => _loc.Get("editor_create-level_archive-protected"),
                LevelArchiveOpenResult.WrongPassphrase => _loc.Get("editor_create-level_archive-wrong-password"),
                LevelArchiveOpenResult.Damaged => _loc.Get("editor_create-level_archive-damaged"),
                LevelArchiveOpenResult.Unsupported => _loc.Get("editor_create-level_archive-unsupported"),
                _ => _loc.Get("editor_create-level_archive-not-archive"),
            };

            // The container is named whenever the bytes said which one it was, and it matters most
            // on the refusals: "7z - this build cannot read that archive format yet" tells an
            // author what to do next, while the verdict alone reads as a fault in their file.
            var container = ContainerName(outcome.Format);

            if (outcome.Result == LevelArchiveOpenResult.Ok)
                return string.IsNullOrEmpty(container)
                    ? $"{outcome.SourcePath} ({verdict})"
                    : $"{outcome.SourcePath} ({container}, {verdict})";

            return string.IsNullOrEmpty(container)
                ? $"{outcome.SourcePath} - {verdict}"
                : $"{outcome.SourcePath} - {container} - {verdict}";
        }

        // Not localized on purpose: these are the formats' own names, spelled the way every tool
        // that opens them spells them, and translating "zip" helps nobody.
        private static string ContainerName(ArchiveFormat format)
        {
            switch (format)
            {
                case ArchiveFormat.TarGz: return "tar.gz";
                case ArchiveFormat.Zip: return "zip";
                case ArchiveFormat.SevenZip: return "7z";
                case ArchiveFormat.OpenPgp: return "gpg";
                default: return string.Empty;
            }
        }

        // The estimate is built by the form, so re-running it is what puts the object count on
        // screen once the folder is read. Rebuilding the whole form would throw away the rows the
        // author already filled in.
        private void RefreshEstimate()
        {
            if (_current == null) return;
            _form?.RefreshVisibility();
        }

        // The preset list is a radio group, same shape as EditorView's gizmos-* buttons: the shared
        // ":checked" pseudo-state marks the active one, so every button is reapplied on each change
        // rather than only toggling the one that was clicked.
        private void RefreshPresetHighlight()
        {
            foreach (var (generator, button) in _presetButtons)
                button.SetCheckedPseudoState(ReferenceEquals(generator, _current));
        }

        private async UniTask OnCreateLevel(ClickEvent evt, CancellationToken token)
        {
            if (_current == null) return;

            // Asked before anything is generated: creating a level replaces whatever is open, and a
            // level built and then thrown away because the author answered Cancel would have run
            // every generator for nothing.
            if (!await _unsavedChanges.ConfirmReplaceAsync(token)) return;

            var parameters = _parametersByKey[_current.NameKey];

            // An archive holding a level from a newer build is refused here, where the document is
            // first deserialized - before anything is copied or created on its behalf.
            BH.SDK.Models.Level level;
            BH.SDK.Models.LevelMeta meta;
            try
            {
                (level, meta) = _current.Create(parameters);
            }
            catch (NewerGenerationException)
            {
                _updateRequired.Open(UpdateRequiredReason.Archive);
                return;
            }

            // Files move into the level's folder BEFORE the level loads; a staged song also leaves the OS
            // cache (clearable) and stops being an AbsolutePath.
            CommitStagedAudio(parameters, level, meta);

            // Same ordering, same reason: the archive's own files land in the folder the new level
            // is about to be written into, before anything goes looking for them.
            if (parameters is ILevelArchiveInput archive && archive.ImportResources)
                await _archives.CopyResourcesAsync(_archive, meta, token);

            // Before the level is built, not after: LevelStateBuilder reads the model, so a
            // placement materialized afterwards would be in the file and absent from the screen.
            MaterializeImportedPrefabs(level);

            var levelFormat = SerializationModeUtils.FromIndex(_levelFormat.index);
            var metaFormat = SerializationModeUtils.FromIndex(_metadataFormat.index);
            await _editorService.CreateLevelAsync(level, meta, levelFormat, metaFormat, token);

            ReportInterop();
            _manager.Hide<EditorSettingsView>();
        }

        // An imported placement has a PrefabId and an EMPTY id table: the SDK writes placements, Core
        // materializes them. syncLevelState is false, as no LevelState exists yet.
        private void MaterializeImportedPrefabs(BH.SDK.Models.Level level)
        {
            if (level?.Resources?.Prefabs == null || level.Resources.Prefabs.Count == 0) return;

            Materialize(level.Game, level.Settings, level);
            foreach (var template in level.Resources.Prefabs.Values)
                Materialize(template, template, level);
        }

        private void Materialize(BH.SDK.Models.Interfaces.IObjectScope scope,
            BH.SDK.Models.Interfaces.IObjectIdCounter counter, BH.SDK.Models.Level level)
        {
            // A copy of the keys, because materializing adds objects to the very dictionary this
            // walks.
            var placements = new List<BH.SDK.Models.Objects.PrefabObject>();
            foreach (var pair in scope.Objects)
                if (pair.Value is BH.SDK.Models.Objects.PrefabObject placement
                    && placement.PrefabId.IsEnabled())
                    placements.Add(placement);

            foreach (var placement in placements)
                _prefabMaterializer.MaterializePlacement(placement, scope, counter, level,
                    false, ref _gameData.LevelState);
        }

        // One console line saying there is something to look at, and the window shows what: a line per note
        // is chatter.
        private void ReportInterop()
        {
            var report = ReportOf(_current);
            if (report == null) return;

            var summary = InteropTextService.Summary(report, ArchiveImportName);
            if (report.IsClean)
            {
                _userLogger.Info(summary);
                return;
            }

            _userLogger.Warn(summary);
            _interopReport.Open(report, ArchiveImportName);
        }

        // One reporting path for every importer. An importer produces an InteropReport and cannot put
        // it in GeneratedLevel, which is the format's struct rather than any converter's - a new
        // importer adds its own case here.
        private static InteropReport ReportOf(ILevelGenerator generator) => generator switch
        {
            LevelArchiveGenerator archive => archive.LastReport,
            _ => null,
        };

        private const string ArchiveImportName = "Level import";
    }
}