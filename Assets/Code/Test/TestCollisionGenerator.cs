using System;
using System.Collections.Generic;
using Core.Models.Interfaces;
using Core.Models.Values;
using Core.Utils;
using NaughtyAttributes;
using UnityEngine;
using UnityEngine.LowLevelPhysics2D;

namespace Test
{
    public class TestCollisionGenerator : MonoBehaviour, ICompositeColliderShape
    {
        [SerializeField] private List<ColliderShapeState> _colliders = new();
        [Header("Parameters")]
        [SerializeField] private ConstructType _type = ConstructType.CircleFill;
        [SerializeField] private Vector2 _vertexScale = new(0.5f, 0.5f);
        [SerializeField] private float _triangleMult = 1f;
        [SerializeField] private float _curveStride = 0.06f;
        [SerializeField] private float _thickness = 16f;
        [SerializeField] private FillType _fill = FillType.Full;
        [SerializeField] private List<ColliderShapeState> _include = new();
        [SerializeField] private List<ColliderShapeState> _exclude = new();

        private enum ConstructType
        {
            CircleFill = 0,
            CircleThickness = 1,
            CustomThickness = 2,
        }
        
        private enum FillType
        {
            Full = 0,
            Half = 1,
            Quarter = 2,
            Eighth = 3,
        }
        
        public IReadOnlyList<ColliderShapeState> Colliders => _colliders;

        [Button]
        private void UpdateColliders()
        {
            var constructor = GetConstructor();
            _colliders = CompositeShapeUtils.CreateCompositeShape(constructor, _vertexScale);
            
            for (var i = 0; i < _colliders.Count; i++)
            {
                var shape = _colliders[i];
                shape.Value1 *= _triangleMult;
                shape.Value2 *= _triangleMult;
                shape.Value3 *= _triangleMult;
                shape.Value4 *= _triangleMult;
                shape.Value5 *= _triangleMult;
                shape.Value6 *= _triangleMult;
                _colliders[i] = shape;
            }
        }

        private CompositeShapeUtils.ColliderConstructor<PhysicsComposer> GetConstructor()
        {
            return _type switch
            {
                ConstructType.CircleFill => CircleFill,
                ConstructType.CircleThickness => CircleThickness,
                ConstructType.CustomThickness => CustomThickness,
                _ => throw new ArgumentOutOfRangeException()
            };
        }

        private readonly PolygonGeometry _halfBox = PolygonGeometry.CreateBox(new Vector2(0.5f, 1f), 
            0f, new PhysicsTransform(new Vector2(-0.25f, 0f)));
        private readonly PolygonGeometry _quarterBox = PolygonGeometry.CreateBox(new Vector2(1f, 0.5f), 
            0f, new PhysicsTransform(new Vector2(0f, -0.25f)));
        private readonly PolygonGeometry _eighthTriangle = PolygonGeometry.Create(new[]
        {
            new Vector2(-0.5f, -0.5f),
            new Vector2(0.5f, -0.5f),
            new Vector2(0.5f, 0.5f),
        });
        
        private void CircleFill(ref PhysicsComposer composer)
        {
            composer.AddLayer(CircleGeometry.Create(0.5f, Vector2.zero), PhysicsTransform.identity,
                PhysicsComposer.Operation.OR, 0, _curveStride);
            switch (_fill)
            {
                case FillType.Half:
                    composer.AddLayer(_halfBox, PhysicsTransform.identity, PhysicsComposer.Operation.NOT, 0, _curveStride);
                    break;
                case FillType.Quarter:
                    composer.AddLayer(_halfBox, PhysicsTransform.identity, PhysicsComposer.Operation.NOT, 0, _curveStride);
                    composer.AddLayer(_quarterBox, PhysicsTransform.identity, PhysicsComposer.Operation.NOT, 0, _curveStride);
                    break;
                case FillType.Eighth:
                    composer.AddLayer(_halfBox, PhysicsTransform.identity, PhysicsComposer.Operation.NOT, 0, _curveStride);
                    composer.AddLayer(_quarterBox, PhysicsTransform.identity, PhysicsComposer.Operation.NOT, 0, _curveStride);
                    composer.AddLayer(_eighthTriangle, PhysicsTransform.identity, PhysicsComposer.Operation.NOT, 0, _curveStride);
                    break;
            }
        }
        private void CircleThickness(ref PhysicsComposer composer)
        {
            composer.AddLayer(CircleGeometry.Create(0.5f, Vector2.zero), PhysicsTransform.identity,
                PhysicsComposer.Operation.OR, 0, _curveStride);
            composer.AddLayer(CircleGeometry.Create(0.5f - 0.5f / _thickness, Vector2.zero), PhysicsTransform.identity,
                PhysicsComposer.Operation.NOT, 0, _curveStride);
        }
        private void CustomThickness(ref PhysicsComposer composer)
        {
            foreach (var shape in _include)
            {
                composer.AddLayer(shape.ToPolygon(), PhysicsTransform.identity,
                    PhysicsComposer.Operation.OR, 0, _curveStride);
            }
            foreach (var shape in _exclude)
            {
                composer.AddLayer(shape.ToPolygon(), PhysicsTransform.identity,
                    PhysicsComposer.Operation.NOT, 0, _curveStride);
            }
        }
    }
}