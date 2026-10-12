using System.Collections.Generic;
using BH.GameEditor.Agent;
using BH.SDK.Models.Events;
using BH.SDK.Models.Primitives;
using BH.SDK.Models.Values;
using BH.Services.GameEditor.Agent.Music;
using BH.Services.GameEditor.Agent.Steps;
using NUnit.Framework;

namespace BH.Services.GameEditor.Tests
{
    // beatgrid.apply's step over the real Beat operations (60 fps, so 120 bpm is a beat every 30 frames).
    public class AgentBeatGridStepTests
    {
        private static BeatGridStep Step(int start, int duration, float bpm = 90f, float offset = 0f) =>
            new() { Span = new FrameSpan(start, duration), Bpm = bpm, Offset = offset, BeatsPerBar = 4 };

        private static List<IAgentStep> Steps(params IAgentStep[] steps) => new(steps);

        private static void AddExisting(AgentTestBed bed, int start, int duration) =>
            bed.Level.Game.Events.Beats.Add(new BeatSegment(new FrameSpan(start, duration), 120f, 0f, 4, "old",
                new Color4Value()));

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Apply_OnAnEmptyLevel_AddsTheSegment_AndUndoRemovesIt()
        {
            using var bed = new AgentTestBed();

            Assert.IsTrue(bed.RunSteps(Steps(Step(1, 600, 128f, -3.5f))));
            var beats = bed.Level.Game.Events.Beats;
            Assert.AreEqual(1, beats.Count);
            Assert.AreEqual(new FrameSpan(1, 600), beats[0].Span);
            Assert.AreEqual(128f, beats[0].BPM);
            Assert.AreEqual(-3.5f, beats[0].Offset);

            bed.Undo();
            Assert.AreEqual(0, beats.Count);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Apply_InsideAnExistingSegment_SplitsItAround_KeepingItsGrid_AndUndoJoinsIt()
        {
            using var bed = new AgentTestBed();
            AddExisting(bed, 1, 600);

            Assert.IsTrue(bed.RunSteps(Steps(Step(201, 100))));
            var beats = bed.Level.Game.Events.Beats;
            Assert.AreEqual(3, beats.Count);
            Assert.AreEqual(new FrameSpan(1, 200), beats[0].Span);
            Assert.AreEqual(new FrameSpan(201, 100), beats[1].Span);
            Assert.AreEqual(90f, beats[1].BPM);
            Assert.AreEqual(new FrameSpan(301, 300), beats[2].Span);
            Assert.AreEqual(120f, beats[2].BPM);
            Assert.AreEqual(0f, beats[2].Offset, 1e-4f, "300 frames is ten whole beats: the grid stays put");
            Assert.AreEqual(1, bed.Context.Warnings.Count);

            bed.Undo();
            Assert.AreEqual(1, beats.Count);
            Assert.AreEqual(new FrameSpan(1, 600), beats[0].Span);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Apply_OverAnExistingStart_CutsItThere_WithItsBeatsWhereTheyWere()
        {
            using var bed = new AgentTestBed();
            AddExisting(bed, 101, 200);

            Assert.IsTrue(bed.RunSteps(Steps(Step(1, 150))));
            var beats = bed.Level.Game.Events.Beats;
            Assert.AreEqual(2, beats.Count);
            Assert.AreEqual(new FrameSpan(1, 150), beats[0].Span);
            Assert.AreEqual(new FrameSpan(151, 150), beats[1].Span);
            Assert.AreEqual(10f, beats[1].Offset, 1e-4f, "the old beats at 161, 191, ... stay");
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Apply_OverAWholeSegment_RemovesIt_AndOverAnEnd_TrimsIt()
        {
            using var bed = new AgentTestBed();
            AddExisting(bed, 1, 150);
            AddExisting(bed, 201, 50);

            Assert.IsTrue(bed.RunSteps(Steps(Step(101, 300))));
            var beats = bed.Level.Game.Events.Beats;
            Assert.AreEqual(2, beats.Count);
            Assert.AreEqual(new FrameSpan(1, 100), beats[0].Span, "trimmed to end before the new one");
            Assert.AreEqual(new FrameSpan(101, 300), beats[1].Span);
            Assert.AreEqual(2, bed.Context.Warnings.Count);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Validate_RefusesATempoOutOfRange_AndBadBeatsPerBar()
        {
            using var bed = new AgentTestBed();

            Assert.IsFalse(Step(1, 600, 0f).Validate(bed.Level, out var error));
            StringAssert.Contains("bpm", error);

            var step = Step(1, 600);
            step.BeatsPerBar = 0;
            Assert.IsFalse(step.Validate(bed.Level, out error));
            StringAssert.Contains("beatsPerBar", error);

            Assert.IsTrue(Step(1, 600).Validate(bed.Level, out _));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Apply_InATemplate_IsRefused_AndChangesNothing()
        {
            using var bed = new AgentTestBed(templateScope: true);

            Assert.IsFalse(bed.RunSteps(Steps(Step(1, 600))));
            StringAssert.Contains("prefab_mode_exit", bed.Context.FailureReason);
            Assert.AreEqual(0, bed.Level.Game.Events.Beats.Count);
        }

        // 120 bpm at 60 fps, 4 beats a bar: a bar is 120 frames.
        [TestCase(30f, 30f)]
        [TestCase(-90f, 30f)]
        [TestCase(150f, 30f)]
        [TestCase(0f, 0f)]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void NormalizedOffset_FoldsIntoOneBar(float offset, float expected)
        {
            Assert.AreEqual(expected, AgentBeatgridHandlers.NormalizedOffset(offset, 120f, 4, 60), 1e-4f);
        }

        [TestCase(166.999161f, 167f)]
        [TestCase(167.004f, 167f)]
        [TestCase(166.98f, 166.98f)]
        [TestCase(150.010284f, 150f)]
        [TestCase(128f, 128f)]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void RoundedBpm_SnapsOnlyWithinATenThousandthOfTheTempo(float bpm, float expected)
        {
            Assert.AreEqual(expected, AgentBeatgridHandlers.RoundedBpm(bpm), 1e-4f);
        }
    }
}
