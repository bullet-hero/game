using System.IO;
using System.Linq;
using BH.Core;
using BH.Core.Models;
using BH.Core.Models.Controls;
using BH.Core.Services;
using BH.GameEditor;
using BH.GameEditor.Agent;
using BH.GameEditor.Base;
using BH.GameEditor.Operations;
using BH.GameEditor.Services;
using BH.SDK.Agent;
using BH.SDK.Generators;
using BH.SDK.Models;
using BH.SDK.Models.Enums.Meta;
using BH.SDK.Models.Objects;
using BH.SDK.Models.Primitives;
using BH.SDK.Models.SettingGroups;
using BH.SDK.Rules;
using BH.Services.GameEditor.Agent;
using BH.Services.GameEditor.Agent.Steps;
using BH.Services.GameEditor.Services;
using BH.Services.GameEditor.Utils;
using BH.Services.Shared;
using BH.Services.Shared.Agent;
using NUnit.Framework;
using UnityEngine;

namespace BH.Services.GameEditor.Tests
{
    // The handlers called directly, over a template scope: a real LevelState needs the game's registries.
    public class AgentGeneratorHandlersTests
    {
        private const string Grid = "gen_geometry_grid";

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
            public readonly AgentGeneratorHandlers Handlers;
            public readonly Prefab Template;
            public readonly LevelMeta Meta = new();

            public Fixture()
            {
                var builder = new LevelStateBuilder(null, null, null, null);
                Pool = new OperationPool(ScriptableObject.CreateInstance<LevelEditorSettings>(), builder,
                    new PrefabMaterializer(builder, ScriptableObject.CreateInstance<ResourceSettings>()),
                    new GameEditorSettings());
                Buffer = new OperationBuffer(Pool, new GameEditorSettings(), PlatformKind.Desktop);
                Editor = new LevelEditor(Buffer, Pool);

                var level = new Level();
                level.Settings.Fps = 60;
                level.Settings.FrameDuration = 600;
                GameData.SetLevel(level);
                GameData.SetMeta(new LevelMetaInfo((DirectoryInfo)null, Meta));

                Template = new Prefab
                {
                    PrefabId = PrefabId.NewGuid(),
                    ObjectIdCounter = 1,
                    Root = { Span = new FrameSpan(FrameRules.MinFrame, 600) },
                };
                level.Resources.Prefabs.Add(Template.PrefabId, Template);
                GameData.SetActiveScope(Template);

                Handlers = new AgentGeneratorHandlers(Editor, Pool, GameData, Session, Gate,
                    new GeneratorExternalInputsService(GameData, null, null), null);
            }

            public AgentException Fails(string json)
                => Assert.Throws<AgentException>(() => Handlers.CallJson(AgentProtocol.Methods.GeneratorRun, json));

            public string Run(string json) => Handlers.CallJson(AgentProtocol.Methods.GeneratorRun, json);

            public void Dispose()
            {
                Editor.Dispose();
                Buffer.Dispose();
                Pool.Dispose();
            }
        }

        private static string Request(string id = Grid, string extra = "", int revision = 0)
            => "{\"expectedRevision\":" + revision + ",\"id\":\"" + id + "\",\"start\":1,\"end\":121" + extra + "}";

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void List_HoldsScopeGeneratorsOnly()
        {
            var f = new Fixture();
            var answer = f.Handlers.CallJson(AgentProtocol.Methods.GeneratorList, null);

            StringAssert.Contains(Grid, answer);
            StringAssert.DoesNotContain("gen_level_empty", answer);
            StringAssert.Contains("\"total\":" + GeneratorRegistry.All.OfType<IScopeGenerator>().Count(), answer);
            f.Dispose();
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Schema_NamesTheFields_AndRefusesALevelGeneratorOrAnUnknownId()
        {
            var f = new Fixture();
            var answer = f.Handlers.CallJson(AgentProtocol.Methods.GeneratorSchema, "{\"id\":\"" + Grid + "\"}");
            StringAssert.Contains("\"order\":[", answer);

            var level = Assert.Throws<AgentException>(() =>
                f.Handlers.CallJson(AgentProtocol.Methods.GeneratorSchema, "{\"id\":\"gen_level_empty\"}"));
            Assert.AreEqual(AgentErrorCode.InvalidParams, level.Code);

            var unknown = Assert.Throws<AgentException>(() =>
                f.Handlers.CallJson(AgentProtocol.Methods.GeneratorSchema, "{\"id\":\"gen_nope\"}"));
            Assert.AreEqual(AgentErrorCode.NotFound, unknown.Code);
            f.Dispose();
        }

        // OpRunGenerator rebuilds the LevelState, which needs the game's registries, so a whole run cannot
        // execute here; the step is driven up to the operation it rents.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Step_ClampsTheWindow_AndRentsOneRunOperation()
        {
            var f = new Fixture();
            var generator = (IScopeGenerator)GeneratorRegistry.Get(Grid);
            var step = new GeneratorRunStep
            {
                Generator = generator,
                Parameters = generator.CreateDefaultParameters(),
                Start = 0,
                End = 9999,
            };
            var context = new AgentStepContext(f.Pool);
            context.Bind(f.Template, f.Template, 60);
            var children = new System.Collections.Generic.List<LevelEditorOperation>();
            var state = default(LevelState);

            var ok = step.TryPrepare(context, f.GameData.Level, f.Meta, ref state, children, out var error);

            Assert.IsTrue(ok, error);
            Assert.AreEqual(1, children.Count);
            Assert.IsInstanceOf<OpRunGenerator>(children[0]);
            Assert.AreEqual(2, context.Warnings.Count, string.Join("; ", context.Warnings));
            StringAssert.Contains("start: 0 -> 1", context.Warnings[0]);
            StringAssert.Contains("end: 9999 -> 601", context.Warnings[1]);
            f.Pool.Release(children[0]);
            f.Dispose();
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Run_ChecksInOrder_LockedBusyStale()
        {
            var f = new Fixture();
            f.Gate.IsWriteBlocked = true;
            f.Editor.IsLocked = true;
            Assert.AreEqual(AgentErrorCode.Locked, f.Fails(Request(revision: 9)).Code);

            f.Editor.IsLocked = false;
            Assert.AreEqual(AgentErrorCode.UserBusy, f.Fails(Request(revision: 9)).Code);

            f.Gate.IsWriteBlocked = false;
            var stale = f.Fails(Request(revision: 9));
            Assert.AreEqual(AgentErrorCode.Stale, stale.Code);
            Assert.AreEqual(f.Session.Revision, stale.ErrorData.Revision);
            Assert.AreEqual(0, f.Template.Objects.Count);
            f.Dispose();
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Run_WithAnUnknownParameter_AnswersInvalidParams_AndWritesNothing()
        {
            var f = new Fixture();
            var exception = f.Fails(Request(extra: ",\"parameters\":{\"NoSuchField\":1}"));

            Assert.AreEqual(AgentErrorCode.InvalidParams, exception.Code);
            StringAssert.Contains("NoSuchField", exception.Message);
            Assert.AreSame(f.Buffer.Graph.Root, f.Buffer.Current);
            f.Dispose();
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Run_WithoutAWindow_OrAModifierWithNoSelection_AnswersInvalidParamsOrRefused()
        {
            var f = new Fixture();
            var noEnd = Assert.Throws<AgentException>(() =>
                f.Run("{\"expectedRevision\":0,\"id\":\"" + Grid + "\",\"start\":1}"));
            Assert.AreEqual(AgentErrorCode.InvalidParams, noEnd.Code);

            var modifier = GeneratorRegistry.All.OfType<IScopeGenerator>().First(g =>
                g.Requirements.HasFlag(GeneratorRequirements.Selection)
                && !g.Requirements.HasFlag(GeneratorRequirements.LevelScope));
            var refused = f.Fails(Request(modifier.NameKey));
            Assert.AreEqual(AgentErrorCode.Refused, refused.Code);
            StringAssert.Contains("selection", refused.Message);
            Assert.AreSame(f.Buffer.Graph.Root, f.Buffer.Current);
            f.Dispose();
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void AsRuns_JoinsConsecutiveIds()
        {
            CollectionAssert.AreEqual(new[] { "3-5", "9", "11-12" },
                AgentGeneratorHandlers.AsRuns(new[] { 12, 3, 4, 5, 9, 11 }));
            Assert.IsEmpty(AgentGeneratorHandlers.AsRuns(new int[0]));
        }
    }
}
