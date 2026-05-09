using System;
using System.Collections.Generic;
using Unity.Mathematics;
using UnityEngine;

namespace Test
{
    public class TestFiguresRendering : MonoBehaviour
    {
        public int VerticesCount = 3;
        public float Radius = 1f;
        public float StartAngleDegrees = 0f;
        public List<Vector2> Vertices = new();
        
        private void OnDrawGizmos()
        {
            var angleOffset = Mathf.PI * 2f / VerticesCount;
            var startAngle = StartAngleDegrees * Mathf.Deg2Rad;
            
            Vertices.Clear();
            for (var i = 0; i < VerticesCount; i++)
            {
                var currentAngle = startAngle + i * angleOffset;
                var nextAngle = startAngle + (i + 1) * angleOffset;
                var currentPos = transform.position + GetPos(currentAngle) * Radius;
                var nextPos = transform.position + GetPos(nextAngle) * Radius;
                
                Gizmos.color = Color.red;
                Gizmos.DrawLine(currentPos, nextPos);
                Vertices.Add(currentPos);
            }
        }
        
        private Vector3 GetPos(float angle) => new(Mathf.Cos(angle), Mathf.Sin(angle));
    }
}