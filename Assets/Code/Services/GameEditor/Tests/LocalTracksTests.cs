using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using BH.SDK.Models.Enums;
using BH.SDK.Models.Keyframes;
using BH.SDK.Models.Objects;
using BH.SDK.Models.Values;
using BH.Services.GameEditor.Models;
using BH.Services.GameEditor.Utils;
using NUnit.Framework;

namespace BH.Services.GameEditor.Tests
{
    // TWO SWITCHES OVER ONE MAPPING, AND THE FILE'S OWN HEADER FORBIDS A THIRD. `Get` wraps a track
    // in delegates so a copy can carry the keyframe itself; `Scan` answers "is there a key here"
    // with no allocation for the per-frame readout. They are deliberately the same switch written
    // twice - the alternative was a second table of "which list does this KeyTrack mean", which is
    // exactly what that header rules out - so what is left to guard is that the two copies agree.
    //
    // THE HARD PART IS THAT DISAGREEMENT IS INVISIBLE FROM EITHER SIDE. A track `Get` carries and
    // `Scan` forgot reports an empty scan, and an empty scan is also what an UNANIMATED track
    // reports - the header says so itself. So neither answer is wrong-looking; the readout simply
    // stops marking keyframes on one lane, on one object type, and nothing says why.
    //
    // What is checkable without a second table is therefore the SHAPE: which (object type, track)
    // pairs are carried at all, that the 29 tracks belonging to other owners are refused by both,
    // and that a populated track is seen by both. The first of those is spelled out below rather
    // than derived - a table test's whole job is to state the intended table once, somewhere a
    // change has to walk past.

    /// <summary> LocalTracks: which tracks each concrete object type carries, that Get and Scan
    /// refuse the same ones, and that a populated track is visible through both. </summary>
    public class LocalTracksTests
    {
        /// <summary> The seven every RectObject-derived type carries. </summary>
        private static readonly KeyTrack[] Common =
        {
            KeyTrack.Position, KeyTrack.Rotation, KeyTrack.Scale, KeyTrack.Size,
            KeyTrack.AnchorMin, KeyTrack.AnchorMax, KeyTrack.Pivot,
        };

        /// <summary> Shared enum members that resolve by the object's concrete type. </summary>
        private static readonly KeyTrack[] ShapeOnly = { KeyTrack.Color, KeyTrack.UV };

        private static readonly KeyTrack[] TextOnly =
        {
            KeyTrack.Color, KeyTrack.FontSize, KeyTrack.Fillment, KeyTrack.Appearing,
        };

        /// <summary> Everything a per-object track is not: the two audio ones and the 27
        /// level-global ones. Derived rather than listed, so a new event track joins it for free. </summary>
        private static IEnumerable<KeyTrack> NotObjectTracks() => Enum.GetValues(typeof(KeyTrack))
            .Cast<KeyTrack>()
            .Where(track => !Common.Contains(track) && !ShapeOnly.Contains(track) && !TextOnly.Contains(track));

        private static string Report(List<string> failures)
        {
            var builder = new StringBuilder();
            builder.Append(failures.Count).Append(" track(s) disagree with the mapping:");
            foreach (var failure in failures) builder.Append('\n').Append("  ").Append(failure);
            return builder.ToString();
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void EveryObjectType_CarriesExactlyTheTracksItShould()
        {
            var failures = new List<string>();

            AssertCarried(failures, new RectObject(), Common);
            AssertCarried(failures, new ShapeObject(), Common.Concat(ShapeOnly));
            AssertCarried(failures, new TextObject(), Common.Concat(TextOnly));

            Assert.IsEmpty(failures, Report(failures));
        }

        private static void AssertCarried(List<string> failures, RectObject obj, IEnumerable<KeyTrack> expected)
        {
            var carried = new HashSet<KeyTrack>(expected);

            foreach (var track in Enum.GetValues(typeof(KeyTrack)).Cast<KeyTrack>())
            {
                var isValid = LocalTracks.Get(obj, track).IsValid;
                var shouldBe = carried.Contains(track);

                if (isValid != shouldBe)
                {
                    failures.Add($"{obj.GetType().Name}.{track}: Get says {(isValid ? "carried" : "absent")}, " +
                                 $"expected {(shouldBe ? "carried" : "absent")}");
                }
            }
        }

        // The 29 tracks that belong to an audio track or to the level itself must be refused by
        // BOTH, on every object type - a per-object lookup answering one of them would write a
        // level-global keyframe onto an object.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void TracksBelongingToOtherOwners_AreRefusedByBothLookups()
        {
            var failures = new List<string>();
            var checkedTracks = 0;

            foreach (var obj in new RectObject[] { new(), new ShapeObject(), new TextObject() })
            foreach (var track in NotObjectTracks())
            {
                checkedTracks++;

                if (LocalTracks.Get(obj, track).IsValid)
                    failures.Add($"{obj.GetType().Name}: Get carries {track}, which is not an object track");

                var scan = LocalTracks.Scan(obj, track, 0);
                if (scan.Count != 0 || scan.Exists)
                    failures.Add($"{obj.GetType().Name}: Scan answered for {track}");
            }

            Assert.GreaterOrEqual(checkedTracks, 80, "the enum filter matched almost nothing");
            Assert.IsEmpty(failures, Report(failures));
        }

        // Both lookups take the object first, so both have to survive not getting one - a selection
        // can empty between a frame change and the readout that follows it.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void WithNoObject_BothAnswerEmptyRatherThanThrowing()
        {
            // Cast: Get has an overload per source (a RectObject and a LevelTrack), so a bare null
            // is ambiguous and does not compile.
            Assert.IsFalse(LocalTracks.Get((RectObject)null, KeyTrack.Position).IsValid);

            var scan = LocalTracks.Scan(null, KeyTrack.Position, 0);
            Assert.AreEqual(0, scan.Count);
            Assert.IsFalse(scan.Exists);
        }

        // The positive half of the agreement: a track written through `Get` has to be visible
        // through `Scan`. Position is the representative - it is the one every object type carries,
        // and the two switches share their shape across all of them.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void AKeyframeAddedThroughGet_IsSeenByScan()
        {
            var obj = new RectObject();
            var track = LocalTracks.Get(obj, KeyTrack.Position);

            Assert.IsTrue(track.IsValid);
            Assert.AreEqual(0, track.Count, "a fresh object carries no keyframes");

            track.Add(new PosKey(new Vector2Value(1f, 2f), 5, EaseType.Linear));

            var scan = LocalTracks.Scan(obj, KeyTrack.Position, 5);
            Assert.AreEqual(1, scan.Count, "Scan does not see what Get wrote");
            Assert.IsTrue(scan.Exists, "Scan missed the keyframe on its own frame");

            var elsewhere = LocalTracks.Scan(obj, KeyTrack.Position, 4);
            Assert.IsFalse(elsewhere.Exists);
            Assert.IsTrue(elsewhere.HasNext);
            Assert.AreEqual(5, elsewhere.NextFrame);
        }

        // Count is a SNAPSHOT taken when the track was handed over - the type's own doc says so, and
        // a caller re-reading it after an Add gets the stale number. Pinned because it is the kind of
        // caveat that reads as a bug to whoever hits it.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void CountIsASnapshot_AndAFreshLookupSeesTheWrite()
        {
            var obj = new RectObject();
            var stale = LocalTracks.Get(obj, KeyTrack.Position);

            stale.Add(new PosKey(new Vector2Value(), 0, EaseType.Linear));

            Assert.AreEqual(0, stale.Count, "Count stopped being a snapshot - update the doc with it");
            Assert.AreEqual(1, LocalTracks.Get(obj, KeyTrack.Position).Count);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void FindAnswersByExactFrame_AndClearEmptiesTheTrack()
        {
            var obj = new RectObject();
            LocalTracks.Get(obj, KeyTrack.Position)
                .Add(new PosKey(new Vector2Value(1f, 2f), 5, EaseType.Linear));
            LocalTracks.Get(obj, KeyTrack.Position)
                .Add(new PosKey(new Vector2Value(3f, 4f), 9, EaseType.Linear));

            var filled = LocalTracks.Get(obj, KeyTrack.Position);

            Assert.AreEqual(2, filled.Count);
            Assert.IsNotNull(filled.Find(5));
            Assert.AreEqual(5, filled.Find(5).Frame);
            Assert.AreEqual(9, filled.Find(9).Frame);
            Assert.IsNull(filled.Find(7), "Find must answer by the exact frame, never by the nearest");

            filled.Clear();

            Assert.AreEqual(0, LocalTracks.Get(obj, KeyTrack.Position).Count);
            Assert.AreEqual(0, LocalTracks.Scan(obj, KeyTrack.Position, 5).Count);
        }

        // A shared enum member on the wrong type is the case the second switch exists for: UV means
        // something on a shape and nothing on a text object, and both lookups have to say so.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void ASharedTrackOnTheWrongType_IsAbsentInBothLookups()
        {
            var text = new TextObject();

            Assert.IsFalse(LocalTracks.Get(text, KeyTrack.UV).IsValid);
            Assert.AreEqual(0, LocalTracks.Scan(text, KeyTrack.UV, 0).Count);

            var shape = new ShapeObject();

            Assert.IsFalse(LocalTracks.Get(shape, KeyTrack.FontSize).IsValid);
            Assert.AreEqual(0, LocalTracks.Scan(shape, KeyTrack.FontSize, 0).Count);

            // Colour is carried by both, and by neither on a plain RectObject.
            Assert.IsTrue(LocalTracks.Get(shape, KeyTrack.Color).IsValid);
            Assert.IsTrue(LocalTracks.Get(text, KeyTrack.Color).IsValid);
            Assert.IsFalse(LocalTracks.Get(new RectObject(), KeyTrack.Color).IsValid);
        }
    }
}