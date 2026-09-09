using BH.SDK.Models.Enums.Settings;
using BH.SDK.Models.Enums.Values;
using BH.SDK.Models.Interfaces.Values;
using BH.SDK.Models.SettingGroups.GameEditor;
using BH.SDK.Models.Values;
using BH.SDK.Rules;
using BH.Services.GameEditor.Utils;
using NUnit.Framework;
using UnityEngine;

namespace BH.Services.GameEditor.Tests
{
    // ROTATION IS RADIANS EVERYWHERE AND DEGREES ON ONE SCREEN, and this is the only place that
    // knows it. Every job, every keyframe and the whole SDK store an angle in radians; the
    // inspector shows whichever unit the author picked, and a second converter anywhere would
    // eventually disagree with this one - which is the failure this type exists to prevent and the
    // one nothing could see: an angle is a number, and a number that is 57 times too large still
    // looks like an angle.
    //
    // Two things beyond the arithmetic are load-bearing, and both are decisions rather than details:
    //
    //   EVERY NUMERIC FIELD OF THE BOUND VARIANT SCALES, `Step` INCLUDED. A step is a granularity in
    //     the same unit as the Min and Max beside it, so converting two of the three leaves a field
    //     whose arrows move it by a fifty-seventh of what its own range says.
    //   THE BOUND CONVERTS WITH THE VALUE. The field holds display units, so a degrees field checked
    //     against ValueRules' radian range would refuse everything past about 57 - a rotation field
    //     that silently will not go round once. That is what DisplayRange is for.

    /// <summary> AngleUnits: the one radians-to-display conversion, over every IFloat variant, its
    /// scalar readout form and the bound it clamps against. </summary>
    public class AngleUnitsTests
    {
        private const float Tolerance = 1e-4f;

        private static EditorInterfaceSettings Settings(AngleDisplayUnit unit)
            => new() { RotationDisplayUnit = unit };

        private static EditorInterfaceSettings Degrees() => Settings(AngleDisplayUnit.Degrees);
        private static EditorInterfaceSettings Radians() => Settings(AngleDisplayUnit.Radians);

        #region The scalar readout

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void InDegrees_AResolvedAngleIsScaled()
        {
            Assert.AreEqual(180f, AngleUnits.ToDisplay(Mathf.PI, Degrees()), Tolerance);
            Assert.AreEqual(-90f, AngleUnits.ToDisplay(-Mathf.PI / 2f, Degrees()), Tolerance);
            Assert.AreEqual(0f, AngleUnits.ToDisplay(0f, Degrees()), Tolerance);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void InRadians_AResolvedAngleIsHandedBackUntouched()
        {
            Assert.AreEqual(Mathf.PI, AngleUnits.ToDisplay(Mathf.PI, Radians()), Tolerance);
        }

        // The factor is what a caller converting many angles per frame uses instead of re-reading
        // the setting, so it has to be exactly what the single-angle form applies.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void TheFactor_IsWhatTheSingleAngleFormApplies()
        {
            foreach (var settings in new[] { Degrees(), Radians() })
            {
                var factor = AngleUnits.DisplayFactor(settings);

                Assert.AreEqual(AngleUnits.ToDisplay(1f, settings), factor * 1f, Tolerance);
                Assert.AreEqual(AngleUnits.ToDisplay(2.5f, settings), factor * 2.5f, Tolerance);
            }
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void TheSuffix_NamesTheUnitOnScreen()
        {
            Assert.AreEqual("deg", AngleUnits.UnitSuffix(Degrees()));
            Assert.AreEqual("rad", AngleUnits.UnitSuffix(Radians()));
        }

        #endregion

        #region The value variants

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void InDegrees_APlainValueIsScaled()
        {
            var display = (FloatValue)AngleUnits.ToDisplay(new FloatValue(Mathf.PI), Degrees());

            Assert.AreEqual(180f, display.Value, Tolerance);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void InDegrees_ARandomRangeScalesBothEnds()
        {
            var display = (FloatMinMax)AngleUnits.ToDisplay(
                new FloatMinMax(0f, Mathf.PI), Degrees());

            Assert.AreEqual(0f, display.Min, Tolerance);
            Assert.AreEqual(180f, display.Max, Tolerance);
        }

        // THE ONE THAT IS EASY TO GET WRONG: a step is a granularity in the same unit as the range
        // it steps through.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void InDegrees_ASteppedRangeScalesItsStepToo()
        {
            var display = (FloatMinMaxStep)AngleUnits.ToDisplay(
                new FloatMinMaxStep(0f, Mathf.PI, Mathf.PI / 4f), Degrees());

            Assert.AreEqual(0f, display.Min, Tolerance);
            Assert.AreEqual(180f, display.Max, Tolerance);
            Assert.AreEqual(45f, display.Step, Tolerance,
                "the field's arrows would move it by a fraction of what its own range says");
        }

        // Radians is the stored unit, so nothing is built at all - the very same instance comes
        // back, which is what keeps an untouched field from being replaced on every rebind.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void InRadians_TheValueIsHandedBackAsTheSameInstance()
        {
            IFloat stored = new FloatMinMaxStep(0f, 1f, 0.25f);

            Assert.AreSame(stored, AngleUnits.ToDisplay(stored, Radians()));
            Assert.AreSame(stored, AngleUnits.ToRadians(stored, Radians()));
        }

        // THE ROUND TRIP IS THE CONTRACT: what the inspector shows and what it writes back are the
        // same angle, whichever unit is on screen and whichever variant is bound.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void EveryVariant_RoundTripsThroughTheDisplayUnit()
        {
            var settings = Degrees();

            var value = (FloatValue)AngleUnits.ToRadians(
                AngleUnits.ToDisplay(new FloatValue(1.234f), settings), settings);
            Assert.AreEqual(1.234f, value.Value, Tolerance);

            var range = (FloatMinMax)AngleUnits.ToRadians(
                AngleUnits.ToDisplay(new FloatMinMax(-2f, 3f), settings), settings);
            Assert.AreEqual(-2f, range.Min, Tolerance);
            Assert.AreEqual(3f, range.Max, Tolerance);

            var stepped = (FloatMinMaxStep)AngleUnits.ToRadians(
                AngleUnits.ToDisplay(new FloatMinMaxStep(-2f, 3f, 0.5f), settings), settings);
            Assert.AreEqual(-2f, stepped.Min, Tolerance);
            Assert.AreEqual(3f, stepped.Max, Tolerance);
            Assert.AreEqual(0.5f, stepped.Step, Tolerance);
        }

        // A variant this does not know is passed through rather than dropped or thrown on: the value
        // family grows, and an unconverted angle is a wrong number while a lost one is a wiped field.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void AnUnknownVariant_IsPassedThroughRatherThanDropped()
        {
            IFloat unknown = new UnknownFloat();

            Assert.AreSame(unknown, AngleUnits.ToDisplay(unknown, Degrees()));
            Assert.AreSame(unknown, AngleUnits.ToRadians(unknown, Degrees()));
        }

        #endregion

        #region The bound

        // A degrees field checked against the radian bound refuses everything past about 57, which
        // reads as a rotation field that will not go round once.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void InDegrees_TheBoundIsConvertedWithTheValue()
        {
            var range = AngleUnits.DisplayRange(Degrees());

            Assert.AreEqual(ValueRules.MinRotation * Mathf.Rad2Deg, range.Min, Tolerance);
            Assert.AreEqual(ValueRules.MaxRotation * Mathf.Rad2Deg, range.Max, Tolerance);
            Assert.AreEqual("deg", range.Unit);
            Assert.Greater(range.Max, 360f, "one full turn does not fit inside the field's own bound");
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void InRadians_TheBoundIsTheRuleItself()
        {
            var range = AngleUnits.DisplayRange(Radians());

            Assert.AreEqual(ValueRules.MinRotation, range.Min, Tolerance);
            Assert.AreEqual(ValueRules.MaxRotation, range.Max, Tolerance);
            Assert.AreEqual("rad", range.Unit);
        }

        // The bound and the value have to be in the SAME unit, which is the whole point of the pair
        // - an angle at the rule's own ceiling must land exactly on the displayed bound.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void TheBoundAndTheValue_AgreeInBothUnits()
        {
            foreach (var settings in new[] { Degrees(), Radians() })
            {
                var range = AngleUnits.DisplayRange(settings);
                var ceiling = AngleUnits.ToDisplay(ValueRules.MaxRotation, settings);

                Assert.AreEqual(range.Max, ceiling, Tolerance,
                    "the largest legal angle does not land on the field's own bound");
            }
        }

        #endregion

        /// <summary> A value family member this converter has never been taught. </summary>
        private sealed class UnknownFloat : IFloat
        {
            public FloatType GetModelType() => FloatType.Value;

            public IFloat Copy() => this;
            public object Clone() => this;

            public void Reset()
            {
            }

            public void Update(IFloat source)
            {
            }

            public void Pull(IFloat source)
            {
            }

            public bool Equals(IFloat other) => ReferenceEquals(this, other);
        }
    }
}