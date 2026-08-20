using BH.Shared.Utils;
using BH.SDK.Models.Primitives;
using BH.Services.GameEditor.Models.Search;
using BH.Services.GameEditor.Views;
using BH.Services.Root.Models;
using BH.Services.Root.Services;
using VContainer;

namespace BH.Services.GameEditor.Services.Search
{
    // What choosing a content result DOES, in one place rather than once per source. Both content
    // domains need it and the rule is the same for both, so a source that finds a thing should not
    // also decide what looking at it means.
    //
    // Moving the playhead is part of it by the author's decision: a result that is selected but not
    // visible reads as nothing having happened, since an object outside the current frame draws
    // nothing in the viewport. The playhead goes to the span's START rather than to its middle
    // because that is the frame the object's own keyframes are local to.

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

        /// <summary> Selects the object alone and puts the playhead on the first frame it plays. </summary>
        public void GoToObject(ObjectId objectId, FrameSpan span)
        {
            _selection.DeselectAll();
            _selection.Select(objectId);
            GoToFrame(span.StartFrame);
        }

        // The audio twin of GoToObject, and it SELECTS the track rather than only moving the playhead.
        // It used to do the second alone, on the grounds that the audio timeline's selection belongs to
        // that surface - but a track is half of what content search now looks through, and "found it"
        // has to mean the same thing for both halves. Selecting is also not the intrusive half of that
        // worry: no tab is switched here, the Audio inspector simply has something to show, exactly as
        // the Object inspector does after GoToObject.

        /// <summary> Selects the audio track alone and puts the playhead where it starts. </summary>
        public void GoToAudioTrack(AudioId audioId, FrameSpan span)
        {
            _audioSelection.DeselectAll();
            _audioSelection.Select(audioId);
            GoToFrame(span.StartFrame);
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
