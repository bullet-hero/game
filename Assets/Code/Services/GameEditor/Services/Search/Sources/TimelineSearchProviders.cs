using System.Collections.Generic;
using System.Threading;
using BH.SDK.Models.Primitives;
using BH.Services.GameEditor.Models.Search;
using BH.Services.Shared;
using Cysharp.Threading.Tasks;

namespace BH.Services.GameEditor.Services.Search.Sources
{
    // The three level-global things that live on the timeline and can be navigated to. They share a
    // file because they share their whole shape - a name, a place in time, and an Activate that moves
    // the playhead - and three files each holding one twelve-line class would say less, not more.
    //
    // None of them is level CONTENT in the way an object is: they are markers on the ruler, the tempo
    // map behind it and the audio the level plays. What they have in common is that finding one and
    // going there is the entire interaction, which is exactly what the palette is for.
    //
    // Keyframes are deliberately NOT here. A keyframe's identity is a track plus a frame (KeyId), and
    // SearchPayload holds one int or one Guid - packing two numbers into one would work today and
    // break the first time a track index outgrows its half. That is a real gap, not an oversight.

    /// <summary> The level's markers. </summary>
    public class MarkerSearchProvider : BaseSearchProvider
    {
        private const string Unnamed = "(unnamed marker)";

        private readonly GameData _gameData;
        private readonly SearchNavigationService _navigation;

        public override SearchDomain Domain => SearchDomain.Marker;
        public override string ActionLabel => "Go to";
        public override string TypeLabel => "Marker";
        public override string PickerTitle => "Go to Marker";
        public override SearchCellLayout Layout => SearchCellLayout.List;

        public MarkerSearchProvider(GameData gameData, SearchNavigationService navigation)
        {
            _gameData = gameData;
            _navigation = navigation;
        }

        // A marker is addressed by its FRAME, which is also its identity in the model (the list is
        // keyed by nothing else) - so the payload is the frame and Activate needs no lookup.
        public override UniTask CollectAsync(List<SearchEntry> output, CancellationToken token)
        {
            if (!_gameData.ValidLevel) return Completed;

            foreach (var marker in _gameData.Level.Game.Events.Markers)
            {
                output.Add(SearchEntry.OfSpanned(Domain, SearchOrigin.User,
                    SearchPayload.FromInt(marker.Frame),
                    string.IsNullOrEmpty(marker.Name) ? Unnamed : marker.Name,
                    new FrameSpan(marker.Frame, 1), $"frame {marker.Frame}"));
            }

            return Completed;
        }

        public override void Activate(in SearchEntry entry) => _navigation.GoToFrame(entry.Payload.Int);
    }

    /// <summary> The level's beat segments - its tempo map. </summary>
    public class BeatSearchProvider : BaseSearchProvider
    {
        private const string Unnamed = "(unnamed segment)";

        private readonly GameData _gameData;
        private readonly SearchNavigationService _navigation;

        public override SearchDomain Domain => SearchDomain.Beat;
        public override string ActionLabel => "Go to";
        public override string TypeLabel => "Beat Segment";
        public override string PickerTitle => "Go to Beat Segment";
        public override SearchCellLayout Layout => SearchCellLayout.List;

        public BeatSearchProvider(GameData gameData, SearchNavigationService navigation)
        {
            _gameData = gameData;
            _navigation = navigation;
        }

        // Addressed by Span.StartFrame, the same identity every Operations/Beat/* operation uses -
        // legal because segments may not overlap, with the same consequence: an edit that moves a
        // segment changes what it is called, so a stale result navigates to where it used to be.
        public override UniTask CollectAsync(List<SearchEntry> output, CancellationToken token)
        {
            if (!_gameData.ValidLevel) return Completed;

            foreach (var segment in _gameData.Level.Game.Events.Beats)
            {
                output.Add(SearchEntry.OfSpanned(Domain, SearchOrigin.User,
                    SearchPayload.FromInt(segment.Span.StartFrame),
                    string.IsNullOrEmpty(segment.Name) ? Unnamed : segment.Name,
                    segment.Span, $"{segment.Bpm:0.##} BPM · {segment.BeatsPerBar}/bar"));
            }

            return Completed;
        }

        public override void Activate(in SearchEntry entry) => _navigation.GoToFrame(entry.Payload.Int);
    }

    /// <summary> The level's audio tracks. </summary>
    public class AudioTrackSearchProvider : BaseSearchProvider
    {
        private const string Unnamed = "(unnamed track)";

        private readonly GameData _gameData;
        private readonly SearchNavigationService _navigation;

        public override SearchDomain Domain => SearchDomain.AudioTrack;
        public override string ActionLabel => "Go to";
        public override string TypeLabel => "Audio Track";
        public override string PickerTitle => "Go to Audio Track";
        public override SearchCellLayout Layout => SearchCellLayout.List;

        public AudioTrackSearchProvider(GameData gameData, SearchNavigationService navigation)
        {
            _gameData = gameData;
            _navigation = navigation;
        }

        public override UniTask CollectAsync(List<SearchEntry> output, CancellationToken token)
        {
            if (!_gameData.ValidLevel) return Completed;

            foreach (var pair in _gameData.Level.Audio.Tracks)
            {
                var track = pair.Value;
                output.Add(SearchEntry.OfSpanned(Domain, SearchOrigin.User,
                    SearchPayload.FromInt(pair.Key.value),
                    string.IsNullOrEmpty(track.Name) ? Unnamed : track.Name,
                    track.Span, $"{track.Span.StartFrame}-{track.Span.LastFrame}"));
            }

            return Completed;
        }

        // Goes to where the track starts rather than selecting it: the audio timeline's own selection
        // is a different surface's state, and taking it over from the palette would leave the author
        // on a tab they never opened.
        public override void Activate(in SearchEntry entry)
            => _navigation.GoToFrame(entry.HasSpan ? entry.Span.StartFrame : 0);
    }
}
