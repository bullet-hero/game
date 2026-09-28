using BH.Core.Utils;
using BH.SDK.Models.Enums.Controls;
using BH.SDK.Models.Enums.Controls.Modes;
using BH.Services.Shared.Avatars;
using BH.Services.Shared.Controls;
using BH.SDK.Transforms;
using NUnit.Framework;
using Unity.Mathematics;
using UnityEngine;

namespace BH.Services.Shared.Tests
{
    // The pure halves of the control core: the screen-to-camera conversions every pointer-shaped driver
    // shares, the on-screen layout the touch driver and its view both read, and what one frame of
    // resolved input means for a dash.
    //
    // AvatarController's own chase/dash-clamp behaviour is NOT covered here, deliberately: it needs a
    // live LevelPlayer (GameResources, a Volume, a Camera, real registries), which cannot be built in an
    // EditMode test without a harness larger than the thing it tests. It stays on the manual checklist -
    // "hold LMB, the avatar drives to the cursor and stops on it without jitter".

    /// <summary>
    /// ControlInputMath, OnScreenLayout and AvatarInput: the parts of the control core that need no
    /// device and no engine state.
    /// </summary>
    public class ControlInputTests
    {
        private const float Tolerance = 0.0001f;

        private static readonly float2 Screen1080 = new(1920f, 1080f);
        private static readonly Rect FullScreen = new(0f, 0f, 1f, 1f);

        /// <summary>A 21:9 window showing a 16:9 level: bars top and bottom.</summary>
        private static readonly Rect Letterboxed = new(0f, 0.25f, 1f, 0.5f);

        private static void AssertClose(float2 expected, float2 actual, string message = null)
        {
            Assert.AreEqual(expected.x, actual.x, Tolerance, message);
            Assert.AreEqual(expected.y, actual.y, Tolerance, message);
        }

        #region ControlInputMath

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ScreenToNormalized_CenterIsZero()
            => AssertClose(float2.zero,
                ControlInputMath.ScreenToNormalized(Screen1080 * 0.5f, Screen1080, FullScreen));

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ScreenToNormalized_CornersAreUnit()
        {
            AssertClose(new float2(-1f, -1f),
                ControlInputMath.ScreenToNormalized(float2.zero, Screen1080, FullScreen));
            AssertClose(new float2(1f, 1f),
                ControlInputMath.ScreenToNormalized(Screen1080, Screen1080, FullScreen));
        }

        // A pointer on the letterbox bar is outside the image, and has to read as outside: clamping it
        // here instead would pin the cursor to the image edge and make the whole bar act as one point.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void ScreenToNormalized_LetterboxedBarIsOutsideTheImage()
        {
            var topOfImage = new float2(Screen1080.x * 0.5f, Screen1080.y * 0.75f);
            AssertClose(new float2(0f, 1f),
                ControlInputMath.ScreenToNormalized(topOfImage, Screen1080, Letterboxed));

            var onTheBar = new float2(Screen1080.x * 0.5f, Screen1080.y);
            var result = ControlInputMath.ScreenToNormalized(onTheBar, Screen1080, Letterboxed);
            Assert.Greater(result.y, 1f);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void PixelDelta_SpansTwoUnitsAcrossTheViewport()
        {
            var full = ControlInputMath.PixelDeltaToNormalized(new float2(1920f, 0f), Screen1080, FullScreen);
            AssertClose(new float2(2f, 0f), full);

            // Half the height of a letterboxed viewport is half of its own span, not of the screen's.
            var half = ControlInputMath.PixelDeltaToNormalized(new float2(0f, 270f), Screen1080, Letterboxed);
            AssertClose(new float2(0f, 1f), half);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ResponseCurve_KeepsDirectionAndEndpoints()
        {
            // Length 0.5, deliberately NOT 1: a curve only bends deflections INSIDE the unit disc,
            // and a full-length vector is the one input pow() leaves alone by definition - asserted
            // on its own below.
            var value = new float2(0.3f, 0.4f);

            var linear = ControlInputMath.ApplyResponseCurve(value, 1f);
            AssertClose(value, linear);

            var shaped = ControlInputMath.ApplyResponseCurve(value, 2f);
            AssertClose(math.normalize(value), math.normalize(shaped));
            Assert.Less(math.length(shaped), math.length(value));

            var full = ControlInputMath.ApplyResponseCurve(new float2(1f, 0f), 2f);
            Assert.AreEqual(1f, math.length(full), Tolerance, "full deflection must stay full");
        }

        #endregion

        #region Relative cursor

        // The whole point of Relative mode, pinned end to end: one pixel of mouse movement is one pixel
        // worth of WORLD, measured against the rect the player is actually looking through. The two
        // halves are written in different files (a driver normalizes, ControlService resolves), so a
        // scale factor introduced in either one is invisible until they are composed like this.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void RelativeDelta_MovesTheCursorOneForOneWithTheMouse()
        {
            // 16 x 9 world units across the whole 1920 x 1080 view: 1/120 world per pixel on both axes.
            var view = new RectTransform2D(new float2(3f, -2f), 0f, new float2(16f, 9f));
            var deltaPixels = new float2(240f, -120f);

            var delta = ControlInputMath.PixelDeltaToNormalized(deltaPixels, Screen1080, FullScreen);
            var moved = CursorResolver.ResolveRelative(float2.zero, delta, 1f, view);

            AssertClose(new float2(2f, -1f), moved);
        }

        // Same 16 x 9 world rect, now drawn into half the screen's height: a pixel there is worth twice
        // as much world vertically, and the cursor has to follow the image rather than the window.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void RelativeDelta_ScalesWithTheLetterboxedViewport()
        {
            var view = new RectTransform2D(float2.zero, 0f, new float2(16f, 9f));
            var deltaPixels = new float2(240f, -120f);

            var delta = ControlInputMath.PixelDeltaToNormalized(deltaPixels, Screen1080, Letterboxed);
            var moved = CursorResolver.ResolveRelative(float2.zero, delta, 1f, view);

            AssertClose(new float2(2f, -2f), moved);
        }

        // Sensitivity multiplies the delta and nothing else - scaling the resulting position instead
        // drags the cursor towards the camera's centre a little more on every frame.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void RelativeDelta_AccumulatesFromWhereTheCursorWas()
        {
            var view = new RectTransform2D(float2.zero, 0f, new float2(16f, 9f));
            var origin = new float2(-5f, 4f);

            var delta = ControlInputMath.PixelDeltaToNormalized(new float2(120f, 0f), Screen1080, FullScreen);
            var moved = CursorResolver.ResolveRelative(origin, delta, 2f, view);

            AssertClose(new float2(-3f, 4f), moved);
        }

        #endregion

        #region OnScreenLayout

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Layout_SizeIsAFractionOfHeight()
        {
            var rect = OnScreenLayout.GetRect(ScreenAnchor.BottomLeft, 0.2f, Handedness.Right, 2f);

            Assert.AreEqual(0.2f, rect.height, Tolerance);
            Assert.AreEqual(0.1f, rect.width, Tolerance, "a wider screen must not make the control wider");
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Layout_HandednessMirrorsTheWholeLayout()
        {
            var right = OnScreenLayout.GetRect(ScreenAnchor.BottomLeft, 0.2f, Handedness.Right, 1f);
            var left = OnScreenLayout.GetRect(ScreenAnchor.BottomLeft, 0.2f, Handedness.Left, 1f);

            Assert.Less(right.xMin, 0.5f);
            Assert.Greater(left.xMin, 0.5f);
            Assert.AreEqual(right.yMin, left.yMin, Tolerance, "mirroring must not move a control vertically");
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Layout_CenterAnchorsAreNotMirrored()
        {
            Assert.AreEqual(ScreenAnchor.BottomCenter,
                OnScreenLayout.Mirror(ScreenAnchor.BottomCenter, Handedness.Left));
            Assert.AreEqual(ScreenAnchor.Center,
                OnScreenLayout.Mirror(ScreenAnchor.Center, Handedness.Left));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Layout_ContainsItsOwnCenter()
        {
            var rect = OnScreenLayout.GetRect(ScreenAnchor.BottomRight, 0.18f, Handedness.Right, 1.777f);

            Assert.IsTrue(OnScreenLayout.Contains(rect, OnScreenLayout.Center(rect)));
            Assert.IsFalse(OnScreenLayout.Contains(rect, new float2(0.5f, 0.5f)));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Layout_StaysOnScreen()
        {
            foreach (ScreenAnchor anchor in System.Enum.GetValues(typeof(ScreenAnchor)))
            {
                var rect = OnScreenLayout.GetRect(anchor, 0.2f, Handedness.Right, 1.777f);

                Assert.GreaterOrEqual(rect.xMin, 0f, $"{anchor}");
                Assert.GreaterOrEqual(rect.yMin, 0f, $"{anchor}");
                Assert.LessOrEqual(rect.xMax, 1f, $"{anchor}");
                Assert.LessOrEqual(rect.yMax, 1f, $"{anchor}");
            }
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Layout_CenterOnMovesTheRectWithoutResizingIt()
        {
            var rect = OnScreenLayout.GetRect(ScreenAnchor.BottomLeft, 0.2f, Handedness.Right, 1.777f);
            var moved = OnScreenLayout.CenterOn(rect, new float2(0.7f, 0.4f));

            Assert.AreEqual(rect.width, moved.width, Tolerance);
            Assert.AreEqual(rect.height, moved.height, Tolerance);
            Assert.AreEqual(0.7f, OnScreenLayout.Center(moved).x, Tolerance);
            Assert.AreEqual(0.4f, OnScreenLayout.Center(moved).y, Tolerance);
        }

        #endregion

        #region The on-screen stick

        // A dynamic origin is the finger's down point, so these are the numbers a thumb feels: the frame
        // it lands the stick must read exactly zero, and the deflection must be the same for the same
        // PIXEL travel whichever axis it is on - a stick that reached full deflection sooner sideways
        // than upwards on a 16:9 phone is what measuring in fractions would produce.

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Stick_OnItsOriginReadsZero()
        {
            var origin = new float2(0.2f, 0.3f);
            var deflection = TouchStickMath.Deflection(origin, origin, Screen1080, 120f);

            Assert.AreEqual(0f, math.length(deflection), Tolerance);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Stick_HalfTheTravelIsHalfDeflected()
        {
            var origin = new float2(0.2f, 0.3f);
            var position = origin + new float2(60f / Screen1080.x, 0f);

            var deflection = TouchStickMath.Deflection(position, origin, Screen1080, 120f);

            Assert.AreEqual(0.5f, deflection.x, Tolerance);
            Assert.AreEqual(0f, deflection.y, Tolerance);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Stick_MeasuresPixelsRatherThanFractions()
        {
            var origin = new float2(0.5f, 0.5f);

            var sideways = TouchStickMath.Deflection(origin + new float2(60f / Screen1080.x, 0f),
                origin, Screen1080, 120f);
            var upwards = TouchStickMath.Deflection(origin + new float2(0f, 60f / Screen1080.y),
                origin, Screen1080, 120f);

            Assert.AreEqual(math.abs(sideways.x), math.abs(upwards.y), Tolerance,
                "the same physical thumb travel must deflect the stick equally on both axes");
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Stick_BeyondItsTravelIsClampedToTheRim()
        {
            var origin = new float2(0.5f, 0.5f);
            var position = origin + new float2(600f / Screen1080.x, 600f / Screen1080.y);

            var deflection = TouchStickMath.Deflection(position, origin, Screen1080, 120f);

            Assert.AreEqual(1f, math.length(deflection), Tolerance);
            Assert.AreEqual(deflection.x, deflection.y, Tolerance, "clamping must not turn the stick");
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Stick_ADegenerateTravelStillProducesAFiniteDeflection()
        {
            var deflection = TouchStickMath.Deflection(new float2(0.6f, 0.5f), new float2(0.5f, 0.5f),
                Screen1080, 0f);

            Assert.AreEqual(1f, math.length(deflection), Tolerance);
        }

        #endregion

        #region AvatarInput

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void AvatarInput_DashDirectionPointsAtTheCursor()
        {
            var input = AvatarInput.FromTarget(new float2(3f, 4f), true);

            AssertClose(new float2(0.6f, 0.8f), input.GetDashDirection(float2.zero));
        }

        // Zero rather than an invented direction: AvatarController reads its own facing angle for this
        // case, which is what makes a dash with the cursor already reached go somewhere sensible.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void AvatarInput_DashDirectionIsZeroOnTheCursor()
        {
            var position = new float2(2f, -1f);
            var input = AvatarInput.FromTarget(position, true);

            AssertClose(float2.zero, input.GetDashDirection(position));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void AvatarInput_DirectionModeDashesAlongTheDirection()
        {
            var input = AvatarInput.FromDirection(new float2(0f, 1f), true);

            AssertClose(new float2(0f, 1f), input.GetDashDirection(new float2(5f, 5f)));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void AvatarInput_WithoutDashKeepsMovement()
        {
            var input = AvatarInput.FromTarget(new float2(1f, 1f), true).WithoutDash();

            Assert.IsTrue(input.HasTarget);
            Assert.IsFalse(input.DashPressed);
            AssertClose(new float2(1f, 1f), input.Target);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ControlSample_HasInputIgnoresAnIdleDevice()
        {
            Assert.IsFalse(ControlSample.None.HasInput);
            Assert.IsFalse(ControlSample.Idle(ControlMode.Direction).HasInput);
            Assert.IsFalse(ControlSample.Idle(ControlMode.Direction, true).HasInput,
                "a dash alone must not take the lead");
            Assert.IsTrue(ControlSample.FromDirection(new float2(1f, 0f)).HasInput);
            Assert.IsFalse(ControlSample.FromDelta(float2.zero).HasInput);
        }

        // The distinction ControlService.HoldCursor rests on: a measured Absolute zero is the camera's
        // centre, an idle one is "nothing was read". Conflating them teleported the cursor to the middle
        // of the screen the moment the hold button came up.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ControlSample_IdleCarriesNoPayload()
        {
            Assert.IsFalse(ControlSample.None.HasPayload, "nothing was read at all");
            Assert.IsFalse(ControlSample.Idle(ControlMode.Absolute).HasPayload);
            Assert.IsFalse(ControlSample.Idle(ControlMode.Absolute, true).HasPayload, "a dash is not a payload");

            Assert.IsTrue(ControlSample.FromAbsolute(float2.zero).HasPayload, "the centre is a real position");
            Assert.IsTrue(ControlSample.FromDelta(float2.zero).HasPayload);
            Assert.IsTrue(ControlSample.FromDirection(float2.zero).HasPayload);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ControlSample_IdleStaysValid()
        {
            Assert.IsTrue(ControlSample.Idle(ControlMode.Relative).Valid, "the device answered");
            Assert.IsFalse(ControlSample.None.Valid);
        }

        #endregion
    }
}