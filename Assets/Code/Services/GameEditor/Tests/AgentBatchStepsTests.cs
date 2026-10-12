using System.Linq;
using BH.Core;
using BH.Core.Models.Controls;
using BH.Core.Services;
using BH.Core.Utils;
using BH.GameEditor;
using BH.GameEditor.Agent;
using BH.GameEditor.Services;
using BH.SDK.Models;
using BH.SDK.Models.Data;
using BH.SDK.Models.Enums;
using BH.SDK.Models.Enums.Meta;
using BH.SDK.Models.Objects;
using BH.SDK.Models.Primitives;
using BH.SDK.Models.SettingGroups;
using BH.SDK.Models.Values;
using BH.SDK.Rules;
using BH.Services.GameEditor.Agent;
using BH.Services.GameEditor.Agent.Steps;
using BH.Services.Shared.Agent;
using NUnit.Framework;
using UnityEngine;

namespace BH.Services.GameEditor.Tests
{
    // The verbs over a Prefab as the scope: a real LevelState needs the game's registries, and the steps are
    // scope-agnostic (they read ctx.Scope), so the template stands in for level.Game.
    public class AgentBatchStepsTests
    {
        private sealed class Fixture
        {
            public readonly OperationPool Pool;
            public readonly OperationBuffer Buffer;
            public readonly LevelEditor Editor;
            public readonly Level Level = new();
            public readonly LevelMeta Meta = new();
            public readonly Prefab Scope;
            public LevelState State;

            public AgentStepContext Context;
            public ParsedBatch Parsed;

            public Fixture()
            {
                var builder = new LevelStateBuilder(null, null, null, null);
                Pool = new OperationPool(ScriptableObject.CreateInstance<LevelEditorSettings>(), builder,
                    new PrefabMaterializer(builder, ScriptableObject.CreateInstance<ResourceSettings>()), new GameEditorSettings());
                Buffer = new OperationBuffer(Pool, new GameEditorSettings(), PlatformKind.Desktop);
                Editor = new LevelEditor(Buffer, Pool);

                Level.Settings.Fps = 60;
                Level.Settings.FrameDuration = 600;
                Scope = new Prefab
                {
                    PrefabId = PrefabId.NewGuid(),
                    ObjectIdCounter = 1,
                    Root = { Span = new FrameSpan(FrameRules.MinFrame, 600) },
                };
                Level.Resources.Prefabs.Add(Scope.PrefabId, Scope);
            }

            public bool Run(string ops)
            {
                Parsed = AgentBatchParser.ParseJson("{\"expectedRevision\":0,\"ops\":" + ops + "}", 60, Meta);
                Context = new AgentStepContext(Pool) { PlannedCreates = Parsed.Creates };
                var batch = Pool.Get<OpAgentBatch>();
                batch.Init("test", Pool, Context, Parsed.Steps);
                batch.TargetScope = Scope;
                batch.TargetCounter = Scope;
                return Editor.Execute(batch, Level, Meta, ref State);
            }

            public RectObject Object(string reference) => Scope.Objects[Context.Created[reference]];

            public void Undo() => Editor.Undo(Level, Meta, ref State);
            public void Redo() => Editor.Redo(Level, Meta, ref State);

            public void Dispose()
            {
                Editor.Dispose();
                Buffer.Dispose();
                Pool.Dispose();
            }
        }

        private const string Position = "{\"kind\":\"Vector2Value\",\"x\":3,\"y\":4}";

        private static string KeyOp(string target, int frame, string value = Position)
            => "{\"op\":\"key\",\"id\":" + Quote(target) + ",\"track\":\"position\",\"frame\":" + frame +
               ",\"value\":" + value + "}";

        private static string Create(string reference, string extra = "")
            => "{\"op\":\"create\",\"type\":\"rect\",\"ref\":\"" + reference + "\",\"start\":10" + extra + "}";

        // A $ref is JSON text, an id a bare number.
        private static string Quote(string target) => target.StartsWith("$") ? "\"" + target + "\"" : target;

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void CreateKeyAndName_AreOneHistoryNode_OneUndoRemovesAll_OneRedoRestoresSameIds()
        {
            var f = new Fixture();
            Assert.IsTrue(f.Run("[" + Create("$a", ",\"name\":\"ring\"") + "," + KeyOp("$a", 10) + "]"));

            var id = f.Context.Created["$a"];
            Assert.AreSame(f.Buffer.Graph.Root, f.Buffer.Current.Parent, "one node for the whole batch");
            Assert.AreEqual("ring", f.Object("$a").Name);
            Assert.AreEqual(1, f.Object("$a").Positions.Count);
            Assert.AreEqual(AiGeneration.Yes, f.Meta.LevelAiGenerated);

            f.Undo();
            Assert.AreEqual(0, f.Scope.Objects.Count);
            Assert.AreEqual(AiGeneration.NotSpecified, f.Meta.LevelAiGenerated, "the flag undoes with the batch");

            f.Redo();
            Assert.AreEqual("ring", f.Scope.Objects[id].Name);
            Assert.AreEqual(1, f.Scope.Objects[id].Positions.Count);
            f.Dispose();
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void ABatchWhoseThirdStepTargetsAMissingId_ChangesNothingButTheIdCounter()
        {
            var f = new Fixture();
            var before = f.Level.Copy();
            var counter = f.Scope.ObjectIdCounter;

            var applied = f.Run("[" + Create("$a") + ",{\"op\":\"name\",\"id\":\"$a\",\"value\":\"x\"}," +
                                "{\"op\":\"name\",\"id\":9999,\"value\":\"y\"}]");

            Assert.IsFalse(applied);
            Assert.AreEqual(2, f.Parsed.OpIndexOfStep[f.Context.FailureIndex], "the failure names the op");
            Assert.AreSame(f.Buffer.Graph.Root, f.Buffer.Current, "the history is untouched");

            f.Scope.ObjectIdCounter = counter; // ids are never handed back, by design
            Assert.IsTrue(before.Equals(f.Level), "every other byte of the level is as it was");
            Assert.AreEqual(AiGeneration.NotSpecified, f.Meta.LevelAiGenerated);
            f.Dispose();
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Key_OnAnExistingFrameEditsInPlace_OnANewFrameAdds()
        {
            var f = new Fixture();
            f.Run("[" + Create("$a") + "," + KeyOp("$a", 10) + "]");
            var id = f.Context.Created["$a"];

            f.Run("[" + KeyOp(id.value.ToString(), 10, "{\"kind\":\"Vector2Value\",\"x\":5,\"y\":6}") + "]");
            var obj = f.Scope.Objects[id];
            Assert.AreEqual(1, obj.Positions.Count, "the same frame is edited, not duplicated");
            Assert.AreEqual(5f, ((Vector2Value)obj.Positions[0].Pos).X);

            f.Run("[" + KeyOp(id.value.ToString(), 20) + "]");
            Assert.AreEqual(2, obj.Positions.Count);
            Assert.Less(obj.Positions[0].Frame, obj.Positions[1].Frame);
            f.Dispose();
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Unkey_OnAMissingFrameIsRefused_OnAnExistingOneRemovesIt()
        {
            var f = new Fixture();
            f.Run("[" + Create("$a") + "," + KeyOp("$a", 10) + "]");
            var id = f.Context.Created["$a"];
            var unkey = "{\"op\":\"unkey\",\"id\":" + id.value + ",\"track\":\"position\",\"frame\":";

            Assert.IsFalse(f.Run("[" + unkey + "11}]"));
            Assert.AreEqual(0, f.Context.FailureIndex);
            StringAssert.Contains("no Position key", f.Context.FailureReason);

            Assert.IsTrue(f.Run("[" + unkey + "10}]"));
            Assert.AreEqual(0, f.Scope.Objects[id].Positions.Count);
            f.Dispose();
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Delete_OfAParent_RemovesItsSubtree_AndUndoRestoresIt()
        {
            var f = new Fixture();
            f.Run("[" + Create("$p") + "," + Create("$c", ",\"parent\":\"$p\"") + "]");
            var parent = f.Context.Created["$p"];
            var child = f.Context.Created["$c"];

            Assert.IsTrue(f.Run("[{\"op\":\"delete\",\"ids\":[" + parent.value + "]}]"));
            Assert.AreEqual(0, f.Scope.Objects.Count);

            f.Undo();
            Assert.IsTrue(f.Scope.Objects.ContainsKey(parent));
            Assert.IsTrue(f.Scope.Objects.ContainsKey(child));
            Assert.AreEqual(parent, f.Scope.Objects[child].ParentObjectId);
            f.Dispose();
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Key_FramesAreGlobalForTheAI_AndStoredLocalToTheSpan()
        {
            var f = new Fixture();
            f.Run("[" + Create("$a") + ",{\"op\":\"span\",\"id\":\"$a\",\"start\":100,\"duration\":50}," +
                  KeyOp("$a", 110) + "]");

            var obj = f.Object("$a");
            Assert.AreEqual(100, obj.Span.StartFrame);
            Assert.AreEqual(FrameAnchor.None, obj.Span.Anchors, "given numbers play as given");
            Assert.AreEqual(110 - 100 + FrameRules.MinFrame, obj.Positions[0].Frame);
            f.Dispose();
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Key_BeforeTheObjectStarts_IsRefused()
        {
            var f = new Fixture();
            var applied = f.Run("[" + Create("$a") + ",{\"op\":\"span\",\"id\":\"$a\",\"start\":100}," +
                                KeyOp("$a", 50) + "]");

            Assert.IsFalse(applied);
            Assert.AreEqual(2, f.Parsed.OpIndexOfStep[f.Context.FailureIndex]);
            f.Dispose();
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Layer_IsTheEffectiveOne_UnderAnOffsetParent()
        {
            var f = new Fixture();
            f.Run("[" + Create("$p") + ",{\"op\":\"layer\",\"id\":\"$p\",\"value\":5}," +
                  Create("$c", ",\"parent\":\"$p\"") + ",{\"op\":\"layer\",\"id\":\"$c\",\"value\":8}]");

            var child = f.Object("$c");
            Assert.AreEqual(8, LayerMath.GetGlobalLayer(child, f.Scope));
            Assert.AreEqual(3, child.Layer, "the file stores it relative to the parent");
            f.Dispose();
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Layer_OutOfRange_IsClampedWithAWarning()
        {
            var f = new Fixture();
            f.Run("[" + Create("$a") + ",{\"op\":\"layer\",\"id\":\"$a\",\"value\":5000}]");

            Assert.AreEqual(ValueRules.MaxLayer, f.Object("$a").Layer);
            Assert.IsTrue(f.Context.Warnings.Count > 0);
            f.Dispose();
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void TheAiFlagStep_IsAddedOnce()
        {
            var f = new Fixture();
            f.Run("[" + Create("$a") + "]");
            Assert.IsInstanceOf<AiGeneratedStep>(f.Parsed.Steps[f.Parsed.Steps.Count - 1]);

            var second = AgentBatchParser.ParseJson("{\"ops\":[" + Create("$b") + "]}", 60, f.Meta);
            Assert.IsFalse(second.Steps.Exists(s => s is AiGeneratedStep), "the flag already says yes");
            f.Dispose();
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Parse_NamesTheOpIndexAndFieldOfAMistake()
        {
            var meta = new LevelMeta();
            var exception = Assert.Throws<AgentException>(() =>
                AgentBatchParser.ParseJson("{\"ops\":[" + Create("$a") + ",{\"op\":\"name\",\"id\":\"$a\"," +
                                           "\"value\":\"x\",\"colour\":1}]}", 60, meta));

            StringAssert.Contains("ops[1]", exception.Message);
            StringAssert.Contains("colour", exception.Message);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void ParentAfterLayer_OnTheSameId_Warns()
        {
            var parsed = AgentBatchParser.ParseJson("{\"ops\":[" + Create("$p") + "," + Create("$a") +
                ",{\"op\":\"layer\",\"id\":\"$a\",\"value\":2}," +
                "{\"op\":\"parent\",\"id\":\"$a\",\"parent\":\"$p\"}]}", 60, new LevelMeta());

            Assert.IsTrue(parsed.Warnings.Exists(w => w.Contains("layer after parent")));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Collider_IsSetByCreate_AndRemovedByShapeWithNone()
        {
            var f = new Fixture();
            Assert.IsTrue(f.Run("[{\"op\":\"create\",\"type\":\"shape\",\"ref\":\"$a\",\"start\":10," +
                                "\"shape\":\"Circle\",\"collider\":\"Square\"}]"));

            var shape = (ShapeObject)f.Object("$a");
            Assert.AreNotEqual(ShapeId.Null, shape.ColliderId);
            Assert.AreNotEqual(shape.ShapeId, shape.ColliderId);

            var id = f.Context.Created["$a"].value;
            Assert.IsTrue(f.Run("[{\"op\":\"shape\",\"id\":" + id + ",\"collider\":\"none\"}]"));
            Assert.AreEqual(ShapeId.Null, ((ShapeObject)f.Scope.Objects[new ObjectId(id)]).ColliderId);
            f.Dispose();
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void ShapeOp_NamesAnUnknownField_AndAsksForOneFieldWhenGivenNone()
        {
            var f = new Fixture();

            var unknown = Assert.Throws<AgentException>(() =>
                AgentBatchParser.ParseJson("{\"ops\":[{\"op\":\"shape\",\"id\":4,\"colider\":\"Square\"}]}", 60, f.Meta));
            StringAssert.Contains("unknown field \"colider\"", unknown.Message);

            var empty = Assert.Throws<AgentException>(() =>
                AgentBatchParser.ParseJson("{\"ops\":[{\"op\":\"shape\",\"id\":4}]}", 60, f.Meta));
            StringAssert.Contains("shape, collider, texture, shader", empty.Message);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void AKeyPastTheSpan_IsWarnedAbout()
        {
            var f = new Fixture();
            Assert.IsTrue(f.Run("[" + Create("$a", ",\"duration\":20") + "," + KeyOp("$a", 100) + "]"));

            AgentBatchWarnings.Collect(f.Context);

            Assert.IsTrue(f.Context.Warnings.Any(w => w.Contains("outside its span") && w.Contains("f100")),
                string.Join("; ", f.Context.Warnings));
            f.Dispose();
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void CreatedShapes_GroupTheRefsOfOneShapeOnOneLine()
        {
            var paper = ShapeId.NewGuid();
            var wedge = ShapeId.NewGuid();
            var refs = new System.Collections.Generic.Dictionary<string, ShapeId>
            {
                ["$a#shape"] = paper, ["$b#shape"] = wedge, ["$c#shape"] = paper,
            };

            var byId = AgentBatchRunner.ShapesById(refs);

            Assert.AreEqual(2, byId.Count);
            Assert.AreEqual("$a#shape $c#shape", byId[paper.value.ToString()]);
            Assert.AreEqual("$b#shape", byId[wedge.value.ToString()]);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void APresetName_DropsTheOrdinalItsFolderSortsBy_AndAnswersToBothForms()
        {
            Assert.AreEqual("bong_001", AgentStepContext.PresetName("5_bong_001"));
            Assert.AreEqual("Roboto", AgentStepContext.PresetName("2_Roboto"));
            Assert.AreEqual("bong", AgentStepContext.PresetName("bong"));
            Assert.AreEqual("12_", AgentStepContext.PresetName("12_"));
            Assert.IsTrue(AgentStepContext.IsPresetNamed("5_bong_001", "BONG_001"));
            Assert.IsTrue(AgentStepContext.IsPresetNamed("5_bong_001", "5_bong_001"));
            Assert.IsFalse(AgentStepContext.IsPresetNamed("5_bong_001", "bong"));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void APlacementAtAnotherLayerThanItsPackedSibling_IsWarnedAbout()
        {
            var f = new Fixture();
            var template = PrefabId.NewGuid();
            var packed = new PrefabObject { ObjectId = new ObjectId(1), PrefabId = template, Layer = 51 };
            var later = new PrefabObject { ObjectId = new ObjectId(2), PrefabId = template, Layer = 0 };
            var same = new PrefabObject { ObjectId = new ObjectId(3), PrefabId = template, Layer = 51 };
            f.Scope.Objects.Add(packed.ObjectId, packed);
            f.Scope.Objects.Add(later.ObjectId, later);
            f.Scope.Objects.Add(same.ObjectId, same);
            var ctx = new AgentStepContext(f.Pool);
            ctx.Bind(f.Scope, f.Scope, 60);
            ctx.TryDefineRef("$same", same.ObjectId);
            AgentBatchWarnings.Collect(ctx);
            Assert.AreEqual(0, ctx.Warnings.Count, string.Join("; ", ctx.Warnings));

            ctx.TryDefineRef("$later", later.ObjectId);
            AgentBatchWarnings.Collect(ctx);

            Assert.IsTrue(ctx.Warnings.Any(w => w.Contains("#2 places its template at layer 0") && w.Contains("51")),
                string.Join("; ", ctx.Warnings));
            f.Dispose();
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Create_PastTheScopesLastFrame_IsRefused()
        {
            var f = new Fixture();

            Assert.IsFalse(f.Run("[{\"op\":\"create\",\"type\":\"shape\",\"ref\":\"$a\",\"start\":700}]"));

            StringAssert.Contains("past the template's last frame f600", f.Context.FailureReason);
            Assert.AreEqual(0, f.Scope.Objects.Count);
            f.Dispose();
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Create_AChildWithNoDuration_TakesItsOwnStartAndItsParentsEnd()
        {
            var f = new Fixture();
            Assert.IsTrue(f.Run("[" + Create("$p", ",\"duration\":100") + "," +
                                "{\"op\":\"create\",\"type\":\"rect\",\"ref\":\"$c\",\"start\":50,\"parent\":\"$p\"}]"));

            var child = f.Object("$c").Span;
            Assert.AreEqual(50, child.StartFrame);
            Assert.AreEqual(f.Object("$p").Span.EndFrame, child.EndFrame);
            Assert.IsTrue(child.IsAnchoredEnd, "the end follows the parent's");
            Assert.IsFalse(child.IsAnchoredStart, "the start is the one asked for");
            f.Dispose();
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void ASpanRunningPastTheEnd_IsWarnedAbout()
        {
            var f = new Fixture();
            Assert.IsTrue(f.Run("[{\"op\":\"create\",\"type\":\"rect\",\"ref\":\"$a\",\"start\":590,\"duration\":30}]"));

            AgentBatchWarnings.Collect(f.Context);

            Assert.IsTrue(f.Context.Warnings.Any(w => w.Contains("runs to f619") && w.Contains("f600")),
                string.Join("; ", f.Context.Warnings));
            f.Dispose();
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Effect_IsSetByCreateAndByName_AndAnUnknownOneIsRefused()
        {
            var f = new Fixture();
            var sparks = EffectId.NewGuid();
            f.Level.Resources.Effects.Add(sparks, new EffectData { EffectId = sparks, Name = "sparks" });

            Assert.IsTrue(f.Run("[{\"op\":\"create\",\"type\":\"effect\",\"ref\":\"$e\",\"start\":10," +
                                "\"effect\":\"SPARKS\"}]"));
            var effect = (EffectObject)f.Object("$e");
            Assert.AreEqual(sparks, effect.EffectId);

            var id = effect.ObjectId.value;
            Assert.IsTrue(f.Run("[{\"op\":\"effect\",\"id\":" + id + ",\"value\":\"none\"}]"));
            Assert.IsFalse(effect.EffectId.IsEnabled());

            Assert.IsFalse(f.Run("[{\"op\":\"effect\",\"id\":" + id + ",\"value\":\"smoke\"}]"));
            StringAssert.Contains("no effect named \"smoke\"", f.Context.FailureReason);
            f.Dispose();
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Rotation_TakesABareNumber()
        {
            var f = new Fixture();

            Assert.IsTrue(f.Run("[" + Create("$a") + ",{\"op\":\"key\",\"id\":\"$a\",\"track\":\"rotation\"," +
                                "\"frame\":10,\"value\":1.5}]"));

            Assert.AreEqual(1.5f, ((FloatValue)f.Object("$a").Rotations[0].Angle).Value);
            f.Dispose();
        }
    }
}
