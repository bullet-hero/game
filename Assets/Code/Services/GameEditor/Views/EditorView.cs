using System;
using System.Collections.Generic;
using BH.GameEditor;
using BH.GameEditor.Base;
using BH.GameEditor.Operations;
using BH.GameEditor.Operations.Audio;
using BH.GameEditor.Services;
using BH.GamePlayer;
using BH.SDK.Models.Enums.Controls;
using BH.SDK.Models.Primitives;
using BH.SDK.Rules;
using BH.Services.GameEditor.Inspector;
using BH.Services.GameEditor.Inspector.Contextual;
using BH.Services.GameEditor.InspectorAudio;
using BH.Services.GameEditor.InspectorBeat;
using BH.Services.GameEditor.InspectorEffect;
using BH.Services.GameEditor.InspectorKey;
using BH.Services.GameEditor.Models;
using BH.Services.GameEditor.Models.Search;
using BH.Services.GameEditor.Services;
using BH.Services.GameEditor.Settings;
using BH.SDK.Models.Enums.Settings;
using BH.Services.GameEditor.Timelines;
using BH.Services.GameEditor.UI;
using BH.Services.GameEditor.Utils;
using BH.Services.GameEditor.ViewsUnmanaged;
using BH.Services.Root.Models;
using BH.Services.Root.Services;
using BH.Services.Root.Views;
using BH.Services.Shared;
using BH.Shared.Localization;
using BH.Shared.Logging;
using BH.Services.Shared.Controls;
using BH.Services.Shared.Elements;
using BH.Services.Shared.Progress;
using BH.Services.Shared.UI;
using BH.Services.Shared.Keybindings;
using BH.Services.Shared.Search.Models;
using BH.Services.Shared.Utils;
using BH.Shared.Extensions;
using BH.Shared.Utils;
using SimpleUITK;
using UniRx;
using Unity.Collections;
using Unity.Mathematics;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;
using VContainer.Unity;
using BH.Services.Shared.ViewsUnmanaged;
using Cysharp.Threading.Tasks;

namespace BH.Services.GameEditor.Views
{
    // Panel open/close and tab-selection state used to live here - moved to EditorPanelsService
    // (BH.Services.GameEditor.Services), which also drives tab-focus and loop-range computation
    // off the same panel/tab state - see that class for the full rationale.
    public class EditorView : ViewParent, ITickable
    {
        /// <summary> Marks <c>save</c> while there are unsaved edits. See EditorStyle.uss. </summary>
        private const string SaveDirtyClass = "save--dirty";

        private readonly GameData _gameData;
        private readonly PlayerService _playerService;
        private readonly PlayData _playData;
        private readonly EditorService _editorService;
        private readonly LevelEditor _editor;
        private readonly UserLogger _logger;
        private readonly ILocalizedText _loc;
        private readonly LevelPlayer _player;
        private readonly OperationBuffer _operationBuffer;
        private readonly OperationPool _operationPool;
        private readonly EditorSettings _editorSettings;
        private readonly EditorAudioMuteService _audioMute;
        private readonly EditorAvatarService _editorAvatar;
        private readonly EditorPostProcessingService _editorPostProcessing;
        private readonly EditorPanelsService _panels;
        private readonly PrefabModeService _prefabModeService;
        private readonly ControlService _controls;
        private readonly ClipboardService _clipboard;
        private readonly ClipboardView _clipboardView;
        private readonly ContextMenuView _contextMenuView;
        private readonly InteropReportView _interopReportView;
        private readonly LevelDirtyService _dirty;
        private readonly SelectionSummaryService _selectionSummary;
        private readonly PingSelectionService _pingSelection;
        private readonly SearchPickerView _searchPicker;
        private readonly LevelPrefabsService _prefabs;
        private readonly PrefabFlattenService _prefabFlatten;
        private readonly PrefabPackService _prefabPack;
        private readonly List<ContextMenuItem> _viewportMenuItems = new(8);
        private readonly List<ContextMenuItem> _addMenuItems = new(8);

        private readonly Button _settingsLevel;
        private readonly Button _settingsEditor;
        private readonly Button _settings;

        private readonly Button _undo;
        private readonly Button _redo;
        private readonly Button _save;
        private readonly Button _copy;
        private readonly Button _paste;
        private readonly Button _duplicate;
        private readonly Button _clipboardOpen;
        private readonly Button _consoleOpen;
        private readonly Button _camera;
        private readonly Button _ping;
        private readonly Button _mute;
        private readonly Button _minimizePanels;
        private readonly Button _searchContent;
        private readonly Button _searchCommands;
        private readonly Button _playerActive;
        private readonly Button _postProcessingActive;
        private readonly Button _viewportToolsToggle;
        private readonly VisualElement _viewportToolsLeft;
        private readonly VisualElement _viewportToolsRight;
        private readonly VisualElement _viewportToolsToggleRow;
        private bool _viewportToolsHidden;
        private bool _scrubberFillReported;

        private readonly VisualElement _playerInputIndicator;

        private readonly EditorReadOnlyService _readOnly;

        private readonly VisualElement _leftPanel;
        private readonly VisualElement _rightPanel;
        private readonly VisualElement _bottomPanel;
        private readonly VisualElement _readOnlyIndicator;

        private readonly Button _addObject;
        private readonly Button _openGenerators;
        private readonly Button _openBeat;
        private readonly Button _prefabModeStatus;
        private readonly Button _multiSelectStatus;

        private readonly Button _gizmosSelection;
        private readonly Button _gizmosPosition;
        private readonly Button _gizmosRotation;
        private readonly Button _gizmosScale;
        private readonly Button _gizmosSize;
        private readonly Button _gizmosAnchors;
        private readonly Button _gizmosPivot;
        private readonly Button _gizmosHidden;
        private readonly Button _gizmosMagnet;
        private readonly Button _viewportGrid;
        private readonly Button _viewportColliders;

        private readonly FrameLabelField _frameLabelField;
        private readonly Label _timeLabel;
        private readonly List<ContextMenuItem> _timeFormatMenuItems = new(4);
        private readonly SpeedLabelField _speedLabelField;
        private readonly EditorCommandRegistry _commands;
        private readonly TooltipShortcutRegistry _tooltipShortcuts;
        private readonly SearchPaletteView _searchPaletteView;
        private readonly DeleteSelectionService _deleteSelection;

        private readonly ToggleImageButtonWrapper _playButton;
        private readonly ToggleImageButtonWrapper _muteButton;
        private readonly Slider _timelineProgress;

        // Tick runs every Unity frame, these three change only when playback actually moves. Each
        // write costs more than the comparison guarding it: the frame label re-formats a string and
        // re-shapes its text, and the slider repositions its dragger.
        private int _lastShownFrame = FrameRules.NoFrame;
        private float _lastShownTime = float.NaN;
        private float _lastShownSpeed = float.NaN;
        private float _lastShownProgress = float.NaN;

        private readonly EditorInputCameraView _editorInputCameraView;

        private readonly SelectionService _selection;
        private readonly TimelineFoldService _timelineFold;
        private readonly PrefabTimelineView _prefabTimeline;
        private readonly KeySelectionService _keySelection;
        private readonly AudioSelectionService _audioSelection;
        private readonly MultiSelectModeService _multiSelectMode;
        private readonly KeybindingsService _keybindings;
        private readonly GizmosModeService _gizmosMode;
        private readonly GridModeService _gridMode;
        private readonly ColliderViewModeService _colliderViewMode;
        private readonly GeneratorsView _generatorsView;
        private readonly VideoExportView _videoExportView;
        private readonly BeatWindowView _beatWindowView;
        private readonly LogView _logView;

        private readonly CompositeDisposable _disposables;

        // A RUNNING WRITE TAKES AWAY ONLY THE WRITE BUTTONS. This screen used to disable its whole root
        // instead, and it had to: the save serialized the LIVE level, so any edit made during it was a
        // `Collection was modified` or a torn file. `EditorService.SaveInternal` snapshots first now, so
        // the ~10 s of serializing and writing touch nothing the author can reach, and the freeze is
        // the snapshot alone - measured at 31 ms on a 3.2 MB level and 124 ms on a 13.8 MB one, taken
        // synchronously, with nothing to press during it.
        private readonly BusyButtonView _saveBusy;

        public EditorView(LogView logView, EditorInputCameraView editorInputCameraView,
            NotificationView notificationView, FrameHierarchyView frameHierarchyView,
            LevelTimelineView levelTimelineView, LocalTimelineView localTimelineView,
            AudioTimelineView audioTimelineView, EventsTimelineView eventsTimelineView,
            PrefabTimelineView prefabTimelineView,
            InspectorView inspectorView, InspectorKeyView inspectorKeyView, InspectorEffectView inspectorEffectView,
            InspectorAudioView inspectorAudioView, InspectorPrefabModeView inspectorPrefabModeView,
            InspectorBeatView inspectorBeatView,
            BeatTimelineView beatTimelineView, BeatWindowView beatWindowView,
            SearchPickerView searchPickerView, ThemeRefSelectorView themeRefSelectorView,
            StringLocalizedEditorView stringLocalizedEditorView,
            CurveEditorView curveEditorView, GradientEditorView gradientEditorView,
            GeneratorsView generatorsView, VideoExportView videoExportView,
            SelectionService selection, KeySelectionService keySelection, KeybindingsService keybindings,
            GizmosModeService gizmosMode, GridModeService gridMode, ColliderViewModeService colliderViewMode,
            GameData gameData, PlayerService playerService, PlayData playData,
            EditorService editorService, LevelEditor editor, UserLogger logger, ILocalizedText loc,
            LevelPlayer player, OperationBuffer operationBuffer, OperationPool operationPool,
            EditorSettings editorSettings, EditorAudioMuteService audioMute, EditorAvatarService editorAvatar,
            EditorPostProcessingService editorPostProcessing, EditorPanelsService panels,
            PrefabModeService prefabModeService, ControlService controls,
            LevelPrefabsService prefabs, PrefabFlattenService prefabFlatten, PrefabPackService prefabPack,
            AudioSelectionService audioSelection, MultiSelectModeService multiSelectMode,
            ClipboardService clipboard, ClipboardView clipboardView,
            ContextMenuView contextMenuView, SelectionSummaryService selectionSummary,
            PingSelectionService pingSelection,
            EditorCommandRegistry commands, TooltipShortcutRegistry tooltipShortcuts,
            SearchPaletteView searchPaletteView,
            DeleteSelectionService deleteSelection, InteropReportView interopReportView,
            UnsavedChangesView unsavedChangesView, ExpansionMaskView expansionMaskView,
            ResourceConflictView resourceConflictView,
            LevelDirtyService dirty, BusyGateService busy,
            EditorReadOnlyService readOnly, PointerScrubService pointerScrub,
            TimelineFoldService timelineFold,
            VisualElement root) : base(root)
        {
            _interopReportView = interopReportView;
            _timelineFold = timelineFold;
            _dirty = dirty;
            _commands = commands;
            _tooltipShortcuts = tooltipShortcuts;
            _searchPaletteView = searchPaletteView;
            _deleteSelection = deleteSelection;
            _clipboard = clipboard;
            _clipboardView = clipboardView;
            _contextMenuView = contextMenuView;
            _selectionSummary = selectionSummary;
            _pingSelection = pingSelection;
            _searchPicker = searchPickerView;
            _prefabs = prefabs;
            _prefabFlatten = prefabFlatten;
            _prefabPack = prefabPack;
            _readOnly = readOnly;
            _controls = controls;
            _gameData = gameData;
            _playerService = playerService;
            _playData = playData;
            _editorService = editorService;
            _editor = editor;
            _logger = logger;
            _loc = loc;
            _player = player;
            _operationBuffer = operationBuffer;
            _operationPool = operationPool;
            _editorSettings = editorSettings;
            _audioMute = audioMute;
            _editorAvatar = editorAvatar;
            _editorPostProcessing = editorPostProcessing;
            _panels = panels;
            _prefabModeService = prefabModeService;
            _selection = selection;
            _keySelection = keySelection;
            _audioSelection = audioSelection;
            _multiSelectMode = multiSelectMode;
            _keybindings = keybindings;
            _gizmosMode = gizmosMode;
            _gridMode = gridMode;
            _colliderViewMode = colliderViewMode;
            _generatorsView = generatorsView;
            _videoExportView = videoExportView;
            _beatWindowView = beatWindowView;
            _logView = logView;

            _settingsLevel = root.Q<Button>("level-settings");
            _settingsEditor = root.Q<Button>("editor-settings");
            _settings = root.Q<Button>("settings");

            _undo = root.Q<Button>("undo");
            _redo = root.Q<Button>("redo");
            _save = root.Q<Button>("save");
            _copy = root.Q<Button>("copy");
            _paste = root.Q<Button>("paste");
            _duplicate = root.Q<Button>("duplicate");
            _clipboardOpen = root.Q<Button>("clipboard-open");
            _camera = root.Q<Button>("camera");
            _ping = root.Q<Button>("ping");
            _mute = root.Q<Button>("editor-mute");
            _minimizePanels = root.Q<Button>("editor-minimize-panels");
            _searchContent = root.Q<Button>("search-content");
            _searchCommands = root.Q<Button>("search-commands");
            _playerActive = root.Q<Button>("editor-player-active");
            _postProcessingActive = root.Q<Button>("editor-postprocessing-active");
            _viewportToolsToggle = root.Q<Button>("viewport-tools-toggle");
            _viewportToolsLeft = root.Q<VisualElement>("viewport-tools-left");
            _viewportToolsRight = root.Q<VisualElement>("viewport-tools-right");
            _viewportToolsToggleRow = root.Q<VisualElement>("viewport-tools-toggle-row");

            _playerInputIndicator = root.Q<VisualElement>("player-input-indicator");

            _leftPanel = root.Q<VisualElement>("left-panel");
            _rightPanel = root.Q<VisualElement>("right-panel");
            _bottomPanel = root.Q<VisualElement>("bottom-panel");
            _readOnlyIndicator = root.Q<VisualElement>("editor-readonly-indicator");

            _addObject = root.Q<Button>("add-object");
            _openGenerators = root.Q<Button>("open-generators");
            _openBeat = root.Q<Button>("open-beat");
            _consoleOpen = root.Q<Button>("console-open");
            _prefabModeStatus = root.Q<Button>("prefab-mode-status");
            _multiSelectStatus = root.Q<Button>("multi-select-status");

            _gizmosSelection = root.Q<Button>("gizmos-selection");
            _gizmosPosition = root.Q<Button>("gizmos-position");
            _gizmosRotation = root.Q<Button>("gizmos-rotation");
            _gizmosScale = root.Q<Button>("gizmos-scale");
            _gizmosSize = root.Q<Button>("gizmos-size");
            _gizmosAnchors = root.Q<Button>("gizmos-anchors");
            _gizmosPivot = root.Q<Button>("gizmos-pivot");
            _gizmosHidden = root.Q<Button>("gizmos-hidden");
            _gizmosMagnet = root.Q<Button>("gizmos-magnet");
            _viewportGrid = root.Q<Button>("viewport-grid");
            _viewportColliders = root.Q<Button>("viewport-colliders");

            _playButton = new ToggleImageButtonWrapper(root.Q<Button>("toggle-play"), _editorSettings.Icons.PlayEnable,
                _editorSettings.Icons.PlayDisable);
            _muteButton = new ToggleImageButtonWrapper(_mute, _editorSettings.Icons.EditorMuteEnable,
                _editorSettings.Icons.EditorMuteDisable);
            _timelineProgress = root.Q<Slider>("timeline-progress");
            // Both take the scrub service as well as their own mouse dragger: the dragger is
            // mouse-only by construction (a runtime panel sends no mouse events for a finger), so
            // without this the transport could not be moved on a phone at all.
            _timeLabel = root.Q<Label>("time-label");
            _frameLabelField = new FrameLabelField(_timeLabel, playerService,
                pointerScrub, loc.Get("field_common_time"));
            _speedLabelField = new SpeedLabelField(root.Q<Label>("speed-label"),
                root.Q<Button>("left-speed-move"), root.Q<Button>("right-speed-move"),
                pointerScrub, loc.Get("field_common_speed"));

            // The spinner goes on the button that STARTED the write, whichever mode is in force -
            // under `Everything` the whole screen is grey, and grey alone says "wait" without saying
            // what for.
            _saveBusy = new BusyButtonView(busy, _save);

            _editorInputCameraView = editorInputCameraView;

            AddChild(logView);
            AddChild(_editorInputCameraView);
            // Asked by an import from a search picker - see ResourceConflictResolver for the twin.
            AddChild(resourceConflictView);
            AddChild(notificationView);

            AddChild(frameHierarchyView);

            AddChild(levelTimelineView);
            AddChild(localTimelineView);
            AddChild(audioTimelineView);
            AddChild(eventsTimelineView);
            _prefabTimeline = prefabTimelineView;
            AddChild(prefabTimelineView);

            AddChild(inspectorView);
            AddChild(inspectorKeyView);
            AddChild(inspectorEffectView);
            AddChild(inspectorAudioView);
            AddChild(inspectorPrefabModeView);
            AddChild(inspectorBeatView);
            // The strip is a timeline like the five above; the window is a modal like the ones
            // below. Both are AddChild-ed here, and nothing else may - an unmanaged view adopted
            // twice runs InitializeImpl twice and registers every callback twice with it.
            AddChild(beatTimelineView);
            AddChild(beatWindowView);

            AddChild(searchPickerView);
            AddChild(themeRefSelectorView);
            AddChild(curveEditorView);
            AddChild(gradientEditorView);
            AddChild(stringLocalizedEditorView);
            AddChild(generatorsView);
            AddChild(videoExportView);
            AddChild(clipboardView);
            AddChild(_searchPaletteView);

            // Opened by a HOLD on either fold button (the frame hierarchy's and the two object
            // timelines'), never by this view - the AddChild is the only thing it needs from
            // here, and it went missing for the whole life of the window: registered in
            // EditorScope, adopted by nobody, so InitializeImpl never ran. What that looks like
            // is the window opening EMPTY (its toggles are built in InitializeImpl) with a close
            // button and a backdrop that do nothing, Escape being the only way out.
            AddChild(expansionMaskView);

            // NEITHER `ContextMenuView` NOR `DangerousActionView` IS ADOPTED HERE, AND ADOPTING ONE
            // BREAKS IT PERMANENTLY. Both are app-wide now (RootScope, panel overlay-host) and both
            // run their own InitializeImpl through IInitializable; a ViewParent that also adopts one
            // DISPOSES it on the way out, since ViewParent.DisposeImpl calls ClearChildren. VContainer
            // dispatches Initialize once per session, so the next editor session re-ran InitializeImpl
            // against CompositeDisposables that were already disposed - and adding to a disposed
            // composite disposes the subscription immediately. The menu then opened with a dead
            // backdrop AND dead item clicks: it could not be closed by any press at all.
            //
            // This one is not: opened from views that are not ViewParents themselves (the level
            // generator screen, the export tab, the resource tabs, the generators window), it belongs
            // to the editor screen and would never run InitializeImpl otherwise - it would open with
            // every one of its buttons inert, close included.
            AddChild(_interopReportView);

            // Not held as a field - this view never opens it. `UnsavedChangesGuard` does, on behalf
            // of seven operations spread across all three screens; the AddChild is only what runs
            // its Initialize. It is adopted here rather than by `EditorSettingsView`, which used to
            // own it, because its element moved up to `EditorRoot.uxml` to be reachable at all.
            AddChild(unsavedChangesView);

            _disposables = new CompositeDisposable(32);
        }

        // One of EditorRoot.uxml's three base screens, and the modals beside them are only above them
        // while this holds - see ViewStackOrder.
        protected override ViewStackOrder StackOrderOnShow => ViewStackOrder.Back;

        protected override void InitializeImpl()
        {
            base.InitializeImpl();

            _settingsLevel.SubscribeCallback<ClickEvent>(OnSettingsLevelClicked).AddTo(_disposables);
            _settingsEditor.SubscribeCallback<ClickEvent>(OnSettingsEditorClicked).AddTo(_disposables);
            _settings.SubscribeCallback<ClickEvent>(OnSettingsClicked).AddTo(_disposables);

            _undo.SubscribeCallback<ClickEvent>(OnUndoClicked).AddTo(_disposables);
            _redo.SubscribeCallback<ClickEvent>(OnRedoClicked).AddTo(_disposables);
            _save.SubscribeCallback<ClickEvent>(OnSaveClicked).AddTo(_disposables);

            // PUSHED, AND ALSO READ BACK ON BUILD. The service is app-lived and this view is not, so
            // a screen rebuilt while the level is dirty would otherwise come up saying it is clean
            // until the next edit - the same reason LoadingScreenView reads its state back.
            _dirty.Changed.Subscribe(ApplyDirty).AddTo(_disposables);
            ApplyDirty(_dirty.IsDirty);

            _saveBusy.Register().AddTo(_disposables);
            _copy.SubscribeCallback<ClickEvent>(OnCopyClicked).AddTo(_disposables);
            _paste.SubscribeCallback<ClickEvent>(OnPasteClicked).AddTo(_disposables);
            _duplicate.SubscribeCallback<ClickEvent>(OnDuplicateClicked).AddTo(_disposables);
            _clipboardOpen.SubscribeCallback<ClickEvent>(OnClipboardOpenClicked).AddTo(_disposables);
            _camera.SubscribeCallback<ClickEvent>(OnCameraClicked).AddTo(_disposables);
            _ping.SubscribeCallback<ClickEvent>(OnPingClicked).AddTo(_disposables);
            _searchContent.SubscribeCallback<ClickEvent>(OnSearchContentClicked).AddTo(_disposables);
            _searchCommands.SubscribeCallback<ClickEvent>(OnSearchCommandsClicked).AddTo(_disposables);

            _addObject.SubscribeCallback<ClickEvent>(OnAddObject).AddTo(_disposables);
            _openGenerators.SubscribeCallback<ClickEvent>(OnOpenGenerators).AddTo(_disposables);
            _openBeat.SubscribeCallback<ClickEvent>(OnOpenBeat).AddTo(_disposables);
            _consoleOpen.SubscribeCallback<ClickEvent>(OnConsoleOpenClicked).AddTo(_disposables);

            RegisterCommands();

            // Which of this screen's buttons print a shortcut after their tooltip. Filled here for
            // the reason RegisterCommands is filled here - the table names controls this view owns -
            // and cleared on the way out, so a tooltip on the menu never prints an editor binding.
            _tooltipShortcuts.Register(EditorTooltipShortcuts.Map);

            // THE MENU SETS THE RULERS' FORMAT, NOT THIS LABEL'S - the transport readout is always
            // timecode plus frames (see FrameLabelField.Apply) and nothing changes that. It hangs
            // here because this is where an author is already looking at time, and the same list is
            // in Editor Settings; the shortcut is the point rather than the element it is on.
            //
            // THE LEFT BUTTON IS ALREADY SPOKEN FOR on this label - a tap opens the numeric input
            // window and a drag scrubs the playhead (PointerScrubService) - so it takes the
            // secondary press, which is also what a long press resolves to on a phone.
            _timeLabel.SubscribeCallback<PointerDownEvent>(OnTimeLabelPointerDown).AddTo(_disposables);

            _prefabModeStatus.SubscribeCallback<ClickEvent>(OnPrefabModeStatusClicked).AddTo(_disposables);
            _prefabModeService.ModeChanged.Subscribe(_ => RefreshPrefabModeStatus()).AddTo(_disposables);
            RefreshPrefabModeStatus();

            // The viewport reports WHERE a menu was asked for; what it offers is decided here, since
            // this view already owns every create operation and the "single selection becomes the
            // parent" rule those need.
            _editorInputCameraView.ContextMenuRequested.Subscribe(OpenViewportContextMenu).AddTo(_disposables);

            // The two rules that need to see selection state live HERE rather than inside
            // MultiSelectModeService: that service deliberately depends on nothing that can reach a
            // selection service, or the VContainer graph would close a cycle through
            // EditorInputCameraService -> SelectionService (see its own header comment). This view
            // already holds all three selections and the mode, so it is the natural place.
            _multiSelectStatus.SubscribeCallback<ClickEvent>(OnMultiSelectStatusClicked).AddTo(_disposables);
            _multiSelectMode.ModeChanged.Subscribe(_ => RefreshMultiSelectStatus()).AddTo(_disposables);
            _selection.OnChanged.Subscribe(_ => OnAnySelectionChanged()).AddTo(_disposables);
            _keySelection.OnChanged.Subscribe(_ => OnAnySelectionChanged()).AddTo(_disposables);
            _audioSelection.OnChanged.Subscribe(_ => OnAnySelectionChanged()).AddTo(_disposables);
            RefreshMultiSelectStatus();

            // ENTERING OR LEAVING PREFAB MODE NO LONGER EXITS THE MODE, and re-adding that line
            // would break the feature rather than tidy it: the mode used to be pointless inside a
            // template, since nothing there could be multi-selected. The other rule above covers the
            // transition on its own - PrefabModeService clears the selection on every push and pop,
            // and OnAnySelectionChanged leaves the mode once nothing is selected.

            // The 8 gizmos-* mode buttons are a radio group (exactly one active at a time,
            // "gizmos-selection" = GizmosMode.None) - not a fit for ButtonMaskGroupWrapper (that's
            // N-independent-toggles, not a radio). gizmos-magnet is a separate, independent toggle.
            // "gizmos-hidden" is the last of the radio group and the only one that draws nothing
            // at all - see GizmosMode.Hidden for what it is for.
            _gizmosSelection.SubscribeCallback<ClickEvent>(_ => _gizmosMode.SetMode(GizmosMode.None))
                .AddTo(_disposables);
            _gizmosPosition.SubscribeCallback<ClickEvent>(_ => _gizmosMode.SetMode(GizmosMode.Position))
                .AddTo(_disposables);
            _gizmosRotation.SubscribeCallback<ClickEvent>(_ => _gizmosMode.SetMode(GizmosMode.Rotation))
                .AddTo(_disposables);
            _gizmosScale.SubscribeCallback<ClickEvent>(_ => _gizmosMode.SetMode(GizmosMode.Scale)).AddTo(_disposables);
            _gizmosSize.SubscribeCallback<ClickEvent>(_ => _gizmosMode.SetMode(GizmosMode.Size)).AddTo(_disposables);
            _gizmosAnchors.SubscribeCallback<ClickEvent>(_ => _gizmosMode.SetMode(GizmosMode.Anchors))
                .AddTo(_disposables);
            _gizmosPivot.SubscribeCallback<ClickEvent>(_ => _gizmosMode.SetMode(GizmosMode.Pivot)).AddTo(_disposables);
            _gizmosHidden.SubscribeCallback<ClickEvent>(_ => _gizmosMode.SetMode(GizmosMode.Hidden))
                .AddTo(_disposables);
            _gizmosMode.OnModeChanged.Subscribe(RefreshGizmosMode).AddTo(_disposables);
            RefreshGizmosMode(_gizmosMode.ActiveMode);

            _gizmosMagnet.SetCheckedPseudoState(_gizmosMode.SnapEnabled);
            _gizmosMagnet.SubscribeCallback<ClickEvent>(_ => _gizmosMode.ToggleSnap()).AddTo(_disposables);
            _gizmosMode.OnSnapChanged.Subscribe(_gizmosMagnet.SetCheckedPseudoState).AddTo(_disposables);

            // Its own toggle rather than an eighth gizmo mode: the grid is drawn whichever handle is
            // active, and the magnet beside it is what decides whether a drag catches on it.
            _viewportGrid.SetCheckedPseudoState(_gridMode.Enabled);
            _viewportGrid.SubscribeCallback<ClickEvent>(_ => _gridMode.Toggle()).AddTo(_disposables);
            _gridMode.OnChanged.Subscribe(_viewportGrid.SetCheckedPseudoState).AddTo(_disposables);

            // The global collider view. It can switch itself back off (see ColliderOverlayService's
            // cap), which is exactly why the button's state is pushed from OnChanged rather than
            // toggled locally - otherwise it would go on showing itself as checked with nothing drawn.
            _viewportColliders.SetCheckedPseudoState(_colliderViewMode.Enabled);
            _viewportColliders.SubscribeCallback<ClickEvent>(_ => _colliderViewMode.Toggle()).AddTo(_disposables);
            _colliderViewMode.OnChanged.Subscribe(_viewportColliders.SetCheckedPseudoState).AddTo(_disposables);

            _frameLabelField.Initialize();
            _disposables.Add(_frameLabelField);
            _frameLabelField.FrameEdited.Subscribe(SetFrame).AddTo(_disposables);

            _speedLabelField.Initialize();
            _disposables.Add(_speedLabelField);
            _speedLabelField.SpeedEdited.Subscribe(SetSpeed).AddTo(_disposables);

            _playButton.Register().AddTo(_disposables);
            _playButton.Value.Subscribe(SetPlay).AddTo(_disposables);
            _muteButton.Register().AddTo(_disposables);
            _muteButton.Value.Value = _audioMute.Muted;
            _muteButton.Value.Subscribe(_audioMute.SetMuted).AddTo(_disposables);
            _playerActive.SetCheckedPseudoState(_editorAvatar.ActiveDefault);
            _playerActive.SubscribeCallback<ClickEvent>(OnPlayerActiveClicked).AddTo(_disposables);
            _editorAvatar.TouchOwnershipChanged.Subscribe(RefreshPlayerInputIndicator).AddTo(_disposables);

            // Seeded from the live answer rather than from false: VContainer does not order this view
            // against EditorAvatarService, so the avatar may already exist by the time this runs and
            // its one notification is already spent.
            RefreshPlayerInputIndicator(_editorAvatar.OwnsTouch);

            _postProcessingActive.SetCheckedPseudoState(_editorPostProcessing.Active);
            _postProcessingActive.SubscribeCallback<ClickEvent>(OnPostProcessingActiveClicked).AddTo(_disposables);
            _minimizePanels.SubscribeCallback<ClickEvent>(OnMinimizePanelsClicked).AddTo(_disposables);
            _viewportToolsToggle.SubscribeCallback<ClickEvent>(OnViewportToolsToggleClicked)
                .AddTo(_disposables);
            ApplyViewportToolsHidden();
            _timelineProgress.SubscribeCallbackValue(SetTimelineProgress).AddTo(_disposables);
            _timelineProgress.RegisterCallback<GeometryChangedEvent>(OnScrubberGeometryChanged);

            _operationBuffer.BufferUpdated.Subscribe(_ => UpdateUndoRedo()).AddTo(_disposables);
            _readOnly.Changed.Subscribe(ApplyReadOnly).AddTo(_disposables);
            ApplyReadOnly(_readOnly.IsReadOnly);
            UpdateUndoRedo();

            _keybindings.On(ShortcutId.EditorPlayPause).Subscribe(_ => OnSpacePerformed()).AddTo(_disposables);
            _keybindings.On(ShortcutId.EditorSearchContent).Subscribe(_ => OnSearchContentPerformed())
                .AddTo(_disposables);
            _keybindings.On(ShortcutId.EditorSearchCommands).Subscribe(_ => OnSearchCommandsPerformed())
                .AddTo(_disposables);
            _keybindings.On(ShortcutId.EditorBeatWindow).Subscribe(_ => OnBeatWindowPerformed())
                .AddTo(_disposables);

            // The four arrows. Guarded like every other polled shortcut on this screen: Ctrl+Left in
            // a focused field is the caret moving a word, not a panel folding shut behind it.
            _keybindings.On(ShortcutId.EditorToggleLeftPanel)
                .Subscribe(_ => Run(EditorShortcut.TogglePanel, _panels.ToggleLeftPanel))
                .AddTo(_disposables);
            _keybindings.On(ShortcutId.EditorToggleRightPanel)
                .Subscribe(_ => Run(EditorShortcut.TogglePanel, _panels.ToggleRightPanel))
                .AddTo(_disposables);
            _keybindings.On(ShortcutId.EditorToggleBottomPanel)
                .Subscribe(_ => Run(EditorShortcut.TogglePanel, _panels.ToggleBottomPanel))
                .AddTo(_disposables);
            _keybindings.On(ShortcutId.EditorToggleViewportTools)
                .Subscribe(_ => Run(EditorShortcut.ToggleViewportTools, ToggleViewportTools))
                .AddTo(_disposables);

            // Undo, Redo and Save had no binding at all until the shortcut catalog existed - the
            // command palette advertised Ctrl+Z and Ctrl+Y against nothing, and Save was reachable
            // only from the toolbar.
            _keybindings.On(ShortcutId.EditorUndo)
                .Subscribe(_ => Run(EditorShortcut.Undo, () => OnUndoClicked(null))).AddTo(_disposables);
            _keybindings.On(ShortcutId.EditorRedo)
                .Subscribe(_ => Run(EditorShortcut.Redo, () => OnRedoClicked(null))).AddTo(_disposables);
            _keybindings.On(ShortcutId.EditorSave)
                .Subscribe(_ => Run(EditorShortcut.Save, () => OnSaveClicked(null))).AddTo(_disposables);
            // Through the command rather than straight to the service, so the shortcut, the palette
            // and the three menus cannot disagree about when it is available.
            _keybindings.On(ShortcutId.EditorPackPrefab)
                .Subscribe(_ => Run(EditorShortcut.PackPrefab,
                    () => _commands.Execute(EditorCommandIds.PackPrefab))).AddTo(_disposables);
            // Same route, same reason: the shortcut, the palette and the hierarchy row must agree
            // about when a fold is available at all.
            _keybindings.On(ShortcutId.EditorFold)
                .Subscribe(_ => Run(EditorShortcut.Fold,
                    () => _commands.Execute(EditorCommandIds.FoldSelection))).AddTo(_disposables);
            // The frame label reads as time, so its text depends on the level's framerate as well as
            // on the frame number - a new level can change the former while the latter stays 0.
            _playerService.LevelInitialized.Subscribe(_ => InvalidateShownPlayback()).AddTo(_disposables);
            return;

            void SetTimelineProgress(ChangeEvent<float> progress)
            {
                if (!_playData.levelInitialized) return;
                _playData.timeLevel = progress.newValue * _playerService.SecondsDuration;
            }

            void SetFrame(int frame)
            {
                if (!_playData.levelInitialized) return;
                _playData.timeLevel = FrameUtils.ToTime(frame, _playerService.Framerate);
            }

            void SetPlay(bool value) => _playData.playLevel = value;
            void SetSpeed(float speed) => _playData.speedModifier = speed;
        }

        protected override void DisposeImpl()
        {
            base.DisposeImpl();
            _tooltipShortcuts.Clear();
            _disposables.Dispose();
        }

        private void InvalidateShownPlayback()
        {
            _lastShownFrame = FrameRules.NoFrame;
            _lastShownTime = float.NaN;
            _lastShownSpeed = float.NaN;
            _lastShownProgress = float.NaN;
        }

        public void Tick()
        {
            // Outside the ValidLevel guard on purpose: the modifier can be released with no level
            // loaded, and the status must not be left reading "Multi select" after that.
            RefreshMultiSelectStatus();
            // Polled for the same reason, plus one of its own: what Copy/Paste can do changes with
            // the active bottom tab, which nothing pushes an event for.
            RefreshClipboardStatus();
            // Same shape again, and its own reason too: Ping is available with a level open and
            // something selected, and a level LOAD changes the first half behind this view's back.
            RefreshPingStatus();

            if (!_gameData.ValidLevel) return;
            _playButton.Value.Value = _playData.playLevel;
            // All three mirror PlayData into the HUD and none of them may report it as an edit: the
            // frame field in particular used to write the clock back as ToTime(frame), snapping it
            // onto the frame grid every level frame and losing ~11% of real time (see
            // FrameLabelField.FrameEdited).
            var progress = _playerService.GetLevelProgress();
            if (progress != _lastShownProgress)
            {
                _lastShownProgress = progress;
                _timelineProgress.SetValueWithoutNotify(progress);
            }

            // Gated on the CLOCK as well as on the frame: the readout spells milliseconds now, so
            // it has something new to say on every tick of playback and not only when the frame
            // rolls over. The frame is still what the field addresses.
            if (_playData.frameLevel != _lastShownFrame || _playData.timeLevel != _lastShownTime)
            {
                _lastShownFrame = _playData.frameLevel;
                _lastShownTime = _playData.timeLevel;
                _frameLabelField.SetFrameWithoutNotify(_playData.frameLevel, _playData.timeLevel);
            }

            if (_playData.speedModifier != _lastShownSpeed)
            {
                _lastShownSpeed = _playData.speedModifier;
                _speedLabelField.SetSpeedWithoutNotify(_playData.speedModifier);
            }
        }

        // Toggles the same reactive Value the play button itself drives (see _playButton.Value
        // .Subscribe(SetPlay) above) rather than writing _playData.playLevel directly, so the
        // button's own visual state updates immediately instead of waiting for the next Tick().
        private void OnSpacePerformed()
        {
            if (!_gameData.ValidLevel) return;
            // Play/pause is polled against the keyboard, not routed through UI Toolkit focus -
            // without this guard, typing a space while renaming an object also toggles play.
            //
            // The old handler additionally refused anything that was not a Keyboard device, because
            // the Space InputAction was also bound to an XR button while a pad's face button is a
            // dash (GamepadDriver.DashButtons) and must not also stop playback. Polling
            // Keyboard.current satisfies that by construction - no other device can reach here.
            if (!EditorInputRoles.ResolveShortcut(EditorShortcut.PlayPause,
                    UIFocusUtils.IsEditingText(Root))) return;

            _playButton.Value.Value = !_playButton.Value.Value;
        }

        /// <summary> Runs a shortcut's action if focus allows it - the guard every polled shortcut
        /// on this screen carries. </summary>
        private void Run(EditorShortcut shortcut, Action action)
        {
            if (!EditorInputRoles.ResolveShortcut(shortcut, UIFocusUtils.IsEditingText(Root))) return;
            action();
        }

        private void OnSettingsLevelClicked(ClickEvent evt)
        {
            Manager.Show<LevelSettingsView>();
        }

        private void OnSettingsEditorClicked(ClickEvent evt)
        {
            Manager.Show<EditorSettingsView>();
        }

        private void OnSettingsClicked(ClickEvent evt)
        {
            Manager.Show<SettingsView>();
        }

        // The console line is TWO lookups, not one: "Undo {0}" is the sentence and the operation's
        // own name fills the hole. Formatting "Undo " + a key here would leave half the line in
        // English on every other language, and formatting it as one key per operation would need 216
        // sentences to say two things.
        // THE DETAIL IS READ OFF THE NODE, AND BEFORE THE STEP RATHER THAN AFTER. Graph.Current is
        // the node about to be reverted on an undo and the one about to be re-applied is its
        // preferred child on a redo, so the two read from opposite ends of the same step - and
        // neither may ask the operation again, since Describe's numbers are the ones it applied
        // and the state behind them is exactly what the step is changing (see LevelEditor).
        private void OnUndoClicked(ClickEvent evt)
        {
            var details = _operationBuffer.Graph.Current?.Details;
            var operation = _editor.UndoWithSelection(_gameData, _selection, _keySelection);
            _logger.Info(_loc.Get("editor_history_undo", OperationName(operation)) + Detail(details));
        }

        private void OnRedoClicked(ClickEvent evt)
        {
            var details = _operationBuffer.Graph.Current?.PreferredChild?.Details;
            var operation = _editor.RedoWithSelection(_gameData, _selection, _keySelection);
            _logger.Info(_loc.Get("editor_history_redo", OperationName(operation)) + Detail(details));
        }

        /// <summary> The numbers behind the step, appended to the sentence naming it - empty when
        /// the operation had nothing to add beyond its name. </summary>
        private static string Detail(string details)
            => string.IsNullOrEmpty(details) ? string.Empty : OperationDetails.Separator + details;

        /// <summary> An operation's own name, or its key when the table has no entry - which is a
        /// legible thing to see in a console and tells whoever reads it exactly what to add. </summary>
        private string OperationName(LevelEditorOperation operation)
        {
            var key = operation?.OperationNameKey;
            return string.IsNullOrEmpty(key) ? string.Empty : _loc.GetOr(key, key);
        }

        private async void OnSaveClicked(ClickEvent evt)
        {
            await _editorService.Save();
        }

        /// <summary> Marks the save button while the level carries edits the file does not. </summary>
        private void ApplyDirty(bool dirty) => _save.EnableInClassList(SaveDirtyClass, dirty);

        private void OnCopyClicked(ClickEvent evt) => _clipboard.Copy();
        private void OnPasteClicked(ClickEvent evt) => _clipboard.Paste();
        private void OnDuplicateClicked(ClickEvent evt) => _clipboard.Duplicate();
        private void OnClipboardOpenClicked(ClickEvent evt) => _clipboardView.Open();
        private void OnConsoleOpenClicked(ClickEvent evt) => _logView.Open();

        // Same shape as RefreshMultiSelectStatus, and for the same reason: this is polled as well as
        // pushed (the answer changes with the active TAB, not only with the selection), and a
        // per-frame write into UI Toolkit is layout plus text shaping even when nothing moved.
        private void RefreshClipboardStatus()
        {
            var editable = !_readOnly.IsReadOnly;
            var canCopy = _clipboard.CanCopy && editable;
            var canPaste = _clipboard.CanPaste && editable;
            // Nullable so the very first pass always writes - a plain bool starts at false, which is
            // also the correct answer on an empty selection, and the buttons would keep whatever
            // enabled state the UXML happened to give them.
            if (_shownCanCopy == canCopy && _shownCanPaste == canPaste) return;

            _shownCanCopy = canCopy;
            _shownCanPaste = canPaste;

            // Duplicate is Copy+Paste in one step against a fresh snapshot, so it is available under
            // exactly Copy's condition - never Paste's, which asks about the buffer instead.
            _copy.SetEnabled(canCopy);
            _duplicate.SetEnabled(canCopy);
            _paste.SetEnabled(canPaste);
        }

        private void RefreshPingStatus()
        {
            var canPing = _pingSelection.CanPing;
            if (_shownCanPing == canPing) return;

            _shownCanPing = canPing;
            _ping.SetEnabled(canPing);
        }

        private void OnCameraClicked(ClickEvent evt)
        {
            var cameraTransform = _player.LevelFrameState.FrameInstances.CameraTransform;
            _editorInputCameraView.FocusCamera(cameraTransform);
        }

        // The object counterpart of the button beside it: that one frames the LEVEL camera, this one
        // frames whatever is selected - and it is the service, not this view, that decides which of a
        // multi-selection is next and tells the timeline and the hierarchy to show it too.
        private void OnPingClicked(ClickEvent evt) => _pingSelection.Ping();

        // The toolbar's own way in, and the only one a finger has - the two shortcuts reach the same
        // two calls, and a phone has neither Ctrl nor Shift. Which mode opens is the BUTTON, not
        // something typed afterwards: see SearchPaletteView on why that choice is made before the
        // palette rather than inside it.
        private void OnSearchContentClicked(ClickEvent evt)
            => _searchPaletteView.Open(SearchPaletteMode.Content);

        private void OnSearchCommandsClicked(ClickEvent evt)
            => _searchPaletteView.Open(SearchPaletteMode.Commands);

        // Both are polled, so they fire while the author is typing into a field - the same guard
        // Space and Delete carry, for the same reason. Ctrl+F inside a name field is the author
        // looking for a character in what they are typing, not asking for the palette.
        private void OnSearchContentPerformed()
        {
            if (!EditorInputRoles.ResolveShortcut(EditorShortcut.SearchContent,
                    UIFocusUtils.IsEditingText(Root))) return;

            _searchPaletteView.Open(SearchPaletteMode.Content);
        }

        private void OnSearchCommandsPerformed()
        {
            if (!EditorInputRoles.ResolveShortcut(EditorShortcut.SearchCommands,
                    UIFocusUtils.IsEditingText(Root))) return;

            _searchPaletteView.Open(SearchPaletteMode.Commands);
        }

        private void OnBeatWindowPerformed()
        {
            if (!EditorInputRoles.ResolveShortcut(EditorShortcut.BeatWindow,
                    UIFocusUtils.IsEditingText(Root))) return;

            _beatWindowView.Open();
        }

        // Every argument-free action this screen offers, described once. The toolbar keeps its own
        // wiring - a button is a button - but the palette and the context menus read from here, so an
        // action's NAME, its availability and the key that runs it are stated in one place instead of
        // three. Anything needing an argument stays out (see EditorCommand): "Create Rect Here" is the
        // context menu's own closure over the point it was opened on, "Add Rect" is the command.
        private void RegisterCommands()
        {
            _commands.Register(EditorCommandIds.TogglePlay, "Play / Pause",
                () => _playButton.Value.Value = !_playButton.Value.Value,
                EditorCommandIds.Category.Playback, ShortcutId.EditorPlayPause, () => _gameData.ValidLevel);

            _commands.Register(EditorCommandIds.Undo, "Undo", () => OnUndoClicked(null),
                EditorCommandIds.Category.Edit, ShortcutId.EditorUndo, () => _operationBuffer.CanUndo);
            _commands.Register(EditorCommandIds.Redo, "Redo", () => OnRedoClicked(null),
                EditorCommandIds.Category.Edit, ShortcutId.EditorRedo, () => _operationBuffer.CanRedo);
            _commands.Register(EditorCommandIds.Save, "Save Level", () => OnSaveClicked(null),
                EditorCommandIds.Category.Level, ShortcutId.EditorSave, () => _gameData.ValidLevel);

            _commands.Register(EditorCommandIds.Copy, "Copy", () => _clipboard.Copy(),
                EditorCommandIds.Category.Edit, ShortcutId.EditorCopy);
            _commands.Register(EditorCommandIds.Paste, "Paste", () => _clipboard.Paste(),
                EditorCommandIds.Category.Edit, ShortcutId.EditorPaste);
            _commands.Register(EditorCommandIds.Duplicate, "Duplicate", () => _clipboard.Duplicate(),
                EditorCommandIds.Category.Edit, ShortcutId.EditorDuplicate);
            _commands.Register(EditorCommandIds.OpenClipboard, "Open Clipboard",
                () => _clipboardView.Open(), EditorCommandIds.Category.Edit);

            _commands.Register(EditorCommandIds.DeleteSelection, "Delete Selection",
                () => _deleteSelection.DeleteSelected(), EditorCommandIds.Category.Selection, ShortcutId.EditorDelete);
            _commands.Register(EditorCommandIds.Ping, "Ping Selection",
                () => _pingSelection.Ping(), EditorCommandIds.Category.Selection,
                canExecute: () => _pingSelection.CanPing);
            // Selection rather than View: it acts on what is selected, like Delete and Ping beside
            // it, and unlike the timeline's own Collapse All button - which is a View action with
            // no selection in it at all and is deliberately NOT a command (it belongs to one tab,
            // and a command has nowhere to put which one).
            _commands.Register(EditorCommandIds.FoldSelection, "Fold Selection in Timeline",
                () => _timelineFold.Fold(), EditorCommandIds.Category.Selection,
                ShortcutId.EditorFold, () => _timelineFold.CanFold);

            // The one dynamic label in the set, and the reason EditorCommand takes a Func: this
            // control must read the same on every surface (SelectionSummaryService owns that text).
            //
            // It carries the deselect shortcut because it already IS the deselect action - the
            // viewport's multi-select-status button runs this very Execute. A second command would
            // have been a second name for one behaviour, which is the duplication this whole type
            // exists to stop.
            _commands.Register(new EditorCommand(EditorCommandIds.SelectionSummary, null,
                _selectionSummary.Activate, EditorCommandIds.Category.Selection,
                ShortcutId.EditorDeselect, () => _selectionSummary.HasSelection,
                () => _selectionSummary.Label));

            _commands.Register(EditorCommandIds.AddRect, "Add Rect", () => OnAddRect(null),
                EditorCommandIds.Category.Create);
            _commands.Register(EditorCommandIds.AddShape, "Add Shape", () => OnAddShape(null),
                EditorCommandIds.Category.Create);
            _commands.Register(EditorCommandIds.AddEffect, "Add Effect", () => OnAddEffect(null),
                EditorCommandIds.Category.Create);
            _commands.Register(EditorCommandIds.AddText, "Add Text", () => OnAddText(null),
                EditorCommandIds.Category.Create);
            _commands.Register(EditorCommandIds.AddPrefab, "Add Prefab", () => OnAddPrefab(null),
                EditorCommandIds.Category.Create);
            _commands.Register(EditorCommandIds.PlacePrefab, "Place Prefab…", () => PlacePrefab(null),
                EditorCommandIds.Category.Create);
            // Edit rather than Create: it adds nothing, it takes a link away. The availability
            // predicate is what keeps it out of the palette on a selection holding no placement -
            // PrefabFlattenService is the only thing that answers that, here and in the two menus.
            _commands.Register(EditorCommandIds.FlattenPrefab, "Flatten Prefab",
                () => _prefabFlatten.RequestFlattenSelection(), EditorCommandIds.Category.Edit,
                canExecute: () => _prefabFlatten.HasFlattenableSelection);
            // Edit for Flatten's reason and as its pair: it creates a resource, but what the author
            // is doing is turning objects they already have into one placement, not adding a new
            // object to the level. PrefabPackService answers what may be packed, here and in the
            // three menus.
            _commands.Register(EditorCommandIds.PackPrefab, "Create Prefab From Selection",
                () => _prefabPack.PackSelection(), EditorCommandIds.Category.Edit,
                ShortcutId.EditorPackPrefab, () => _prefabPack.HasPackableSelection);
            // Pack's exact complement: it is offered on the objects Pack refuses, the ones that
            // already belong to a template. Category.Edit like both of its neighbours - what the
            // author is doing is editing content, in a different scope.
            _commands.Register(EditorCommandIds.OpenPrefab, "Open in Prefab",
                OpenSelectedPrefab, EditorCommandIds.Category.Edit,
                canExecute: () => _prefabModeService.TryResolveSelectedOpenTarget(out _, out var target)
                                  && _prefabModeService.CanEnter(target));
            // Leaves EVERY open session rather than popping one, which is what the viewport's
            // prefab-mode-status button has always done and what a keyboard shortcut wants: the
            // other exit, one level at a time, is the Prefab tab's own "Save & Close" and belongs
            // where the breadcrumb showing which level it pops to is.
            _commands.Register(EditorCommandIds.ExitPrefab, "Exit Prefab Mode",
                () => _prefabModeService.ExitAllPrefabModes(), EditorCommandIds.Category.Edit,
                ShortcutId.EditorPrefabExit, () => _prefabModeService.IsActive);
            _commands.Register(EditorCommandIds.AddAudio, "Add Audio Track", () => OnAddAudio(null),
                EditorCommandIds.Category.Create);

            _commands.Register(EditorCommandIds.OpenGenerators, "Open Generators",
                () => _generatorsView.Open(), EditorCommandIds.Category.Level);
            _commands.Register(EditorCommandIds.ExportVideo, "Export Video",
                () => _videoExportView.Open(), EditorCommandIds.Category.Level,
                canExecute: () => _videoExportView.CanOpen);
            _commands.Register(EditorCommandIds.OpenBeatWindow, "Open Beat Grid",
                () => _beatWindowView.Open(), EditorCommandIds.Category.Level,
                ShortcutId.EditorBeatWindow, () => _gameData.ValidLevel);
            _commands.Register(EditorCommandIds.OpenConsole, "Open Console",
                () => _logView.Open(), EditorCommandIds.Category.View);
            _commands.Register(EditorCommandIds.OpenLevelSettings, "Open Level Settings",
                () => Manager.Show<LevelSettingsView>(), EditorCommandIds.Category.Level);
            _commands.Register(EditorCommandIds.OpenEditorSettings, "Open Editor Settings",
                () => Manager.Show<EditorSettingsView>(), EditorCommandIds.Category.View);
            _commands.Register(EditorCommandIds.OpenSettings, "Open Settings",
                () => Manager.Show<SettingsView>(), EditorCommandIds.Category.View);
            _commands.Register(EditorCommandIds.OpenSearchContent, "Search Content",
                () => _searchPaletteView.Open(SearchPaletteMode.Content),
                EditorCommandIds.Category.View, ShortcutId.EditorSearchContent);
            _commands.Register(EditorCommandIds.OpenSearchCommands, "Run Command",
                () => _searchPaletteView.Open(SearchPaletteMode.Commands),
                EditorCommandIds.Category.View, ShortcutId.EditorSearchCommands);

            _commands.Register(EditorCommandIds.ToggleMinimizePanels, "Toggle Panels",
                () => _panels.ToggleMinimizeAllPanels(), EditorCommandIds.Category.View);
            _commands.Register(EditorCommandIds.ToggleViewportTools, "Toggle Viewport Tools",
                ToggleViewportTools, EditorCommandIds.Category.View,
                ShortcutId.EditorToggleViewportTools);
            _commands.Register(EditorCommandIds.ToggleLeftPanel, "Toggle Left Panel",
                () => _panels.ToggleLeftPanel(), EditorCommandIds.Category.View,
                ShortcutId.EditorToggleLeftPanel);
            _commands.Register(EditorCommandIds.ToggleRightPanel, "Toggle Right Panel",
                () => _panels.ToggleRightPanel(), EditorCommandIds.Category.View,
                ShortcutId.EditorToggleRightPanel);
            _commands.Register(EditorCommandIds.ToggleBottomPanel, "Toggle Bottom Panel",
                () => _panels.ToggleBottomPanel(), EditorCommandIds.Category.View,
                ShortcutId.EditorToggleBottomPanel);
            // Toggles the same reactive Value the button drives, exactly like TogglePlay above, so
            // the toolbar's icon updates immediately instead of on the next Tick.
            _commands.Register(EditorCommandIds.ToggleMute, "Toggle Editor Mute",
                () => _muteButton.Value.Value = !_muteButton.Value.Value,
                EditorCommandIds.Category.View);
            _commands.Register(EditorCommandIds.TogglePostProcessing, "Toggle Post Processing",
                () => OnPostProcessingActiveClicked(null), EditorCommandIds.Category.View);
            _commands.Register(EditorCommandIds.TogglePlayerActive, "Toggle Preview Player",
                () => OnPlayerActiveClicked(null), EditorCommandIds.Category.View);
            _commands.Register(EditorCommandIds.ToggleCamera, "Focus Camera",
                () => OnCameraClicked(null), EditorCommandIds.Category.View);

            RegisterGizmoCommand(EditorCommandIds.GizmoSelection, "Gizmo: Selection", GizmosMode.None,
                ShortcutId.GizmoNone);
            RegisterGizmoCommand(EditorCommandIds.GizmoPosition, "Gizmo: Position", GizmosMode.Position,
                ShortcutId.GizmoPosition);
            RegisterGizmoCommand(EditorCommandIds.GizmoRotation, "Gizmo: Rotation", GizmosMode.Rotation,
                ShortcutId.GizmoRotation);
            RegisterGizmoCommand(EditorCommandIds.GizmoScale, "Gizmo: Scale", GizmosMode.Scale, ShortcutId.GizmoScale);
            RegisterGizmoCommand(EditorCommandIds.GizmoSize, "Gizmo: Size", GizmosMode.Size, ShortcutId.GizmoSize);
            RegisterGizmoCommand(EditorCommandIds.GizmoAnchors, "Gizmo: Anchors", GizmosMode.Anchors,
                ShortcutId.GizmoAnchors);
            RegisterGizmoCommand(EditorCommandIds.GizmoPivot, "Gizmo: Pivot", GizmosMode.Pivot, ShortcutId.GizmoPivot);
            RegisterGizmoCommand(EditorCommandIds.GizmoHidden, "Gizmo: Hidden", GizmosMode.Hidden,
                ShortcutId.GizmoHidden);

            _commands.Register(EditorCommandIds.GizmoMagnet, "Gizmo: Toggle Snapping",
                () => _gizmosMode.ToggleSnap(), EditorCommandIds.Category.Gizmos);
            _commands.Register(EditorCommandIds.ViewportGrid, "Toggle Viewport Grid",
                () => _gridMode.Toggle(), EditorCommandIds.Category.View);
            _commands.Register(EditorCommandIds.ViewportColliders, "Toggle Collider View",
                () => _colliderViewMode.Toggle(), EditorCommandIds.Category.View);
        }

        private void RegisterGizmoCommand(string id, string label, GizmosMode mode, string shortcutId)
            => _commands.Register(id, label, () => _gizmosMode.SetMode(mode),
                EditorCommandIds.Category.Gizmos, shortcutId);

        private void OnMinimizePanelsClicked(ClickEvent evt) => _panels.ToggleMinimizeAllPanels();

        // THE SCRUBBER'S FILLED HALF IS PINNED FROM CODE, and it is the one size in this screen that
        // is not left to the stylesheet - not by preference but because no stylesheet can reach it.
        // `EditorStyle.uss` puts the track and the fill in ONE rule with `height`, `min-height` and
        // `max-height` all naming the same token, at two ids of specificity; the track takes it and
        // the fill does not, whatever the three properties say. `BaseSlider` builds that element
        // itself on attach-to-panel and drives its geometry inline from `UpdateDragElementPosition`,
        // and `fillElement` is internal, so a query by its own USS class is the only handle on it.
        //
        // THE NUMBER IS STILL THE SHEET'S. It is read back off the track's resolved height rather
        // than written here, so `--size-scrubber-bar` stays the one place it is authored and the two
        // halves cannot be given different values - moving the token moves both. Only the vertical
        // band is touched; `left`/`right`/`width` are what the slider drives to show progress and
        // must keep driving.
        private void OnScrubberGeometryChanged(GeometryChangedEvent evt) => PinScrubberFill();

        private void PinScrubberFill()
        {
            var track = _timelineProgress.Q<VisualElement>(className: "unity-base-slider__tracker");
            var fill = _timelineProgress.Q<VisualElement>(className: "unity-base-slider__fill");

            // A missing element is reported once and nothing is written: it means UI Toolkit renamed
            // one of these classes, and guessing a height here would hide that behind a bar that
            // merely looks right.
            if (track == null || fill == null)
            {
                if (_scrubberFillReported) return;
                _scrubberFillReported = true;
                BHLogger.LogWarning<EditorView>(
                    "timeline-progress has no tracker/fill element - the scrubber bar keeps its theme height");
                return;
            }

            var height = track.resolvedStyle.height;
            if (float.IsNaN(height) || height <= 0f) return;

            fill.style.height = height;
            fill.style.minHeight = height;
            fill.style.maxHeight = height;

            // EVERY OFFSET HERE IS IN PIXELS, and that is the second thing the stylesheet could not
            // do. A percentage `top` on this element resolves to zero while the `translate` beside it
            // resolves against the element itself, so the pair that centres every other overlay in
            // this screen left the fill hanging half above the track it belongs to - its own centre
            // on the track's top edge. Both are written as numbers now, and the translate is cleared
            // rather than left over.
            fill.style.bottom = StyleKeyword.Auto;
            fill.style.translate = new Translate(0f, 0f);

            // WHOSE CHILD THE FILL IS DECIDES THE OFFSET, and it is asked rather than assumed:
            // inside the track there is nothing to centre against and 0 covers it exactly, while a
            // sibling of the track has to be centred in whatever box they share.
            if (fill.parent == track)
            {
                fill.style.top = 0f;
                return;
            }

            var box = fill.parent?.resolvedStyle.height ?? height;
            if (float.IsNaN(box) || box <= 0f) return;
            fill.style.top = (box - height) * 0.5f;
        }

        // NOT EditorPanelsService's business, and the difference is the whole reason this is a
        // second button next to Minimize Panels rather than a mode of it: that one closes the three
        // PANELS and leaves the viewport's own tools where they are, this one clears the tools off
        // the viewport and leaves every panel alone. An author framing a shot wants the second and
        // gets the first today; on a phone, where the buttons are 75px and the viewport is what is
        // left over, it is the difference between seeing the level and seeing the editor.
        //
        // What it hides is defined by MARKUP POSITION, not by a list: the two absolutely-positioned
        // clusters in `input-panel` are the top-left and top-right tool stacks, and everything else
        // in that panel - the console, the read-only and player-input banners - is not a tool and is
        // not touched. The three panel swipe handles live in `panel-handles`, a sibling, so the way
        // back to every panel survives; so does the transport strip below the viewport.
        //
        // Session-only, like Minimize Panels: it is a thing an author does to look at something for
        // a moment, and a settings file that reopened the editor with no toolbar would read as a
        // broken screen rather than as a remembered choice.
        private void OnViewportToolsToggleClicked(ClickEvent evt) => ToggleViewportTools();

        private void ToggleViewportTools()
        {
            _viewportToolsHidden = !_viewportToolsHidden;
            ApplyViewportToolsHidden();
        }

        private void ApplyViewportToolsHidden()
        {
            var display = _viewportToolsHidden ? DisplayStyle.None : DisplayStyle.Flex;

            if (_viewportToolsLeft != null) _viewportToolsLeft.style.display = display;

            HideRightClusterAroundToggle(display);

            _viewportToolsToggle?.EnableInClassList("tools-hidden", _viewportToolsHidden);
        }

        // THE RIGHT CLUSTER IS HIDDEN AROUND THE TOGGLE, never whole: the button doing the hiding
        // lives in it and is the only way back, so a cluster hidden entire leaves an author with no
        // gesture at all - only the shortcut, which is exactly what someone reaching for the button
        // does not know.
        //
        // WHICH ELEMENT TO SPARE IS ASKED OF THE TREE rather than of a list of names: the walk hides
        // every SIBLING on the path from the toggle's own row up to the cluster root, so the button
        // survives however the markup nests it. Hiding the cluster's direct children and skipping
        // the toggle row among them - what this did first - spared nothing at all, because the row
        // is a GRANDchild of the cluster and never appeared in that list; the row wrapper holding it
        // was hidden with the rest and the button went with it.
        private void HideRightClusterAroundToggle(DisplayStyle display)
        {
            if (_viewportToolsRight == null || _viewportToolsToggleRow == null) return;

            // Proven before anything is written, and the walk BAILS rather than guessing: a toggle
            // row that is not inside the cluster would send the loop climbing past it and display
            // the whole editor away.
            var node = _viewportToolsToggleRow;
            while (node != null && node != _viewportToolsRight) node = node.parent;
            if (node == null)
            {
                BHLogger.LogWarning<EditorView>(
                    "viewport-tools-toggle-row is not inside viewport-tools-right - the right cluster keeps its tools");
                return;
            }

            for (node = _viewportToolsToggleRow; node != _viewportToolsRight; node = node.parent)
            {
                foreach (var sibling in node.parent.Children())
                {
                    if (sibling == node) continue;
                    sibling.style.display = display;
                }
            }
        }

        // Style-only toggle (no icon swap) - the ":checked" highlight comes from the shared
        // "btn-icon1:checked" rule in Style.uss.
        private void OnPlayerActiveClicked(ClickEvent evt)
        {
            var active = !_editorAvatar.Active;
            _editorAvatar.SetActive(active);
            _playerActive.SetCheckedPseudoState(active);
        }

        // Shown only where a finger is what was taken: the rule itself is platform-independent (see
        // ViewportPointerRoles), but on a machine with no touchscreen the viewport loses nothing and
        // the notice would be a lie. The touch check is asked per change rather than cached, since a
        // phone with a keyboard attached - or a tablet in a dock - gains and loses one at runtime.
        private void RefreshPlayerInputIndicator(bool avatarOwnsTouch)
        {
            var show = avatarOwnsTouch && _controls.IsPresent(ControlDevice.Touchscreen);

            _playerInputIndicator.style.display = show ? DisplayStyle.Flex : DisplayStyle.None;
        }

        // Style-only toggle (no icon swap), same shape as OnPlayerActiveClicked.
        private void OnPostProcessingActiveClicked(ClickEvent evt)
        {
            var active = !_editorPostProcessing.Active;
            _editorPostProcessing.SetActive(active);
            _postProcessingActive.SetCheckedPseudoState(active);
        }

        // Always-visible status indicator, not a toggle button - shows at a glance whether Prefab
        // Mode is active and (if so) which prefab, and doubles as a convenience "exit" shortcut
        // from the main toolbar so the author doesn't have to switch to the Prefab tab just to
        // close it. Disabled (nothing to click) while inactive.
        //
        // THE TWO EXITS DIFFER, and neither call site can tell you so on its own: THIS one leaves
        // Prefab Mode ENTIRELY (ExitAllPrefabModes), because it names the level it returns to and
        // sits nowhere near any one template; the Prefab tab's own "Save & Close" leaves ONE level,
        // because it sits beside the template it closes. Sessions nest, so the text is the whole
        // chain rather than one name.
        private void RefreshPrefabModeStatus()
        {
            var active = _prefabModeService.IsActive;
            _prefabModeStatus.SetEnabled(active);
            _prefabModeStatus.SetCheckedPseudoState(active);

            if (!active)
            {
                _prefabModeStatus.text = _loc.Get("editor_prefab-mode_inactive");
                return;
            }

            _prefabModeStatus.text = _loc.Get("editor_prefab-mode_active",
                PrefabModeNames.Chain(_prefabModeService.Frames));
        }

        // What the button currently SHOWS - the guard that keeps Tick from rewriting its text every
        // frame. -1 so the first refresh always lands.
        private int _shownSelectedCount = -1;
        private bool _shownMultiSelect;

        private bool? _shownCanCopy;
        private bool? _shownCanPaste;
        private bool? _shownCanPing;

        private void OnAnySelectionChanged()
        {
            // A mode with nothing selected has nothing to add to, and leaving it silently is what
            // the author expects after clearing the selection - the alternative is a sticky mode
            // that outlives its own reason and surprises the next plain click.
            if (_selectionSummary.TotalCount == 0) _multiSelectMode.Exit();
            RefreshMultiSelectStatus();
        }

        // Text, checked state and action all come from SelectionSummaryService, which is what makes
        // this button and every context menu's own copy of it ONE control - read that service's
        // header for why the label never says "Multi select" any more. It is DISABLED with nothing
        // selected: there is nothing to drop and no set to extend, and an enabled-looking button is
        // itself a claim that something is selected.
        //
        // Polled from Tick as well as pushed from the selection events, since the checked state
        // follows Ctrl rather than the mode - and rewritten only when the answer actually changed,
        // because a per-frame text write is UI Toolkit layout plus text shaping (see the timeline
        // drawers' own note on this).
        private void RefreshMultiSelectStatus()
        {
            var count = _selectionSummary.TotalCount;
            var multi = _selectionSummary.IsMultiSelectNow;
            if (_shownSelectedCount == count && _shownMultiSelect == multi) return;

            _shownSelectedCount = count;
            _shownMultiSelect = multi;

            _multiSelectStatus.SetEnabled(count > 0);
            _multiSelectStatus.SetCheckedPseudoState(multi);
            _multiSelectStatus.text = _selectionSummary.Label;
        }

        // A plain press clears the selection; a double click or Shift enters multi-select mode
        // instead. The mode changes what every later click means, so it takes a gesture the author
        // cannot make by accident on a button they press to clear things - see
        // SelectionSummaryService. UI Toolkit counts the clicks for us (ClickEvent.clickCount), so
        // nothing here has to time anything.
        private void OnMultiSelectStatusClicked(ClickEvent evt)
        {
            if (evt.clickCount > 1 || evt.shiftKey)
            {
                _selectionSummary.ActivateMultiSelect();
                return;
            }

            _selectionSummary.Activate();
        }

        private void OnPrefabModeStatusClicked(ClickEvent evt)
        {
            _prefabModeService.ExitAllPrefabModes();
        }

        private void RefreshGizmosMode(GizmosMode mode)
        {
            _gizmosSelection.SetCheckedPseudoState(mode == GizmosMode.None);
            _gizmosPosition.SetCheckedPseudoState(mode == GizmosMode.Position);
            _gizmosRotation.SetCheckedPseudoState(mode == GizmosMode.Rotation);
            _gizmosScale.SetCheckedPseudoState(mode == GizmosMode.Scale);
            _gizmosSize.SetCheckedPseudoState(mode == GizmosMode.Size);
            _gizmosAnchors.SetCheckedPseudoState(mode == GizmosMode.Anchors);
            _gizmosPivot.SetCheckedPseudoState(mode == GizmosMode.Pivot);
            _gizmosHidden.SetCheckedPseudoState(mode == GizmosMode.Hidden);
        }

        // THE SIX "+" BUTTONS ARE ONE BUTTON NOW. Each of them drew the same Plus icon with a small
        // glyph in a corner, so the toolbar carried six identical-looking controls and a legend the
        // author had to learn before any of them said what it made - six slots spent to say "create",
        // once. The menu says the same six things in words, at the cost of one extra press.
        //
        // Its rows are the REGISTERED COMMANDS rather than direct calls, so this menu, the command
        // palette and any shortcut bound to one of them cannot end up naming the same action
        // differently - the same reason the viewport's own menu takes its selection row from there.
        // Audio is behind a separator because it is the one row that does not make an OBJECT: it adds
        // a track to the audio timeline, which is a different place to look afterwards.
        private void OnAddObject(ClickEvent evt)
        {
            if (!_gameData.ValidLevel) return;

            _addMenuItems.Clear();
            EditorContextMenuItems.AppendAddObjectRows(_addMenuItems, _commands);
            _addMenuItems.Add(ContextMenuItem.Separator());
            _addMenuItems.Add(EditorContextMenuItems.OfCommand(_commands, EditorCommandIds.AddAudio,
                "ctx-icon--audio"));

            // Anchored under the button rather than at the press, so it drops like a dropdown and
            // opens in the same place wherever inside the button the author happened to click. The
            // menu still flips itself at a screen edge (AnchoredPopupLayoutMath). Nothing here acts on
            // a position, so the anchor's surface half is the same number - unlike the viewport's menu,
            // these create at the playhead and under the selection, exactly as the buttons did.
            var bound = _addObject.worldBound;
            var anchor = new float2(bound.xMin, bound.yMax);
            _contextMenuView.Open(new ContextMenuAnchor(anchor, anchor), _addMenuItems);
        }

        private void OnTimeLabelPointerDown(PointerDownEvent evt)
        {
            if (evt.button != EditorInputRoles.RightButton) return;

            evt.StopPropagation();
            OpenTimeFormatMenu();
        }

        /// <summary> The four time formats, the live one ticked. </summary>
        private void OpenTimeFormatMenu()
        {
            var current = _gameData.Settings.GameEditor.Timeline.TimeFormat;

            _timeFormatMenuItems.Clear();
            AddTimeFormatItem(TimelineTimeFormat.Frames, current);
            AddTimeFormatItem(TimelineTimeFormat.Timecode, current);
            AddTimeFormatItem(TimelineTimeFormat.TimecodeFrames, current);
            AddTimeFormatItem(TimelineTimeFormat.BarsBeats, current);

            var bound = _timeLabel.worldBound;
            var anchor = new float2(bound.xMin, bound.yMax);
            _contextMenuView.Open(new ContextMenuAnchor(anchor, anchor), _timeFormatMenuItems);
        }

        private void AddTimeFormatItem(TimelineTimeFormat format, TimelineTimeFormat current)
        {
            // A tick in the shortcut column rather than a checked state - ContextMenuItem has no such
            // flag, and adding one for a single menu would put a second way of saying "selected" into
            // every other menu in the game.
            _timeFormatMenuItems.Add(ContextMenuItem.Of(
                _loc.Get(EnumKeys.Key(format)),
                () => SetTimeFormat(format),
                shortcut: format == current ? "✓" : null,
                iconClass: "ctx-icon--time"));
        }

        private void SetTimeFormat(TimelineTimeFormat format)
        {
            if (_gameData.Settings.GameEditor.Timeline.TimeFormat == format) return;

            _gameData.Settings.GameEditor.Timeline.TimeFormat = format;
            _gameData.SettingsChanged();
        }

        private void OnAddShape(ClickEvent evt)
        {
            var operation = _operationPool.Get<OpLevelCreateShapeObject>();
            operation.Init(GetCreateFrame(), GetSelectedParentId());
            _editor.Execute(operation, _gameData);
        }

        private void OnAddEffect(ClickEvent evt)
        {
            var operation = _operationPool.Get<OpLevelCreateEffectObject>();
            operation.Init(GetCreateFrame(), GetSelectedParentId());
            _editor.Execute(operation, _gameData);
        }

        private void OnAddText(ClickEvent evt)
        {
            var operation = _operationPool.Get<OpLevelCreateTextObject>();
            operation.Init(GetCreateFrame(), GetSelectedParentId());
            _editor.Execute(operation, _gameData);
        }

        private void OnAddRect(ClickEvent evt)
        {
            var operation = _operationPool.Get<OpLevelCreateRectObject>();
            operation.Init(GetCreateFrame(), GetSelectedParentId());
            _editor.Execute(operation, _gameData);
        }

        // Created empty (PrefabId.Null) - the author picks the target Prefab afterward via the
        // Inspector's prefab picker (see InspectorPrefabView/OpLevelObjectPrefabId).
        private void OnAddPrefab(ClickEvent evt)
        {
            var operation = _operationPool.Get<OpLevelCreatePrefabObject>();
            operation.Init(GetCreateFrame(), GetSelectedParentId());
            _editor.Execute(operation, _gameData);
        }

        // THE OTHER HALF OF "Add Prefab", and the difference is which of the two decisions is made
        // first. Add creates an empty placement and leaves the template to the Inspector; this asks
        // for the template up front and creates the placement already pointing at it - which is what
        // "place this prefab" means, and what a device-library prefab needs, since the picker's
        // Library tier offers templates this level does not have yet.
        //
        // ONE UNDO STEP covers all three writes - importing the resource, creating the placement and
        // materializing the template's objects. The first is staged into the group by
        // LevelPrefabsService; the last two are one operation, because a placement's ObjectId is
        // minted inside its own Redo and nothing can address it before that (see
        // OpLevelCreatePrefabObject's header).
        //
        // A null world is the command-palette path: the object goes wherever an ordinary Add would
        // put it. Picking None is a real answer and produces exactly what Add Prefab produces, which
        // is why the viewport's own "Create Prefab Here" row could be replaced by this one.
        private void PlacePrefab(float2? world)
        {
            if (!_gameData.ValidLevel) return;

            _searchPicker.Open(SearchPickerRequest.For(SearchDomain.Prefab,
                SearchPayload.Of(PrefabId.Null),
                payload => OnPlacePrefabPicked(world, payload.AsPrefabId())));
        }

        private void OnPlacePrefabPicked(float2? world, PrefabId prefabId)
            => PlacePickedPrefab(world, prefabId).Forget();

        private async UniTaskVoid PlacePickedPrefab(float2? world, PrefabId picked)
        {
            if (!_gameData.ValidLevel) return;

            using var builder = _editor.BeginGroup(_operationPool, _gameData, "op_game_create-prefab-object");

            // The import may hand the template back under another id (a conflict answered "copy").
            var staged = await _prefabs.StageFromLibraryAsync(picked, builder);
            if (staged is not { } prefabId) return;
            if (!_gameData.ValidLevel) return;

            var create = builder.Add<OpLevelCreatePrefabObject>();
            // The parent is forced null for a positioned create, exactly as CreateHere does: a
            // parent's own transform would move the point the author pointed at.
            if (world is { } position) create.Init(GetCreateFrame(), ObjectId.Null, position, prefabId);
            else create.Init(GetCreateFrame(), GetSelectedParentId(), prefabId);

            builder.Commit();
        }

        // The playhead's frame in whichever coordinate system the active timeline authors in - see
        // EditorFrameUtils, which owns that distinction now that pasting needs the same answer.
        private int GetCreateFrame() => EditorFrameUtils.GetActiveFrame(_panels, _prefabModeService, _playData);

        // ==================== Viewport context menu ====================

        // The one thing this menu does that the toolbar's own add buttons cannot: it knows WHERE. The
        // anchor's world position was captured at the press (see ContextMenuAnchor), so the object
        // lands under the cursor even if the camera moved while the menu was open.
        private void OpenViewportContextMenu(ContextMenuAnchor anchor)
        {
            if (!_gameData.ValidLevel) return;

            var world = anchor.SurfacePosition;

            _viewportMenuItems.Clear();
            // Localized like every other label the author reads. A row built out of a COMMAND
            // (EditorContextMenuItems.OfCommand, below) takes its text from the command registry
            // and needs none of this; these five are the surface's own, so they carry their own keys.
            _viewportMenuItems.Add(ContextMenuItem.Of(_loc.Get("editor_context-menu_create-rect"),
                () => CreateHere<OpLevelCreateRectObject>(world), iconClass: "ctx-icon--rect"));
            _viewportMenuItems.Add(ContextMenuItem.Of(_loc.Get("editor_context-menu_create-texture"),
                () => CreateHere<OpLevelCreateShapeObject>(world), iconClass: "ctx-icon--shape"));
            _viewportMenuItems.Add(ContextMenuItem.Of(_loc.Get("editor_context-menu_create-effect"),
                () => CreateHere<OpLevelCreateEffectObject>(world), iconClass: "ctx-icon--effect"));
            _viewportMenuItems.Add(ContextMenuItem.Of(_loc.Get("editor_context-menu_create-text"),
                () => CreateHere<OpLevelCreateTextObject>(world), iconClass: "ctx-icon--text"));
            _viewportMenuItems.Add(ContextMenuItem.Of(_loc.Get("editor_context-menu_place-prefab"),
                () => PlacePrefab(world), iconClass: "ctx-icon--prefab"));

            // The same one control the toolbar carries, and it appears only when it would do
            // something - with nothing selected the row AND its separator are left out rather than
            // shown dead, since a menu that grows a disabled line for every unavailable action is
            // mostly a list of what the author cannot do.
            if (_selectionSummary.HasSelection)
            {
                _viewportMenuItems.Add(ContextMenuItem.Separator());
                _viewportMenuItems.Add(EditorContextMenuItems.OfCommand(_commands,
                    EditorCommandIds.SelectionSummary, "ctx-icon--info"));
                // Offered on the selection rather than on the point pressed, which is why it is here
                // and not among the "Create X Here" rows above: what it packs is what is selected.
                if (_prefabPack.HasPackableSelection)
                    _viewportMenuItems.Add(EditorContextMenuItems.OfCommand(_commands,
                        EditorCommandIds.PackPrefab, "ctx-icon--prefab"));
                // Never both: Pack answers for content belonging to no template and this for
                // content belonging to one.
                if (_prefabModeService.TryResolveSelectedOpenTarget(out _, out var openTarget)
                    && _prefabModeService.CanEnter(openTarget))
                    _viewportMenuItems.Add(EditorContextMenuItems.OfCommand(_commands,
                        EditorCommandIds.OpenPrefab, "ctx-icon--prefab"));
            }

            _contextMenuView.Open(anchor, _viewportMenuItems);
        }

        private void OpenSelectedPrefab()
        {
            if (!_prefabModeService.TryResolveSelectedOpenTarget(out var objectId, out _)) return;
            _prefabModeService.OpenAndHighlight(objectId);
        }

        // Created WITHOUT a parent, unlike the toolbar's own add buttons: a new object parented to
        // whatever happened to be selected inherits that parent's transform, so the position seeded
        // here would no longer be the point the author pressed on - and a "create it here" that puts
        // the object somewhere else is worse than no shortcut at all.
        private void CreateHere<TOperation>(float2 world)
            where TOperation : LevelEditorOperation, ICreateObjectOperation
        {
            var operation = _operationPool.Get<TOperation>();
            operation.Init(GetCreateFrame(), ObjectId.Null, world);
            _editor.Execute(operation, _gameData);
        }

        private void OnAddAudio(ClickEvent evt)
        {
            var operation = _operationPool.Get<OpLevelCreateAudioTrack>();
            operation.Init(_playData.frameLevel, AudioRules.MinAudioLayer);
            _editor.Execute(operation, _gameData);
        }

        // Content/Modifier generators only - a Level generator has no level to run against, so it
        // lives on the Create Level screen instead (see EditorCreateLevelView).
        private void OnOpenGenerators(ClickEvent evt) => _generatorsView.Open();
        private void OnOpenBeat(ClickEvent evt) => _beatWindowView.Open();

        // ONE QUESTION FOR BOTH SCOPES NOW. This used to ask PrefabTimelineView inside a template,
        // because SelectionService was a no-op there and answered "nothing is selected" - so every
        // object added from the toolbar landed at the top of the template rather than under the row
        // the author was pointing at. The selection is scope-relative, so the ordinary path answers
        // in a template too, and the template's ROOT answers like any other object: it is one, and
        // parenting to it is what an unset reference already meant.
        //
        // Only unambiguous with exactly one object selected - with 0 or 2+ selected there's no
        // single "current" object to parent the new one under, so it's created top-level
        // (ObjectId.Null), same as before this existed.
        private ObjectId GetSelectedParentId()
        {
            if (_selection.SelectedCount != 1) return ObjectId.Null;

            using var ids = _selection.SelectedIds.ToNativeArray(Allocator.Temp);
            return ids[0];
        }

        private void UpdateUndoRedo()
        {
            var editable = !_readOnly.IsReadOnly;
            _undo.SetEnabled(_operationBuffer.CanUndo && editable);
            _redo.SetEnabled(_operationBuffer.CanRedo && editable);
        }

        // READ-ONLY IS THE AFFORDANCE, NOT THE GATE. Everything that writes to a level is already
        // refused by LevelEditor.IsLocked, which is what a keybinding and the command palette hit
        // too; this only makes the refusal visible, so no control looks pressable while it is not.
        //
        // The viewport and the transport are deliberately LEFT ALONE. The mode exists so a history
        // jump can be watched, and a jump nobody can pan, zoom or scrub through is a loading screen
        // with extra steps.
        //
        // Folded into the existing writers rather than added beside them: Save greys itself off the
        // busy slot (BusyButtonView), undo/redo and the clipboard buttons already have one writer
        // each, and a second one would fight it in both directions - the trap BusyButtonView's own
        // `available` parameter exists to avoid.
        private void ApplyReadOnly(bool readOnly)
        {
            _leftPanel?.SetEnabled(!readOnly);
            _rightPanel?.SetEnabled(!readOnly);
            _bottomPanel?.SetEnabled(!readOnly);

            _addObject.SetEnabled(!readOnly);
            _openGenerators.SetEnabled(!readOnly);

            if (_readOnlyIndicator != null)
                _readOnlyIndicator.style.display = readOnly ? DisplayStyle.Flex : DisplayStyle.None;

            UpdateUndoRedo();
        }
    }
}