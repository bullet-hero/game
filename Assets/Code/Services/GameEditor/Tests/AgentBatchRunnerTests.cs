using System.IO;
using System.Linq;
using BH.Core;
using BH.Core.Models;
using BH.Core.Models.Controls;
using BH.Core.Services;
using BH.GameEditor;
using BH.GameEditor.Services;
using BH.SDK.Agent;
using BH.SDK.Models;
using BH.SDK.Models.Objects;
using BH.SDK.Models.Primitives;
using BH.SDK.Models.SettingGroups;
using BH.Services.GameEditor.Agent;
using BH.Services.GameEditor.Utils;
using BH.Services.Shared;
using BH.Services.Shared.Agent;
using NUnit.Framework;
using UnityEngine;

namespace BH.Services.GameEditor.Tests
{
    // The runner's checks, in their fixed order, called directly rather than through the socket.
    public class AgentBatchRunnerTests
    {
        private sealed class Gate : IAgentWriteGate
        {
            public bool IsWriteBlocked { get; set; }
        }

        private sealed class Fixture
        {
            public readonly OperationPool Pool;
            public readonly OperationBuffer Buffer;
            public readonly LevelEditor Editor;
            public readonly GameData GameData = new();
            public readonly EditorAgentSession Session = new(null, null, null);
            public readonly Gate Gate = new();
            public readonly AgentBatchRunner Runner;

            public Fixture(bool withLevel = true)
            {
                var builder = new LevelStateBuilder(null, null, null, null);
                Pool = new OperationPool(ScriptableObject.CreateInstance<LevelEditorSettings>(), builder,
                    new PrefabMaterializer(builder, ScriptableObject.CreateInstance<ResourceSettings>()), new GameEditorSettings());
                Buffer = new OperationBuffer(Pool, new GameEditorSettings(), PlatformKind.Desktop);
                Editor = new LevelEditor(Buffer, Pool);

                if (withLevel)
                {
                    GameData.SetLevel(new Level());
                    GameData.SetMeta(new LevelMetaInfo((DirectoryInfo)null, new LevelMeta()));
                }

                Runner = new AgentBatchRunner(Editor, Pool, GameData, Session, Gate);
            }

            public AgentException Fails(string json)
                => Assert.Throws<AgentException>(() => Runner.RunJson(json));

            public void Dispose()
            {
                Editor.Dispose();
                Buffer.Dispose();
                Pool.Dispose();
            }
        }

        private const string Op = "{\"op\":\"name\",\"id\":9999,\"value\":\"x\"}";

        private static string Request(int revision, string ops = Op)
            => "{\"expectedRevision\":" + revision + ",\"ops\":[" + ops + "]}";

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Run_WithAStaleRevision_AnswersStaleWithTheCurrentOne()
        {
            var f = new Fixture();
            var exception = f.Fails(Request(41));

            Assert.AreEqual(AgentErrorCode.Stale, exception.Code);
            Assert.AreEqual(f.Session.Revision, exception.ErrorData.Revision);
            f.Dispose();
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Run_InPrefabMode_LandsInTheTemplate_AndTheResultNamesItsScope()
        {
            var f = new Fixture();
            var template = new Prefab { PrefabId = PrefabId.NewGuid(), ObjectIdCounter = 1 };
            f.GameData.Level.Resources.Prefabs.Add(template.PrefabId, template);
            f.GameData.SetActiveScope(template);

            var result = f.Runner.RunJson(Request(0,
                "{\"op\":\"create\",\"type\":\"rect\",\"ref\":\"$a\",\"start\":1,\"name\":\"inner\"}"));

            Assert.AreEqual("prefab:" + template.PrefabId.value, result.Scope);
            Assert.AreEqual(1, template.Objects.Count);
            Assert.AreEqual("inner", template.Objects[new ObjectId(result.Created["$a"])].Name);
            Assert.AreEqual(0, f.GameData.Level.Game.Objects.Count, "the level itself is untouched");
            Assert.IsTrue(result.Hints.Exists(h => h.Key == AgentHintKey.PrefabMode));

            f.Editor.Undo(f.GameData);
            Assert.AreEqual(0, template.Objects.Count, "an undo step reaches the template too");
            f.Dispose();
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Run_WithNoLevel_AnswersNoLevel()
        {
            var f = new Fixture(false);

            Assert.AreEqual(AgentErrorCode.NoLevel, f.Fails(Request(0)).Code);
            f.Dispose();
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Run_ChecksInOrder_LockedBeforeBusyBeforeStale()
        {
            var f = new Fixture();
            f.Gate.IsWriteBlocked = true;
            f.Editor.IsLocked = true;
            Assert.AreEqual(AgentErrorCode.Locked, f.Fails(Request(9)).Code);

            f.Editor.IsLocked = false;
            Assert.AreEqual(AgentErrorCode.UserBusy, f.Fails(Request(9)).Code);

            f.Gate.IsWriteBlocked = false;
            Assert.AreEqual(AgentErrorCode.Stale, f.Fails(Request(9)).Code);
            f.Dispose();
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Run_WithTooManyOrNoOps_AnswersInvalidParams()
        {
            var f = new Fixture();
            Assert.AreEqual(AgentErrorCode.InvalidParams, f.Fails(Request(0, string.Empty)).Code);

            var many = string.Join(",", Enumerable.Repeat(Op, AgentRules.MaxBatchOps + 1));
            Assert.AreEqual(AgentErrorCode.InvalidParams, f.Fails(Request(0, many)).Code);
            f.Dispose();
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Run_WhenAnOpIsRefused_AnswersRefusedWithIndexAndReason_AndLeavesNoHistory()
        {
            var f = new Fixture();
            var exception = f.Fails(Request(0));

            Assert.AreEqual(AgentErrorCode.Refused, exception.Code);
            Assert.AreEqual(0, exception.ErrorData.Index);
            StringAssert.Contains("9999", exception.ErrorData.Reason);
            Assert.AreSame(f.Buffer.Graph.Root, f.Buffer.Current);
            f.Dispose();
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Run_WorldSpaceOnATrackOtherThanPosition_IsInvalidParams()
        {
            var f = new Fixture();
            var exception = f.Fails(Request(0, "{\"op\":\"key\",\"id\":1,\"track\":\"rotation\",\"frame\":1," +
                                               "\"value\":{\"kind\":\"FloatValue\",\"value\":1},\"space\":\"world\"}"));

            Assert.AreEqual(AgentErrorCode.InvalidParams, exception.Code);
            StringAssert.Contains("space", exception.Message);
            f.Dispose();
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Run_WorldSpacePositionInsideATemplate_IsRefused_AndNothingChanges()
        {
            var f = new Fixture();
            var template = new Prefab { PrefabId = PrefabId.NewGuid(), ObjectIdCounter = 1 };
            f.GameData.Level.Resources.Prefabs.Add(template.PrefabId, template);
            f.GameData.SetActiveScope(template);

            var exception = f.Fails(Request(0,
                "{\"op\":\"create\",\"type\":\"rect\",\"ref\":\"$a\",\"start\":1}," +
                "{\"op\":\"key\",\"id\":\"$a\",\"track\":\"position\",\"frame\":1," +
                "\"value\":{\"kind\":\"Vector2Value\",\"x\":3,\"y\":4},\"space\":\"world\"}"));

            Assert.AreEqual(AgentErrorCode.Refused, exception.Code);
            Assert.AreEqual(1, exception.ErrorData.Index);
            StringAssert.Contains("template", exception.ErrorData.Reason);
            Assert.AreEqual(0, template.Objects.Count, "the create before it is rolled back");
            f.Dispose();
        }
    }
}
