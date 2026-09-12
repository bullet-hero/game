using BH.Core;
using BH.Core.Services;
using BH.GameEditor.Base;
using BH.GameEditor.Operations;
using BH.GameEditor.Operations.Keyframes;
using BH.GameEditor.Services;
using BH.SDK.Models;
using BH.SDK.Models.Keyframes;
using BH.SDK.Models.Objects;
using BH.SDK.Models.Primitives;
using BH.SDK.Models.SettingGroups;
using BH.SDK.Models.Values;
using BH.SDK.Rules;
using NUnit.Framework;
using Unity.Mathematics;
using UnityEngine;

namespace BH.GameEditor.Tests
{
    // WHAT A CREATION WRITES ONTO THE OBJECT IT MAKES, which is the whole of the per-type half of
    // this rule: the fallback for an empty Sizes track is zero (BH.Shared.defaults.size), so a type
    // that wants an extent has to be given one at creation and a group node has to be left without
    // one. Both halves fail silently in opposite directions - a shape created without the seed simply
    // never appears, and a rect given one stops being the extentless node the hierarchy treats it as.
    //
    // Text carries a second seed of its own, its font size, for a reason that is not the same one -
    // see the section at the bottom.
    //
    // Driven against a Prefab as TargetScope for OpLevelCreatePrefabObjectTests' reason: every
    // creation skips its LevelState writes when the pinned scope is not level.Game, so the model
    // half runs with no LevelState and no native collections behind it.
    public class CreationSeedTests
    {
        // BuildNewKeyframe is protected, and a derived class in this assembly is the way the rest of
        // these fixtures reach one (see KeyframeOperationTests). It must stay constructible with no
        // arguments - OperationPool's static constructor instantiates every LevelEditorOperation in
        // the AppDomain, this one included.
        private sealed class SizeKeyProbe : OpKeySize
        {
            public ScaKey Build(RectObject obj, int frame) => BuildNewKeyframe(obj, frame);
        }

        // The user settings are handed back rather than made and forgotten: the two sizes are their
        // fields now, and a test asserting a literal 1x1 here would pass while the defaults say
        // something else entirely.
        private static OperationPool MakePool(out GameEditorSettings settings)
        {
            settings = new GameEditorSettings();
            var builder = new LevelStateBuilder(null, null, null, null);
            var materializer = new PrefabMaterializer(builder, null);
            return new OperationPool(ScriptableObject.CreateInstance<LevelEditorSettings>(),
                builder, materializer, settings);
        }

        private static float2 ShapeSize(GameEditorSettings settings)
            => new(settings.Creation.ShapeSizeX, settings.Creation.ShapeSizeY);

        private static float2 TextSize(GameEditorSettings settings)
            => new(settings.Creation.TextSizeX, settings.Creation.TextSizeY);

        private static RectObject Create<TOperation>(OperationPool pool)
            where TOperation : LevelEditorOperation, ICreateObjectOperation
        {
            var level = new Level();
            var scope = new Prefab { ObjectIdCounter = 100 };
            var levelState = default(LevelState);

            var operation = pool.Get<TOperation>();
            operation.TargetScope = scope;
            operation.TargetCounter = scope;
            operation.Init(FrameRules.MinFrame, ObjectId.Null, float2.zero);
            operation.Redo(level, null, ref levelState);

            return scope.Objects[operation.CreatedObjectId];
        }

        private static void AssertSeeded(RectObject obj, float2 expected)
        {
            Assert.AreEqual(1, obj.Sizes.Count, "one size keyframe, written by the creation itself");

            var key = obj.Sizes[0];
            Assert.AreEqual(FrameRules.MinFrame, key.Frame, "on the object's own first LOCAL frame");

            var size = (Vector2Value)key.Scale;
            Assert.AreEqual(expected.x, size.X, 1e-4f);
            Assert.AreEqual(expected.y, size.Y, 1e-4f);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Create_AShape_SeedsWhatTheSettingsSay()
        {
            using var pool = MakePool(out var settings);
            AssertSeeded(Create<OpLevelCreateShapeObject>(pool), ShapeSize(settings));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Create_AText_SeedsItsOwnBlockRatherThanTheShapesSquare()
        {
            using var pool = MakePool(out var settings);
            AssertSeeded(Create<OpLevelCreateTextObject>(pool), TextSize(settings));

            Assert.AreNotEqual(ShapeSize(settings), TextSize(settings),
                "a block that holds one character is the shape this exists to avoid");
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Create_AGroupNode_SeedsNothing()
        {
            using var pool = MakePool(out _);

            Assert.IsEmpty(Create<OpLevelCreateRectObject>(pool).Sizes, "a bare rect draws nothing");
            Assert.IsEmpty(Create<OpLevelCreateEffectObject>(pool).Sizes, "particles are not a rect");
            Assert.IsEmpty(Create<OpLevelCreatePrefabObject>(pool).Sizes, "a placement has no extent");
        }

        // "Add a size keyframe" on a track that has none is the second gesture that must not read the
        // fallback: after this change that would insert a keyframe sizing the object to nothing.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void AddKey_OnAnEmptyTrack_SeedsTheCreationSizeRatherThanTheFallback()
        {
            using var pool = MakePool(out var settings);

            // Rented rather than newed: Settings reaches an operation through the pool's Construct,
            // the same way StateBuilder does.
            var probe = pool.Get<SizeKeyProbe>();
            var shape = new ShapeObject { ObjectId = new ObjectId(1), Span = new FrameSpan(FrameRules.MinFrame, 60) };
            var text = new TextObject { ObjectId = new ObjectId(2), Span = new FrameSpan(FrameRules.MinFrame, 60) };

            var shapeSize = (Vector2Value)probe.Build(shape, FrameRules.MinFrame).Scale;
            Assert.AreEqual(ShapeSize(settings).x, shapeSize.X, 1e-4f);
            Assert.AreEqual(ShapeSize(settings).y, shapeSize.Y, 1e-4f);
            Assert.AreNotEqual(0f, shapeSize.X, "the empty-track fallback is zero and is not what a new key means");

            // A text asks the same question and gets its own answer - which is the whole reason the
            // seed is a per-type lookup rather than one number.
            var textSize = (Vector2Value)probe.Build(text, FrameRules.MinFrame).Scale;
            Assert.AreEqual(TextSize(settings).x, textSize.X, 1e-4f);
            Assert.AreEqual(TextSize(settings).y, textSize.Y, 1e-4f);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void AddKey_OnAPopulatedTrack_StillTakesItsNearestNeighbour()
        {
            using var pool = MakePool(out _);
            var probe = pool.Get<SizeKeyProbe>();
            var obj = new RectObject { ObjectId = new ObjectId(1), Span = new FrameSpan(FrameRules.MinFrame, 60) };
            obj.Sizes.Add(new ScaKey(new Vector2Value(7f, 9f), FrameRules.MinFrame));

            var size = (Vector2Value)probe.Build(obj, FrameRules.MinFrame + 10).Scale;

            Assert.AreEqual(7f, size.X, 1e-4f);
            Assert.AreEqual(9f, size.Y, 1e-4f);
        }

        // A TEXT ALSO GETS A FONT SIZE, and the rect it lays out in does not answer for it: an empty
        // FontSizes track falls back to TextRules.FontSize_Fallback whatever the block measures. The
        // key is an AUTO one, which is what makes a new text fit the rect it was drawn into and stay
        // fitting when that rect is resized - a plain key would need re-authoring every time.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Create_AText_SeedsAnAutoFontSizeOverTheWholeBand()
        {
            using var pool = MakePool(out _);
            var text = (TextObject)Create<OpLevelCreateTextObject>(pool);

            Assert.AreEqual(1, text.FontSizes.Count, "one font size key, written by the creation itself");

            var key = text.FontSizes[0];
            Assert.AreEqual(FrameRules.MinFrame, key.Frame, "on the object's own first LOCAL frame");

            var auto = key as AutoFontSizeKey;
            Assert.IsNotNull(auto, "a plain key would stop fitting the moment the rect is resized");

            Assert.AreEqual(TextRules.AutoFontSize_Min_Default, ((FloatValue)auto.MinValue).Value, 1e-4f);
            Assert.AreEqual(TextRules.AutoFontSize_Max_Default, ((FloatValue)auto.MaxValue).Value, 1e-4f);
            Assert.AreEqual(0f, ((FloatValue)auto.MinValue).Value, 1e-4f, "no floor - shrink rather than overflow");
            Assert.AreEqual(TextRules.FontSize_Fallback, ((FloatValue)auto.MaxValue).Value, 1e-4f,
                "a text that already fits must look exactly as a plain key would draw it");
        }

        // Nothing but a text has a font size track at all, so this only says the seed did not leak
        // into the shared RectObject path.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Create_AShape_HasNoFontSizeToSeed()
        {
            using var pool = MakePool(out _);
            Assert.IsNotInstanceOf<TextObject>(Create<OpLevelCreateShapeObject>(pool));
        }

        // The seed rides the same cache the object itself does, so an undone-then-redone creation
        // re-adds the SAME instance rather than seeding a second keyframe onto it.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Create_UndoneAndRedone_DoesNotSeedTwice()
        {
            using var pool = MakePool(out var settings);
            var level = new Level();
            var scope = new Prefab { ObjectIdCounter = 100 };
            var levelState = default(LevelState);

            var operation = pool.Get<OpLevelCreateShapeObject>();
            operation.TargetScope = scope;
            operation.TargetCounter = scope;
            operation.Init(FrameRules.MinFrame, ObjectId.Null, float2.zero);

            operation.Redo(level, null, ref levelState);
            operation.Undo(level, null, ref levelState);
            operation.Redo(level, null, ref levelState);

            AssertSeeded(scope.Objects[operation.CreatedObjectId], ShapeSize(settings));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Create_ATextUndoneAndRedone_DoesNotSeedItsFontSizeTwice()
        {
            using var pool = MakePool(out _);
            var level = new Level();
            var scope = new Prefab { ObjectIdCounter = 100 };
            var levelState = default(LevelState);

            var operation = pool.Get<OpLevelCreateTextObject>();
            operation.TargetScope = scope;
            operation.TargetCounter = scope;
            operation.Init(FrameRules.MinFrame, ObjectId.Null, float2.zero);

            operation.Redo(level, null, ref levelState);
            operation.Undo(level, null, ref levelState);
            operation.Redo(level, null, ref levelState);

            var text = (TextObject)scope.Objects[operation.CreatedObjectId];
            Assert.AreEqual(1, text.FontSizes.Count);
        }
    }
}
