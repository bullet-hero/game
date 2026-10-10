using BH.SDK.Transforms;
using Unity.Mathematics;

namespace BH.GamePlayer.Bots.Reflex.Models
{
    // uv_0 -> world and world -> uv_k are both AFFINE, so one 2x2 plus a translation is composed once
    // per slot instead of a world transform per (cell, slot) pair. The camera moves between slots: a
    // cached slot was rasterized against ITS OWN camera, never the current one.

    /// <summary>
    /// Where one ring slot's grid lives and how to reach it from the head slot's uv space.
    /// </summary>
    public readonly struct ReflexSlotMap
    {
        /// <summary> Index of this slot's first cell inside the ring's flat cell array. </summary>
        public readonly int Base;

        /// <summary> Linear half of uv_head -> uv_thisSlot. </summary>
        public readonly float2x2 M;

        /// <summary> Translation half of uv_head -> uv_thisSlot. </summary>
        public readonly float2 T;

        /// <summary> This slot's own camera size, so the edge term resolves in world units. </summary>
        public readonly float2 CameraFullSize;

        /// <summary> What a fully decayed slot is forgiven, in world units - (1 - weight) * radius.
        /// Added rather than divided by, so a cell exactly touching a far collider is credited with
        /// clearance instead of collapsing to zero like every other far cell. </summary>
        public readonly float Slack;

        public ReflexSlotMap(int slotBase, float2x2 m, float2 t, float2 cameraFullSize, float slack)
        {
            Base = slotBase;
            M = m;
            T = t;
            CameraFullSize = cameraFullSize;
            Slack = slack;
        }

        /// <summary> The identity map, for the head slot - it is sampled in its own space. </summary>
        public static ReflexSlotMap Head(in RectTransform2D camera, int slotBase)
            => new(slotBase, float2x2.identity, float2.zero, camera.FullSize, 0f);
    }
}
