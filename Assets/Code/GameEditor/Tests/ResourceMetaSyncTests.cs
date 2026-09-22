using BH.GameEditor.Base;
using BH.SDK.Models;
using BH.SDK.Models.Enums.Meta;
using BH.SDK.Models.Enums.Resources;
using BH.SDK.Models.Meta;
using BH.SDK.Models.Primitives.Resources;
using BH.SDK.Models.Values;
using BH.SDK.Rules;
using BH.SDK.Utils;
using NUnit.Framework;

namespace BH.GameEditor.Tests
{
    /// <summary>
    /// ResourceMetaSync: the licensing record an import creates, and the exact shape of undoing it.
    /// Every case here is one an Undo can hit, since the whole type exists to be reversible.
    /// </summary>
    public class ResourceMetaSyncTests
    {
        private const string HashA = "sha256:ba7816bf8f01cfea414140de5dae2223b00361a396177a9cb410ff61f20015ad";
        private const string HashB = "sha256:e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855";

        private static readonly TypedResourceId Id = new(-1);

        #region Ensure

        // The record an import leaves behind is empty apart from identity and hash, and its license
        // reads as unknown - which is what makes a publish profile refuse it until somebody fills it
        // in, rather than shipping a level that claims terms nobody checked.

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void TestEnsureCreatesUnspecifiedRecord()
        {
            var meta = new LevelMeta();

            var record = ResourceMetaSync.Ensure(meta, ResourceType.Audio, Id, out var created);

            Assert.IsTrue(created);
            Assert.AreEqual(1, meta.ResourcesMeta.Count);
            Assert.AreEqual(ResourceType.Audio, record.ResourceType);
            Assert.AreEqual(Id, record.ResourceId);
            Assert.IsInstanceOf<NoSpecifiedLicense>(record.ResourceLicense);
            Assert.IsEmpty(record.ResourceHashes);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void TestEnsureReusesExistingRecord()
        {
            var meta = new LevelMeta();
            var first = ResourceMetaSync.Ensure(meta, ResourceType.Audio, Id, out _);
            first.ResourceTitle = new StringValue("a track the author already described");

            var second = ResourceMetaSync.Ensure(meta, ResourceType.Audio, Id, out var created);

            Assert.IsFalse(created);
            Assert.AreSame(first, second);
            Assert.AreEqual(1, meta.ResourcesMeta.Count);
        }

        // Same numeric id in two families is two different resources - the type is the only thing
        // disambiguating an otherwise untyped id.

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void TestEnsureSeparatesResourceFamilies()
        {
            var meta = new LevelMeta();

            ResourceMetaSync.Ensure(meta, ResourceType.Audio, Id, out _);
            ResourceMetaSync.Ensure(meta, ResourceType.Texture, Id, out var created);

            Assert.IsTrue(created);
            Assert.AreEqual(2, meta.ResourcesMeta.Count);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void TestEnsureRefusesPastTheCap()
        {
            var meta = new LevelMeta();
            for (var i = 1; i <= LevelRules.MaxResourcesMeta; i++)
                ResourceMetaSync.Ensure(meta, ResourceType.Audio, new TypedResourceId(-i), out _);

            var record = ResourceMetaSync.Ensure(meta, ResourceType.Audio,
                new TypedResourceId(-LevelRules.MaxResourcesMeta - 1), out var created);

            Assert.IsNull(record);
            Assert.IsFalse(created);
            Assert.AreEqual(LevelRules.MaxResourcesMeta, meta.ResourcesMeta.Count);
        }

        #endregion

        #region Hashes

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void TestAddHash()
        {
            var meta = new LevelMeta();
            var record = ResourceMetaSync.Ensure(meta, ResourceType.Audio, Id, out _);

            Assert.IsTrue(ResourceMetaSync.AddHash(record, HashA));
            Assert.AreEqual(1, record.ResourceHashes.Count);
            Assert.AreEqual(HashA, record.ResourceHashes[0]);
        }

        // Re-importing the same file must not stack the same digest, and a digest that arrived from
        // a tool printing uppercase hex is the same digest.

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void TestAddHashIsIdempotent()
        {
            var meta = new LevelMeta();
            var record = ResourceMetaSync.Ensure(meta, ResourceType.Audio, Id, out _);

            Assert.IsTrue(ResourceMetaSync.AddHash(record, HashA));
            Assert.IsFalse(ResourceMetaSync.AddHash(record, HashA));
            Assert.IsFalse(ResourceMetaSync.AddHash(record, HashA.ToUpperInvariant()));
            Assert.AreEqual(1, record.ResourceHashes.Count);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void TestAddHashRejectsMalformedValues()
        {
            var meta = new LevelMeta();
            var record = ResourceMetaSync.Ensure(meta, ResourceType.Audio, Id, out _);

            Assert.IsFalse(ResourceMetaSync.AddHash(record, null));
            Assert.IsFalse(ResourceMetaSync.AddHash(record, string.Empty));
            Assert.IsFalse(ResourceMetaSync.AddHash(record, "not-a-hash"));
            Assert.IsFalse(ResourceMetaSync.AddHash(null, HashA));
            Assert.IsEmpty(record.ResourceHashes);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void TestRemoveHashLeavesOthers()
        {
            var meta = new LevelMeta();
            var record = ResourceMetaSync.Ensure(meta, ResourceType.Audio, Id, out _);
            ResourceMetaSync.AddHash(record, HashA);
            ResourceMetaSync.AddHash(record, HashB);

            ResourceMetaSync.RemoveHash(record, HashA);

            Assert.AreEqual(1, record.ResourceHashes.Count);
            Assert.IsTrue(ContentHashUtils.Matches(HashB, record.ResourceHashes[0]));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void TestAddHashStopsAtTheCap()
        {
            var meta = new LevelMeta();
            var record = ResourceMetaSync.Ensure(meta, ResourceType.Audio, Id, out _);
            for (var i = 0; i < ResourceRules.MaxHashes; i++)
                record.ResourceHashes.Add(ContentHashUtils.Sha256(new[] { (byte)i }));

            Assert.IsFalse(ResourceMetaSync.AddHash(record, HashA));
            Assert.AreEqual(ResourceRules.MaxHashes, record.ResourceHashes.Count);
        }

        #endregion

        #region Undo shapes

        // The two halves of an Undo, which are not the same operation: an import that created the
        // record drops the whole thing, one that only added a digest to a record the author already
        // owned must leave every word they typed in place.

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void TestUndoOfCreatedRecord()
        {
            var meta = new LevelMeta();
            var record = ResourceMetaSync.Ensure(meta, ResourceType.Audio, Id, out var created);
            ResourceMetaSync.AddHash(record, HashA);

            Assert.IsTrue(created);
            ResourceMetaSync.Remove(meta, ResourceType.Audio, Id);

            Assert.IsEmpty(meta.ResourcesMeta);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void TestUndoOfHashOnlyImport()
        {
            var meta = new LevelMeta();
            var existing = ResourceMetaSync.Ensure(meta, ResourceType.Audio, Id, out _);
            existing.ResourceTitle = new StringValue("described by hand");
            existing.ResourceLicense = new TypicalLicense(TypicalLicenseType.CC0_1_0);

            var record = ResourceMetaSync.Ensure(meta, ResourceType.Audio, Id, out var created);
            var added = ResourceMetaSync.AddHash(record, HashA);

            Assert.IsFalse(created);
            Assert.IsTrue(added);

            ResourceMetaSync.RemoveHash(record, HashA);

            Assert.AreEqual(1, meta.ResourcesMeta.Count);
            Assert.IsEmpty(record.ResourceHashes);
            Assert.IsInstanceOf<TypicalLicense>(record.ResourceLicense);
        }

        #endregion

        #region TryRemove and Insert

        // Deleting a resource deletes its record, so the pair below is what keeps that reversible:
        // TryRemove hands back everything nothing else can reconstruct, and Insert puts it at the
        // index it held rather than at the end - list order decides which featured record a level
        // card credits (ResourceCreditUtils).

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void TestTryRemoveReportsTheRecordAndItsIndex()
        {
            var meta = new LevelMeta();
            ResourceMetaSync.Ensure(meta, ResourceType.Texture, new TypedResourceId(-1), out _);
            var target = ResourceMetaSync.Ensure(meta, ResourceType.Audio, new TypedResourceId(-2), out _);
            target.ResourceTitle = new StringValue("typed by hand");
            ResourceMetaSync.Ensure(meta, ResourceType.Font, new TypedResourceId(-3), out _);

            var removed = ResourceMetaSync.TryRemove(meta, ResourceType.Audio, new TypedResourceId(-2),
                out var record, out var index);

            Assert.IsTrue(removed);
            Assert.AreSame(target, record);
            Assert.AreEqual(1, index);
            Assert.AreEqual(2, meta.ResourcesMeta.Count);
            Assert.IsFalse(ResourceMetaSync.TryFind(meta, ResourceType.Audio, new TypedResourceId(-2), out _));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void TestTryRemoveOfAnAbsentRecordReportsNothing()
        {
            var meta = new LevelMeta();
            ResourceMetaSync.Ensure(meta, ResourceType.Audio, Id, out _);

            var removed = ResourceMetaSync.TryRemove(meta, ResourceType.Texture, Id,
                out var record, out var index);

            Assert.IsFalse(removed);
            Assert.IsNull(record);
            Assert.AreEqual(-1, index);
            Assert.AreEqual(1, meta.ResourcesMeta.Count);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void TestInsertRestoresTheRecordWhereItWas()
        {
            var meta = new LevelMeta();
            ResourceMetaSync.Ensure(meta, ResourceType.Texture, new TypedResourceId(-1), out _);
            var target = ResourceMetaSync.Ensure(meta, ResourceType.Audio, new TypedResourceId(-2), out _);
            target.ResourceLicense = new TypicalLicense(TypicalLicenseType.CC0_1_0);
            ResourceMetaSync.Ensure(meta, ResourceType.Font, new TypedResourceId(-3), out _);

            ResourceMetaSync.TryRemove(meta, ResourceType.Audio, new TypedResourceId(-2),
                out var record, out var index);
            ResourceMetaSync.Insert(meta, index, record);

            Assert.AreEqual(3, meta.ResourcesMeta.Count);
            Assert.AreSame(target, meta.ResourcesMeta[1]);
            Assert.IsInstanceOf<TypicalLicense>(meta.ResourcesMeta[1].ResourceLicense);
        }

        // An undo does not run against the list the index was taken from - a grouped delete drops
        // several, and the author may have added or removed more in between. The clamp is what keeps
        // that a near-miss rather than a throw.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void TestInsertPastTheEndLandsAtTheEnd()
        {
            var meta = new LevelMeta();
            var target = ResourceMetaSync.Ensure(meta, ResourceType.Audio, Id, out _);
            ResourceMetaSync.TryRemove(meta, ResourceType.Audio, Id, out var record, out _);

            ResourceMetaSync.Insert(meta, 7, record);

            Assert.AreEqual(1, meta.ResourcesMeta.Count);
            Assert.AreSame(target, meta.ResourcesMeta[0]);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void TestInsertOfNothingChangesNothing()
        {
            var meta = new LevelMeta();
            ResourceMetaSync.Ensure(meta, ResourceType.Audio, Id, out _);

            ResourceMetaSync.Insert(meta, 0, null);
            ResourceMetaSync.Insert(meta, -1, new ResourceMeta());

            Assert.AreEqual(1, meta.ResourcesMeta.Count);
        }

        #endregion
    }
}