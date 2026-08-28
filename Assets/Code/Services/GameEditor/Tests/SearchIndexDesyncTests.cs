using System.Collections.Generic;
using BH.SDK.Models.Primitives;
using NUnit.Framework;
using BH.Services.Shared.Search;
using BH.Services.Shared.Search.Models;

namespace BH.Services.GameEditor.Tests
{
    /// <summary>
    /// The desync tests. An incrementally patched index must hold exactly what a rebuild from the same
    /// model would hold - anything else is an index describing objects that moved, changed name or
    /// stopped existing, which is the one failure mode this whole feature can have that looks like
    /// working software.
    ///
    /// Written against SearchDomainIndex rather than SearchIndexService for reach: the service needs a
    /// LevelEditor and a PlayerService to construct, while every decision that could actually desync -
    /// the swap-remove, the id map it has to fix up, add-versus-replace - lives here.
    /// </summary>
    public class SearchIndexDesyncTests
    {
        // A stand-in "model": id -> name. The real source reads RectObjects out of an IObjectScope;
        // what matters to the index is only that an id either resolves to an entry or does not.
        private readonly Dictionary<int, string> _model = new();

        [SetUp]
        public void SetUp() => _model.Clear();

        private static SearchEntry Entry(int id, string name)
            => SearchEntry.OfSpanned(SearchDomain.Object, SearchPayload.FromInt(id),
                name, new FrameSpan(id, 1), kind: SearchContentKind.Rect);

        private bool TryBuild(int id, out SearchEntry entry)
        {
            if (_model.TryGetValue(id, out var name))
            {
                entry = Entry(id, name);
                return true;
            }

            entry = default;
            return false;
        }

        private SearchDomainIndex Rebuild()
        {
            var index = new SearchDomainIndex();
            index.Clear();
            foreach (var pair in _model) index.Buffer.Add(Entry(pair.Key, pair.Value));
            index.BuildIdMap();
            index.Dirty = false;
            return index;
        }

        private void Patch(SearchDomainIndex index, int id)
        {
            var exists = TryBuild(id, out var entry);
            index.Patch(id, exists, entry);
        }

        // Order carries no meaning - the index is ranked at query time - so equality is over the SET.
        private static void AssertSameContents(SearchDomainIndex patched, SearchDomainIndex rebuilt)
        {
            var a = new Dictionary<int, string>();
            foreach (var entry in patched.Entries) a[entry.Payload.Int] = entry.Title;

            var b = new Dictionary<int, string>();
            foreach (var entry in rebuilt.Entries) b[entry.Payload.Int] = entry.Title;

            CollectionAssert.AreEquivalent(b.Keys, a.Keys, "ids differ from a fresh rebuild");
            foreach (var pair in b) Assert.AreEqual(pair.Value, a[pair.Key], $"name of id {pair.Key}");
        }

        // Every id must still find ITS OWN entry - the assertion the swap-remove exists to satisfy,
        // and the one a set comparison alone would not catch.
        private static void AssertIdMapIntact(SearchDomainIndex index)
        {
            for (var i = 0; i < index.Entries.Count; i++)
            {
                var entry = index.Entries[i];
                Assert.IsTrue(index.TryGetPosition(entry.Payload.Int, out var position),
                    $"id {entry.Payload.Int} is in the list but not in the map");
                Assert.AreEqual(i, position, $"id {entry.Payload.Int} maps to the wrong row");
            }
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Patch_Rename_ReplacesInPlace()
        {
            _model[1] = "a";
            _model[2] = "b";
            var index = Rebuild();

            _model[1] = "renamed";
            Patch(index, 1);

            AssertSameContents(index, Rebuild());
            AssertIdMapIntact(index);
            Assert.AreEqual(2, index.Count, "a rename must not change the count");
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Patch_NewId_IsAdded()
        {
            _model[1] = "a";
            var index = Rebuild();

            _model[2] = "b";
            Patch(index, 2);

            AssertSameContents(index, Rebuild());
            AssertIdMapIntact(index);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Patch_MissingId_IsDropped()
        {
            _model[1] = "a";
            _model[2] = "b";
            _model[3] = "c";
            var index = Rebuild();

            _model.Remove(2);
            Patch(index, 2);

            AssertSameContents(index, Rebuild());
            AssertIdMapIntact(index);
        }

        // The swap-remove's own edge: removing the LAST entry must not try to move it onto itself.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Patch_RemovingTheLastEntry_LeavesTheMapIntact()
        {
            _model[1] = "a";
            _model[2] = "b";
            var index = Rebuild();

            var lastId = index.Entries[^1].Payload.Int;
            _model.Remove(lastId);
            Patch(index, lastId);

            AssertSameContents(index, Rebuild());
            AssertIdMapIntact(index);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Patch_RemovingAnAbsentId_DoesNothing()
        {
            _model[1] = "a";
            var index = Rebuild();

            Patch(index, 999);

            AssertSameContents(index, Rebuild());
            AssertIdMapIntact(index);
        }

        // A creation is undone and redone: the id disappears and comes back. Both are the same
        // re-read, which is exactly why a patch is not a delta.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Patch_UndoThenRedoOfACreation_RoundTrips()
        {
            _model[1] = "a";
            var index = Rebuild();

            _model[2] = "created";
            Patch(index, 2);
            AssertSameContents(index, Rebuild());

            _model.Remove(2); // undo
            Patch(index, 2);
            AssertSameContents(index, Rebuild());

            _model[2] = "created"; // redo
            Patch(index, 2);

            AssertSameContents(index, Rebuild());
            AssertIdMapIntact(index);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Patch_EveryEntryRemovedOneByOne_EmptiesCleanly()
        {
            for (var i = 1; i <= 8; i++) _model[i] = $"o{i}";
            var index = Rebuild();

            for (var i = 1; i <= 8; i++)
            {
                _model.Remove(i);
                Patch(index, i);
                AssertIdMapIntact(index);
            }

            Assert.AreEqual(0, index.Count);
            AssertSameContents(index, Rebuild());
        }

        // The property the whole design rests on, over a long randomised run: whatever sequence of
        // creates, renames and deletes the author performs, the patched index and a fresh rebuild
        // agree. The seed is fixed so a failure is reproducible - this is a regression net, not a
        // fuzzer, and a test that fails on a different case every run cannot be acted on.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Hard)]
        public void Patch_RandomisedEditStream_NeverDivergesFromARebuild()
        {
            const int idSpace = 40;
            const int steps = 4000;

            for (var i = 1; i <= 10; i++) _model[i] = $"seed{i}";
            var index = Rebuild();

            var random = new System.Random(20260816);

            for (var step = 0; step < steps; step++)
            {
                var id = random.Next(1, idSpace + 1);

                switch (random.Next(3))
                {
                    case 0: _model[id] = $"created{step}"; break;   // create or overwrite
                    case 1:
                        if (_model.ContainsKey(id)) _model[id] = $"renamed{step}";
                        break;
                    default: _model.Remove(id); break;
                }

                Patch(index, id);

                // Checked every step rather than at the end: a divergence that heals itself later
                // would otherwise pass, and the step number is what makes a failure diagnosable.
                Assert.AreEqual(_model.Count, index.Count, $"count diverged at step {step}");
                AssertIdMapIntact(index);
            }

            AssertSameContents(index, Rebuild());
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Rebuild_AfterAFullInvalidation_DiscardsEverythingStale()
        {
            _model[1] = "a";
            _model[2] = "b";
            var index = Rebuild();

            // What a level change does: the model is answered by a different level entirely.
            _model.Clear();
            _model[7] = "other level";

            index.Clear();
            foreach (var pair in _model) index.Buffer.Add(Entry(pair.Key, pair.Value));
            index.BuildIdMap();

            AssertSameContents(index, Rebuild());
            AssertIdMapIntact(index);
            Assert.IsFalse(index.TryGetPosition(1, out _), "an id from the previous level survived");
        }
    }
}
