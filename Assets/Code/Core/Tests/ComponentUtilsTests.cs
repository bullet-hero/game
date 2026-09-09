using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text;
using BH.Core.Utils;
using NUnit.Framework;
using Unity.Mathematics;
using UnityEngine;

namespace BH.Core.Tests
{
    // TWENTY-FIVE ONE-LINE FACTORIES THAT ALL LOOK THE SAME, WHICH IS EXACTLY WHY ONE OF THEM CAN BE
    // WRONG. Every member of this class is `new() { Value = ... }` for a different URP material
    // property component, written as five near-identical blocks of four overloads. The mistake the
    // shape invites is a copy-paste one - CreateColorTR built from a block that still says ColorTL,
    // or a four-float overload whose arguments went into the float4 in the wrong order - and neither
    // is a compile error, neither throws, and both show up as a gradient corner holding a
    // neighbour's colour in some level, some day.
    //
    // A SWEEP RATHER THAN 25 CASES, and the invariant that makes it possible is that these factories
    // promise nothing of their own: the value goes in and the value comes out. So the float4
    // overload is the definition, and every other overload of the same name has to agree with it on
    // the same input. That covers argument order, the Color -> float4 conversion and the
    // Vector4 -> float4 one without restating any of them.
    //
    // The RETURN TYPE is checked per method name too, since "CreateColorTR returns a
    // URPMaterialPropertyColorTL" is the copy-paste this class is most exposed to and the one the
    // value comparison alone would not notice.

    /// <summary> ComponentUtils' factories: every overload of a name agrees with that name's float4
    /// overload, and each name builds the component it is named after. </summary>
    public class ComponentUtilsTests
    {
        private const float Tolerance = 1e-6f;
        private const string Prefix = "Create";

        // Distinct per channel on purpose: a swapped pair of arguments is invisible against a value
        // whose components repeat.
        private static readonly float4 Sample = new(0.125f, 0.25f, 0.5f, 0.75f);

        private static IEnumerable<MethodInfo> Factories() => typeof(ComponentUtils)
            .GetMethods(BindingFlags.Public | BindingFlags.Static)
            .Where(method => method.Name.StartsWith(Prefix, StringComparison.Ordinal))
            .Where(method => method.DeclaringType == typeof(ComponentUtils));

        /// <summary> The float4 field every one of these components carries, or null. </summary>
        private static FieldInfo ValueField(Type componentType)
            => componentType.GetField("Value", BindingFlags.Public | BindingFlags.Instance);

        /// <summary> Arguments matching this overload, built from the same sample, or null when the
        /// shape is not one the sweep knows how to feed. </summary>
        private static object[] ArgumentsFor(MethodInfo method)
        {
            var parameters = method.GetParameters();

            if (parameters.Length == 1)
            {
                var type = parameters[0].ParameterType;
                if (type == typeof(float4)) return new object[] { Sample };
                if (type == typeof(Color)) return new object[] { new Color(Sample.x, Sample.y, Sample.z, Sample.w) };
                if (type == typeof(Vector4))
                    return new object[] { new Vector4(Sample.x, Sample.y, Sample.z, Sample.w) };
                return null;
            }

            if (parameters.Length == 4 && parameters.All(parameter => parameter.ParameterType == typeof(float)))
                return new object[] { Sample.x, Sample.y, Sample.z, Sample.w };

            return null;
        }

        private static string Report(List<string> failures)
        {
            var builder = new StringBuilder();
            builder.Append(failures.Count).Append(" factory/factories disagree:");
            foreach (var failure in failures) builder.Append('\n').Append("  ").Append(failure);
            return builder.ToString();
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void EveryOverloadOfAName_AgreesWithItsFloat4Overload()
        {
            var failures = new List<string>();
            var checkedOverloads = 0;

            foreach (var group in Factories().GroupBy(method => method.Name))
            {
                var canonical = group.FirstOrDefault(method =>
                {
                    var parameters = method.GetParameters();
                    return parameters.Length == 1 && parameters[0].ParameterType == typeof(float4);
                });

                if (canonical == null)
                {
                    // ShapeIndex takes an int and has no float4 twin - it is checked on its own below.
                    continue;
                }

                var field = ValueField(canonical.ReturnType);
                if (field == null)
                {
                    failures.Add($"{group.Key} returns {canonical.ReturnType.Name}, which has no Value field");
                    continue;
                }

                var expected = (float4)field.GetValue(canonical.Invoke(null, ArgumentsFor(canonical)));

                foreach (var method in group)
                {
                    var arguments = ArgumentsFor(method);
                    if (arguments == null)
                    {
                        failures.Add(
                            $"{group.Key}({string.Join(", ", method.GetParameters().Select(parameter => parameter.ParameterType.Name))}) has a shape this " +
                            "sweep cannot feed - teach ArgumentsFor about it");
                        continue;
                    }

                    if (method.ReturnType != canonical.ReturnType)
                    {
                        failures.Add($"{group.Key} has overloads returning both " +
                                     $"{canonical.ReturnType.Name} and {method.ReturnType.Name}");
                        continue;
                    }

                    checkedOverloads++;
                    var actual = (float4)field.GetValue(method.Invoke(null, arguments));

                    if (math.any(math.abs(actual - expected) > Tolerance))
                        failures.Add($"{group.Key}({arguments.Length} arg(s)) produced {actual}, " +
                                     $"the float4 overload produces {expected}");
                }
            }

            Assert.GreaterOrEqual(checkedOverloads, 18, "the reflection filter matched almost nothing");
            Assert.IsEmpty(failures, Report(failures));
        }

        // The copy-paste the value comparison cannot see: a factory that builds the neighbouring
        // corner's component. Every name here ends in the component's own suffix, so the two can be
        // held against each other without a table.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void EveryFactory_BuildsTheComponentItsNameEndsWith()
        {
            var failures = new List<string>();
            var checkedFactories = 0;

            foreach (var group in Factories().GroupBy(method => method.Name))
            {
                // The one factory whose component is not a URP material property and is therefore
                // not named after its own factory. Named rather than pattern-matched away, so a
                // second one cannot join it unnoticed.
                if (group.Key == nameof(ComponentUtils.CreateShapeIndex)) continue;

                var suffix = group.Key[Prefix.Length..];
                var returned = group.First().ReturnType.Name;

                checkedFactories++;

                if (!returned.EndsWith(suffix, StringComparison.Ordinal))
                    failures.Add($"{group.Key} returns {returned}, which does not end in '{suffix}'");
            }

            Assert.GreaterOrEqual(checkedFactories, 6, "the reflection filter matched almost nothing");
            Assert.IsEmpty(failures, Report(failures));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void CreateShapeIndex_CarriesTheIndexThrough()
        {
            Assert.AreEqual(0, ComponentUtils.CreateShapeIndex(0).Value);
            Assert.AreEqual(7, ComponentUtils.CreateShapeIndex(7).Value);
            Assert.AreEqual(-1, ComponentUtils.CreateShapeIndex(-1).Value);
        }

        // The UV factory's four floats are not a colour, so its named arguments carry a meaning the
        // generic sweep above cannot state: offset first, tiling second.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void CreateBaseMapUV_PacksOffsetBeforeTiling()
        {
            var component = ComponentUtils.CreateBaseMapUV(1f, 2f, 3f, 4f);

            Assert.AreEqual(1f, component.Value.x, Tolerance, "offset x");
            Assert.AreEqual(2f, component.Value.y, Tolerance, "offset y");
            Assert.AreEqual(3f, component.Value.z, Tolerance, "tiling x");
            Assert.AreEqual(4f, component.Value.w, Tolerance, "tiling y");
        }
    }
}