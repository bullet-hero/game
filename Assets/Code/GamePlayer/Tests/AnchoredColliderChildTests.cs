using System.Linq;
using BH.Core.Models.Scriptables;
using BH.Core.Models.States;
using BH.GamePlayer.Jobs;
using BH.GamePlayer.Models;
using BH.SDK.Models.Primitives;
using BH.Shared.Collections;
using BH.Shared.Transforms;
using NUnit.Framework;
using Unity.Collections;
using Unity.Mathematics;
using UnityEditor;

namespace BH.GamePlayer.Tests
{
    // The shape an Afterbeat import produces for a shockwave, and the one shape in this project
    // whose hitbox is authored by a SECOND object: a parent that draws a ring and carries no
    // collider, plus a child that carries the collider, draws nothing (ShapeId Null) and owns no
    // size of its own - it takes the parent's through anchors (0,0)-(1,1) over a zero size. Every
    // step of that is legal authored data, and every step is a place the hitbox can quietly end up
    // somewhere other than where the ring is drawn.
    //
    // Driven end to end on the REAL preset geometry, because the two halves of a shape entry are
    // read by different subsystems (mesh by the renderer and by the collider preview, triangles by
    // collision) and only the second one decides whether the player is hit.

    public class AnchoredColliderChildTests
    {
        private const string AssetPath =
            "Assets/Settings/PresetsShapes/ShapePresetLibraryScriptable.asset";

        // The ring's outer edge sits at half the size; T8 is an eighth of the size thick, so the
        // band spans [0.375, 0.5] of the size in radius.
        private const float ParentSize = 25f;
        private const float OuterRadius = ParentSize * 0.5f;
        private const float InnerRadius = ParentSize * 0.375f;

        private static RectTransform2D MakeParent() => new(float2.zero, 0f, 0f,
            new float2(ParentSize, ParentSize), new float2(1f, 1f),
            new float2(0.5f, 0.5f), new float2(0.5f, 0.5f), new float2(0.5f, 0.5f));

        /// <summary> The collider child exactly as the level stores it: no size, stretched anchors. </summary>
        private static RectTransform2D MakeAnchoredChild() => new(float2.zero, 0f, 0f,
            float2.zero, new float2(1f, 1f),
            float2.zero, new float2(1f, 1f), new float2(0.5f, 0.5f));

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void AnchoredChild_TakesTheParentsRect()
        {
            var child = MakeAnchoredChild();
            child.Apply(MakeParent());

            Assert.AreEqual(ParentSize, child.size.x, 1e-4f, "child should span the parent's width");
            Assert.AreEqual(ParentSize, child.size.y, 1e-4f, "child should span the parent's height");
            Assert.AreEqual(0f, child.position.x, 1e-4f);
            Assert.AreEqual(0f, child.position.y, 1e-4f);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void AnchoredChild_RingCollider_HitsAPlayerStandingOnTheBand()
        {
            var library = AssetDatabase.LoadAssetAtPath<ShapePresetLibraryScriptable>(AssetPath);
            Assert.That(library, Is.Not.Null, $"No shape preset library at {AssetPath}");

            var ring = library.Entries.FirstOrDefault(e => e != null && e.ShapeId == ShapeId.Circle.T8);
            Assert.That(ring, Is.Not.Null, "Circle_T8 missing from the preset library");

            var child = MakeAnchoredChild();
            child.Apply(MakeParent());

            var midBand = (OuterRadius + InnerRadius) * 0.5f;

            var onBand = Hit(ring, child, new float2(midBand, 0f), 1f);
            Assert.IsTrue(onBand, "a player standing on the ring band must be hit");

            // The hole is not a hit, which is what makes the test above mean something.
            var inHole = Hit(ring, child, float2.zero, 1f);
            Assert.IsFalse(inHole, "the middle of the ring is empty and must not register");
        }

        private static bool Hit(ShapePresetEntry entry, RectTransform2D transform, float2 point, float radius)
        {
            var ids = new NativeArray<ObjectId>(1, Allocator.Temp);
            var shapeIndex2Index = new NativeArray<int>(1, Allocator.Temp);
            var transforms = new NativeArray<RectTransform2D>(1, Allocator.Temp);
            var colliderIds = new NativeArray<ShapeId>(1, Allocator.Temp);
            var activeMasks = new NativeArray<bool>(1, Allocator.Temp);
            var composite = new NativeListedHashMap<ShapeId, TriangleShapeState>(4, 8, Allocator.Temp);
            var hitCounter = new NativeReference<int>(0, Allocator.Temp);
            var result = new NativeReference<CollisionResult>(default, Allocator.Temp);

            try
            {
                ids[0] = new ObjectId(1585);
                shapeIndex2Index[0] = 0;
                transforms[0] = transform;
                colliderIds[0] = entry.ShapeId;
                activeMasks[0] = true;

                var triangles = entry.Triangles;
                composite.AddRange(entry.ShapeId, triangles, triangles.Count);

                var job = new CollisionCircleShapeJob
                {
                    CircleData = new CircleCollisionData(point, radius),
                    Ids = ids,
                    ShapeSpace = new ShapeIndexSpace(1, 1, 1),
                    ShapeIndex2Index = shapeIndex2Index,
                    CompositeShapes = composite,
                    GlobalTransforms = transforms,
                    GlobalActiveMasks = activeMasks,
                    ColliderIds = colliderIds,
                    HitCounter = hitCounter,
                    Result = result,
                };
                job.Execute(0);

                return hitCounter.Value > 0;
            }
            finally
            {
                ids.Dispose();
                shapeIndex2Index.Dispose();
                transforms.Dispose();
                colliderIds.Dispose();
                activeMasks.Dispose();
                composite.Dispose();
                hitCounter.Dispose();
                result.Dispose();
            }
        }
    }
}
