using BH.Core;
using BH.Core.Services;
using BH.GameEditor.Base;
using BH.GameEditor.Operations;
using BH.GameEditor.Services;
using BH.SDK.Models;
using BH.SDK.Models.SettingGroups;
using NUnit.Framework;
using UnityEngine;

namespace BH.GameEditor.Tests
{
    // The ordering inside OperationPool.Release is the entire subject here: the pool's own
    // OnRelease hook runs operation.Reset(), and OpGroup.Reset() empties its child list, so reading
    // Children after that point yields nothing and every child would leak out of the pool for good.
    // Renting the same instances back afterwards is what proves they were returned.
    public class OperationPoolCompositeTests
    {
        // Parameterless by necessity - OperationPool's static constructor Activator.CreateInstances
        // every non-abstract LevelEditorOperation in the AppDomain, this one included. See
        // OpGroupTests.TestOp's own comment.
        private class PoolTestOp : LevelEditorOperation
        {
            public override string OperationNameKey => "test_op_OperationPoolCompositeTests";

            public override void Redo(Level level, LevelMeta meta, ref LevelState levelState) { }
            public override void Undo(Level level, LevelMeta meta, ref LevelState levelState) { }
        }

        // Neither collaborator is dereferenced by anything these tests touch - OperationPool only
        // null-checks them and hands them to Construct - so null innards are enough and no Level,
        // GameResources or RegistryManager has to exist.
        private static OperationPool MakePool()
        {
            var settings = ScriptableObject.CreateInstance<LevelEditorSettings>();
            var builder = new LevelStateBuilder(null, null, null, null);
            var materializer = new PrefabMaterializer(builder, null);
            return new OperationPool(settings, builder, materializer, new GameEditorSettings());
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Release_ReturnsChildrenBeforeResettingGroup()
        {
            using var pool = MakePool();

            var group = pool.Get<OpGroup>();
            var first = pool.Get<PoolTestOp>();
            var second = pool.Get<PoolTestOp>();
            group.Add(first);
            group.Add(second);

            pool.Release(group);

            Assert.AreEqual(0, group.Count, "the group itself was reset");
            Assert.That(new[] { pool.Get<PoolTestOp>(), pool.Get<PoolTestOp>() },
                Is.EquivalentTo(new[] { first, second }), "both children came back from the pool");
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Release_RecursesThroughNestedGroups()
        {
            using var pool = MakePool();

            var outer = pool.Get<OpGroup>();
            var inner = pool.Get<OpGroup>();
            var leaf = pool.Get<PoolTestOp>();
            inner.Add(leaf);
            outer.Add(inner);

            pool.Release(outer);

            Assert.AreEqual(0, inner.Count, "the inner group was reset too");
            Assert.AreSame(leaf, pool.Get<PoolTestOp>(), "the nested leaf came back from the pool");
            Assert.That(new[] { pool.Get<OpGroup>(), pool.Get<OpGroup>() },
                Is.EquivalentTo(new[] { outer, inner }), "both groups came back from the pool");
        }
    }
}
