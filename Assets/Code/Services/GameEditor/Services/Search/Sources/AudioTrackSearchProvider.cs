using System.Collections.Generic;
using System.Threading;
using BH.SDK.Models.Primitives;
using BH.Services.Shared;
using Cysharp.Threading.Tasks;
using BH.Services.Shared.Search.Models;

namespace BH.Services.GameEditor.Services.Search.Sources
{
    // The second half of content search beside the objects: a track has a name the author gave it. Keyframes
    // are NOT searchable: a KeyId is a track plus a frame and SearchPayload holds one int or one Guid, so the
    // payload must grow first.

    /// <summary> The level's audio tracks. </summary>
    public class AudioTrackSearchProvider : BaseSearchProvider
    {
        private const string UnnamedKey = "editor_search_unnamed-track";

        private readonly GameData _gameData;
        private readonly SearchNavigationService _navigation;

        public override SearchDomain Domain => SearchDomain.AudioTrack;
        public override string ActionLabelKey => "editor_search-action_select";
        public override string TypeLabelKey => "editor_search-type_audio-track";
        public override string PickerTitleKey => "editor_search-title_audio-track";
        public override SearchCellLayout Layout => SearchCellLayout.List;

        public AudioTrackSearchProvider(GameData gameData, SearchNavigationService navigation)
        {
            _gameData = gameData;
            _navigation = navigation;
        }

        // Order is the dictionary's own, which is the order the author added the tracks in - the same
        // reason every other collection here carries one: two unnamed tracks would otherwise swap
        // places with each other as a third is renamed.
        public override UniTask CollectAsync(List<SearchEntry> output, CancellationToken token)
        {
            if (!_gameData.ValidLevel) return Completed;

            var order = 0;

            foreach (var pair in _gameData.Level.Audio.Tracks)
            {
                var track = pair.Value;

                output.Add(SearchEntry.OfSpanned(Domain, SearchPayload.FromInt(pair.Key.value),
                    string.IsNullOrEmpty(track.Name) ? Text.Get(UnnamedKey) : track.Name,
                    track.Span, $"{track.Span.StartFrame}-{track.Span.LastFrame}",
                    order: order++, kind: SearchContentKind.AudioTrack));
            }

            return Completed;
        }

        public override void Activate(in SearchEntry entry)
            => _navigation.GoToAudioTrack(new AudioId(entry.Payload.Int), entry.Span);
    }
}
