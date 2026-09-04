using BH.Core;
using BH.GameEditor.Operations.KeyframeValues;
using BH.GameEditor.Operations.Keyframes;
using BH.SDK.Models;
using BH.SDK.Models.Enums;
using BH.SDK.Models.Enums.Keyframes;
using BH.SDK.Models.Interfaces.Keyframes;
using BH.SDK.Models.Keyframes;
using BH.SDK.Models.Objects;
using BH.SDK.Models.Primitives;
using BH.SDK.Models.Values;
using NUnit.Framework;

namespace BH.GameEditor.Tests
{
    // THE FONT-SIZE TRACK IS POLYMORPHIC, so its two operations carry a kind as well as a value, and
    // both of the promises below are only promises about THAT.
    //
    // Adding a key copies the nearest one WHOLE, kind included: adding a key in the middle of an
    // auto-sized stretch has to stay auto-sized, or the text jumps out of the mode it was in at the
    // frame the author just clicked. Every other track only ever had a value to carry.
    //
    // Switching a key's kind is NOT an operation of its own - OpKeyTextFontSizeValue already
    // replaces a whole keyframe, so the auto-size toggle in the inspector rides on it. What has to
    // hold is that the replacement really is a different CLASS at the same frame, and that Undo puts
    // the previous class back rather than the previous numbers.
    //
    // Driven against a Prefab template as TargetScope on purpose - see OpLevelPasteObjectsTests'
    // header for why that skips the LevelState writes and lets the model half run without native
    // collections.
    public class FontSizeTrackOperationTests
    {
        private static TextObject CreateText(Prefab scope)
        {
            var text = new TextObject { ObjectId = new ObjectId(1), Span = new FrameSpan(0, 120) };
            scope.Objects.Add(text.ObjectId, text);
            return text;
        }

        private static OpKeyTextFontSize Add(Prefab scope, ObjectId objectId, int frame)
        {
            var operation = new OpKeyTextFontSize();
            operation.InitAdd(objectId, frame);
            operation.TargetScope = scope;
            operation.TargetCounter = scope;
            return operation;
        }

        private static OpKeyTextFontSizeValue Replace(Prefab scope, ObjectId objectId, int frame,
            IFontSizeKey newKeyframe)
        {
            var operation = new OpKeyTextFontSizeValue();
            operation.Init(objectId, frame, newKeyframe);
            operation.TargetScope = scope;
            operation.TargetCounter = scope;
            return operation;
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void AddingToAnEmptyTrack_MakesAPlainKey()
        {
            var level = new Level();
            var scope = new Prefab();
            var text = CreateText(scope);
            var levelState = default(LevelState);

            Add(scope, text.ObjectId, 0).Redo(level, null, ref levelState);

            Assert.AreEqual(1, text.FontSizes.Count);
            Assert.AreEqual(FontSizeKeyType.Value, text.FontSizes[0].GetModelType());
        }

        /// <summary> The whole reason BuildNewKeyframe copies rather than builds: a key added inside
        /// an auto-sized stretch must not drop the object out of auto sizing. </summary>
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void AddingBesideAnAutoKey_KeepsTheKind()
        {
            var level = new Level();
            var scope = new Prefab();
            var text = CreateText(scope);
            text.FontSizes.Add(new AutoFontSizeKey(new FloatValue(0.5f), new FloatValue(4f), 0));
            var levelState = default(LevelState);

            Add(scope, text.ObjectId, 30).Redo(level, null, ref levelState);

            Assert.AreEqual(2, text.FontSizes.Count);
            var added = (AutoFontSizeKey)text.FontSizes[1];
            Assert.AreEqual(FontSizeKeyType.Auto, added.GetModelType());
            Assert.AreEqual(30, added.Frame);
            Assert.AreEqual(0.5f, ((FloatValue)added.MinValue).Value, 1e-4f);
            Assert.AreEqual(4f, ((FloatValue)added.MaxValue).Value, 1e-4f);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void ReplacingAPlainKeyWithAnAutoOne_SwapsTheClassAtTheSameFrame()
        {
            var level = new Level();
            var scope = new Prefab();
            var text = CreateText(scope);
            text.FontSizes.Add(new FontSizeKey(new FloatValue(5f), 12));
            var levelState = default(LevelState);

            Replace(scope, text.ObjectId, 12,
                    new AutoFontSizeKey(new FloatValue(0f), new FloatValue(5f), 12, EaseType.InCubic))
                .Redo(level, null, ref levelState);

            Assert.AreEqual(1, text.FontSizes.Count);
            var auto = (AutoFontSizeKey)text.FontSizes[0];
            Assert.AreEqual(12, auto.Frame, "the swap moved the key");
            Assert.AreEqual(EaseType.InCubic, auto.Ease);
            Assert.AreEqual(5f, ((FloatValue)auto.MaxValue).Value, 1e-4f);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void UndoingTheSwap_PutsThePreviousKindBack()
        {
            var level = new Level();
            var scope = new Prefab();
            var text = CreateText(scope);
            text.FontSizes.Add(new FontSizeKey(new FloatValue(5f), 12, EaseType.OutQuad));
            var levelState = default(LevelState);

            var operation = Replace(scope, text.ObjectId, 12,
                new AutoFontSizeKey(new FloatValue(0f), new FloatValue(5f), 12, EaseType.InCubic));
            operation.Redo(level, null, ref levelState);
            operation.Undo(level, null, ref levelState);

            Assert.AreEqual(1, text.FontSizes.Count);
            var plain = (FontSizeKey)text.FontSizes[0];
            Assert.AreEqual(FontSizeKeyType.Value, plain.GetModelType());
            Assert.AreEqual(12, plain.Frame);
            Assert.AreEqual(EaseType.OutQuad, plain.Ease);
            Assert.AreEqual(5f, ((FloatValue)plain.Value).Value, 1e-4f);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void ReplacingAnAutoKeyWithAPlainOne_SwapsTheClassBack()
        {
            var level = new Level();
            var scope = new Prefab();
            var text = CreateText(scope);
            text.FontSizes.Add(new AutoFontSizeKey(new FloatValue(1f), new FloatValue(5f), 12));
            var levelState = default(LevelState);

            Replace(scope, text.ObjectId, 12, new FontSizeKey(new FloatValue(5f), 12, EaseType.InCubic))
                .Redo(level, null, ref levelState);

            var plain = (FontSizeKey)text.FontSizes[0];
            Assert.AreEqual(FontSizeKeyType.Value, plain.GetModelType());
            Assert.AreEqual(5f, ((FloatValue)plain.Value).Value, 1e-4f);
        }

        /// <summary> A track may legitimately mix the two kinds - it is what an author switching
        /// auto sizing on partway through a level produces. </summary>
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void RemovingOneKindLeavesTheOther()
        {
            var level = new Level();
            var scope = new Prefab();
            var text = CreateText(scope);
            text.FontSizes.Add(new FontSizeKey(new FloatValue(1f), 0));
            text.FontSizes.Add(new AutoFontSizeKey(new FloatValue(0f), new FloatValue(3f), 30));
            var levelState = default(LevelState);

            var operation = new OpKeyTextFontSize();
            operation.InitRemove(text.ObjectId, 0);
            operation.TargetScope = scope;
            operation.TargetCounter = scope;
            operation.Redo(level, null, ref levelState);

            Assert.AreEqual(1, text.FontSizes.Count);
            Assert.AreEqual(FontSizeKeyType.Auto, text.FontSizes[0].GetModelType());

            operation.Undo(level, null, ref levelState);

            Assert.AreEqual(2, text.FontSizes.Count);
            Assert.AreEqual(FontSizeKeyType.Value, text.FontSizes[0].GetModelType());
        }
    }
}
