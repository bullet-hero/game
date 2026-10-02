using BH.Services.Shared.Storage;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Threading;
using BH.Core.Services;
using BH.GameEditor;
using BH.GameEditor.Services;
using BH.SDK.Models.Enums.Resources;
using BH.SDK.Models.Primitives.Resources;
using BH.SDK.Models.Resources;
using BH.SDK.Utils;
using BH.Services.GameEditor.Services;
using BH.Services.GameEditor.Settings;
using BH.Services.Shared;
using BH.Services.Shared.Progress;
using BH.Shared.Localization;
using Cysharp.Threading.Tasks;
using UniRx;
using UnityEngine;
using UnityEngine.UIElements;
using BH.Services.Shared.Audio;

namespace BH.Services.GameEditor.ViewsUnmanaged.Resources
{
    public class LevelAudiosView : BaseLevelResourceView<AudioResourceId>
    {
        private readonly RegistryManager _registryManager;
        private readonly AppAudioService _editorAudio;
        private readonly EditorSettings _editorSettings;

        // The AudioSource currently assigned to a given row's play button - playing OR paused
        // (a stopped/never-started row has no entry). Reused PlayEnable/PlayDisable icon pair -
        // same "toggled on/off" convention this project already uses for e.g. CollisionEnable/
        // CollisionDisable - there's no separate two-bar pause glyph in the sprite library.
        private readonly Dictionary<VisualElement, AudioSource> _playing = new();

        // See LevelTexturesView's _resources field comment - same reason (Dictionary itemsSource
        // snapshot for ListView).
        private readonly List<AudioResource> _resources = new();

        private IDisposable _finishedSubscription;

        public LevelAudiosView(GameData gameData, LevelResourcesService resourcesService,
            FileSystemService fileSystem, EditorSettings editorSettings, RegistryManager registryManager,
            AppAudioService editorAudio, ResourceMetaEditorView metaEditor,
            LevelEditor levelEditor, OperationPool operationPool, BusyGateService busy,
            ResourceDeleteConfirmView deleteConfirm,
            ILocalizedText text, VisualElement root)
            : base(gameData, resourcesService, fileSystem, editorSettings,
                metaEditor, levelEditor, operationPool, busy, deleteConfirm, text,
                "resources-audios-list", "resources-audios-uri-type", "resources-audios-uri",
                "resources-audios-browse", "resources-audios-add", root)
        {
            _registryManager = registryManager;
            _editorAudio = editorAudio;
            _editorSettings = editorSettings;
        }

        // A tab: ButtonMaskGroupWrapper hides it whenever another one is picked, so it leaves the
        // panel while unselected, and anything it schedules waits for the next show.
        // Docs/Plans/UI_PANEL_COST_PLAN.md sets the conditions.
        protected override bool DetachWhenHidden => true;

        protected override void InitializeImpl()
        {
            base.InitializeImpl();
            _finishedSubscription = _editorAudio.Finished.Subscribe(OnAudioFinished);
        }
        protected override void DisposeImpl()
        {
            _finishedSubscription?.Dispose();
            base.DisposeImpl();
        }

        protected override ResourceType MetaResourceType => ResourceType.Audio;

        protected override string BrowseTitle => Text.Get("editor_resources_browse_audio");
        protected override string BrowseExtensions => "wav,mp3,ogg";

        protected override IList GetResources()
        {
            _resources.Clear();
            _resources.AddRange(GameData.Level.Resources.Audios.Values);
            return _resources;
        }
        protected override AudioResourceId GetResourceIdAt(int index) => _resources[index].AudioResourceId;
        protected override string GetResourceUriAt(int index)
        {
            var sources = _resources[index].Sources;
            return sources.Count > 0 ? sources[0].Uri : string.Empty;
        }

        protected override UniTask<bool> Add(ResourceUriType uriType, string uri, CancellationToken token)
            => ResourcesService.AddAudio(uriType, uri, token);

        // The level walked whole, templates included - see the SDK's ResourceReferenceUtils.
        protected override int CountReferences(AudioResourceId resourceId)
            => ResourceReferenceUtils.CountAudioReferences(GameData.Level, resourceId);

        protected override void Remove(AudioResourceId resourceId) => ResourcesService.RemoveAudio(resourceId);
        protected override UniTask Reimport(AudioResourceId resourceId) => ResourcesService.ReimportAudio(resourceId);

        protected override void BindPreview(VisualElement element, ItemState state, AudioResourceId resourceId)
        {
            var playButton = element.Q<Button>("preview-audio-play");
            playButton.style.display = DisplayStyle.Flex;
            SetIcon(playButton, false);

            state.OnPreviewClicked = () => TogglePlay(element, playButton, resourceId);
        }
        // Called both when a row is recycled for a different resource and when the whole view is
        // hidden - always a full Stop (not Pause), so "leaving" always resets progress, per spec.
        protected override void UnbindPreview(VisualElement element, ItemState state)
        {
            base.UnbindPreview(element, state);
            if (!_playing.Remove(element, out var source)) return;

            _editorAudio.Stop(source);
            SetIcon(element.Q<Button>("preview-audio-play"), false);
        }

        // Just a play/pause toggle: playing -> pause (position kept); paused -> resume; stopped ->
        // start fresh. Full reset only happens via UnbindPreview (row recycled / view hidden).
        private void TogglePlay(VisualElement element, Button playButton, AudioResourceId resourceId)
        {
            if (_playing.TryGetValue(element, out var source))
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

            if (!_registryManager.Audios.TryGetClip(resourceId, out var clip)) return;

            _playing[element] = _editorAudio.Play(clip);
            SetIcon(playButton, true);
        }

        // Reflects a source that finished playing on its own (AppAudioService already
        // released it back to the pool) back onto whichever row's button was showing it.
        private void OnAudioFinished(AudioSource source)
        {
            VisualElement matchedElement = null;
            foreach (var pair in _playing)
            {
                if (pair.Value != source) continue;
                matchedElement = pair.Key;
                break;
            }
            if (matchedElement == null) return;

            _playing.Remove(matchedElement);
            SetIcon(matchedElement.Q<Button>("preview-audio-play"), false);
        }

        private void SetIcon(Button button, bool isPlaying)
        {
            button.style.backgroundImage = new StyleBackground(isPlaying ? _editorSettings.Icons.PlayEnable : _editorSettings.Icons.PlayDisable);
        }
    }
}
