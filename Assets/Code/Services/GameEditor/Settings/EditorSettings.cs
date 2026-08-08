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
    public enum AngleDisplayUnit { Radians, Degrees }

    [CreateAssetMenu(menuName = "Game/ServicesEditor/" + nameof(EditorSettings),
        fileName = nameof(EditorSettings))]
    public class EditorSettings : ScriptableObject
    {
        [field: Header("UI")]
        [field: SerializeField] public float DirtyFieldDelay { get; private set; } = 1f;
        [field: SerializeField] public VisualTreeAsset LevelPreviewTemplate { get; private set; }
        [field: SerializeField] public float LeftWidthPercent { get; private set; } = 25f;
        [field: SerializeField] public float RightWidthPercent { get; private set; } = 25f;
        [field: SerializeField] public float BottomHeightPercent { get; private set; } = 50f;
        [field: SerializeField] public Texture2D PlayEnable { get; private set; }
        [field: SerializeField] public Texture2D PlayDisable { get; private set; }
        // Shown when EditorAudioMuteService.Muted is true/false respectively - see the
        // "editor-mute" button in EditorView.
        [field: SerializeField] public Texture2D EditorMuteEnable { get; private set; }
        [field: SerializeField] public Texture2D EditorMuteDisable { get; private set; }
        [field: SerializeField] public VisualTreeAsset ConsoleMessageTemplate { get; private set; }
        [field: SerializeField] public VisualTreeAsset ParentSelectorItemTemplate { get; private set; }
        [field: SerializeField] public VisualTreeAsset LevelResourceItemTemplate { get; private set; }
        [field: SerializeField] public VisualTreeAsset AuthorItemTemplate { get; private set; }
        [field: SerializeField] public VisualTreeAsset SourceItemTemplate { get; private set; }
        [field: SerializeField] public VisualTreeAsset LevelColliderItemTemplate { get; private set; }
        [field: SerializeField] public VisualTreeAsset LevelThemeItemTemplate { get; private set; }
        [field: SerializeField] public VisualTreeAsset LevelEffectItemTemplate { get; private set; }
        [field: SerializeField] public VisualTreeAsset ThemeLibraryItemTemplate { get; private set; }
        [field: SerializeField] public VisualTreeAsset EffectLibraryItemTemplate { get; private set; }
        [field: SerializeField] public VisualTreeAsset ColliderLibraryItemTemplate { get; private set; }
        // NEW fields - null until the author assigns Assets/UI Toolkit/UXML/Utils/LevelPrefabItem.uxml
        // and PrefabLibraryItem.uxml to these two slots in the Inspector (a brand-new SerializeField
        // on an already-serialized asset picks up this C# default of null, not a resized-array
        // situation like ObjectTypeLogos - but a null VisualTreeAsset still needs to be assigned
        // manually, ListView.MakeItem would otherwise instantiate nothing).
        [field: SerializeField] public VisualTreeAsset LevelPrefabItemTemplate { get; private set; }
        [field: SerializeField] public VisualTreeAsset PrefabLibraryItemTemplate { get; private set; }
        // NEW field - null until the author assigns Assets/UI Toolkit/UXML/Utils/ModificationItem.uxml
        // to this slot in the Inspector, same caveat as LevelPrefabItemTemplate/PrefabLibraryItemTemplate
        // above. Used by InspectorPrefabView's per-row Modifications list ("text" Label + "delete" Button).
        [field: SerializeField] public VisualTreeAsset ModificationItemTemplate { get; private set; }
        // Assets/UI Toolkit/UXML/Utils/RuleIssueItem.uxml - one row of the Level Settings "Rules"
        // tab's findings list ("rule-key"/"rule-path"/"rule-value" Labels + a "rule-fix" Button),
        // same assign-it-in-the-Inspector caveat as the three slots above.
        [field: SerializeField] public VisualTreeAsset RuleIssueItemTemplate { get; private set; }
        [field: SerializeField] public float ConsoleMessageExistTime { get; private set; } = 3f;
        
        [field: SerializeField] public Texture[] FrameHierarchyElementIcons { get; private set; } = new Texture[4];
        [field: SerializeField] public Texture2D VisibleEnable { get; private set; }
        [field: SerializeField] public Texture2D VisibleDisable { get; private set; }
        [field: SerializeField] public Texture2D CollisionEnable { get; private set; }
        [field: SerializeField] public Texture2D CollisionDisable { get; private set; }
        
        // FrameHierarchyType - IMPORTANT: bumped from 10 to 11 (added PrefabObject) - an ALREADY
        // SERIALIZED EditorSettings.asset keeps its old 10-element array until the author manually
        // resizes it to 11 in the Inspector and assigns a logo for the new PrefabObject slot, or
        // FrameHierarchyView throws IndexOutOfRangeException the moment a PrefabObject placement
        // appears in a level.
        [field: SerializeField] public Texture2D[] ObjectTypeLogos { get; private set; } = new Texture2D[11];

        [field: Header("Timeline")]
        [field: SerializeField] public BaseTimelineView.Config TimelineConfig { get; private set; } = BaseTimelineView.Config.Default;
        // LevelTimelineView's Layer-range floor/ceiling shown before real level data arrives (and
        // the floor/ceiling real data still expands to fit, see LevelTimelineView.
        // RebuildFromLevelState) - separate from TimelineConfig.defaultMinLane/defaultMaxLane
        // (that struct's own generic scratch bounds, still used as-is by other lane-based
        // timelines like EventsTimelineConfig, whose lanes aren't Layer values at all).
        [field: SerializeField] public int DefaultMinLayer { get; private set; } = 0;
        [field: SerializeField] public int DefaultMaxLayer { get; private set; } = 10;
        [field: SerializeField] public FrameLinesDrawer.Config FrameLinesDrawerConfig { get; private set; } = FrameLinesDrawer.Config.Default;
        [field: SerializeField] public FrameTextDrawer.Config FrameTextDrawerConfig { get; private set; } = FrameTextDrawer.Config.Default;
        [field: SerializeField] public LaneTextDrawer.Config LaneTextDrawerConfig { get; private set; } = LaneTextDrawer.Config.Default;
        // Boundaries: one line at every Layer row's edge (including the two outer edges) - separates rows in LevelTimelineView.
        [field: SerializeField] public LaneLinesDrawer.Config LaneLinesDrawerConfig { get; private set; } = LaneLinesDrawer.Config.DefaultBoundaries;
        [field: SerializeField] public TimelineItemsDrawer.Config TimelineItemsDrawerConfig { get; private set; } = TimelineItemsDrawer.Config.Default;
        [field: SerializeField] public TimeArrowDrawer.Config TimeArrowDrawerConfig { get; private set; } = TimeArrowDrawer.Config.Default;
        // LevelTimelineView clip tint for an object that came from a placed PrefabObject instance
        // (the placement itself, or one of its materialized children) - see LevelTimelineView.
        // RebuildFromLevelState/ITimelineItemsSource.GetItemTint.
        [field: SerializeField] public Color PrefabItemTintColor { get; private set; } = new(0.55f, 0.35f, 0.85f, 0.85f);

        [field: Header("Audio Timeline")]
        // Taller than the shared Timeline section's laneHeight (24f) so a waveform has room to
        // read - AudioTimelineView builds its own copy of every laneHeight-bearing Config
        // (TimelineConfig/TimelineItemsDrawerConfig/LaneLinesDrawerConfig/LaneTextDrawerConfig)
        // from this single value, so scroll content sizing and every drawer stay in agreement.
        [field: SerializeField] public float AudioLaneHeight { get; private set; } = 64f;
        // Waveform fill color, drawn over a clip's own background - AudioWaveformElement.
        [field: SerializeField] public Color AudioWaveformColor { get; private set; } = new(0.85f, 0.9f, 1f, 0.5f);

        [field: Header("Local Timeline")]
        // allowVerticalDrag: false - lanes here are field tracks (Position/Rotation/...), not
        // something a keyframe can be dragged between, so dragging a point only ever changes Frame.
        [field: SerializeField] public TimelineItemsDrawer.Config LocalTimelineItemsDrawerConfig { get; private set; } = new(null, 20f, 16f, 200f, 32, false);
        [field: SerializeField] public LaneTextDrawer.Config LocalLaneTextDrawerConfig { get; private set; } = new(null, 16f, 200f, 16);
        // Centered: one line through the middle of each field track row in LocalTimelineView.
        [field: SerializeField] public LaneLinesDrawer.Config LocalLaneLinesDrawerConfig { get; private set; } = new(16f, 200f, 16, LaneLinesDrawer.LineMode.Centered);

        [field: Header("Events Timeline")]
        // Own BaseTimelineView.Config (not the shared TimelineConfig) so ConfigData.laneHeight
        // always matches the drawer configs below - EventsTimelineView has far more lanes
        // (every GameEvents/CameraEvents/PostProcessingEvents/PlayerEvents track, plus one
        // group-header/spacer lane per group) than Global/Local, so a smaller laneHeight keeps
        // the whole set reasonably scannable.
        [field: SerializeField] public BaseTimelineView.Config EventsTimelineConfig { get; private set; } = new(0.1f, 4f, 0.01f, 10f, 20f, 18f);
        // allowVerticalDrag: false - lanes here are level-global tracks (CameraPosition/Marker/
        // Bloom/...), not something a keyframe can be dragged between, so dragging a point only
        // ever changes Frame (via the OpXxx family in LevelKeyOperationTypes, same idea as
        // LocalTimelineItemsDrawerConfig for object-bound tracks).
        [field: SerializeField] public TimelineItemsDrawer.Config EventsTimelineItemsDrawerConfig { get; private set; } = new(null, 20f, 18f, 200f, 64, false, true);
        // headerTemplate should be assigned to TimelineLaneGroupText.uxml in the Inspector - a
        // visually distinct (bigger/brighter) Label for the group-header/spacer lane's name,
        // pooled separately from the regular per-track template (see LaneTextDrawer.Config).
        [field: SerializeField] public LaneTextDrawer.Config EventsLaneTextDrawerConfig { get; private set; } = new(null, null, 18f, 200f, 32);
        // Centered: one line through the middle of each track row - group-header/spacer rows get
        // no line at all (LaneLinesDrawer skips any lane EventsTimelineView.IsHeaderLane reports true for).
        [field: SerializeField] public LaneLinesDrawer.Config EventsLaneLinesDrawerConfig { get; private set; } = new(18f, 200f, 32, LaneLinesDrawer.LineMode.Centered);

        [field: Header("Timeline Loop")]
        [field: SerializeField] public bool GlobalTimeLoop { get; private set; } = true;
        [field: SerializeField] public bool LocalTimeLoop { get; private set; } = true;

        [field: Header("Keyframe Inspector")]
        // Display-only - Rotation keyframes (AngleKey.Angle) are stored/processed in radians
        // everywhere else (jobs, SDK), this only controls what InspectorKeyRotationView shows/
        // accepts, converting at that one boundary (see AngleUnits.ToDisplay/ToRadians).
        [field: SerializeField] public AngleDisplayUnit RotationDisplayUnit { get; private set; } = AngleDisplayUnit.Degrees;
        // Generic Value editors (Assets/UI Toolkit/UXML/Values/*.uxml) - shared across every
        // InspectorKeyXxxView track that happens to use that shape (see BH.GameEditor.Composites.Values).
        [field: SerializeField] public VisualTreeAsset Vector2FieldsTemplate { get; private set; }
        [field: SerializeField] public VisualTreeAsset FloatValueViewTemplate { get; private set; }
        [field: SerializeField] public VisualTreeAsset Vector2ValueViewTemplate { get; private set; }
        [field: SerializeField] public VisualTreeAsset AlignmentValueViewTemplate { get; private set; }
        [field: SerializeField] public VisualTreeAsset AlignmentPresetsViewTemplate { get; private set; }
        [field: SerializeField] public VisualTreeAsset Vector3ValueViewTemplate { get; private set; }
        [field: FormerlySerializedAs("<ColorValueViewTemplate>k__BackingField")]
        [field: SerializeField] public VisualTreeAsset Color4ValueViewTemplate { get; private set; }
        [field: SerializeField] public VisualTreeAsset Color3ValueViewTemplate { get; private set; }
        [field: SerializeField] public VisualTreeAsset ColorWheelViewTemplate { get; private set; }
        [field: SerializeField] public VisualTreeAsset AudioEffectSliderTemplate { get; private set; }
        [field: SerializeField] public VisualTreeAsset AudioEffectToggleTemplate { get; private set; }
        [field: SerializeField] public VisualTreeAsset FrameSpanViewTemplate { get; private set; }

        [field: Header("World")]
        [field: SerializeField] public float4 MarchingLineColorA { get; private set; } = color.black;
        [field: SerializeField] public float4 MarchingLineColorB { get; private set; } = color.white;
        [field: SerializeField] public float MarchingLineSpeed { get; private set; } = 1.5f; // dash cells crawled per second
        [field: SerializeField] public int MarchingLinePoolCapacity { get; private set; } = 128;

        [field: SerializeField] public float InframeCameraLineThickness { get; private set; } = 0.25f;
        [field: SerializeField] public float InframeCameraLineStepLength { get; private set; } = 0.5f;

        [field: SerializeField] public float InframeSelectionLineThickness { get; private set; } = 0.25f;
        [field: SerializeField] public float InframeSelectionLineStepLength { get; private set; } = 0.5f;

        [field: Header("Collider Editor")]
        [field: SerializeField] public float ColliderVertexHandleRadius { get; private set; } = 6f;
        [field: SerializeField] public Color ColliderDimColor { get; private set; } = new(0.6f, 0.6f, 0.6f, 1f);
        [field: SerializeField] public Color ColliderSelectedColor { get; private set; } = new(1f, 0.85f, 0.2f, 1f);

        // Used by read-only collider previews (InspectorTextureView's collision preview,
        // ColliderSelectorView's grid cells) — a light fill so tiny triangles stay legible,
        // ColliderDimColor is reused for the outline to match the full collider editor's look.
        [field: SerializeField] public Color ColliderPreviewFillColor { get; private set; } = new(0.6f, 0.6f, 0.6f, 0.35f);

        [field: Header("Selectors")]
        // Border drawn around a TextureSelectorView/ColliderSelectorView cell matching the
        // object's currently assigned id — only shown when that id actually exists in the grid.
        [field: SerializeField] public Color SelectorCurrentColor { get; private set; } = new(1f, 0.85f, 0.2f, 1f);
        [field: SerializeField] public float SelectorCurrentBorderWidth { get; private set; } = 3f;
        
        // Point1/Point2/Point3 each get a fixed, distinct color (red/green/blue by default) — used
        // both for the canvas vertex handles and the matching coordinate fields/labels in
        // CompositeColliderEditorView, so a vertex is visually traceable to its fields.
        [field: SerializeField] public Color[] ColliderPointColors { get; private set; } =
        {
            new(0.95f, 0.3f, 0.3f, 1f),  // Point1 — red
            new(0.35f, 0.9f, 0.35f, 1f), // Point2 — green
            new(0.35f, 0.55f, 1f, 1f),   // Point3 — blue
        };

        [field: Header("Curve/Gradient Editor")]
        // CurveEditCanvas (key point handles) and GradientEditCanvas (color/alpha stop handles)
        // share this color pair — both are the same "draggable point on a Painter2D canvas" shape.
        [field: SerializeField] public float CurvePointHandleRadius { get; private set; } = 6f;
        [field: SerializeField] public Color CurvePointColor { get; private set; } = new(0.6f, 0.6f, 0.6f, 1f);
        [field: SerializeField] public Color CurveSelectedPointColor { get; private set; } = new(1f, 0.85f, 0.2f, 1f);
        [field: SerializeField] public Color CurveLineColor { get; private set; } = new(0.35f, 0.75f, 1f, 1f);
        [field: SerializeField] public float CurveLineWidth { get; private set; } = 2f;

        [field: SerializeField] public float GradientBarHeight { get; private set; } = 40f;
        [field: SerializeField] public float GradientStopHandleRadius { get; private set; } = 6f;

        [field: Header("Gizmos")]
        // Matches Unity's own convention: X = red, Y = green, rotation/Z = blue.
        [field: SerializeField] public Color GizmoAxisXColor { get; private set; } = new(0.85f, 0.25f, 0.25f, 1f);
        [field: SerializeField] public Color GizmoAxisYColor { get; private set; } = new(0.35f, 0.85f, 0.35f, 1f);
        [field: SerializeField] public Color GizmoRotationColor { get; private set; } = new(0.35f, 0.55f, 1f, 1f);
        // Position/Scale/Size's uniform-drag center handle.
        [field: SerializeField] public Color GizmoCenterColor { get; private set; } = new(1f, 1f, 1f, 0.35f);
        // Anchors mode overrides the axis/center colors above entirely with these two, per point -
        // AnchorMin's whole handle (shaft/head/center) is one flat color, AnchorMax's is the other,
        // so the two points read as distinct even though they're the same shape.
        [field: SerializeField] public Color GizmoAnchorMinColor { get; private set; } = new(0.3f, 0.8f, 0.9f, 1f);
        [field: SerializeField] public Color GizmoAnchorMaxColor { get; private set; } = new(0.95f, 0.55f, 0.15f, 1f);
        // Reserved for future gradient-based gizmo coloring - not wired to a specific visual yet.
        [field: SerializeField] public Gradient GizmoReserveGradient { get; private set; }
        [field: SerializeField] public GizmosOverlayService.Config GizmosSnapConfig { get; private set; } = GizmosOverlayService.Config.Default;
        // Multiplies every gizmo handle's world-space size by (camera.orthographicSize /
        // CameraDragViewportSettings.DefaultSize) * this - keeps handles a roughly constant ON-SCREEN
        // size across zoom levels (1 = today's tuned sizes at the default zoom), same idea as
        // Unity's own move/rotate/scale gizmos staying a fixed screen size regardless of distance.
        [field: SerializeField] public float GizmoScaleModifier { get; private set; } = 1f;
        // Hit-test-only margins (shaft grab width, arrow tip reach, real-collider inflate) - see
        // GizmosInputService.HitTestConfig's own field comments. Purely how generous clicking is;
        // never affects the rendered gizmo shapes themselves.
        [field: SerializeField] public GizmosInputService.HitTestConfig GizmosHitTestConfig { get; private set; } = GizmosInputService.HitTestConfig.Default;
    }
}