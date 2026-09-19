using BH.SDK.Models.Objects;
using BH.SDK.Models.Primitives;
using BH.SDK.Rules;
using BH.Services.GameEditor.Models;
using NUnit.Framework;

namespace BH.Services.GameEditor.Tests
{
    /// <summary>
    /// PrefabModeStack - the open Prefab Mode sessions. It is what makes a prefab inside a prefab
    /// editable at all: without it Exit had nowhere to return to but the level, so opening a second
    /// template was refused outright. The two refusals it still carries are the interesting part -
    /// a template already open further out would make Pop a guess rather than a return, and the
    /// depth bound is the format's own (PrefabRules.MaxInheritanceLevel), not a second one.
    /// </summary>
    [TestFixture]
    public class PrefabModeStackTests
    {
        private static PrefabModeFrame Frame(PrefabId prefabId)
            => new(prefabId, new Prefab { PrefabId = prefabId }, null);

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Empty_IsInactiveAndHasNoTop()
        {
            var stack = new PrefabModeStack();

            Assert.AreEqual(0, stack.Depth);
            Assert.IsFalse(stack.IsActive);
            Assert.IsNull(stack.Top);
            Assert.IsNull(stack.Pop());
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Push_MakesItTheTop()
        {
            var stack = new PrefabModeStack();
            var id = PrefabId.NewGuid();

            stack.Push(Frame(id));

            Assert.AreEqual(1, stack.Depth);
            Assert.IsTrue(stack.IsActive);
            Assert.AreEqual(id, stack.Top.PrefabId);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Pop_ReturnsToTheOuterFrame()
        {
            var stack = new PrefabModeStack();
            var outer = PrefabId.NewGuid();
            var inner = PrefabId.NewGuid();

            stack.Push(Frame(outer));
            stack.Push(Frame(inner));
            var popped = stack.Pop();

            Assert.AreEqual(inner, popped.PrefabId);
            Assert.AreEqual(1, stack.Depth);
            Assert.AreEqual(outer, stack.Top.PrefabId);
            Assert.IsTrue(stack.IsActive);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void CanPush_RefusesATemplateAlreadyOpen()
        {
            var stack = new PrefabModeStack();
            var open = PrefabId.NewGuid();
            var other = PrefabId.NewGuid();

            stack.Push(Frame(open));

            Assert.IsTrue(stack.Contains(open));
            Assert.IsFalse(stack.CanPush(open));
            Assert.IsTrue(stack.CanPush(other));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void CanPush_RefusesPastTheInheritanceLimit()
        {
            var stack = new PrefabModeStack();

            for (var i = 0; i < PrefabRules.MaxInheritanceLevel; i++)
            {
                var id = PrefabId.NewGuid();
                Assert.IsTrue(stack.CanPush(id), $"refused at depth {i}");
                stack.Push(Frame(id));
            }

            Assert.AreEqual(PrefabRules.MaxInheritanceLevel, stack.Depth);
            Assert.IsFalse(stack.CanPush(PrefabId.NewGuid()));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Selection_IsPerFrame()
        {
            var stack = new PrefabModeStack();

            stack.Push(Frame(PrefabId.NewGuid()));
            stack.Top.Selection.Add(new ObjectId(7));
            stack.Top.Selection.Add(new ObjectId(9));

            stack.Push(Frame(PrefabId.NewGuid()));
            Assert.AreEqual(0, stack.Top.Selection.Count);

            // A SET, not one id: what a pop restores is everything the author had picked in the
            // outer template, which is the whole reason the frame stopped holding one id.
            stack.Pop();
            Assert.AreEqual(2, stack.Top.Selection.Count);
            Assert.IsTrue(stack.Top.Selection.Contains(new ObjectId(7)));
            Assert.IsTrue(stack.Top.Selection.Contains(new ObjectId(9)));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Clear_EmptiesEveryFrame()
        {
            var stack = new PrefabModeStack();

            stack.Push(Frame(PrefabId.NewGuid()));
            stack.Push(Frame(PrefabId.NewGuid()));
            stack.Push(Frame(PrefabId.NewGuid()));
            stack.Clear();

            Assert.AreEqual(0, stack.Depth);
            Assert.IsFalse(stack.IsActive);
            Assert.IsNull(stack.Top);
        }
    }
}
