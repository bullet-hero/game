using System.Collections.Generic;
using BH.Core.Models;
using BH.Core.Models.Groups;
using BH.SDK.Models.Enums.Values;
using BH.SDK.Models.PostProcessing;
using BH.SDK.Models.Values;
using BH.SDK.Rules;
using NUnit.Framework;

namespace BH.Core.Tests
{
    /// <summary>
    /// The managed half of a ColorCurves keyframe: null resolved to a shared neutral on the way in,
    /// and an entry that follows the frame it is keyed by.
    /// </summary>
    public class ColorCurvesGroupTests
    {
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Get_UnknownFrame_IsNull()
        {
            using var group = new ColorCurvesGroup(4);
            Assert.That(group.Get(0), Is.Null);
        }

        // Nothing downstream branches on a missing curve, so an unauthored one has to arrive as a
        // real curve - and as the SHARED one, or a level with no grading allocates eight per key.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Set_UnauthoredCurves_ResolveToTheSharedNeutral()
        {
            using var group = new ColorCurvesGroup(4);
            group.Set(10, new ColorCurvesKey(true, 10));

            var curves = group.Get(10);
            Assert.That(curves, Is.Not.Null);
            Assert.That(curves, Has.Length.EqualTo(ColorCurveChannels.Count));

            for (var i = 0; i < ColorCurveChannels.Count; i++)
            {
                var channel = (ColorCurveChannel)i;
                Assert.That(curves[i], Is.SameAs(ColorCurvesGroup.Neutral(channel)), channel.ToString());
            }
        }

        // The two neutrals are different curves, and conflating them is what turns "changed nothing"
        // into a flat grey frame or a doubled saturation.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Neutral_IsIdentityForMappingsAndFlatForTheRest()
        {
            var mapping = ColorCurvesGroup.Neutral(ColorCurveChannel.Master);
            Assert.That(mapping.Evaluate(0f), Is.EqualTo(0f).Within(1e-4f));
            Assert.That(mapping.Evaluate(0.5f), Is.EqualTo(0.5f).Within(1e-4f));
            Assert.That(mapping.Evaluate(1f), Is.EqualTo(1f).Within(1e-4f));

            var offset = ColorCurvesGroup.Neutral(ColorCurveChannel.SatVsSat);
            var neutral = PostProcessingRules.ColorCurves.CurveNeutral;
            Assert.That(offset.Evaluate(0f), Is.EqualTo(neutral).Within(1e-4f));
            Assert.That(offset.Evaluate(0.5f), Is.EqualTo(neutral).Within(1e-4f));
            Assert.That(offset.Evaluate(1f), Is.EqualTo(neutral).Within(1e-4f));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Set_AuthoredCurve_IsConvertedRatherThanShared()
        {
            using var group = new ColorCurvesGroup(4);
            group.Set(0, new ColorCurvesKey(true, 0) { HueVsHue = Flat(0.25f) });

            var curves = group.Get(0);
            var hue = curves[(int)ColorCurveChannel.HueVsHue];

            Assert.That(hue, Is.Not.SameAs(ColorCurvesGroup.Neutral(ColorCurveChannel.HueVsHue)));
            Assert.That(hue.Evaluate(0.5f), Is.EqualTo(0.25f).Within(1e-4f));

            // Its seven neighbours are untouched by it.
            Assert.That(curves[(int)ColorCurveChannel.SatVsSat],
                Is.SameAs(ColorCurvesGroup.Neutral(ColorCurveChannel.SatVsSat)));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Add_FillsOneEntryPerKeyframe()
        {
            using var group = new ColorCurvesGroup(4);
            group.Add(new List<ColorCurvesKey>
            {
                new(true, 0), new(true, 30), new(true, 60),
            });

            Assert.That(group.Count, Is.EqualTo(3));
            Assert.That(group.Get(30), Is.Not.Null);
            Assert.That(group.Get(31), Is.Null);
        }

        // A keyframe is addressed by its frame here and in the unmanaged mirror alike, so a Move
        // that only touched one of the two would leave the curves behind on the old frame.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Move_TakesTheEntryWithIt()
        {
            using var group = new ColorCurvesGroup(4);
            group.Set(10, new ColorCurvesKey(true, 10) { Master = Flat(0.8f) });

            group.Move(10, 90);

            Assert.That(group.Get(10), Is.Null);
            Assert.That(group.Get(90), Is.Not.Null);
            Assert.That(group.Get(90)[(int)ColorCurveChannel.Master].Evaluate(0.5f),
                Is.EqualTo(0.8f).Within(1e-4f));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void RemoveAndClear_EmptyTheGroup()
        {
            using var group = new ColorCurvesGroup(4);
            group.Set(0, new ColorCurvesKey(true, 0));
            group.Set(1, new ColorCurvesKey(true, 1));

            group.Remove(0);
            Assert.That(group.Count, Is.EqualTo(1));

            group.Clear();
            Assert.That(group.Count, Is.Zero);
        }

        private static CurveValue Flat(float value) => new(new List<CurveKeyframeValue>
        {
            new(ValueRules.MinCurveTime, value),
            new(ValueRules.MaxCurveTime, value),
        }, CurveWrapMode.Default, CurveWrapMode.Default);
    }
}
