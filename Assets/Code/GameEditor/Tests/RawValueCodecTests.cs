using BH.GameEditor.Raw;
using BH.SDK.Models;
using BH.SDK.Models.Enums;
using BH.SDK.Models.Enums.Values;
using BH.SDK.Models.Interfaces.Values;
using BH.SDK.Models.Keyframes;
using BH.SDK.Models.Objects;
using BH.SDK.Models.Primitives;
using BH.SDK.Models.Values;
using BH.SDK.Serialization;
using Newtonsoft.Json;
using NUnit.Framework;

namespace BH.GameEditor.Tests
{
    // The codec's claim is that EVERY value in the format is reachable as text - four shapes through a
    // real control, everything else through the SDK's own serializer. Round trips are what makes that a
    // claim rather than a hope, so they are driven against real model types (an id wrapper, a span, a
    // polymorphic IFloat, a keyframe class) rather than against local stand-ins.

    [TestFixture]
    public class RawValueCodecTests
    {
        private static JsonSerializer Serializer() => new SerializationService().Serializer;

        #region Editor resolution

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ResolveEditor_MapsTheFourControlShapes()
        {
            Assert.AreEqual(RawEditorKind.Bool, RawValueCodec.ResolveEditor(typeof(bool)));
            Assert.AreEqual(RawEditorKind.Text, RawValueCodec.ResolveEditor(typeof(string)));
            Assert.AreEqual(RawEditorKind.Enum, RawValueCodec.ResolveEditor(typeof(ObjectType)));
            Assert.AreEqual(RawEditorKind.Integer, RawValueCodec.ResolveEditor(typeof(int)));
            Assert.AreEqual(RawEditorKind.Integer, RawValueCodec.ResolveEditor(typeof(byte)));
            Assert.AreEqual(RawEditorKind.Integer, RawValueCodec.ResolveEditor(typeof(long)));
            Assert.AreEqual(RawEditorKind.Float, RawValueCodec.ResolveEditor(typeof(float)));
            Assert.AreEqual(RawEditorKind.Float, RawValueCodec.ResolveEditor(typeof(double)));
        }

        // A [Flags] enum has no single name to show, so it falls back to the raw number - the same call
        // the SDK's own validation makes by splitting RuleEnumValid from RuleEnumFlagsValid.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ResolveEditor_FlagsEnumFallsBackToJson()
        {
            Assert.AreEqual(RawEditorKind.Json, RawValueCodec.ResolveEditor(typeof(FrameAnchor)));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ResolveEditor_EverythingElseIsJson()
        {
            Assert.AreEqual(RawEditorKind.Json, RawValueCodec.ResolveEditor(typeof(ObjectId)));
            Assert.AreEqual(RawEditorKind.Json, RawValueCodec.ResolveEditor(typeof(FrameSpan)));
            Assert.AreEqual(RawEditorKind.Json, RawValueCodec.ResolveEditor(typeof(IFloat)));
            Assert.AreEqual(RawEditorKind.Json, RawValueCodec.ResolveEditor(typeof(PosKey)));
            Assert.AreEqual(RawEditorKind.Json, RawValueCodec.ResolveEditor(null));
        }

        #endregion

        #region Round trips

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void RoundTrip_Primitives()
        {
            AssertRoundTrip(true, typeof(bool));
            AssertRoundTrip(false, typeof(bool));
            AssertRoundTrip("some name", typeof(string));
            AssertRoundTrip(42, typeof(int));
            AssertRoundTrip((byte)7, typeof(byte));
            AssertRoundTrip(-1234567890123L, typeof(long));
            AssertRoundTrip(1.5f, typeof(float));
            AssertRoundTrip(ObjectType.ShapeObject, typeof(ObjectType));
        }

        // An id wrapper serializes as a BARE scalar (PrimitiveIntConverter), so the text an author sees
        // and edits is the number itself rather than an object with one field.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void RoundTrip_IdWrapperIsABareNumber()
        {
            var serializer = Serializer();
            var text = RawValueCodec.ToText(new ObjectId(12), typeof(ObjectId), serializer);

            Assert.AreEqual("12", text);
            Assert.IsTrue(RawValueCodec.TryParse(text, typeof(ObjectId), serializer, out var parsed, out var error),
                error);
            Assert.AreEqual(new ObjectId(12), parsed);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void RoundTrip_Structs()
        {
            AssertRoundTrip(new ObjectId(-3), typeof(ObjectId));
            AssertRoundTrip(new FrameSpan(10, 5), typeof(FrameSpan));
            AssertRoundTrip(new ShapeId(System.Guid.NewGuid()), typeof(ShapeId));
        }

        // The whole reason a polymorphic variant needs no picker of its own: the converters write
        // [typeEnum, payload], so swapping the variant is editing the number at the head of the array.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void RoundTrip_PolymorphicValueKeepsItsVariant()
        {
            var serializer = Serializer();
            IFloat original = new FloatValue(2.5f);

            var text = RawValueCodec.ToText(original, typeof(IFloat), serializer);
            Assert.IsTrue(RawValueCodec.TryParse(text, typeof(IFloat), serializer, out var parsed, out var error),
                error);

            var value = parsed as FloatValue;
            Assert.IsNotNull(value, "the declared type is the interface, the concrete type came from the wire form");
            Assert.AreEqual(FloatType.Value, value.GetModelType());
            Assert.AreEqual(2.5f, value.Value);
        }

        // The uniform variants needed no change in this codec, and this is what pins that: a variant
        // is the number at the head of [tag, payload], so a new one round-trips for free. A switch
        // added here later would be the regression.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void RoundTrip_UniformVariantKeepsItsOwnTag()
        {
            var serializer = Serializer();
            var text = RawValueCodec.ToText(
                new Vector2RectUniform(0f, 0f, 1f, 1f), typeof(IVector2), serializer);

            Assert.IsTrue(text.StartsWith("[" + (int)VectorType.RandomRectUniform),
                "the uniform variant did not write its own tag: " + text);
            Assert.IsTrue(RawValueCodec.TryParse(text, typeof(IVector2), serializer, out var parsed, out var error),
                error);
            Assert.IsInstanceOf<Vector2RectUniform>(parsed);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void EditingTheVariantHeaderSwapsTheConcreteType()
        {
            var serializer = Serializer();
            var text = RawValueCodec.ToText(new FloatMinMax(0f, 1f), typeof(IFloat), serializer);
            var swapped = text.Replace("[" + (int)FloatType.RandomMinMax, "[" + (int)FloatType.Value);

            Assert.AreNotEqual(text, swapped, "the wire form starts with the variant's own enum value");
            Assert.IsTrue(RawValueCodec.TryParse(swapped, typeof(IFloat), serializer, out var parsed, out var error),
                error);
            Assert.IsInstanceOf<FloatValue>(parsed);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void RoundTrip_KeyframeClass()
        {
            var serializer = Serializer();
            var original = new PosKey { Frame = 9 };

            var text = RawValueCodec.ToText(original, typeof(PosKey), serializer);
            Assert.IsTrue(RawValueCodec.TryParse(text, typeof(PosKey), serializer, out var parsed, out var error),
                error);
            Assert.AreEqual(9, ((PosKey)parsed).Frame);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Null_ShowsAndParsesAsNull()
        {
            var serializer = Serializer();

            Assert.AreEqual("null", RawValueCodec.ToText(null, typeof(PosKey), serializer));
            Assert.IsTrue(RawValueCodec.TryParse("null", typeof(PosKey), serializer, out var parsed, out var error),
                error);
            Assert.IsNull(parsed);
        }

        // A string is handed over verbatim in both directions: quoting it would make every name in the
        // level read as a JSON literal and force the author to escape their own text.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Text_IsNotQuoted()
        {
            var serializer = Serializer();

            Assert.AreEqual("a \"quoted\" name", RawValueCodec.ToText("a \"quoted\" name", typeof(string), serializer));
            Assert.IsTrue(
                RawValueCodec.TryParse("a \"quoted\" name", typeof(string), serializer, out var parsed, out _));
            Assert.AreEqual("a \"quoted\" name", parsed);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Enum_ParsesByNameCaseInsensitively()
        {
            var serializer = Serializer();

            Assert.IsTrue(
                RawValueCodec.TryParse("shapeobject", typeof(ObjectType), serializer, out var parsed, out var error),
                error);
            Assert.AreEqual(ObjectType.ShapeObject, parsed);
        }

        #endregion

        #region Refusals

        // The only refusal in the whole of Raw, and it is not a judgement about the value: there is
        // physically nothing to write.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void TryParse_ReportsGarbageInsteadOfThrowing()
        {
            var serializer = Serializer();

            Assert.IsFalse(RawValueCodec.TryParse("not a number", typeof(int), serializer, out var parsed,
                out var error));
            Assert.IsNull(parsed);
            Assert.IsNotNull(error);

            Assert.IsFalse(
                RawValueCodec.TryParse(string.Empty, typeof(FrameSpan), serializer, out _, out var spanError));
            Assert.IsNotNull(spanError);

            Assert.IsFalse(RawValueCodec.TryParse("Nope", typeof(ObjectType), serializer, out _, out var enumError));
            Assert.IsNotNull(enumError);

            Assert.IsFalse(RawValueCodec.TryParse("maybe", typeof(bool), serializer, out _, out var boolError));
            Assert.IsNotNull(boolError);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void TryParse_WithoutADeclaredTypeRefuses()
        {
            Assert.IsFalse(RawValueCodec.TryParse("1", null, Serializer(), out _, out var error));
            Assert.IsNotNull(error);
        }

        // Raw exists to look at broken data, so a value outside its property's own rule is a value the
        // codec still has to render - clamping it here would hide exactly what the author came to see.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void OutOfRangeValues_PassThroughUntouched()
        {
            var serializer = Serializer();

            Assert.IsTrue(RawValueCodec.TryParse("999999999", typeof(int), serializer, out var layer, out var error),
                error);
            Assert.AreEqual(999999999, layer);

            Assert.IsTrue(RawValueCodec.TryParse("-4096", typeof(int), serializer, out var negative, out _));
            Assert.AreEqual(-4096, negative);
        }

        #endregion

        #region Summaries

        // Collections report their COUNT rather than their contents: serializing a dictionary of a
        // hundred thousand objects to summarize one row is the one way a read-only tree could freeze.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Summarize_CountsCollectionsAndNamesObjects()
        {
            var serializer = Serializer();
            var builder = new RawTreeBuilder();

            var target = new RectObject();
            target.Positions.Add(new PosKey());
            target.Positions.Add(new PosKey());

            var root = builder.BuildRoot("obj", "obj", target);
            builder.ExpandChunk(root, RawRules.ChildrenChunk);

            Assert.AreEqual("[2]", RawValueCodec.Summarize(Find(root, "Positions"), serializer, 160));
            Assert.AreEqual("0", RawValueCodec.Summarize(Find(root, "Layer"), serializer, 160));

            var level = new Level();
            var levelRoot = builder.BuildRoot(RawRules.LevelRootName, RawRules.LevelRootPath, level);
            builder.ExpandChunk(levelRoot, RawRules.ChildrenChunk);
            var game = Find(levelRoot, "Game");
            builder.ExpandChunk(game, RawRules.ChildrenChunk);

            Assert.AreEqual("GameLevel", RawValueCodec.Summarize(game, serializer, 160));
            Assert.AreEqual("{0}", RawValueCodec.Summarize(Find(game, "Objects"), serializer, 160));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Summarize_TruncatesALongLeaf()
        {
            var serializer = Serializer();
            var builder = new RawTreeBuilder();
            var target = new RectObject { Name = new string('x', 400) };

            var root = builder.BuildRoot("obj", "obj", target);
            builder.ExpandChunk(root, RawRules.ChildrenChunk);

            var summary = RawValueCodec.Summarize(Find(root, "Name"), serializer, 32);
            Assert.AreEqual(33, summary.Length, "32 characters plus the ellipsis");
        }

        // The one place in Raw that cuts a string by length, and the cut lands one code unit inside
        // the astral character at index 31 - so the naive Substring here used to hand the row half a
        // surrogate, which a label draws as a replacement box. Nothing is written from this path, so
        // it is the kind of damage that would never have been reported.

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Summarize_NeverCutsThroughACharacter()
        {
            var serializer = Serializer();
            var builder = new RawTreeBuilder();
            var target = new RectObject { Name = new string('x', 31) + "\U0001F600" + new string('x', 31) };

            var root = builder.BuildRoot("obj", "obj", target);
            builder.ExpandChunk(root, RawRules.ChildrenChunk);

            var summary = RawValueCodec.Summarize(Find(root, "Name"), serializer, 32);

            Assert.AreEqual(32, summary.Length, "31 characters, the pair refused, plus the ellipsis");
            Assert.IsFalse(char.IsSurrogate(summary[summary.Length - 2]), "half a character reached the row");
        }

        #endregion

        private static void AssertRoundTrip(object value, System.Type declaredType)
        {
            var serializer = Serializer();
            var text = RawValueCodec.ToText(value, declaredType, serializer);

            Assert.IsTrue(RawValueCodec.TryParse(text, declaredType, serializer, out var parsed, out var error),
                $"{declaredType.Name} from \"{text}\": {error}");
            Assert.AreEqual(value, parsed, $"{declaredType.Name} did not survive \"{text}\"");
        }

        private static RawNode Find(RawNode parent, string name)
        {
            foreach (var child in parent.Children)
            {
                if (child.Name == name) return child;
            }

            Assert.Fail($"no member named {name}");
            return null;
        }
    }
}
