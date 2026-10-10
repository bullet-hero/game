using BH.Core;
using BH.Core.Services;
using BH.GameEditor.Base;
using BH.GameEditor.Services;
using BH.SDK.Models;
using BH.SDK.Models.SettingGroups;
using NUnit.Framework;
using UnityEngine;

namespace BH.GameEditor.Tests
{
    // A caption is copied onto the node like the name key, and leaves it when the node is evicted.
    public class OperationCaptionTests
    {
        private const int NoObjectBudget = 0;

        // Parameterless by necessity: OperationPool instantiates every LevelEditorOperation subclass.
        private class CaptionTestOp : LevelEditorOperation
        {
            public string Caption;

            public override string OperationNameKey => "test_op_OperationCaptionTests";

            public override string OperationCaption => Caption;

            public override void Redo(Level level, LevelMeta meta, ref LevelState levelState)
            {
            }

            public override void Undo(Level level, LevelMeta meta, ref LevelState levelState)
            {
            }

            public override void Reset()
            {
                Caption = null;
                base.Reset();
            }
        }

        private static OperationPool MakePool()
        {
            var settings = ScriptableObject.CreateInstance<LevelEditorSettings>();
            var builder = new LevelStateBuilder(null, null, null, null);
            var materializer = new PrefabMaterializer(builder, null);
            return new OperationPool(settings, builder, materializer, new GameEditorSettings());
        }

        private static OperationNode AddWithCaption(OperationGraph graph, OperationPool pool, string caption)
        {
            var op = pool.Get<CaptionTestOp>();
            op.Caption = caption;
            return graph.Add(op);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Add_CopiesTheCaptionOntoTheNode()
        {
            using var pool = MakePool();
            var graph = new OperationGraph(pool, 64, NoObjectBudget);

            var node = AddWithCaption(graph, pool, "Chorus 1");

            Assert.AreEqual("Chorus 1", node.Caption);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Add_WithoutACaption_LeavesTheNodeCaptionNull()
        {
            using var pool = MakePool();
            var graph = new OperationGraph(pool, 64, NoObjectBudget);

            var node = AddWithCaption(graph, pool, null);

            Assert.IsNull(node.Caption);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Caption_OutlivesTheOperationBehindIt()
        {
            using var pool = MakePool();
            var graph = new OperationGraph(pool, 64, NoObjectBudget);

            var node = AddWithCaption(graph, pool, "kept");
            ((CaptionTestOp)node.Operation).Caption = "changed afterwards";

            Assert.AreEqual("kept", node.Caption);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Eviction_ClearsTheCaptionOfWhatLeft_AndOfTheSlidRoot()
        {
            using var pool = MakePool();
            var graph = new OperationGraph(pool, 3, NoObjectBudget);

            var first = AddWithCaption(graph, pool, "first");
            AddWithCaption(graph, pool, "second");
            AddWithCaption(graph, pool, "third");
            var last = AddWithCaption(graph, pool, "fourth");

            Assert.IsTrue(graph.IsTruncated, "the budget must have moved the root");
            Assert.IsNull(first.Caption, "an evicted node is reset");
            Assert.IsNull(graph.Root.Caption, "the slid root names no operation any more");
            Assert.AreEqual("fourth", last.Caption);
        }
    }
}
