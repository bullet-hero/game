using System;
using System.Collections.Generic;
using BH.GameEditor.Composites.Fields;
using NUnit.Framework;

namespace BH.GameEditor.Tests
{
    // Covers ValueRange and ValueClampReporter rather than BoundedFieldRow, and that split is the
    // point of the design: UI Toolkit dispatches ChangeEvent only for a control attached to a live
    // panel, so anything living inside the VisualElement would be unreachable from EditMode by
    // construction (same reason GeneratorFormBuilder routes every write through Write() and
    // ShapeMeshGraph lives outside ShapeMeshCanvas). All the clamp/snap/report decisions therefore
    // live in these two types, and the row is left as wiring.

    [TestFixture]
    public class ValueRangeTests
    {
        private Action<string> _sinkBefore;
        private bool _enabledBefore;

        // The reporter is static and these tests run inside the live Editor, so its real sink has to
        // be put back - leaving it pointing at a test's List would keep collecting into a dead
        // fixture for the rest of the domain's life.
        [SetUp]
        public void CaptureReporterState()
        {
            _sinkBefore = ValueClampReporter.Sink;
            _enabledBefore = ValueClampReporter.Enabled;
        }

        [TearDown]
        public void RestoreReporterState()
        {
            ValueClampReporter.Sink = _sinkBefore;
            ValueClampReporter.Enabled = _enabledBefore;
        }

        #region ValueRange

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Clamp_InsideRange_ReturnsSameValue()
        {
            var range = ValueRange.Of(0f, 10f);
            Assert.AreEqual(3.5f, range.Clamp(3.5f));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Clamp_OutsideRange_PinsToNearestBound()
        {
            var range = ValueRange.Of(0f, 10f);
            Assert.AreEqual(10f, range.Clamp(999f));
            Assert.AreEqual(0f, range.Clamp(-5f));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Clamp_OnBounds_ReturnsBoundItself()
        {
            var range = ValueRange.Of(-1f, 1f);
            Assert.AreEqual(-1f, range.Clamp(-1f));
            Assert.AreEqual(1f, range.Clamp(1f));
        }

        // NaN compares false against both bounds, so a plain clamp would pass it straight through
        // into the model - see ValueRange.Clamp's own comment.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Clamp_NaN_FallsBackToMin()
        {
            Assert.AreEqual(2f, ValueRange.Of(2f, 8f).Clamp(float.NaN));
            Assert.AreEqual(0f, ValueRange.Unbounded.Clamp(float.NaN));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Constructor_SwappedBounds_AreNormalized()
        {
            var range = ValueRange.Of(10f, 0f);
            Assert.AreEqual(0f, range.Min);
            Assert.AreEqual(10f, range.Max);
            Assert.AreEqual(4f, range.Clamp(4f));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Unbounded_IsNotBounded_AndClampsNothing()
        {
            Assert.IsFalse(ValueRange.Unbounded.IsBounded);
            Assert.AreEqual(1e9f, ValueRange.Unbounded.Clamp(1e9f));
            Assert.AreEqual(string.Empty, ValueRange.Unbounded.Describe());
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Span_IsMaxMinusMin_AndZeroWhenDegenerate()
        {
            Assert.AreEqual(20f, ValueRange.Of(-10f, 10f).Span);
            Assert.AreEqual(0f, ValueRange.Of(5f, 5f).Span);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Snap_WithoutStep_LeavesValueAlone()
        {
            Assert.AreEqual(3.14159f, ValueRange.Of(0f, 10f).Snap(3.14159f));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Snap_WithStep_RoundsToNearestMultipleFromMin()
        {
            var range = ValueRange.Of(0f, 1f, 0.25f);
            Assert.AreEqual(0.5f, range.Snap(0.53f), 1e-5f);
            Assert.AreEqual(0.75f, range.Snap(0.64f), 1e-5f);
        }

        // The step's origin is Min, not zero: a 1..2 range stepping by 0.5 must offer 1, 1.5, 2 -
        // anchoring at zero would offer the same numbers here but not for a range like 0.1..1.1.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Snap_StepIsMeasuredFromMin()
        {
            var range = ValueRange.Of(0.1f, 1.1f, 0.5f);
            Assert.AreEqual(0.6f, range.Snap(0.7f), 1e-5f);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Apply_ClampsBeforeSnapping()
        {
            var range = ValueRange.Of(0f, 1f, 0.25f);
            Assert.AreEqual(1f, range.Apply(99f), 1e-5f);
            Assert.AreEqual(0f, range.Apply(-99f), 1e-5f);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Describe_ShowsBothBounds()
        {
            Assert.AreEqual("[0..10]", ValueRange.Of(0f, 10f).Describe());
            Assert.AreEqual("[-1..1]", ValueRange.Of(-1f, 1f).Describe());
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void WithUnitAndWithStep_KeepBounds()
        {
            var range = ValueRange.Of(0f, 10f).WithUnit("dB").WithStep(0.5f);
            Assert.AreEqual(0f, range.Min);
            Assert.AreEqual(10f, range.Max);
            Assert.AreEqual(0.5f, range.Step);
            Assert.AreEqual("dB", range.Unit);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void EmptyUnit_NormalizesToNull()
        {
            Assert.IsNull(ValueRange.Of(0f, 1f, 0f, string.Empty).Unit);
            Assert.IsNull(ValueRange.Of(0f, 1f).Unit);
        }

        // A negative step is not a smaller step, it is nonsense - stored as "no step" so Snap can
        // never divide by it and walk the value the wrong way.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void NegativeStep_IsTreatedAsNoStep()
        {
            var range = ValueRange.Of(0f, 10f, -1f);
            Assert.AreEqual(0f, range.Step);
            Assert.AreEqual(3.3f, range.Snap(3.3f), 1e-5f);
        }

        #endregion

        #region ValueClampReporter

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Apply_InsideRange_ReportsNothing()
        {
            var reports = new List<string>();
            ValueClampReporter.Enabled = true;
            ValueClampReporter.Sink = reports.Add;

            var result = ValueClampReporter.Apply(3.5f, ValueRange.Of(0f, 10f), "Bloom.Intensity");

            Assert.AreEqual(3.5f, result);
            Assert.IsEmpty(reports);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Apply_OutsideRange_ClampsAndReportsOnce()
        {
            var reports = new List<string>();
            ValueClampReporter.Enabled = true;
            ValueClampReporter.Sink = reports.Add;

            var result = ValueClampReporter.Apply(999f, ValueRange.Of(0f, 10f), "Bloom.Intensity");

            Assert.AreEqual(10f, result);
            Assert.AreEqual(1, reports.Count);
            StringAssert.Contains("Bloom.Intensity", reports[0]);
            StringAssert.Contains("[0..10]", reports[0]);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Apply_Disabled_StillClampsButSaysNothing()
        {
            var reports = new List<string>();
            ValueClampReporter.Enabled = false;
            ValueClampReporter.Sink = reports.Add;

            var result = ValueClampReporter.Apply(-99f, ValueRange.Of(0f, 10f), "Bloom.Intensity");

            Assert.AreEqual(0f, result);
            Assert.IsEmpty(reports);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Apply_NullSink_DoesNotThrow()
        {
            ValueClampReporter.Enabled = true;
            ValueClampReporter.Sink = null;

            Assert.AreEqual(10f, ValueClampReporter.Apply(11f, ValueRange.Of(0f, 10f), "Any.Field"));
        }

        // Snapping is the field's own resolution, not the author overstepping a limit, so it must
        // not produce a report - see ValueClampReporter's header.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Apply_SnapOnly_ReportsNothing()
        {
            var reports = new List<string>();
            ValueClampReporter.Enabled = true;
            ValueClampReporter.Sink = reports.Add;

            var result = ValueClampReporter.Apply(0.53f, ValueRange.Of(0f, 1f, 0.25f), "Any.Field");

            Assert.AreEqual(0.5f, result, 1e-5f);
            Assert.IsEmpty(reports);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Apply_Unbounded_NeverReports()
        {
            var reports = new List<string>();
            ValueClampReporter.Enabled = true;
            ValueClampReporter.Sink = reports.Add;

            var result = ValueClampReporter.Apply(1e9f, ValueRange.Unbounded, "Position.X");

            Assert.AreEqual(1e9f, result);
            Assert.IsEmpty(reports);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void ApplyInt_ClampsAndRounds()
        {
            var reports = new List<string>();
            ValueClampReporter.Enabled = true;
            ValueClampReporter.Sink = reports.Add;

            Assert.AreEqual(1000, ValueClampReporter.ApplyInt(5000, ValueRange.Of(-1000f, 1000f), "Object.Layer"));
            Assert.AreEqual(-1000, ValueClampReporter.ApplyInt(-5000, ValueRange.Of(-1000f, 1000f), "Object.Layer"));
            Assert.AreEqual(2, reports.Count);
        }

        #endregion
    }
}
