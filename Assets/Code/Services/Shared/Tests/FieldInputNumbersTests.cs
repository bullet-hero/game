using BH.Services.Shared.UI;
using NUnit.Framework;
using UnityEngine;

namespace BH.Services.Shared.Tests
{
    // THIS IS THE ONLY NUMBER PARSER A PHONE PLAYER EVER REACHES, and two of its decisions exist
    // because of the phone rather than because of the format:
    //
    //   A COMMA IS A DECIMAL POINT. The soft keyboard's decimal key types whatever the device's
    //     locale says, and half the world's locales say comma - while `level.json` holds invariant
    //     numbers. So a comma is accepted on the way IN and never produced on the way OUT, and a
    //     test that only ever feeds `1.5` would pass on a machine where every author's phone fails.
    //
    //   NEGATION IS A BUTTON, not a keystroke. Android's numeric layouts have no minus sign at all,
    //     so `TryNegate` is the ONLY way a negative value can be entered on that platform - a
    //     regression in it does not make entry awkward, it makes it impossible.
    //
    // The third decision is the one that looks like a bug and is not: an integer field accepts
    // fractional text and rounds it, because the numeric keyboard offers a decimal key whether or
    // not the field wanted one, and refusing the keystroke would leave the author unable to type at
    // all rather than merely unable to type a fraction.

    /// <summary> FieldInputNumbers: the invariant parse with a locale comma, the step scaling, and
    /// the negate button that is a phone's only minus sign. </summary>
    public class FieldInputNumbersTests
    {
        private const float Tolerance = 1e-5f;

        #region Sanitizing

        [TestCase("12a3", FieldInputKind.Integer, "123")]
        [TestCase("-4.5", FieldInputKind.Integer, "-45")]
        [TestCase("abc", FieldInputKind.Integer, "")]
        [TestCase("-1,5x", FieldInputKind.Decimal, "-1,5")]
        [TestCase("3.25", FieldInputKind.Decimal, "3.25")]
        [TestCase("hello 1", FieldInputKind.Text, "hello 1")]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Sanitize_KeepsOnlyWhatTheKindCanHold(string text, FieldInputKind kind, string expected)
            => Assert.AreEqual(expected, FieldInputNumbers.Sanitize(text, kind));

        #endregion

        #region Parsing

        [TestCase("1.5", 1.5f)]
        [TestCase("1,5", 1.5f)]
        [TestCase("-2.25", -2.25f)]
        [TestCase("-2,25", -2.25f)]
        [TestCase("0", 0f)]
        [TestCase("  3.5  ", 3.5f)]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void TryParseFloat_AcceptsBothDecimalSeparators(string text, float expected)
        {
            Assert.IsTrue(FieldInputNumbers.TryParseFloat(text, out var value), text);
            Assert.AreEqual(expected, value, Tolerance);
        }

        [TestCase(null)]
        [TestCase("")]
        [TestCase("   ")]
        [TestCase("abc")]
        [TestCase("-")]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void TryParseFloat_RefusesWhatIsNotANumber(string text)
        {
            Assert.IsFalse(FieldInputNumbers.TryParseFloat(text, out var value));
            Assert.AreEqual(0f, value, "a refused parse must leave the out value at zero");
        }

        [TestCase("7", 7)]
        [TestCase("-7", -7)]
        [TestCase("7.4", 7)]
        [TestCase("7,6", 8)]
        [TestCase("-7.6", -8)]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void TryParseInt_TakesFractionalTextAndRounds(string text, int expected)
        {
            Assert.IsTrue(FieldInputNumbers.TryParseInt(text, out var value), text);
            Assert.AreEqual(expected, value);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void TryParseInt_RefusesWhatIsNotANumber()
        {
            Assert.IsFalse(FieldInputNumbers.TryParseInt("abc", out _));
            Assert.IsFalse(FieldInputNumbers.TryParseInt("", out _));
            Assert.IsFalse(FieldInputNumbers.TryParseInt(null, out _));
        }

        #endregion

        #region Formatting

        // Invariant and without an exponent, because the text goes straight into a level file. A
        // locale-formatted number written there is a number nothing else can read back.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Format_UsesAPointAndNeverAnExponent()
        {
            Assert.AreEqual("1.5", FieldInputNumbers.Format(1.5f));
            Assert.AreEqual("-2.25", FieldInputNumbers.Format(-2.25f));
            Assert.AreEqual("0", FieldInputNumbers.Format(0f));
            Assert.AreEqual("100", FieldInputNumbers.Format(100f), "a whole number keeps no .0 tail");

            var small = FieldInputNumbers.Format(0.00001f);
            Assert.IsFalse(small.Contains("E"), $"'{small}' is in exponent form");
            Assert.IsFalse(small.Contains("e"), $"'{small}' is in exponent form");
        }

        // Whatever a comma-typing author enters comes back out with a point, which is the whole
        // point of accepting the comma in the first place.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ACommaTypedIn_NeverComesBackOut()
        {
            Assert.IsTrue(FieldInputNumbers.TryStep("1,5", FieldInputKind.Decimal, 1, out var stepped));
            Assert.IsFalse(stepped.Contains(","), $"'{stepped}' still holds a comma");

            Assert.IsTrue(FieldInputNumbers.TryNegate("1,5", FieldInputKind.Decimal, out var negated));
            Assert.IsFalse(negated.Contains(","), $"'{negated}' still holds a comma");
        }

        #endregion

        #region Negate - the phone's only minus sign

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void TryNegate_FlipsBothWays()
        {
            Assert.IsTrue(FieldInputNumbers.TryNegate("1.5", FieldInputKind.Decimal, out var negative));
            Assert.AreEqual("-1.5", negative);

            Assert.IsTrue(FieldInputNumbers.TryNegate(negative, FieldInputKind.Decimal, out var positive));
            Assert.AreEqual("1.5", positive, "negating twice must return the original text");
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void TryNegate_OnAnIntegerField_StaysWhole()
        {
            Assert.IsTrue(FieldInputNumbers.TryNegate("7", FieldInputKind.Integer, out var result));
            Assert.AreEqual("-7", result);
        }

        // Refusing has to leave the text ALONE rather than blanking it: the author is mid-edit and
        // the field still holds whatever they were typing.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void TryNegate_OnTextThatIsNotANumber_LeavesItUntouched()
        {
            Assert.IsFalse(FieldInputNumbers.TryNegate("abc", FieldInputKind.Decimal, out var result));
            Assert.AreEqual("abc", result);
        }

        #endregion

        #region Step

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void TryStep_OnAnIntegerField_MovesByOne()
        {
            Assert.IsTrue(FieldInputNumbers.TryStep("7", FieldInputKind.Integer, 1, out var up));
            Assert.AreEqual("8", up);

            Assert.IsTrue(FieldInputNumbers.TryStep("7", FieldInputKind.Integer, -1, out var down));
            Assert.AreEqual("6", down);
        }

        // The rounding is what stops 0.1 + 0.2 from reaching the field as 0.30000001 - a number the
        // author did not type and cannot easily retype.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void TryStep_OnADecimalField_RoundsToTheStepsOwnMagnitude()
        {
            Assert.IsTrue(FieldInputNumbers.TryStep("0.2", FieldInputKind.Decimal, 1, out var result));
            Assert.AreEqual("0.3", result, "floating point noise reached the field");
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void TryStep_WithNoDirection_DoesNothing()
        {
            Assert.IsFalse(FieldInputNumbers.TryStep("1.5", FieldInputKind.Decimal, 0, out var result));
            Assert.AreEqual("1.5", result);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void TryStep_OnTextThatIsNotANumber_LeavesItUntouched()
        {
            Assert.IsFalse(FieldInputNumbers.TryStep("abc", FieldInputKind.Decimal, 1, out var result));
            Assert.AreEqual("abc", result);
        }

        // The step scales with magnitude so one press is usable at both ends of the range a field
        // can hold: 0.1 on a scale of 0.4, and 10 on a frame count in the thousands.
        [TestCase(0f, 0.1f)]
        [TestCase(0.4f, 0.1f)]
        [TestCase(-9.99f, 0.1f)]
        [TestCase(10f, 1f)]
        [TestCase(-50f, 1f)]
        [TestCase(100f, 10f)]
        [TestCase(-5000f, 10f)]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void DecimalStep_ScalesWithMagnitudeAndIgnoresSign(float value, float expected)
        {
            Assert.AreEqual(expected, FieldInputNumbers.DecimalStep(value), Tolerance);
        }

        // A value the step can express must come back to itself after up-then-down, or the step
        // buttons drift a number the author never edited. "On the grid" is the precondition, and the
        // test below is the other half of the same rule.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void TryStep_UpThenDown_ReturnsToWhereItStarted()
        {
            foreach (var start in new[] { "0.2", "5", "42", "-3.7" })
            {
                Assert.IsTrue(FieldInputNumbers.TryStep(start, FieldInputKind.Decimal, 1, out var up));
                Assert.IsTrue(FieldInputNumbers.TryStep(up, FieldInputKind.Decimal, -1, out var back));

                Assert.IsTrue(FieldInputNumbers.TryParseFloat(start, out var expected));
                Assert.IsTrue(FieldInputNumbers.TryParseFloat(back, out var actual));

                Assert.AreEqual(expected, actual, Tolerance,
                    $"stepping '{start}' up and back down landed on '{back}'");
            }
        }

        // THE OTHER HALF OF THAT RULE, and the reason the list above holds no half-integer past ten.
        // The result is rounded to the step's own magnitude, so a value FINER than the step at its
        // magnitude is snapped onto the grid by the first press: 42.5 steps by 1 and lands on a whole
        // number, not on 43.5. That is deliberate - the alternative is a field that accumulates
        // digits the step can never remove - and it means up-then-down is a round trip only for a
        // value the step can express in the first place.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void TryStep_SnapsAnOffGridValueOntoTheStepsOwnGrid()
        {
            Assert.IsTrue(FieldInputNumbers.TryStep("42.5", FieldInputKind.Decimal, 1, out var result));
            Assert.IsTrue(FieldInputNumbers.TryParseFloat(result, out var value));

            var step = FieldInputNumbers.DecimalStep(value);
            Assert.AreEqual(1f, step, Tolerance, "the sample no longer exercises the whole-number step");
            Assert.AreEqual(value, Mathf.Round(value / step) * step, Tolerance,
                $"'{result}' is not on the step's grid");
        }

        #endregion
    }
}