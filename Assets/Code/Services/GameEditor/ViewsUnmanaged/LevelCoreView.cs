using System;
using System.Threading;
using BH.Core.Utils;
using BH.GameEditor;
using BH.GameEditor.Base;
using BH.GameEditor.Operations;
using BH.GameEditor.Services;
using BH.SDK.Rules;
using BH.Services.GameEditor.Settings;
using BH.Services.GameEditor.Utils;
using BH.Services.Shared;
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

        private readonly FloatField _lengthSeconds;
        private readonly IntegerField _lengthFrames;
        private readonly Button _lengthMatch;
        private readonly Button _lengthGenerator;

        private readonly IntegerField _framerate;
        private readonly Button _framerateGenerator;

        private readonly AsyncRunner<ChangeEvent<float>> _lengthSecondsRunner;
        private readonly AsyncRunner<ChangeEvent<int>> _lengthFramesRunner;
        private readonly AsyncRunner<ChangeEvent<int>> _framerateRunner;

        private readonly Subject<string> _openGeneratorRequested = new();
        private readonly CompositeDisposable _disposables;

        public LevelCoreView(GameData gameData, LevelEditor levelEditor, OperationPool operationPool,
            EditorSettings editorSettings, VisualElement root) : base(root)
        {
            _gameData = gameData;
            _levelEditor = levelEditor;
            _operationPool = operationPool;

            _lengthSeconds = root.Q<FloatField>("core-length-seconds");
            _lengthFrames = root.Q<IntegerField>("core-length-frames");
            _lengthMatch = root.Q<Button>("core-length-match");
            _lengthGenerator = root.Q<Button>("core-length-generator");

            _framerate = root.Q<IntegerField>("core-framerate-value");
            _framerateGenerator = root.Q<Button>("core-framerate-generator");

            _lengthSeconds.isDelayed = true;
            _lengthFrames.isDelayed = true;
            _framerate.isDelayed = true;

            _lengthSecondsRunner = new AsyncRunner<ChangeEvent<float>>(OnLengthSecondsChanged, editorSettings.DirtyFieldDelay);
            _lengthFramesRunner = new AsyncRunner<ChangeEvent<int>>(OnLengthFramesChanged, editorSettings.DirtyFieldDelay);
            _framerateRunner = new AsyncRunner<ChangeEvent<int>>(OnFramerateChanged, editorSettings.DirtyFieldDelay);

            _disposables = new CompositeDisposable(8);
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

            _levelEditor.AnyApplied.Subscribe(AnyApplied).AddTo(_disposables);

            return;
            void AnyApplied(LevelEditorOperation _) => RefreshFields();
        }
        protected override void DisposeImpl()
        {
            base.DisposeImpl();
            _disposables.Dispose();
            _lengthSecondsRunner.Dispose();
            _lengthFramesRunner.Dispose();
            _framerateRunner.Dispose();
            _openGeneratorRequested.Dispose();
        }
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
            var framerate = FrameUtils.ClampFramerate(settings.Framerate);
            var frameDuration = FrameDurationMath.ClampFrameDuration(settings.FrameDuration);

            _lengthFrames.SetValueWithoutNotify(frameDuration);
            _lengthSeconds.SetValueWithoutNotify(FrameUtils.ToTime(frameDuration, framerate));
            _framerate.SetValueWithoutNotify(framerate);
        }

        private UniTask OnLengthSecondsChanged(ChangeEvent<float> evt, CancellationToken token)
        {
            if (!_gameData.ValidLevel) return UniTask.CompletedTask;

            var framerate = FrameUtils.ClampFramerate(_gameData.Level.Settings.Framerate);
            var seconds = Mathf.Max(_lengthSeconds.value, FrameRules.MinTime);
            ApplyFrameDuration(FrameUtils.ToFrame(seconds, framerate));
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
            if (framerate != _gameData.Level.Settings.Framerate)
            {
                var operation = _operationPool.Get<OpLevelSettingsFramerate>();
                operation.Init(framerate);
                _levelEditor.Execute(operation, _gameData);
            }

            // Seconds are frames divided by this, so the length row has to be re-read too.
            RefreshFields();
            return UniTask.CompletedTask;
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
