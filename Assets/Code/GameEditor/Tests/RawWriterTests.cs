using BH.GameEditor.Raw;
using BH.SDK.Models;
using BH.SDK.Models.Enums;
using BH.SDK.Models.Interfaces.Values;
using BH.SDK.Models.Keyframes;
using BH.SDK.Models.Objects;
using BH.SDK.Models.Primitives;
using BH.SDK.Models.Values;
using BH.SDK.Rules;
using BH.SDK.Serialization;
using Newtonsoft.Json;
using NUnit.Framework;

namespace BH.GameEditor.Tests
{
    // The single place a Raw edit lands. Two of these are contracts rather than behaviour checks: a
    // value outside its property's own [RuleInRange] must be written UNCHANGED, and a failed parse must
    // leave the model exactly as it was. The first is the whole point of the feature - Raw is how
    // deliberately broken data gets into a level so the editor and the runtime can be tested against it
    // - so if someone later "hardens" this with a clamp, that test is what says no.

    [TestFixture]
    public class RawWriterTests
    {
        private static JsonSerializer Serializer() => new SerializationService().Serializer;

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Write_LandsOnTheModel()
        {
            var target = new RectObject();
            var node = Member(target, "Layer");

            Assert.IsTrue(RawWriter.TryWrite(node, "42", Serializer(), out var error), error);
            Assert.AreEqual(42, target.Layer);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Write_HandlesEveryControlShape()
        {
            var serializer = Serializer();
            var target = new ShapeObject();

            Assert.IsTrue(RawWriter.TryWrite(Member(target, "Active"), "false", serializer, out var boolError), boolError);
            Assert.IsFalse(target.Active);

            Assert.IsTrue(RawWriter.TryWrite(Member(target, "Name"), "hit box", serializer, out var textError), textError);
            Assert.AreEqual("hit box", target.Name);

            Assert.IsTrue(RawWriter.TryWrite(Member(target, "ShaderType"), "Opaque", serializer, out var enumError), enumError);
            Assert.AreEqual(ShaderType.Opaque, target.ShaderType);

            Assert.IsTrue(RawWriter.TryWrite(Member(target, "ObjectId"), "17", serializer, out var idError), idError);
            Assert.AreEqual(new ObjectId(17), target.ObjectId);
        }

        // The one edit no other surface in the editor offers: swapping which VARIANT a polymorphic slot
        // holds, done by editing the enum at the head of the wire form's two-element array.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Write_SwapsAPolymorphicVariant()
        {
            var serializer = Serializer();
            var target = new AngleKey();
            var node = Member(target, "Angle");

            Assert.IsInstanceOf<FloatValue>(target.Angle, "the fixture starts on the plain variant");

            var randomText = RawValueCodec.ToText(new FloatMinMax(0f, 3f), typeof(IFloat), serializer);
            Assert.IsTrue(RawWriter.TryWrite(node, randomText, serializer, out var error), error);
            Assert.IsInstanceOf<FloatMinMax>(target.Angle);
        }

        // Raw judges nothing. ValueRules.MaxLayer is 1000 and RectObject.Layer carries [RuleInRange] for
        // it; writing past that has to go straight through, or the surface built to produce invalid
        // levels quietly stops being able to.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Write_IgnoresThePropertysOwnRuleRange()
        {
            var target = new RectObject();
            var node = Member(target, "Layer");
            var beyond = ValueRules.MaxLayer + 999999;

            Assert.IsTrue(RawWriter.TryWrite(node, beyond.ToString(), Serializer(), out var error), error);
            Assert.AreEqual(beyond, target.Layer, "a clamp here would hide exactly what Raw exists to reach");
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Write_AcceptsAnIdThatPointsAtNothing()
        {
            var target = new RectObject { ParentObjectId = new ObjectId(1) };
            var node = Member(target, "ParentObjectId");

            Assert.IsTrue(RawWriter.TryWrite(node, "9999", Serializer(), out var error), error);
            Assert.AreEqual(new ObjectId(9999), target.ParentObjectId, "a dangling parent is data, not a refusal");
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Write_LeavesTheModelAloneOnAParseFailure()
        {
            var target = new RectObject { Layer = 5 };
            var node = Member(target, "Layer");

            Assert.IsFalse(RawWriter.TryWrite(node, "not a number", Serializer(), out var error));
            Assert.IsNotNull(error);
            Assert.AreEqual(5, target.Layer);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Write_RefusesACollection()
        {
            var target = new RectObject();
            var node = Member(target, "Positions");

            Assert.IsFalse(RawWriter.TryWrite(node, "[]", Serializer(), out var error));
            Assert.IsNotNull(error, "a collection is edited with + and -, not as text");
            Assert.AreEqual(0, target.Positions.Count);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Write_RefusesARoot()
        {
            var builder = new RawTreeBuilder();
            var root = builder.BuildRoot(RawRules.LevelRootName, RawRules.LevelRootPath, new Level());

            Assert.IsFalse(RawWriter.TryWrite(root, "{}", Serializer(), out var error));
            Assert.IsNotNull(error, "an aggregate itself sits in no slot that could hold a replacement");
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Write_RefusesNothingness()
        {
            Assert.IsFalse(RawWriter.TryWrite(null, "1", Serializer(), out var error));
            Assert.IsNotNull(error);
        }

        private static RawNode Member(object owner, string name)
        {
            var builder = new RawTreeBuilder();
            var root = builder.BuildRoot("root", "root", owner);
            builder.ExpandChunk(root, RawRules.ChildrenChunk);

            foreach (var child in root.Children)
            {
                if (child.Name == name) return child;
            }
            Assert.Fail($"no member named {name}");
            return null;
        }
    }
}

