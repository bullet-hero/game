using NUnit.Framework;
using Unity.Mathematics;
using UnityEngine;

namespace BH.Shared.Tests
{
    public class BHMathTests
    {
        private const float Epsilon = 1e-4f;

        // ==================== RotateVector / GetVector ====================

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void RotateVector_Float2_QuarterTurn_RotatesCounterClockwise()
        {
            var result = new float2(1f, 0f).RotateVector(math.PI / 2f);
            Assert.Less(math.distance(result, new float2(0f, 1f)), Epsilon);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void RotateVector_Float2_FullTurn_ReturnsToOriginal()
        {
            var original = new float2(3f, 4f);
            var result = original.RotateVector(math.PI2);
            Assert.Less(math.distance(result, original), Epsilon);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void RotateVectorFast_MatchesRotateVector_ForSameAngle()
        {
            const float angle = 0.73f;
            math.sincos(angle, out var sin, out var cos);

            var expected = new float2(1f, 2f).RotateVector(angle);
            var actual = new float2(1f, 2f).RotateVectorFast(sin, cos);

            Assert.Less(math.distance(expected, actual), Epsilon);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void RotateVector_RefFloats_MatchesFloat2Overload()
        {
            var expected = new float2(5f, -2f).RotateVector(1.2f);

            float x = 5f, y = -2f;
            BHMath.RotateVector(ref x, ref y, 1.2f);

            Assert.Less(math.distance(expected, new float2(x, y)), Epsilon);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void RotateVector_XY_ReturnsVector2MatchingFloat2Overload()
        {
            var expected = new float2(2f, 3f).RotateVector(0.5f);
            var actual = BHMath.RotateVector(2f, 3f, 0.5f);

            Assert.AreEqual(expected.x, actual.x, Epsilon);
            Assert.AreEqual(expected.y, actual.y, Epsilon);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void GetVector_ZeroRadians_ReturnsUnitX()
        {
            var result = BHMath.GetVector(0f);
            Assert.Less(math.distance(result, new float2(1f, 0f)), Epsilon);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void GetVector_HalfPi_ReturnsUnitY()
        {
            var result = BHMath.GetVector(BHMath.HalfPI);
            Assert.Less(math.distance(result, new float2(0f, 1f)), Epsilon);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void GetVectorFast_MatchesGetVector_ForSameAngle()
        {
            const float angle = 1.1f;
            math.sincos(angle, out var sin, out var cos);

            var expected = BHMath.GetVector(angle);
            var actual = BHMath.GetVectorFast(sin, cos);

            Assert.Less(math.distance(expected, actual), Epsilon);
        }

        // ==================== Repeat / PingPong ====================

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Repeat_ValueWithinRange_ReturnsUnchanged()
        {
            Assert.AreEqual(3f, BHMath.Repeat(3f, 5f), Epsilon);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Repeat_ValueAboveRange_WrapsAround()
        {
            Assert.AreEqual(1f, BHMath.Repeat(6f, 5f), Epsilon);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Repeat_NegativeValue_WrapsIntoPositiveRange()
        {
            Assert.AreEqual(3f, BHMath.Repeat(-2f, 5f), Epsilon);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Repeat_ExactMultipleOfLength_ReturnsZero()
        {
            Assert.AreEqual(0f, BHMath.Repeat(10f, 5f), Epsilon);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void PingPong_WithinFirstLeg_IncreasesLinearly()
        {
            Assert.AreEqual(2f, BHMath.PingPong(2f, 5f), Epsilon);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void PingPong_PastLength_BouncesBack()
        {
            // length=5, t=7 -> should be as far past 5 as 2, so 5-2=3
            Assert.AreEqual(3f, BHMath.PingPong(7f, 5f), Epsilon);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void PingPong_AtLength_ReturnsLength()
        {
            Assert.AreEqual(5f, BHMath.PingPong(5f, 5f), Epsilon);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void PingPong01_BehavesLikePingPongWithLengthOne()
        {
            Assert.AreEqual(BHMath.PingPong(0.7f, 1f), BHMath.PingPong01(0.7f), Epsilon);
            Assert.AreEqual(BHMath.PingPong(1.3f, 1f), BHMath.PingPong01(1.3f), Epsilon);
        }

        // ==================== Clamp01 ====================

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Clamp01_Float_ClampsBothBounds()
        {
            Assert.AreEqual(0f, BHMath.Clamp01(-1f));
            Assert.AreEqual(1f, BHMath.Clamp01(2f));
            Assert.AreEqual(0.5f, BHMath.Clamp01(0.5f));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Clamp01_Float2_ClampsPerComponent()
        {
            var result = BHMath.Clamp01(new float2(-1f, 2f));
            Assert.AreEqual(new float2(0f, 1f), result);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Clamp01_Float3_ClampsPerComponent()
        {
            var result = BHMath.Clamp01(new float3(-1f, 0.3f, 2f));
            Assert.AreEqual(new float3(0f, 0.3f, 1f), result);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Clamp01_Float4_ClampsPerComponent()
        {
            var result = BHMath.Clamp01(new float4(-1f, 0.3f, 2f, 0.9f));
            Assert.AreEqual(new float4(0f, 0.3f, 1f, 0.9f), result);
        }

        // ==================== Approximately ====================

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Approximately_Float_IdenticalValues_ReturnsTrue()
        {
            Assert.IsTrue(BHMath.Approximately(1f, 1f));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Approximately_Float_TinyDifference_ReturnsTrue()
        {
            Assert.IsTrue(BHMath.Approximately(1f, 1f + 1e-8f));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Approximately_Float_LargeDifference_ReturnsFalse()
        {
            Assert.IsFalse(BHMath.Approximately(1f, 1.1f));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Approximately_Float2_ComponentWise()
        {
            Assert.IsTrue(BHMath.Approximately(new float2(1f, 2f), new float2(1f, 2f)));
            Assert.IsFalse(BHMath.Approximately(new float2(1f, 2f), new float2(1f, 2.5f)));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Approximately_Float3_ComponentWise()
        {
            Assert.IsTrue(BHMath.Approximately(new float3(1f, 2f, 3f), new float3(1f, 2f, 3f)));
            Assert.IsFalse(BHMath.Approximately(new float3(1f, 2f, 3f), new float3(1f, 2f, 3.5f)));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Approximately_Float4_ComponentWise()
        {
            Assert.IsTrue(BHMath.Approximately(new float4(1f, 2f, 3f, 4f), new float4(1f, 2f, 3f, 4f)));
            Assert.IsFalse(BHMath.Approximately(new float4(1f, 2f, 3f, 4f), new float4(1f, 2f, 3f, 4.5f)));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Approximately_Float_WithExplicitEpsilon_RespectsIt()
        {
            Assert.IsTrue(BHMath.Approximately(1f, 1.05f, 0.1f));
            Assert.IsFalse(BHMath.Approximately(1f, 1.2f, 0.1f));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Approximately_Float2_WithScalarEpsilon()
        {
            Assert.IsTrue(BHMath.Approximately(new float2(1f, 1f), new float2(1.05f, 1.05f), 0.1f));
            Assert.IsFalse(BHMath.Approximately(new float2(1f, 1f), new float2(1.2f, 1.05f), 0.1f));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Approximately_Float2_WithPerAxisEpsilon()
        {
            // x tolerant, y strict.
            Assert.IsTrue(BHMath.Approximately(new float2(1f, 1f), new float2(1.4f, 1f), new float2(0.5f, 0.01f)));
            Assert.IsFalse(BHMath.Approximately(new float2(1f, 1f), new float2(1f, 1.4f), new float2(0.5f, 0.01f)));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Approximately_Float3_WithScalarEpsilon()
        {
            Assert.IsTrue(BHMath.Approximately(new float3(1f, 1f, 1f), new float3(1.05f, 1.05f, 1.05f), 0.1f));
            Assert.IsFalse(BHMath.Approximately(new float3(1f, 1f, 1f), new float3(1.2f, 1.05f, 1.05f), 0.1f));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Approximately_Float3_WithPerAxisEpsilon()
        {
            Assert.IsTrue(BHMath.Approximately(new float3(1f, 1f, 1f), new float3(1.4f, 1f, 1f),
                new float3(0.5f, 0.01f, 0.01f)));
            Assert.IsFalse(BHMath.Approximately(new float3(1f, 1f, 1f), new float3(1f, 1.4f, 1f),
                new float3(0.5f, 0.01f, 0.01f)));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Approximately_Float4_WithScalarEpsilon()
        {
            Assert.IsTrue(
                BHMath.Approximately(new float4(1f, 1f, 1f, 1f), new float4(1.05f, 1.05f, 1.05f, 1.05f), 0.1f));
            Assert.IsFalse(
                BHMath.Approximately(new float4(1f, 1f, 1f, 1f), new float4(1.2f, 1.05f, 1.05f, 1.05f), 0.1f));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Approximately_Float4_WithPerAxisEpsilon()
        {
            Assert.IsTrue(BHMath.Approximately(new float4(1f, 1f, 1f, 1f), new float4(1.4f, 1f, 1f, 1f),
                new float4(0.5f, 0.01f, 0.01f, 0.01f)));
            Assert.IsFalse(BHMath.Approximately(new float4(1f, 1f, 1f, 1f), new float4(1f, 1.4f, 1f, 1f),
                new float4(0.5f, 0.01f, 0.01f, 0.01f)));
        }

        // ==================== Step / ClampStep ====================

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Step_RoundsDownToNearestStepMultiple()
        {
            Assert.AreEqual(4f, BHMath.Step(4.9f, 2f), Epsilon);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Step_ExactMultiple_ReturnsUnchanged()
        {
            Assert.AreEqual(6f, BHMath.Step(6f, 2f), Epsilon);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ClampStep_SteppedValueOutsideBounds_GetsClamped()
        {
            Assert.AreEqual(10f, BHMath.ClampStep(15f, 0f, 10f, 2f), Epsilon);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ClampStep_SteppedValueWithinBounds_AppliesStepOnly()
        {
            Assert.AreEqual(4f, BHMath.ClampStep(5.9f, 0f, 10f, 2f), Epsilon);
        }

        [TestCase(0f)]
        [TestCase(-1f)]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Step_NonPositiveStep_ReturnsValueUntouched(float step)
        {
            Assert.AreEqual(4.9f, BHMath.Step(4.9f, step), Epsilon);
        }

        [TestCase(0f)]
        [TestCase(-1f)]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ClampStep_NonPositiveStep_OnlyClamps(float step)
        {
            Assert.AreEqual(5.9f, BHMath.ClampStep(5.9f, 0f, 10f, step), Epsilon);
            Assert.AreEqual(10f, BHMath.ClampStep(15f, 0f, 10f, step), Epsilon);
        }

        // ==================== PointInCircle ====================

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void PointInCircle_AngleZero_MovesAlongPositiveX()
        {
            var point = BHMath.PointInCircle(0f, 0f, 5f, 0f);
            Assert.AreEqual(5f, point.x, Epsilon);
            Assert.AreEqual(0f, point.y, Epsilon);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void PointInCircle_AngleHalfPi_MovesAlongPositiveY()
        {
            var point = BHMath.PointInCircle(1f, 1f, 2f, BHMath.HalfPI);
            Assert.AreEqual(1f, point.x, Epsilon);
            Assert.AreEqual(3f, point.y, Epsilon);
        }

        // ==================== Redistribute ====================

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Redistribute_Float_MapsLinearly()
        {
            Assert.AreEqual(50f, BHMath.Remap(5f, 0f, 10f, 0f, 100f), Epsilon);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Redistribute_Float_AtSourceBounds_MapsToDestBounds()
        {
            Assert.AreEqual(-5f, BHMath.Remap(0f, 0f, 10f, -5f, 5f), Epsilon);
            Assert.AreEqual(5f, BHMath.Remap(10f, 0f, 10f, -5f, 5f), Epsilon);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Redistribute_Float2_MapsEachAxisIndependently()
        {
            var result = BHMath.Remap(new float2(5f, 2f), float2.zero, new float2(10f, 4f), float2.zero,
                new float2(100f, 10f));
            Assert.AreEqual(new float2(50f, 5f), result);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Redistribute_m11_01_MapsRange()
        {
            Assert.AreEqual(0f, BHMath.Remap_m11_01(-1f), Epsilon);
            Assert.AreEqual(0.5f, BHMath.Remap_m11_01(0f), Epsilon);
            Assert.AreEqual(1f, BHMath.Remap_m11_01(1f), Epsilon);
        }

        // ==================== GetAngleZ / RotateX/Y/Z ====================

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void RotateZ_MatchesUnityQuaternionAngleAxis()
        {
            const float angleRad = 0.9f;
            var expected = Quaternion.AngleAxis(angleRad * Mathf.Rad2Deg, Vector3.forward);
            var actual = BHMath.RotateZ(angleRad);

            Assert.Less(Quaternion.Angle(expected, actual), 0.1f);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void RotateX_MatchesUnityQuaternionAngleAxis()
        {
            const float angleRad = 0.6f;
            var expected = Quaternion.AngleAxis(angleRad * Mathf.Rad2Deg, Vector3.right);
            var actual = BHMath.RotateX(angleRad);

            Assert.Less(Quaternion.Angle(expected, actual), 0.1f);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void RotateY_MatchesUnityQuaternionAngleAxis()
        {
            const float angleRad = 0.6f;
            var expected = Quaternion.AngleAxis(angleRad * Mathf.Rad2Deg, Vector3.up);
            var actual = BHMath.RotateY(angleRad);

            Assert.Less(Quaternion.Angle(expected, actual), 0.1f);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void GetAngleZ_Quaternion_RecoversRotateZAngle()
        {
            const float angleRad = 1.234f;
            var q = BHMath.RotateZ(angleRad);

            Assert.AreEqual(angleRad, BHMath.GetAngleZ(q), 1e-3f);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void GetAngleZ_QuaternionMathematics_MatchesUnityQuaternionOverload()
        {
            const float angleRad = 0.42f;
            var unityQ = BHMath.RotateZ(angleRad);
            var mathQ = new quaternion(unityQ.x, unityQ.y, unityQ.z, unityQ.w);

            Assert.AreEqual(BHMath.GetAngleZ(unityQ), BHMath.GetAngleZ(mathQ), 1e-4f);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void GetAngleZ_Components_MatchesQuaternionOverload()
        {
            const float angleRad = 0.77f;
            var q = BHMath.RotateZ(angleRad);

            Assert.AreEqual(BHMath.GetAngleZ(q), BHMath.GetAngleZ(q.x, q.y, q.z, q.w), 1e-4f);
        }

        // ==================== MoveTowards ====================

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void MoveTowards_Float_StepSmallerThanDistance_MovesByMaxDelta()
        {
            Assert.AreEqual(3f, BHMath.MoveTowards(0f, 10f, 3f), Epsilon);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void MoveTowards_Float_StepLargerThanDistance_SnapsToTarget()
        {
            Assert.AreEqual(10f, BHMath.MoveTowards(0f, 10f, 50f), Epsilon);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void MoveTowards_Float_ZeroMaxDelta_DoesNotMove()
        {
            Assert.AreEqual(0f, BHMath.MoveTowards(0f, 10f, 0f), Epsilon);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void MoveTowards_Float2_MovesTowardTargetByMaxDistance()
        {
            var result = BHMath.MoveTowards(float2.zero, new float2(10f, 0f), 4f);
            Assert.AreEqual(new float2(4f, 0f), result);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void MoveTowards_Float2_ReachesExactTargetWhenCloseEnough()
        {
            var result = BHMath.MoveTowards(new float2(9f, 0f), new float2(10f, 0f), 5f);
            Assert.AreEqual(new float2(10f, 0f), result);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void MoveTowards_Float3_MovesTowardTargetByMaxDistance()
        {
            var result = BHMath.MoveTowards(float3.zero, new float3(10f, 0f, 0f), 4f);
            Assert.AreEqual(new float3(4f, 0f, 0f), result);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void MoveTowards_Float4_MovesTowardTargetByMaxDistance()
        {
            var result = BHMath.MoveTowards(float4.zero, new float4(10f, 0f, 0f, 0f), 4f);
            Assert.AreEqual(new float4(4f, 0f, 0f, 0f), result);
        }

        // ==================== LerpRadians / LerpDegrees ====================

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void LerpRadians_ShortestPathForward_CrossingZero()
        {
            // 350deg -> 10deg should move forward through 360/0, not backward through 180.
            var a = math.radians(350f);
            var b = math.radians(10f);

            var result = BHMath.LerpRadians(a, b, 1f);
            var resultDeg = math.degrees(result);

            // Normalize to [0, 360) for comparison.
            resultDeg = ((resultDeg % 360f) + 360f) % 360f;
            Assert.AreEqual(10f, resultDeg, 0.1f);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void LerpRadians_AtTZero_ReturnsA()
        {
            var a = math.radians(30f);
            var b = math.radians(200f);
            Assert.AreEqual(a, BHMath.LerpRadians(a, b, 0f), 1e-3f);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void LerpDegrees_ShortestPathForward_CrossingZero()
        {
            var result = BHMath.LerpDegrees(350f, 10f, 1f);
            var normalized = ((result % 360f) + 360f) % 360f;
            Assert.AreEqual(10f, normalized, 0.1f);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void LerpDegrees_AtTZero_ReturnsA()
        {
            Assert.AreEqual(30f, BHMath.LerpDegrees(30f, 200f, 0f), 1e-3f);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void LerpDegrees_Halfway_TakesShortestDirection()
        {
            // 10 -> 350 shortest path is backward (-20), so halfway should be at 0 (=360).
            var result = BHMath.LerpDegrees(10f, 350f, 0.5f);
            var normalized = ((result % 360f) + 360f) % 360f;
            Assert.AreEqual(0f, normalized, 0.1f);
        }

        // ==================== Lerp01 ====================

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Lerp01_Float_ClampsTBelowZero()
        {
            Assert.AreEqual(0f, BHMath.Lerp01(0f, 10f, -5f), Epsilon);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Lerp01_Float_ClampsTAboveOne()
        {
            Assert.AreEqual(10f, BHMath.Lerp01(0f, 10f, 5f), Epsilon);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Lerp01_Float_InRangeT_InterpolatesNormally()
        {
            Assert.AreEqual(5f, BHMath.Lerp01(0f, 10f, 0.5f), Epsilon);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Lerp01_Float2_ClampsAndInterpolates()
        {
            Assert.AreEqual(new float2(5f, 5f), BHMath.Lerp01(float2.zero, new float2(10f, 10f), 0.5f));
            Assert.AreEqual(new float2(10f, 10f), BHMath.Lerp01(float2.zero, new float2(10f, 10f), 2f));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Lerp01_Float3_ClampsAndInterpolates()
        {
            Assert.AreEqual(new float3(5f, 5f, 5f), BHMath.Lerp01(float3.zero, new float3(10f, 10f, 10f), 0.5f));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Lerp01_Float4_ClampsAndInterpolates()
        {
            Assert.AreEqual(new float4(5f, 5f, 5f, 5f),
                BHMath.Lerp01(float4.zero, new float4(10f, 10f, 10f, 10f), 0.5f));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Lerp_Float4x4_InterpolatesEachElement()
        {
            var start = float4x4.zero;
            var end = new float4x4(2f, 2f, 2f, 2f, 2f, 2f, 2f, 2f, 2f, 2f, 2f, 2f, 2f, 2f, 2f, 2f);

            var result = BHMath.Lerp(start, end, 0.5f);

            Assert.AreEqual(1f, result.c0.x, Epsilon);
            Assert.AreEqual(1f, result.c3.w, Epsilon);
        }

        // ==================== MoveTowardsRadians/Degrees & DeltaAngle ====================

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void DeltaAngleRadians_ShortestSignedDifference_CrossingZero()
        {
            var delta = BHMath.DeltaAngleRadians(math.radians(350f), math.radians(10f));
            Assert.AreEqual(math.radians(20f), delta, 1e-3f);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void DeltaAngleDegrees_ShortestSignedDifference_CrossingZero()
        {
            var delta = BHMath.DeltaAngleDegrees(350f, 10f);
            Assert.AreEqual(20f, delta, 1e-3f);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void DeltaAngleDegrees_BackwardShortestPath_IsNegative()
        {
            var delta = BHMath.DeltaAngleDegrees(10f, 350f);
            Assert.AreEqual(-20f, delta, 1e-3f);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void MoveTowardsDegrees_WithinMaxDelta_SnapsDirectlyToTarget()
        {
            var result = BHMath.MoveTowardsDegrees(350f, 10f, 30f);
            var normalized = ((result % 360f) + 360f) % 360f;
            Assert.AreEqual(10f, normalized, 0.1f);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void MoveTowardsDegrees_BeyondMaxDelta_MovesPartway()
        {
            // Shortest path 350->10 is +20deg; with maxDelta=5 we should end up at 355.
            var result = BHMath.MoveTowardsDegrees(350f, 10f, 5f);
            var normalized = ((result % 360f) + 360f) % 360f;
            Assert.AreEqual(355f, normalized, 0.1f);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void MoveTowardsRadians_BeyondMaxDelta_MovesPartway()
        {
            var result = BHMath.MoveTowardsRadians(math.radians(350f), math.radians(10f), math.radians(5f));
            var normalized = ((math.degrees(result) % 360f) + 360f) % 360f;
            Assert.AreEqual(355f, normalized, 0.1f);
        }
    }
}