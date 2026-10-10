using System;
using System.Collections.Generic;
using System.Reflection;
using System.Text;
using BH.SDK.Models;
using BH.SDK.Models.Objects;
using BH.Services.GameEditor.Models;
using BH.Services.GameEditor.Utils;
using NUnit.Framework;

namespace BH.Services.GameEditor.Tests
{
    // Two tables that must agree: the operation's ModificationField and KeyTrackModificationFields. The sweep
    // reads the protected `ModificationField` by reflection; `Color` depends on the object
    // (Docs/Editor/INSPECTOR.md).

    /// <summary> KeyTrackModificationFields against the operations themselves: every track's field is
    /// the one its own OpKeyXxx declares, and the audio tracks deliberately have none. </summary>
    public class KeyTrackModificationFieldsTests
    {
        private static readonly RectObject[] Objects = { new ShapeObject(), new TextObject() };

        private static readonly KeyTrack[] ObjectTracks =
        {
            KeyTrack.Position, KeyTrack.Rotation, KeyTrack.Scale, KeyTrack.Size,
            KeyTrack.AnchorMin, KeyTrack.AnchorMax, KeyTrack.Pivot,
            KeyTrack.Color, KeyTrack.UV, KeyTrack.FontSize,
            KeyTrack.Fillment, KeyTrack.Appearing,
        };

        private static readonly KeyTrack[] AudioTracks = { KeyTrack.Volume, KeyTrack.StereoPan };

        // `protected virtual`, so it is not returned for a base class by a plain GetProperty - the
        // walk up the chain is what finds it on KeyframeOperation/KeyframeValueOperation.
        private static int ModificationFieldOf(Type operationType)
        {
            var instance = Activator.CreateInstance(operationType);

            for (var type = operationType; type != null; type = type.BaseType)
            {
                var property = type.GetProperty("ModificationField",
                    BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public
                    | BindingFlags.DeclaredOnly);

                if (property == null) continue;
                return (int)property.GetValue(instance);
            }

            Assert.Fail($"{operationType.Name} declares no ModificationField anywhere in its chain");
            return ModificationFields.None;
        }

        private static string Hex(int field) => field == ModificationFields.None ? "nothing" : $"0x{field:X4}";

        private static string Report(List<string> failures)
        {
            var builder = new StringBuilder();
            builder.Append(failures.Count).Append(" track(s) disagree:");
            foreach (var failure in failures) builder.Append('\n').Append("  ").Append(failure);
            return builder.ToString();
        }

        // THE ONE THIS FILE EXISTS FOR.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void EveryTrack_TakesTheFieldItsOwnStructuralOperationDeclares()
        {
            var failures = new List<string>();
            var swept = 0;

            foreach (var obj in Objects)
            foreach (var track in ObjectTracks)
            {
                var declared = ModificationFieldOf(KeyOperationTypes.GetStructural(track, obj));
                var table = KeyTrackModificationFields.Get(track, obj);
                swept++;

                if (declared == table) continue;

                failures.Add($"{track} on {obj.GetType().Name}: the operation writes " +
                             $"{Hex(declared)} while the table answers {Hex(table)}");
            }

            Assert.GreaterOrEqual(swept, 24, "the track list matched almost nothing");
            Assert.IsEmpty(failures, Report(failures));
        }

        // The value operation edits the same field the structural one adds, so it declares the same
        // id - and the table serves both.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void EveryTrack_HasAValueOperationDeclaringTheSameField()
        {
            var failures = new List<string>();

            foreach (var obj in Objects)
            foreach (var track in ObjectTracks)
            {
                var structural = ModificationFieldOf(KeyOperationTypes.GetStructural(track, obj));
                var value = ModificationFieldOf(KeyOperationTypes.GetValue(track, obj));

                if (structural == value) continue;

                failures.Add($"{track} on {obj.GetType().Name}: add writes {Hex(structural)} " +
                             $"while the value edit writes {Hex(value)}");
            }

            Assert.IsEmpty(failures, Report(failures));
        }

        // The inversion of what this file used to assert, and the reason the table takes an object:
        // two declarations are two ids even where they share a wire key, so a Colour override on a
        // shape and one on a text are different fields and could never be confused for each other.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Colour_IsADifferentFieldPerObjectType()
        {
            var shape = KeyTrackModificationFields.Get(KeyTrack.Color, new ShapeObject());
            var text = KeyTrackModificationFields.Get(KeyTrack.Color, new TextObject());

            Assert.AreEqual(ModificationFields.ShapeColors, shape);
            Assert.AreEqual(ModificationFields.TextColors, text);
            Assert.AreNotEqual(shape, text, "the two colour fields collapsed back into one id");
        }

        // An object that carries no colour track at all gets None rather than one of the two: the
        // track is not shown for it, and answering would report an override against a missing field.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Colour_OnAnObjectWithoutOne_AnswersNothing()
        {
            Assert.AreEqual(ModificationFields.None,
                KeyTrackModificationFields.Get(KeyTrack.Color, new RectObject()));
        }

        // An override is recorded against a RectObject, and an audio track belongs to a LevelTrack -
        // so answering anything at all here would make the timeline offer a revert that reverts
        // nothing.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void TheAudioTracks_HaveNoFieldAtAll()
        {
            foreach (var track in AudioTracks)
            foreach (var obj in Objects)
            {
                Assert.AreEqual(ModificationFields.None, KeyTrackModificationFields.Get(track, obj),
                    $"{track} answered with a field");
            }
        }

        // Every other member of the enum - the camera, the level-global events, the post-processing
        // tracks - is level-scoped and equally has no per-instance override.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void OnlyTheObjectTracks_AnswerWithAField()
        {
            var answered = new List<KeyTrack>();

            foreach (KeyTrack track in Enum.GetValues(typeof(KeyTrack)))
            foreach (var obj in Objects)
            {
                if (KeyTrackModificationFields.Get(track, obj) == ModificationFields.None) continue;
                if (!answered.Contains(track)) answered.Add(track);
            }

            CollectionAssert.AreEquivalent(ObjectTracks, answered,
                "a track outside the per-object set answered with an override field");
        }

        // Two tracks sharing an id would make one track's marker follow the other's override. Asked
        // per object, since Colour is deliberately two different answers.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void NoTwoTracks_ShareAFieldOnOneObject()
        {
            foreach (var obj in Objects)
            {
                var owners = new Dictionary<int, KeyTrack>();

                foreach (var track in ObjectTracks)
                {
                    var field = KeyTrackModificationFields.Get(track, obj);
                    if (field == ModificationFields.None) continue;

                    Assert.IsFalse(owners.TryGetValue(field, out var owner),
                        $"{track} and {owner} both claim {Hex(field)} on {obj.GetType().Name}");
                    owners[field] = track;
                }
            }
        }
    }
}
