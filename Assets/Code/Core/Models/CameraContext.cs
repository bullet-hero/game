using System.Runtime.CompilerServices;
using BH.Core.Utils;
using BH.Shared.Utils;
using Unity.Mathematics;
using UnityEngine;

namespace BH.Core.Models
{
    public struct CameraContext
    {
        public float2 Pos; // global pos 
        public float2 Size; // full size
        public float Rot; // in radians
        
        // no parents, anchor is not applied
        // pivot always MiddleCenter (0.5, 0.5)

        public bool IsValid => !Size.Equals(float2.zero);
        public float Aspect => Size.x / Size.y;
        public float2 HalfSize => new(Size.x / 2f, Size.y / 2f);

        public static readonly CameraContext Default = new(float2.zero, 0f, new float2(16, 9));

        public CameraContext(float2 pos, float rot, float2 size)
        {
            Pos = pos;
            Size = size;
            Rot = rot;
        }
        public CameraContext(Transform transform)
        {
            var position = transform.position;
            var rotation = transform.rotation;
            var scale = transform.lossyScale;

            Pos = new float2(position.x, position.y);
            Size = new float2(scale.x, scale.y);
            Rot = UtilsMath.GetAngleZ(rotation);
        }

        /// <summary> Get global point for alignment </summary>
        /// <param name="alignment">from (0, 0) to (1, 1), center is (0.5, 0.5)</param>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public float2 GetAlignmentPoint(float2 alignment)
        {
            var point = math.lerp(-HalfSize, HalfSize, alignment); // apply size
            point = point.RotateVector(Rot); // apply rot
            point += Pos; // apply pos
            return point;
        }
        public void ApplyTo(Camera camera)
        {
            if (!IsValid) return;
            camera.orthographicSize = Size.y;
            // camera.aspect = Aspect; // don't need set aspect
            camera.transform.localPosition = new Vector3(Pos.x, Pos.y, 0f);
            camera.transform.localRotation = Quaternion.Euler(0, 0, Rot);
        }
    }
}