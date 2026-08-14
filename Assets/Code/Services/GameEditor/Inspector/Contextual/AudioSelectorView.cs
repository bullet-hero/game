using System;
using System.Collections.Generic;
using BH.Core;
using BH.Core.Services;
using BH.Core.Utils;
using BH.SDK.Models.Enums.Resources;
using BH.SDK.Models.Primitives.Resources;
using BH.Services.GameEditor.Services;
using BH.Services.GameEditor.Settings;
using BH.Services.Shared;
using BH.Shared.Extensions;
using SimpleUITK;
using UniRx;
using UnityEngine;
using UnityEngine.UIElements;

namespace BH.Services.GameEditor.Inspector.Contextual
{
    /// <summary>
    /// Modal audio picker - same Game-defined/User-defined split and Open(current, onPicked)/Pick()
    /// shape as TextureSelectorView, but rows instead of image cells (audio has no thumbnail) and
    /// each row carries its own play/pause preview button, reusing EditorAudioService the same way
    /// LevelAudiosView's row-level preview does (see that class's own doc comment for the pooling
    /// rationale). Previews always stop on Hide (browsing away always resets progress, same policy
    /// LevelAudiosView.UnbindPreview documents).
    /// </summary>
    public class AudioSelectorView : View
    {
        private readonly GameData _gameData;
        private readonly GameResources _gameResources;
        private readonly RegistryManager _registryManager;
        private readonly EditorAudioService _editorAudio;
        private readonly GameResourceMetaRegistry _gameResourceMeta;
        private readonly EditorSettings _editorSettings;

        private readonly VisualElement _gameDefinedList;
        private readonly VisualElement _userDefinedList;
        private readonly Button _none;
        private readonly Button _cancel;
        private readonly Button _close;

        private readonly CompositeDisposable _disposables = new(8);
        private readonly Dictionary<VisualElement, AudioSource> _playing = new();
        private IDisposable _finishedSubscription;

        private Action<AudioResourceId> _onPicked;
        private AudioResourceId _currentAudioResourceId = AudioResourceId.Null;

        public AudioSelectorView(GameData gameData, GameResources gameResources, RegistryManager registryManager,
            EditorAudioService editorAudio, GameResourceMetaRegistry gameResourceMeta,
            EditorSettings editorSettings, VisualElement root) : base(root)
        {
            _gameData = gameData;
            _gameResources = gameResources;
            _registryManager = registryManager;
            _editorAudio = editorAudio;
            _gameResourceMeta = gameResourceMeta;
            _editorSettings = editorSettings;

            _gameDefinedList = Root.Q<VisualElement>("audio-selector-gamedefined-list");
            _userDefinedList = Root.Q<VisualElement>("audio-selector-userdefined-list");
            _none = Root.Q<Button>("audio-selector-none");
            _cancel = Root.Q<Button>("cancel");
            _close = Root.Q<Button>("close");
        }

        protected override void InitializeImpl()
        {
            base.InitializeImpl();
            _none.SubscribeCallback<ClickEvent>(_ => Pick(AudioResourceId.Null)).AddTo(_disposables);
            _cancel.SubscribeCallback<ClickEvent>(OnCancelClicked).AddTo(_disposables);
            _close.SubscribeCallback<ClickEvent>(OnCancelClicked).AddTo(_disposables);
            _finishedSubscription = _editorAudio.Finished.Subscribe(OnAudioFinished);
        }
        protected override void DisposeImpl()
        {
            base.DisposeImpl();
            _disposables.Dispose();
            _finishedSubscription?.Dispose();
        }
        protected override void HideImpl()
        {
            base.HideImpl();
            StopAllPreviews();
            _onPicked = null;
            _currentAudioResourceId = AudioResourceId.Null;
            _gameDefinedList.Clear();
            _userDefinedList.Clear();
        }

        // allowNone is the caller's decision, not this view's. A generator parameter naming an
        // optional track ("visualize nothing") legitimately holds Null, but LevelTrack
        // .AudioResourceId carries [RuleIPrimitiveIntNotNull] - offering None there would build a
        // level the format's own validator rejects. Off by default so a new caller has to think
        // about it.

        /// <summary> Opens the picker, highlighting currentAudioResourceId's row if it's in the list
        /// (no highlight otherwise), invoking onPicked with the chosen audioResourceId once, or never
        /// if cancelled/closed. With allowNone the picker also offers Null ("no clip"). </summary>
        public void Open(AudioResourceId currentAudioResourceId, Action<AudioResourceId> onPicked,
            bool allowNone = false)
        {
            _currentAudioResourceId = currentAudioResourceId;
            _onPicked = onPicked;
            _none.style.display = allowNone ? DisplayStyle.Flex : DisplayStyle.None;
            if (currentAudioResourceId.IsValid())
                _none.SetBorderColor(Color.clear, 0f);
            else
                _none.SetBorderColor(_editorSettings.SelectorCurrentColor, // same marker every row uses
                    _editorSettings.SelectorCurrentBorderWidth);
            Rebuild();
            Show();
        }

        private void Rebuild()
        {
            _gameDefinedList.Clear();
            _userDefinedList.Clear();

            foreach (var preset in _gameResources.AudioPresets)
                _gameDefinedList.Add(CreateRow(preset.AudioResourceId));

            if (_gameData.ValidLevel)
                foreach (var resource in _gameData.Level.Resources.Audios.Values)
                    _userDefinedList.Add(CreateRow(resource.AudioResourceId));
        }

        private VisualElement CreateRow(AudioResourceId audioResourceId)
        {
            var row = new VisualElement { style = { flexGrow = 1, flexDirection = FlexDirection.Row, alignItems = Align.Center } };
            row.AddToClassList("container1");
            row.style.marginTop = 2;
            row.style.marginBottom = 2;
            if (audioResourceId == _currentAudioResourceId)
                row.SetBorderColor(_editorSettings.SelectorCurrentColor, _editorSettings.SelectorCurrentBorderWidth);

            var playButton = new Button { text = string.Empty };
            playButton.AddToClassList("btn-icon1");
            playButton.style.width = 32;
            playButton.style.height = 32;
            SetIcon(playButton, false);
            row.Add(playButton);

            // Licensing is shown only for game-defined clips: a level's own audio is described by
            // its ResourceMeta record, which the author edits on the Metadata tab.
            var licensing = audioResourceId.IsGameDefined()
                && _gameResourceMeta.TryGet(ResourceType.Audio, audioResourceId.value, out var entry)
                ? $" - {LicensingDisplayUtils.GetGameResourceSummary(entry)}"
                : string.Empty;

            var label = new Label($"AudioResourceId={audioResourceId.value}{licensing}") { pickingMode = PickingMode.Ignore };
            label.AddToClassList("text1");
            label.style.flexGrow = 1;
            row.Add(label);

            playButton.RegisterCallback<ClickEvent>(evt =>
            {
                TogglePlay(row, playButton, audioResourceId);
                evt.StopPropagation(); // don't also Pick() when just previewing
            });
            row.RegisterCallback<ClickEvent>(_ => Pick(audioResourceId));

            return row;
        }

        // Same play/pause/stop shape as LevelAudiosView.TogglePlay - playing -> pause (keeps
        // position); paused -> resume; stopped -> start fresh.
        private void TogglePlay(VisualElement row, Button playButton, AudioResourceId audioResourceId)
        {
            if (_playing.TryGetValue(row, out var source))
            {
                if (source.isPlaying)
                {
                    _editorAudio.Pause(source);
                    SetIcon(playButton, false);
                }
                else
                {
                    _editorAudio.Resume(source);
                    SetIcon(playButton, true);
                }
                return;
            }

            if (!_registryManager.Audios.TryGetClip(audioResourceId, out var clip)) return;

            _playing[row] = _editorAudio.Play(clip);
            SetIcon(playButton, true);
        }

        private void OnAudioFinished(AudioSource source)
        {
            VisualElement matchedRow = null;
            foreach (var pair in _playing)
            {
                if (pair.Value != source) continue;
                matchedRow = pair.Key;
                break;
            }
            if (matchedRow == null) return;

            _playing.Remove(matchedRow);
            SetIcon(matchedRow.Q<Button>(), false);
        }

        private void StopAllPreviews()
        {
            // Stop() synchronously fires Finished -> OnAudioFinished, which removes from _playing -
            // iterate a snapshot so that mutation doesn't invalidate this foreach.
            var sources = new List<AudioSource>(_playing.Values);
            foreach (var source in sources)
                _editorAudio.Stop(source);
            _playing.Clear();
        }

        private void SetIcon(Button button, bool isPlaying)
        {
            button.style.backgroundImage = new StyleBackground(isPlaying ? _editorSettings.PlayEnable : _editorSettings.PlayDisable);
        }

        private void OnCancelClicked(ClickEvent evt) => Hide();
        private void Pick(AudioResourceId audioResourceId)
        {
            var callback = _onPicked;
            Hide();
            callback?.Invoke(audioResourceId);
        }
    }
}
