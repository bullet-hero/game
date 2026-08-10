using BH.Core.Models.Groups;
using BH.Core.Models.States;
using BH.SDK.Models.Primitives;
using NUnit.Framework;

namespace BH.Core.Tests
{
    public class EffectStateVersionTests
    {
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void AddState_GivesEveryStateItsOwnVersion()
        {
            var group = new EffectInstancesGroup(4);
            try
            {
                var first = EffectId.NewGuid();
                var second = EffectId.NewGuid();

                group.AddState(first, EffectState.Default);
                group.AddState(second, EffectState.Default);

                Assert.AreNotEqual(group.GetStateVersion(first), group.GetStateVersion(second),
                    "a version identifies which state it is, not just that it changed");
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
        public void SetState_BumpsOwnVersion_AndLeavesOthersAlone()
        {
            var group = new EffectInstancesGroup(4);
            try
            {
                var first = EffectId.NewGuid();
                var second = EffectId.NewGuid();

                group.AddState(first, EffectState.Default);
                group.AddState(second, EffectState.Default);

                var firstVersion = group.GetStateVersion(first);
                var secondVersion = group.GetStateVersion(second);

                group.SetState(first, EffectState.Default);

                Assert.AreNotEqual(firstVersion, group.GetStateVersion(first));
                Assert.AreEqual(secondVersion, group.GetStateVersion(second));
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
        public void GetStateVersion_UnregisteredOrRemoved_IsZero()
        {
            var group = new EffectInstancesGroup(4);
            try
            {
                var effectId = EffectId.NewGuid();
                Assert.AreEqual(0u, group.GetStateVersion(effectId));

                group.AddState(effectId, EffectState.Default);
                Assert.AreNotEqual(0u, group.GetStateVersion(effectId));

                group.RemoveState(effectId);
                Assert.AreEqual(0u, group.GetStateVersion(effectId));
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

                Assert.AreEqual(0u, group.GetStateVersion(effectId));
            }
            finally
            {
                group.Dispose();
            }
        }
    }
}
