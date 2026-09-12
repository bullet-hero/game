using BH.GamePlayer.Bots.Reflex;
using BH.GamePlayer.Utils;
using BH.SDK;
using BH.Shared;
using BH.SDK.Transforms;
using Unity.Mathematics;

namespace BH.Services.GameEditor.Utils
{
    /// <summary>
    /// The arithmetic behind the bot's debug overlays - kept out of the service so it is testable
    /// without a LevelState, exactly as <see cref="ColliderOverlayMath"/> and GridMath are.
    ///
    /// It reads clearance and answers with a colour, which is the only interesting decision here: the
    /// grid has to be legible as a FIELD rather than as a set of cells, so the ramp runs red at zero
    /// clearance through to fully transparent at the influence radius. A cell the bot considers safe
    /// therefore draws nothing at all, and what an author sees is exactly the shape of the danger.
    /// </summary>
    public static class ReflexDebugOverlayMath
    {
        /// <summary> Danger, i.e. no clearance at all. </summary>
        private static readonly float3 DangerHue = new(1f, 0.15f, 0.1f);

        /// <summary> Clearance the bot has, but not much of it. </summary>
        private static readonly float3 CautionHue = new(1f, 0.85f, 0.2f);

        /// <summary> Where the bot is heading. </summary>
        private static readonly float4 TargetColor = new(0.3f, 1f, 0.5f, 0.9f);

        /// <summary> How far it believes it can walk. </summary>
        private static readonly float4 WalkReachColor = new(0.4f, 0.8f, 1f, 0.35f);

        /// <summary> How far it believes it can get by spending the dash. </summary>
        private static readonly float4 DashReachColor = new(0.8f, 0.5f, 1f, 0.3f);

        /// <summary> Loudest a grid cell is ever drawn. The grid sits over level content the author is
        /// looking at, so it stays a wash rather than a paint. </summary>
        public const float MaxCellOpacity = 0.55f;

        /// <summary> How wide a reach ring is drawn, as a fraction of its own radius. </summary>
        public const float ReachRingThickness = 0.03f;

        /// <summary> Diameter of the target marker, in world units. </summary>
        public const float TargetMarkerSize = 0.35f;

        // Negative clearance is not "more red than red" - it means the bot expects to be hit there,
        // and every such cell reads the same. Saturating rather than continuing the ramp keeps the
        // deep interior of a big collider from drowning out the boundary, which is the part an author
        // is actually reading.

        /// <summary> The colour one grid cell draws with, or alpha 0 when it is clear enough to say
        /// nothing. </summary>
        public static float4 ResolveCellColor(float clearance, float influenceRadius, float opacity)
        {
            if (influenceRadius <= 0f) return float4.zero;

            var t = math.saturate(clearance / influenceRadius);
            if (t >= 1f) return float4.zero;

            var hue = math.lerp(DangerHue, CautionHue, t);
            var alpha = math.saturate(opacity) * MaxCellOpacity * (1f - t);
            return new float4(hue.x, hue.y, hue.z, alpha);
        }

        public static float4 TargetMarkerColor => TargetColor;
        public static float4 WalkRingColor => WalkReachColor;
        public static float4 DashRingColor => DashReachColor;

        /// <summary> The transform one grid cell draws with: a quad covering exactly its own cell of
        /// the camera the grid was resolved against. </summary>
        public static RectTransform2D BuildCellTransform(int2 cell, int2 resolution,
            in RectTransform2D camera, float layer)
        {
            var centre = ReflexMath.UvToWorld(ReflexMath.CellCentreUv(cell, resolution), camera);
            var size = math.abs(camera.FullSize) / resolution;

            return new RectTransform2D(centre, layer, camera.rotation, size, defaults.scale,
                defaults.anchor_min, defaults.anchor_max, defaults.pivot);
        }

        /// <summary> The transform for a small marker centred on a world point. </summary>
        public static RectTransform2D BuildMarkerTransform(float2 position, float size, float layer)
            => new(position, layer, defaults.rotation, new float2(size, size), defaults.scale,
                defaults.anchor_min, defaults.anchor_max, defaults.pivot);

        /// <summary> The transform for a reach ring of a given radius. Drawn as a ring preset, so the
        /// square that carries it is the ring's own diameter. </summary>
        public static RectTransform2D BuildRingTransform(float2 centre, float radius, float layer)
            => BuildMarkerTransform(centre, math.max(radius, 0f) * 2f, layer);
    }
}
