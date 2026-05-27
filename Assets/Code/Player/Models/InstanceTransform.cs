using System.Runtime.CompilerServices;
using BH.Core.Models;
using BH.Core.Models.Keyframes;
using BH.Core.Models.Values;
using BH.Core.Utils;
using BH.Shared.Utils;
using Unity.Entities;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.Jobs;

namespace BH.Player.Models
{
    public struct InstanceTransform : IComponentData
    {
        public float2 Pos; // local pos
        public float  Rot; // in radians
        public float2 Sca; // local sca
        
        public float  LayerZ; // absolute value, no effect in Apply
        public float2 Anchor; // alignment of parent (0-1) (has effect only for Apply)
        public float2 Pivot; // alignment of self (0-1) (always exist)
        
        public float2 HalfSca => new(Sca.x / 2f, Sca.y / 2f);

        public static readonly InstanceTransform Default = new()
        {
            Pos = PosState.Default,
            Rot = RotState.Default,
            Sca = ScaState.Default,
            LayerZ = 0f,
            Anchor = AlignmentState.CenterMiddle,
            Pivot = AlignmentState.CenterMiddle,
        };

        public InstanceTransform(float2 pos, float rot, float2 sca)
        {
            Pos = pos;
            Rot = rot;
            Sca = sca;
            LayerZ = 0f;
            Anchor = AlignmentState.CenterMiddle;
            Pivot = AlignmentState.CenterMiddle;
        }
        public InstanceTransform(float2 pos, float rot, float2 sca, float layerZ)
        {
            Pos = pos;
            Rot = rot;
            Sca = sca;
            LayerZ = layerZ;
            Anchor = AlignmentState.CenterMiddle;
            Pivot = AlignmentState.CenterMiddle;
        }
        public InstanceTransform(float2 pos, float rot, float2 sca, float layerZ, float2 anchor, float2 pivot)
        {
            Pos = pos;
            Rot = rot;
            Sca = sca;
            LayerZ = layerZ;
            Anchor = anchor;
            Pivot = pivot;
        }

        public float4x4 TRS()
        {
            var sin = math.sin(Rot);
            var cos = math.cos(Rot);
            
            float cosX =  cos * Sca.x, sinX = sin * Sca.x;
            float sinY = -sin * Sca.y, cosY = cos * Sca.y;
            var x = Pos.x - cosX * Pivot.x - sinY * Pivot.y;
            var y = Pos.y - sinX * Pivot.x - cosY * Pivot.y;
            var z = LayerZ;
            
            var trs = new float4x4(
                new float4(cosX, sinX, 0f, 0f),
                new float4(sinY, cosY, 0f, 0f),
                new float4(  0f,   0f, 1f, 0f),
                new float4(   x,    y,  z, 1f)
            );
            
            return trs;
        }
        public float4x4 TRSNoPivot()
        {
            var sin = math.sin(Rot);
            var cos = math.cos(Rot);
            
            var trs = new float4x4(
                new float4(cos * Sca.x,  sin * Sca.x, 0f,     0f),
                new float4(-sin * Sca.y, cos * Sca.y, 0f,     0f),
                new float4(0f,           0f,          1f,     0f),
                new float4(Pos.x,        Pos.y,       LayerZ, 1f)
            );
            /*var pivot = new float4x4(
                new float4(      0f,       0f, 0f, 0f),
                new float4(      0f,       0f, 0f, 0f),
                new float4(      0f,       0f, 1f, 0f),
                new float4(-Pivot.x, -Pivot.y, 0f, 1f)
            );*/
            return trs;
        }
        
        public void Apply(CameraContext parentCamera)
        {
            Rot += parentCamera.Rot;

            // step 2: parent center -> self pivot
            float sinParentRot = math.sin(parentCamera.Rot), cosParentRot = math.cos(parentCamera.Rot);
            var halfSize = parentCamera.HalfSize;
            var parentAnchorPoint = math.lerp(-halfSize, halfSize, Anchor); // apply p.size
            parentAnchorPoint = parentAnchorPoint.RotateVectorFast(sinParentRot, cosParentRot); // apply p.rot
            parentAnchorPoint += parentCamera.Pos; // apply p.pos
            
            var selfOffset = Pos.RotateVectorFast(sinParentRot, cosParentRot); // size is not sca, is not applied here
            var selfPivotPoint = parentAnchorPoint + selfOffset;
            
            Pos = selfPivotPoint;
        }
        public void Apply(InstanceTransform parentTransform)
        {
            Sca *= parentTransform.Sca;
            Rot += parentTransform.Rot;
            
            var parentHalfSca = parentTransform.HalfSca;
            float sinParentRot = math.sin(parentTransform.Rot), cosParentRot = math.cos(parentTransform.Rot);
            
            // step 1: parent pivot -> parent center
            var parentPivotPoint = math.lerp(-parentHalfSca, parentHalfSca, parentTransform.Pivot); // apply p.sca
            parentPivotPoint = parentPivotPoint.RotateVectorFast(sinParentRot, cosParentRot); // apply p.rot
            var parentCenterPoint = parentTransform.Pos - parentPivotPoint; // apply p.pos
            
            // step 2: parent center -> self pivot
            var parentAnchorPoint = math.lerp(-parentHalfSca, parentHalfSca, Anchor); // apply p.sca
            parentAnchorPoint = parentAnchorPoint.RotateVectorFast(sinParentRot, cosParentRot); // apply p.rot

            var selfOffset = Pos * parentTransform.Sca; // apply sca
            selfOffset = selfOffset.RotateVectorFast(sinParentRot, cosParentRot); // apply rot
            var selfPivotPoint = selfOffset + parentAnchorPoint + parentCenterPoint;
            
            Pos = selfPivotPoint;
        }

        /// <summary> Return center position for transform </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public float2 GetCenterPoint()
        {
            var pivotPoint = math.lerp(-HalfSca, HalfSca, Pivot); // apply sca
            pivotPoint = pivotPoint.RotateVector(Rot); // apply rot
            return Pos - pivotPoint; // apply pos
        }

        /// <summary> Get global point for alignment </summary>
        /// <param name="alignment">from (0, 0) to (1, 1), center is (0.5, 0.5)</param>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public float2 GetAlignmentPoint(float2 alignment)
        {
            var halfSca = HalfSca;
            float sinRot = math.sin(Rot), cosRot = math.cos(Rot);
            
            var pivotPoint = math.lerp(-halfSca, halfSca, Pivot); // apply sca
            pivotPoint = pivotPoint.RotateVectorFast(sinRot, cosRot); // apply rot
            
            var alignmentPoint = math.lerp(-halfSca, halfSca, alignment); // apply sca
            alignmentPoint = alignmentPoint.RotateVectorFast(sinRot, cosRot); // apply rot
            
            return Pos - pivotPoint + alignmentPoint; // apply both pos
        }
        
        // Regular transforms is not InstanceTransform, ApplyTo functions like TRS - applied with pivot
        // because for them pivot is always in center (0.5, 0.5)
        
        public void ApplyTo(TransformHandle handle)
        {
            var pivotPoint = math.lerp(-HalfSca, HalfSca, Pivot); // apply sca
            pivotPoint = pivotPoint.RotateVector(Rot); // apply rot
            
            var pos = new Vector3(Pos.x - pivotPoint.x, Pos.y - pivotPoint.y, LayerZ);
            var rot = UtilsMath.RotateZ(Rot);
            var sca = new Vector3(Sca.x, Sca.y, 1f);

            handle.localScale = sca;
            handle.SetLocalPositionAndRotation(pos, rot);
        }
        public void ApplyTo(TransformAccess access)
        {
            var pivotPoint = math.lerp(-HalfSca, HalfSca, Pivot); // apply sca
            pivotPoint = pivotPoint.RotateVector(Rot); // apply rot
            
            var pos = new Vector3(Pos.x - pivotPoint.x, Pos.y - pivotPoint.y, LayerZ);
            var rot = UtilsMath.RotateZ(Rot);
            var sca = new Vector3(Sca.x, Sca.y, 1f);

            access.localScale = sca;
            access.SetLocalPositionAndRotation(pos, rot);
        }
        
    }
}