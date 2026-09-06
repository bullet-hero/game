using System.Collections.Generic;
using BH.SDK.Models.Data;
using BH.SDK.Models.Objects;
using BH.SDK.Models.Primitives;
using BH.SDK.Models.Resources;
using BH.SDK.Models.Values;
using BH.Services.GameEditor.Utils;
using NUnit.Framework;

namespace BH.Services.GameEditor.Tests
{
    // WHAT IS BEING TESTED IS AN EXCLUSION AS MUCH AS AN INCLUSION. The preset column already
    // carries the built-in forms whose centre of mass is not their box centre, and the centre cell
    // of the anchor grid beside it already IS the box centre - so a level shape that balances on
    // its box centre, or one the built-in column already answers, must not add a button. A second
    // button for a point already on screen only raises the question of which to press.

    /// <summary>
    /// ShapePivotPresetFactory.CollectPivotShapes - which of the selected objects' own level-defined
    /// shapes earn a "pivot on this shape's centre of mass" button.
    /// </summary>
    [TestFixture]
    public class ShapePivotPresetFactoryTests
    {
        private static CompositeShape Triangle(ShapeId id) => new(id, "triangle",
            new List<Vector2Value> { new(-0.5f, -0.5f), new(0.5f, -0.5f), new(0f, 0.5f) },
            new List<int> { 0, 1, 2 });

        private static CompositeShape Square(ShapeId id) => new(id, "square",
            new List<Vector2Value>
            {
                new(-0.5f, -0.5f), new(0.5f, -0.5f), new(0.5f, 0.5f), new(-0.5f, 0.5f),
            },
            new List<int> { 0, 1, 2, 0, 2, 3 });

        private static LevelResources ResourcesWith(params CompositeShape[] shapes)
        {
            var resources = new LevelResources();
            foreach (var shape in shapes) resources.CompositeShapes.Add(shape.ShapeId, shape);
            return resources;
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void CollectPivotShapes_ReturnsTheLevelShapeAnObjectDraws()
        {
            var id = ShapeId.NewId();
            var resources = ResourcesWith(Triangle(id));
            var obj = new ShapeObject { ShapeId = id };

            var result = new List<CompositeShape>();
            ShapePivotPresetFactory.CollectPivotShapes(new[] { obj }, resources, result);

            Assert.AreEqual(1, result.Count);
            Assert.AreEqual(id, result[0].ShapeId);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void CollectPivotShapes_SkipsAShapeThatBalancesOnItsBoxCentre()
        {
            var id = ShapeId.NewId();
            var resources = ResourcesWith(Square(id));
            var obj = new ShapeObject { ShapeId = id };

            var result = new List<CompositeShape>();
            ShapePivotPresetFactory.CollectPivotShapes(new[] { obj }, resources, result);

            Assert.IsEmpty(result);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void CollectPivotShapes_SkipsABuiltInShape()
        {
            // Not in the level's own collection, so it is game-defined and the form column beside
            // the grid is what answers it.
            var obj = new ShapeObject { ShapeId = ShapeId.Triangle.Fill };

            var result = new List<CompositeShape>();
            ShapePivotPresetFactory.CollectPivotShapes(new[] { obj }, new LevelResources(), result);

            Assert.IsEmpty(result);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void CollectPivotShapes_ReadsTheColliderAsWellAsTheDrawnShape()
        {
            // The pivot is one point and both the mesh and the hitbox are mapped through it
            // (CollisionUtils.LocalToGlobalFast), so a hitbox an author wants to spin about its own
            // balance point is the same question as a silhouette.
            var drawn = ShapeId.NewId();
            var hit = ShapeId.NewId();
            var resources = ResourcesWith(Triangle(drawn), Triangle(hit));
            var obj = new ShapeObject { ShapeId = drawn, ColliderId = hit };

            var result = new List<CompositeShape>();
            ShapePivotPresetFactory.CollectPivotShapes(new[] { obj }, resources, result);

            Assert.AreEqual(2, result.Count);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void CollectPivotShapes_ListsOneSharedShapeOnce()
        {
            var id = ShapeId.NewId();
            var resources = ResourcesWith(Triangle(id));
            var first = new ShapeObject { ShapeId = id };
            var second = new ShapeObject { ShapeId = id, ColliderId = id };

            var result = new List<CompositeShape>();
            ShapePivotPresetFactory.CollectPivotShapes(new[] { first, second }, resources, result);

            Assert.AreEqual(1, result.Count);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void CollectPivotShapes_ClearsWhatItIsHanded()
        {
            var result = new List<CompositeShape> { Triangle(ShapeId.NewId()) };

            ShapePivotPresetFactory.CollectPivotShapes(null, null, result);

            Assert.IsEmpty(result);
        }
    }
}
