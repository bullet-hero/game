using System.Collections.Generic;
using System.Reflection;
using System.Runtime.InteropServices;
using BH.Core.Models;
using BH.Core.Utils;
using BH.GamePlayer.Models.Effects;
using NUnit.Framework;
using Unity.Collections.LowLevel.Unsafe;

namespace BH.GamePlayer.Tests
{
    // EffectMath.SetEffect reads a property's bytes with the type EffectGameStatic DECLARES, at the
    // offset EffectProperties REGISTERS - two hand-maintained tables in two assemblies, with a raw
    // pointer cast between them and no compiler check anywhere. A single disagreement reinterprets
    // neighbouring bytes: VelocitySpeed was declared Vector2 against a 4-byte float field, so
    // GetData<Vector2> read the float plus whatever sat after it. The failure is silent on this
    // side and arbitrary on the GPU's, which is why it is worth a test rather than a review pass.

    public class EffectPropertyLayoutTests
    {
        private static readonly Dictionary<EffectPropertyType, int> DeclaredSizes = new()
        {
            { EffectPropertyType.Bool, 1 },
            { EffectPropertyType.Byte, 1 },
            { EffectPropertyType.Int, 4 },
            { EffectPropertyType.UInt, 4 },
            { EffectPropertyType.Float, 4 },
            { EffectPropertyType.Texture, 4 },
            { EffectPropertyType.Vector2, 8 },
            { EffectPropertyType.Vector3, 12 },
            { EffectPropertyType.Vector4, 16 },
            { EffectPropertyType.Color, 16 },
            { EffectPropertyType.Mesh, 16 }, // a ShapeId travels here, not the Mesh itself
        };

        // Curve and Gradient are deliberately absent from the table above: they have no field in the
        // struct at all any more (EffectCurveRegistry holds them), so there is no size to agree on.
        private static bool IsRegistryBacked(EffectPropertyType type)
            => type is EffectPropertyType.Curve or EffectPropertyType.Gradient;

        private static Dictionary<int, FieldInfo> FieldsByOffset()
        {
            var result = new Dictionary<int, FieldInfo>();
            var fields = typeof(EffectProperties).GetFields(BindingFlags.Public | BindingFlags.Instance);

            foreach (var field in fields)
            {
                var offset = field.GetCustomAttribute<FieldOffsetAttribute>();
                if (offset == null) continue;
                result[offset.Value] = field;
            }
            return result;
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void EveryDeclaredType_MatchesTheFieldItReadsFrom()
        {
            var fieldsByOffset = FieldsByOffset();

            for (var propertyIndex = 0; propertyIndex < EffectGameStatic.UserPropertyCount; propertyIndex++)
            {
                var declared = EffectGameStatic.UserProperties[propertyIndex];
                if (IsRegistryBacked(declared.PropertyType)) continue;

                var offset = EffectProperties.Offsets[EffectProperties.Property2Data[propertyIndex]];

                Assert.IsTrue(fieldsByOffset.TryGetValue(offset, out var field),
                    $"Property {propertyIndex} maps to offset {offset}, which no field declares");
                Assert.IsTrue(DeclaredSizes.TryGetValue(declared.PropertyType, out var declaredSize),
                    $"Property {propertyIndex} has type {declared.PropertyType}, which this test does not size yet");

                // UnsafeUtility, not Marshal: Marshal.SizeOf(typeof(bool)) is 4 (Win32 BOOL), which
                // would fail every Bool property against its own 1-byte field. What matters here is
                // the runtime layout the pointer cast actually walks.
                var fieldSize = UnsafeUtility.SizeOf(field.FieldType);
                Assert.AreEqual(declaredSize, fieldSize,
                    $"Property {propertyIndex} is declared {declared.PropertyType} " +
                    $"({declaredSize} bytes) but stored as {field.FieldType.Name} {field.Name} ({fieldSize} bytes) - " +
                    "SetEffect would reinterpret neighbouring bytes");
            }
        }

        // Property2Data is written by Add() one property at a time. A propertyIndex nobody calls Add
        // for used to keep the default 0 and silently read the first field's bytes; it now keeps the
        // NoData sentinel, and these two tests are what hold that apart from a real slot.

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void EveryProperty_HasItsOwnDataSlot()
        {
            var seen = new HashSet<int>();

            for (var propertyIndex = 0; propertyIndex < EffectGameStatic.UserPropertyCount; propertyIndex++)
            {
                var dataIndex = EffectProperties.Property2Data[propertyIndex];
                if (dataIndex == EffectProperties.NoData) continue;

                Assert.IsTrue(seen.Add(dataIndex),
                    $"Property {propertyIndex} shares data slot {dataIndex} with an earlier " +
                    "property - one of them was never registered");
                Assert.AreEqual(propertyIndex, EffectProperties.Data2Property[dataIndex],
                    $"Property {propertyIndex} and data slot {dataIndex} disagree about each other");
            }
        }

        // The sentinel is the whole guard against a curve property reading whatever sits at offset
        // zero - a real dataIndex, and a plausible one.

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void RegistryBackedProperties_HaveNoDataSlot()
        {
            for (var propertyIndex = 0; propertyIndex < EffectGameStatic.UserPropertyCount; propertyIndex++)
            {
                var declared = EffectGameStatic.UserProperties[propertyIndex];
                var registryBacked = IsRegistryBacked(declared.PropertyType);

                Assert.AreEqual(!registryBacked, EffectProperties.HasData(propertyIndex),
                    $"Property {propertyIndex} is declared {declared.PropertyType}, so HasData " +
                    $"should be {!registryBacked}");
            }
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void EveryOffset_FitsInsideTheStruct()
        {
            for (var propertyIndex = 0; propertyIndex < EffectGameStatic.UserPropertyCount; propertyIndex++)
            {
                var dataIndex = EffectProperties.Property2Data[propertyIndex];
                if (dataIndex == EffectProperties.NoData) continue;

                var offset = EffectProperties.Offsets[dataIndex];
                Assert.GreaterOrEqual(offset, 0, $"Data slot {dataIndex} has a negative offset");
                Assert.Less(offset, EffectProperties.ByteSize,
                    $"Data slot {dataIndex} reads past the end of EffectProperties");
            }
        }
    }
}
