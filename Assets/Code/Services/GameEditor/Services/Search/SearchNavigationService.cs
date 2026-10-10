using BH.Shared.Utils;
using BH.SDK.Models.Primitives;
using BH.Services.GameEditor.Views;
using BH.Services.Root.Models;
using BH.Services.Root.Services;
using VContainer;
using BH.Services.Shared.Search;
using BH.Services.Shared.Search.Models;

namespace BH.Services.GameEditor.Services.Search
{
    // What choosing a content result DOES, once for both domains. The playhead moves only when OUTSIDE the
    // span, to the NEAREST frame that plays (a reveal, not a rewind). The span is the AUTHORED one the index
    // was built from: template ids collide with FrameIds (ObjectSearchProvider.PrepareLiveTags).

    /// <summary> Takes the editor to a thing the author picked out of a search. </summary>
    public class SearchNavigationService
    {
        private readonly SelectionService _selection;
        private readonly AudioSelectionService _audioSelection;
        private readonly PlayData _playData;
        private readonly PlayerService _playerService;
        private readonly IObjectResolver _resolver;

        public SearchNavigationService(SelectionService selection,
            AudioSelectionService audioSelection, PlayData playData,
            PlayerService playerService, IObjectResolver resolver)
        {
            _selection = selection;
            _audioSelection = audioSelection;
            _playData = playData;
            _playerService = playerService;
            _resolver = resolver;
        }

        /// <summary> Selects the object alone and brings it into view - see <see cref="RevealSpan"/>
        /// for when that moves the playhead and when it deliberately does not. </summary>
        public void GoToObject(ObjectId objectId, FrameSpan span)
        {
            _selection.DeselectAll();
            _selection.Select(objectId);
            RevealSpan(span);
        }

        // The audio twin of GoToObject, and it SELECTS the track: "found it" must mean the same for both
        // halves. No tab is switched; the Audio inspector simply has something to show.

        /// <summary> Selects the audio track alone and brings it into view - see <see cref="RevealSpan"/>. </summary>
        public void GoToAudioTrack(AudioId audioId, FrameSpan span)
        {
            _audioSelection.DeselectAll();
            _audioSelection.Select(audioId);
            RevealSpan(span);
        }

        /// <summary> Moves the playhead onto the span only if it is not already inside it, and then
        /// no further than the nearest frame that plays. Touches neither selection nor play state. </summary>
        public void RevealSpan(FrameSpan span)
        {
            if (!_playData.levelInitialized) return;

            var framerate = _playerService.Framerate;
            var current = FrameUtils.ToFrame(_playData.timeLevel, framerate);
            var target = ResolveRevealFrame(span, current);
            if (target == current) return;

            _playData.timeLevel = FrameUtils.ToTime(target, framerate);
        }

        /// <summary> The pure half of <see cref="RevealSpan"/>: the frame a playhead at
        /// <paramref name="currentFrame"/> should end up on to see <paramref name="span"/>. </summary>
        public static int ResolveRevealFrame(in FrameSpan span, int currentFrame)
        {
            if (span.Contains(currentFrame)) return currentFrame;
            return currentFrame < span.StartFrame ? span.StartFrame : span.LastFrame;
        }

        /// <summary> Moves the playhead, without touching the selection or the play state. </summary>
        public void GoToFrame(int frame)
        {
            if (!_playData.levelInitialized) return;
            _playData.timeLevel = FrameUtils.ToTime(frame, _playerService.Framerate);
        }

        // A resource has no timeline place: choosing one opens the screen that owns resources
        // (LevelSettingsView does not expose its tab). Resolved on demand as a CYCLE BREAK: LevelSettingsView
        // -> EffectEditorView -> SearchPickerView -> SearchService -> every provider -> this service.

        /// <summary> Opens the Level Settings screen on the tab this domain's resources live on. </summary>
        public void GoToResource(SearchDomain domain)
            => _resolver.Resolve<LevelSettingsView>().ShowWithTab(TabOf(domain));

        // Ease has no tab of its own - it is an SDK enum with a preset asset each, not a resource a
        // level can hold - so it opens the screen and lands nowhere in particular.
        private static string TabOf(SearchDomain domain) => domain switch
        {
            SearchDomain.Texture => LevelSettingsView.TabTextures,
            SearchDomain.Font => LevelSettingsView.TabFonts,
            SearchDomain.Audio => LevelSettingsView.TabAudios,
            SearchDomain.Shape => LevelSettingsView.TabShapes,
            SearchDomain.Theme => LevelSettingsView.TabThemes,
            SearchDomain.Effect => LevelSettingsView.TabEffects,
            SearchDomain.Prefab => LevelSettingsView.TabPrefabs,
            _ => null,
        };
    }
}
