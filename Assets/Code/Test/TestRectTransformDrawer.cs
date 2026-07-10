using System;
using BH.Core.Utils;
using BH.Shared;
using BH.Shared.Utils;
using UnityEngine;

namespace Test
{
    public class TestRectTransformDrawer : MonoBehaviour
    {
        public RectTransform rectTransform;
        public Rect rect;
        public Matrix4x4 matrix;

        private void OnValidate()
        {
            if (!rectTransform)
                rectTransform = GetComponent<RectTransform>();
        }

        private void OnDrawGizmos()
        {
            DrawTRS();
            // DrawNormal();
            matrix = rectTransform.localToWorldMatrix;
            rect = rectTransform.rect;
        }

        private void DrawTRS()
        {
            Gizmos.color = Color.red;
            
            var rect = rectTransform.rect;
            Span<Vector3> points = stackalloc Vector3[4]
            {
                new Vector3(rect.xMin, rect.yMin),
                new Vector3(rect.xMax, rect.yMin),
                new Vector3(rect.xMax, rect.yMax),
                new Vector3(rect.xMin, rect.yMax),
            };
            
            var localToWorldMatrix = rectTransform.localToWorldMatrix;
            for (var index = 0; index < 4; index++)
                points[index] = localToWorldMatrix.MultiplyPoint(points[index]);
            
            Gizmos.DrawLineStrip(points, true);
        }
        private void DrawNormal()
        {
            Gizmos.color = Color.red;
            var position = rectTransform.position;
            var angleRad = rectTransform.eulerAngles.z * Mathf.Deg2Rad;
            var rect = rectTransform.rect;
            
            Span<Vector3> points = stackalloc Vector3[4]
            {
                new Vector3(rect.xMin, rect.yMin),
                new Vector3(rect.xMax, rect.yMin),
                new Vector3(rect.xMax, rect.yMax),
                new Vector3(rect.xMin, rect.yMax),
            };
            for (var i = 0; i < 4; i++)
            {
                var point = points[i];
                point.Scale(rectTransform.lossyScale);
                BHMath.RotateVector(ref point.x, ref point.y, angleRad);
                points[i] = position + point;
            }
            Gizmos.DrawLineStrip(points, true);
        }
    }
}