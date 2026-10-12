using System.Linq;
using BH.SDK.Models.Enums.Meta;
using BH.SDK.Models.Enums.Settings;
using BH.SDK.Models.Objects;
using BH.SDK.Models.Primitives;
using BH.SDK.Agent;
using BH.Services.GameEditor.Agent;
using BH.Services.Shared.Agent;
using NUnit.Framework;

namespace BH.Services.GameEditor.Tests
{
    // The verbs that write the level rather than one object: level keys, settings, audio, prefabs. Native
    // groups are brought per test (AgentTestBed), so what these pin is the model, the history and the refusals.
    public class AgentLevelVerbsTests
    {
        private const string MarkerKey =
            "{\"op\":\"levelkey\",\"owner\":\"game\",\"track\":\"marker\",\"frame\":120,\"value\":{\"name\":\"drop\"}}";

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void LevelKey_OnTheMarkerTrack_AddsOnANewFrame_EditsInPlaceOnAnExistingOne_AndUndoRestores()
        {
            using var f = new AgentTestBed();
            Assert.IsTrue(f.Run("[" + MarkerKey + "]"));

            var markers = f.Level.Game.Events.Markers;
            Assert.AreEqual(1, markers.Count);
            Assert.AreEqual(120, markers[0].Frame, "level keys are global frames, stored as given");
            Assert.AreEqual("drop", markers[0].Name);

            Assert.IsTrue(f.Run("[" + MarkerKey.Replace("drop", "chorus") + "]"));
            Assert.AreEqual(1, markers.Count, "the same frame is edited, not duplicated");
            Assert.AreEqual("chorus", markers[0].Name);

            f.Undo();
            Assert.AreEqual("drop", markers[0].Name);
            f.Undo();
            Assert.AreEqual(0, markers.Count);
            Assert.AreEqual(AiGeneration.NotSpecified, f.Meta.LevelAiGenerated);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void LevelUnkey_OnAMissingFrameIsRefused_OnAnExistingOneRemovesIt()
        {
            using var f = new AgentTestBed();
            f.Run("[" + MarkerKey + "]");
            const string unkey = "{\"op\":\"levelunkey\",\"owner\":\"game\",\"track\":\"marker\",\"frame\":";

            Assert.IsFalse(f.Run("[" + unkey + "121}]"));
            StringAssert.Contains("no key on frame 121", f.Context.FailureReason);

            Assert.IsTrue(f.Run("[" + unkey + "120}]"));
            Assert.AreEqual(0, f.Level.Game.Events.Markers.Count);
            f.Undo();
            Assert.AreEqual(1, f.Level.Game.Events.Markers.Count);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void LevelKey_OnACameraTrack_WritesTheKey_AndUndoRemovesIt()
        {
            using var f = new AgentTestBed();
            f.WithCameraState();

            Assert.IsTrue(f.Run("[{\"op\":\"levelkey\",\"owner\":\"camera\",\"track\":\"zoom\",\"frame\":10," +
                                "\"value\":{\"kind\":\"FloatValue\",\"value\":2},\"ease\":\"Linear\"}]"),
                f.Context.FailureReason);
            Assert.AreEqual(1, f.Level.Game.CameraEvents.Zooms.Count);
            Assert.AreEqual(10, f.Level.Game.CameraEvents.Zooms[0].Frame);

            f.Undo();
            Assert.AreEqual(0, f.Level.Game.CameraEvents.Zooms.Count);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void LevelKey_WithAnUnknownOwnerOrTrack_IsInvalidParams_NamingTheChoices()
        {
            using var f = new AgentTestBed();

            var owner = Assert.Throws<AgentException>(() => f.Run(
                "[{\"op\":\"levelkey\",\"owner\":\"sky\",\"track\":\"zoom\",\"frame\":1,\"value\":1}]"));
            Assert.AreEqual(AgentErrorCode.InvalidParams, owner.Code);
            StringAssert.Contains("camera", owner.Message);

            var track = Assert.Throws<AgentException>(() => f.Run(
                "[{\"op\":\"levelkey\",\"owner\":\"camera\",\"track\":\"bloom\",\"frame\":1,\"value\":1}]"));
            StringAssert.Contains("zoom", track.Message);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Setting_Duration_ClampsAndWarns_AndUndoRestoresTheLength()
        {
            using var f = new AgentTestBed();
            var orientation = f.Level.Settings.Orientation;

            Assert.IsTrue(f.Run("[{\"op\":\"setting\",\"field\":\"duration\",\"value\":300}]"));
            Assert.AreEqual(300, f.Level.Settings.FrameDuration);

            Assert.IsTrue(f.Run("[{\"op\":\"setting\",\"field\":\"seed\",\"value\":-5},{\"op\":\"setting\"," +
                                "\"field\":\"orientation\",\"value\":\"Vertical\"}]"));
            Assert.AreEqual(0, f.Level.Settings.Seed);
            Assert.AreEqual(LevelOrientation.Vertical, f.Level.Settings.Orientation);
            Assert.IsTrue(f.Context.Warnings.Any(w => w.StartsWith("seed: -5 -> 0")));

            f.Undo();
            Assert.AreEqual(orientation, f.Level.Settings.Orientation);
            f.Undo();
            Assert.AreEqual(600, f.Level.Settings.FrameDuration);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Setting_WithAnUnknownOrientation_IsInvalidParams()
        {
            using var f = new AgentTestBed();

            var exception = Assert.Throws<AgentException>(() => f.Run(
                "[{\"op\":\"setting\",\"field\":\"orientation\",\"value\":\"Sideways\"}]"));
            Assert.AreEqual(AgentErrorCode.InvalidParams, exception.Code);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void AudioTrack_WithKeys_IsOneNode_KeysAreLocalToTheSpan_AndUndoRemovesTheTrack()
        {
            using var f = new AgentTestBed();
            f.WithAudioState();

            Assert.IsTrue(f.Run("[{\"op\":\"audiotrack\",\"ref\":\"$t\",\"start\":10,\"name\":\"bgm\"," +
                                "\"duration\":\"f:300\",\"volume\":0.5}," +
                                "{\"op\":\"audiokey\",\"id\":\"$t\",\"track\":\"volume\",\"frame\":20,\"value\":0.25}]"),
                f.Context.FailureReason);

            var id = f.Context.CreatedAudio["$t"];
            var track = f.Level.Audio.Tracks[id];
            Assert.AreEqual("bgm", track.Name);
            Assert.AreEqual(10, track.Span.StartFrame);
            Assert.AreEqual(300, track.Span.FrameDuration);
            Assert.AreEqual(0.5f, track.Volume);
            Assert.AreEqual(1, track.Effects.Volumes.Count);
            Assert.AreEqual(11, track.Effects.Volumes[0].Frame, "global 20 on a track starting at 10 is local 11");
            Assert.AreSame(f.Buffer.Graph.Root, f.Buffer.Current.Parent, "one node for the whole batch");

            f.Undo();
            Assert.AreEqual(0, f.Level.Audio.Tracks.Count);
            f.Redo();
            Assert.AreEqual(1, f.Level.Audio.Tracks[id].Effects.Volumes.Count, "a replay lands on the same id");
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void AudioKey_ClampsAVolumeAndRefusesAMissingTrack()
        {
            using var f = new AgentTestBed();
            f.WithAudioState();
            f.Run("[{\"op\":\"audiotrack\",\"ref\":\"$t\",\"start\":1}]");
            var id = f.Context.CreatedAudio["$t"].value;

            Assert.IsTrue(f.Run("[{\"op\":\"audiokey\",\"id\":" + id + ",\"track\":\"volume\",\"frame\":5," +
                                "\"value\":5}]"));
            Assert.IsTrue(f.Context.Warnings.Any(w => w.StartsWith("value: 5 -> 1")));

            Assert.IsFalse(f.Run("[{\"op\":\"audiokey\",\"id\":999,\"track\":\"volume\",\"frame\":5,\"value\":1}]"));
            StringAssert.Contains("999", f.Context.FailureReason);

            Assert.IsFalse(f.Run("[{\"op\":\"audiounkey\",\"id\":" + id + ",\"track\":\"volume\",\"frame\":99}]"));
            Assert.IsTrue(f.Run("[{\"op\":\"audiounkey\",\"id\":" + id + ",\"track\":\"volume\",\"frame\":5}]"));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void AudioSet_AFrozenAReversedAndALateClip_AreEachWarnedAbout_AndTheWarningRemembersItsStep()
        {
            using var f = new AgentTestBed();
            f.WithAudioState();
            f.Run("[{\"op\":\"audiotrack\",\"ref\":\"$t\",\"start\":10,\"duration\":\"f:300\"}]");
            var id = f.Context.CreatedAudio["$t"].value;

            Assert.IsTrue(f.Run("[{\"op\":\"audioset\",\"id\":" + id + ",\"volume\":0.5}," +
                                "{\"op\":\"audioset\",\"id\":" + id + ",\"speed\":0,\"offset\":-2}]"));
            Assert.IsTrue(f.Context.Warnings.Any(w => w.Contains("speed 0 freezes")),
                string.Join("; ", f.Context.Warnings));
            var late = f.Context.Warnings.ToList().FindIndex(w => w.Contains("2 s after the track"));
            Assert.GreaterOrEqual(late, 0, string.Join("; ", f.Context.Warnings));
            Assert.AreEqual(1, f.Context.WarningSteps[late], "the audioset is the batch's second step");

            Assert.IsTrue(f.Run("[{\"op\":\"audioset\",\"id\":" + id + ",\"speed\":-1}]"));
            Assert.IsTrue(f.Context.Warnings.Any(w => w.Contains("plays the clip backwards")));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void AudioKey_ALoneLaterKey_WarnsItHoldsBackToTheTrackStart_AKeyOnTheStartDoesNot()
        {
            using var f = new AgentTestBed();
            f.WithAudioState();
            f.Run("[{\"op\":\"audiotrack\",\"ref\":\"$t\",\"start\":10,\"duration\":\"f:300\"}]");
            var id = f.Context.CreatedAudio["$t"].value;

            Assert.IsTrue(f.Run("[{\"op\":\"audiokey\",\"id\":" + id + ",\"track\":\"stereoPan\",\"frame\":10," +
                                "\"value\":0.5}]"));
            Assert.IsFalse(f.Context.Warnings.Any(w => w.Contains("had no keys")), "a key on the start frame");

            Assert.IsTrue(f.Run("[{\"op\":\"audiokey\",\"id\":" + id + ",\"track\":\"volume\",\"frame\":40," +
                                "\"value\":0.5}]"));
            Assert.IsTrue(f.Context.Warnings.Any(w => w.Contains("volume had no keys") && w.Contains("10-39")));

            Assert.IsTrue(f.Run("[{\"op\":\"audiokey\",\"id\":" + id + ",\"track\":\"volume\",\"frame\":80," +
                                "\"value\":1}]"));
            Assert.IsFalse(f.Context.Warnings.Any(w => w.Contains("had no keys")), "the track has a key already");
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void AudioDelete_RemovesTheTrack_AndUndoBringsItBack()
        {
            using var f = new AgentTestBed();
            f.WithAudioState();
            f.Run("[{\"op\":\"audiotrack\",\"ref\":\"$t\",\"start\":1,\"name\":\"keep\"}]");
            var id = f.Context.CreatedAudio["$t"];

            Assert.IsTrue(f.Run("[{\"op\":\"audiodelete\",\"ids\":[" + id.value + "]}]"));
            Assert.AreEqual(0, f.Level.Audio.Tracks.Count);

            f.Undo();
            Assert.AreEqual("keep", f.Level.Audio.Tracks[id].Name);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void AnObjectVerbOnAnAudioRef_IsRefusedNamingTheKind()
        {
            using var f = new AgentTestBed();
            f.WithAudioState();

            Assert.IsFalse(f.Run("[{\"op\":\"audiotrack\",\"ref\":\"$t\",\"start\":1}," +
                                 "{\"op\":\"name\",\"id\":\"$t\",\"value\":\"x\"}]"));
            StringAssert.Contains("audio track", f.Context.FailureReason);
            Assert.AreEqual(0, f.Level.Audio.Tracks.Count, "the whole batch rolled back");
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void CreatePrefab_InATemplate_PlacesIt_AndUndoRemovesIt()
        {
            using var f = new AgentTestBed(true);
            var other = f.AddTemplate();

            Assert.IsTrue(f.Run("[{\"op\":\"create\",\"type\":\"prefab\",\"ref\":\"$p\",\"start\":5," +
                                "\"prefab\":\"" + other.PrefabId.value + "\",\"duration\":\"f:60\"}]"),
                f.Context.FailureReason);

            var placement = (PrefabObject)f.Scope.Objects[f.Context.Created["$p"]];
            Assert.AreEqual(other.PrefabId, placement.PrefabId);
            Assert.AreEqual(60, placement.Span.FrameDuration);

            f.Undo();
            Assert.AreEqual(0, f.Scope.Objects.Count);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void CreatePrefab_OfAMissingOrSelfContainingTemplate_IsRefused()
        {
            using var f = new AgentTestBed(true);

            Assert.IsFalse(f.Run("[{\"op\":\"create\",\"type\":\"prefab\",\"ref\":\"$p\",\"start\":1," +
                                 "\"prefab\":\"" + System.Guid.NewGuid() + "\"}]"));
            StringAssert.Contains("no prefab", f.Context.FailureReason);

            Assert.IsFalse(f.Run("[{\"op\":\"create\",\"type\":\"prefab\",\"ref\":\"$p\",\"start\":1," +
                                 "\"prefab\":\"" + f.Scope.PrefabId.value + "\"}]"));
            StringAssert.Contains("place itself", f.Context.FailureReason);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void CreatePrefab_WithoutAPrefabId_IsInvalidParams()
        {
            using var f = new AgentTestBed();

            var exception = Assert.Throws<AgentException>(() => f.Run(
                "[{\"op\":\"create\",\"type\":\"prefab\",\"ref\":\"$p\",\"start\":1}]"));
            Assert.AreEqual(AgentErrorCode.InvalidParams, exception.Code);
            StringAssert.Contains("prefab", exception.Message);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void PrefabPackAndFlatten_RefuseWhatTheEditorsOwnServicesRefuse()
        {
            using var f = new AgentTestBed();
            var placement = new PrefabObject { ObjectId = new ObjectId(1) };
            f.Level.Game.Objects.Add(placement.ObjectId, placement);
            f.Level.Game.Objects.Add(new ObjectId(2), new RectObject { ObjectId = new ObjectId(2) });

            Assert.IsFalse(f.Run("[{\"op\":\"prefab_pack\",\"ref\":\"$p\",\"ids\":[1]}]"));
            StringAssert.Contains("cannot be packed", f.Context.FailureReason);

            Assert.IsFalse(f.Run("[{\"op\":\"prefab_flatten\",\"ids\":[2]}]"));
            StringAssert.Contains("cannot be flattened", f.Context.FailureReason);

            Assert.IsFalse(f.Run("[{\"op\":\"prefab_pack\",\"ref\":\"$p\",\"ids\":[77]}]"));
            StringAssert.Contains("77", f.Context.FailureReason);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void LevelWideVerbs_InATemplate_AreRefusedNamingTheExit()
        {
            using var f = new AgentTestBed(true);

            Assert.IsFalse(f.Run("[" + MarkerKey + "]"));
            StringAssert.Contains("prefab_mode_exit", f.Context.FailureReason);
            Assert.IsFalse(f.Run("[{\"op\":\"setting\",\"field\":\"seed\",\"value\":1}]"));
            Assert.IsFalse(f.Run("[{\"op\":\"audiotrack\",\"ref\":\"$t\",\"start\":1}]"));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void TheTemplateRoot_TakesKeysAndNames_ButNotDeleteSpanOrParent()
        {
            using var f = new AgentTestBed(true);

            Assert.IsTrue(f.Run("[{\"op\":\"key\",\"id\":-3,\"track\":\"position\",\"frame\":1," +
                                "\"value\":{\"kind\":\"Vector2Value\",\"x\":3,\"y\":4}}," +
                                "{\"op\":\"name\",\"id\":-3,\"value\":\"core\"}]"), f.Context.FailureReason);
            Assert.AreEqual(1, f.Scope.Root.Positions.Count);
            Assert.AreEqual("core", f.Scope.Root.Name);

            Assert.IsFalse(f.Run("[{\"op\":\"delete\",\"ids\":[-3]}]"));
            StringAssert.Contains("root", f.Context.FailureReason);
            Assert.IsFalse(f.Run("[{\"op\":\"span\",\"id\":-3,\"duration\":10}]"));
            Assert.IsFalse(f.Run("[{\"op\":\"active\",\"id\":-3,\"value\":false}]"));

            Assert.IsTrue(f.Run("[{\"op\":\"create\",\"type\":\"rect\",\"ref\":\"$a\",\"start\":1,\"parent\":-3}]"),
                f.Context.FailureReason);
            Assert.AreEqual(1, f.Scope.Objects.Count);
        }
    }
}