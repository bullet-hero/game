using BH.Core.Models.Groups;
using BH.Core.Models.States;
using BH.SDK.Models.Primitives;
using NUnit.Framework;

namespace BH.Core.Tests
{
    public class EffectStateVersionTests
    {
        private static EffectState Rendering(bool render)
        {
            var state = EffectState.Default;
            state.core.render = render;
            return state;
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void AddState_DifferentContent_GivesDifferentVersions()
        {
            var group = new EffectInstancesGroup(4);
            try
            {
                var first = EffectId.NewGuid();
                var second = EffectId.NewGuid();

                group.AddState(first, Rendering(false));
                group.AddState(second, Rendering(true));

                Assert.AreNotEqual(group.GetStateVersion(first), group.GetStateVersion(second));
            }
            finally
            {
                group.Dispose();
            }
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void AddState_SameContent_GivesSameVersion()
        {
            var group = new EffectInstancesGroup(4);
            try
            {
                var first = EffectId.NewGuid();
                var second = EffectId.NewGuid();

                group.AddState(first, Rendering(true));
                group.AddState(second, Rendering(true));

                Assert.AreEqual(group.GetStateVersion(first), group.GetStateVersion(second),
                    "a version identifies which state it is, not which write produced it");
            }
            finally
            {
                group.Dispose();
            }
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void SetState_ChangedContent_MovesOwnVersion_AndLeavesOthersAlone()
        {
            var group = new EffectInstancesGroup(4);
            try
            {
                var first = EffectId.NewGuid();
                var second = EffectId.NewGuid();

                group.AddState(first, Rendering(false));
                group.AddState(second, Rendering(false));

                var firstVersion = group.GetStateVersion(first);
                var secondVersion = group.GetStateVersion(second);

                group.SetState(first, Rendering(true));

                Assert.AreNotEqual(firstVersion, group.GetStateVersion(first));
                Assert.AreEqual(secondVersion, group.GetStateVersion(second));
            }
            finally
            {
                group.Dispose();
            }
        }

        // The avatar re-applies its authored init data and skin every single frame under #if DEBUG
        // (Services.Game/Services.GameEditor's OnLevelSimulated). A version that moved on every write
        // made EffectsProvider Reinit and replay the graph at frame rate, which cut the walk trail
        // down to one MaxScrubTime window.

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void SetState_SameContentEveryFrame_KeepsVersion()
        {
            var group = new EffectInstancesGroup(4);
            try
            {
                var effectId = EffectId.NewGuid();
                group.AddState(effectId, Rendering(true));
                var version = group.GetStateVersion(effectId);

                for (var frame = 0; frame < 16; frame++)
                    group.SetState(effectId, Rendering(true));

                Assert.AreEqual(version, group.GetStateVersion(effectId));
            }
            finally
            {
                group.Dispose();
            }
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void SetState_RestoredContent_RestoresVersion()
        {
            var group = new EffectInstancesGroup(4);
            try
            {
                var effectId = EffectId.NewGuid();
                group.AddState(effectId, Rendering(false));
                var version = group.GetStateVersion(effectId);

                group.SetState(effectId, Rendering(true));
                group.SetState(effectId, Rendering(false));

                Assert.AreEqual(version, group.GetStateVersion(effectId));
            }
            finally
            {
                group.Dispose();
            }
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void GetStateVersion_UnregisteredOrRemoved_IsNullVersion()
        {
            var group = new EffectInstancesGroup(4);
            try
            {
                var effectId = EffectId.NewGuid();
                Assert.AreEqual(EffectInstancesGroup.NullVersion, group.GetStateVersion(effectId));

                group.AddState(effectId, EffectState.Default);
                Assert.AreNotEqual(EffectInstancesGroup.NullVersion, group.GetStateVersion(effectId));

                group.RemoveState(effectId);
                Assert.AreEqual(EffectInstancesGroup.NullVersion, group.GetStateVersion(effectId));
            }
            finally
            {
                group.Dispose();
            }
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Clear_DropsEveryVersion()
        {
            var group = new EffectInstancesGroup(4);
            try
            {
                var effectId = EffectId.NewGuid();
                group.AddState(effectId, EffectState.Default);

                group.Clear();

                Assert.AreEqual(EffectInstancesGroup.NullVersion, group.GetStateVersion(effectId));
            }
            finally
            {
                group.Dispose();
            }
        }
    }
}
