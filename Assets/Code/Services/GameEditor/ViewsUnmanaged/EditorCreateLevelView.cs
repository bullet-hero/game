using System.Collections.Generic;
using System.Threading;
using BH.SDK.Generators;
using BH.SDK.Generators.External;
using BH.SDK.Generators.Interop;
using BH.Core.Services;
using BH.Core.Utils;
using BH.SDK.Models.Enums.Resources;
using BH.Services.GameEditor.Services;
using BH.Services.GameEditor.Utils;
using BH.Services.GameEditor.Views;
using BH.Services.Root.Services;
using BH.Services.Shared.Localization;
using BH.Services.Shared;
using BH.Shared.Async;
using BH.Shared.Extensions;
using Cysharp.Threading.Tasks;
using SimpleUITK;
using UniRx;
using UnityEngine.UIElements;

namespace BH.Services.GameEditor.ViewsUnmanaged
{
    // Every Level-kind generator in the registry appears here as a preset, with its own
    // reflection-built parameter form - nothing on this screen knows any generator by name. Adding
    // a level preset means adding a BaseLevelGenerator subclass in the SDK and nothing else.
    //
    // The file-format dropdowns stay hand-written: they describe how the level is WRITTEN
    // (json/bson/pretty json), not what is generated, so they belong to this screen rather than to
    // any generator's parameters. Both start on GameEditorSettings.LevelSerializeMode and stay
    // overridable for this one creation - the setting is the author's usual answer, not a lock.

    /// <summary> The Create Level screen: pick a level generator, fill its form, write the files. </summary>
    public class EditorCreateLevelView : View
    {
        private readonly EditorService _editorService;
        private readonly ViewManager _manager;
        private readonly GeneratorFormBuilder _formBuilder;
        private readonly FileSystemService _fileSystem;
        private readonly ABFolderService _afterBeatFolders;
        private readonly PrefabMaterializer _prefabMaterializer;
        private readonly UserLogger _userLogger;
        private readonly GameData _gameData;

        private readonly VisualElement _presets;
        private readonly VisualElement _parameters;
        private readonly Button _createLevel;
        private readonly DropdownField _levelFormat;
        private readonly DropdownField _metadataFormat;

        private readonly AsyncRunner<ClickEvent> _createLevelRunner;
        private readonly CompositeDisposable _disposables;

        private readonly Dictionary<string, object> _parametersByKey = new();
        private readonly List<(ILevelGenerator generator, Button button)> _presetButtons = new();

        private readonly InteropReportView _interopReport;
        private readonly ILocalizedText _loc;

        private ILevelGenerator _current;
        private GeneratorForm _form;

        public EditorCreateLevelView(EditorService editorService, ViewManager manager,
            GeneratorFormBuilder formBuilder, FileSystemService fileSystem,
            ABFolderService afterBeatFolders, PrefabMaterializer prefabMaterializer,
            UserLogger userLogger, GameData gameData, InteropReportView interopReport,
            ILocalizedText loc, VisualElement root) : base(root)
        {
            _loc = loc;
            _interopReport = interopReport;
            _editorService = editorService;
            _manager = manager;
            _formBuilder = formBuilder;
            _fileSystem = fileSystem;
            _afterBeatFolders = afterBeatFolders;
            _prefabMaterializer = prefabMaterializer;
            _userLogger = userLogger;
            _gameData = gameData;

            _presets = root.Q<VisualElement>("create-level-presets");
            _parameters = root.Q<VisualElement>("create-level-parameters");
            _createLevel = root.Q<Button>("create-level");
            _levelFormat = root.Q<DropdownField>("create-level-format");
            _metadataFormat = root.Q<DropdownField>("create-metadata-format");

            _createLevelRunner = new AsyncRunner<ClickEvent>(OnCreateLevel);
            _disposables = new CompositeDisposable(8);
        }

        protected override void InitializeImpl()
        {
            base.InitializeImpl();

            _createLevel.SubscribeCallback<ClickEvent>(_createLevelRunner.CallAsync).AddTo(_disposables);
            _createLevelRunner.AddTo(_disposables);

            var defaultFormat = SerializationModeUtils.ToIndex(_gameData.Settings.GameEditor.LevelSerializeMode);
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
            _createLevel.SetEnabled(first != null);
        }

        private void Select(ILevelGenerator generator)
        {
            _form?.Dispose();
            _current = generator;

            if (!_parametersByKey.TryGetValue(generator.NameKey, out var parameters))
            {
                parameters = generator.CreateDefaultParameters();
                _parametersByKey[generator.NameKey] = parameters;
            }

            _form = _formBuilder.Build(generator, parameters, _parameters);
            AddExternalInputControls(parameters);
            RefreshPresetHighlight();
        }

        // The host half of GeneratorRequirements.ExternalAnalysis on this screen. Only one input
        // makes sense before a level exists - the audio file the level will be built around - and it
        // needs a native file picker, which no reflection-built form can produce on its own.
        //
        // Duration is deliberately left unmeasured: reading it means decoding the clip, which is
        // async and needs a loaded level to hang the resource off. The generator falls back to its
        // own default length, and the author adjusts FrameDuration in Level Settings afterwards.
        private void AddExternalInputControls(object parameters)
        {
            AddABFolderControl(parameters);

            if (parameters is not IAudioFileInput audio) return;
            if (!_fileSystem.IsSupported) return;

            var row = new VisualElement { style = { flexGrow = 1 } };
            row.AddToClassList("inspector-fields");

            var label = new Label(AudioLabel(audio));
            label.AddToClassList("text1");
            label.style.flexGrow = 1;

            var button = new Button { text = "Choose Audio File..." };
            button.AddToClassList("btn1");
            button.clicked += () =>
            {
                var path = _fileSystem.OpenFile("Select audio file", "ogg,mp3,wav");
                if (string.IsNullOrEmpty(path)) return;

                audio.AudioPath = path;
                audio.UriType = ResourceUriType.AbsolutePath;
                label.text = AudioLabel(audio);
            };

            row.Add(label);
            row.Add(button);
            _parameters.Add(row);
        }

        private static string AudioLabel(IAudioFileInput audio)
            => string.IsNullOrEmpty(audio.AudioPath) ? "No audio file chosen" : audio.AudioPath;

        // The Afterbeat import's own external input: a whole FOLDER rather than a file, because the
        // level, its metadata and its song are three separate files that only mean anything
        // together. The documents are read into the parameters as text here - the SDK opens nothing
        // itself.
        private void AddABFolderControl(object parameters)
        {
            if (parameters is not IABLevelInput afterBeat) return;
            if (!_afterBeatFolders.IsSupported) return;

            var row = new VisualElement { style = { flexGrow = 1 } };
            row.AddToClassList("inspector-fields");

            var label = new Label(ABLabel(afterBeat));
            label.AddToClassList("text1");
            label.style.flexGrow = 1;

            var button = new Button { text = "Choose Afterbeat Level Folder..." };
            button.AddToClassList("btn1");
            button.clicked += () =>
            {
                if (!_afterBeatFolders.TryPickAndRead(afterBeat)) return;
                label.text = ABLabel(afterBeat);
                RefreshEstimate();
            };

            row.Add(label);
            row.Add(button);
            _parameters.Add(row);
        }

        private static string ABLabel(IABLevelInput input)
        {
            if (string.IsNullOrEmpty(input.LevelJson)) return "No Afterbeat level folder chosen";

            var audio = string.IsNullOrEmpty(input.AudioFileName) ? "no song found" : input.AudioFileName;
            return $"{input.SourceFolder} ({audio})";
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

            var parameters = _parametersByKey[_current.NameKey];
            var (level, meta) = _current.Create(parameters);

            // The song and the cover art are copied BEFORE the level loads, so the resource the
            // generator pointed at is already on disk when the loader goes looking for it.
            if (parameters is IABLevelInput afterBeat && !string.IsNullOrEmpty(afterBeat.SourceFolder))
                _afterBeatFolders.CopyResources(afterBeat.SourceFolder, meta);

            // Before the level is built, not after: LevelStateBuilder reads the model, so a
            // placement materialized afterwards would be in the file and absent from the screen.
            MaterializeImportedPrefabs(level);

            var levelFormat = SerializationModeUtils.FromIndex(_levelFormat.index);
            var metaFormat = SerializationModeUtils.FromIndex(_metadataFormat.index);
            await _editorService.CreateLevelAsync(level, meta, levelFormat, metaFormat, token);

            ReportInterop();
            _manager.Hide<EditorSettingsView>();
        }

        // An imported placement carries a PrefabId and an EMPTY id table: the SDK writes placements,
        // it does not materialize them - that service lives here, in Core. Materializing writes the
        // real copies into the hosting scope, which is what makes a placement draw anything at all.
        //
        // syncLevelState is false because there is no LevelState yet; the model is all that exists
        // at this point, and building it is the next line's job.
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

        // Everything the conversion had to give up. A silent lossy import is exactly what the report
        // exists to prevent - but a dozen lines in the console, one per note, is a form of silence
        // too: it reads as the chatter every other action also writes there. So the log gets the one
        // line that says there is something to look at, and the window gets what to look at.
        private void ReportInterop()
        {
            if (_current is not ABLevelGenerator generator) return;

            var report = generator.LastReport;
            if (report == null) return;

            var summary = InteropTextService.Summary(report, ImportName);
            if (report.IsClean)
            {
                _userLogger.Info(summary);
                return;
            }

            _userLogger.Warn(summary);
            _interopReport.Open(report, ImportName);
        }

        private const string ImportName = "Afterbeat import";
    }
}
