using System;
using System.Text;
using UnityEngine;
using UnityEngine.LowLevelPhysics2D;

namespace Test
{
    public class TestCollisionComposer : MonoBehaviour
    {
        [SerializeField] private Vector2 vertexScale = new(1f, 1f);
        [SerializeField] private float stride = 0.06f;
        [SerializeField] private float coefficient2Circle = 32f;
        private PhysicsWorld _physicsWorld;
        
        private void OnEnable()
        {
            var physicsComposer = PhysicsComposer.Create();
            CreateExample5(ref physicsComposer);
            var combinedShape = physicsComposer.CreatePolygonGeometry(vertexScale);

            for (var i = 0; i < combinedShape.Length; i++)
            {
                var polygon = combinedShape[i];
                Debug.Log($"Polygon_{i} {polygon.count}: {ToString(polygon.vertices, polygon.count)}");
            }
            Debug.Log($"Total polygons: {combinedShape.Length}");

            _physicsWorld = PhysicsWorld.Create();
            var body = _physicsWorld.CreateBody();
            body.CreateShapeBatch(combinedShape, PhysicsShapeDefinition.defaultDefinition);
            
            combinedShape.Dispose();
            physicsComposer.Dispose();
        }
        private void OnDisable()
        {
            _physicsWorld.Destroy();
        }

        private string ToString(PhysicsShape.ShapeArray array, int length)
        {
            var builder = new StringBuilder();
            for (var i = 0; i < length; i++)
            {
                builder.Append(array[i].ToString());
                if (i < length - 1) builder.Append(", ");
            }
            return builder.ToString();
        }

        private void CreateExample1(ref PhysicsComposer composer)
        {
            composer.AddLayer(CircleGeometry.Create(1f, new Vector2(-0.5f, 9f)), PhysicsTransform.identity, PhysicsComposer.Operation.OR);
            composer.AddLayer(CircleGeometry.Create(1f, new Vector2(0.5f, 9f)), PhysicsTransform.identity, PhysicsComposer.Operation.OR);
            
            composer.AddLayer(CircleGeometry.Create(1f, new Vector2(-0.5f, 6f)), PhysicsTransform.identity, PhysicsComposer.Operation.OR);
            composer.AddLayer(CircleGeometry.Create(1f, new Vector2(0.5f, 6f)), PhysicsTransform.identity, PhysicsComposer.Operation.AND);
            
            composer.AddLayer(CircleGeometry.Create(1f, new Vector2(-0.5f, 3f)), PhysicsTransform.identity, PhysicsComposer.Operation.OR);
            composer.AddLayer(CircleGeometry.Create(1f, new Vector2(0.5f, 3f)), PhysicsTransform.identity, PhysicsComposer.Operation.NOT);
            
            composer.AddLayer(CircleGeometry.Create(1f, new Vector2(-0.5f, 0f)), PhysicsTransform.identity, PhysicsComposer.Operation.OR);
            composer.AddLayer(CircleGeometry.Create(1f, new Vector2(0.5f, 0f)), PhysicsTransform.identity, PhysicsComposer.Operation.XOR);
        }
        private void CreateExample2(ref PhysicsComposer composer)
        {
            composer.AddLayer(CircleGeometry.Create(1f, new Vector2(0f, 0f)), PhysicsTransform.identity);
        }
        private void CreateExample3(ref PhysicsComposer composer)
        {
            composer.AddLayer(PolygonGeometry.CreateBox(new Vector2(1f, 1f), 0f,
                new PhysicsTransform()), PhysicsTransform.identity);
            composer.AddLayer(PolygonGeometry.CreateBox(new Vector2(1f, 1f), 0f,
                new PhysicsTransform(new Vector2(0.5f, 0.5f))), PhysicsTransform.identity);
        }
        private void CreateExample4(ref PhysicsComposer composer)
        {
            // error, can't make it not convex, auto converted to convex geometry
            composer.AddLayer(SquareMoonPolygon, PhysicsTransform.identity);
        }
        private void CreateExample5(ref PhysicsComposer composer)
        {
            composer.AddLayer(CircleGeometry.Create(1f, new Vector2(0f, 0f)), 
                PhysicsTransform.identity, PhysicsComposer.Operation.OR, 0, stride);
            composer.AddLayer(CircleGeometry.Create(1f - 1f / coefficient2Circle, new Vector2(0f, 0f)), 
                PhysicsTransform.identity, PhysicsComposer.Operation.NOT, 0, stride);
        }

        private static readonly PolygonGeometry SquareMoonPolygon = PolygonGeometry.Create(new Vector2[8]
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