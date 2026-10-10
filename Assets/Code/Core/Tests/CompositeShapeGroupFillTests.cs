using BH.Core.Models.Groups;
using BH.Core.Models.Scriptables;
using NUnit.Framework;
using UnityEditor;

namespace BH.Core.Tests
{
    // Render reads the baked Mesh, collision the triangle soup: a shape missing from the group still draws
    // but is unhittable. The SMALL shipped capacities (16/16) are deliberate: they force the grow-and-move.

    /// <summary> Every built-in shape survives the fill LevelStateBuilder.AddCompositeShapes does. </summary>
    [TestFixture]
    public class CompositeShapeGroupFillTests
    {
        private const string AssetPath =
            "Assets/Settings/Root/ShapePresetLibraryScriptable.asset";

        // The values ResourceSettings.asset actually ships with.
        private const int CompositeShapeCapacity = 16;
        private const int ShapeKeysCapacity = 16;

        private ShapePresetLibraryScriptable _library;

        [SetUp]
        public void SetUp()
        {
            _library = AssetDatabase.LoadAssetAtPath<ShapePresetLibraryScriptable>(AssetPath);
            Assert.That(_library, Is.Not.Null, $"No shape preset library at {AssetPath}");
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Extreme)]
        public void EveryPreset_ReadsBackWithItsOwnTriangles()
        {
            var group = new CompositeShapeGroup(CompositeShapeCapacity, ShapeKeysCapacity);
            try
            {
                foreach (var entry in _library.Entries)
                {
                    if (entry == null) continue;
                    var triangles = entry.Triangles;
                    group.Add(entry.ShapeId, triangles, triangles.Count);
                }

                foreach (var entry in _library.Entries)
                {
                    if (entry == null) continue;

                    var present = group.CompositeShapes.TryGetSlice(entry.ShapeId, out var slice);
                    Assert.That(present, Is.True, $"{entry.Name}: not in the group at all");
                    Assert.That(slice.Length, Is.EqualTo(entry.Triangles.Count),
                        $"{entry.Name}: {slice.Length} triangles read back, {entry.Triangles.Count} written");

                    // Value equality, not just the count: a sub-list moved during a grow and left
                    // its old offset behind reads the right LENGTH out of someone else's data.
                    for (var i = 0; i < slice.Length; i++)
                    {
                        var expected = entry.Triangles[i];
                        var actual = slice[i];
                        Assert.That(actual.point1.Equals(expected.point1)
                                    && actual.point2.Equals(expected.point2)
                                    && actual.point3.Equals(expected.point3), Is.True,
                            $"{entry.Name}: triangle {i} came back as another shape's geometry");
                    }
                }
            }
            finally
            {
                group.Dispose();
            }
        }
    }
}
