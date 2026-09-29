using System;
using System.Threading;
using BH.Core.Models.Groups;
using BH.Core.Utils;
using BH.GameEditor;
using BH.GameEditor.Operations;
using BH.GameEditor.Services;
using BH.SDK.Models.Enums.Settings;
using BH.SDK.Rules;
using BH.Services.GameEditor.Settings;
using BH.Services.GameEditor.Utils;
using BH.Services.Root.Services;
using BH.Services.Shared;
using BH.Services.Shared.UI;
using BH.Shared.Localization;
using BH.Shared.Async;
using BH.Shared.Extensions;
using BH.Shared.Utils;
using Cysharp.Threading.Tasks;
using SimpleUITK;
using UniRx;
using UnityEngine;
using UnityEngine.UIElements;

namespace BH.Services.GameEditor.ViewsUnmanaged
{
    // The "Core" tab of Level Settings: the level's own timeline shape (Level.Settings, level.json),
    // as opposed to the Metadata tab next to it, which edits the wholly separate metadata.json
    // aggregate. Everything an author sets once for the level as a whole and never per object
    // belongs here - Frame Length and Framerate today, the rest of LevelSettings as it gets UI.
    //
    // Both fields here CHANGE THE MEANING of every frame number already authored rather than moving
    // any content: shrinking FrameDuration strands keyframes past the new end, and rewriting Framerate
    // replays the same frames at a different speed. Neither is a bug and neither is undone by
    // clamping - the fix is a generator that rewrites the content to match, so each field carries a
    // sentence saying so plus a button that opens the generators modal already on the right one.
    // This view doesn't open it itself: the modal lives inside EditorView, behind this full-screen
    // settings screen, so the request goes up to LevelSettingsView (which owns this view) to close
    // the screen first - injecting the parent here would be a dependency cycle.

    public class LevelCoreView : View
    {
        /// <summary> NameKey of a generator this view wants opened - LevelSettingsView closes the
        /// settings screen and hands it to GeneratorsView. </summary>
        public IObservable<string> OpenGeneratorRequested => _openGeneratorRequested;

        private const string FrameDurationGeneratorKey = "mod_content_remover";
        private const string FramerateGeneratorKey = "mod_framerate_remap";

        private readonly GameData _gameData;
        private readonly LevelEditor _levelEditor;
        private readonly OperationPool _operationPool;
        private readonly PlayerService _playerService;

        private readonly FloatField _lengthSeconds;
        private readonly IntegerField _lengthFrames;
        private readonly Button _lengthMatch;
        private readonly Button _lengthGenerator;

        private readonly IntegerField _framerate;
        private readonly Button _framerateGenerator;

        // Authoring metadata rather than timeline shape, and the only field on this tab that
        // changes nothing about the content: it says which way round the level is HELD, which
        // Services.Root's OrientationService reads off GameData at play time. Nothing in the
        // simulation sees it.
        private readonly DropdownField _orientation;
        private readonly LocalizedEnumDropdown<LevelOrientation> _orientationChoices;
        private readonly OrientationWarningLabel _orientationWarning;

        private readonly IntegerField _seed;
        private readonly Button _seedRandomize;
        private readonly Button _seedClear;

        // A TextField rather than an IntegerField because the runtime seed is a uint: half its range
        // would display as a negative number through an int-shaped control, and this row exists
        // precisely so an author can copy the number down and type it into the field above.
        private readonly TextField _runtimeSeed;
        private readonly Button _runtimeSeedRegenerate;

        // Lives on LevelMeta (metadata.json), not on LevelSettings like everything else here - it is
        // shown on this tab anyway because an author looking for "what is this level" looks at Core,
        // not at the Metadata tab's authoring fields. Read-only for good: the id is minted once at
        // creation and anything referring to the level by it would be orphaned by an edit.
        private readonly TextField _levelId;

        private readonly AsyncRunner<ChangeEvent<float>> _lengthSecondsRunner;
        private readonly AsyncRunner<ChangeEvent<int>> _lengthFramesRunner;
        private readonly AsyncRunner<ChangeEvent<int>> _framerateRunner;
        private readonly AsyncRunner<ChangeEvent<int>> _seedRunner;

        private readonly Subject<string> _openGeneratorRequested = new();
        private readonly CompositeDisposable _disposables;

        public LevelCoreView(GameData gameData, LevelEditor levelEditor, OperationPool operationPool,
            PlayerService playerService, EditorSettings editorSettings, ILocalizedText text,
            VisualElement root) : base(root)
        {
            _gameData = gameData;
            _levelEditor = levelEditor;
            _operationPool = operationPool;
            _playerService = playerService;

            _lengthSeconds = root.Q<FloatField>("core-length-seconds");
            _lengthFrames = root.Q<IntegerField>("core-length-frames");
            _lengthMatch = root.Q<Button>("core-length-match");
            _lengthGenerator = root.Q<Button>("core-length-generator");

            _framerate = root.Q<IntegerField>("core-framerate-value");
            _framerateGenerator = root.Q<Button>("core-framerate-generator");

            _orientation = root.Q<DropdownField>("core-orientation-value");
            _orientationChoices = new LocalizedEnumDropdown<LevelOrientation>(_orientation, text);
            _orientationWarning =
                new OrientationWarningLabel(root.Q<Label>("core-orientation-warning"), text);

            _seed = root.Q<IntegerField>("core-seed-value");
            _seedRandomize = root.Q<Button>("core-seed-randomize");
            _seedClear = root.Q<Button>("core-seed-clear");

            _runtimeSeed = root.Q<TextField>("core-runtime-seed-value");
            _runtimeSeedRegenerate = root.Q<Button>("core-runtime-seed-regenerate");
            _runtimeSeed.isReadOnly = true;

            _levelId = root.Q<TextField>("core-level-id-value");
            _levelId.isReadOnly = true;

            _lengthSeconds.isDelayed = true;
            _lengthFrames.isDelayed = true;
            _framerate.isDelayed = true;
            _seed.isDelayed = true;

            _lengthSecondsRunner = new AsyncRunner<ChangeEvent<float>>(OnLengthSecondsChanged, gameData.Settings.GameEditor.Interface.DirtyFieldDelay);
            _lengthFramesRunner = new AsyncRunner<ChangeEvent<int>>(OnLengthFramesChanged, gameData.Settings.GameEditor.Interface.DirtyFieldDelay);
            _framerateRunner = new AsyncRunner<ChangeEvent<int>>(OnFramerateChanged, gameData.Settings.GameEditor.Interface.DirtyFieldDelay);
            _seedRunner = new AsyncRunner<ChangeEvent<int>>(OnSeedChanged, gameData.Settings.GameEditor.Interface.DirtyFieldDelay);

            _disposables = new CompositeDisposable(13);
        }

        protected override void InitializeImpl()
        {
            base.InitializeImpl();

            _lengthSeconds.SubscribeCallbackValue(_lengthSecondsRunner.CallAsync).AddTo(_disposables);
            _lengthFrames.SubscribeCallbackValue(_lengthFramesRunner.CallAsync).AddTo(_disposables);
            _lengthMatch.SubscribeCallback<ClickEvent>(OnMatchContentClicked).AddTo(_disposables);
            _framerate.SubscribeCallbackValue(_framerateRunner.CallAsync).AddTo(_disposables);

            _lengthGenerator.SubscribeCallback<ClickEvent>(_ => RequestGenerator(FrameDurationGeneratorKey))
                .AddTo(_disposables);
            _framerateGenerator.SubscribeCallback<ClickEvent>(_ => RequestGenerator(FramerateGeneratorKey))
                .AddTo(_disposables);

            _orientationChoices.Register().AddTo(_disposables);
            _orientationChoices.Value.Subscribe(ApplyOrientation).AddTo(_disposables);

            _seed.SubscribeCallbackValue(_seedRunner.CallAsync).AddTo(_disposables);
            _seedRandomize.SubscribeCallback<ClickEvent>(OnSeedRandomizeClicked).AddTo(_disposables);
            _seedClear.SubscribeCallback<ClickEvent>(OnSeedClearClicked).AddTo(_disposables);

            _runtimeSeedRegenerate.SubscribeCallback<ClickEvent>(OnRuntimeSeedRegenerateClicked).AddTo(_disposables);

            // The runtime seed is resolved during level load, which happens with this screen closed -
            // so unlike every other row here it can change while nothing was edited, and RefreshFields
            // on Show alone would show the previous level's number until something else moved.
            _playerService.LevelInitialized.Subscribe(_ => RefreshRuntimeSeed()).AddTo(_disposables);

            var refreshGate = new HiddenRefreshGate(Root, RefreshFields).AddTo(_disposables);
            _levelEditor.AnyApplied.Subscribe(_ => refreshGate.Request()).AddTo(_disposables);
        }
        protected override void DisposeImpl()
        {
            base.DisposeImpl();
            _disposables.Dispose();
            _lengthSecondsRunner.Dispose();
            _lengthFramesRunner.Dispose();
            _framerateRunner.Dispose();
            _seedRunner.Dispose();
            _orientationChoices.Dispose();
            _openGeneratorRequested.Dispose();
        }
        // A tab: ButtonMaskGroupWrapper hides it whenever another one is picked, so it leaves the
        // panel while unselected, and anything it schedules waits for the next show.
        // Docs/Plans/UI_PANEL_COST_PLAN.md sets the conditions.
        protected override bool DetachWhenHidden => true;

        protected override void ShowImpl()
        {
            base.ShowImpl();
            RefreshFields();
        }

        // The two length fields are two views of one stored int (Level.Settings.FrameDuration), so
        // both are always rewritten from the committed value - editing either one and reading the
        // other back mid-edit would otherwise show a length the level doesn't actually have.
        private void RefreshFields()
        {
            if (!_gameData.ValidLevel) return;

            var settings = _gameData.Level.Settings;
            var framerate = FrameUtils.ClampFramerate(settings.Fps);
            var frameDuration = FrameDurationMath.ClampFrameDuration(settings.FrameDuration);

            _lengthFrames.SetValueWithoutNotify(frameDuration);
            _lengthSeconds.SetValueWithoutNotify(FrameUtils.ToSecondsCount(frameDuration, framerate));
            _framerate.SetValueWithoutNotify(framerate);
            _seed.SetValueWithoutNotify(settings.Seed);
            _orientationChoices.SetValueWithoutNotify(settings.Orientation);
            _orientationWarning.Apply(settings.Orientation);
            RefreshRuntimeSeed();
            RefreshLevelId();
        }

        // Guarded separately from the rest: this one reads LevelMeta, which is a wholly separate
        // aggregate from Level and is not covered by ValidLevel. Prints the raw Guid rather than
        // LevelId.ToString(), which prefixes it with the type name - this row exists to be copied out
        // of, and "LevelId=..." is not what anyone would paste into a bug report.
        private void RefreshLevelId()
        {
            var meta = _gameData.MetaInfo.Meta;
            _levelId.SetValueWithoutNotify(meta == null ? string.Empty : meta.LevelId.value.ToString("D"));
        }

        // Reads LevelState, not the model: this row shows what playback resolved, which is the
        // authored seed only when there is one.
        private void RefreshRuntimeSeed()
        {
            _runtimeSeed.SetValueWithoutNotify(_playerService.CurrentSeed.ToString());
        }

        private UniTask OnLengthSecondsChanged(ChangeEvent<float> evt, CancellationToken token)
        {
            if (!_gameData.ValidLevel) return UniTask.CompletedTask;

            var framerate = FrameUtils.ClampFramerate(_gameData.Level.Settings.Fps);
            var seconds = Mathf.Max(_lengthSeconds.value, FrameRules.MinTime);
            ApplyFrameDuration(FrameUtils.ToFrameCount(seconds, framerate));
            return UniTask.CompletedTask;
        }
        private UniTask OnLengthFramesChanged(ChangeEvent<int> evt, CancellationToken token)
        {
            if (!_gameData.ValidLevel) return UniTask.CompletedTask;

            ApplyFrameDuration(_lengthFrames.value);
            return UniTask.CompletedTask;
        }
        private void OnMatchContentClicked(ClickEvent evt)
        {
            if (!_gameData.ValidLevel) return;

            ApplyFrameDuration(FrameDurationMath.GetContentFrameDuration(_gameData.Level));
        }

        // Only the number is written: no keyframe moves, which is exactly what the hint beside the
        // field says out loud. Rewriting the content to match is mod_framerate_remap's job, and the
        // button under the hint is how the author gets there.
        private UniTask OnFramerateChanged(ChangeEvent<int> evt, CancellationToken token)
        {
            if (!_gameData.ValidLevel) return UniTask.CompletedTask;

            var framerate = Mathf.Clamp(_framerate.value, FrameRules.MinFramerate, FrameRules.MaxFramerate);
            if (framerate != _gameData.Level.Settings.Fps)
            {
                var operation = _operationPool.Get<OpLevelSettingsFramerate>();
                operation.Init(framerate);
                _levelEditor.Execute(operation, _gameData);
            }

            // Seconds are frames divided by this, so the length row has to be re-read too.
            RefreshFields();
            return UniTask.CompletedTask;
        }

        // Unlike the two fields above, this one changes nothing about what is authored - it only
        // decides which numbers the level's random values land on. Clearing it back to
        // LevelRules.NullSeed is a first-class action, not a mistake: an unpinned level is the
        // normal state, and Randomize is here so pinning one down doesn't mean inventing a number.
        private UniTask OnSeedChanged(ChangeEvent<int> evt, CancellationToken token)
        {
            ApplySeed(_seed.value);
            return UniTask.CompletedTask;
        }
        private void OnSeedRandomizeClicked(ClickEvent evt) => ApplySeed(SettingsGroup.GenerateSeed());
        private void OnSeedClearClicked(ClickEvent evt) => ApplySeed(LevelRules.NullSeed);

        // Not an operation and not undoable, unlike everything else on this tab - it changes what
        // this session plays on, not what the level stores. See PlayerService.RegenerateSeed.
        private void OnRuntimeSeedRegenerateClicked(ClickEvent evt)
        {
            if (!_gameData.ValidLevel) return;

            _playerService.RegenerateSeed();
            RefreshRuntimeSeed();
        }

        private void ApplySeed(int seed)
        {
            if (!_gameData.ValidLevel) return;

            seed = LevelRules.ClampSeed(seed);

            if (seed != _gameData.Level.Settings.Seed)
            {
                var operation = _operationPool.Get<OpLevelSettingsSeed>();
                operation.Init(seed);
                _levelEditor.Execute(operation, _gameData);
            }

            RefreshFields();
        }

        // Refreshes unconditionally at the end, like ApplySeed: selecting the value already
        // stored executes no operation, and the caption still has to reflect what is selected.
        private void ApplyOrientation(LevelOrientation orientation)
        {
            if (!_gameData.ValidLevel) return;

            if (orientation != _gameData.Level.Settings.Orientation)
            {
                var operation = _operationPool.Get<OpLevelSettingsOrientation>();
                operation.Init(orientation);
                _levelEditor.Execute(operation, _gameData);
            }

            RefreshFields();
        }

        private void RequestGenerator(string nameKey) => _openGeneratorRequested.OnNext(nameKey);

        // Clamped here as well as inside the operation: an out-of-range length has to be reflected
        // back into both fields even when it resolves to the value already stored, which no
        // operation gets executed for.
        private void ApplyFrameDuration(int frameDuration)
        {
            frameDuration = FrameDurationMath.ClampFrameDuration(frameDuration);

            if (frameDuration != _gameData.Level.Settings.FrameDuration)
            {
                var operation = _operationPool.Get<OpLevelSettingsFrameDuration>();
                operation.Init(frameDuration);
                _levelEditor.Execute(operation, _gameData);
            }

            RefreshFields();
        }
    }
}
