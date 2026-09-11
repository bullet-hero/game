using System.Collections.Generic;
using BH.Core.Models.Groups;
using BH.SDK.Models.Enums;
using BH.SDK.Models.Game;
using BH.SDK.Models.PostProcessing;
using NUnit.Framework;
using BH.SDK.Rules;

namespace BH.Core.Tests
{
    // TWO INDEPENDENT ON/OFF SWITCHES, and conflating them is the mistake this file exists to
    // catch. PostProcessingEvents.Active is level-wide and NOT keyframed - it drives the Volume's
    // weight, i.e. whether the stack runs at all - while each key carries its own Active, so one
    // effect can switch itself off mid-track without touching the others. A group that lost the
    // level-wide flag would run the whole stack on a level that asked for none of it.

    public class PostProcessingGroupTests
    {
        private const int Framerate = 60;
        private const int Capacity = 8;
        private const float Tolerance = 1e-5f;

        private static PostProcessingEvents Events(bool active) => new() { Active = active };

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Add_TakesTheLevelWideActiveFlagFromTheEvents()
        {
            var group = new PostProcessingGroup(Capacity);
            try
            {
                group.Add(Events(true), Framerate);
                Assert.IsTrue(group.Active);

                group.Clear();
                group.Add(Events(false), Framerate);
                Assert.IsFalse(group.Active);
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
        public void Add_StoresEachKeyWithItsOwnActiveFlagFrameAndTime()
        {
            var events = Events(true);
            events.Chromatics = new List<ChromaticAberrationKey>
            {
                new(0.5f, true, FrameRules.MinFrame),
                new(0.9f, false, FrameRules.MinFrame + 60, EaseType.InOutSine),
            };

            var group = new PostProcessingGroup(Capacity);
            try
            {
                group.Add(events, Framerate);

                Assert.AreEqual(2, group.Chromatics.Length);

                var first = group.Chromatics.GetValueAtIndex(0);
                Assert.AreEqual(0.5f, first.intensity, Tolerance);
                Assert.IsTrue(first.active);
                Assert.AreEqual(0f, first.time, Tolerance);

                var second = group.Chromatics.GetValueAtIndex(1);
                Assert.AreEqual(0.9f, second.intensity, Tolerance);
                Assert.IsFalse(second.active);
                Assert.AreEqual(1f, second.time, Tolerance);
                Assert.AreEqual(EaseType.InOutSine, second.ease);
            }
            finally
            {
                group.Dispose();
            }
        }

        // Clear runs on level unload and the same allocation serves the next level, so it must
        // reset the level-wide flag too - leaving it on would carry one level's post-processing
        // into the next one's first frames.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Clear_ResetsTheActiveFlagAndEmptiesEveryTrack()
        {
            var events = Events(true);
            events.Chromatics = new List<ChromaticAberrationKey> { new(0.5f, true, FrameRules.MinFrame) };
            events.Grains = new List<FilmGrainKey> { new(FilmGrainType.Thin1, 0.3f, true, FrameRules.MinFrame) };

            var group = new PostProcessingGroup(Capacity);
            try
            {
                group.Add(events, Framerate);
                group.Clear();

                Assert.IsFalse(group.Active);
                Assert.AreEqual(0, group.Chromatics.Length);
                Assert.AreEqual(0, group.Grains.Length);
                Assert.AreEqual(0, group.Blooms.Length);
                Assert.AreEqual(0, group.Vignettes.Length);
                Assert.AreEqual(0, group.AnalogGlitches.Length);
                Assert.AreEqual(0, group.DigitalGlitches.Length);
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
        public void Add_SortsKeysByFrame()
        {
            var events = Events(true);
            events.Chromatics = new List<ChromaticAberrationKey>
            {
                new(0.9f, true, 90),
                new(0.1f, true, 10),
            };

            var group = new PostProcessingGroup(Capacity);
            try
            {
                group.Add(events, Framerate);

                Assert.AreEqual(10, group.Chromatics.GetKeyAtIndex(0));
                Assert.AreEqual(90, group.Chromatics.GetKeyAtIndex(1));
            }
            finally
            {
                group.Dispose();
            }
        }
    }
}
