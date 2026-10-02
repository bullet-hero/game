using BH.Core;
using BH.GamePlayer;
using BH.SDK.Models.Primitives;
using BH.SDK.Rules;
using BH.Services.GameEditor.Models;
using BH.Services.GameEditor.Settings;
using BH.Services.Root.Utils;
using BH.Services.Shared;
using Unity.Mathematics;

namespace BH.Services.GameEditor.Services
{
    public class InframeCameraRectService : BaseInframeService
    {
        private readonly EditorSettings _editorSettings;
        private readonly MarchingLinesPool _pool;
        private readonly EditorPreviewModeService _preview;

        private MarchingLineChildrenHandle _bottom;
        private MarchingLineChildrenHandle _right;
        private MarchingLineChildrenHandle _top;
        private MarchingLineChildrenHandle _left;

        public InframeCameraRectService(EditorSettings editorSettings, MarchingLinesPool pool,
            GameData gameData, LevelPlayer player, EditorPreviewModeService preview) : base(gameData, player)
        {
            _editorSettings = editorSettings;
            _pool = pool;
            _preview = preview;
        }

        // Kept through the preview key on purpose (see EditorPreviewModeService), but never through a
        // video export: the bounds are an authoring aid, and the export's camera IS those bounds.
        protected override bool Hidden => _preview.IsExporting;


        protected override void Create(ref LevelState levelState)
        {
            var thickness = _editorSettings.World.InframeCameraLineThickness;
            var step = _editorSettings.World.InframeCameraLineStepLength;
            var colorA = _editorSettings.World.MarchingLineColorA;
            var colorB = _editorSettings.World.MarchingLineColorB;

            // Zero-size placeholders - Update() runs every tick from frame 1 onward and
            // immediately replaces these with the real camera bounds, so we don't depend on
            // LevelFrameState being simulated yet here.
            _bottom = _pool.Create(ObjectId.Camera, float2.zero, float2.zero, thickness, step, colorA, colorB, ref levelState);
            _right = _pool.Create(ObjectId.Camera, float2.zero, float2.zero, thickness, step, colorA, colorB, ref levelState);
            // The colours arrive swapped on one of each opposite pair, the same rule the selection
            // border follows - see SelectionBorderMath.Strip.Inverted.
            _top = _pool.Create(ObjectId.Camera, float2.zero, float2.zero, thickness, step, colorB, colorA, ref levelState);
            _left = _pool.Create(ObjectId.Camera, float2.zero, float2.zero, thickness, step, colorB, colorA, ref levelState);
        }
        protected override void Destroy(ref LevelState levelState)
        {
            _pool.Destroy(ref _bottom, ref levelState);
            _pool.Destroy(ref _right, ref levelState);
            _pool.Destroy(ref _top, ref levelState);
            _pool.Destroy(ref _left, ref levelState);
        }
        protected override void Update(ref LevelState levelState, ref LevelFrameState levelFrameState)
        {
            var thickness = _editorSettings.World.InframeCameraLineThickness;
            var step = _editorSettings.World.InframeCameraLineStepLength;
            var colorA = _editorSettings.World.MarchingLineColorA;
            var colorB = _editorSettings.World.MarchingLineColorB;

            var edges = GetEdges(levelFrameState.FrameInstances.CameraTransform.HalfSize, thickness);

            _pool.UpdateTransform(ref _bottom, ObjectId.Camera, edges.bottomA, edges.bottomB, thickness, step, colorA, colorB, ref levelState);
            _pool.UpdateTransform(ref _right, ObjectId.Camera, edges.rightA, edges.rightB, thickness, step, colorA, colorB, ref levelState);
            _pool.UpdateTransform(ref _top, ObjectId.Camera, edges.topA, edges.topB, thickness, step, colorB, colorA, ref levelState);
            _pool.UpdateTransform(ref _left, ObjectId.Camera, edges.leftA, edges.leftB, thickness, step, colorB, colorA, ref levelState);
        }

        private static (float2 bottomA, float2 bottomB, float2 rightA, float2 rightB,
            float2 topA, float2 topB, float2 leftA, float2 leftB) GetEdges(float2 half, float thickness)
        {
            // `outer` pushes each edge's own endpoints a full `thickness` past the camera's actual
            // corner (along the edge's own direction), so the 4 separate strips overlap at the
            // corners instead of leaving square notches. `mid` offsets each edge's centerline
            // (perpendicular to its own direction) by half a thickness, so the whole border sits
            // OUTSIDE the camera bounds instead of straddling it and covering the view's edge.
            var outer = half + thickness;
            var mid = half + thickness * 0.5f;

            return (
                new float2(-outer.x, -mid.y), new float2(outer.x, -mid.y), // bottom
                new float2(mid.x, -outer.y), new float2(mid.x, outer.y), // right
                new float2(outer.x, mid.y), new float2(-outer.x, mid.y), // top
                new float2(-mid.x, outer.y), new float2(-mid.x, -outer.y)); // left
        }
    }
}
