using System.Collections.Generic;
using System.Reflection;
using BH.Core.Models.Scriptables;
using BH.Core.Models.States;
using NUnit.Framework;
using UnityEditor;

namespace BH.Core.Tests
{
    // THE ASSET IS GENERATED OUTPUT, and that is exactly why it is asserted against: nothing reviews
    // three megabytes of emitted YAML, and every consumer of an entry reads a DIFFERENT half of it -
    // rendering takes the baked Mesh, collision and every editor preview take Vertices/Indices
    // through Triangles. A half that came back empty would therefore leave a shape that draws in the
    // game and is invisible in the editor's own previews, with nothing failing anywhere.

    /// <summary> The built-in shape library asset carries both halves of every entry. </summary>
    [TestFixture]
    public class ShapePresetLibraryAssetTests
    {
        private const string AssetPath =
            "Assets/Settings/PresetsShapes/ShapePresetLibraryScriptable.asset";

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
        [Category(Metadata.Category.Normal)]
        public void Library_HasEntries()
        {
            Assert.That(_library.Count, Is.GreaterThan(0));
            Assert.That(_library.Entries.Count, Is.EqualTo(_library.Count));
        }

        // Vertices and Indices are what Triangles is materialized from, so all three are asserted
        // rather than only the last: an empty Triangles says nothing about WHICH half did not
        // deserialize, and that is the whole question when this fails.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void EveryEntry_HasGeometry()
        {
            for (var i = 0; i < _library.Entries.Count; i++)
            {
                var entry = _library.Entries[i];
                Assert.That(entry, Is.Not.Null, $"entry {i} is null");

                var name = entry.Name;
                Assert.That(entry.Vertices, Is.Not.Empty, $"{name}: no vertices");
                Assert.That(entry.Indices, Is.Not.Empty, $"{name}: no indices");
                Assert.That(entry.Indices.Count % 3, Is.Zero, $"{name}: indices are not triples");
                Assert.That(entry.Triangles, Is.Not.Empty, $"{name}: no triangles");
                Assert.That(entry.Triangles.Count, Is.EqualTo(entry.Indices.Count / 3), name);
                Assert.That(entry.Mesh, Is.Not.Null, $"{name}: no baked mesh");
            }
        }

        // WHAT THE ENTRY'S TRIANGLE CACHE MAY NEVER DO, pinned by poisoning it exactly the way Unity
        // did: an EMPTY cache is not an answer. The entry is filled by the engine - the object
        // exists holding its initializers' empty lists before _indices arrives - so a read landing
        // in that window used to cache zero triangles and hand them out forever, leaving a preset
        // that draws perfectly and cannot be hit.
        //
        // Reflection because there is no public seam and there should not be one: the cache is an
        // implementation detail whose only contract is that it agrees with the indices. That is
        // what this asserts, and it is machine-independent - EveryEntry_HasGeometry above catches
        // the same defect only on a machine whose imported artifact already carries the poison.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void AnEmptyTriangleCache_IsRebuiltRatherThanBelieved()
        {
            var field = typeof(ShapePresetEntry).GetField("_trianglesCache",
                BindingFlags.NonPublic | BindingFlags.Instance);
            Assert.That(field, Is.Not.Null, "the entry no longer caches its triangles under that name");

            var entry = _library.Entries[0];
            var expected = entry.Indices.Count / 3;
            Assert.That(expected, Is.GreaterThan(0), "the first entry carries no indices to expand");

            field.SetValue(entry, new List<TriangleShapeState>());

            Assert.That(entry.Triangles.Count, Is.EqualTo(expected),
                "an empty cache was handed back as the answer");
        }

        // The id map is what every reader goes through - a preview, a label, the registry. An entry
        // its own id cannot find is indistinguishable from an entry that is not there, and both
        // halves of the editor report that as "(missing)" rather than as a failure.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void EveryEntry_IsFoundByItsOwnId()
        {
            for (var i = 0; i < _library.Entries.Count; i++)
            {
                var entry = _library.Entries[i];
                if (entry == null) continue;

                Assert.That(_library.TryGet(entry.ShapeId, out var found), Is.True, entry.Name);
                Assert.That(found, Is.SameAs(entry), entry.Name);
            }
        }

        // Every index has to address a vertex that exists - an out-of-range one throws inside
        // ExpandTriangles, i.e. on the first preview drawn rather than here.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void EveryIndex_AddressesAVertex()
        {
            for (var i = 0; i < _library.Entries.Count; i++)
            {
                var entry = _library.Entries[i];
                if (entry == null) continue;

                var count = entry.Vertices.Count;
                for (var j = 0; j < entry.Indices.Count; j++)
                {
                    var index = entry.Indices[j];
                    Assert.That(index, Is.InRange(0, count - 1), $"{entry.Name}: index {j}");
                }
            }
        }

        // The bounding-box fit is what the editor's previews and gizmos assume - a canvas maps
        // [-0.5, 0.5] to its own rect, so a shape outside that box is drawn outside the square it
        // was given.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void EveryVertex_SitsInsideTheUnitBox()
        {
            const float epsilon = 1e-3f;

            for (var i = 0; i < _library.Entries.Count; i++)
            {
                var entry = _library.Entries[i];
                if (entry == null) continue;

                for (var j = 0; j < entry.Vertices.Count; j++)
                {
                    var vertex = entry.Vertices[j];
                    Assert.That(vertex.x, Is.InRange(-0.5f - epsilon, 0.5f + epsilon), entry.Name);
                    Assert.That(vertex.y, Is.InRange(-0.5f - epsilon, 0.5f + epsilon), entry.Name);
                }
            }
        }
    }
}
