using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using BH.GameEditor.Base;
using BH.SDK.Models.Objects;
using BH.Services.GameEditor.Models;
using BH.Services.GameEditor.Utils;
using NUnit.Framework;

namespace BH.Services.GameEditor.Tests
{
    // ONE TRACK, FOUR TABLES, AND NOTHING THAT NOTICES WHEN ONLY THREE WERE UPDATED. Adding an
    // animatable field means adding a `KeyTrack` member, a structural `OpKeyXxx`, an in-place
    // `OpKeyXxxValue`, and an entry in each of the maps that turn the enum back into those types -
    // and the maps are `switch` expressions whose default arm THROWS. So a track added to the enum
    // and forgotten in a map is not a compile error and not a silent wrong answer: it is an
    // `ArgumentOutOfRangeException` thrown at whatever moment the author first clicks that lane,
    // from a service several layers away from the enum that caused it.
    //
    // THE PARTITION IS THE INVARIANT. `KeyTrack` holds three disjoint groups - the object's own
    // tracks, an audio track's two, and the level-global event tracks - and each group is answered
    // by exactly one of the three tables. "Exactly one" is what makes this checkable at all: a track
    // no table answers is the forgotten case, and a track TWO tables answer is a lane whose edits
    // land in whichever of two places the caller happened to ask.
    //
    // The one deliberate ambiguity is `Color`, which `ShapeObject` and `TextObject` share with
    // different keyframe shapes underneath - so it is the one track resolved from the OBJECT rather
    // than from the enum, and the two branches must not collapse onto one type.

    /// <summary> The KeyTrack -> operation tables: every track is answered by exactly one family,
    /// each family's structural and value maps cover the same tracks, and every type they name is
    /// one OperationPool can actually build. </summary>
    public class KeyOperationTypesTests
    {
        private static IEnumerable<KeyTrack> AllTracks() => Enum.GetValues(typeof(KeyTrack)).Cast<KeyTrack>();

        private static readonly RectObject AnyObject = new();
        private static readonly ShapeObject Shape = new();
        private static readonly TextObject Text = new();

        /// <summary> The type a table answers with, or null when it refuses the track. </summary>
        private static Type TryGet(Func<Type> lookup)
        {
            try
            {
                return lookup();
            }
            catch (ArgumentOutOfRangeException)
            {
                return null;
            }
        }

        private static Type ForObject(KeyTrack track) => TryGet(() => KeyOperationTypes.GetStructural(track, AnyObject));
        private static Type ForAudio(KeyTrack track) => TryGet(() => AudioKeyOperationTypes.GetStructural(track));
        private static Type ForLevel(KeyTrack track) => TryGet(() => LevelKeyOperationTypes.GetStructural(track));

        private static Type ForObjectValue(KeyTrack track) => TryGet(() => KeyOperationTypes.GetValue(track, AnyObject));
        private static Type ForAudioValue(KeyTrack track) => TryGet(() => AudioKeyOperationTypes.GetValue(track));
        private static Type ForLevelValue(KeyTrack track) => TryGet(() => LevelKeyValueOperationTypes.GetValue(track));

        private static string Report(List<string> failures)
        {
            var builder = new StringBuilder();
            builder.Append(failures.Count).Append(" track(s) are wrongly mapped:");
            foreach (var failure in failures) builder.Append('\n').Append("  ").Append(failure);
            return builder.ToString();
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void EveryTrack_IsAnsweredByExactlyOneFamily()
        {
            var failures = new List<string>();
            var tracks = AllTracks().ToList();

            foreach (var track in tracks)
            {
                var answers = new[] { ForObject(track), ForAudio(track), ForLevel(track) }
                    .Count(type => type != null);

                switch (answers)
                {
                    case 0:
                        failures.Add($"{track} is in no table - a click on that lane throws");
                        break;
                    case > 1:
                        failures.Add($"{track} is answered by {answers} tables at once");
                        break;
                }
            }

            Assert.GreaterOrEqual(tracks.Count, 40, "the enum shrank - check this test still describes it");
            Assert.IsEmpty(failures, Report(failures));
        }

        // A structural operation adds the keyframe and the value one writes its payload; a paste
        // needs both. A track present in one and missing from the other is a paste that creates
        // empty keyframes, or an inspector that cannot edit a track the timeline can create.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void EveryFamilysStructuralAndValueMaps_CoverTheSameTracks()
        {
            var failures = new List<string>();

            foreach (var track in AllTracks())
            {
                AssertPair(failures, track, "object", ForObject(track), ForObjectValue(track));
                AssertPair(failures, track, "audio", ForAudio(track), ForAudioValue(track));
                AssertPair(failures, track, "level-global", ForLevel(track), ForLevelValue(track));
            }

            Assert.IsEmpty(failures, Report(failures));
        }

        private static void AssertPair(List<string> failures, KeyTrack track, string family,
            Type structural, Type value)
        {
            if (structural != null && value == null)
                failures.Add($"{track} has a {family} structural operation but no value one");
            else if (structural == null && value != null)
                failures.Add($"{track} has a {family} value operation but no structural one");
        }

        // OperationPool builds every one of these with Activator.CreateInstance and no arguments, so
        // a type here that is abstract, generic or constructor-bearing does not fail at the table -
        // it fails inside the pool's static constructor, taking every operation down with it.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void EveryMappedType_IsAnOperationThePoolCanBuild()
        {
            var failures = new List<string>();
            var checkedTypes = 0;

            foreach (var track in AllTracks())
            {
                foreach (var type in new[]
                         {
                             ForObject(track), ForObjectValue(track), ForAudio(track), ForAudioValue(track),
                             ForLevel(track), ForLevelValue(track),
                         })
                {
                    if (type == null) continue;

                    checkedTypes++;

                    if (!typeof(LevelEditorOperation).IsAssignableFrom(type))
                        failures.Add($"{track} -> {type.Name} is not a LevelEditorOperation");
                    else if (type.IsAbstract || type.ContainsGenericParameters)
                        failures.Add($"{track} -> {type.Name} cannot be instantiated");
                    else if (type.GetConstructor(Type.EmptyTypes) == null)
                        failures.Add($"{track} -> {type.Name} has no parameterless constructor");
                }
            }

            Assert.GreaterOrEqual(checkedTypes, 80, "the tables matched almost nothing");
            Assert.IsEmpty(failures, Report(failures));
        }

        // Two tracks sharing an operation means one of them silently edits the other's data. Color
        // is excluded because it legitimately maps to two types depending on the object, and both of
        // those are checked on their own below.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void NoTwoTracks_ShareAnOperationType()
        {
            var failures = new List<string>();
            var seen = new Dictionary<Type, KeyTrack>();

            foreach (var track in AllTracks())
            {
                if (track == KeyTrack.Color) continue;

                foreach (var type in new[] { ForObject(track), ForAudio(track), ForLevel(track) })
                {
                    if (type == null) continue;

                    if (seen.TryGetValue(type, out var owner))
                        failures.Add($"{track} and {owner} both map to {type.Name}");
                    else seen[type] = track;
                }
            }

            Assert.IsEmpty(failures, Report(failures));
        }

        // The one track resolved from the object rather than from the enum. Collapsing the two
        // branches onto one type would write a text object's plain colour through a shape's
        // per-corner operation, which compiles and produces a corner nobody edited.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void ColorResolvesFromTheObject_AndTheTwoBranchesAreDifferent()
        {
            var shapeStructural = KeyOperationTypes.GetStructural(KeyTrack.Color, Shape);
            var textStructural = KeyOperationTypes.GetStructural(KeyTrack.Color, Text);

            Assert.AreNotEqual(shapeStructural, textStructural,
                "a shape's per-corner colour and a text's plain one share an operation");

            var shapeValue = KeyOperationTypes.GetValue(KeyTrack.Color, Shape);
            var textValue = KeyOperationTypes.GetValue(KeyTrack.Color, Text);

            Assert.AreNotEqual(shapeValue, textValue);

            // The value operation has to belong to the same half as the structural one, or a paste
            // adds a shape keyframe and then writes a text payload into it.
            Assert.AreNotEqual(shapeStructural, shapeValue, "the two maps returned the same type");
            Assert.IsTrue(shapeStructural.Name.Contains("Shape"), shapeStructural.Name);
            Assert.IsTrue(shapeValue.Name.Contains("Shape"), shapeValue.Name);
            Assert.IsTrue(textStructural.Name.Contains("Text"), textStructural.Name);
            Assert.IsTrue(textValue.Name.Contains("Text"), textValue.Name);
        }

        // A plain RectObject carries no colour track of its own, so `Color` falls to the text branch
        // - which is what the map's own ternary says. Pinned because the fallback is invisible at the
        // call site and a future third colour-bearing type would have to choose deliberately.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ColorOnAnObjectThatIsNeither_TakesTheTextBranch()
        {
            Assert.AreEqual(KeyOperationTypes.GetStructural(KeyTrack.Color, Text),
                KeyOperationTypes.GetStructural(KeyTrack.Color, AnyObject));
        }
    }
}
