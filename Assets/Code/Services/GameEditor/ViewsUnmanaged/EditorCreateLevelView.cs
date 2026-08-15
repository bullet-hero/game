using System.Collections.Generic;
using System.Threading;
using BH.SDK.Generators;
using BH.SDK.Generators.External;
using BH.Core.Utils;
using BH.SDK.Models.Enums.Resources;
using BH.Services.GameEditor.Services;
using BH.Services.GameEditor.Utils;
using BH.Services.GameEditor.Views;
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

        private ILevelGenerator _current;
        private GeneratorForm _form;

        public EditorCreateLevelView(EditorService editorService, ViewManager manager,
            GeneratorFormBuilder formBuilder, FileSystemService fileSystem, GameData gameData,
            VisualElement root) : base(root)
        {
            _editorService = editorService;
            _manager = manager;
            _formBuilder = formBuilder;
            _fileSystem = fileSystem;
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

                var button = new Button { text = GeneratorTextService.GeneratorLabel(generator) };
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

            var (level, meta) = _current.Create(_parametersByKey[_current.NameKey]);
            var levelFormat = SerializationModeUtils.FromIndex(_levelFormat.index);
            var metaFormat = SerializationModeUtils.FromIndex(_metadataFormat.index);
            await _editorService.CreateLevelAsync(level, meta, levelFormat, metaFormat, token);
            _manager.Hide<EditorSettingsView>();
        }
    }
}
