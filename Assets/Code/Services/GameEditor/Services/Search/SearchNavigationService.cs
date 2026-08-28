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
    // What choosing a content result DOES, in one place rather than once per source. Both content
    // domains need it and the rule is the same for both, so a source that finds a thing should not
    // also decide what looking at it means.
    //
    // Moving the playhead is part of it by the author's decision: a result that is selected but not
    // visible reads as nothing having happened, since an object outside the current frame draws
    // nothing in the viewport. But it is a REVEAL, not a rewind - a result the playhead already sits
    // inside is on screen already, and jumping anyway throws away the frame the author was working
    // on to show them what they can already see. So the playhead moves only when it is OUTSIDE the
    // span, and then only as far as the NEAREST frame that plays (the start when it sits before the
    // span, the last frame when it sits after) rather than always to the start - the shortest move
    // that makes the thing visible is also the one that disturbs the least around it.
    //
    // The span is the AUTHORED one, the same one the search index was built from, and no live frame
    // set is consulted: FrameIds answers for the level's own scope alone, while template objects
    // inside Prefab Mode carry ids from their own counter that collide with it (see
    // ObjectSearchProvider.PrepareLiveTags, which guards on exactly that). One rule for both content
    // domains beats a sharper one that silently means something else in half the editor.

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

        // The audio twin of GoToObject, and it SELECTS the track rather than only moving the playhead.
        // It used to do the second alone, on the grounds that the audio timeline's selection belongs to
        // that surface - but a track is half of what content search now looks through, and "found it"
        // has to mean the same thing for both halves. Selecting is also not the intrusive half of that
        // worry: no tab is switched here, the Audio inspector simply has something to show, exactly as
        // the Object inspector does after GoToObject.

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

        // A resource has no place on the timeline to go to, so choosing one out of the palette opens
        // the screen that owns resources. It does NOT open the specific tab: LevelSettingsView is a
        // ViewParent whose tab selection is not exposed, and reaching in to expose it is a change to
        // that screen rather than to this feature. Opening the screen is honest and useful; landing on
        // the exact tab is a follow-up.
        //
        // Resolved on demand rather than constructor-injected, and that is a CYCLE BREAK rather than a
        // style choice: LevelSettingsView -> EffectEditorView -> SearchPickerView -> SearchService ->
        // the source registry -> every provider -> this service. Taking the view here closes that
        // loop and VContainer refuses to build the scope at all. Resolving at call time keeps the
        // graph acyclic, and by the time anyone can press a search result the scope is long since up.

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
