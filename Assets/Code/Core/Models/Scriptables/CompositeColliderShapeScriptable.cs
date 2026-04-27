using System;
using System.Collections.Generic;
using Core.Models.Interfaces;
using Core.Models.Values;
using Unity.Mathematics;
using UnityEngine;

namespace Core.Models.Scriptables
{
    [CreateAssetMenu(menuName = "Game/Presets/" + nameof(CompositeColliderShapeScriptable),
        fileName = nameof(CompositeColliderShapeScriptable))]
    public class CompositeColliderShapeScriptable : ScriptableObject, ICompositeColliderShape
    {
        [field: SerializeField] public int ColliderId { get; private set; }
        
        [SerializeField] private List<ColliderTriangleState> _triangles = new();
        public IReadOnlyList<ColliderTriangleState> Triangles => _triangles;

        /*private void OnValidate()
        {
            _triangles = new List<ColliderTriangleState>(_colliders.Count);

            foreach (var colliderState in _colliders)
            {
                _triangles.Add(new ColliderTriangleState
                {
                    Point1 = new float2(colliderState.Value1, colliderState.Value2),
                    Point2 = new float2(colliderState.Value3, colliderState.Value4),
                    Point3 = new float2(colliderState.Value5, colliderState.Value6),
                });
            }
            
            #if UNITY_EDITOR
            UnityEditor.EditorUtility.SetDirty(this);
            #endif
        }*/
    }
}