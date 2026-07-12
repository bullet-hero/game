using System;
using System.Collections.Generic;
using BH.Core.Models.Interfaces;
using BH.Core.Models.States;
using BH.Core.Utils;
using NaughtyAttributes;
using UnityEngine;


namespace Test
{
    public class TestCollisionGenerator : MonoBehaviour, ICompositeColliderShape
    {
        [SerializeField] private List<TriangleColliderState> _triangles = new();
        [Header("Parameters")]
        [SerializeField] private ConstructType _type = ConstructType.CircleFill;
        [SerializeField] private Vector2 _vertexScale = new(0.5f, 0.5f);
        [SerializeField] private float _triangleMult = 1f;
        [SerializeField] private float _curveStride = 0.06f;
        [SerializeField] private float _thickness = 16f;
        [SerializeField] private FillType _fill = FillType.Full;
        [SerializeField] private List<TriangleColliderState> _include = new();
        [SerializeField] private List<TriangleColliderState> _exclude = new();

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
        
        public IReadOnlyList<TriangleColliderState> Triangles => _triangles;

        [Button]
        private void UpdateColliders()
        {
            var constructor = GetConstructor();
            _triangles = CompositeShapeUtils.CreateCompositeShape(constructor, _vertexScale);
            
            for (var i = 0; i < _triangles.Count; i++)
            {
                var shape = _triangles[i];
                shape.point1 *= _triangleMult;
                shape.point2 *= _triangleMult;
                shape.point3 *= _triangleMult;
                _triangles[i] = shape;
            }
        }

        private CompositeShapeUtils.ColliderConstructor<Unity.U2D.Physics.PhysicsComposer> GetConstructor()
        {
            return _type switch
            {
                ConstructType.CircleFill => CircleFill,
                ConstructType.CircleThickness => CircleThickness,
                ConstructType.CustomThickness => CustomThickness,
                _ => throw new ArgumentOutOfRangeException()
            };
        }

        private readonly Unity.U2D.Physics.PolygonGeometry _halfBox = Unity.U2D.Physics.PolygonGeometry.CreateBox(new Vector2(0.5f, 1f), 
            0f, new Unity.U2D.Physics.PhysicsTransform(new Vector2(-0.25f, 0f)));
        private readonly Unity.U2D.Physics.PolygonGeometry _quarterBox = Unity.U2D.Physics.PolygonGeometry.CreateBox(new Vector2(1f, 0.5f), 
            0f, new Unity.U2D.Physics.PhysicsTransform(new Vector2(0f, -0.25f)));
        private readonly Unity.U2D.Physics.PolygonGeometry _eighthTriangle = Unity.U2D.Physics.PolygonGeometry.Create(new[]
        {
            new Vector2(-0.5f, -0.5f),
            new Vector2(0.5f, -0.5f),
            new Vector2(0.5f, 0.5f),
        });
        
        private void CircleFill(ref Unity.U2D.Physics.PhysicsComposer composer)
        {
            composer.AddLayer(Unity.U2D.Physics.CircleGeometry.Create(0.5f, Vector2.zero), Unity.U2D.Physics.PhysicsTransform.identity,
                Unity.U2D.Physics.PhysicsComposer.Operation.OR, 0, _curveStride);
            switch (_fill)
            {
                case FillType.Half:
                    composer.AddLayer(_halfBox, Unity.U2D.Physics.PhysicsTransform.identity, Unity.U2D.Physics.PhysicsComposer.Operation.NOT, 0, _curveStride);
                    break;
                case FillType.Quarter:
                    composer.AddLayer(_halfBox, Unity.U2D.Physics.PhysicsTransform.identity, Unity.U2D.Physics.PhysicsComposer.Operation.NOT, 0, _curveStride);
                    composer.AddLayer(_quarterBox, Unity.U2D.Physics.PhysicsTransform.identity, Unity.U2D.Physics.PhysicsComposer.Operation.NOT, 0, _curveStride);
                    break;
                case FillType.Eighth:
                    composer.AddLayer(_halfBox, Unity.U2D.Physics.PhysicsTransform.identity, Unity.U2D.Physics.PhysicsComposer.Operation.NOT, 0, _curveStride);
                    composer.AddLayer(_quarterBox, Unity.U2D.Physics.PhysicsTransform.identity, Unity.U2D.Physics.PhysicsComposer.Operation.NOT, 0, _curveStride);
                    composer.AddLayer(_eighthTriangle, Unity.U2D.Physics.PhysicsTransform.identity, Unity.U2D.Physics.PhysicsComposer.Operation.NOT, 0, _curveStride);
                    break;
            }
        }
        private void CircleThickness(ref Unity.U2D.Physics.PhysicsComposer composer)
        {
            composer.AddLayer(Unity.U2D.Physics.CircleGeometry.Create(0.5f, Vector2.zero), Unity.U2D.Physics.PhysicsTransform.identity,
                Unity.U2D.Physics.PhysicsComposer.Operation.OR, 0, _curveStride);
            composer.AddLayer(Unity.U2D.Physics.CircleGeometry.Create(0.5f - 0.5f / _thickness, Vector2.zero), Unity.U2D.Physics.PhysicsTransform.identity,
                Unity.U2D.Physics.PhysicsComposer.Operation.NOT, 0, _curveStride);
        }
        private void CustomThickness(ref Unity.U2D.Physics.PhysicsComposer composer)
        {
            foreach (var shape in _include)
            {
                composer.AddLayer(shape.ToPolygon(), Unity.U2D.Physics.PhysicsTransform.identity,
                    Unity.U2D.Physics.PhysicsComposer.Operation.OR, 0, _curveStride);
            }
            foreach (var shape in _exclude)
            {
                composer.AddLayer(shape.ToPolygon(), Unity.U2D.Physics.PhysicsTransform.identity,
                    Unity.U2D.Physics.PhysicsComposer.Operation.NOT, 0, _curveStride);
            }
        }
    }
}