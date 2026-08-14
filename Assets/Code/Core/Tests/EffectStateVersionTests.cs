using System.Collections.Generic;
using BH.Core.Models.Groups;
using BH.Core.Models.States;
using BH.Core.Services;
using BH.SDK.Models.Enums.Values;
using BH.SDK.Models.Primitives;
using BH.SDK.Models.Values;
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

                group.RemoveState(effectId, new EffectCurveRegistry());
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

                group.Clear(new EffectCurveRegistry());

                Assert.AreEqual(EffectInstancesGroup.NullVersion, group.GetStateVersion(effectId));
            }
            finally
            {
                group.Dispose();
            }
        }
        // Curves left EffectState for EffectCurveRegistry, and a version is a hash of the state's
        // bytes - so without curvesHash an edit of a curve would move no version at all, and
        // GamePlayer's EffectsProvider would go on playing the old curve until the object left and
        // re-entered the frame. These two pin the hash in both directions.

        private static CurveValue Curve(float from, float to) => new(new List<CurveKeyframeValue>
        {
            new(0f, from),
            new(1f, to),
        }, CurveWrapMode.Default, CurveWrapMode.Default);

        private static EffectState WithCurve(EffectCurveRegistry curves, EffectId effectId, CurveValue curve)
        {
            curves.SetScaleCurves(effectId, curve, curve);

            var state = EffectState.Default;
            state.curvesHash = curves.GetContentHash(effectId);
            return state;
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void SetState_ChangedCurve_MovesVersion()
        {
            var group = new EffectInstancesGroup(4);
            var curves = new EffectCurveRegistry();
            try
            {
                var effectId = EffectId.NewGuid();

                group.AddState(effectId, WithCurve(curves, effectId, Curve(3f, 1f)));
                var before = group.GetStateVersion(effectId);

                group.SetState(effectId, WithCurve(curves, effectId, Curve(5f, 1f)));

                Assert.AreNotEqual(before, group.GetStateVersion(effectId));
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
        public void SetState_SameCurveRewritten_KeepsVersion()
        {
            var group = new EffectInstancesGroup(4);
            var curves = new EffectCurveRegistry();
            try
            {
                var effectId = EffectId.NewGuid();

                group.AddState(effectId, WithCurve(curves, effectId, Curve(3f, 1f)));
                var before = group.GetStateVersion(effectId);

                // A different CurveValue instance holding the same keys - the hash is content, not
                // identity, which is what keeps the avatar's per-frame re-application free.
                group.SetState(effectId, WithCurve(curves, effectId, Curve(3f, 1f)));

                Assert.AreEqual(before, group.GetStateVersion(effectId));
            }
            finally
            {
                group.Dispose();
            }
        }
    }
}
