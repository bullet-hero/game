using System;
using BH.Shared.Extensions;
using NaughtyAttributes;
using Unity.Burst;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.LowLevelPhysics2D;
using Random = UnityEngine.Random;

namespace Test
{
    // TODO make diff array and in job calculate only those, which is changed 
    public class TestCollision : MonoBehaviour
    {
        [SerializeField] private bool useJobs = true;
        [SerializeField] private float searchRadius = 0.5f;
        [SerializeField] private float obstacleRadius = 0.5f;
        [SerializeField] private int spawnCount = 500;
        [SerializeField] private Rect spawnBounds = new(-50f, -50f, 100f, 100f);
        [NaughtyAttributes.ReadOnly]
        [SerializeField] private int _collisionCount;

        private NativeArray<PhysicsBody> _bodies;
        private PhysicsWorld _world;
        
        private void OnEnable()
        {
            _world = PhysicsWorld.Create(new PhysicsWorldDefinition
            {
                gravity = Vector2.zero,
                simulateType = PhysicsWorld.SimulationType.Script,
            });
            
            var bodyDefinition = new PhysicsBodyDefinition();
            var circleDefinition = new CircleGeometry { radius = obstacleRadius };
            _bodies = _world.CreateBodyBatch(bodyDefinition, spawnCount, Allocator.Persistent);

            foreach (var body in _bodies)
            {
                body.CreateShape(circleDefinition);
                body.position = spawnBounds.Random();
                body.transformWriteMode = PhysicsBody.TransformWriteMode.Off;
                body.enabled = false;
            }

            var g1 = new CircleGeometry
            {
                radius = 0.5f,
                center = new Vector2(0f, 0f),
            };
            var g2 = new CapsuleGeometry
            {
                radius = 0.5f,
                center1 = new Vector2(0f, 0f),
                center2 = new Vector2(0f, 1f),
            };
            var g3 = new SegmentGeometry
            {
                point1 = new Vector2(0f, 0f),
                point2 = new Vector2(0f, 1f),
            };
            var g4 = PolygonGeometry.CreateBox(new Vector2(0f, 0f), 0.1f);
            var g5 = PolygonGeometry.Create(new Vector2[] { new(0f, 0f), new(0f, 1f), new(1f, 01f) }, 0.1f);
        }
        private void OnDisable()
        {
            _world.Destroy();
            _bodies.Dispose();
        }

        private void OnDrawGizmosSelected()
        {
            Gizmos.color = Color.red;
            Gizmos.DrawWireSphere(transform.position, searchRadius);
        }

        private void Update()
        {
            if (useJobs)
            {
                var job = new MoveJob
                {
                    Seed = (uint)Random.Range(uint.MinValue, uint.MaxValue),
                    Bodies = _bodies,
                };
                var handle = job.Schedule();
                handle.Complete();
            }
            else
            {
                foreach (var body in _bodies)
                    body.position += Random.insideUnitCircle * 0.01f;
            }
            
            var playerGeometry = new CircleGeometry { center = transform.position, radius = searchRadius };
            var results = _world.OverlapGeometry(playerGeometry, PhysicsQuery.QueryFilter.Everything);
            _collisionCount = results.Length;
            results.Dispose();
        }
        
        [BurstCompile(FloatPrecision.Low, FloatMode.Fast, OptimizeFor = OptimizeFor.Performance)]
        private struct MoveJob : IJob
        {
            public uint Seed;
            public NativeArray<PhysicsBody> Bodies;
            
            public void Execute()
            {
                var random = new Unity.Mathematics.Random(Seed);
                foreach (var body in Bodies)
                {
                    // body.position += InsideUnitCircle(ref random) * 0.01f;
                    body.position += new Vector2(0.01f, 0.01f);
                }
            }
            
            private static Vector2 InsideUnitCircle(ref Unity.Mathematics.Random random)
            {
                var r = math.sqrt(random.NextFloat());
                var angle = math.PI2 * random.NextFloat();
                return new Vector2(r * math.cos(angle), r * math.sin(angle));
            }

        }
    }
}