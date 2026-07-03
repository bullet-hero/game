using System;
using BH.Core.Models.Interfaces;
using BH.Core.Models.Scriptables;
using UnityEngine;

namespace Test
{
    public class TestCollisionDrawer : MonoBehaviour
    {
        [SerializeField] private bool _renderOnSelected;
        [SerializeField] private Color _color = Color.red;
        [SerializeField] private CompositeColliderShapeScriptable _scriptable;
        [SerializeField] private TestCollisionGenerator _generator;

        private void OnDrawGizmos()
        {
            if (!_renderOnSelected)
                Render();
        }
        private void OnDrawGizmosSelected()
        {
            if (_renderOnSelected)
                Render();
        }

        private void Render()
        {
            ICompositeColliderShape source;
            if (_scriptable)
                source = _scriptable;
            else if (_generator)
                source = _generator;
            else return;
            
            Span<Vector3> vertices = stackalloc Vector3[3];
            
            foreach (var shape in source.Triangles)
            {
                vertices[0] = transform.position + Vector3.Scale(new Vector3(shape.point1.x, shape.point1.y), transform.lossyScale);
                vertices[1] = transform.position + Vector3.Scale(new Vector3(shape.point2.x, shape.point2.y), transform.lossyScale);
                vertices[2] = transform.position + Vector3.Scale(new Vector3(shape.point3.x, shape.point3.y), transform.lossyScale);
                        
                Gizmos.color = _color;
                Gizmos.DrawLineStrip(vertices, true);
            }
        }
    }
}