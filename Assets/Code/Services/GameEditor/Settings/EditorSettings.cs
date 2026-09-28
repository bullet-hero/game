using System;
using BH.Services.Shared.Search;
using BH.GameEditor;
using BH.SDK;
using BH.Services.GameEditor.Services;
using BH.Services.GameEditor.Timelines;
using BH.Services.GameEditor.Timelines.Drawers;
using BH.Services.GameEditor.Timelines.Utils;
using BH.Services.GameEditor.Utils;
using BH.Services.Shared.Utils;
using BH.Shared;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.UIElements;

namespace BH.Services.GameEditor.Settings
{
    // Twenty-one fields that used to sit here are now the AUTHOR's, in UserSettings.GameEditor -
    // the pan/zoom gesture, the long-press pair, the timeline's grab zones and loop toggles, the
    // collider overlay opacities, the gizmo handle scale, the inspector's commit debounce, the
    // rotation display unit and the clamp reporting. What is left is tuning: numbers whose wrong
    // value makes the editor WRONG rather than uncomfortable, plus every asset reference. See
    // docs/issues/EDITOR_SETTINGS_HISTORY.md for the test each field was put to.
    //
    // The hundred that remain are grouped rather than flat, and the grouping is [Serializable]
    // classes rather than [Header] attributes, which is the difference between an inspector hint
    // and a structure: a group can be collapsed, passed to one consumer whole, and read at a glance
    // in the YAML. Every group is nested INSIDE this class on purpose - `EditorSettings.CurvesGroup`
    // can never collide with `Core.Models.Groups.CurvesGroup`, and a group only ever means anything
    // in the context of this asset anyway.
    //
    // Nesting changes the serialization PATH of every field it moves, so `EditorSettings.asset` was
    // rewritten field by field when this landed rather than re-authored: several of its values differ
    // from the defaults here, and every asset reference is a GUID no default could supply.

    [CreateAssetMenu(menuName = "Game/ServicesEditor/" + nameof(EditorSettings),
        fileName = nameof(EditorSettings))]
    public class EditorSettings : ScriptableObject
    {
        // A field added to an existing ScriptableObject reads back as 0 out of serialized data that
        // predates it - the trap a *Drawer.Config carries, and here it would mean a picker showing one
        // row and an index collecting one entry per frame. So a non-positive value falls back to the
        // code default rather than being clamped up to some arbitrary floor: 0 means "this asset was
        // written before the field existed", not "the author chose zero", and the number the author
        // would have chosen is the default sitting right here.

        /// <summary> What a search picker keeps and how it builds its index. </summary>
        // Implements ISearchLimits so the search engine - which lives in Services.Shared now,
        // because the level browser shares it - can be told its bound without being handed this
        // whole asset. One number crosses, not a ScriptableObject the other host does not have.
        [Serializable]
        public class SearchGroup : ISearchLimits
        {
            // Sized by the biggest COLLECTION a picker shows rather than by what reads well in a
            // list: the shape catalogue alone is 497 entries, and a cap under it silently hides the
            // tail of a library whose whole point is being browsable. The list layout virtualises,
            // so the cost of the number is the grid's - cells there are pooled across openings, and
            // only the first opening of the shape picker builds them.
            [SerializeField] private int _maxResults = DefaultMaxResults;

            private const int DefaultMaxResults = 600;

            /// <summary> How many ranked rows one query keeps. </summary>
            public int MaxResults => _maxResults > 0 ? _maxResults : DefaultMaxResults;

            [SerializeField] private int _indexChunkSize = DefaultIndexChunkSize;

            private const int DefaultIndexChunkSize = 2048;

            /// <summary> Entries one indexing pass collects before yielding a frame. </summary>
            public int IndexChunkSize => _indexChunkSize > 0 ? _indexChunkSize : DefaultIndexChunkSize;
        }

        /// <summary> How much of the screen each docked panel takes, and how far its handle drags. </summary>
        [Serializable]
        public class PanelsGroup
        {
            // A project constant, not a preference, and that is a decision rather than an oversight:
            // typing a percentage into a settings screen is a worse answer than dragging a splitter,
            // so these belong to whichever feature grows one. See EDITOR_SETTINGS_HISTORY.md.
            //
            // The swipe handles are that feature, and what they made of these numbers is a FLOOR
            // rather than a fixed width: a panel opens at its authored width, a swipe may widen it
            // up to Max, and nothing may leave it narrower. The dragged width lives for the session
            // only - it is never written back here, since these are authored numbers and a settings
            // asset is not a place to record what a hand did.
            //
            // A panel may REST closed or anywhere in [Min, Max], and nowhere else. MIN IS THE
            // PANEL'S ORDINARY WIDTH: each of these three is the narrowest its own layout survives,
            // and under it a panel breaks its content rather than getting smaller. So Min DUPLICATES
            // the width on purpose - both numbers are authored here, where an author can see and
            // move them together, rather than one of them being implied by the other in code. The
            // `flex-grow` values in EditorScreen.uxml are a reference for whoever opens that file,
            // never the real ones: these are.
            //
            // What lies under Min is therefore not a narrower panel but the band between closed and
            // open, which a swipe crosses freely and cannot be left in: a release inside it goes to
            // whichever end is nearer, so one gesture still shuts a panel and one that got most of
            // the way opens it fully. It is also exactly the stretch the handle's arrow turns
            // through (PanelSwipeMath.Rotation), which is what makes a half-turned arrow mean "a
            // gesture is happening" and nothing else.
            //
            // The left panel is the one with no headroom, deliberately: its width is what the rest
            // of the editor was laid out against, so its Max equals its Min and it is only ever
            // opened or closed.
            [SerializeField] private float _leftWidthPercent = 25f;
            public float LeftWidthPercent => _leftWidthPercent;

            [SerializeField] private float _leftMinPercent = 25f;
            [SerializeField] private float _leftMaxPercent = 25f;

            [SerializeField] private float _rightWidthPercent = 25f;
            public float RightWidthPercent => _rightWidthPercent;

            [SerializeField] private float _rightMinPercent = 25f;
            [SerializeField] private float _rightMaxPercent = 50f;

            [SerializeField] private float _bottomHeightPercent = 50f;
            public float BottomHeightPercent => _bottomHeightPercent;

            [SerializeField] private float _bottomMinPercent = 50f;
            [SerializeField] private float _bottomMaxPercent = 70f;

            /// <summary> Narrowest resting width / authored width / drag ceiling of the left panel. </summary>
            public PanelRange Left => Resolve(_leftMinPercent, _leftWidthPercent, _leftMaxPercent);

            /// <summary> Narrowest resting width / authored width / drag ceiling of the right panel. </summary>
            public PanelRange Right => Resolve(_rightMinPercent, _rightWidthPercent, _rightMaxPercent);

            /// <summary> Narrowest resting height / authored height / drag ceiling of the bottom panel. </summary>
            public PanelRange Bottom => Resolve(_bottomMinPercent, _bottomHeightPercent, _bottomMaxPercent);

            // Duplicated numbers can be edited apart, so the reading of them is ordered rather than
            // trusting: a Max under the width would leave no legal open width at all and a Min over
            // it would open the panel somewhere its own release forbids, and both degrade to "no
            // headroom" instead - the answer the left panel gives on purpose anyway.
            private static PanelRange Resolve(float min, float width, float max)
                => new(math.min(min, width), width, math.max(max, width));
        }

        /// <summary> Every `.uxml` a view instantiates rows or sub-editors from. </summary>
        [Serializable]
        public class TemplatesGroup
        {
            [SerializeField] private VisualTreeAsset _levelPreview;
            public VisualTreeAsset LevelPreview => _levelPreview;

            [SerializeField] private VisualTreeAsset _consoleMessage;
            public VisualTreeAsset ConsoleMessage => _consoleMessage;

            [SerializeField] private VisualTreeAsset _parentSelectorItem;
            public VisualTreeAsset ParentSelectorItem => _parentSelectorItem;

            [SerializeField] private VisualTreeAsset _levelResourceItem;
            public VisualTreeAsset LevelResourceItem => _levelResourceItem;

            [SerializeField] private VisualTreeAsset _authorItem;
            public VisualTreeAsset AuthorItem => _authorItem;

            [SerializeField] private VisualTreeAsset _sourceItem;
            public VisualTreeAsset SourceItem => _sourceItem;

            [SerializeField] private VisualTreeAsset _levelShapeItem;
            public VisualTreeAsset LevelShapeItem => _levelShapeItem;

            [SerializeField] private VisualTreeAsset _levelThemeItem;
            public VisualTreeAsset LevelThemeItem => _levelThemeItem;

            [SerializeField] private VisualTreeAsset _levelEffectItem;
            public VisualTreeAsset LevelEffectItem => _levelEffectItem;

            [SerializeField] private VisualTreeAsset _themeLibraryItem;
            public VisualTreeAsset ThemeLibraryItem => _themeLibraryItem;

            [SerializeField] private VisualTreeAsset _effectLibraryItem;
            public VisualTreeAsset EffectLibraryItem => _effectLibraryItem;

            [SerializeField] private VisualTreeAsset _shapeLibraryItem;
            public VisualTreeAsset ShapeLibraryItem => _shapeLibraryItem;

            [SerializeField] private VisualTreeAsset _levelPrefabItem;
            public VisualTreeAsset LevelPrefabItem => _levelPrefabItem;

            [SerializeField] private VisualTreeAsset _prefabLibraryItem;
            public VisualTreeAsset PrefabLibraryItem => _prefabLibraryItem;

            // InspectorPrefabView's per-row Modifications list ("text" Label + "delete" Button).
            [SerializeField] private VisualTreeAsset _modificationItem;
            public VisualTreeAsset ModificationItem => _modificationItem;

            // One row of the Level Settings "Rules" tab's findings list ("rule-key"/"rule-path"/
            // "rule-value" Labels + a "rule-fix" Button).
            [SerializeField] private VisualTreeAsset _ruleIssueItem;
            public VisualTreeAsset RuleIssueItem => _ruleIssueItem;

            // Generic Value editors (Assets/UI Toolkit/UXML/Values/*.uxml) - shared across every
            // InspectorKeyXxxView track that happens to use that shape (see
            // BH.GameEditor.Composites.Values).
            [SerializeField] private VisualTreeAsset _vector2Fields;
            public VisualTreeAsset Vector2Fields => _vector2Fields;

            [SerializeField] private VisualTreeAsset _floatValueView;
            public VisualTreeAsset FloatValueView => _floatValueView;

            [SerializeField] private VisualTreeAsset _vector2ValueView;
            public VisualTreeAsset Vector2ValueView => _vector2ValueView;

            [SerializeField] private VisualTreeAsset _alignmentValueView;
            public VisualTreeAsset AlignmentValueView => _alignmentValueView;

            [SerializeField] private VisualTreeAsset _alignmentPresetsView;
            public VisualTreeAsset AlignmentPresetsView => _alignmentPresetsView;

            [SerializeField] private VisualTreeAsset _vector3ValueView;
            public VisualTreeAsset Vector3ValueView => _vector3ValueView;

            [SerializeField] private VisualTreeAsset _vector4ValueView;
            public VisualTreeAsset Vector4ValueView => _vector4ValueView;

            [SerializeField] private VisualTreeAsset _intValueView;
            public VisualTreeAsset IntValueView => _intValueView;

            [SerializeField] private VisualTreeAsset _color4ValueView;
            public VisualTreeAsset Color4ValueView => _color4ValueView;

            [SerializeField] private VisualTreeAsset _color3ValueView;
            public VisualTreeAsset Color3ValueView => _color3ValueView;

            [SerializeField] private VisualTreeAsset _colorWheelView;
            public VisualTreeAsset ColorWheelView => _colorWheelView;

            [SerializeField] private VisualTreeAsset _audioEffectSlider;
            public VisualTreeAsset AudioEffectSlider => _audioEffectSlider;

            [SerializeField] private VisualTreeAsset _audioEffectToggle;
            public VisualTreeAsset AudioEffectToggle => _audioEffectToggle;

            [SerializeField] private VisualTreeAsset _frameSpanView;
            public VisualTreeAsset FrameSpanView => _frameSpanView;

            [SerializeField] private VisualTreeAsset _frameKeyView;
            public VisualTreeAsset FrameKeyView => _frameKeyView;
        }

        // VECTORIMAGE, NOT Texture2D, AND THAT IS THE WHOLE ICON SET'S SHAPE RATHER THAN A DETAIL
        // OF THIS CLASS. Every picture the UI draws is an .svg now, so an icon costs geometry
        // instead of pixels and stays sharp at whatever size the panel scales it to. A raster field
        // here would be the one thing forcing a handful of them back through the importer as
        // textures - and Vector Graphics hands those back READABLE, which UI Toolkit's dynamic
        // atlas refuses to pack, so the raster half could not even batch with the rest.

        /// <summary> The pictures a toolbar button or a hierarchy row draws itself with. </summary>
        [Serializable]
        public class IconsGroup
        {
            [SerializeField] private VectorImage _playEnable;
            public VectorImage PlayEnable => _playEnable;

            [SerializeField] private VectorImage _playDisable;
            public VectorImage PlayDisable => _playDisable;

            // Shown when EditorAudioMuteService.Muted is true/false respectively - see the
            // "editor-mute" button in EditorView.
            [SerializeField] private VectorImage _editorMuteEnable;
            public VectorImage EditorMuteEnable => _editorMuteEnable;

            [SerializeField] private VectorImage _editorMuteDisable;
            public VectorImage EditorMuteDisable => _editorMuteDisable;

            [SerializeField] private VectorImage _collisionEnable;
            public VectorImage CollisionEnable => _collisionEnable;

            [SerializeField] private VectorImage _collisionDisable;
            public VectorImage CollisionDisable => _collisionDisable;

            // The eye pair that used to live beside these is gone: RectObject.Active gates rendering
            // AND collision, so the inspector/hierarchy control for it is an ordinary checkbox
            // (styled by `toggle1`) rather than a two-texture icon button pretending to be one.
            [SerializeField] private VectorImage[] _frameHierarchyElements = new VectorImage[4];
            public VectorImage[] FrameHierarchyElements => _frameHierarchyElements;

            // FrameHierarchyType - IMPORTANT: bumped from 10 to 11 (added PrefabObject) - an ALREADY
            // SERIALIZED EditorSettings.asset keeps its old 10-element array until the author
            // manually resizes it to 11 in the Inspector and assigns a logo for the new PrefabObject
            // slot, or FrameHierarchyView throws IndexOutOfRangeException the moment a PrefabObject
            // placement appears in a level.
            [SerializeField] private VectorImage[] _objectTypeLogos = new VectorImage[11];
            public VectorImage[] ObjectTypeLogos => _objectTypeLogos;
        }

        /// <summary> The editor's own message log. </summary>
        [Serializable]
        public class ConsoleGroup
        {
            [SerializeField] private float _messageExistTime = 3f;
            public float MessageExistTime => _messageExistTime;
        }

        /// <summary> Every timeline's layout: the shared one, the audio, local and events variants,
        /// and each drawer that paints into them. </summary>
        [Serializable]
        public class TimelineGroup
        {
            [SerializeField] private BaseTimelineView.Config _config = BaseTimelineView.Config.Default;
            public BaseTimelineView.Config Config => _config;

            // EDGE AUTOSCROLL, the three numbers behind "drag a clip to the edge and the view
            // follows". Plain fields on this class rather than members of a *Drawer.Config
            // struct, for the reason SnapThresholdPx's own note gives: a struct has no field
            // initializers, so a member added to one reads back as 0 out of every asset that
            // was serialized before it - which here would be an autoscroll that silently does
            // nothing. A field on a [Serializable] CLASS keeps its initializer when the YAML
            // has no key for it.
            //
            // The band is sized for a FINGER, not a cursor: it is the same trade the long-press
            // pair and the edge handle make, and an author who overshoots it simply scrolls
            // faster. The delay is what stops an ordinary drag that ends near the edge from
            // running away; a marquee passes zero for it, the box being cheap to redraw.

            [SerializeField] private float _edgeScrollBandPx = 48f;

            /// <summary> How far in from a viewport edge a drag starts pulling the view. </summary>
            public float EdgeScrollBandPx => _edgeScrollBandPx;

            [SerializeField] private float _edgeScrollSpeedPx = 900f;

            /// <summary> How fast it pulls, on-screen pixels per second, at the very edge. </summary>
            public float EdgeScrollSpeedPx => _edgeScrollSpeedPx;

            [SerializeField] private float _edgeScrollDelaySeconds = 0.3f;

            /// <summary> How long a dragged item has to be held in the band before it engages. </summary>
            public float EdgeScrollDelaySeconds => _edgeScrollDelaySeconds;

            // LevelTimelineView's Layer-range floor/ceiling shown before real level data arrives (and
            // the floor/ceiling real data still expands to fit, see LevelTimelineView.
            // RebuildFromLevelState) - separate from Config.defaultMinLane/defaultMaxLane (that
            // struct's own generic scratch bounds, still used as-is by other lane-based timelines
            // like EventsConfig, whose lanes aren't Layer values at all).
            [SerializeField] private int _defaultMinLayer;
            public int DefaultMinLayer => _defaultMinLayer;

            [SerializeField] private int _defaultMaxLayer = 10;
            public int DefaultMaxLayer => _defaultMaxLayer;

            [SerializeField] private FrameLinesDrawer.Config _frameLines = FrameLinesDrawer.Config.Default;
            public FrameLinesDrawer.Config FrameLines => _frameLines;

            [SerializeField] private FrameTextDrawer.Config _frameText = FrameTextDrawer.Config.Default;
            public FrameTextDrawer.Config FrameText => _frameText;

            [SerializeField] private LaneTextDrawer.Config _laneText = LaneTextDrawer.Config.Default;
            public LaneTextDrawer.Config LaneText => _laneText;

            // Boundaries: one line at every Layer row's edge (including the two outer edges) -
            // separates rows in LevelTimelineView.
            [SerializeField] private LaneLinesDrawer.Config _laneLines = LaneLinesDrawer.Config.DefaultBoundaries;
            public LaneLinesDrawer.Config LaneLines => _laneLines;

            [SerializeField] private TimelineItemsDrawer.Config _items = TimelineItemsDrawer.Config.Default;
            public TimelineItemsDrawer.Config Items => _items;

            [SerializeField] private TimeArrowDrawer.Config _timeArrow = TimeArrowDrawer.Config.Default;
            public TimeArrowDrawer.Config TimeArrow => _timeArrow;

            // Shared by the Level/Audio/Local timelines - a marker is level-global, so it looks the
            // same wherever it is drawn. A WHOLE new Config field (unlike a field added inside an
            // existing one) is absent from an already-serialized asset, so Unity keeps this
            // initializer - nothing has to be set by hand for the drawer to work.
            [SerializeField] private MarkersDrawer.Config _markers = MarkersDrawer.Config.Default;
            public MarkersDrawer.Config Markers => _markers;

            // Shared by the same three timelines and for the same reason: the beat grid is
            // level-global.
            [SerializeField] private BeatGridDrawer.Config _beatGrid = BeatGridDrawer.Config.Default;
            public BeatGridDrawer.Config BeatGrid => _beatGrid;

            // THE LOOK ONLY - every timeline asks for it WithGrid(its own pixelsPerFrame, its own
            // laneHeight), since a box drawn on a different grid from the clips it catches is worse
            // than no box (the Local tab's own history, above, is what that looks like). A WHOLE new
            // Config field is absent from the already-serialized asset, so Unity keeps this
            // initializer - which is the only reason a colour here is not read back as transparent
            // black.
            [SerializeField] private TimelineMarqueeDrawer.Config _marquee = TimelineMarqueeDrawer.Config.Default;
            public TimelineMarqueeDrawer.Config Marquee => _marquee;

            // LevelTimelineView clip tint for an object that came from a placed PrefabObject instance
            // (the placement itself, or one of its materialized children) - see LevelTimelineView.
            // RebuildFromLevelState/ITimelineItemsSource.GetItemTint.
            [SerializeField] private Color _prefabItemTintColor = new(0.55f, 0.35f, 0.85f, 0.85f);
            public Color PrefabItemTintColor => _prefabItemTintColor;

            // The snap radius and the clip's edge grab zone were the last two plain fields down here,
            // deliberately outside the *Drawer.Config structs so that adding one could not read back
            // as zero out of an existing asset. Both are the author's now
            // (UserSettings.GameEditor.Timeline), which answers the same worry a different way: a
            // JSON key that is absent leaves the constructor's default in place rather than a zero.

            // Taller than this group's own laneHeight (24f) so a waveform has room to read -
            // AudioTimelineView builds its own copy of every laneHeight-bearing Config
            // (Config/Items/LaneLines/LaneText) from this single value, so scroll content sizing and
            // every drawer stay in agreement.
            [SerializeField] private float _audioLaneHeight = 64f;
            public float AudioLaneHeight => _audioLaneHeight;

            // Waveform fill color, drawn over a clip's own background - AudioWaveformElement.
            [SerializeField] private Color _audioWaveformColor = new(0.85f, 0.9f, 1f, 0.5f);
            public Color AudioWaveformColor => _audioWaveformColor;

            // ITS OWN BaseTimelineView.Config, for the reason EventsConfig gives about its own - and
            // this one was missing, which is what made the Local tab unreadable. ConfigData.laneHeight
            // is what SIZES the scroll content, while the three drawer configs below are what DRAW the
            // lanes, so a Local tab reading the shared Config (24) while its drawers said 16 had every
            // row drawn at two thirds of the space reserved for it - and the lane label's font, which
            // is derived from the lane height (LaneTextDrawer.FontHeightRatio), came out at ten pixels
            // against Events' sixteen. One number per timeline is what keeps those three in agreement.
            [SerializeField]
            private BaseTimelineView.Config _localConfig = new(0.001f, 16f, 0.04f, 0.01f, 10f, 20f, 26f);

            public BaseTimelineView.Config LocalConfig => _localConfig;

            // allowVerticalDrag: false - lanes here are field tracks (Position/Rotation/...), not
            // something a keyframe can be dragged between, so dragging a point only ever changes Frame.
            [SerializeField] private TimelineItemsDrawer.Config _localItems = new(null, 20f, 26f, 200f, 32, false);

            public TimelineItemsDrawer.Config LocalItems => _localItems;

            [SerializeField] private LaneTextDrawer.Config _localLaneText = new(null, 26f, 200f, 16);
            public LaneTextDrawer.Config LocalLaneText => _localLaneText;

            // Centered: one line through the middle of each field track row in LocalTimelineView.
            [SerializeField] private LaneLinesDrawer.Config _localLaneLines =
                new(26f, 200f, 16, LaneLinesDrawer.LineMode.Centered);

            public LaneLinesDrawer.Config LocalLaneLines => _localLaneLines;

            // Own BaseTimelineView.Config (not the shared Config above) so ConfigData.laneHeight
            // always matches the drawer configs below - EventsTimelineView has far more lanes
            // (every GameEvents/CameraEvents/PostProcessingEvents/PlayerEvents track, plus one
            // group-header/spacer lane per group) than Global/Local, so a smaller laneHeight keeps
            // the whole set reasonably scannable.
            [SerializeField]
            private BaseTimelineView.Config _eventsConfig = new(0.001f, 16f, 0.04f, 0.01f, 10f, 20f, 18f);

            public BaseTimelineView.Config EventsConfig => _eventsConfig;

            // allowVerticalDrag: false - lanes here are level-global tracks (CameraPosition/Marker/
            // Bloom/...), not something a keyframe can be dragged between, so dragging a point only
            // ever changes Frame (via the OpXxx family in LevelKeyOperationTypes, same idea as
            // LocalItems for object-bound tracks).
            [SerializeField]
            private TimelineItemsDrawer.Config _eventsItems = new(null, 20f, 18f, 200f, 64, false, true);

            public TimelineItemsDrawer.Config EventsItems => _eventsItems;

            // headerTemplate should be assigned to TimelineLaneGroupText.uxml in the Inspector - a
            // visually distinct (bigger/brighter) Label for the group-header/spacer lane's name,
            // pooled separately from the regular per-track template (see LaneTextDrawer.Config).
            [SerializeField] private LaneTextDrawer.Config _eventsLaneText = new(null, null, 18f, 200f, 32);
            public LaneTextDrawer.Config EventsLaneText => _eventsLaneText;

            // Centered: one line through the middle of each track row - group-header/spacer rows get
            // no line at all (LaneLinesDrawer skips any lane EventsTimelineView.IsHeaderLane reports
            // true for).
            [SerializeField] private LaneLinesDrawer.Config _eventsLaneLines =
                new(18f, 200f, 32, LaneLinesDrawer.LineMode.Centered);

            public LaneLinesDrawer.Config EventsLaneLines => _eventsLaneLines;
        }

        /// <summary> Numbers the inspector's generic field rows read. </summary>
        [Serializable]
        public class InspectorGroup
        {
            // Widest interval a BoundedFieldRow still draws a slider for. Above it the row is a
            // number field alone: at +-10000 (Position) one pixel of slider travel is tens of units,
            // so the control stops being an imprecise editor and becomes a wrong one. The default
            // lets Layer (+-1000, i.e. span 2000) and Framerate (1..1000) keep a slider while
            // Position and the generic +-1e6 range do not - move it and that boundary moves with it.
            [SerializeField] private float _maxSliderSpan = 2000f;
            public float MaxSliderSpan => _maxSliderSpan;
        }

        /// <summary> Everything the editor draws INTO the level as inframe objects: marching ants,
        /// the camera outline, the grid and the collider view. </summary>
        [Serializable]
        public class WorldGroup
        {
            [SerializeField] private float4 _marchingLineColorA = color.black;
            public float4 MarchingLineColorA => _marchingLineColorA;

            [SerializeField] private float4 _marchingLineColorB = color.white;
            public float4 MarchingLineColorB => _marchingLineColorB;

            /// <summary> Dash cells crawled per second. </summary>
            [SerializeField] private float _marchingLineSpeed = 1.5f;

            public float MarchingLineSpeed => _marchingLineSpeed;

            [SerializeField] private int _marchingLinePoolCapacity = 128;
            public int MarchingLinePoolCapacity => _marchingLinePoolCapacity;

            [SerializeField] private float _inframeCameraLineThickness = 0.25f;
            public float InframeCameraLineThickness => _inframeCameraLineThickness;

            [SerializeField] private float _inframeCameraLineStepLength = 0.5f;
            public float InframeCameraLineStepLength => _inframeCameraLineStepLength;

            // Viewport grid (GridOverlayService). Neither the cell SIZE nor the line OPACITY is here
            // - both are the author's own preferences and live in GameEditorSettings, where they can
            // be changed from inside the game. What is left is the tuning nobody edits per session.

            /// <summary> Line thickness at the default zoom, scaled with the camera exactly as a
            /// gizmo handle is - a grid line thickening as the author zooms in reads as content. </summary>
            [SerializeField] private float _gridLineThickness = 0.03f;

            public float GridLineThickness => _gridLineThickness;

            // Past this the cells are thinner than a pixel and the grid is a flat fill, so it stops
            // being drawn entirely rather than being thinned out - see GridMath's own header.

            /// <summary> Most lines drawn on ONE axis before the grid switches itself off. </summary>
            [SerializeField] private int _gridMaxLinesPerAxis = 512;

            public int GridMaxLinesPerAxis => _gridMaxLinesPerAxis;

            // The collider overlays' two fill OPACITIES are the author's own and live in
            // UserSettings.GameEditor.Selection. Their HUE never was authored anywhere: a hitbox
            // reads as one thing regardless of taste, so it stays a constant in ColliderOverlayMath.
            // What is left here is the cap below, which is a contract rather than a preference.
            //
            // The number is bounded by ResourceSettings.InframeCapacity (512), not by taste: that is
            // the per-frame reserve PlayerService.EnsureLevelCapacity adds for every inframe object
            // the editor draws, and it is shared with the marching-ants dashes, the gizmo handles and
            // the grid. Overflowing it drops objects out of the frame index space silently
            // (BuildIdsJob), which is the one outcome a collider view must never produce. Half the
            // reserve leaves the other overlays theirs; raising this means raising InframeCapacity
            // with it.

            /// <summary> Colliders the global view draws before it switches itself off - the same
            /// call GridMaxLinesPerAxis makes, and for the same reason: silently drawing some of
            /// them reads as "these are all of them". </summary>
            [SerializeField] private int _colliderViewMaxObjects = DefaultColliderViewMaxObjects;

            private const int DefaultColliderViewMaxObjects = 256;

            public int ColliderViewMaxObjects
                => _colliderViewMaxObjects > 0 ? _colliderViewMaxObjects : DefaultColliderViewMaxObjects;

            // Both numbers are ON-SCREEN ones, stated at CameraDragViewportSettings.DefaultSize:
            // InframeSelectionService multiplies them by the camera's zoom and divides the selected
            // object's own scale back out, so what they describe is a width in the viewport rather
            // than a width in the level (see that service's own header). They are also bigger than
            // the ones they replaced for exactly that reason - the old value had to stay thin enough
            // not to swallow an object the author had zoomed in on, a compromise a screen-anchored
            // weight no longer has to make.

            /// <summary> Selection border weight, ~1/125 of the viewport height at the default zoom. </summary>
            [SerializeField] private float _inframeSelectionLineThickness = 0.08f;

            public float InframeSelectionLineThickness => _inframeSelectionLineThickness;

            /// <summary> One dash cell of that border, kept at 5x its thickness so the ants read as
            /// ants rather than as a dotted or a solid line. </summary>
            [SerializeField] private float _inframeSelectionLineStepLength = 0.4f;

            public float InframeSelectionLineStepLength => _inframeSelectionLineStepLength;
        }

        /// <summary> The composite-shape editor's canvas. </summary>
        [Serializable]
        public class ShapeEditorGroup
        {
            [SerializeField] private float _pointHandleRadius = 6f;
            public float PointHandleRadius => _pointHandleRadius;

            [SerializeField] private Color _dimColor = new(0.6f, 0.6f, 0.6f, 1f);
            public Color DimColor => _dimColor;

            [SerializeField] private Color _selectedColor = new(1f, 0.85f, 0.2f, 1f);
            public Color SelectedColor => _selectedColor;

            [SerializeField] private Color _edgeColor = new(0.8f, 0.8f, 0.85f, 1f);
            public Color EdgeColor => _edgeColor;

            [SerializeField] private Color _triangleFillColor = new(0.35f, 0.55f, 1f, 0.28f);
            public Color TriangleFillColor => _triangleFillColor;

            // Anything the Save pipeline is about to drop or repair - a point connected to nothing,
            // an edge closing no triangle - is drawn in this colour while editing. It never blocks:
            // the author sees what will happen, the code does the work.
            [SerializeField] private Color _invalidColor = new(0.95f, 0.35f, 0.3f, 1f);
            public Color InvalidColor => _invalidColor;

            // Grid a dragged point snaps to, in the shape's own [-0.5, 0.5] space. 0 disables snapping.
            [SerializeField] private float _gridSnapStep = 0.05f;
            public float GridSnapStep => _gridSnapStep;

            // Used by read-only shape previews (InspectorShapeView's shape/collision previews,
            // ShapeSelectorView's grid cells) - a light fill so tiny triangles stay legible, with
            // DimColor reused for the outline to match the full editor's look.
            [SerializeField] private Color _previewFillColor = new(0.6f, 0.6f, 0.6f, 0.35f);
            public Color PreviewFillColor => _previewFillColor;
        }

        /// <summary> The texture/shape/theme picker grids. </summary>
        [Serializable]
        public class SelectorsGroup
        {
            // Border drawn around a TextureSelectorView/ShapeSelectorView cell matching the object's
            // currently assigned id - only shown when that id actually exists in the grid.
            [SerializeField] private Color _currentColor = new(1f, 0.85f, 0.2f, 1f);
            public Color CurrentColor => _currentColor;

            [SerializeField] private float _currentBorderWidth = 3f;
            public float CurrentBorderWidth => _currentBorderWidth;
        }

        /// <summary> The curve and gradient canvases. </summary>
        [Serializable]
        public class CurvesGroup
        {
            // CurveEditCanvas (key point handles) and GradientEditCanvas (color/alpha stop handles)
            // share this colour pair - both are the same "draggable point on a Painter2D canvas" shape.
            [SerializeField] private float _pointHandleRadius = 6f;
            public float PointHandleRadius => _pointHandleRadius;

            [SerializeField] private Color _pointColor = new(0.6f, 0.6f, 0.6f, 1f);
            public Color PointColor => _pointColor;

            [SerializeField] private Color _selectedPointColor = new(1f, 0.85f, 0.2f, 1f);
            public Color SelectedPointColor => _selectedPointColor;

            [SerializeField] private Color _lineColor = new(0.35f, 0.75f, 1f, 1f);
            public Color LineColor => _lineColor;

            [SerializeField] private float _lineWidth = 2f;
            public float LineWidth => _lineWidth;

            [SerializeField] private float _gradientBarHeight = 40f;
            public float GradientBarHeight => _gradientBarHeight;

            [SerializeField] private float _gradientStopHandleRadius = 6f;
            public float GradientStopHandleRadius => _gradientStopHandleRadius;
        }

        /// <summary> The viewport's drag handles. How BIG they are drawn is the author's
        /// (UserSettings.GameEditor.Gizmos.Scale); everything here is their look and their
        /// generosity. </summary>
        [Serializable]
        public class GizmosGroup
        {
            // Matches Unity's own convention: X = red, Y = green, rotation/Z = blue.
            [SerializeField] private Color _axisXColor = new(0.85f, 0.25f, 0.25f, 1f);
            public Color AxisXColor => _axisXColor;

            [SerializeField] private Color _axisYColor = new(0.35f, 0.85f, 0.35f, 1f);
            public Color AxisYColor => _axisYColor;

            [SerializeField] private Color _rotationColor = new(0.35f, 0.55f, 1f, 1f);
            public Color RotationColor => _rotationColor;

            // Position/Scale/Size's uniform-drag center handle.
            [SerializeField] private Color _centerColor = new(1f, 1f, 1f, 0.35f);
            public Color CenterColor => _centerColor;

            // Anchors mode overrides the axis/center colors above entirely with these two, per point -
            // AnchorMin's whole handle (shaft/head/center) is one flat color, AnchorMax's is the
            // other, so the two points read as distinct even though they're the same shape.
            [SerializeField] private Color _anchorMinColor = new(0.3f, 0.8f, 0.9f, 1f);
            public Color AnchorMinColor => _anchorMinColor;

            [SerializeField] private Color _anchorMaxColor = new(0.95f, 0.55f, 0.15f, 1f);
            public Color AnchorMaxColor => _anchorMaxColor;

            // Reserved for future gradient-based gizmo coloring - not wired to a specific visual yet.
            [SerializeField] private Gradient _reserveGradient;
            public Gradient ReserveGradient => _reserveGradient;

            [SerializeField] private GizmosOverlayService.Config _snapConfig = GizmosOverlayService.Config.Default;
            public GizmosOverlayService.Config SnapConfig => _snapConfig;

            // Hit-test-only margins (shaft grab width, arrow tip reach, real-collider inflate) - see
            // GizmosInputService.HitTestConfig's own field comments. Purely how generous clicking is;
            // never affects the rendered gizmo shapes themselves.
            [SerializeField]
            private GizmosInputService.HitTestConfig _hitTestConfig = GizmosInputService.HitTestConfig.Default;

            public GizmosInputService.HitTestConfig HitTestConfig => _hitTestConfig;
        }

        // A REFERENCE, not a copy of the table: where a licence can be read is its own asset
        // (`LicenseInfoSettings`, in the GameEditor layer beside the view that shows it), and this
        // is only how the screens that build a licence field reach it. Kept at the root rather than
        // in a group because it is another ASSET, not a bag of numbers - and kept on this asset at
        // all rather than registered in the scope because every consumer already takes this one.
        [SerializeField] private LicenseInfoSettings _licenseInfo;
        public LicenseInfoSettings LicenseInfo => _licenseInfo;

        // Every group is constructed rather than left null, so a brand-new asset is usable the moment
        // it exists and no consumer has to null-check a group it was handed.
        [SerializeField] private SearchGroup _search = new();
        public SearchGroup Search => _search;

        [SerializeField] private PanelsGroup _panels = new();
        public PanelsGroup Panels => _panels;

        [SerializeField] private TemplatesGroup _templates = new();
        public TemplatesGroup Templates => _templates;

        [SerializeField] private IconsGroup _icons = new();
        public IconsGroup Icons => _icons;

        [SerializeField] private ConsoleGroup _console = new();
        public ConsoleGroup Console => _console;

        [SerializeField] private TimelineGroup _timeline = new();
        public TimelineGroup Timeline => _timeline;

        [SerializeField] private InspectorGroup _inspector = new();
        public InspectorGroup Inspector => _inspector;

        [SerializeField] private WorldGroup _world = new();
        public WorldGroup World => _world;

        [SerializeField] private ShapeEditorGroup _shapeEditor = new();
        public ShapeEditorGroup ShapeEditor => _shapeEditor;

        [SerializeField] private SelectorsGroup _selectors = new();
        public SelectorsGroup Selectors => _selectors;

        [SerializeField] private CurvesGroup _curves = new();
        public CurvesGroup Curves => _curves;

        [SerializeField] private GizmosGroup _gizmos = new();
        public GizmosGroup Gizmos => _gizmos;
    }
}