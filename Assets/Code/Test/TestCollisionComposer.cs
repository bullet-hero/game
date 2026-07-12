using System;
using System.Text;
using UnityEngine;


namespace Test
{
    public class TestCollisionComposer : MonoBehaviour
    {
        [SerializeField] private Vector2 vertexScale = new(1f, 1f);
        [SerializeField] private float stride = 0.06f;
        [SerializeField] private float coefficient2Circle = 32f;
        private Unity.U2D.Physics.PhysicsWorld _physicsWorld;
        
        private void OnEnable()
        {
            var physicsComposer = Unity.U2D.Physics.PhysicsComposer.Create();
            CreateExample5(ref physicsComposer);
            var combinedShape = physicsComposer.CreatePolygonGeometry(vertexScale);

            for (var i = 0; i < combinedShape.Length; i++)
            {
                var polygon = combinedShape[i];
                Debug.Log($"Polygon_{i} {polygon.count}: {ToString(polygon.vertices, polygon.count)}");
            }
            Debug.Log($"Total polygons: {combinedShape.Length}");

            _physicsWorld = Unity.U2D.Physics.PhysicsWorld.Create();
            var body = _physicsWorld.CreateBody();
            body.CreateShapeBatch(combinedShape, Unity.U2D.Physics.PhysicsShapeDefinition.defaultDefinition);
            
            combinedShape.Dispose();
            physicsComposer.Dispose();
        }
        private void OnDisable()
        {
            _physicsWorld.Destroy();
        }

        private string ToString(Unity.U2D.Physics.PhysicsShape.ShapeArray array, int length)
        {
            var builder = new StringBuilder();
            for (var i = 0; i < length; i++)
            {
                builder.Append(array[i].ToString());
                if (i < length - 1) builder.Append(", ");
            }
            return builder.ToString();
        }

        private void CreateExample1(ref Unity.U2D.Physics.PhysicsComposer composer)
        {
            composer.AddLayer(Unity.U2D.Physics.CircleGeometry.Create(1f, new Vector2(-0.5f, 9f)), Unity.U2D.Physics.PhysicsTransform.identity, Unity.U2D.Physics.PhysicsComposer.Operation.OR);
            composer.AddLayer(Unity.U2D.Physics.CircleGeometry.Create(1f, new Vector2(0.5f, 9f)), Unity.U2D.Physics.PhysicsTransform.identity, Unity.U2D.Physics.PhysicsComposer.Operation.OR);
            
            composer.AddLayer(Unity.U2D.Physics.CircleGeometry.Create(1f, new Vector2(-0.5f, 6f)), Unity.U2D.Physics.PhysicsTransform.identity, Unity.U2D.Physics.PhysicsComposer.Operation.OR);
            composer.AddLayer(Unity.U2D.Physics.CircleGeometry.Create(1f, new Vector2(0.5f, 6f)), Unity.U2D.Physics.PhysicsTransform.identity, Unity.U2D.Physics.PhysicsComposer.Operation.AND);
            
            composer.AddLayer(Unity.U2D.Physics.CircleGeometry.Create(1f, new Vector2(-0.5f, 3f)), Unity.U2D.Physics.PhysicsTransform.identity, Unity.U2D.Physics.PhysicsComposer.Operation.OR);
            composer.AddLayer(Unity.U2D.Physics.CircleGeometry.Create(1f, new Vector2(0.5f, 3f)), Unity.U2D.Physics.PhysicsTransform.identity, Unity.U2D.Physics.PhysicsComposer.Operation.NOT);
            
            composer.AddLayer(Unity.U2D.Physics.CircleGeometry.Create(1f, new Vector2(-0.5f, 0f)), Unity.U2D.Physics.PhysicsTransform.identity, Unity.U2D.Physics.PhysicsComposer.Operation.OR);
            composer.AddLayer(Unity.U2D.Physics.CircleGeometry.Create(1f, new Vector2(0.5f, 0f)), Unity.U2D.Physics.PhysicsTransform.identity, Unity.U2D.Physics.PhysicsComposer.Operation.XOR);
        }
        private void CreateExample2(ref Unity.U2D.Physics.PhysicsComposer composer)
        {
            composer.AddLayer(Unity.U2D.Physics.CircleGeometry.Create(1f, new Vector2(0f, 0f)), Unity.U2D.Physics.PhysicsTransform.identity);
        }
        private void CreateExample3(ref Unity.U2D.Physics.PhysicsComposer composer)
        {
            composer.AddLayer(Unity.U2D.Physics.PolygonGeometry.CreateBox(new Vector2(1f, 1f), 0f,
                new Unity.U2D.Physics.PhysicsTransform()), Unity.U2D.Physics.PhysicsTransform.identity);
            composer.AddLayer(Unity.U2D.Physics.PolygonGeometry.CreateBox(new Vector2(1f, 1f), 0f,
                new Unity.U2D.Physics.PhysicsTransform(new Vector2(0.5f, 0.5f))), Unity.U2D.Physics.PhysicsTransform.identity);
        }
        private void CreateExample4(ref Unity.U2D.Physics.PhysicsComposer composer)
        {
            // error, can't make it not convex, auto converted to convex geometry
            composer.AddLayer(SquareMoonPolygon, Unity.U2D.Physics.PhysicsTransform.identity);
        }
        private void CreateExample5(ref Unity.U2D.Physics.PhysicsComposer composer)
        {
            composer.AddLayer(Unity.U2D.Physics.CircleGeometry.Create(1f, new Vector2(0f, 0f)), 
                Unity.U2D.Physics.PhysicsTransform.identity, Unity.U2D.Physics.PhysicsComposer.Operation.OR, 0, stride);
            composer.AddLayer(Unity.U2D.Physics.CircleGeometry.Create(1f - 1f / coefficient2Circle, new Vector2(0f, 0f)), 
                Unity.U2D.Physics.PhysicsTransform.identity, Unity.U2D.Physics.PhysicsComposer.Operation.NOT, 0, stride);
        }

        private static readonly Unity.U2D.Physics.PolygonGeometry SquareMoonPolygon = Unity.U2D.Physics.PolygonGeometry.Create(new Vector2[8]
        {
            new(-1f, 3f),
            new(3f, 3f),
            new(3f, -3f),
            new(-1f, -3f),
            new(-1f, -1f),
            new(1f, -1f),
            new(1f, 1f),
            new(-1f, 1f),
        });
    }
}