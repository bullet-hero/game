using System.Collections.Generic;
using System.Threading;
using BH.Core;
using BH.Core.Services;
using BH.Core.Utils;
using BH.SDK.Models.Enums.Resources;
using BH.SDK.Models.Primitives.Resources;
using BH.Services.GameEditor.Settings;
using BH.Services.GameEditor.Utils;
using BH.Services.Shared;
using Cysharp.Threading.Tasks;
using UniRx;
using UnityEngine;
using UnityEngine.UIElements;
using BH.Services.Shared.Search;
using BH.Services.Shared.Search.Models;
using BH.Services.Shared.Search.Views;
using BH.Services.Shared.Audio;

namespace BH.Services.GameEditor.Services.Search.Sources
{
    // The one domain with something to DO short of picking: previewing a clip (SearchCell.Action). Playback
    // is keyed by AudioResourceId, NOT the row element: the list virtualises, so a row is handed to another
    // clip while one plays.

    /// <summary> Built-in audio presets and the level's own clips. </summary>
    public class AudioSearchProvider : BaseSearchProvider, ISearchRepaintSource, System.IDisposable
    {
        private readonly GameData _gameData;
        private readonly GameResources _gameResources;
        private readonly RegistryManager _registryManager;
        private readonly ResourceManager _resourceManager;
        private readonly GameResourceMetaRegistry _gameResourceMeta;
        private readonly AppAudioService _editorAudio;
        private readonly EditorSettings _editorSettings;
        private readonly SearchNavigationService _navigation;

        // The clip is stored beside the source, not just the source: AppAudioService hands out a
        // pooled AudioSource, so a finished one is reused for a different clip and a lookup that only
        // remembered the source would report the wrong row as playing.
        private readonly Dictionary<int, (AudioSource Source, AudioClip Clip)> _playing = new();

        // Each BUILT-IN preset's pack as a localization KEY, resolved per bind: the picker outlives a
        // language change and the index does not rebuild. A level's own clips have none.
        private readonly Dictionary<int, string> _presetGroupKeys = new();

        private readonly System.IDisposable _finishedSubscription;

        /// <summary>Raised when a preview ends on its own, so the play icon can go back.</summary>
        public event System.Action RepaintRequested;

        public override SearchDomain Domain => SearchDomain.Audio;
        public override string PickerTitleKey => "editor_search-title_audio";
        public override string ActionLabelKey => "editor_search-action_open";
        public override SearchCellLayout Layout => SearchCellLayout.List;
        public override SearchOriginMask OfferedOrigins => SearchOriginMask.Game | SearchOriginMask.Level;

        public AudioSearchProvider(GameData gameData, GameResources gameResources,
            RegistryManager registryManager, ResourceManager resourceManager,
            GameResourceMetaRegistry gameResourceMeta, AppAudioService editorAudio,
            EditorSettings editorSettings, SearchNavigationService navigation)
        {
            _gameData = gameData;
            _gameResources = gameResources;
            _registryManager = registryManager;
            _resourceManager = resourceManager;
            _gameResourceMeta = gameResourceMeta;
            _editorAudio = editorAudio;
            _editorSettings = editorSettings;
            _navigation = navigation;

            // A clip running to its end is released without a press here: this repaints the icon (an explicit
            // Stop fires it too).
            _finishedSubscription = _editorAudio.Finished.Subscribe(OnPreviewFinished);
        }

        public void Dispose() => _finishedSubscription?.Dispose();

        // The key is found first and removed after the loop rather than inside it: mutating a
        // Dictionary mid-enumeration is legal on this runtime and not on every one, and the saving is
        // nothing - the map holds one entry per clip the author has previewed.
        private void OnPreviewFinished(AudioSource source)
        {
            // Nullable rather than a -1 sentinel: a resource id's range is the format's business and
            // nothing here should assume it is positive.
            int? found = null;

            foreach (var pair in _playing)
            {
                if (pair.Value.Source != source) continue;

                found = pair.Key;
                break;
            }

            if (!found.HasValue) return;

            _playing.Remove(found.Value);
            RepaintRequested?.Invoke();
        }

        public override UniTask CollectAsync(List<SearchEntry> output, CancellationToken token)
        {
            // ONE running counter across both tiers - see EffectSearchProvider for why.
            var order = 0;

            foreach (var preset in _gameResources.AudioPresets)
            {
                if (preset.Group != null)
                    _presetGroupKeys[preset.AudioResourceId.value] = preset.Group.NameKey;

                output.Add(Build(preset.AudioResourceId, order++, SearchOrigin.Game));
            }

            if (_gameData.ValidLevel)
            {
                foreach (var resource in _gameData.Level.Resources.Audios.Values)
                    output.Add(Build(resource.AudioResourceId, order++, SearchOrigin.Level));
            }

            return Completed;
        }

        private SearchEntry Build(AudioResourceId id, int order, SearchOrigin origin)
            => SearchEntry.Of(Domain, SearchPayload.Of(id),
                SearchResourceTitles.ForAudio(_registryManager, _resourceManager, id, Text),
                id.value.ToString(), order: order, origin: origin);

        public override void BindCell(SearchCell cell, in SearchEntry entry, in SearchMatchRanges ranges)
        {
            base.BindCell(cell, entry, ranges);

            var id = entry.Payload.AsAudioResourceId();

            // The pack's name beats the raw id on the one tier that has a pack; a preset with no group asset
            // keeps the id.
            if (_presetGroupKeys.TryGetValue(id.value, out var groupKey)
                && !string.IsNullOrEmpty(groupKey))
                cell.SetSubtitle(Text.Get(groupKey));

            cell.tooltip = id.IsGameDefined()
                           && _gameResourceMeta.TryGet(ResourceType.Audio, id.value, out var metaEntry)
                ? LicensingDisplayUtils.GetGameResourceSummary(metaEntry)
                : null;

            var raw = id.value;
            cell.SetButton(PlayIcon(raw), () => TogglePlay(cell, raw));
        }

        // Same play/pause/resume shape as LevelAudiosView.TogglePlay - playing -> pause (keeps
        // position); paused -> resume; stopped -> start fresh.
        private void TogglePlay(SearchCell cell, int rawId)
        {
            if (TryGetOwnSource(rawId, out var owned))
            {
                if (owned.isPlaying) _editorAudio.Pause(owned);
                else _editorAudio.Resume(owned);

                cell.SetButton(PlayIcon(rawId), () => TogglePlay(cell, rawId));
                return;
            }

            if (!_registryManager.Audios.TryGetClip(new AudioResourceId(rawId), out var clip)) return;

            _playing[rawId] = (_editorAudio.Play(clip), clip);
            cell.SetButton(PlayIcon(rawId), () => TogglePlay(cell, rawId));
        }

        private bool TryGetOwnSource(int rawId, out AudioSource source)
        {
            source = null;
            if (!_playing.TryGetValue(rawId, out var entry)) return false;
            if (entry.Source == null || entry.Source.clip != entry.Clip) return false;

            source = entry.Source;
            return true;
        }

        // Same mapping the old picker used - PlayEnable while a clip is running, PlayDisable when it
        // is not - so the icon keeps meaning what it always meant here and on the transport bar.
        private VectorImage PlayIcon(int rawId)
            => TryGetOwnSource(rawId, out var source) && source.isPlaying
                ? _editorSettings.Icons.PlayEnable
                : _editorSettings.Icons.PlayDisable;

        public override void Activate(in SearchEntry entry) => _navigation.GoToResource(SearchDomain.Audio);
    }
}