using BH.Core.Services;
using BH.GameEditor;
using BH.GameEditor.Services;
using BH.Services.GameEditor.Agent;
using BH.Services.GameEditor.Agent.Music;
using BH.Services.GameEditor.Agent.Read;
using BH.Services.GameEditor.Agent.Vision;
using BH.Services.GameEditor.Inspector;
using BH.Services.GameEditor.Inspector.Contextual;
using BH.Services.GameEditor.InspectorAudio;
using BH.Services.GameEditor.InspectorBeat;
using BH.Services.GameEditor.InspectorEffect;
using BH.Services.GameEditor.InspectorKey;
using BH.Services.GameEditor.Services;
using BH.Services.GameEditor.Services.Search;
using BH.Services.GameEditor.Services.Search.Sources;
using BH.Services.GameEditor.Services.Share;
using BH.Services.GameEditor.Settings;
using BH.Services.GameEditor.Timelines;
using BH.Services.GameEditor.Utils;
using BH.Services.GameEditor.VideoExport;
using BH.Services.GameEditor.VideoExport.Ffmpeg;
using BH.Services.GameEditor.Views;
using BH.Services.GameEditor.ViewsUnmanaged;
using BH.Services.GameEditor.ViewsUnmanaged.Raw;
using BH.Services.GameEditor.ViewsUnmanaged.Resources;
using BH.Core.Models;
using BH.Core.Models.Controls;
using BH.Services.Root.Utils;
using BH.Services.Shared.Audio;
using BH.Services.Root.Views;
using BH.Services.Root.Views.Controls;
using BH.Services.Root.Views.Keybindings;
using BH.Services.Shared;
using BH.Services.Shared.Keybindings;
using BH.Services.Shared.Utils;
using SimpleUITK;
using UnityEngine;
using UnityEngine.UIElements;
using VContainer;
using BH.Services.Shared.Search;
using BH.Services.Shared.ViewsUnmanaged;

namespace BH.Services.GameEditor
{
    public class EditorScope : RootChildLifetimeScope
    {
        [SerializeField] private EditorSettings _editorSettings;
        [SerializeField] private LevelEditorSettings _levelEditorSettings;
        [SerializeField] private CameraDragViewportSettings _cameraDragViewportSettings;

        // Locked horizontal whatever the player or the level prefers (also for the preview player): the
        // docked panels have no vertical layout and the viewport is a hole in them, so EditorCameraService
        // assumes landscape.
        protected override OrientationContext OrientationContext => OrientationContext.Editor;

        // The editor answers to its own fader and a shorter list of sounds (UiSoundRouter is silent here;
        // EditorSoundService says what an edit RESULTED in): hours of work make a click per press fatigue.
        protected override UiSoundScale UiSoundScale => UiSoundScale.Editor;

        protected override void ConfigureChild(IContainerBuilder builder, ViewLayer layer)
        {
            builder.RegisterInstance(_editorSettings);
            builder.RegisterInstance(_levelEditorSettings);
            builder.RegisterInstance(_cameraDragViewportSettings);

            builder.Register<GameCycleService>(Lifetime.Singleton).AsSelf().AsImplementedInterfaces();
            builder.Register<OperationPool>(Lifetime.Singleton).AsImplementedInterfaces().AsSelf();
            // The platform is answered here rather than inside the buffer, so `GameEditor` stays
            // constructible with no player - it is the same inline question GameData already asks for
            // AudioLoadMode, and the decision it feeds is Core's HistoryBudgetPlanner.
            builder.Register<OperationBuffer>(Lifetime.Singleton)
                .WithParameter(InputPlatformRules.Resolve(Application.isMobilePlatform))
                .AsImplementedInterfaces().AsSelf();
            builder.Register<LevelEditor>(Lifetime.Singleton).AsImplementedInterfaces().AsSelf();

            ConfigureUI(builder, layer);

            // BEFORE every overlay below, because all of them take it: hold the preview key and
            // each one tears its inframe objects down for as long as it is held, while the UI stops
            // being composited. The cameras deliberately do not take it - see the service itself.
            builder.Register<EditorPreviewModeService>(Lifetime.Singleton).AsImplementedInterfaces().AsSelf();
            builder.Register<EditorCameraService>(Lifetime.Singleton).AsImplementedInterfaces().AsSelf();
            builder.Register<MarchingLinesPool>(Lifetime.Singleton).AsImplementedInterfaces().AsSelf();
            builder.Register<InframeCameraRectService>(Lifetime.Singleton).AsImplementedInterfaces().AsSelf();
            builder.Register<InframeSelectionService>(Lifetime.Singleton).AsImplementedInterfaces().AsSelf();
            // Before SelectionService deliberately: the click policies read this, and it must not
            // reach a selection service itself - see MultiSelectModeService's own header comment on
            // the dependency cycle that would close.
            builder.Register<MultiSelectModeService>(Lifetime.Singleton).AsImplementedInterfaces().AsSelf();
            builder.Register<SelectionService>(Lifetime.Singleton).AsImplementedInterfaces().AsSelf();
            builder.Register<KeySelectionService>(Lifetime.Singleton).AsImplementedInterfaces().AsSelf();
            // "Select it here, see it there" - the one channel the hierarchy and the level timeline
            // both feed and both listen to; see its own header on why it is not SelectionService.OnAdd.
            builder.Register<SelectionRevealService>(Lifetime.Singleton).AsImplementedInterfaces().AsSelf();
            // "What is folded", for the frame hierarchy and the object timelines both - one owner,
            // because a fold made on either surface is the same author gesture. See its own header
            // on why the two get separate instances until the sync setting says otherwise.
            builder.Register<ExpansionService>(Lifetime.Singleton).AsImplementedInterfaces().AsSelf();
            builder.Register<GizmosModeService>(Lifetime.Singleton).AsImplementedInterfaces().AsSelf();
            // The viewport's tool mode has a timeline counterpart, one slot per timeline - see
            // TimelineToolModeService's own header on why it stopped being one global value.
            builder.Register<TimelineToolModeService>(Lifetime.Singleton).AsImplementedInterfaces().AsSelf();
            // The keyboard half of the tool above - a service of its own because the press belongs
            // to no single timeline (see its own header).
            builder.Register<TimelineToolShortcutService>(Lifetime.Singleton).AsImplementedInterfaces().AsSelf();
            // What answers the one objection a per-tab tool has: with the author's setting on, the
            // tab arrived at comes back on Selection rather than on a blade left armed there.
            builder.Register<TimelineToolTabResetService>(Lifetime.Singleton).AsImplementedInterfaces().AsSelf();
            // The tab strip's own keyboard half, beside the tool keys rather than folded into them:
            // a tab press OPENS the panel it names where a tool press declines on a shut one.
            builder.Register<TimelineTabShortcutService>(Lifetime.Singleton).AsImplementedInterfaces().AsSelf();
            builder.Register<GizmosOverlayService>(Lifetime.Singleton).AsImplementedInterfaces().AsSelf();
            builder.Register<GizmosInputService>(Lifetime.Singleton).AsImplementedInterfaces().AsSelf();
            // The viewport grid's own pair, deliberately not folded into GizmosModeService: the grid
            // is drawn whatever the active gizmo is, and it is the one overlay that also answers a
            // question about input (what a position drag snaps onto).
            builder.Register<GridModeService>(Lifetime.Singleton).AsImplementedInterfaces().AsSelf();
            builder.Register<GridOverlayService>(Lifetime.Singleton).AsImplementedInterfaces().AsSelf();
            // Collider overlays: one per selected object, always on, plus the global view behind a session
            // toggle. Two services, as "what does this hit" and "what hits anything" are different questions
            // (ColliderViewModeService).
            builder.Register<SelectionColliderOverlayService>(Lifetime.Singleton).AsImplementedInterfaces().AsSelf();
            builder.Register<ColliderViewModeService>(Lifetime.Singleton).AsImplementedInterfaces().AsSelf();
            builder.Register<ColliderOverlayService>(Lifetime.Singleton).AsImplementedInterfaces().AsSelf();

            // What the BOT is thinking, on the same terms: a BaseInframeService that owns no objects
            // at all while its master preference is off, which is the default.
            builder.Register<ReflexDebugOverlayService>(Lifetime.Singleton).AsImplementedInterfaces().AsSelf();
            builder.Register<GizmosModeKeybindingService>(Lifetime.Singleton).AsImplementedInterfaces().AsSelf();
            builder.Register<AudioSelectionService>(Lifetime.Singleton).AsImplementedInterfaces().AsSelf();
            // The beat grid's own pair: what is selected on the Events timeline's Beat lane, and the
            // tap history both the left panel and the inspector read (see BeatTapService's header on
            // why one history serves two tappers).
            builder.Register<BeatSelectionService>(Lifetime.Singleton).AsImplementedInterfaces().AsSelf();
            builder.Register<BeatTapService>(Lifetime.Singleton).AsImplementedInterfaces().AsSelf();
            // After every selection service and the mode: it reads all of them, and nothing reads it
            // back (see its own header on the cycle that keeps it out of MultiSelectModeService).
            builder.Register<SelectionSummaryService>(Lifetime.Singleton).AsImplementedInterfaces().AsSelf();
            builder.Register<DeleteSelectionService>(Lifetime.Singleton).AsImplementedInterfaces().AsSelf();
            // The other selection-wide action: "show me this one". It reaches the timelines and the
            // hierarchy through SelectionRevealService rather than through either of them directly.
            builder.Register<PingSelectionService>(Lifetime.Singleton).AsImplementedInterfaces().AsSelf();
            // And the third: "fold what I have in front of me". Beside Delete and Ping because it
            // resolves the same two sources of "what is pointed at" they do.
            builder.Register<TimelineFoldService>(Lifetime.Singleton).AsImplementedInterfaces().AsSelf();
            builder.Register<ClipboardService>(Lifetime.Singleton).AsImplementedInterfaces().AsSelf();

            // The search stack, bottom-up: navigation, one source per domain, the registry, the index, the
            // service. Sources register AsImplementedInterfaces, so a new domain is a registration and
            // nothing else.
            builder.Register<EditorCommandRegistry>(Lifetime.Singleton).AsImplementedInterfaces().AsSelf();
            builder.Register<SearchNavigationService>(Lifetime.Singleton).AsImplementedInterfaces().AsSelf();
            builder.Register<CommandSearchProvider>(Lifetime.Singleton).AsImplementedInterfaces().AsSelf();
            builder.Register<ObjectSearchProvider>(Lifetime.Singleton).AsImplementedInterfaces().AsSelf();
            builder.Register<ShapeSearchProvider>(Lifetime.Singleton).AsImplementedInterfaces().AsSelf();
            builder.Register<TextureSearchProvider>(Lifetime.Singleton).AsImplementedInterfaces().AsSelf();
            builder.Register<FontSearchProvider>(Lifetime.Singleton).AsImplementedInterfaces().AsSelf();
            builder.Register<AudioSearchProvider>(Lifetime.Singleton).AsImplementedInterfaces().AsSelf();
            builder.Register<EffectSearchProvider>(Lifetime.Singleton).AsImplementedInterfaces().AsSelf();
            builder.Register<PrefabSearchProvider>(Lifetime.Singleton).AsImplementedInterfaces().AsSelf();
            builder.Register<ThemeSearchProvider>(Lifetime.Singleton).AsImplementedInterfaces().AsSelf();
            builder.Register<EaseSearchProvider>(Lifetime.Singleton).AsImplementedInterfaces().AsSelf();
            builder.Register<AudioTrackSearchProvider>(Lifetime.Singleton).AsImplementedInterfaces().AsSelf();
            builder.Register<ShareDestinationSearchProvider>(Lifetime.Singleton).AsImplementedInterfaces().AsSelf();
            builder.Register<SearchSourceRegistry>(Lifetime.Singleton).AsImplementedInterfaces().AsSelf();
            builder.Register<SearchIndexService>(Lifetime.Singleton).AsImplementedInterfaces().AsSelf();

            // The index no longer subscribes to anything itself - that is what let it move into
            // Services.Shared - so this is what keeps it current against the level being edited,
            // and the only place a LevelEditorOperation is still read as an invalidation.
            builder.Register<EditorSearchInvalidator>(Lifetime.Singleton).AsImplementedInterfaces().AsSelf();

            // The engine asks for a bound rather than for this asset: EditorSettings.SearchGroup
            // is the ISearchLimits implementation, and a host with no editor settings supplies
            // its own.
            builder.RegisterInstance<ISearchLimits>(_editorSettings.Search);
            builder.Register<SearchService>(Lifetime.Singleton).AsImplementedInterfaces().AsSelf();
            builder.Register<ReferenceNameService>(Lifetime.Singleton).AsImplementedInterfaces().AsSelf();
            builder.Register<FrameSpanContextService>(Lifetime.Singleton).AsImplementedInterfaces().AsSelf();
            builder.Register<LevelResourcesService>(Lifetime.Singleton).AsImplementedInterfaces().AsSelf();
            builder.Register<LevelShapesService>(Lifetime.Singleton).AsImplementedInterfaces().AsSelf();
            builder.Register<LevelLogoService>(Lifetime.Singleton).AsImplementedInterfaces().AsSelf();
            builder.Register<LevelThemesService>(Lifetime.Singleton).AsImplementedInterfaces().AsSelf();
            builder.Register<LevelEffectsService>(Lifetime.Singleton).AsImplementedInterfaces().AsSelf();
            builder.Register<LevelPrefabsService>(Lifetime.Singleton).AsImplementedInterfaces().AsSelf();
            builder.Register<CollectionImportService>(Lifetime.Singleton).AsSelf();
            builder.Register<LibraryPickStaging>(Lifetime.Singleton).AsSelf();
            builder.Register<WorkshopPublishService>(Lifetime.Singleton).AsSelf();
            builder.Register<ResourceConflictResolver>(Lifetime.Singleton).AsImplementedInterfaces().AsSelf();
            builder.Register<LevelArchiveService>(Lifetime.Singleton).AsImplementedInterfaces().AsSelf();

            // How a level, a collection or a resource leaves the device (Services/Share): one class per
            // destination, the registry the picker lists them from, and what every share surface is
            // built with.
            builder.Register<ArchiveShareDestination>(Lifetime.Singleton).AsSelf();
            builder.Register<SteamWorkshopShareDestination>(Lifetime.Singleton).AsSelf();
            builder.Register<ShareDestinationRegistry>(Lifetime.Singleton).AsSelf();
            builder.Register<ShareViewFactory>(Lifetime.Singleton).AsSelf();
            builder.Register<EditorSoundService>(Lifetime.Singleton).AsImplementedInterfaces().AsSelf();
            builder.Register<EditorAudioMuteService>(Lifetime.Singleton).AsImplementedInterfaces().AsSelf();
            builder.Register<EditorPostProcessingService>(Lifetime.Singleton).AsImplementedInterfaces().AsSelf();
            builder.Register<EditorService>(Lifetime.Singleton).AsImplementedInterfaces().AsSelf();

            // Both live here rather than in RootScope, and it is the same reason `EditorService`
            // does: only the editor writes a level, so only the editor can owe it a backup.
            builder.Register<LevelBackupService>(Lifetime.Singleton).AsSelf();
            builder.Register<AutosaveService>(Lifetime.Singleton).AsImplementedInterfaces().AsSelf();

            // The editor's half of the AI bridge (Agent/AGENTS.md): who is busy, and what has changed.
            builder.Register<PlayheadScrubTracker>(Lifetime.Singleton).AsImplementedInterfaces().AsSelf();
            builder.Register<UserActivityMonitor>(Lifetime.Singleton).AsImplementedInterfaces().AsSelf();
            builder.Register<EditorAgentSession>(Lifetime.Singleton).AsImplementedInterfaces().AsSelf();
            builder.Register<AgentBatchRunner>(Lifetime.Singleton).AsSelf();
            builder.Register<AgentLevelReader>(Lifetime.Singleton).AsSelf();
            builder.Register<AgentLevelHandlers>(Lifetime.Singleton).AsSelf();
            builder.Register<AgentSessionHandlers>(Lifetime.Singleton).AsSelf();
            builder.Register<AgentPrefabHandlers>(Lifetime.Singleton).AsSelf();
            builder.Register<AgentGeneratorHandlers>(Lifetime.Singleton).AsSelf();
            builder.Register<AgentResourceHandlers>(Lifetime.Singleton).AsSelf();
            builder.Register<AgentValidateHandlers>(Lifetime.Singleton).AsSelf();
            builder.Register<AgentRawHandlers>(Lifetime.Singleton).AsSelf();
            builder.Register<AgentCommandHandlers>(Lifetime.Singleton).AsSelf();
            builder.Register<AgentFrameProbe>(Lifetime.Singleton).AsImplementedInterfaces().AsSelf();
            builder.Register<SchematicRenderer>(Lifetime.Singleton).AsSelf();
            builder.Register<ExplainService>(Lifetime.Singleton).AsSelf();
            builder.Register<ShapesAtlas>(Lifetime.Singleton).AsSelf();
            builder.Register<AgentVisionHandlers>(Lifetime.Singleton).AsSelf();
            builder.Register<AgentPresence>(Lifetime.Singleton).AsImplementedInterfaces().AsSelf();
            builder.Register<AgentCaptureService>(Lifetime.Singleton).AsImplementedInterfaces().AsSelf();
            builder.Register<AgentRevealService>(Lifetime.Singleton).AsSelf();
            builder.Register<AgentCaptureHandlers>(Lifetime.Singleton).AsSelf();
            builder.Register<AudioAnalysisService>(Lifetime.Singleton).AsImplementedInterfaces().AsSelf();
            builder.Register<AgentMusicHandlers>(Lifetime.Singleton).AsSelf();
            builder.Register<AgentBeatgridHandlers>(Lifetime.Singleton).AsSelf();
            builder.Register<AiContextFolder>(Lifetime.Singleton).AsImplementedInterfaces().AsSelf();
            builder.Register<AgentContextHandlers>(Lifetime.Singleton).AsSelf();
            builder.Register<AgentGuideHandlers>(Lifetime.Singleton).AsSelf();
            builder.Register<EditorAgentHandlers>(Lifetime.Singleton).AsImplementedInterfaces().AsSelf();
            builder.Register<EditorLeaveGuard>(Lifetime.Singleton).AsImplementedInterfaces().AsSelf();

            // The authoring half of the statistics. It writes only the editor block of a level file
            // - a preview run launched from here sets no record, since it plays a level that exists
            // in memory and differs from the one on disk.
            builder.Register<EditorStatisticsService>(Lifetime.Singleton).AsImplementedInterfaces().AsSelf();
            builder.Register<LevelDirtyService>(Lifetime.Singleton).AsImplementedInterfaces().AsSelf();
            builder.Register<LevelDemandMeasureService>(Lifetime.Singleton).AsImplementedInterfaces().AsSelf();
            builder.Register<LevelDurationSyncService>(Lifetime.Singleton).AsImplementedInterfaces().AsSelf();
            builder.Register<UnsavedChangesGuard>(Lifetime.Singleton).AsSelf();

            // Reads a level the editor may not open and writes an editable copy of it. Registered
            // here rather than in RootScope because it is an EDITOR action - the menu has no reason
            // to copy anything.
            builder.Register<LevelCopyService>(Lifetime.Singleton).AsSelf();

            builder.Register<PrefabModeService>(Lifetime.Singleton).AsImplementedInterfaces().AsSelf();
            builder.Register<PrefabFlattenService>(Lifetime.Singleton).AsImplementedInterfaces().AsSelf();
            builder.Register<PrefabPackService>(Lifetime.Singleton).AsImplementedInterfaces().AsSelf();
            builder.Register<EditorReadOnlyService>(Lifetime.Singleton).AsImplementedInterfaces().AsSelf();

            // The only way out of this screen for somebody holding a gamepad - see its own header.
            builder.Register<EditorEscapeService>(Lifetime.Singleton).AsImplementedInterfaces().AsSelf();
            builder.Register<OperationHistoryJumpService>(Lifetime.Singleton).AsImplementedInterfaces().AsSelf();
            builder.Register<LevelRulesService>(Lifetime.Singleton).AsImplementedInterfaces().AsSelf();
            builder.Register<RawEditService>(Lifetime.Singleton).AsImplementedInterfaces().AsSelf();
            builder.Register<GeneratorExternalInputsService>(Lifetime.Singleton).AsImplementedInterfaces().AsSelf();

            // Video export: the ffmpeg probe (its result is cached per app session, see FfmpegProbe) and
            // the export itself, which steps the level from PostLateTick.
            builder.Register<FfmpegProbe>(Lifetime.Singleton).AsImplementedInterfaces().AsSelf();
            builder.Register<VideoExportService>(Lifetime.Singleton).AsImplementedInterfaces().AsSelf();

            builder.Register<EditorEntryPoint>(Lifetime.Singleton).AsImplementedInterfaces().AsSelf();
        }

        private static void ConfigureUI(IContainerBuilder builder, ViewLayer layer)
        {
            var root = layer.Root;

            // Disables UI Toolkit's built-in arrow-key/Tab/gamepad focus-ring navigation across
            // the whole editor UI - see UIFocusUtils.DisableFocusNavigation.
            UIFocusUtils.DisableFocusNavigation(root);

            // Two consumers, two questions: EditorAvatarService gates avatar input on this element's focus
            // (UIFocusUtils.IsFocusInside), EditorInputCameraView frames Ping/Camera into its area. Queried
            // once, as the registrations below need it.
            var inputPanelElement = root.Q<VisualElement>("input-panel");

            builder.RegisterView<EditorView>(root, "editor-screen");
            builder.RegisterViewUnmanaged<LogView>(root, "console-view");
            // Registered by hand rather than through RegisterViewUnmanaged: it takes TWO
            // VisualElements, and that helper's WithParameter(element) binds by TYPE, which the second
            // one would collide with. Named parameters are what keep the two apart.
            builder.Register<EditorInputCameraView>(Lifetime.Singleton)
                .WithParameter("root", root.Q<VisualElement>("input-camera"))
                .WithParameter("viewportPanel", inputPanelElement)
                .AsSelf().AsImplementedInterfaces();
            builder.RegisterViewUnmanaged<NotificationView>(root, "console-panel");
            builder.RegisterViewUnmanaged<AgentBadgeView>(root, "agent-badge");
            builder.RegisterViewUnmanaged<FrameHierarchyView>(root, "frame-hierarchy-panel");
            builder.RegisterViewUnmanaged<InspectorView>(root, "inspector-tab");
            builder.RegisterViewUnmanaged<InspectorKeyView>(root, "inspector-keyframe-tab");
            builder.RegisterViewUnmanaged<InspectorEffectView>(root, "inspector-effect-tab");
            builder.RegisterViewUnmanaged<InspectorAudioView>(root, "inspector-audio-tab");
            builder.RegisterViewUnmanaged<InspectorPrefabModeView>(root, "inspector-prefab-mode-tab");
            builder.RegisterViewUnmanaged<InspectorBeatView>(root, "inspector-beat-tab");
            builder.RegisterViewUnmanaged<LevelTimelineView>(root, "timeline-level-tab");
            builder.RegisterViewUnmanaged<LocalTimelineView>(root, "timeline-local-tab");
            builder.RegisterViewUnmanaged<AudioTimelineView>(root, "timeline-audio-tab");
            builder.RegisterViewUnmanaged<EventsTimelineView>(root, "timeline-events-tab");
            builder.RegisterViewUnmanaged<PrefabTimelineView>(root, "timeline-prefab-tab");
            // The sixth timeline, and the only one outside the bottom panel - it is the Beat
            // window's own strip. Registered beside the others because it IS one of them.
            builder.RegisterViewUnmanaged<BeatTimelineView>(root, "beat-strip");
            // One picker for nine domains - see SearchPickerView. ThemeRefSelectorView keeps its own
            // modal: it picks an INDEX into the theme active on one frame, its cells are colours with
            // no names, and there is nothing there to search.
            builder.RegisterViewUnmanaged<SearchPickerView>(root, "search-picker-view");
            builder.RegisterViewUnmanaged<SearchPaletteView>(root, "search-palette-view");
            builder.RegisterViewUnmanaged<ThemeRefSelectorView>(root, "theme-ref-selector-view");
            builder.RegisterViewUnmanaged<CurveEditorView>(root, "curve-editor-view");
            builder.RegisterViewUnmanaged<GradientEditorView>(root, "gradient-editor-view");
            builder.RegisterViewUnmanaged<StringLocalizedEditorView>(root, "string-localized-editor-container");
            builder.RegisterViewUnmanaged<GeneratorsView>(root, "generators-view");
            builder.RegisterViewUnmanaged<VideoExportView>(root, "video-export-view");
            builder.RegisterViewUnmanaged<BeatWindowView>(root, "beat-view");
            builder.RegisterViewUnmanaged<ClipboardView>(root, "clipboard-view");
            builder.RegisterViewUnmanaged<ExpansionMaskView>(root, "expansion-mask-view");
            builder.RegisterViewUnmanaged<InteropReportView>(root, "interop-report-view");

            builder.RegisterView<EditorSettingsView>(root, "editor-settings-screen");

            // Its element is declared LAST in EditorRoot.uxml, above all three screen instances,
            // since seven operations spread across them can ask it and sibling order is draw order.
            builder.RegisterViewUnmanaged<UnsavedChangesView>(root, "unsaved-changes");
            builder.RegisterViewUnmanaged<CopyLevelView>(root, "copy-level");
            builder.RegisterViewUnmanaged<EditorLevelsView>(root, "open-level-view");
            builder.RegisterViewUnmanaged<EditorCreateLevelView>(root, "create-level-view");
            builder.RegisterViewUnmanaged<LibraryView>(root, "library-view");
            builder.RegisterViewUnmanaged<LevelCollectionsView>(root, "collections-view");
            builder.RegisterViewUnmanaged<LevelPublicationView>(root, "publication-view");
            builder.RegisterViewUnmanaged<CommunityView>(root, "community-view");

            builder.RegisterView<LevelSettingsView>(root, "level-settings-screen");
            builder.RegisterViewUnmanaged<EditorLevelView>(root, "play-view");
            builder.RegisterViewUnmanaged<ResourceMetaEditorView>(root, "resource-meta-editor-view");
            builder.RegisterViewUnmanaged<LevelCoreView>(root, "core-view");
            builder.RegisterViewUnmanaged<LevelMetadataView>(root, "metadata-view");
            builder.RegisterViewUnmanaged<LevelTexturesView>(root, "textures-view");
            builder.RegisterViewUnmanaged<LevelFontsView>(root, "fonts-view");
            builder.RegisterViewUnmanaged<LevelAudiosView>(root, "audios-view");
            builder.RegisterViewUnmanaged<ShapeEditorView>(root, "shape-editor-view");
            builder.RegisterViewUnmanaged<ShapeLibraryBrowserView>(root, "shape-library-browser-view");
            builder.RegisterViewUnmanaged<LevelShapesView>(root, "shapes-view");
            builder.RegisterViewUnmanaged<ThemeEditorView>(root, "theme-editor-view");
            builder.RegisterViewUnmanaged<ThemeLibraryBrowserView>(root, "theme-library-browser-view");
            builder.RegisterViewUnmanaged<LevelThemesView>(root, "themes-view");
            builder.RegisterViewUnmanaged<EffectEditorView>(root, "effect-editor-view");
            builder.RegisterViewUnmanaged<EffectLibraryBrowserView>(root, "effect-library-browser-view");
            builder.RegisterViewUnmanaged<LevelEffectsView>(root, "effects-view");
            builder.RegisterViewUnmanaged<PrefabLibraryBrowserView>(root, "prefab-library-browser-view");
            builder.RegisterViewUnmanaged<LevelPrefabsView>(root, "prefabs-view");
            builder.RegisterViewUnmanaged<LevelHistoryView>(root, "history-view");
            builder.RegisterViewUnmanaged<LevelRulesView>(root, "rules-view");
            builder.RegisterViewUnmanaged<LevelFontCacheView>(root, "fontcache-view");
            // RawAddView before RawView: the tab injects the modal it opens, and both live inside
            // LevelSettingsScreen.uxml rather than the editor screen - a modal on the other side would
            // open underneath this screen.
            builder.RegisterViewUnmanaged<RawAddView>(root, "raw-add-view");
            builder.RegisterViewUnmanaged<RawView>(root, "raw-view");
            builder.RegisterViewUnmanaged<LevelDangerousView>(root, "dangerous-view");
            builder.RegisterViewUnmanaged<LevelBackupsView>(root, "backups-view");
            // The question in front of deleting a referenced resource. One instance for all
            // seven resource tabs, and NOT DangerousActionView - see its own header on why the
            // app-wide one cannot be reached from the Level Settings screen.
            builder.RegisterViewUnmanaged<ResourceDeleteConfirmView>(root, "resource-delete-window");
            builder.RegisterViewUnmanaged<ResourceConflictView>(root, "resource-conflict-view");
            builder.RegisterViewUnmanaged<LevelResourceConflictView>(root, "level-resource-conflict-view");

            // The Controls tab's panels: each is its own .uxml and its own unmanaged view, adopted by
            // SettingsView (and the device panel adopts the four device ones plus the shared gamepad block).

            // Its rows are built from ShortcutCatalog, so the .uxml carries the containers only.

            // Not a View - it builds forms into whatever container a caller hands it (GeneratorsView
            // for Content/Modifier generators, EditorCreateLevelView for Level ones). Registered here
            // rather than in ConfigureChild because it injects the contextual selector views above.
            builder.Register<GeneratorFormBuilder>(Lifetime.Singleton).AsSelf();

            // Not a View itself (no Bind/Show/Hide lifecycle of its own) - just needs the same
            // scoped "editor-screen" element EditorView above already queries, to find the
            // panel/TabView elements it now owns instead of EditorView.
            var editorScreenElement = root.Q<VisualElement>("editor-screen");
            builder.Register<EditorPanelsService>(Lifetime.Singleton)
                .WithParameter(editorScreenElement).AsImplementedInterfaces().AsSelf();

            // Registered here rather than in ConfigureChild since it needs the queried VisualElement
            // (`input-panel`, resolved at the top of this method), same reasoning as
            // EditorPanelsService above.
            builder.Register<EditorAvatarService>(Lifetime.Singleton)
                .WithParameter(inputPanelElement).AsImplementedInterfaces().AsSelf();
        }
    }
}
