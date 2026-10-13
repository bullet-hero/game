using System.Collections.Generic;
using System.Linq;
using BH.Core.Utils;
using BH.SDK.Agent;
using BH.SDK.Models.Data;
using BH.SDK.Models.Enums.Text;
using BH.SDK.Models.Keyframes;
using BH.SDK.Models.Objects;
using BH.SDK.Models.Primitives;
using BH.SDK.Models.Values;
using BH.SDK.Utils;
using BH.Services.GameEditor.Agent;
using BH.Services.GameEditor.Agent.Steps;
using BH.Services.Shared.Agent;
using NUnit.Framework;

namespace BH.Services.GameEditor.Tests
{
    // shapedef, create polygon, textstyle, the font size shorthand and the prefab_pack ref. The test bed has no
    // registries, so a NEW outline is refused here; a repeated one reuses the level shape and runs.
    public class AgentShapeTextVerbsTests
    {
        private const string Triangle = "[[0,0],[2,0],[1,1]]";

        private static ShapeId SeedTriangle(AgentTestBed f)
        {
            var outline = new List<Vector2Value> { new(0f, 0f), new(2f, 0f), new(1f, 1f) };
            var vertices = ShapePolygonUtils.FitToBox(outline, out _, out _, out _, out _);
            ShapePolygonUtils.TryTriangulate(vertices, out var indices);

            var shape = new CompositeShape(ShapeId.NewGuid(), "seed", vertices, indices);
            f.Level.Resources.CompositeShapes.Add(shape.ShapeId, shape);
            return shape.ShapeId;
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void CreatePolygon_ParsesIntoAShape_ItsSizeAndCentre_AndTheShapeItDraws()
        {
            var parsed = AgentBatchParser.ParseJson("{\"ops\":[{\"op\":\"create\",\"type\":\"shape\",\"ref\":\"$a\"," +
                                                    "\"start\":10,\"polygon\":" + Triangle +
                                                    ",\"collider\":\"same\"}]}",
                60, null);

            var def = parsed.Steps.OfType<ShapeDefStep>().Single();
            Assert.AreEqual("$a#shape", def.Ref);
            Assert.AreEqual(2, parsed.Steps.OfType<KeyStep>().Count(), "a size and a position key");
            var shape = parsed.Steps.OfType<ShapeStep>().Single();
            Assert.AreEqual("$a#shape", shape.Shape);
            Assert.AreEqual("same", shape.Collider);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void CreatePolygon_OfAnOutlineTheLevelHolds_ReusesItsShape_DrawnAndHit()
        {
            using var f = new AgentTestBed(true);
            var seeded = SeedTriangle(f);

            Assert.IsTrue(f.Run("[{\"op\":\"create\",\"type\":\"shape\",\"ref\":\"$a\",\"start\":10,\"polygon\":" +
                                Triangle + ",\"collider\":\"same\"}]"), f.Context.FailureReason);

            var obj = (ShapeObject)f.Scope.Objects[f.Context.Created["$a"]];
            Assert.AreEqual(seeded, obj.ShapeId);
            Assert.AreEqual(seeded, obj.ColliderId);
            Assert.AreEqual(seeded, f.Context.CreatedShapes["$a#shape"]);
            var size = (Vector2Value)obj.Sizes.Last().Scale;
            Assert.AreEqual(2f, size.X, 1e-5f);
            Assert.AreEqual(1f, size.Y, 1e-5f);
            var position = (Vector2Value)obj.Positions.Single().Pos;
            Assert.AreEqual(1f, position.X, 1e-5f);
            Assert.AreEqual(0.5f, position.Y, 1e-5f);
            Assert.AreEqual(1, f.Level.Resources.CompositeShapes.Count, "no second copy of the outline");
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void ShapeDef_RefusesAnOutlineThatCrossesItself_OrIsALine()
        {
            using var f = new AgentTestBed(true);

            Assert.IsFalse(f.Run("[{\"op\":\"shapedef\",\"ref\":\"$s\",\"points\":[[0,0],[2,2],[2,0],[0,2]]}]"));
            StringAssert.Contains("crosses itself", f.Context.FailureReason);
            StringAssert.Contains("edge 0-1 crosses edge 2-3", f.Context.FailureReason);

            Assert.IsFalse(f.Run("[{\"op\":\"shapedef\",\"ref\":\"$s\",\"points\":[[0,0],[1,0],[2,0]]}]"));
            StringAssert.Contains("a line", f.Context.FailureReason);

            var bad = Assert.Throws<AgentException>(() => AgentBatchParser.ParseJson(
                "{\"ops\":[{\"op\":\"shapedef\",\"ref\":\"$s\",\"points\":[[0,0],[1]]}]}", 60, null));
            StringAssert.Contains("[x, y]", bad.Message);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void ShapeByLevelName_AndByShapeDefRef_ResolveToTheLevelShape()
        {
            using var f = new AgentTestBed(true);
            var seeded = SeedTriangle(f);

            Assert.IsTrue(f.Run("[{\"op\":\"shapedef\",\"ref\":\"$s\",\"points\":" + Triangle + "}," +
                                "{\"op\":\"create\",\"type\":\"shape\",\"ref\":\"$a\",\"start\":10,\"shape\":\"$s\"}," +
                                "{\"op\":\"create\",\"type\":\"shape\",\"ref\":\"$b\",\"start\":10,\"shape\":\"SEED\"}]"),
                f.Context.FailureReason);

            Assert.AreEqual(seeded, ((ShapeObject)f.Scope.Objects[f.Context.Created["$a"]]).ShapeId);
            Assert.AreEqual(seeded, ((ShapeObject)f.Scope.Objects[f.Context.Created["$b"]]).ShapeId);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void TextStyle_ReadsEveryField_AndRefusesAFontTheLevelLacks()
        {
            var parsed = AgentBatchParser.ParseJson("{\"ops\":[{\"op\":\"textstyle\",\"id\":4,\"align\":\"left\"," +
                                                    "\"valign\":\"Top\",\"wrap\":false,\"mask\":\"#\",\"font\":2}]}",
                60, null);
            var style = parsed.Steps.OfType<TextStyleStep>().Single();
            Assert.AreEqual(TextObjectHorizontalAlignment.Left, style.Align);
            Assert.AreEqual(TextObjectVerticalAlignment.Top, style.VerticalAlign);
            Assert.AreEqual(false, style.Wrap);
            Assert.AreEqual("#", style.Mask);
            Assert.AreEqual("2", style.Font);

            using var f = new AgentTestBed(true);
            Assert.IsTrue(f.Run("[{\"op\":\"create\",\"type\":\"text\",\"ref\":\"$t\",\"start\":10}]"));
            var id = f.Context.Created["$t"].value;
            Assert.IsFalse(f.Run("[{\"op\":\"textstyle\",\"id\":" + id + ",\"font\":\"nope\"}]"));
            StringAssert.Contains("no font is named", f.Context.FailureReason);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void FontSize_ANumberIsAFixedSize_AndAMinMaxPairABand()
        {
            using var f = new AgentTestBed(true);
            Assert.IsTrue(f.Run("[{\"op\":\"create\",\"type\":\"text\",\"ref\":\"$t\",\"start\":10}," +
                                "{\"op\":\"key\",\"id\":\"$t\",\"track\":\"textFontSize\",\"frame\":10,\"value\":0.75}," +
                                "{\"op\":\"key\",\"id\":\"$t\",\"track\":\"textFontSize\",\"frame\":20,\"value\":" +
                                "{\"minValue\":{\"kind\":\"FloatValue\",\"value\":0.2},\"maxValue\":" +
                                "{\"kind\":\"FloatValue\",\"value\":1}}}]"), f.Context.FailureReason);

            var sizes = ((TextObject)f.Scope.Objects[f.Context.Created["$t"]]).FontSizes;
            var owner = f.Scope.Objects[f.Context.Created["$t"]];
            Assert.AreEqual(10, owner.Span.StartFrame, "a template's root object starts where it was told");
            Assert.AreEqual(2, sizes.Count, "the number replaced the default band at the start");
            var fixedKey = sizes.OfType<FontSizeKey>().Single();
            Assert.AreEqual(0.75f, ((FloatValue)fixedKey.Value).Value, 1e-5f);
            var band = sizes.OfType<AutoFontSizeKey>().Single();
            Assert.AreEqual(0.2f, ((FloatValue)band.MinValue).Value, 1e-5f);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void CreatePrefab_TakesThePackRefOfAnEarlierOp_ButNoUndeclaredRef()
        {
            var parsed = AgentBatchParser.ParseJson("{\"ops\":[{\"op\":\"prefab_pack\",\"ref\":\"$p\",\"ids\":[4]}," +
                                                    "{\"op\":\"create\",\"type\":\"prefab\",\"ref\":\"$c\",\"start\":5," +
                                                    "\"prefab\":\"$p\"}]}", 60, null);
            Assert.AreEqual("$p", parsed.Steps.OfType<CreateStep>().Single().TemplateRef);

            var exception = Assert.Throws<AgentException>(() => AgentBatchParser.ParseJson(
                "{\"ops\":[{\"op\":\"create\",\"type\":\"prefab\",\"ref\":\"$c\",\"start\":5,\"prefab\":\"$q\"}]}",
                60, null));
            StringAssert.Contains("prefab_pack", exception.Message);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Theme_ParsesSlotsByNumber_AndRefusesAnEditWithNothingToChange()
        {
            var parsed = AgentBatchParser.ParseJson("{\"ops\":[{\"op\":\"theme\",\"ref\":\"$th\",\"name\":\"dusk\"," +
                                                    "\"slots\":{\"2\":\"#101820FF\",\"16\":\"#FF0000\"}}]}", 60, null);
            var theme = parsed.Steps.OfType<ThemeStep>().Single();
            Assert.AreEqual("$th", theme.Ref);
            Assert.AreEqual(2, theme.Slots.Count);
            Assert.AreEqual(1f, theme.Slots[16].R, 1e-5f);

            var exception = Assert.Throws<AgentException>(() => AgentBatchParser.ParseJson(
                "{\"ops\":[{\"op\":\"theme\",\"id\":\"dusk\"}]}", 60, null));
            StringAssert.Contains("slots", exception.Message);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Lanes_TwoObjectsOnOneLayerWhileBothPlay_AreSetApart_ButNotOnesThatNeverMeet()
        {
            using var f = new AgentTestBed(true);
            Assert.IsTrue(f.Run("[" +
                                "{\"op\":\"create\",\"type\":\"rect\",\"ref\":\"$g\",\"start\":1,\"duration\":100,\"layer\":10}," +
                                "{\"op\":\"create\",\"type\":\"rect\",\"ref\":\"$k\",\"start\":1,\"parent\":\"$g\",\"layer\":10}," +
                                "{\"op\":\"create\",\"type\":\"rect\",\"ref\":\"$a\",\"start\":1,\"duration\":100,\"layer\":20}," +
                                "{\"op\":\"create\",\"type\":\"rect\",\"ref\":\"$b\",\"start\":50,\"duration\":100,\"layer\":20}," +
                                "{\"op\":\"create\",\"type\":\"rect\",\"ref\":\"$c\",\"start\":300,\"duration\":50,\"layer\":20}]"));

            int Lane(string reference) => LayerMath.GetGlobalLayer(f.Scope.Objects[f.Context.Created[reference]], f.Scope);
            Assert.AreEqual(10, Lane("$g"));
            Assert.AreEqual(11, Lane("$k"), "a child on its parent's layer is lifted above it");
            Assert.AreEqual(20, Lane("$a"));
            Assert.AreEqual(21, Lane("$b"), "the later of two overlapping objects moves up");
            Assert.AreEqual(20, Lane("$c"), "an object that never plays beside $a keeps its layer");
            Assert.IsTrue(f.Context.Warnings.Any(w => w.Contains("layer 20 -> 21")), string.Join("; ", f.Context.Warnings));

            f.Undo();
            Assert.AreEqual(0, f.Scope.Objects.Count, "the lift is part of the batch's one undo step");
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Layer_BelowTheParentsOwn_IsWarnedAsALocalLayer()
        {
            using var f = new AgentTestBed(true);
            Assert.IsTrue(f.Run("[" +
                                "{\"op\":\"create\",\"type\":\"rect\",\"ref\":\"$g\",\"start\":1,\"duration\":100,\"layer\":10}," +
                                "{\"op\":\"create\",\"type\":\"rect\",\"ref\":\"$k\",\"start\":1,\"parent\":\"$g\",\"layer\":3}]"));

            Assert.IsTrue(f.Context.Warnings.Any(w => w.Contains("below its parent's 10") && w.Contains("13")),
                string.Join("; ", f.Context.Warnings));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Delete_LeavingAShapeUnused_IsWarnedOnceTheBatchEnds_UnlessTheShapeIsGoneByThen()
        {
            using var f = new AgentTestBed(true);
            var seeded = SeedTriangle(f);
            Assert.IsTrue(f.Run("[{\"op\":\"create\",\"type\":\"shape\",\"ref\":\"$a\",\"start\":10,\"polygon\":" +
                                Triangle + "}]"));
            var id = f.Context.Created["$a"].value;

            Assert.IsTrue(f.Run($"[{{\"op\":\"delete\",\"ids\":[{id}]}}]"));
            Assert.IsFalse(f.Context.Warnings.Any(w => w.Contains("used by no object")), "not judged mid-batch");
            AgentBatchWarnings.Collect(f.Context, null, f.Level);
            Assert.IsTrue(f.Context.Warnings.Any(w => w.Contains("1 level shape(s) are now used by no object")),
                string.Join("; ", f.Context.Warnings));

            // What a later shapedelete of the same batch does: the shape is gone when the batch is judged.
            f.Undo();
            Assert.IsTrue(f.Run($"[{{\"op\":\"delete\",\"ids\":[{id}]}}]"));
            f.Level.Resources.CompositeShapes.Remove(seeded);
            AgentBatchWarnings.Collect(f.Context, null, f.Level);
            Assert.IsFalse(f.Context.Warnings.Any(w => w.Contains("used by no object")), string.Join("; ", f.Context.Warnings));
        }
    }
}
