using System;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using BH.Shared.Utils;
using Unity.Entities;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.Jobs;

namespace BH.Shared.Transforms
{
    [Serializable]
    [StructLayout(LayoutKind.Explicit, Size = ByteSize)]
    public struct RectTransform2D : IComponentData
    {
        // size = 64 bytes, elements size = 56 bytes, padding = 8 bytes
        public const int ByteSize = 64;

        [FieldOffset(00)] public float2 position; // anchored position (offset from anchor point)
        [FieldOffset(08)] public float depth; // position z
        [FieldOffset(12)] public float rotation; // radians
        [FieldOffset(16)] public float2 scale; // additional local scale
        [FieldOffset(24)] public float2 size; // logical size of the rect

        [FieldOffset(32)] public float2 anchorMin; // normalized anchor point (0..1), center is (0.5, 0.5)
        [FieldOffset(40)] public float2 anchorMax; // normalized anchor point (0..1), center is (0.5, 0.5)
        [FieldOffset(48)] public float2 pivot; // normalized pivot (0..1), center is (0.5, 0.5)

        public float2 FullSize => size * scale;
        public float2 HalfSize => size * 0.5f;
        public float2 HalfScale => scale * 0.5f;
        public float2 HalfFullSize => FullSize * 0.5f;

        public RectTransform2D(float2 position, float rotation, float2 size, float2 scale)
        {
            this.position = position;
            depth = 0f;
            this.rotation = rotation;
            this.size = size;
            this.scale = scale;
            anchorMin = alignment.center_middle;
            anchorMax = alignment.center_middle;
            pivot = alignment.center_middle;
        }
        public RectTransform2D(float2 position, float depth, float rotation, float2 size, float2 scale)
        {
            this.position = position;
            this.depth = depth;
            this.rotation = rotation;
            this.size = size;
            this.scale = scale;
            anchorMin = alignment.center_middle;
            anchorMax = alignment.center_middle;
            pivot = alignment.center_middle;
        }
        public RectTransform2D(float2 position, float depth, float rotation, float2 size, float2 scale,
            float2 anchorMin, float2 anchorMax, float2 pivot)
        {
            this.position = position;
            this.depth = depth;
            this.rotation = rotation;
            this.size = size;
            this.scale = scale;
            this.anchorMin = anchorMin;
            this.anchorMax = anchorMax;
            this.pivot = pivot;
        }

        public float4x4 GetRootMatrix()
        {
            math.sincos(rotation, out var sin, out var cos);
            float sx = scale.x * size.x, sy = scale.y * size.y;
            float px = pivot.x - 0.5f, py = pivot.y - 0.5f;
            float cosX = cos * sx, sinX = sin * sx;
            float sinY = -sin * sy, cosY = cos * sy;
            var x = position.x - cosX * px - sinY * py;
            var y = position.y - sinX * px - cosY * py;
            var z = depth;

            var trs = new float4x4(
                new float4(cosX, sinX, 0f, 0f),
                new float4(sinY, cosY, 0f, 0f),
                new float4(  0f,   0f, 1f, 0f),
                new float4(   x,    y,  z, 1f)
            );

            return trs;
        }

        public void Apply(RectTransform2D parent)
        {
            rotation += parent.rotation;
            scale *= parent.scale;

            var parentHalfFullSize = parent.HalfFullSize;
            math.sincos(parent.rotation, out var parentSin, out var parentCos);

            size += parent.size * (anchorMax - anchorMin);

            // step 1: parent pivot -> parent center
            var parentPivotPoint = math.lerp(-parentHalfFullSize, parentHalfFullSize, parent.pivot); // apply p.sca
            parentPivotPoint = parentPivotPoint.RotateVectorFast(parentSin, parentCos); // apply p.rot
            var parentCenterPoint = parent.position - parentPivotPoint; // apply p.pos

            // step 2: parent center -> self pivot
            var anchorNormalized = math.lerp(anchorMin, anchorMax, pivot);
            var anchorLocal = math.lerp(-parentHalfFullSize, parentHalfFullSize, anchorNormalized); // apply p.sca
            anchorLocal = anchorLocal.RotateVectorFast(parentSin, parentCos); // apply p.rot

            var selfOffset = position * parent.scale; // apply sca
            selfOffset = selfOffset.RotateVectorFast(parentSin, parentCos); // apply rot

            position = selfOffset + anchorLocal + parentCenterPoint;
            // anchorMin/anchorMax is no changed, stays the same
            // pivot is no changed, stays the same
            // depth is absolute, no changes
        }

        /// <summary> Return center position for transform (local) </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public float2 GetCenterPoint()
        {
            var pivotPoint = math.lerp(-HalfFullSize, HalfFullSize, pivot); // apply sca
            pivotPoint = pivotPoint.RotateVector(rotation); // apply rot
            return position - pivotPoint; // apply pos
        }

        /// <summary> Get global point for alignment (local) </summary>
        /// <param name="alignment">from (0, 0) to (1, 1), center is (0.5, 0.5)</param>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public float2 GetAlignmentPoint(float2 alignment)
        {
            var halfFullSize = HalfFullSize;
            math.sincos(rotation, out var sin, out var cos);
            
            var pivotPoint = math.lerp(-halfFullSize, halfFullSize, pivot); // apply sca
            pivotPoint = pivotPoint.RotateVectorFast(sin, cos); // apply rot
            
            var alignmentPoint = math.lerp(-halfFullSize, halfFullSize, alignment); // apply sca
            alignmentPoint = alignmentPoint.RotateVectorFast(sin, cos); // apply rot
            
            return position - pivotPoint + alignmentPoint; // apply both pos
        }
        
        // Regular transforms is not InstanceTransform, ApplyTo functions like TRS - applied with pivot
        // because for them pivot is always in center (0.5, 0.5)

        public void ApplyTo(TransformHandle handle)
        {
            var fullSize = FullSize;
            var halfFullSize = fullSize * 0.5f;
            var pivotPoint = math.lerp(-halfFullSize, halfFullSize, pivot); // apply sca
            pivotPoint = pivotPoint.RotateVector(rotation); // apply rot
            
            var pos = new Vector3(position.x - pivotPoint.x, position.y - pivotPoint.y, depth);
            var rot = UtilsMath.RotateZ(rotation);
            var sca = new Vector3(fullSize.x, fullSize.y, 1f);

            handle.localScale = sca;
            handle.SetLocalPositionAndRotation(pos, rot);
        }
        public void ApplyTo(TransformAccess access)
        {
            var fullSize = FullSize;
            var halfFullSize = fullSize * 0.5f;
            var pivotPoint = math.lerp(-halfFullSize, halfFullSize, pivot); // apply sca
            pivotPoint = pivotPoint.RotateVector(rotation); // apply rot
            
            var pos = new Vector3(position.x - pivotPoint.x, position.y - pivotPoint.y, depth);
            var rot = UtilsMath.RotateZ(rotation);
            var sca = new Vector3(fullSize.x, fullSize.y, 1f);

            access.localScale = sca;
            access.SetLocalPositionAndRotation(pos, rot);
        }
        public void ApplyTo(RectTransform rectTransform)
        {
            rectTransform.anchoredPosition = new Vector3(position.x, position.y, depth);
            rectTransform.localRotation = UtilsMath.RotateZ(rotation);
            rectTransform.sizeDelta = new Vector2(size.x, size.y);
            rectTransform.localScale = new Vector3(scale.x, scale.y, 1f);

            rectTransform.anchorMin = new Vector2(anchorMin.x, anchorMin.y);
            rectTransform.anchorMax = new Vector2(anchorMax.x, anchorMax.y);
            rectTransform.pivot = new Vector2(pivot.x, pivot.y);
        }
    }
}