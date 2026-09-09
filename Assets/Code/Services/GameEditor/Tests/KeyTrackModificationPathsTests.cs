using System;
using System.Collections.Generic;
using System.Reflection;
using System.Text;
using BH.SDK.Models.Objects;
using BH.Services.GameEditor.Models;
using BH.Services.GameEditor.Utils;
using NUnit.Framework;

namespace BH.Services.GameEditor.Tests
{
    // TWO TABLES THAT MUST AGREE, AND NOTHING MADE THEM. A per-instance prefab override is recorded
    // by the OPERATION, off its own `ModificationPath` constant; whether the timeline draws the
    // marker that says a track carries one is decided by `KeyTrackModificationPaths`, which restates
    // those same constants per KeyTrack so a view need not rent a pooled operation just to read one.
    // The two are written in different assemblies and nothing checks that they name the same field.
    //
    // BOTH WAYS ROUND ARE SILENT. A path this table gets wrong asks ModificationRecorder about a
    // field the operation never writes, so an overridden track draws no marker - the author reverts
    // nothing because there is visibly nothing to revert. A path it invents for a track whose
    // operation declares none draws a marker for an override that cannot exist. Neither throws,
    // neither logs, and both look exactly like a prefab feature that simply does not work here.
    //
    // The sweep reads `ModificationPath` by reflection because it is `protected virtual` - which is
    // right, since it is the operation's own answer and nothing outside the operation layer should
    // be able to set it. Reading it is what this test does instead of restating twelve constants a
    // third time.

    /// <summary> KeyTrackModificationPaths against the operations themselves: every track's path is
    /// the one its own OpKeyXxx declares, and the audio tracks deliberately have none. </summary>
    public class KeyTrackModificationPathsTests
    {
        // Colour is the one track whose operation depends on the object, so both objects are swept
        // and the table is asserted to answer the same for either - a path is a field NAME, and both
        // ShapeObject and TextObject spell that field the same way.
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
        private static string ModificationPathOf(Type operationType)
        {
            var instance = Activator.CreateInstance(operationType);

            for (var type = operationType; type != null; type = type.BaseType)
            {
                var property = type.GetProperty("ModificationPath",
                    BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public
                    | BindingFlags.DeclaredOnly);

                if (property == null) continue;
                return (string)property.GetValue(instance);
            }

            Assert.Fail($"{operationType.Name} declares no ModificationPath anywhere in its chain");
            return null;
        }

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
        public void EveryTrack_TakesThePathItsOwnStructuralOperationDeclares()
        {
            var failures = new List<string>();
            var swept = 0;

            foreach (var obj in Objects)
            foreach (var track in ObjectTracks)
            {
                var declared = ModificationPathOf(KeyOperationTypes.GetStructural(track, obj));
                var table = KeyTrackModificationPaths.Get(track);
                swept++;

                if (declared == table) continue;

                failures.Add($"{track} on {obj.GetType().Name}: the operation writes " +
                             $"'{declared ?? "nothing"}' while the table answers '{table ?? "nothing"}'");
            }

            Assert.GreaterOrEqual(swept, 24, "the track list matched almost nothing");
            Assert.IsEmpty(failures, Report(failures));
        }

        // The value operation edits the same field the structural one adds, so it declares the same
        // path - and the table serves both.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void EveryTrack_HasAValueOperationDeclaringTheSamePath()
        {
            var failures = new List<string>();

            foreach (var obj in Objects)
            foreach (var track in ObjectTracks)
            {
                var structural = ModificationPathOf(KeyOperationTypes.GetStructural(track, obj));
                var value = ModificationPathOf(KeyOperationTypes.GetValue(track, obj));

                if (structural == value) continue;

                failures.Add($"{track} on {obj.GetType().Name}: add writes '{structural ?? "nothing"}' " +
                             $"while the value edit writes '{value ?? "nothing"}'");
            }

            Assert.IsEmpty(failures, Report(failures));
        }

        // A field name is a field name whichever object carries it, so the table takes no object at
        // all - and Colour is the track that would break if that ever stopped being true.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Colour_SpellsOneFieldForBothObjectTypes()
        {
            var shape = ModificationPathOf(KeyOperationTypes.GetStructural(KeyTrack.Color, new ShapeObject()));
            var text = ModificationPathOf(KeyOperationTypes.GetStructural(KeyTrack.Color, new TextObject()));

            Assert.AreEqual(shape, text, "the two colour operations write different field paths");
            Assert.AreEqual(shape, KeyTrackModificationPaths.Get(KeyTrack.Color));
        }

        // An override is recorded against a RectObject, and an audio track belongs to a LevelTrack -
        // so answering anything at all here would make the timeline offer a revert that reverts
        // nothing.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void TheAudioTracks_HaveNoPathAtAll()
        {
            foreach (var track in AudioTracks)
                Assert.IsNull(KeyTrackModificationPaths.Get(track), $"{track} answered with a path");
        }

        // Every other member of the enum - the camera, the level-global events, the post-processing
        // tracks - is level-scoped and equally has no per-instance override.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void OnlyTheObjectTracks_AnswerWithAPath()
        {
            var answered = new List<KeyTrack>();

            foreach (KeyTrack track in Enum.GetValues(typeof(KeyTrack)))
                if (KeyTrackModificationPaths.Get(track) != null) answered.Add(track);

            CollectionAssert.AreEquivalent(ObjectTracks, answered,
                "a track outside the per-object set answered with an override path");
        }

        // Two tracks sharing a path would make one track's marker follow the other's override.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void NoTwoTracks_ShareAPath()
        {
            var owners = new Dictionary<string, KeyTrack>();

            foreach (var track in ObjectTracks)
            {
                var path = KeyTrackModificationPaths.Get(track);

                Assert.IsNotEmpty(path, $"{track} answered with an empty path");
                Assert.IsFalse(owners.TryGetValue(path, out var owner),
                    $"{track} and {owner} both claim '{path}'");
                owners[path] = track;
            }
        }
    }
}
