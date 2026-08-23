using BH.GameEditor;
using BH.Services.GameEditor.Services;
using BH.Services.GameEditor.Timelines;
using BH.Services.GameEditor.Timelines.Drawers;
using BH.Services.GameEditor.Timelines.Utils;
using BH.Shared;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.Serialization;
using UnityEngine.UIElements;

namespace BH.Services.GameEditor.Settings
{
    public enum AngleDisplayUnit
    {
        Radians,
        Degrees
    }

    [CreateAssetMenu(menuName = "Game/ServicesEditor/" + nameof(EditorSettings),
        fileName = nameof(EditorSettings))]
    public class EditorSettings : ScriptableObject
    {
        [Header("UI")] [SerializeField] private float _dirtyFieldDelay = 1f;
        public float DirtyFieldDelay => _dirtyFieldDelay;

        // A field added to an existing ScriptableObject reads back as 0 out of serialized data that
        // predates it - the trap a *Drawer.Config carries, and here it would mean a picker showing one
        // row and an index collecting one entry per frame. So a non-positive value falls back to the
        // code default rather than being clamped up to some arbitrary floor: 0 means "this asset was
        // written before the field existed", not "the author chose zero", and the number the author
        // would have chosen is the default sitting right here.
        //
        // Only the two counts do this. A debounce of zero is a legitimate choice - it means "run on
        // every keystroke" - so that one is merely floored.

        [Header("Search")]
        // Sized by the biggest COLLECTION a picker shows rather than by what reads well in a list:
        // the shape catalogue alone is 497 entries, and a cap under it silently hides the tail of a
        // library whose whole point is being browsable. The list layout virtualises, so the cost of
        // the number is the grid's - cells there are pooled across openings, and only the first
        // opening of the shape picker builds them.
        [SerializeField]
        private int _searchMaxResults = DefaultSearchMaxResults;

        private const int DefaultSearchMaxResults = 600;

        /// <summary> How many ranked rows one query keeps. </summary>
        public int SearchMaxResults => _searchMaxResults > 0 ? _searchMaxResults : DefaultSearchMaxResults;

        [SerializeField] private int _searchIndexChunkSize = DefaultSearchIndexChunkSize;
        private const int DefaultSearchIndexChunkSize = 2048;

        /// <summary> Entries one indexing pass collects before yielding a frame. </summary>
        public int SearchIndexChunkSize
            => _searchIndexChunkSize > 0 ? _searchIndexChunkSize : DefaultSearchIndexChunkSize;

        [SerializeField] private float _searchDebounceDelay = 0.12f;

        /// <summary> Quiet time after a keystroke before the query runs. Zero means every keystroke. </summary>
        public float SearchDebounceDelay => Mathf.Max(0f, _searchDebounceDelay);

        // Kept separate from BaseTimelineView's own focusMarkerHoldDelay despite starting at the
        // same number: they are two different gestures on two different surfaces, and tuning one
        // must not move the other.
        [SerializeField] private float _longPressDelay = 0.5f;

        /// <summary> How long a hierarchy row / timeline clip must be held to enter multi-select mode. </summary>
        public float LongPressDelay => _longPressDelay;

        [SerializeField] private float _longPressMoveThreshold = 8f;

        /// <summary> Panel-space travel that turns a hold into a drag and cancels it. </summary>
        public float LongPressMoveThreshold => _longPressMoveThreshold;

        // "Does multi-selection need the modifier held" used to live here, as a designer-facing
        // SerializeField. It is a preference of the person editing, not tuning of the editor, so it
        // moved to UserSettings (BH.SDK's GameEditorSettings.MultiSelectRequiresHold) where the
        // author can actually find and change it - Settings > Game Editor. Nothing reads it off this
        // asset any more; don't reintroduce a second copy here.

        // A REFERENCE, not a copy of the table: where a licence can be read is its own asset
        // (`LicenseInfoSettings`, in the GameEditor layer beside the view that shows it), and this
        // is only how the screens that build a licence field reach it. Kept here rather than
        // registered in the scope because every consumer already takes this asset.
        [SerializeField] private LicenseInfoSettings _licenseInfo;
        public LicenseInfoSettings LicenseInfo => _licenseInfo;

        [SerializeField] private VisualTreeAsset _levelPreviewTemplate;
        public VisualTreeAsset LevelPreviewTemplate => _levelPreviewTemplate;
        [SerializeField] private float _leftWidthPercent = 25f;
        public float LeftWidthPercent => _leftWidthPercent;
        [SerializeField] private float _rightWidthPercent = 25f;
        public float RightWidthPercent => _rightWidthPercent;
        [SerializeField] private float _bottomHeightPercent = 50f;
        public float BottomHeightPercent => _bottomHeightPercent;
        [SerializeField] private Texture2D _playEnable;
        public Texture2D PlayEnable => _playEnable;
        [SerializeField] private Texture2D _playDisable;

        public Texture2D PlayDisable => _playDisable;

        // Shown when EditorAudioMuteService.Muted is true/false respectively - see the
        // "editor-mute" button in EditorView.
        [SerializeField] private Texture2D _editorMuteEnable;
        public Texture2D EditorMuteEnable => _editorMuteEnable;
        [SerializeField] private Texture2D _editorMuteDisable;
        public Texture2D EditorMuteDisable => _editorMuteDisable;
        [SerializeField] private VisualTreeAsset _consoleMessageTemplate;
        public VisualTreeAsset ConsoleMessageTemplate => _consoleMessageTemplate;
        [SerializeField] private VisualTreeAsset _parentSelectorItemTemplate;
        public VisualTreeAsset ParentSelectorItemTemplate => _parentSelectorItemTemplate;
        [SerializeField] private VisualTreeAsset _levelResourceItemTemplate;
        public VisualTreeAsset LevelResourceItemTemplate => _levelResourceItemTemplate;
        [SerializeField] private VisualTreeAsset _authorItemTemplate;
        public VisualTreeAsset AuthorItemTemplate => _authorItemTemplate;
        [SerializeField] private VisualTreeAsset _sourceItemTemplate;
        public VisualTreeAsset SourceItemTemplate => _sourceItemTemplate;
        [SerializeField] private VisualTreeAsset _levelShapeItemTemplate;
        public VisualTreeAsset LevelShapeItemTemplate => _levelShapeItemTemplate;
        [SerializeField] private VisualTreeAsset _levelThemeItemTemplate;
        public VisualTreeAsset LevelThemeItemTemplate => _levelThemeItemTemplate;
        [SerializeField] private VisualTreeAsset _levelEffectItemTemplate;
        public VisualTreeAsset LevelEffectItemTemplate => _levelEffectItemTemplate;
        [SerializeField] private VisualTreeAsset _themeLibraryItemTemplate;
        public VisualTreeAsset ThemeLibraryItemTemplate => _themeLibraryItemTemplate;
        [SerializeField] private VisualTreeAsset _effectLibraryItemTemplate;
        public VisualTreeAsset EffectLibraryItemTemplate => _effectLibraryItemTemplate;
        [SerializeField] private VisualTreeAsset _shapeLibraryItemTemplate;

        public VisualTreeAsset ShapeLibraryItemTemplate => _shapeLibraryItemTemplate;

        // NEW fields - null until the author assigns Assets/UI Toolkit/UXML/Utils/LevelPrefabItem.uxml
        // and PrefabLibraryItem.uxml to these two slots in the Inspector (a brand-new SerializeField
        // on an already-serialized asset picks up this C# default of null, not a resized-array
        // situation like ObjectTypeLogos - but a null VisualTreeAsset still needs to be assigned
        // manually, ListView.MakeItem would otherwise instantiate nothing).
        [SerializeField] private VisualTreeAsset _levelPrefabItemTemplate;
        public VisualTreeAsset LevelPrefabItemTemplate => _levelPrefabItemTemplate;
        [SerializeField] private VisualTreeAsset _prefabLibraryItemTemplate;

        public VisualTreeAsset PrefabLibraryItemTemplate => _prefabLibraryItemTemplate;

        // NEW field - null until the author assigns Assets/UI Toolkit/UXML/Utils/ModificationItem.uxml
        // to this slot in the Inspector, same caveat as LevelPrefabItemTemplate/PrefabLibraryItemTemplate
        // above. Used by InspectorPrefabView's per-row Modifications list ("text" Label + "delete" Button).
        [SerializeField] private VisualTreeAsset _modificationItemTemplate;

        public VisualTreeAsset ModificationItemTemplate => _modificationItemTemplate;

        // Assets/UI Toolkit/UXML/Utils/RuleIssueItem.uxml - one row of the Level Settings "Rules"
        // tab's findings list ("rule-key"/"rule-path"/"rule-value" Labels + a "rule-fix" Button),
        // same assign-it-in-the-Inspector caveat as the three slots above.
        [SerializeField] private VisualTreeAsset _ruleIssueItemTemplate;
        public VisualTreeAsset RuleIssueItemTemplate => _ruleIssueItemTemplate;
        [SerializeField] private float _consoleMessageExistTime = 3f;
        public float ConsoleMessageExistTime => _consoleMessageExistTime;

        [SerializeField] private Texture[] _frameHierarchyElementIcons = new Texture[4];

        public Texture[] FrameHierarchyElementIcons => _frameHierarchyElementIcons;
        // The eye pair that used to live here is gone: RectObject.Active gates rendering AND
        // collision, so the inspector/hierarchy control for it is an ordinary checkbox (styled by
        // `toggle1`) rather than a two-texture icon button pretending to be one.

        [SerializeField] private Texture2D _collisionEnable;
        public Texture2D CollisionEnable => _collisionEnable;
        [SerializeField] private Texture2D _collisionDisable;
        public Texture2D CollisionDisable => _collisionDisable;

        // FrameHierarchyType - IMPORTANT: bumped from 10 to 11 (added PrefabObject) - an ALREADY
        // SERIALIZED EditorSettings.asset keeps its old 10-element array until the author manually
        // resizes it to 11 in the Inspector and assigns a logo for the new PrefabObject slot, or
        // FrameHierarchyView throws IndexOutOfRangeException the moment a PrefabObject placement
        // appears in a level.
        [SerializeField] private Texture2D[] _objectTypeLogos = new Texture2D[11];
        public Texture2D[] ObjectTypeLogos => _objectTypeLogos;

        [Header("Timeline")] [SerializeField]
        private BaseTimelineView.Config _timelineConfig = BaseTimelineView.Config.Default;

        public BaseTimelineView.Config TimelineConfig => _timelineConfig;

        // LevelTimelineView's Layer-range floor/ceiling shown before real level data arrives (and
        // the floor/ceiling real data still expands to fit, see LevelTimelineView.
        // RebuildFromLevelState) - separate from TimelineConfig.defaultMinLane/defaultMaxLane
        // (that struct's own generic scratch bounds, still used as-is by other lane-based
        // timelines like EventsTimelineConfig, whose lanes aren't Layer values at all).
        [SerializeField] private int _defaultMinLayer = 0;
        public int DefaultMinLayer => _defaultMinLayer;
        [SerializeField] private int _defaultMaxLayer = 10;
        public int DefaultMaxLayer => _defaultMaxLayer;
        [SerializeField] private FrameLinesDrawer.Config _frameLinesDrawerConfig = FrameLinesDrawer.Config.Default;
        public FrameLinesDrawer.Config FrameLinesDrawerConfig => _frameLinesDrawerConfig;
        [SerializeField] private FrameTextDrawer.Config _frameTextDrawerConfig = FrameTextDrawer.Config.Default;
        public FrameTextDrawer.Config FrameTextDrawerConfig => _frameTextDrawerConfig;
        [SerializeField] private LaneTextDrawer.Config _laneTextDrawerConfig = LaneTextDrawer.Config.Default;

        public LaneTextDrawer.Config LaneTextDrawerConfig => _laneTextDrawerConfig;

        // Boundaries: one line at every Layer row's edge (including the two outer edges) - separates rows in LevelTimelineView.
        [SerializeField]
        private LaneLinesDrawer.Config _laneLinesDrawerConfig = LaneLinesDrawer.Config.DefaultBoundaries;

        public LaneLinesDrawer.Config LaneLinesDrawerConfig => _laneLinesDrawerConfig;

        [SerializeField]
        private TimelineItemsDrawer.Config _timelineItemsDrawerConfig = TimelineItemsDrawer.Config.Default;

        public TimelineItemsDrawer.Config TimelineItemsDrawerConfig => _timelineItemsDrawerConfig;
        [SerializeField] private TimeArrowDrawer.Config _timeArrowDrawerConfig = TimeArrowDrawer.Config.Default;
        public TimeArrowDrawer.Config TimeArrowDrawerConfig => _timeArrowDrawerConfig;

        // Shared by the Level/Audio/Local timelines - a marker is level-global, so it looks the same
        // wherever it is drawn. A WHOLE new Config field (unlike a field added inside an existing
        // one, see the note below) is absent from an already-serialized asset, so Unity keeps this
        // initializer - nothing has to be set by hand for the drawer to work.
        [SerializeField] private MarkersDrawer.Config _markersDrawerConfig = MarkersDrawer.Config.Default;

        public MarkersDrawer.Config MarkersDrawerConfig => _markersDrawerConfig;

        // Shared by the same three timelines and for the same reason: the beat grid is level-global.
        // A whole new Config field keeps its initializer out of an already-serialized asset (see
        // above), so the grid draws correctly without anything being set by hand.
        [SerializeField] private BeatGridDrawer.Config _beatGridDrawerConfig = BeatGridDrawer.Config.Default;

        public BeatGridDrawer.Config BeatGridDrawerConfig => _beatGridDrawerConfig;

        // LevelTimelineView clip tint for an object that came from a placed PrefabObject instance
        // (the placement itself, or one of its materialized children) - see LevelTimelineView.
        // RebuildFromLevelState/ITimelineItemsSource.GetItemTint.
        [SerializeField] private Color _prefabItemTintColor = new(0.55f, 0.35f, 0.85f, 0.85f);
        public Color PrefabItemTintColor => _prefabItemTintColor;

        // Both of these are plain fields rather than members of one of the *Drawer.Config structs
        // above, and that is not a style choice: a Config is serialized INSIDE the asset, so a field
        // added to one reads back as 0 out of every EditorSettings asset that already exists. A zero
        // edge width turns the whole clip into an edge, and a zero snap radius silently disables
        // snapping. Same reason TimelineItemsDrawer takes longPressDelay as a ctor argument.

        /// <summary> How close (on screen, at any zoom) a dragged edge has to land for snapping to
        /// pull it onto a candidate frame. </summary>
        [SerializeField] private float _timelineSnapThresholdPx = 10f;

        public float TimelineSnapThresholdPx => _timelineSnapThresholdPx;

        /// <summary> Width of a clip's grab zone for Trim's edge-resize; the rest of the clip slips. </summary>
        [SerializeField] private float _timelineEdgeHandlePx = 8f;

        public float TimelineEdgeHandlePx => _timelineEdgeHandlePx;

        [Header("Audio Timeline")]
        // Taller than the shared Timeline section's laneHeight (24f) so a waveform has room to
        // read - AudioTimelineView builds its own copy of every laneHeight-bearing Config
        // (TimelineConfig/TimelineItemsDrawerConfig/LaneLinesDrawerConfig/LaneTextDrawerConfig)
        // from this single value, so scroll content sizing and every drawer stay in agreement.
        [SerializeField]
        private float _audioLaneHeight = 64f;

        public float AudioLaneHeight => _audioLaneHeight;

        // Waveform fill color, drawn over a clip's own background - AudioWaveformElement.
        [SerializeField] private Color _audioWaveformColor = new(0.85f, 0.9f, 1f, 0.5f);
        public Color AudioWaveformColor => _audioWaveformColor;

        [Header("Local Timeline")]
        // allowVerticalDrag: false - lanes here are field tracks (Position/Rotation/...), not
        // something a keyframe can be dragged between, so dragging a point only ever changes Frame.
        [SerializeField]
        private TimelineItemsDrawer.Config _localTimelineItemsDrawerConfig = new(null, 20f, 16f, 200f, 32, false);

        public TimelineItemsDrawer.Config LocalTimelineItemsDrawerConfig => _localTimelineItemsDrawerConfig;
        [SerializeField] private LaneTextDrawer.Config _localLaneTextDrawerConfig = new(null, 16f, 200f, 16);

        public LaneTextDrawer.Config LocalLaneTextDrawerConfig => _localLaneTextDrawerConfig;

        // Centered: one line through the middle of each field track row in LocalTimelineView.
        [SerializeField] private LaneLinesDrawer.Config _localLaneLinesDrawerConfig =
            new(16f, 200f, 16, LaneLinesDrawer.LineMode.Centered);

        public LaneLinesDrawer.Config LocalLaneLinesDrawerConfig => _localLaneLinesDrawerConfig;

        [Header("Events Timeline")]
        // Own BaseTimelineView.Config (not the shared TimelineConfig) so ConfigData.laneHeight
        // always matches the drawer configs below - EventsTimelineView has far more lanes
        // (every GameEvents/CameraEvents/PostProcessingEvents/PlayerEvents track, plus one
        // group-header/spacer lane per group) than Global/Local, so a smaller laneHeight keeps
        // the whole set reasonably scannable.
        [SerializeField]
        private BaseTimelineView.Config _eventsTimelineConfig = new(0.001f, 16f, 0.04f, 0.01f, 10f, 20f, 18f);

        public BaseTimelineView.Config EventsTimelineConfig => _eventsTimelineConfig;

        // allowVerticalDrag: false - lanes here are level-global tracks (CameraPosition/Marker/
        // Bloom/...), not something a keyframe can be dragged between, so dragging a point only
        // ever changes Frame (via the OpXxx family in LevelKeyOperationTypes, same idea as
        // LocalTimelineItemsDrawerConfig for object-bound tracks).
        [SerializeField] private TimelineItemsDrawer.Config
            _eventsTimelineItemsDrawerConfig = new(null, 20f, 18f, 200f, 64, false, true);

        public TimelineItemsDrawer.Config EventsTimelineItemsDrawerConfig => _eventsTimelineItemsDrawerConfig;

        // headerTemplate should be assigned to TimelineLaneGroupText.uxml in the Inspector - a
        // visually distinct (bigger/brighter) Label for the group-header/spacer lane's name,
        // pooled separately from the regular per-track template (see LaneTextDrawer.Config).
        [SerializeField] private LaneTextDrawer.Config _eventsLaneTextDrawerConfig = new(null, null, 18f, 200f, 32);

        public LaneTextDrawer.Config EventsLaneTextDrawerConfig => _eventsLaneTextDrawerConfig;

        // Centered: one line through the middle of each track row - group-header/spacer rows get
        // no line at all (LaneLinesDrawer skips any lane EventsTimelineView.IsHeaderLane reports true for).
        [SerializeField] private LaneLinesDrawer.Config _eventsLaneLinesDrawerConfig =
            new(18f, 200f, 32, LaneLinesDrawer.LineMode.Centered);

        public LaneLinesDrawer.Config EventsLaneLinesDrawerConfig => _eventsLaneLinesDrawerConfig;

        [Header("Timeline Loop")] [SerializeField]
        private bool _globalTimeLoop = true;

        public bool GlobalTimeLoop => _globalTimeLoop;
        [SerializeField] private bool _localTimeLoop = true;
        public bool LocalTimeLoop => _localTimeLoop;

        [Header("Keyframe Inspector")]
        // Display-only - Rotation keyframes (AngleKey.Angle) are stored/processed in radians
        // everywhere else (jobs, SDK), this only controls what InspectorKeyRotationView shows/
        // accepts, converting at that one boundary (see AngleUnits.ToDisplay/ToRadians).
        [SerializeField]
        private AngleDisplayUnit _rotationDisplayUnit = AngleDisplayUnit.Degrees;

        public AngleDisplayUnit RotationDisplayUnit => _rotationDisplayUnit;

        // Generic Value editors (Assets/UI Toolkit/UXML/Values/*.uxml) - shared across every
        // InspectorKeyXxxView track that happens to use that shape (see BH.GameEditor.Composites.Values).
        [SerializeField] private VisualTreeAsset _vector2FieldsTemplate;
        public VisualTreeAsset Vector2FieldsTemplate => _vector2FieldsTemplate;
        [SerializeField] private VisualTreeAsset _floatValueViewTemplate;
        public VisualTreeAsset FloatValueViewTemplate => _floatValueViewTemplate;
        [SerializeField] private VisualTreeAsset _vector2ValueViewTemplate;
        public VisualTreeAsset Vector2ValueViewTemplate => _vector2ValueViewTemplate;
        [SerializeField] private VisualTreeAsset _alignmentValueViewTemplate;
        public VisualTreeAsset AlignmentValueViewTemplate => _alignmentValueViewTemplate;
        [SerializeField] private VisualTreeAsset _alignmentPresetsViewTemplate;
        public VisualTreeAsset AlignmentPresetsViewTemplate => _alignmentPresetsViewTemplate;
        [SerializeField] private VisualTreeAsset _vector3ValueViewTemplate;
        public VisualTreeAsset Vector3ValueViewTemplate => _vector3ValueViewTemplate;

        [FormerlySerializedAs("<ColorValueViewTemplate>k__BackingField")] [SerializeField]
        private VisualTreeAsset _color4ValueViewTemplate;

        public VisualTreeAsset Color4ValueViewTemplate => _color4ValueViewTemplate;
        [SerializeField] private VisualTreeAsset _color3ValueViewTemplate;
        public VisualTreeAsset Color3ValueViewTemplate => _color3ValueViewTemplate;
        [SerializeField] private VisualTreeAsset _colorWheelViewTemplate;
        public VisualTreeAsset ColorWheelViewTemplate => _colorWheelViewTemplate;
        [SerializeField] private VisualTreeAsset _audioEffectSliderTemplate;
        public VisualTreeAsset AudioEffectSliderTemplate => _audioEffectSliderTemplate;
        [SerializeField] private VisualTreeAsset _audioEffectToggleTemplate;
        public VisualTreeAsset AudioEffectToggleTemplate => _audioEffectToggleTemplate;
        [SerializeField] private VisualTreeAsset _frameSpanViewTemplate;
        public VisualTreeAsset FrameSpanViewTemplate => _frameSpanViewTemplate;
        [SerializeField] private VisualTreeAsset _frameKeyViewTemplate;
        public VisualTreeAsset FrameKeyViewTemplate => _frameKeyViewTemplate;

        // Widest interval a BoundedFieldRow still draws a slider for. Above it the row is a number
        // field alone: at +-10000 (Position) one pixel of slider travel is tens of units, so the
        // control stops being an imprecise editor and becomes a wrong one. The default lets Layer
        // (+-1000, i.e. span 2000) and Framerate (1..1000) keep a slider while Position and the
        // generic +-1e6 range do not - move it and that boundary moves with it.
        [SerializeField] private float _maxSliderSpan = 2000f;

        public float MaxSliderSpan => _maxSliderSpan;

        // Whether a value clamped back into its rule is reported to the editor console. The clamp
        // itself is not optional; only the telling is. Applied once, in EditorScope, to
        // ValueClampReporter - the single place the whole editor's clamps pass through.
        [SerializeField] private bool _logValueClamps = true;
        public bool LogValueClamps => _logValueClamps;

        [Header("World")] [SerializeField] private float4 _marchingLineColorA = color.black;
        public float4 MarchingLineColorA => _marchingLineColorA;
        [SerializeField] private float4 _marchingLineColorB = color.white;
        public float4 MarchingLineColorB => _marchingLineColorB;
        [SerializeField] private float _marchingLineSpeed = 1.5f;
        public float MarchingLineSpeed => _marchingLineSpeed; // dash cells crawled per second
        [SerializeField] private int _marchingLinePoolCapacity = 128;
        public int MarchingLinePoolCapacity => _marchingLinePoolCapacity;

        [SerializeField] private float _inframeCameraLineThickness = 0.25f;
        public float InframeCameraLineThickness => _inframeCameraLineThickness;
        [SerializeField] private float _inframeCameraLineStepLength = 0.5f;
        public float InframeCameraLineStepLength => _inframeCameraLineStepLength;

        // Viewport grid (GridOverlayService). Neither the cell SIZE nor the line OPACITY is here -
        // both are the author's own preferences and live in GameEditorSettings, where they can be
        // changed from inside the game. What is left is the tuning nobody edits per session.

        /// <summary> Line thickness at the default zoom, scaled with the camera exactly as a gizmo
        /// handle is - a grid line thickening as the author zooms in reads as content. </summary>
        [SerializeField] private float _gridLineThickness = 0.03f;

        public float GridLineThickness => _gridLineThickness;

        // Past this the cells are thinner than a pixel and the grid is a flat fill, so it stops being
        // drawn entirely rather than being thinned out - see GridMath's own header.
        /// <summary> Most lines drawn on ONE axis before the grid switches itself off. </summary>
        [SerializeField] private int _gridMaxLinesPerAxis = 512;

        public int GridMaxLinesPerAxis => _gridMaxLinesPerAxis;

        // Collider overlays (SelectionColliderOverlayService / ColliderOverlayService). The HUE is
        // not here: a hitbox reads as one thing regardless of taste, so it is a constant in
        // ColliderOverlayMath rather than a field somebody can tune into invisibility. What is here
        // is how loud the fill is in each of the two modes and how many the global one will draw.
        //
        // All three go through the non-positive fallback documented at the top of this file, because
        // they are being added to an asset that already exists: a fill at zero opacity and a cap of
        // zero objects both read as "the feature is broken", not as a choice.

        /// <summary> Fill opacity for the collider of a SELECTED object - the louder of the two,
        /// since it is answering a question the author just asked. </summary>
        [SerializeField] private float _colliderOpacitySelection = DefaultColliderOpacitySelection;

        private const float DefaultColliderOpacitySelection = 0.5f;

        public float ColliderOpacitySelection
            => _colliderOpacitySelection > 0f ? _colliderOpacitySelection : DefaultColliderOpacitySelection;

        /// <summary> Fill opacity in the global collider view, where hundreds of fills can overlap
        /// and each one has to stay readable through the others. </summary>
        [SerializeField] private float _colliderOpacityView = DefaultColliderOpacityView;

        private const float DefaultColliderOpacityView = 0.25f;

        public float ColliderOpacityView
            => _colliderOpacityView > 0f ? _colliderOpacityView : DefaultColliderOpacityView;

        // The number is bounded by ResourceSettings.InframeCapacity (512), not by taste: that is the
        // per-frame reserve PlayerService.EnsureLevelCapacity adds for every inframe object the
        // editor draws, and it is shared with the marching-ants dashes, the gizmo handles and the
        // grid. Overflowing it drops objects out of the frame index space silently (BuildIdsJob),
        // which is the one outcome a collider view must never produce. Half the reserve leaves the
        // other overlays theirs; raising this means raising InframeCapacity with it.

        /// <summary> Colliders the global view draws before it switches itself off - the same call
        /// GridMaxLinesPerAxis makes, and for the same reason: silently drawing some of them reads
        /// as "these are all of them". </summary>
        [SerializeField] private int _colliderViewMaxObjects = DefaultColliderViewMaxObjects;

        private const int DefaultColliderViewMaxObjects = 256;

        public int ColliderViewMaxObjects
            => _colliderViewMaxObjects > 0 ? _colliderViewMaxObjects : DefaultColliderViewMaxObjects;

        // Both numbers are ON-SCREEN ones now, stated at CameraDragViewportSettings.DefaultSize:
        // InframeSelectionService multiplies them by the camera's zoom and divides the selected
        // object's own scale back out, so what they describe is a width in the viewport rather than
        // a width in the level (see that service's own header). They are also bigger than the ones
        // they replaced for exactly that reason - the old value had to stay thin enough not to
        // swallow an object the author had zoomed in on, a compromise a screen-anchored weight no
        // longer has to make.

        /// <summary> Selection border weight, ~1/125 of the viewport height at the default zoom. </summary>
        [SerializeField] private float _inframeSelectionLineThickness = 0.08f;

        public float InframeSelectionLineThickness => _inframeSelectionLineThickness;

        /// <summary> One dash cell of that border, kept at 5x its thickness so the ants read as
        /// ants rather than as a dotted or a solid line. </summary>
        [SerializeField] private float _inframeSelectionLineStepLength = 0.4f;

        public float InframeSelectionLineStepLength => _inframeSelectionLineStepLength;

        // Project-wide convention now, not a local choice: every serialized member is a plain
        // [SerializeField] field with a property over it. See GameResources' header for what the
        // [field: SerializeField] form cost.

        [Header("Shape Editor")] [SerializeField]
        private float _shapePointHandleRadius = 6f;

        [SerializeField] private Color _shapeDimColor = new(0.6f, 0.6f, 0.6f, 1f);
        [SerializeField] private Color _shapeSelectedColor = new(1f, 0.85f, 0.2f, 1f);
        [SerializeField] private Color _shapeEdgeColor = new(0.8f, 0.8f, 0.85f, 1f);
        [SerializeField] private Color _shapeTriangleFillColor = new(0.35f, 0.55f, 1f, 0.28f);

        // Anything the Save pipeline is about to drop or repair - a point connected to nothing, an
        // edge closing no triangle - is drawn in this colour while editing. It never blocks: the
        // author sees what will happen, the code does the work.
        [SerializeField] private Color _shapeInvalidColor = new(0.95f, 0.35f, 0.3f, 1f);

        // Grid a dragged point snaps to, in the shape's own [-0.5, 0.5] space. 0 disables snapping.
        [SerializeField] private float _shapeGridSnapStep = 0.05f;

        // Used by read-only shape previews (InspectorShapeView's shape/collision previews,
        // ShapeSelectorView's grid cells) — a light fill so tiny triangles stay legible, with
        // ShapeDimColor reused for the outline to match the full editor's look.
        [SerializeField] private Color _shapePreviewFillColor = new(0.6f, 0.6f, 0.6f, 0.35f);

        public float ShapePointHandleRadius => _shapePointHandleRadius;
        public Color ShapeDimColor => _shapeDimColor;
        public Color ShapeSelectedColor => _shapeSelectedColor;
        public Color ShapeEdgeColor => _shapeEdgeColor;
        public Color ShapeTriangleFillColor => _shapeTriangleFillColor;
        public Color ShapeInvalidColor => _shapeInvalidColor;
        public float ShapeGridSnapStep => _shapeGridSnapStep;
        public Color ShapePreviewFillColor => _shapePreviewFillColor;

        [Header("Selectors")]
        // Border drawn around a TextureSelectorView/ShapeSelectorView cell matching the
        // object's currently assigned id — only shown when that id actually exists in the grid.
        [SerializeField]
        private Color _selectorCurrentColor = new(1f, 0.85f, 0.2f, 1f);

        public Color SelectorCurrentColor => _selectorCurrentColor;
        [SerializeField] private float _selectorCurrentBorderWidth = 3f;
        public float SelectorCurrentBorderWidth => _selectorCurrentBorderWidth;

        [Header("Curve/Gradient Editor")]
        // CurveEditCanvas (key point handles) and GradientEditCanvas (color/alpha stop handles)
        // share this color pair — both are the same "draggable point on a Painter2D canvas" shape.
        [SerializeField]
        private float _curvePointHandleRadius = 6f;

        public float CurvePointHandleRadius => _curvePointHandleRadius;
        [SerializeField] private Color _curvePointColor = new(0.6f, 0.6f, 0.6f, 1f);
        public Color CurvePointColor => _curvePointColor;
        [SerializeField] private Color _curveSelectedPointColor = new(1f, 0.85f, 0.2f, 1f);
        public Color CurveSelectedPointColor => _curveSelectedPointColor;
        [SerializeField] private Color _curveLineColor = new(0.35f, 0.75f, 1f, 1f);
        public Color CurveLineColor => _curveLineColor;
        [SerializeField] private float _curveLineWidth = 2f;
        public float CurveLineWidth => _curveLineWidth;

        [SerializeField] private float _gradientBarHeight = 40f;
        public float GradientBarHeight => _gradientBarHeight;
        [SerializeField] private float _gradientStopHandleRadius = 6f;
        public float GradientStopHandleRadius => _gradientStopHandleRadius;

        [Header("Gizmos")]
        // Matches Unity's own convention: X = red, Y = green, rotation/Z = blue.
        [SerializeField]
        private Color _gizmoAxisXColor = new(0.85f, 0.25f, 0.25f, 1f);

        public Color GizmoAxisXColor => _gizmoAxisXColor;
        [SerializeField] private Color _gizmoAxisYColor = new(0.35f, 0.85f, 0.35f, 1f);
        public Color GizmoAxisYColor => _gizmoAxisYColor;
        [SerializeField] private Color _gizmoRotationColor = new(0.35f, 0.55f, 1f, 1f);

        public Color GizmoRotationColor => _gizmoRotationColor;

        // Position/Scale/Size's uniform-drag center handle.
        [SerializeField] private Color _gizmoCenterColor = new(1f, 1f, 1f, 0.35f);

        public Color GizmoCenterColor => _gizmoCenterColor;

        // Anchors mode overrides the axis/center colors above entirely with these two, per point -
        // AnchorMin's whole handle (shaft/head/center) is one flat color, AnchorMax's is the other,
        // so the two points read as distinct even though they're the same shape.
        [SerializeField] private Color _gizmoAnchorMinColor = new(0.3f, 0.8f, 0.9f, 1f);
        public Color GizmoAnchorMinColor => _gizmoAnchorMinColor;
        [SerializeField] private Color _gizmoAnchorMaxColor = new(0.95f, 0.55f, 0.15f, 1f);

        public Color GizmoAnchorMaxColor => _gizmoAnchorMaxColor;

        // Reserved for future gradient-based gizmo coloring - not wired to a specific visual yet.
        [SerializeField] private Gradient _gizmoReserveGradient;
        public Gradient GizmoReserveGradient => _gizmoReserveGradient;
        [SerializeField] private GizmosOverlayService.Config _gizmosSnapConfig = GizmosOverlayService.Config.Default;

        public GizmosOverlayService.Config GizmosSnapConfig => _gizmosSnapConfig;

        // Multiplies every gizmo handle's world-space size by (camera.orthographicSize /
        // CameraDragViewportSettings.DefaultSize) * this - keeps handles a roughly constant ON-SCREEN
        // size across zoom levels (1 = today's tuned sizes at the default zoom), same idea as
        // Unity's own move/rotate/scale gizmos staying a fixed screen size regardless of distance.
        [SerializeField] private float _gizmoScaleModifier = 1f;

        public float GizmoScaleModifier => _gizmoScaleModifier;

        // Hit-test-only margins (shaft grab width, arrow tip reach, real-collider inflate) - see
        // GizmosInputService.HitTestConfig's own field comments. Purely how generous clicking is;
        // never affects the rendered gizmo shapes themselves.
        [SerializeField]
        private GizmosInputService.HitTestConfig _gizmosHitTestConfig = GizmosInputService.HitTestConfig.Default;

        public GizmosInputService.HitTestConfig GizmosHitTestConfig => _gizmosHitTestConfig;
    }
}