using System.Collections.Generic;
using BH.SDK.Models.Audio;
using BH.SDK.Models.Events;
using BH.SDK.Models.Interfaces;
using BH.SDK.Models.Objects;
using BH.SDK.Models.Primitives;
using BH.Services.GameEditor.Models;
using BH.Services.GameEditor.Views.Brief;
using NUnit.Framework;

namespace BH.Services.GameEditor.Tests
{
    /// <summary>
    /// What the header line of each inspector tab says. Asserted as PARTS rather than as text - the
    /// formatter emits keys and the string table is what turns them into a sentence, so a test that
    /// compared strings would be testing the translation instead of the decision.
    /// </summary>
    [TestFixture]
    public class BriefInfoFormatterTests
    {
        private class TestScope : IObjectScope
        {
            public Dictionary<ObjectId, RectObject> Objects { get; set; } = new();
        }

        private static RectObject Add(TestScope scope, int id, int parentId = 0,
            int start = 0, int duration = 100, bool active = true, string name = null)
        {
            var obj = new RectObject
            {
                ObjectId = new ObjectId(id),
                ParentObjectId = new ObjectId(parentId),
                Span = new FrameSpan(start, duration),
                Active = active,
                Name = name,
            };
            scope.Objects.Add(obj.ObjectId, obj);
            return obj;
        }

        private static List<string> Keys(BriefLine line)
        {
            var keys = new List<string>();
            for (var i = 0; i < line.Parts.Count; i++)
            {
                var part = line.Parts[i];
                keys.Add(part.IsLiteral ? "!" + part.Text : part.Key);
            }
            return keys;
        }

        // ==================== Object ====================

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void ForObjects_Single_IsIdThenTypeThenName()
        {
            var scope = new TestScope();
            var obj = Add(scope, 12, name: "Boss core");

            var line = BriefInfoFormatter.ForObjects(new List<RectObject> { obj }, scope);

            Assert.AreEqual(
                new[] { BriefInfoFormatter.KeyId, "!Rect", BriefInfoFormatter.KeyNamed },
                Keys(line).ToArray());
            Assert.AreEqual(12, line.Parts[0].Args[0]);
            Assert.AreEqual("Boss core", line.Parts[2].Args[0]);
        }

        // A nameless object is the ordinary state of a freshly created one, and an empty pair of
        // quotes reads as a name that failed to load rather than as one that was never given.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void ForObjects_NoName_OmitsTheNamePart()
        {
            var scope = new TestScope();
            var obj = Add(scope, 12);

            var line = BriefInfoFormatter.ForObjects(new List<RectObject> { obj }, scope);

            Assert.AreEqual(new[] { BriefInfoFormatter.KeyId, "!Rect" }, Keys(line).ToArray());
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void ForObjects_Empty_IsEmptyLine()
        {
            Assert.IsTrue(BriefInfoFormatter.ForObjects(new List<RectObject>(), new TestScope()).IsEmpty);
            Assert.IsTrue(BriefInfoFormatter.ForObjects(null, new TestScope()).IsEmpty);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void ForObjects_Multi_CountsObjectsAndDistinctTypes()
        {
            var scope = new TestScope();
            var a = Add(scope, 1);
            var b = Add(scope, 2);
            var c = new ShapeObject { ObjectId = new ObjectId(3), Span = new FrameSpan(0, 10) };
            scope.Objects.Add(c.ObjectId, c);

            var line = BriefInfoFormatter.ForObjects(new List<RectObject> { a, b, c }, scope);

            Assert.AreEqual(
                new[] { BriefInfoFormatter.KeyObjects, BriefInfoFormatter.KeyTypes },
                Keys(line).ToArray());
            Assert.AreEqual(3, line.Parts[0].Args[0]);
            Assert.AreEqual(2, line.Parts[1].Args[0]);
            Assert.AreEqual(BriefSeverity.None, line.Status.Severity);
        }

        // The whole point of the status: this object is authored, ticked active and selected, and
        // renders on no frame at all - and nothing else on the screen says so.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void ForObjects_ChildOutsideParentSpan_WarnsItDoesNotPlay()
        {
            var scope = new TestScope();
            Add(scope, 1, duration: 10);
            var child = Add(scope, 2, parentId: 1, start: 50, duration: 10);

            var line = BriefInfoFormatter.ForObjects(new List<RectObject> { child }, scope);

            Assert.AreEqual(BriefSeverity.Warning, line.Status.Severity);
            Assert.AreEqual(BriefInfoFormatter.KeyNotPlaying, line.Status.Key);
        }

        // The same status computed against a TEMPLATE ROOT, which is where it went wrong: the root
        // is a field of the Prefab and never an entry in its Objects, so the span resolve answers
        // "no such object" - which is not the same statement as "plays on no frame". Every root the
        // author selected in Prefab Mode was reported as not playing.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void ForObjects_TemplateRoot_HasNoStatus()
        {
            var prefab = new Prefab();
            prefab.Root.Name = "Trail";

            var line = BriefInfoFormatter.ForObjects(new List<RectObject> { prefab.Root }, prefab);

            Assert.AreEqual(BriefSeverity.None, line.Status.Severity);
            Assert.AreEqual(
                new[] { BriefInfoFormatter.KeyId, "!Rect", BriefInfoFormatter.KeyNamed },
                Keys(line).ToArray());
            Assert.AreEqual(ObjectId.PrefabRoot.value, line.Parts[0].Args[0]);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void ForObjects_InactiveAncestor_WarnsItIsHidden()
        {
            var scope = new TestScope();
            Add(scope, 1, active: false);
            Add(scope, 2, parentId: 1);
            var grandChild = Add(scope, 3, parentId: 2);

            var line = BriefInfoFormatter.ForObjects(new List<RectObject> { grandChild }, scope);

            Assert.AreEqual(BriefSeverity.Warning, line.Status.Severity);
            Assert.AreEqual(BriefInfoFormatter.KeyHiddenByParent, line.Status.Key);
        }

        // Its OWN checkbox is what the Active toggle two rows below already shows - repeating it in
        // the status would make the status noise on every deliberately hidden object.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void ForObjects_InactiveItself_RaisesNoStatus()
        {
            var scope = new TestScope();
            var obj = Add(scope, 1, active: false);

            var line = BriefInfoFormatter.ForObjects(new List<RectObject> { obj }, scope);

            Assert.AreEqual(BriefSeverity.None, line.Status.Severity);
        }

        // ==================== Keyframe ====================

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void ForKeys_SingleObjectKey_IsIdThenTrackName()
        {
            var keys = new List<KeyId> { new(new ObjectId(12), KeyTrack.Position, 30) };

            var line = BriefInfoFormatter.ForKeys(keys, 1);

            Assert.AreEqual(new[] { BriefInfoFormatter.KeyId, "!Position" }, Keys(line).ToArray());
            Assert.AreEqual(12, line.Parts[0].Args[0]);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void ForKeys_SingleAudioKey_UsesTheAudioIdSlot()
        {
            var keys = new List<KeyId> { new(new AudioId(3), KeyTrack.Volume, 30) };

            var line = BriefInfoFormatter.ForKeys(keys, 1);

            Assert.AreEqual(new[] { BriefInfoFormatter.KeyAudioId, "!Volume" }, Keys(line).ToArray());
            Assert.AreEqual(3, line.Parts[0].Args[0]);
        }

        // An event key belongs to the level rather than to any object, so it has no id to show at
        // all - the one tab where the id slot names a kind instead of a number.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void ForKeys_SingleEventKey_SaysEventInsteadOfAnId()
        {
            var keys = new List<KeyId> { KeyId.Event((int)KeyTrack.Marker, 30) };

            var line = BriefInfoFormatter.ForKeys(keys, 1);

            Assert.AreEqual(new[] { BriefInfoFormatter.KeyEventKey, "!Marker" }, Keys(line).ToArray());
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void ForKeys_Multi_CountsKeysAndTracks()
        {
            var keys = new List<KeyId>
            {
                new(new ObjectId(1), KeyTrack.Position, 0),
                new(new ObjectId(1), KeyTrack.Scale, 0),
                new(new ObjectId(2), KeyTrack.Position, 0),
            };

            var line = BriefInfoFormatter.ForKeys(keys, 2);

            Assert.AreEqual(
                new[] { BriefInfoFormatter.KeyKeyframes, BriefInfoFormatter.KeyTracks },
                Keys(line).ToArray());
            Assert.AreEqual(3, line.Parts[0].Args[0]);
            Assert.AreEqual(2, line.Parts[1].Args[0]);
        }

        // ==================== Effect ====================

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void ForEffects_SinglePresetFound_IsIdThenPresetName()
        {
            var objects = new List<EffectObject> { new() { ObjectId = new ObjectId(12) } };

            var line = BriefInfoFormatter.ForEffects(objects, 1, "Sparks", true);

            Assert.AreEqual(new[] { BriefInfoFormatter.KeyId, BriefInfoFormatter.KeyNamed },
                Keys(line).ToArray());
            Assert.AreEqual(BriefSeverity.None, line.Status.Severity);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void ForEffects_PresetMissing_IsAnError()
        {
            var objects = new List<EffectObject> { new() { ObjectId = new ObjectId(12) } };

            var line = BriefInfoFormatter.ForEffects(objects, 1, null, false);

            Assert.AreEqual(new[] { BriefInfoFormatter.KeyId }, Keys(line).ToArray());
            Assert.AreEqual(BriefSeverity.Error, line.Status.Severity);
            Assert.AreEqual(BriefInfoFormatter.KeyPresetMissing, line.Status.Key);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void ForEffects_Multi_CountsObjectsAndPresets()
        {
            var objects = new List<EffectObject>
            {
                new() { ObjectId = new ObjectId(1) },
                new() { ObjectId = new ObjectId(2) },
            };

            var line = BriefInfoFormatter.ForEffects(objects, 2, "Sparks", true);

            Assert.AreEqual(new[] { BriefInfoFormatter.KeyObjects, BriefInfoFormatter.KeyPresets },
                Keys(line).ToArray());
            Assert.AreEqual(2, line.Parts[1].Args[0]);
        }

        // ==================== Audio ====================

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void ForAudio_SingleLoaded_IsIdThenClipName()
        {
            var tracks = new List<LevelTrack> { new() { AudioId = new AudioId(3) } };

            var line = BriefInfoFormatter.ForAudio(tracks, "track.ogg", true);

            Assert.AreEqual(new[] { BriefInfoFormatter.KeyId, BriefInfoFormatter.KeyNamed },
                Keys(line).ToArray());
            Assert.AreEqual(3, line.Parts[0].Args[0]);
            Assert.AreEqual(BriefSeverity.None, line.Status.Severity);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void ForAudio_ClipNotLoaded_IsAnError()
        {
            var tracks = new List<LevelTrack> { new() { AudioId = new AudioId(3) } };

            var line = BriefInfoFormatter.ForAudio(tracks, "track.ogg", false);

            Assert.AreEqual(BriefSeverity.Error, line.Status.Severity);
            Assert.AreEqual(BriefInfoFormatter.KeyClipMissing, line.Status.Key);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void ForAudio_Multi_CountsTracksOnly()
        {
            var tracks = new List<LevelTrack>
            {
                new() { AudioId = new AudioId(1) },
                new() { AudioId = new AudioId(2) },
            };

            var line = BriefInfoFormatter.ForAudio(tracks, "track.ogg", true);

            Assert.AreEqual(new[] { BriefInfoFormatter.KeyTracks }, Keys(line).ToArray());
            Assert.AreEqual(2, line.Parts[0].Args[0]);
        }

        // ==================== Prefab Mode ====================

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void ForPrefabMode_IsNameThenObjectCount_AndCarriesNoId()
        {
            var line = BriefInfoFormatter.ForPrefabMode("Spikes", 12);

            Assert.AreEqual(
                new[] { BriefInfoFormatter.KeyNamed, BriefInfoFormatter.KeyObjects },
                Keys(line).ToArray());
            Assert.AreEqual(12, line.Parts[1].Args[0]);
        }

        // ==================== Beat ====================

        // A segment IS its start frame everywhere in the project, so `start=` is its id slot.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void ForBeat_IsStartFrameThenTempo()
        {
            var segment = new BeatSegment
            {
                Span = new FrameSpan(120, 600),
                BPM = 128f,
                BeatsPerBar = 4,
            };

            var line = BriefInfoFormatter.ForBeat(segment, false);

            Assert.AreEqual(
                new[] { BriefInfoFormatter.KeyStartFrame, BriefInfoFormatter.KeyBpm, BriefInfoFormatter.KeyBeatsPerBar },
                Keys(line).ToArray());
            Assert.AreEqual(120, line.Parts[0].Args[0]);
            Assert.AreEqual(BriefSeverity.None, line.Status.Severity);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void ForBeat_Overlapping_Warns()
        {
            var segment = new BeatSegment { Span = new FrameSpan(120, 600), BPM = 128f, BeatsPerBar = 4 };

            var line = BriefInfoFormatter.ForBeat(segment, true);

            Assert.AreEqual(BriefSeverity.Warning, line.Status.Severity);
            Assert.AreEqual(BriefInfoFormatter.KeyBeatOverlap, line.Status.Key);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ForBeat_Null_IsEmptyLine()
        {
            Assert.IsTrue(BriefInfoFormatter.ForBeat(null, false).IsEmpty);
        }
    }
}
