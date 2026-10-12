using System;
using System.Collections.Generic;
using BH.SDK.Agent;
using BH.SDK.Models;
using BH.SDK.Models.Audio;
using BH.SDK.Models.Events;
using BH.SDK.Models.Objects;
using BH.SDK.Models.Primitives;
using BH.SDK.Models.Primitives.Resources;
using BH.SDK.Models.Values;
using BH.SDK.Services.AudioAnalysis;
using BH.Services.GameEditor.Agent.Music;
using BH.Services.GameEditor.Agent.Vision;
using BH.Services.Shared.Agent;
using NUnit.Framework;

namespace BH.Services.GameEditor.Tests
{
    // A 120 bpm grid at 60 fps from frame 1: a beat every 30 frames (1, 31, 61, ...), a 4/4 bar every 120.
    public class AgentMusicTests
    {
        private const int Fps = 60;

        private static BeatSegment Segment(int start, int duration, float bpm = 120f, float offset = 0f) =>
            new(new FrameSpan(start, duration), bpm, offset, 4, string.Empty, new Color4Value());

        private static MusicGrid Grid(params BeatSegment[] segments) => new(new List<BeatSegment>(segments), Fps);

        private static Level NewLevel()
        {
            var level = new Level();
            level.Settings.Fps = Fps;
            level.Settings.FrameDuration = 1200;
            return level;
        }

        private static AgentAudioPlacement Unplaced() => new(1, 0, 1, Fps, null, "test");

        // Four seconds of audio: low band loud, mid half, high silent; three onsets in the first two seconds.
        private static AudioMap Map()
        {
            var map = new AudioMap { EnvelopeRate = 100, DurationSeconds = 4, SampleRate = 22050 };
            map.Envelopes.Low = Filled(400, 255);
            map.Envelopes.Mid = Filled(400, 128);
            map.Envelopes.High = Filled(400, 0);
            map.Envelopes.Rms = Filled(400, 200);
            map.Onsets.Low.Add(new AudioOnset(0.1, 0.5f));
            map.Onsets.Low.Add(new AudioOnset(0.6, 0.4f));
            map.Onsets.Mid.Add(new AudioOnset(1.0, 1f));
            return map;
        }

        private static byte[] Filled(int length, byte value)
        {
            var array = new byte[length];
            Array.Fill(array, value);
            return array;
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void TimeContext_Markers_IgnoreCase_TheEarliestWins_AndNamelessOnesAreSkipped()
        {
            var level = NewLevel();
            level.Game.Events.Markers.Add(new Marker { Frame = 300, Name = "Drop" });
            level.Game.Events.Markers.Add(new Marker { Frame = 120, Name = " drop " });
            level.Game.Events.Markers.Add(new Marker { Frame = 50, Name = "" });
            level.Game.Events.Beats.Add(Segment(1, 600));

            var markers = AgentTimeContext.Markers(level);
            Assert.AreEqual(1, markers.Count);
            Assert.AreEqual(120, markers["DROP"]);

            var context = AgentTimeContext.Of(level);
            Assert.IsTrue(context.HasGrid);
            Assert.IsTrue(context.TryGetMarker("drop", out var frame));
            Assert.AreEqual(120, frame);
            Assert.IsFalse(context.TryGetMarker("intro", out _));
            Assert.AreEqual(5, context.Grid.BarCount, "600 frames of 120-frame bars");
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Beats_Nearest_NamesTheBeatAndTheSignedDistance_AndNothingOutsideTheGrid()
        {
            var grid = Grid(Segment(1, 600));

            Assert.IsTrue(MusicBeats.TryNearest(grid, 45, out var beat, out var delta));
            Assert.AreEqual(31, beat.Frame);
            Assert.AreEqual(14, delta);
            Assert.AreEqual("1.2", beat.BarBeat);

            Assert.IsTrue(MusicBeats.TryNearest(grid, 47, out beat, out delta));
            Assert.AreEqual(61, beat.Frame);
            Assert.AreEqual(-14, delta);

            Assert.IsFalse(MusicBeats.TryNearest(grid, 700, out _, out _));

            var between = MusicBeats.Between(grid, 100, 250);
            CollectionAssert.AreEqual(new[] { 121, 151, 181, 211, 241 }, between.ConvertAll(b => b.Frame));
            Assert.AreEqual("2.1", between[0].BarBeat);
            Assert.AreEqual(151, between[0].End);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Table_ByBar_RowsCarryBandLevelsOnsetCountsAndThePeak()
        {
            var rows = MusicTable.Rows(Map(), Unplaced(), Grid(Segment(1, 600)), 1, 240, byBeat: false);

            CollectionAssert.AreEqual(new[]
            {
                "bar 1 | f 1 | L9 M5 H0 | low 2 mid 1 high 0 | peak f 61",
                "bar 2 | f 121 | L9 M5 H0 | low 0 mid 0 high 0 | peak -",
            }, rows);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Table_ByBeat_AndPastTheClip()
        {
            var grid = Grid(Segment(1, 600));

            var beats = MusicTable.Rows(Map(), Unplaced(), grid, 1, 31, byBeat: true);
            Assert.AreEqual(2, beats.Count);
            Assert.AreEqual("beat 1 1.1 | f 1 | L9 M5 H0 | low 1 mid 0 high 0 | peak f 7", beats[0]);

            var past = MusicTable.Rows(Map(), Unplaced(), grid, 241, 360, byBeat: false);
            CollectionAssert.AreEqual(new[] { "bar 3 | f 241 | no audio" }, past);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Table_ARangeOpeningMidBar_StartsAtTheNextWholeBar()
        {
            var rows = MusicTable.Rows(Map(), Unplaced(), Grid(Segment(1, 600)), 60, 240, byBeat: false);

            Assert.AreEqual(1, rows.Count);
            StringAssert.StartsWith("bar 2 | f 121 |", rows[0]);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Table_Level_IsTheMeanOnANineStepScale()
        {
            Assert.AreEqual(9, MusicTable.Level(new byte[] { 255, 255 }, 0, 2));
            Assert.AreEqual(4, MusicTable.Level(new byte[] { 0, 255 }, 0, 2));
            Assert.AreEqual(0, MusicTable.Level(new byte[] { 0, 255 }, 1, 1), "an empty window");
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Check_ReportsAStartOffTheGrid_AndCountsTheOnesNoSegmentCovers()
        {
            var level = NewLevel();
            Add(level, 1, new FrameSpan(1, 60));
            Add(level, 2, new FrameSpan(45, 30));
            Add(level, 3, new FrameSpan(700, 10));

            var lines = MusicCheck.Lines(level.Game, Grid(Segment(1, 600)), 1, 1200, 1, out var checkedFrames,
                out var outside);

            Assert.AreEqual(1, lines.Count, string.Join("\n", lines));
            StringAssert.StartsWith("#2 ", lines[0]);
            StringAssert.Contains("f45: +14 from beat f31 (1.2)", lines[0]);
            Assert.AreEqual(2, checkedFrames);
            Assert.AreEqual(1, outside);

            var lenient = MusicCheck.Lines(level.Game, Grid(Segment(1, 600)), 1, 1200, 14, out _, out _);
            Assert.AreEqual(0, lenient.Count, "within the tolerance");
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Check_ALeadInBeforeTheFirstBeat_IsCountedNotJudged()
        {
            var level = NewLevel();
            Add(level, 1, new FrameSpan(1, 600));

            var lines = MusicCheck.Lines(level.Game, Grid(Segment(1, 600, offset: 20f)), 1, 1200, 1,
                out var checkedFrames, out var outside);

            Assert.IsEmpty(lines, "a backdrop on frame 1 is not off a beat that has not come yet");
            Assert.AreEqual(0, checkedFrames);
            Assert.AreEqual(1, outside);
        }

        private static void Add(Level level, int id, FrameSpan span)
            => level.Game.Objects.Add(new ObjectId(id), new RectObject { ObjectId = new ObjectId(id), Span = span });

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Proposal_Offset_PointsAtADownbeat_StepsBackABarForAPickup()
        {
            Assert.AreEqual(-75.5f, BeatGridProposal.Offset(45.5, 1, 30f, 4), 1e-3f);
            Assert.AreEqual(44.5f, BeatGridProposal.Offset(45.5 + 120, 1, 30f, 4) + 120f, 1e-3f);
            Assert.AreEqual(0.25f, BeatGridProposal.Offset(1.25, 1, 30f, 4), 1e-3f, "on the start: no pickup");
            Assert.AreEqual(-0.5f, BeatGridProposal.Offset(0.500001, 1, 30f, 4), 1e-3f,
                "a downbeat just inside the start frame is beat 0, not the next bar");
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Proposal_LandsTheGridOnTheAnalysedBeatAndDownbeat()
        {
            var map = Map();
            map.Tempo = new AudioTempo { Bpm = 120, PhaseSeconds = 0.25, Confidence = 0.9, Ambiguity = 0.2 };
            map.Downbeat = new AudioDownbeat { Phase = 1, Seconds = 0.75, Confidence = 0.3 };
            map.BeatsPerBar = 4;

            var notes = new List<string>();
            var segment = BeatGridProposal.Propose(map, Unplaced(), 1, 600, notes);

            Assert.IsNotNull(segment);
            Assert.AreEqual(new FrameSpan(1, 600), segment.Span);
            Assert.AreEqual(120f, segment.BPM, 1e-4f);
            Assert.AreEqual(4, segment.BeatsPerBar);
            Assert.IsEmpty(notes);

            var grid = Grid(segment);
            Assert.IsTrue(grid.TryPositionOf(16, out var beat, out _));
            Assert.AreEqual("1.4", beat.ToString(), "the beat at 0.25 s is the pickup");
            Assert.IsTrue(grid.TryPositionOf(46, out var downbeat, out _));
            Assert.AreEqual("2.1", downbeat.ToString(), "the downbeat at 0.75 s starts bar 2");
            Assert.AreEqual("f46 2.1", AgentCaptureHandlers.FrameLabel(46, grid));
            Assert.AreEqual("f700", AgentCaptureHandlers.FrameLabel(700, grid));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Proposal_WithNoTempo_IsNothing_AndSaysSo()
        {
            var notes = new List<string>();
            Assert.IsNull(BeatGridProposal.Propose(Map(), Unplaced(), 1, 600, notes));
            Assert.AreEqual(1, notes.Count);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Placement_FollowsTheEarliestTrack_ItsOffsetAndSpeed()
        {
            var level = NewLevel();
            var resource = new AudioResourceId(-1);
            level.Audio.Tracks.Add(new AudioId(2), Track(2, resource, 301, 0f, 1f));
            level.Audio.Tracks.Add(new AudioId(1), Track(1, resource, 101, 2f, 2f));

            Assert.AreEqual(resource.value, AgentAudioPlacement.MainResource(level).value);
            var placement = AgentAudioPlacement.Of(level, resource, out var error);
            Assert.IsNull(error);
            Assert.AreEqual(101, placement.StartFrame);
            Assert.AreEqual(101, placement.FrameOf(2.0));
            Assert.AreEqual(161, placement.FrameOf(4.0), "two clip seconds at speed 2 are one level second");
            Assert.AreEqual(4.0, placement.ClipSecondsOf(161), 1e-9);
            Assert.AreEqual(240.0, placement.LevelBpm(120), 1e-9);

            level.Audio.Tracks[new AudioId(1)].Speed = -1f;
            Assert.IsNull(AgentAudioPlacement.Of(level, resource, out error));
            StringAssert.Contains("forward", error);

            var unplayed = AgentAudioPlacement.Of(level, new AudioResourceId(-9), out error);
            Assert.AreEqual(1, unplayed.StartFrame);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Placement_FramePosition_RoundsToFrameOf()
        {
            var placement = new AgentAudioPlacement(37, 1.5, 1.25, Fps, null, "test");
            for (var seconds = 1.5; seconds < 20; seconds += 0.0137)
            {
                var position = placement.FramePosition(seconds);
                var rounded = (int)(position >= 0 ? position + 0.5 : position - 0.5);
                Assert.AreEqual(placement.FrameOf(seconds), rounded, $"at {seconds} s");
            }

            Assert.AreEqual(37, (int)(placement.FramePosition(1.5) + 0.5), "a time on a frame boundary");
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void ClipEndNote_AClipExactlyAsLongAsTheLevel_IsSilent_ALongerOneNamesItsLastFrame()
        {
            var placement = Unplaced();
            Assert.IsNull(AgentMusicHandlers.ClipEndNote(placement.FrameOf(60.0), 3600));
            Assert.IsNull(AgentMusicHandlers.ClipEndNote(placement.FrameOf(30.0), 3600));

            var note = AgentMusicHandlers.ClipEndNote(placement.FrameOf(61.0), 3600);
            StringAssert.Contains("runs to f3660", note);
            StringAssert.Contains("last frame f3600", note);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void ResolveFrame_TheEndBoundary_IsAnsweredWithANote_OnePastItIsRefused()
        {
            var level = NewLevel();
            var grid = Grid(Segment(1, 1200));

            var boundary = AgentMusicHandlers.ResolveFrame(level, grid, 1201);
            Assert.AreEqual(1201, boundary.Frame);
            Assert.AreEqual(20.0, boundary.Seconds, 1e-9);
            Assert.IsNull(boundary.Bar);
            StringAssert.Contains("f1200", boundary.Note);

            var last = AgentMusicHandlers.ResolveFrame(level, grid, 1200);
            Assert.IsNotNull(last.Bar);
            Assert.IsNull(last.Note);

            Assert.Throws<AgentException>(() => AgentMusicHandlers.ResolveFrame(level, grid, 1202));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ARangeEnd_GivenAsAnInstant_EndsBeforeItsFrame_AFrameIsTheLastOneItself()
        {
            Assert.IsTrue(AgentVisionHandlers.IsInstantAddress("s:45"));
            Assert.IsTrue(AgentVisionHandlers.IsInstantAddress("bar:12"));
            Assert.IsTrue(AgentVisionHandlers.IsInstantAddress("bar:12.3"));
            Assert.IsTrue(AgentVisionHandlers.IsInstantAddress("marker:drop+2beats"));
            Assert.IsFalse(AgentVisionHandlers.IsInstantAddress("120"));
            Assert.IsFalse(AgentVisionHandlers.IsInstantAddress("f:120"));
            Assert.IsFalse(AgentVisionHandlers.IsInstantAddress("bar:17-1f"));
            Assert.IsFalse(AgentVisionHandlers.IsInstantAddress("bar:17 + 3F"));
            Assert.IsFalse(AgentVisionHandlers.IsInstantAddress(null));
        }

        private static LevelTrack Track(int id, AudioResourceId resource, int start, float offset, float speed) =>
            new()
            {
                AudioId = new AudioId(id),
                AudioResourceId = resource,
                Span = new FrameSpan(start, 600),
                OffsetTime = offset,
                Speed = speed,
            };
    }
}