using System;
using UnityEngine;
using UnityEngine.LowLevelPhysics2D;

namespace Test
{
    public class TestCollision : MonoBehaviour
    {
        private void Start()
        {
            var world = PhysicsWorld.defaultWorld;
            
            var body = world.CreateBody();
            body.type = PhysicsBody.BodyType.Kinematic;
            body.position = new Vector2(0f, 5f);

            var circle = new CircleGeometry
            {
                center = Vector2.zero,
                radius = 1f,
            };
            var shape = body.CreateShape(circle);
        }
    }
}