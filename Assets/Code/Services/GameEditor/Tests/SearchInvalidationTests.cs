using System.Collections.Generic;
using BH.GameEditor.Base;
using BH.GameEditor.Operations;
using BH.GameEditor.Operations.Keyframes;
using BH.GameEditor.Operations.Objects;
using BH.GameEditor.Operations.Resources;
using BH.SDK.Models.Primitives;
using BH.Services.GameEditor.Utils;
using NUnit.Framework;
using BH.Services.Shared.Search.Models;

namespace BH.Services.GameEditor.Tests
{
    /// <summary>
    /// SearchInvalidation's routing table: which operation invalidates which domain, and which of
    /// them may be patched by id instead of rebuilt. The two facts worth pinning are that an
    /// unrecognised operation falls back to rebuilding everything (correct, merely slow, and the
    /// reason a new OpXxx elsewhere cannot silently desync the index), and that being
    /// IObjectTargetedOperation is NOT the same as touching one object.
    /// </summary>
    public class SearchInvalidationTests
    {
        private readonly List<ObjectId> _patched = new();

        [SetUp]
        public void SetUp() => _patched.Clear();

        private static ObjectId Id(int value) => new(value);

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Resolve_Null_InvalidatesNothing()
        {
            var result = SearchInvalidation.Resolve(null, _patched);

            Assert.IsTrue(result.IsEmpty);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Resolve_TargetedEdit_PatchesThatObjectOnly()
        {
            var operation = new OpLevelObjectName();
            operation.Init(Id(7), "renamed");

            var result = SearchInvalidation.Resolve(operation, _patched);

            Assert.AreEqual(SearchDomainMask.Object, result.FullRebuild);
            Assert.AreEqual(1, result.PatchedCount);
            Assert.AreEqual(Id(7), _patched[0]);
        }

        // A delete names one object and takes a placement's materialized children with it, so patching
        // the named id would leave the index describing objects that no longer exist.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Resolve_Delete_RebuildsInsteadOfPatching()
        {
            var operation = new OpLevelDeleteObject();
            operation.Init(Id(7));

            var result = SearchInvalidation.Resolve(operation, _patched);

            Assert.AreEqual(SearchDomainMask.Object, result.FullRebuild);
            Assert.AreEqual(0, result.PatchedCount);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Resolve_Split_RebuildsInsteadOfPatching()
        {
            var result = SearchInvalidation.Resolve(new OpLevelObjectSplit(), _patched);

            Assert.AreEqual(SearchDomainMask.Object, result.FullRebuild);
            Assert.AreEqual(0, result.PatchedCount);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Resolve_PrefabIdChange_RebuildsInsteadOfPatching()
        {
            var result = SearchInvalidation.Resolve(new OpLevelObjectPrefabId(), _patched);

            Assert.AreEqual(SearchDomainMask.Object, result.FullRebuild);
            Assert.AreEqual(0, result.PatchedCount);
        }

        // Before its first Redo a creation has no id yet, and after an Undo its id names an object
        // that is gone. Both are safe because a patch is a re-read of the scope, never a blind write.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Resolve_UnexecutedCreation_DirtiesObjectsWithoutPatching()
        {
            var result = SearchInvalidation.Resolve(new OpLevelCreateRectObject(), _patched);

            Assert.AreEqual(SearchDomainMask.Object, result.FullRebuild);
            Assert.AreEqual(0, result.PatchedCount);
        }

        // A seeded prefab placement writes a whole materialized subtree, so the one id it could name
        // is not what changed - it has to rebuild, exactly like OpLevelObjectPrefabId above.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Resolve_SeededPrefabCreation_RebuildsInsteadOfPatching()
        {
            var operation = new OpLevelCreatePrefabObject();
            operation.Init(0, ObjectId.Null, PrefabId.NewGuid());

            var result = SearchInvalidation.Resolve(operation, _patched);

            Assert.AreEqual(SearchDomainMask.Object, result.FullRebuild);
            Assert.AreEqual(0, result.PatchedCount);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Resolve_UnseededPrefabCreation_StaysAnOrdinaryCreation()
        {
            var operation = new OpLevelCreatePrefabObject();
            operation.Init(0, ObjectId.Null);

            var result = SearchInvalidation.Resolve(operation, _patched);

            Assert.IsFalse(operation.SeedsPlacement);
            Assert.AreEqual(SearchDomainMask.Object, result.FullRebuild);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Resolve_KeyframeEdit_DirtiesNothing()
        {
            var result = SearchInvalidation.Resolve(new OpKeyPosition(), _patched);

            Assert.AreEqual(SearchDomainMask.None, result.FullRebuild,
                "no entry carries a keyframe, so nothing about the index went stale");
            Assert.AreEqual(0, result.PatchedCount);
        }

        // The audio family is the one keyframe family that still dirties something, and only its own
        // domain: the row it draws is a track's name and span, which sit on the LevelTrack a volume
        // key hangs off. Conservative rather than derived, and cheap - there are a handful of tracks.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Resolve_AudioKeyframeEdit_DirtiesTheTrackDomainOnly()
        {
            var result = SearchInvalidation.Resolve(new OpKeyVolume(), _patched);

            Assert.AreEqual(SearchDomainMask.AudioTrack, result.FullRebuild);
            Assert.AreEqual(0, result.PatchedCount);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Resolve_ResourceEdit_DirtiesThatResourceDomainOnly()
        {
            Assert.AreEqual(SearchDomainMask.Texture,
                SearchInvalidation.Resolve(new OpLevelAddTextureResource(), _patched).FullRebuild);

            Assert.AreEqual(SearchDomainMask.Shape,
                SearchInvalidation.Resolve(new OpLevelRemoveShapeResource(), _patched).FullRebuild);

            Assert.AreEqual(SearchDomainMask.Theme,
                SearchInvalidation.Resolve(new OpLevelUpdateThemeResource(), _patched).FullRebuild);
        }

        // A template edit re-materializes every placement of it, so the objects those placements own
        // go stale alongside the prefab list itself.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Resolve_PrefabResourceEdit_DirtiesObjectsToo()
        {
            var result = SearchInvalidation.Resolve(new OpLevelUpdatePrefabResource(), _patched);

            Assert.AreEqual(SearchDomainMask.Prefab | SearchDomainMask.Object, result.FullRebuild);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Resolve_Paste_DirtiesObjectsRatherThanEverything()
        {
            var result = SearchInvalidation.Resolve(new OpLevelPasteObjects(), _patched);

            Assert.AreEqual(SearchDomainMask.Object, result.FullRebuild);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Resolve_Group_UnionsItsChildren()
        {
            var group = new OpGroup();
            group.Init("op_test_group");

            var rename = new OpLevelObjectName();
            rename.Init(Id(3), "a");
            group.Add(rename);

            var second = new OpLevelObjectName();
            second.Init(Id(4), "b");
            group.Add(second);

            group.Add(new OpLevelAddTextureResource());

            var result = SearchInvalidation.Resolve(group, _patched);

            Assert.AreEqual(SearchDomainMask.Object | SearchDomainMask.Texture, result.FullRebuild);
            Assert.AreEqual(2, result.PatchedCount);
            CollectionAssert.AreEquivalent(new[] { Id(3), Id(4) }, _patched);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Resolve_NestedGroup_RecursesAllTheWayDown()
        {
            var inner = new OpGroup();
            inner.Init("inner");
            var rename = new OpLevelObjectName();
            rename.Init(Id(9), "a");
            inner.Add(rename);

            var outer = new OpGroup();
            outer.Init("outer");
            outer.Add(inner);

            var result = SearchInvalidation.Resolve(outer, _patched);

            Assert.AreEqual(SearchDomainMask.Object, result.FullRebuild);
            Assert.AreEqual(1, result.PatchedCount);
            Assert.AreEqual(Id(9), _patched[0]);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Resolve_EmptyGroup_InvalidatesNothing()
        {
            var group = new OpGroup();
            group.Init("empty");

            Assert.IsTrue(SearchInvalidation.Resolve(group, _patched).IsEmpty);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Resolve_AppendsRatherThanClearing()
        {
            _patched.Add(Id(1));

            var rename = new OpLevelObjectName();
            rename.Init(Id(2), "a");

            var result = SearchInvalidation.Resolve(rename, _patched);

            Assert.AreEqual(1, result.PatchedCount, "the count is what THIS call added");
            Assert.AreEqual(2, _patched.Count, "the caller owns the list and clears it itself");
        }
    }
}
