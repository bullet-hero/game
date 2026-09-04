using System.Text;
using BH.GameEditor.Composites.Fields;
using BH.Services.GameEditor.Models;
using BH.Services.GameEditor.Utils;
using NUnit.Framework;
using Unity.Mathematics;
using UnityEngine;

namespace BH.Services.GameEditor.Tests
{
    [TestFixture]
    public class ResolvedValueFormatTests
    {
        private const float Radians = 1f;

        private static string Format(ResolvedValueKind kind, in float4x4 value,
            ValueMixedMask mixed = ValueMixedMask.None, float angleFactor = 1f, string angleSuffix = "rad")
        {
            var sb = new StringBuilder();
            ResolvedValueFormat.Append(sb, kind, value, mixed, angleFactor, angleSuffix);
            return sb.ToString();
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Float2_WritesBothComponents()
            => Assert.AreEqual("1.5, -2.25",
                Format(ResolvedValueKind.Float2, ResolvedValuePack.Float2(new float2(1.5f, -2.25f))));

        // Trailing zeros are dropped so a value that has not really moved keeps the same text - the
        // dirty check the readout is built on compares text, not floats.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Float2_DropsTrailingZeros()
            => Assert.AreEqual("1, 2",
                Format(ResolvedValueKind.Float2, ResolvedValuePack.Float2(new float2(1f, 2f))));

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Float2_KeepsThreeDecimals()
            => Assert.AreEqual("0.123, 0.001",
                Format(ResolvedValueKind.Float2, ResolvedValuePack.Float2(new float2(0.1234f, 0.001f))));

        // Half the point of a per-component mask: two positions sharing an X read as the number
        // beside a dash, never as two dashes.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Float2_MixedOnOneComponentOnly_DashesThatComponent()
            => Assert.AreEqual("8, " + MixedValueUI.Dash,
                Format(ResolvedValueKind.Float2, ResolvedValuePack.Float2(new float2(8f, 0f)),
                    ValueMixedMask.Y));

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Angle_Radians_PassesThroughAndNamesTheUnit()
            => Assert.AreEqual("1 rad",
                Format(ResolvedValueKind.Angle, ResolvedValuePack.Scalar(Radians)));

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Angle_Degrees_ScalesByTheFactor()
            => Assert.AreEqual("57.296 deg",
                Format(ResolvedValueKind.Angle, ResolvedValuePack.Scalar(Radians), ValueMixedMask.None,
                    Mathf.Rad2Deg, "deg"));

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Bool_WritesOnAndOff()
        {
            Assert.AreEqual("on", Format(ResolvedValueKind.Bool, ResolvedValuePack.Bool(true)));
            Assert.AreEqual("off", Format(ResolvedValueKind.Bool, ResolvedValuePack.Bool(false)));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void UV_WritesTilingAndOffset()
            => Assert.AreEqual("(2, 3) / (0.5, 0.25)",
                Format(ResolvedValueKind.UV, ResolvedValuePack.Float4(new float4(2f, 3f, 0.5f, 0.25f))));

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Color4_WritesHexWithAlpha()
            => Assert.AreEqual("#FF8000FF",
                Format(ResolvedValueKind.Color4, ResolvedValuePack.Float4(new float4(1f, 0.5019608f, 0f, 1f))));

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Color4_ClampsOutOfRangeChannels()
            => Assert.AreEqual("#FF0000FF",
                Format(ResolvedValueKind.Color4, ResolvedValuePack.Float4(new float4(2f, -1f, 0f, 1f))));

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Color4X4_AllCornersEqual_WritesOneHex()
        {
            var white = new float4(1f, 1f, 1f, 1f);
            Assert.AreEqual("#FFFFFFFF",
                Format(ResolvedValueKind.Color4X4, new float4x4(white, white, white, white)));
        }

        // A per-corner gradient has no single swatch that honestly stands for it, so it takes the
        // same dash a disagreeing multi-selection does.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Color4X4_CornersDiffer_WritesDash()
        {
            var white = new float4(1f, 1f, 1f, 1f);
            var black = new float4(0f, 0f, 0f, 1f);
            Assert.AreEqual(MixedValueUI.Dash,
                Format(ResolvedValueKind.Color4X4, new float4x4(white, white, white, black)));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void FontSize_AutoOff_WritesTheDrawnSizeOnly()
            => Assert.AreEqual("0.35",
                Format(ResolvedValueKind.FontSize, ResolvedValuePack.FontSize(0.35f, 0.35f, false)));

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void FontSize_AutoOn_WritesTheBand()
            => Assert.AreEqual("auto 0.1 - 0.35",
                Format(ResolvedValueKind.FontSize, ResolvedValuePack.FontSize(0.1f, 0.35f, true)));

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void SameValue_ProducesTheSameText()
        {
            var value = ResolvedValuePack.Float2(new float2(0.12345f, 9.87654f));
            Assert.AreEqual(Format(ResolvedValueKind.Float2, value),
                Format(ResolvedValueKind.Float2, value));
        }

        // The dirty check is text-based, so this is the property that makes it cheap: a value that
        // moves below the printed precision must not produce a different string.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void SubPrecisionMovement_ProducesTheSameText()
        {
            var a = Format(ResolvedValueKind.Float2, ResolvedValuePack.Float2(new float2(1.0001f, 2f)));
            var b = Format(ResolvedValueKind.Float2, ResolvedValuePack.Float2(new float2(1.0002f, 2f)));
            Assert.AreEqual(a, b);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ComponentCount_MatchesWhatEachKindUses()
        {
            Assert.AreEqual(2, ResolvedValuePack.ComponentCount(ResolvedValueKind.Float2));
            Assert.AreEqual(4, ResolvedValuePack.ComponentCount(ResolvedValueKind.UV));
            Assert.AreEqual(4, ResolvedValuePack.ComponentCount(ResolvedValueKind.Color4));
            Assert.AreEqual(2, ResolvedValuePack.ComponentCount(ResolvedValueKind.FontSize));
            Assert.AreEqual(1, ResolvedValuePack.ComponentCount(ResolvedValueKind.Angle));
            Assert.AreEqual(1, ResolvedValuePack.ComponentCount(ResolvedValueKind.Bool));
        }
    }
}
