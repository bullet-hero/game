using System;
using System.Collections.Generic;
using System.IO;
using BH.Core;
using BH.Core.Models;
using BH.Core.Models.Controls;
using BH.Core.Services;
using BH.GameEditor;
using BH.GameEditor.Agent;
using BH.GameEditor.Services;
using BH.SDK.Agent;
using BH.SDK.Models;
using BH.SDK.Models.Objects;
using BH.SDK.Models.Primitives;
using BH.SDK.Models.SettingGroups;
using BH.Services.GameEditor.Agent;
using BH.Services.GameEditor.Agent.Read;
using BH.Services.Shared.Agent;
using NUnit.Framework;
using UnityEngine;

namespace BH.Services.GameEditor.Tests
{
    // What level.open and level.create decide before touching the editor, and the history the AI reads.
    public class AgentLevelHandlersTests
    {
        private static LevelMetaInfo Info(bool newer = false, bool isProtected = false)
        {
            var meta = new LevelMeta { LevelId = LevelId.NewGuid() };
            if (newer) meta.MinGeneration = int.MaxValue;
            return new LevelMetaInfo(new DirectoryInfo("levels"), meta, levelProtected: isProtected);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void OpenRefusal_AnOrdinaryWritableCleanLevel_IsNotRefused()
            => Assert.IsNull(AgentLevelRules.OpenRefusal(Info(), true, false, false));

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void OpenRefusal_NamesEachReason_PermanentOnesFirst()
        {
            Assert.AreEqual(AgentErrorCode.NewerGeneration,
                AgentLevelRules.OpenRefusal(Info(newer: true), false, true, true).Code);
            Assert.AreEqual(AgentErrorCode.Forbidden, AgentLevelRules.OpenRefusal(Info(), false, true, true).Code);
            Assert.AreEqual(AgentErrorCode.UnsavedChanges, AgentLevelRules.OpenRefusal(Info(), true, true, true).Code);
            Assert.AreEqual(AgentErrorCode.Protected, AgentLevelRules.OpenRefusal(Info(), true, false, true).Code);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void TryFind_MatchesTheGuidInAnySpelling_AndMissesOthers()
        {
            var info = Info();
            var list = new List<LevelMetaInfo> { Info(), info };
            var guid = info.Meta.LevelId.value;

            Assert.IsTrue(AgentLevelRules.TryFind(list, guid.ToString(), out var found));
            Assert.AreEqual(guid, found.Meta.LevelId.value);
            Assert.IsTrue(AgentLevelRules.TryFind(list, guid.ToString("N").ToUpperInvariant(), out _));
            Assert.IsFalse(AgentLevelRules.TryFind(list, Guid.NewGuid().ToString(), out _));
            Assert.IsFalse(AgentLevelRules.TryFind(list, "not a guid", out _));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void BuildEmptyLevel_TakesTheDocumentedDefaults()
        {
            var generated = AgentLevelRules.BuildJson("{\"name\":\"Boss rush\"}");

            Assert.AreEqual(60, generated.Level.Settings.Fps);
            Assert.AreEqual(600, generated.Level.Settings.FrameDuration);
            Assert.AreEqual("Boss rush", AgentText.Of(generated.Meta.LevelName));
            Assert.IsTrue(generated.Level.Game.Events.ScreenLimits.Count > 0, "PinScreenAspect defaults to true");
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void BuildEmptyLevel_ConvertsADurationToAFrameCount()
        {
            var generated = AgentLevelRules.BuildJson("{\"name\":\"x\",\"framerate\":30,\"duration\":\"s:2\"}");

            Assert.AreEqual(30, generated.Level.Settings.Fps);
            Assert.AreEqual(60, generated.Level.Settings.FrameDuration, "a COUNT: no +MinFrame");
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void BuildEmptyLevel_RefusesWhatALevelCannotHave()
        {
            foreach (var json in new[]
                     {
                         "{}", "{\"name\":\" \"}", "{\"name\":\"x\",\"framerate\":0}",
                         "{\"name\":\"x\",\"framerate\":100000}", "{\"name\":\"x\",\"duration\":\"s:-1\"}",
                         "{\"name\":\"x\",\"duration\":99999999}",
                     })
            {
                var exception = Assert.Throws<AgentException>(() => AgentLevelRules.BuildJson(json), json);
                Assert.AreEqual(AgentErrorCode.InvalidParams, exception.Code, json);
            }
        }

        private sealed class History
        {
            public readonly OperationPool Pool;
            public readonly OperationBuffer Buffer;
            public readonly LevelEditor Editor;
            public readonly Level Level = new();
            public readonly LevelMeta Meta = new();
            public readonly Prefab Scope;
            public LevelState State;

            public History()
            {
                var builder = new LevelStateBuilder(null, null, null, null);
                Pool = new OperationPool(ScriptableObject.CreateInstance<LevelEditorSettings>(), builder,
                    new PrefabMaterializer(builder, ScriptableObject.CreateInstance<ResourceSettings>()),
                    new GameEditorSettings());
                Buffer = new OperationBuffer(Pool, new GameEditorSettings(), PlatformKind.Desktop);
                Editor = new LevelEditor(Buffer, Pool);

                Scope = new Prefab { PrefabId = PrefabId.NewGuid(), ObjectIdCounter = 1 };
                Level.Resources.Prefabs.Add(Scope.PrefabId, Scope);
            }

            public void Batch(string caption)
            {
                var parsed = AgentBatchParser.ParseJson(
                    "{\"expectedRevision\":0,\"ops\":[{\"op\":\"create\",\"type\":\"rect\",\"ref\":\"$a\",\"start\":10}]}",
                    60, Meta);
                var context = new AgentStepContext(Pool) { PlannedCreates = parsed.Creates };
                var batch = Pool.Get<OpAgentBatch>();
                batch.Init(caption, Pool, context, parsed.Steps);
                batch.TargetScope = Scope;
                batch.TargetCounter = Scope;
                Assert.IsTrue(Editor.Execute(batch, Level, Meta, ref State));
            }

            public void Dispose()
            {
                Editor.Dispose();
                Buffer.Dispose();
                Pool.Dispose();
            }
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void History_ListsNewestFirst_MarksAiBatches_AndShowsRedoSteps()
        {
            var h = new History();
            h.Batch("first ring");
            h.Batch("second ring");
            h.Editor.Undo(h.Level, h.Meta, ref h.State);

            var lines = AgentHistoryLines.Build(h.Buffer.Graph, DateTime.Now);

            Assert.AreEqual(2, lines.Count);
            StringAssert.Contains(" redo ai op_group_ai-batch \"second ring\"", lines[0]);
            StringAssert.Contains(" current ai op_group_ai-batch \"first ring\"", lines[1]);
            h.Dispose();
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void History_OfAnUntouchedLevel_IsEmpty()
        {
            var h = new History();

            Assert.IsEmpty(AgentHistoryLines.Build(h.Buffer.Graph, DateTime.Now));
            h.Dispose();
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void History_MarksWhatThePredicateCallsTheAis()
        {
            var h = new History();
            h.Batch("ring");

            var lines = AgentHistoryLines.Build(h.Buffer.Graph, DateTime.Now, _ => false);

            StringAssert.Contains(" current author ", lines[0]);
            h.Dispose();
        }
    }
}
