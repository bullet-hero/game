using BH.SDK.Models.Enums.Settings;
using BH.SDK.Models.SettingGroups.GameEditor;
using BH.SDK.Models.Values;
using BH.Services.GameEditor.Utils;
using NUnit.Framework;
using UnityEngine;

namespace BH.Services.GameEditor.Tests
{
    // AngleUnits is the one place in the project that knows a rotation is SHOWN in something other
    // than the radians it is stored in. Everything below is that boundary, and the scalar half is
    // what the inspector's Resolved readout goes through.

    [TestFixture]
    public class AngleUnitsTests
    {
        private const float Tolerance = 1e-4f;

        private static EditorInterfaceSettings Settings(AngleDisplayUnit unit)
            => new() { RotationDisplayUnit = unit };

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ToDisplay_Radians_IsIdentity()
            => Assert.AreEqual(1.25f, AngleUnits.ToDisplay(1.25f, Settings(AngleDisplayUnit.Radians)), Tolerance);

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ToDisplay_Degrees_Scales()
            => Assert.AreEqual(Mathf.Rad2Deg, AngleUnits.ToDisplay(1f, Settings(AngleDisplayUnit.Degrees)), Tolerance);

        // The readout converts many angles a frame, so it takes the factor once rather than asking
        // per value - the two must not be able to disagree.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void DisplayFactor_AgreesWithToDisplay()
        {
            foreach (var unit in new[] { AngleDisplayUnit.Radians, AngleDisplayUnit.Degrees })
            {
                var settings = Settings(unit);
                Assert.AreEqual(AngleUnits.ToDisplay(1f, settings), AngleUnits.DisplayFactor(settings) * 1f,
                    Tolerance, unit.ToString());
            }
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void UnitSuffix_NamesTheUnit()
        {
            Assert.AreEqual("rad", AngleUnits.UnitSuffix(Settings(AngleDisplayUnit.Radians)));
            Assert.AreEqual("deg", AngleUnits.UnitSuffix(Settings(AngleDisplayUnit.Degrees)));
        }

        // The suffix a readout prints and the one a bounded field's range carries have to be the
        // same word - they sit two rows apart in the same panel.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void UnitSuffix_MatchesTheDisplayRangeUnit()
        {
            foreach (var unit in new[] { AngleDisplayUnit.Radians, AngleDisplayUnit.Degrees })
            {
                var settings = Settings(unit);
                Assert.AreEqual(AngleUnits.UnitSuffix(settings), AngleUnits.DisplayRange(settings).Unit,
                    unit.ToString());
            }
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void ToDisplay_FloatValue_ScalesTheValue()
        {
            var display = AngleUnits.ToDisplay(new FloatValue(1f), Settings(AngleDisplayUnit.Degrees));

            Assert.IsInstanceOf<FloatValue>(display);
            Assert.AreEqual(Mathf.Rad2Deg, ((FloatValue)display).Value, Tolerance);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void ToDisplay_FloatMinMaxStep_ScalesEveryComponentIncludingTheStep()
        {
            var display = (FloatMinMaxStep)AngleUnits.ToDisplay(new FloatMinMaxStep(1f, 2f, 0.5f),
                Settings(AngleDisplayUnit.Degrees));

            Assert.AreEqual(Mathf.Rad2Deg, display.Min, Tolerance);
            Assert.AreEqual(2f * Mathf.Rad2Deg, display.Max, Tolerance);
            Assert.AreEqual(0.5f * Mathf.Rad2Deg, display.Step, Tolerance);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void ToRadians_UndoesToDisplay()
        {
            var settings = Settings(AngleDisplayUnit.Degrees);
            var display = AngleUnits.ToDisplay(new FloatValue(1.25f), settings);
            var back = (FloatValue)AngleUnits.ToRadians(display, settings);

            Assert.AreEqual(1.25f, back.Value, Tolerance);
        }
    }
}
