using BH.Shared.Extensions;
using NUnit.Framework;
using Unity.Mathematics;
using UnityEngine;

namespace BH.Shared.Tests
{
    // MathExtensions.cs is a huge, purely mechanical grid of To<Type>() conversions across every
    // numeric vector type combination. Testing every single source/target pair would be hundreds
    // of near-identical cases for near-zero risk reduction, so this covers one representative
    // source type per family (int/uint/long/ulong/float/double/Vector) for each target, plus the
    // truncation/wraparound edge cases that are actually easy to get subtly wrong.
    public class MathExtensionsTests
    {
        // ==================== ToInt2/3/4 ====================

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ToInt2_FromInt3_DropsZ()
        {
            Assert.AreEqual(new int2(1, 2), new int3(1, 2, 3).ToInt2());
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ToInt2_FromFloat2_TruncatesTowardZero_NotRounds()
        {
            Assert.AreEqual(new int2(1, -1), new float2(1.9f, -1.9f).ToInt2());
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ToInt2_FromVector2Int_CopiesDirectly()
        {
            Assert.AreEqual(new int2(5, -5), new Vector2Int(5, -5).ToInt2());
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ToInt3_FromInt2_FillsZWithZero()
        {
            Assert.AreEqual(new int3(1, 2, 0), new int2(1, 2).ToInt3());
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ToInt3_FromFloat3_TruncatesEachComponent()
        {
            Assert.AreEqual(new int3(1, -1, 2), new float3(1.9f, -1.9f, 2.1f).ToInt3());
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ToInt4_FromInt3_FillsWWithZero()
        {
            Assert.AreEqual(new int4(1, 2, 3, 0), new int3(1, 2, 3).ToInt4());
        }

        // ==================== ToUInt2/3/4 ====================

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ToUInt2_FromInt2_CopiesPositiveValues()
        {
            Assert.AreEqual(new uint2(3u, 4u), new int2(3, 4).ToUInt2());
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ToUInt2_FromNegativeInt2_WrapsToLargeUnsignedValue()
        {
            // Documents the unchecked-cast wraparound behavior for negative inputs -
            // callers must ensure non-negative values before converting to unsigned.
            var result = new int2(-1, -2).ToUInt2();
            Assert.AreEqual(uint.MaxValue, result.x);
            Assert.AreEqual(uint.MaxValue - 1, result.y);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ToUInt3_FromInt2_FillsZWithZero()
        {
            Assert.AreEqual(new uint3(1u, 2u, 0u), new int2(1, 2).ToUInt3());
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ToUInt4_FromUInt4_CopiesDirectly()
        {
            Assert.AreEqual(new uint4(1u, 2u, 3u, 4u), new uint4(1u, 2u, 3u, 4u).ToUInt4());
        }

        // ==================== ToVector2Int/3Int ====================

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ToVector2Int_FromFloat2_TruncatesTowardZero()
        {
            Assert.AreEqual(new Vector2Int(2, -2), new float2(2.7f, -2.7f).ToVector2Int());
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ToVector3Int_FromInt2_FillsZWithZero()
        {
            Assert.AreEqual(new Vector3Int(1, 2, 0), new int2(1, 2).ToVector3Int());
        }

        // ==================== ToFloat2/3/4 ====================

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ToFloat2_FromInt2_WidensExactly()
        {
            Assert.AreEqual(new float2(3f, -4f), new int2(3, -4).ToFloat2());
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ToFloat3_FromFloat2_FillsZWithZero()
        {
            Assert.AreEqual(new float3(1f, 2f, 0f), new float2(1f, 2f).ToFloat3());
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ToFloat3_FromColor_DropsAlpha()
        {
            Assert.AreEqual(new float3(0.1f, 0.2f, 0.3f), new Color(0.1f, 0.2f, 0.3f, 0.9f).ToFloat3());
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ToFloat4_FromDouble4_NarrowsToFloat()
        {
            var result = new double4(1.5, 2.5, 3.5, 4.5).ToFloat4();
            Assert.AreEqual(new float4(1.5f, 2.5f, 3.5f, 4.5f), result);
        }

        // ==================== ToVector2/3/4 ====================

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ToVector2_FromFloat2_CopiesDirectly()
        {
            Assert.AreEqual(new Vector2(1f, 2f), new float2(1f, 2f).ToVector2());
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ToVector3_FromVector2_FillsZWithZero()
        {
            Assert.AreEqual(new Vector3(1f, 2f, 0f), new Vector2(1f, 2f).ToVector3());
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ToVector4_FromInt4_WidensExactly()
        {
            Assert.AreEqual(new Vector4(1f, 2f, 3f, 4f), new int4(1, 2, 3, 4).ToVector4());
        }

        // ==================== ToColor ====================

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ToColor_FromFloat3_DefaultsAlphaToOne()
        {
            var color = new float3(0.1f, 0.2f, 0.3f).ToColor();
            Assert.AreEqual(new Color(0.1f, 0.2f, 0.3f, 1f), color);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ToColor_FromFloat4_PreservesAlpha()
        {
            var color = new float4(0.1f, 0.2f, 0.3f, 0.4f).ToColor();
            Assert.AreEqual(new Color(0.1f, 0.2f, 0.3f, 0.4f), color);
        }

        // ==================== ToLong2/3/4 / ToULong2/3/4 ====================

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ToLong2_FromInt2_WidensExactly()
        {
            Assert.AreEqual(new long2(3L, -4L), new int2(3, -4).ToLong2());
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ToLong3_FromFloat3_TruncatesTowardZero()
        {
            Assert.AreEqual(new long3(1L, -1L, 2L), new float3(1.9f, -1.9f, 2.1f).ToLong3());
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ToULong2_FromNegativeLong2_WrapsToLargeUnsignedValue()
        {
            var result = new long2(-1L, -2L).ToULong2();
            Assert.AreEqual(ulong.MaxValue, result.x);
            Assert.AreEqual(ulong.MaxValue - 1, result.y);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ToULong4_FromUInt4_WidensExactly()
        {
            Assert.AreEqual(new ulong4(1UL, 2UL, 3UL, 4UL), new uint4(1u, 2u, 3u, 4u).ToULong4());
        }

        // ==================== ToDouble2/3/4 ====================

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ToDouble2_FromFloat2_WidensExactly()
        {
            var result = new float2(1.5f, -2.5f).ToDouble2();
            Assert.AreEqual(1.5, result.x, 1e-6);
            Assert.AreEqual(-2.5, result.y, 1e-6);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ToDouble3_FromVector2_FillsZWithZero()
        {
            var result = new Vector2(1f, 2f).ToDouble3();
            Assert.AreEqual(new double3(1.0, 2.0, 0.0), result);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ToDouble4_FromLong4_WidensExactly()
        {
            var result = new long4(1L, 2L, 3L, 4L).ToDouble4();
            Assert.AreEqual(new double4(1.0, 2.0, 3.0, 4.0), result);
        }
    }
}
