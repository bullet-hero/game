using BH.Core.Models.Groups;
using BH.Core.Models.Instances;
using BH.Core.Models.KeyStates;
using BH.Core.Services;
using BH.SDK.Models.Objects;
using BH.SDK.Models.Primitives;
using BH.SDK.Models.Primitives.Resources;
using BH.Shared;
using NUnit.Framework;

namespace BH.Core.Tests
{
    // BuildInstancesJob reads every one of this group's tracks with GetSlice, which throws on an
    // ABSENT key rather than handing back an empty slice. So "this object has no keyframes on that
    // track" and "this group has never heard of that object" are different states, and only the
    // first one is legal for anything the job will visit.
    //
    // Adding a track and forgetting one of the two Add paths is exactly how that gets broken, and it
    // does not fail at load - it fails the first frame an avatar or an editor overlay enters, which
    // is far from the edit that caused it.
    public class TextInstancesGroupTests
    {
        private static readonly ObjectId Inframe = new(-39);
        private static readonly ObjectId Loaded = new(1);

        private static TextInstancesGroup CreateGroup() => new(4, 8);

        private static TextRegistry CreateRegistry() => new(new LocalizationService());

        private static void AssertEverySliceResolves(TextInstancesGroup group, ObjectId objectId)
        {
            Assert.DoesNotThrow(() => group.ClrStates.GetSlice(objectId), "ClrStates");
            Assert.DoesNotThrow(() => group.FontSizeStates.GetSlice(objectId), "FontSizeStates");
            Assert.DoesNotThrow(() => group.FillmentStates.GetSlice(objectId), "FillmentStates");
            Assert.DoesNotThrow(() => group.AppearingStates.GetSlice(objectId), "AppearingStates");
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void AddInframe_RegistersEveryTrack()
        {
            using var registry = CreateRegistry();
            var group = CreateGroup();
            try
            {
                group.AddInframe(Inframe, new TextInstance(FontResourceId.Default),
                    "hi", defaults.color, new FloatKeyState(10f), registry);

                AssertEverySliceResolves(group, Inframe);
            }
            finally
            {
                group.Dispose();
            }
        }

        // The per-character tracks are registered but EMPTY, which is what makes them read as "effect
        // off" through TextRules' fallbacks - an inframe overlay is never animated.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void AddInframe_LeavesThePerCharacterTracksEmpty()
        {
            using var registry = CreateRegistry();
            var group = CreateGroup();
            try
            {
                group.AddInframe(Inframe, new TextInstance(FontResourceId.Default),
                    "hi", defaults.color, new FloatKeyState(10f), registry);

                Assert.AreEqual(0, group.FillmentStates.GetSlice(Inframe).Length);
                Assert.AreEqual(0, group.AppearingStates.GetSlice(Inframe).Length);
            }
            finally
            {
                group.Dispose();
            }
        }

        // The load path's half of the same invariant: a text object authored with no keyframes at all
        // still has to be visitable by the job.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void AddDefault_ObjectWithNoKeyframes_StillRegistersEveryTrack()
        {
            using var registry = CreateRegistry();
            var group = CreateGroup();
            try
            {
                group.AddDefault(new TextObject { ObjectId = Loaded }, 60, registry);

                AssertEverySliceResolves(group, Loaded);
            }
            finally
            {
                group.Dispose();
            }
        }
    }
}
