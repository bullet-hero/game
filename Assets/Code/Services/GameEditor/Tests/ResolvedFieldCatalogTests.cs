using System.Collections.Generic;
using BH.SDK.Models.Enums;
using BH.Services.GameEditor.Models;
using BH.Services.GameEditor.Utils;
using BH.Shared.Utils;
using NUnit.Framework;

namespace BH.Services.GameEditor.Tests
{
    // The catalog is the one place that says which rows the Resolved foldout has, in what order and
    // under which label key. A row silently missing for a type is a field the author cannot see, and
    // a row order that drifts stops matching the Local timeline's own lanes.

    [TestFixture]
    public class ResolvedFieldCatalogTests
    {
        private static readonly List<ResolvedField> Buffer = new();

        private static bool Has(IReadOnlyList<ResolvedField> fields, string labelKey)
        {
            for (var i = 0; i < fields.Count; i++)
                if (fields[i].LabelKey == labelKey) return true;
            return false;
        }

        private static ResolvedField Find(IReadOnlyList<ResolvedField> fields, string labelKey)
        {
            for (var i = 0; i < fields.Count; i++)
                if (fields[i].LabelKey == labelKey) return fields[i];
            Assert.Fail($"row {labelKey} is absent");
            return default;
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void For_RectObject_StartsWithTheSevenTransformTracksInTrackOrder()
        {
            var fields = ResolvedFieldCatalog.For(ObjectType.RectObject);
            var expected = new[]
            {
                KeyTrack.Position, KeyTrack.Rotation, KeyTrack.Scale, KeyTrack.Size,
                KeyTrack.AnchorMin, KeyTrack.AnchorMax, KeyTrack.Pivot,
            };

            for (var i = 0; i < expected.Length; i++)
            {
                Assert.IsTrue(fields[i].Keyable, $"row {i} should carry a track");
                Assert.AreEqual(expected[i], fields[i].Track);
                Assert.AreEqual(ResolvedSpace.Local, fields[i].Space);
            }
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void For_RectObject_CarriesNoTypeSpecificRows()
        {
            var fields = ResolvedFieldCatalog.For(ObjectType.RectObject);

            Assert.IsFalse(Has(fields, ResolvedFieldCatalog.KeyColor));
            Assert.IsFalse(Has(fields, ResolvedFieldCatalog.KeyUV));
            Assert.IsFalse(Has(fields, ResolvedFieldCatalog.KeyFontSize));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void For_ShapeObject_AddsColorAndUV()
        {
            var fields = ResolvedFieldCatalog.For(ObjectType.ShapeObject);

            Assert.IsTrue(Has(fields, ResolvedFieldCatalog.KeyColor));
            Assert.IsTrue(Has(fields, ResolvedFieldCatalog.KeyUV));
            Assert.IsFalse(Has(fields, ResolvedFieldCatalog.KeyFontSize));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void For_TextObject_AddsColorFontSizeFillmentAppearing()
        {
            var fields = ResolvedFieldCatalog.For(ObjectType.TextObject);

            Assert.IsTrue(Has(fields, ResolvedFieldCatalog.KeyColor));
            Assert.IsTrue(Has(fields, ResolvedFieldCatalog.KeyFontSize));
            Assert.IsTrue(Has(fields, ResolvedFieldCatalog.KeyFillment));
            Assert.IsTrue(Has(fields, ResolvedFieldCatalog.KeyAppearing));
            Assert.IsFalse(Has(fields, ResolvedFieldCatalog.KeyUV));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void For_EffectAndPrefab_MatchTheRectRowSet()
        {
            var rect = ResolvedFieldCatalog.For(ObjectType.RectObject);

            Assert.AreEqual(rect.Count, ResolvedFieldCatalog.For(ObjectType.EffectObject).Count);
            Assert.AreEqual(rect.Count, ResolvedFieldCatalog.For(ObjectType.PrefabObject).Count);
        }

        // Every type carries the composed block, and none of it is keyframed by anything - so none
        // of those rows may offer a keyframe indicator.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void ComposedRows_CarryNoTrack()
        {
            var fields = ResolvedFieldCatalog.For(ObjectType.ShapeObject);
            var composed = new[]
            {
                ResolvedFieldCatalog.KeyGlobalLayer, ResolvedFieldCatalog.KeyActive,
                ResolvedFieldCatalog.KeyGlobalPosition, ResolvedFieldCatalog.KeyGlobalRotation,
                ResolvedFieldCatalog.KeyGlobalScale, ResolvedFieldCatalog.KeyGlobalSize,
            };

            foreach (var key in composed)
            {
                var field = Find(fields, key);
                Assert.IsFalse(field.Keyable, $"{key} must carry no keyframe indicator");
                Assert.AreNotEqual(ResolvedSpace.Local, field.Space, key);
            }
        }

        // The composed block is CONTIGUOUS and LAST, which is what lets the view mark its first row
        // with the group rule by looking one row back rather than by naming a key.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void ComposedRows_AreOneContiguousBlockAtTheEnd()
        {
            foreach (ObjectType type in System.Enum.GetValues(typeof(ObjectType)))
            {
                var fields = ResolvedFieldCatalog.For(type);
                var seenComposed = false;

                for (var i = 0; i < fields.Count; i++)
                {
                    var isComposed = fields[i].Space != ResolvedSpace.Local;
                    if (isComposed) seenComposed = true;
                    else Assert.IsFalse(seenComposed, $"{type}: a Local row follows the composed block");
                }

                Assert.IsTrue(seenComposed, type.ToString());
            }
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Intersect_MixedTypes_KeepsOnlyTheSharedRows()
        {
            ResolvedFieldCatalog.Intersect(new[] { ObjectType.ShapeObject, ObjectType.TextObject }, Buffer);

            Assert.IsTrue(Has(Buffer, ResolvedFieldCatalog.KeyPosition));
            Assert.IsTrue(Has(Buffer, ResolvedFieldCatalog.KeyColor), "both types carry a Color track");
            Assert.IsFalse(Has(Buffer, ResolvedFieldCatalog.KeyUV), "only a shape has UVs");
            Assert.IsFalse(Has(Buffer, ResolvedFieldCatalog.KeyFontSize), "only a text has a font size");
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Intersect_SingleType_EqualsFor()
        {
            ResolvedFieldCatalog.Intersect(new[] { ObjectType.TextObject }, Buffer);

            Assert.AreEqual(ResolvedFieldCatalog.For(ObjectType.TextObject).Count, Buffer.Count);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Intersect_NoTypes_IsEmpty()
        {
            ResolvedFieldCatalog.Intersect(new ObjectType[0], Buffer);

            Assert.AreEqual(0, Buffer.Count);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void EveryLabelKey_MatchesTheGrammar()
        {
            foreach (ObjectType type in System.Enum.GetValues(typeof(ObjectType)))
            {
                var fields = ResolvedFieldCatalog.For(type);
                for (var i = 0; i < fields.Count; i++)
                {
                    Assert.IsTrue(LocalizationKeyFormat.IsValid(fields[i].LabelKey, out var reason),
                        $"{fields[i].LabelKey}: {reason}");
                }
            }
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void EveryLabelKey_IsUniqueWithinItsType()
        {
            foreach (ObjectType type in System.Enum.GetValues(typeof(ObjectType)))
            {
                var fields = ResolvedFieldCatalog.For(type);
                var seen = new HashSet<string>();
                for (var i = 0; i < fields.Count; i++)
                    Assert.IsTrue(seen.Add(fields[i].LabelKey), $"{type}: duplicate row {fields[i].LabelKey}");
            }
        }
    }
}
