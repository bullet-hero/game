using BH.Shared.Spatial;
using NUnit.Framework;
using Unity.Mathematics;
using AssertionException = UnityEngine.Assertions.AssertionException;

namespace BH.Shared.Tests
{
    public class SpatialHash32Tests
    {
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Constructor_StoresData()
        {
            var hash = new SpatialHash32(42u);
            Assert.AreEqual(42u, hash.Data);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Equals_SameData_ReturnsTrue()
        {
            var a = new SpatialHash32(7u);
            var b = new SpatialHash32(7u);
            Assert.IsTrue(a.Equals(b));
            Assert.IsTrue(a.Equals((object)b));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Equals_DifferentData_ReturnsFalse()
        {
            var a = new SpatialHash32(7u);
            var b = new SpatialHash32(8u);
            Assert.IsFalse(a.Equals(b));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Equals_NonMatchingType_ReturnsFalse()
        {
            var a = new SpatialHash32(7u);
            Assert.IsFalse(a.Equals("not a hash"));
            Assert.IsFalse(a.Equals(null));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void GetHashCode_EqualInstances_ProduceSameHashCode()
        {
            var a = new SpatialHash32(123u);
            var b = new SpatialHash32(123u);
            Assert.AreEqual(a.GetHashCode(), b.GetHashCode());
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Data_Setter_UpdatesValue()
        {
            var hash = new SpatialHash32(1u) { Data = 99u };
            Assert.AreEqual(99u, hash.Data);
        }
    }

    public class SpatialHash64Tests
    {
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Constructor_StoresData()
        {
            var hash = new SpatialHash64(42UL);
            Assert.AreEqual(42UL, hash.Data);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Equals_SameData_ReturnsTrue()
        {
            var a = new SpatialHash64(7UL);
            var b = new SpatialHash64(7UL);
            Assert.IsTrue(a.Equals(b));
            Assert.IsTrue(a.Equals((object)b));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Equals_DifferentData_ReturnsFalse()
        {
            var a = new SpatialHash64(7UL);
            var b = new SpatialHash64(8UL);
            Assert.IsFalse(a.Equals(b));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Equals_NonMatchingType_ReturnsFalse()
        {
            var a = new SpatialHash64(7UL);
            Assert.IsFalse(a.Equals("not a hash"));
            Assert.IsFalse(a.Equals(null));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void GetHashCode_EqualInstances_ProduceSameHashCode()
        {
            // Distinguishes 64-bit values that collapse to the same int if truncated naively.
            var a = new SpatialHash64(1UL << 40);
            var b = new SpatialHash64(1UL << 40);
            Assert.AreEqual(a.GetHashCode(), b.GetHashCode());
        }
    }

    public class SpatialUtilsTests
    {
        // ==================== WorldToCell32 (float) ====================

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void WorldToCell32_Float_BasicConversion()
        {
            var cell = SpatialUtils.WorldToCell32(5f, 0f, 1f);
            Assert.AreEqual(5u, cell);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void WorldToCell32_Float_NonUnitCellSize()
        {
            // worldAxis=10, worldMin=0, cellSize=4 => invCellSize=0.25 => cell=2
            var cell = SpatialUtils.WorldToCell32(10f, 0f, 0.25f);
            Assert.AreEqual(2u, cell);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void WorldToCell32_Float_BelowWorldMin_Throws()
        {
            Assert.Throws<AssertionException>(() => SpatialUtils.WorldToCell32(-1f, 0f, 1f));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void WorldToCell32_Float_ExactlyAtMin_ReturnsZero()
        {
            var cell = SpatialUtils.WorldToCell32(0f, 0f, 1f);
            Assert.AreEqual(0u, cell);
        }

        // ==================== WorldToCell32 (float2/3/4) ====================

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void WorldToCell32_Float2_BasicConversion()
        {
            var cell = SpatialUtils.WorldToCell32(new float2(5f, 10f), float2.zero, new float2(1f, 1f));
            Assert.AreEqual(new uint2(5u, 10u), cell);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void WorldToCell32_Float2_OneComponentBelowMin_Throws()
        {
            // Only y is out of range - math.all must catch a single bad component.
            Assert.Throws<AssertionException>(() =>
                SpatialUtils.WorldToCell32(new float2(5f, -1f), float2.zero, new float2(1f, 1f)));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void WorldToCell32_Float3_BasicConversion()
        {
            var cell = SpatialUtils.WorldToCell32(new float3(1f, 2f, 3f), float3.zero, new float3(1f, 1f, 1f));
            Assert.AreEqual(new uint3(1u, 2u, 3u), cell);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void WorldToCell32_Float4_BasicConversion()
        {
            var cell = SpatialUtils.WorldToCell32(new float4(1f, 2f, 3f, 4f), float4.zero, new float4(1f, 1f, 1f, 1f));
            Assert.AreEqual(new uint4(1u, 2u, 3u, 4u), cell);
        }

        // ==================== WorldToCell64 (double) ====================

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void WorldToCell64_Double_BasicConversion()
        {
            var cell = SpatialUtils.WorldToCell64(5.0, 0.0, 1.0);
            Assert.AreEqual(5UL, cell);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void WorldToCell64_Double_BelowWorldMin_Throws()
        {
            Assert.Throws<AssertionException>(() => SpatialUtils.WorldToCell64(-1.0, 0.0, 1.0));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void WorldToCell64_Double2_OneComponentBelowMin_Throws()
        {
            Assert.Throws<AssertionException>(() =>
                SpatialUtils.WorldToCell64(new double2(5.0, -1.0), double2.zero, new double2(1.0, 1.0)));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void WorldToCell64_Double3_BasicConversion()
        {
            var cell = SpatialUtils.WorldToCell64(new double3(1.0, 2.0, 3.0), double3.zero, new double3(1.0, 1.0, 1.0));
            Assert.AreEqual(new ulong3(1UL, 2UL, 3UL), cell);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void WorldToCell64_Double4_BasicConversion()
        {
            var cell = SpatialUtils.WorldToCell64(new double4(1.0, 2.0, 3.0, 4.0), double4.zero, new double4(1.0, 1.0, 1.0, 1.0));
            Assert.AreEqual(new ulong4(1UL, 2UL, 3UL, 4UL), cell);
        }
    }

    public class VoxelSpace2_32Tests
    {
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Constructor_ComputesInvCellSizeMinAndSpace()
        {
            var space = new VoxelSpace2_32(new float2(2f, 2f), float2.zero, new float2(10f, 10f));
            Assert.AreEqual(new float2(0.5f, 0.5f), space.InvCellSize);
            Assert.AreEqual(float2.zero, space.Min);
            Assert.AreEqual(new uint2(5u, 5u), space.Space);
            Assert.AreEqual(25u, space.SpaceCount);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Constructor_NonExactDivision_RoundsUpViaCeil()
        {
            // (10-0)/3 = 3.33.. -> ceil -> 4
            var space = new VoxelSpace2_32(new float2(3f, 3f), float2.zero, new float2(10f, 10f));
            Assert.AreEqual(new uint2(4u, 4u), space.Space);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Constructor_ZeroCellSize_Throws()
        {
            Assert.Throws<AssertionException>(() =>
                new VoxelSpace2_32(new float2(0f, 1f), float2.zero, new float2(10f, 10f)));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Constructor_NegativeCellSize_Throws()
        {
            Assert.Throws<AssertionException>(() =>
                new VoxelSpace2_32(new float2(-1f, 1f), float2.zero, new float2(10f, 10f)));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Constructor_MaxBelowMin_NegativeSize_Throws()
        {
            Assert.Throws<AssertionException>(() =>
                new VoxelSpace2_32(new float2(1f, 1f), new float2(10f, 10f), float2.zero));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Constructor_SpaceCountOverflow_Throws()
        {
            // 70000 * 70000 ~= 4.9e9 > uint.MaxValue (~4.29e9)
            Assert.Throws<AssertionException>(() =>
                new VoxelSpace2_32(new float2(1f, 1f), float2.zero, new float2(70000f, 70000f)));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void IndexCellHash_MatchesRowMajorFormula()
        {
            var space = new VoxelSpace2_32(new float2(1f, 1f), float2.zero, new float2(10f, 10f));
            var hash = space.IndexCellHash(new uint2(3u, 2u));
            Assert.AreEqual(2u * space.Space.x + 3u, hash.Data);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void IndexPointHash_ValidPoint_MatchesIndexCellHash()
        {
            var space = new VoxelSpace2_32(new float2(1f, 1f), float2.zero, new float2(10f, 10f));
            var pointHash = space.IndexPointHash(new float2(3f, 2f));
            var cellHash = space.IndexCellHash(new uint2(3u, 2u));
            Assert.AreEqual(cellHash, pointHash);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void IndexPointHash_OutOfBoundsPoint_Throws()
        {
            var space = new VoxelSpace2_32(new float2(1f, 1f), float2.zero, new float2(10f, 10f));
            Assert.Throws<AssertionException>(() => space.IndexPointHash(new float2(100f, 100f)));
        }
    }

    public class VoxelSpace2_64Tests
    {
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Constructor_ComputesInvCellSizeMinAndSpace()
        {
            var space = new VoxelSpace2_64(new double2(2.0, 2.0), double2.zero, new double2(10.0, 10.0));
            Assert.AreEqual(new double2(0.5, 0.5), space.InvCellSize);
            Assert.AreEqual(new ulong2(5UL, 5UL), space.Space);
            Assert.AreEqual(25UL, space.SpaceCount);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Constructor_ZeroCellSize_Throws()
        {
            Assert.Throws<AssertionException>(() =>
                new VoxelSpace2_64(new double2(0.0, 1.0), double2.zero, new double2(10.0, 10.0)));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Constructor_SpaceCountOverflow_Throws()
        {
            // Each axis stays comfortably inside ulong range, but the product doesn't:
            // huge^2 = 2.5e19 > ulong.MaxValue (~1.8446744e19).
            const double huge = 5_000_000_000.0;
            Assert.Throws<AssertionException>(() =>
                new VoxelSpace2_64(new double2(1.0, 1.0), double2.zero, new double2(huge, huge)));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Constructor_ZeroSpaceDimension_SkipsOverflowCheck_DoesNotThrow()
        {
            // Space.x == 0 makes SpaceCount 0 regardless of the other axis - the ctor
            // must not divide by Space.y in this case.
            Assert.DoesNotThrow(() =>
                new VoxelSpace2_64(new double2(1.0, 1.0), double2.zero, new double2(0.0, 10.0)));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void IndexCellHash_MatchesRowMajorFormula()
        {
            var space = new VoxelSpace2_64(new double2(1.0, 1.0), double2.zero, new double2(10.0, 10.0));
            var hash = space.IndexCellHash(new ulong2(3UL, 2UL));
            Assert.AreEqual(2UL * space.Space.x + 3UL, hash.Data);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void IndexPointHash_OutOfBoundsPoint_Throws()
        {
            var space = new VoxelSpace2_64(new double2(1.0, 1.0), double2.zero, new double2(10.0, 10.0));
            Assert.Throws<AssertionException>(() => space.IndexPointHash(new double2(100.0, 100.0)));
        }
    }

    public class VoxelSpace3_32Tests
    {
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Constructor_ComputesSpaceAndSpaceCount()
        {
            var space = new VoxelSpace3_32(new float3(1f, 1f, 1f), float3.zero, new float3(2f, 3f, 4f));
            Assert.AreEqual(new uint3(2u, 3u, 4u), space.Space);
            Assert.AreEqual(24u, space.SpaceCount);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Constructor_ZeroCellSize_Throws()
        {
            Assert.Throws<AssertionException>(() =>
                new VoxelSpace3_32(new float3(0f, 1f, 1f), float3.zero, new float3(10f, 10f, 10f)));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Constructor_SpaceCountOverflow_Throws()
        {
            // 2000^3 = 8e9 > uint.MaxValue
            Assert.Throws<AssertionException>(() =>
                new VoxelSpace3_32(new float3(1f, 1f, 1f), float3.zero, new float3(2000f, 2000f, 2000f)));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Constructor_ZeroDepth_SkipsOverflowCheck_DoesNotThrow()
        {
            Assert.DoesNotThrow(() =>
                new VoxelSpace3_32(new float3(1f, 1f, 1f), float3.zero, new float3(10f, 10f, 0f)));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void IndexCellHash_MatchesRowMajorFormula()
        {
            var space = new VoxelSpace3_32(new float3(1f, 1f, 1f), float3.zero, new float3(5f, 5f, 5f));
            var hash = space.IndexCellHash(new uint3(1u, 2u, 3u));
            var expected = 3u * space.Space.x * space.Space.y + 2u * space.Space.x + 1u;
            Assert.AreEqual(expected, hash.Data);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void IndexPointHash_OutOfBoundsPoint_Throws()
        {
            var space = new VoxelSpace3_32(new float3(1f, 1f, 1f), float3.zero, new float3(5f, 5f, 5f));
            Assert.Throws<AssertionException>(() => space.IndexPointHash(new float3(50f, 50f, 50f)));
        }
    }

    public class VoxelSpace3_64Tests
    {
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Constructor_ComputesSpaceAndSpaceCount()
        {
            var space = new VoxelSpace3_64(new double3(1.0, 1.0, 1.0), double3.zero, new double3(2.0, 3.0, 4.0));
            Assert.AreEqual(new ulong3(2UL, 3UL, 4UL), space.Space);
            Assert.AreEqual(24UL, space.SpaceCount);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Constructor_SpaceCountOverflow_Throws()
        {
            const double huge = 3_000_000_000.0;
            Assert.Throws<AssertionException>(() =>
                new VoxelSpace3_64(new double3(1.0, 1.0, 1.0), double3.zero, new double3(huge, huge, huge)));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Constructor_ZeroDepth_SkipsOverflowCheck_DoesNotThrow()
        {
            Assert.DoesNotThrow(() =>
                new VoxelSpace3_64(new double3(1.0, 1.0, 1.0), double3.zero, new double3(10.0, 10.0, 0.0)));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void IndexCellHash_MatchesRowMajorFormula()
        {
            var space = new VoxelSpace3_64(new double3(1.0, 1.0, 1.0), double3.zero, new double3(5.0, 5.0, 5.0));
            var hash = space.IndexCellHash(new ulong3(1UL, 2UL, 3UL));
            var expected = 3UL * space.Space.x * space.Space.y + 2UL * space.Space.x + 1UL;
            Assert.AreEqual(expected, hash.Data);
        }
    }

    public class VoxelSpace4_32Tests
    {
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Constructor_ComputesSpaceAndSpaceCount()
        {
            var space = new VoxelSpace4_32(new float4(1f, 1f, 1f, 1f), float4.zero, new float4(2f, 3f, 4f, 5f));
            Assert.AreEqual(new uint4(2u, 3u, 4u, 5u), space.Space);
            Assert.AreEqual(120u, space.SpaceCount);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Constructor_ZeroCellSize_Throws()
        {
            Assert.Throws<AssertionException>(() =>
                new VoxelSpace4_32(new float4(0f, 1f, 1f, 1f), float4.zero, new float4(10f, 10f, 10f, 10f)));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Constructor_SpaceCountOverflow_Throws()
        {
            // 300^4 = 8.1e9 > uint.MaxValue, while xy=9e4 and xyz=2.7e7 both stay in range,
            // so this exercises the final (w) overflow assert specifically.
            Assert.Throws<AssertionException>(() =>
                new VoxelSpace4_32(new float4(1f, 1f, 1f, 1f), float4.zero, new float4(300f, 300f, 300f, 300f)));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Constructor_ZeroWDimension_SkipsOverflowCheck_DoesNotThrow()
        {
            Assert.DoesNotThrow(() =>
                new VoxelSpace4_32(new float4(1f, 1f, 1f, 1f), float4.zero, new float4(10f, 10f, 10f, 0f)));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void IndexCellHash_MatchesRowMajorFormula()
        {
            var space = new VoxelSpace4_32(new float4(1f, 1f, 1f, 1f), float4.zero, new float4(5f, 5f, 5f, 5f));
            var hash = space.IndexCellHash(new uint4(1u, 2u, 3u, 4u));

            uint xy = space.Space.x * space.Space.y;
            uint xyz = xy * space.Space.z;
            var expected = 4u * xyz + 3u * xy + 2u * space.Space.x + 1u;
            Assert.AreEqual(expected, hash.Data);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void IndexPointHash_OutOfBoundsPoint_Throws()
        {
            var space = new VoxelSpace4_32(new float4(1f, 1f, 1f, 1f), float4.zero, new float4(5f, 5f, 5f, 5f));
            Assert.Throws<AssertionException>(() => space.IndexPointHash(new float4(50f, 50f, 50f, 50f)));
        }
    }

    public class VoxelSpace4_64Tests
    {
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Constructor_ComputesSpaceAndSpaceCount()
        {
            var space = new VoxelSpace4_64(new double4(1.0, 1.0, 1.0, 1.0), double4.zero, new double4(2.0, 3.0, 4.0, 5.0));
            Assert.AreEqual(new ulong4(2UL, 3UL, 4UL, 5UL), space.Space);
            Assert.AreEqual(120UL, space.SpaceCount);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Constructor_SpaceCountOverflow_Throws()
        {
            // 100000^4 = 1e20 > ulong.MaxValue (~1.8e19), while each axis alone is tiny.
            const double huge = 100_000.0;
            Assert.Throws<AssertionException>(() =>
                new VoxelSpace4_64(new double4(1.0, 1.0, 1.0, 1.0), double4.zero, new double4(huge, huge, huge, huge)));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Constructor_ZeroWDimension_SkipsOverflowCheck_DoesNotThrow()
        {
            Assert.DoesNotThrow(() =>
                new VoxelSpace4_64(new double4(1.0, 1.0, 1.0, 1.0), double4.zero, new double4(10.0, 10.0, 10.0, 0.0)));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void IndexCellHash_MatchesRowMajorFormula()
        {
            var space = new VoxelSpace4_64(new double4(1.0, 1.0, 1.0, 1.0), double4.zero, new double4(5.0, 5.0, 5.0, 5.0));
            var hash = space.IndexCellHash(new ulong4(1UL, 2UL, 3UL, 4UL));

            ulong xy = space.Space.x * space.Space.y;
            ulong xyz = xy * space.Space.z;
            var expected = 4UL * xyz + 3UL * xy + 2UL * space.Space.x + 1UL;
            Assert.AreEqual(expected, hash.Data);
        }
    }
}
