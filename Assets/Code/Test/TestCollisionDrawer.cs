using System;
using BHSDK.Models.Enum.Values;
using Core.Models.Interfaces;
using Core.Models.Scriptables;
using Core.Utils;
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
            
            Span<Vector3> vertices = stackalloc Vector3[4];
            
            foreach (var shape in source.Colliders)
            {
                switch (shape.Type)
                {
                    case ColliderShapeType.Circle:
                    {
                        Gizmos.color = _color;
                        Gizmos.DrawWireSphere(transform.position + Vector3.Scale(
                            new Vector3(shape.Value1, shape.Value2), transform.lossyScale), shape.Value3);
                        break;
                    }
                    case ColliderShapeType.Rectangle:
                    {
                        vertices[0] = transform.position + Vector3.Scale(UtilsMath.
                            RotateVector(shape.Value1 + shape.Value3 / 2f,  shape.Value2 + shape.Value4 / 2f,
                                shape.Value5), transform.lossyScale);
                        
                        vertices[1] = transform.position + Vector3.Scale(UtilsMath.
                            RotateVector(shape.Value1 + shape.Value3 / -2f, shape.Value2 + shape.Value4 / 2f,
                                shape.Value5), transform.lossyScale);
                        
                        vertices[2] = transform.position + Vector3.Scale(UtilsMath.
                            RotateVector(shape.Value1 + shape.Value3 / -2f, shape.Value2 + shape.Value4 / -2f,
                                shape.Value5), transform.lossyScale);
                        
                        vertices[3] = transform.position + Vector3.Scale(UtilsMath.
                            RotateVector(shape.Value1 + shape.Value3 / 2f,  shape.Value2 + shape.Value4 / -2f,
                                shape.Value5), transform.lossyScale);
                        
                        Gizmos.color = _color;
                        Gizmos.DrawLineStrip(vertices.Slice(0, 4), true);
                        break;
                    }
                    case ColliderShapeType.Triangle:
                    {
                        vertices[0] = transform.position + Vector3.Scale(new Vector3(shape.Value1, shape.Value2), transform.lossyScale);
                        vertices[1] = transform.position + Vector3.Scale(new Vector3(shape.Value3, shape.Value4), transform.lossyScale);
                        vertices[2] = transform.position + Vector3.Scale(new Vector3(shape.Value5, shape.Value6), transform.lossyScale);
                        
                        Gizmos.color = _color;
                        Gizmos.DrawLineStrip(vertices.Slice(0, 3), true);
                        break;
                    }
                    default:
                        throw new ArgumentOutOfRangeException();
                }
            }
        }
    }
}