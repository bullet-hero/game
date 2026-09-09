using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text;
using NUnit.Framework;

namespace BH.Shared.Tests
{
    // THE SHAPE HALF OF THE PORT, where WideVectorOperatorTests is the behaviour half. What is
    // pinned here is that the six types are the same type six times over: same interfaces, same
    // zero, same equality contract, same swizzle grid. A port that is complete for four of them and
    // half-finished for the fifth compiles perfectly and is only noticed when someone reaches for
    // the member that was never written - which is exactly what happened, see below.
    //
    // ulong4 WAS THE UNFINISHED ONE AND IS NOT ANY MORE. Its source carried literal placeholder
    // comments where the swizzle region belongs - "Placeholder for swizzle block, in actual code
    // paste the entire swizzle region from uint4 and replace types" - and defined none of its 336
    // swizzles while everything else about it was complete. It was excluded from THIS ONE assertion
    // by name, with the reason, rather than by weakening the rule; the region has since been written
    // and the exclusion list is empty. Keeping the list is the point: the next unfinished file gets
    // named in it rather than making the grid optional.
    //
    // The swizzle count is n^4 + n^3 + n^2 and not a hand-counted number, because that is what the
    // grid IS - every ordered selection of this type's components into a 4-, 3- and 2-component
    // vector. A type missing one of them is missing it for a reason nobody will remember.

    /// <summary> long2/3/4 and ulong2/3/4 as a family: the members every one of them must have, and
    /// the equality contract they all delegate to their components. </summary>
    public class WideVectorContractTests
    {
        private static readonly Type[] AllTypes =
        {
            typeof(long2), typeof(long3), typeof(long4),
            typeof(ulong2), typeof(ulong3), typeof(ulong4),
        };

        /// <summary> Types excused from the swizzle grid, with the reason. Emptying this is the goal;
        /// adding to it needs one. </summary>
        private static readonly Dictionary<string, string> SwizzlesNotFinished = new();

        private static readonly long[] Sample = { 7L, -13L, 1234567890123L, -5L };

        /// <summary> Numbers no component of <see cref="Sample"/> carries, so a swizzle setter
        /// writing from the wrong slot cannot come out coincidentally right. </summary>
        private static readonly long[] Marks = { 101L, 202L, 303L, 404L };

        #region Helpers

        private static FieldInfo[] ComponentFields(Type type) => new[] { "x", "y", "z", "w" }
            .Select(name => type.GetField(name, BindingFlags.Public | BindingFlags.Instance))
            .Where(field => field != null)
            .ToArray();

        private static int Arity(Type type) => ComponentFields(type).Length;

        /// <summary> Builds one through its all-scalar constructor, converting the sample to whatever
        /// the component type is - the unsigned family reads the same numbers unchecked. </summary>
        private static object Make(Type type, params long[] components)
        {
            var arity = Arity(type);
            var componentType = ComponentFields(type)[0].FieldType;
            var arguments = new object[arity];

            for (var i = 0; i < arity; i++)
            {
                arguments[i] = componentType == typeof(ulong)
                    ? unchecked((ulong)components[i])
                    : components[i];
            }

            var constructor = type.GetConstructor(Enumerable.Repeat(componentType, arity).ToArray());
            Assert.IsNotNull(constructor, $"{type.Name} has no ({arity} scalar) constructor");
            return constructor.Invoke(arguments);
        }

        private static object MakeSample(Type type) => Make(type, Sample);

        /// <summary> A property whose name is nothing but component letters, i.e. one cell of the
        /// swizzle grid. </summary>
        private static bool IsSwizzle(PropertyInfo property)
            => property.Name.Length is >= 2 and <= 4
                && property.Name.All(letter => letter is 'x' or 'y' or 'z' or 'w');

        private static IEnumerable<PropertyInfo> Swizzles(Type type) => type
            .GetProperties(BindingFlags.Public | BindingFlags.Instance)
            .Where(IsSwizzle)
            .OrderBy(property => property.Name, StringComparer.Ordinal);

        private static int IndexOf(char component) => component switch
        {
            'x' => 0,
            'y' => 1,
            'z' => 2,
            'w' => 3,
            _ => -1,
        };

        private static string Report(List<string> failures)
        {
            var builder = new StringBuilder();
            builder.Append(failures.Count).Append(" contract failure(s):");
            foreach (var failure in failures) builder.Append('\n').Append("  ").Append(failure);
            return builder.ToString();
        }

        #endregion

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void EveryType_DeclaresTheSameInterfacesAndZero()
        {
            var failures = new List<string>();

            foreach (var type in AllTypes)
            {
                if (!typeof(IFormattable).IsAssignableFrom(type))
                    failures.Add($"{type.Name} does not implement IFormattable");

                if (!typeof(IEquatable<>).MakeGenericType(type).IsAssignableFrom(type))
                    failures.Add($"{type.Name} does not implement IEquatable<{type.Name}>");

                if (type.GetCustomAttribute<SerializableAttribute>() == null)
                    failures.Add($"{type.Name} is not [Serializable]");

                var zero = type.GetField("zero", BindingFlags.Public | BindingFlags.Static);
                if (zero == null || zero.FieldType != type)
                {
                    failures.Add($"{type.Name} has no `public static readonly {type.Name} zero`");
                    continue;
                }

                // A zero that is not all-zero would be a field someone initialised by hand.
                foreach (var field in ComponentFields(type))
                {
                    var component = field.GetValue(zero.GetValue(null));
                    if (!component.Equals(Convert.ChangeType(0, field.FieldType)))
                        failures.Add($"{type.Name}.zero.{field.Name} is {component}");
                }
            }

            Assert.IsEmpty(failures, Report(failures));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void EveryType_CarriesTheWholeSwizzleGrid()
        {
            var failures = new List<string>();

            foreach (var type in AllTypes)
            {
                var arity = Arity(type);
                var expected = (int)(Math.Pow(arity, 4) + Math.Pow(arity, 3) + Math.Pow(arity, 2));
                var actual = type
                    .GetProperties(BindingFlags.Public | BindingFlags.Instance)
                    .Count(IsSwizzle);

                if (actual == expected) continue;

                if (SwizzlesNotFinished.TryGetValue(type.Name, out var reason))
                {
                    // Excused, but only for being INCOMPLETE - a type that grew past the grid is a
                    // different mistake and is still reported.
                    if (actual < expected) continue;
                    failures.Add($"{type.Name} has {actual} swizzles, more than the grid's {expected}");
                    continue;
                }

                failures.Add($"{type.Name} has {actual} swizzle properties, the grid is {expected}" +
                    $" ({arity}^4 + {arity}^3 + {arity}^2)");
            }

            Assert.IsEmpty(failures, Report(failures));

            // The exclusion list is a debt, so it is stated rather than silently carried. When
            // ulong4 is finished this line is what says the entry can go.
            foreach (var (name, reason) in SwizzlesNotFinished)
                Assert.Pass($"{name} is excused from the swizzle grid: {reason}");
        }

        // Equality delegates to the components and nothing else - there is no epsilon, no
        // normalisation and no field left out. The per-component sweep is what catches the last of
        // those: an Equals that forgot `w` passes every test written with equal vectors.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void EveryType_EqualsIsComponentWiseAndAgreesWithGetHashCode()
        {
            var failures = new List<string>();

            foreach (var type in AllTypes)
            {
                var arity = Arity(type);
                var left = MakeSample(type);
                var same = MakeSample(type);

                if (!left.Equals(same))
                    failures.Add($"{type.Name}: two vectors built from the same numbers are not equal");

                if (left.GetHashCode() != same.GetHashCode())
                    failures.Add($"{type.Name}: equal vectors hash differently");

                for (var i = 0; i < arity; i++)
                {
                    var moved = Sample.ToArray();
                    moved[i] += 1;

                    if (left.Equals(Make(type, moved)))
                        failures.Add($"{type.Name}: Equals ignores component {i} ({ComponentFields(type)[i].Name})");
                }
            }

            Assert.IsEmpty(failures, Report(failures));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void EveryType_ToStringNamesItselfAndEveryComponent()
        {
            var failures = new List<string>();

            foreach (var type in AllTypes)
            {
                var value = MakeSample(type);
                var text = value.ToString();

                if (!text.StartsWith(type.Name, StringComparison.Ordinal))
                    failures.Add($"{type.Name}.ToString() is \"{text}\", which does not name the type");

                foreach (var field in ComponentFields(type))
                {
                    var component = field.GetValue(value).ToString();
                    if (!text.Contains(component, StringComparison.Ordinal))
                        failures.Add($"{type.Name}.ToString() is \"{text}\", missing {field.Name} = {component}");
                }
            }

            Assert.IsEmpty(failures, Report(failures));
        }

        // hash/hashwide live on BHMath rather than on the struct, which is the one place this family
        // departs from being self-contained - so their absence would only be noticed by whoever next
        // put one of these in a hash map.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void EveryType_HasAHashOnBHMathThatGetHashCodeUses()
        {
            var failures = new List<string>();

            foreach (var type in AllTypes)
            {
                var hash = typeof(BHMath).GetMethod("hash",
                    BindingFlags.Public | BindingFlags.Static, null, new[] { type }, null);

                if (hash == null)
                {
                    failures.Add($"BHMath has no hash({type.Name})");
                    continue;
                }

                if (hash.ReturnType != typeof(uint))
                    failures.Add($"BHMath.hash({type.Name}) returns {hash.ReturnType.Name}, expected uint");

                var value = MakeSample(type);
                var fromMath = unchecked((int)(uint)hash.Invoke(null, new[] { value }));

                if (fromMath != value.GetHashCode())
                    failures.Add($"{type.Name}.GetHashCode() does not return BHMath.hash(this)");

                if (typeof(BHMath).GetMethod("hashwide",
                        BindingFlags.Public | BindingFlags.Static, null, new[] { type }, null) == null)
                    failures.Add($"BHMath has no hashwide({type.Name})");
            }

            Assert.IsEmpty(failures, Report(failures));
        }

#if ENABLE_UNITY_COLLECTIONS_CHECKS
        // The indexer walks the struct's own storage through a `fixed` pointer, so an index one past
        // the end reads whatever the stack holds next rather than failing. The bounds check is what
        // makes that a thrown exception instead of a plausible number, and it exists only under this
        // define - which the Editor sets, so the test is a real one here and simply absent in a
        // player build.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void EveryIndexer_RefusesAnIndexPastItsArity()
        {
            var failures = new List<string>();

            foreach (var type in AllTypes)
            {
                var arity = Arity(type);
                var indexer = type.GetProperty("Item", BindingFlags.Public | BindingFlags.Instance);

                if (indexer == null)
                {
                    failures.Add($"{type.Name}: no indexer");
                    continue;
                }

                var value = MakeSample(type);

                foreach (var index in new[] { -1, arity })
                {
                    try
                    {
                        indexer.GetValue(value, new object[] { index });
                        failures.Add($"{type.Name}[{index}] returned a value instead of throwing");
                    }
                    catch (TargetInvocationException invocation)
                        when (invocation.InnerException is ArgumentException)
                    {
                        // Expected: the bounds check fired, and reflection wrapped it.
                    }
                }
            }

            Assert.IsEmpty(failures, Report(failures));
        }
#endif

        // COUNTING THE SWIZZLES SAYS NOTHING ABOUT WHICH COMPONENTS THEY SELECT, and 962 of them
        // across six types are written by hand or by a generator - either way, nobody reads them.
        // A wrong letter compiles, returns a vector of the right shape, and is only visible as a
        // number that came from the wrong axis somewhere much further downstream.

        /// <summary> Every swizzle returns exactly the components its own name spells, in order.
        /// </summary>
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Hard)]
        public void EverySwizzle_SelectsTheComponentsItsNameNames()
        {
            var failures = new List<string>();
            var swept = 0;

            foreach (var type in AllTypes)
            {
                var source = MakeSample(type);
                var sourceFields = ComponentFields(type);

                foreach (var property in Swizzles(type))
                {
                    swept++;

                    var value = property.GetValue(source);
                    var resultFields = ComponentFields(property.PropertyType);

                    if (resultFields.Length != property.Name.Length)
                    {
                        failures.Add($"{type.Name}.{property.Name} returns a " +
                                     $"{resultFields.Length}-component vector");
                        continue;
                    }

                    for (var i = 0; i < property.Name.Length; i++)
                    {
                        var expected = sourceFields[IndexOf(property.Name[i])].GetValue(source);
                        var actual = resultFields[i].GetValue(value);
                        if (Equals(expected, actual)) continue;

                        failures.Add($"{type.Name}.{property.Name} component {i} is {actual}, " +
                                     $"and the name asks for {expected}");
                        break;
                    }
                }
            }

            Assert.GreaterOrEqual(swept, 900, "the swizzle filter matched almost nothing");
            Assert.IsEmpty(failures, Report(failures));
        }

        // A SETTER EXISTS EXACTLY WHERE THE NAME REPEATS NO LETTER, which is not a style choice: two
        // of a swizzle's slots naming one component would have to write two values into it, and
        // whichever won would be a silent decision.

        /// <summary> A swizzle is settable if and only if it names each component at most once.
        /// </summary>
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void ASwizzle_IsSettableExactlyWhenItRepeatsNoComponent()
        {
            var failures = new List<string>();

            foreach (var type in AllTypes)
            foreach (var property in Swizzles(type))
            {
                var distinct = property.Name.Distinct().Count() == property.Name.Length;
                if (property.CanWrite == distinct) continue;

                failures.Add(distinct
                    ? $"{type.Name}.{property.Name} names each component once and cannot be assigned"
                    : $"{type.Name}.{property.Name} repeats a component and is assignable anyway");
            }

            Assert.IsEmpty(failures, Report(failures));
        }

        /// <summary> Assigning a swizzle writes each named component from the matching slot of the
        /// value, and leaves every component it does not name alone. </summary>
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Hard)]
        public void EverySettableSwizzle_WritesWhatItNamesAndNothingElse()
        {
            var failures = new List<string>();
            var swept = 0;

            foreach (var type in AllTypes)
            {
                var sourceFields = ComponentFields(type);

                foreach (var property in Swizzles(type).Where(property => property.CanWrite))
                {
                    swept++;

                    var target = MakeSample(type);
                    var before = sourceFields.Select(field => field.GetValue(target)).ToArray();

                    // Values nothing in Sample carries, so a component written from the wrong slot
                    // is visible rather than coincidentally right.
                    var assigned = Make(property.PropertyType, Marks);
                    property.SetValue(target, assigned);

                    var assignedFields = ComponentFields(property.PropertyType);
                    var written = new bool[sourceFields.Length];

                    for (var i = 0; i < property.Name.Length; i++)
                    {
                        var component = IndexOf(property.Name[i]);
                        written[component] = true;

                        var expected = assignedFields[i].GetValue(assigned);
                        var actual = sourceFields[component].GetValue(target);
                        if (Equals(expected, actual)) continue;

                        failures.Add($"{type.Name}.{property.Name} left component " +
                                     $"{property.Name[i]} at {actual} instead of {expected}");
                    }

                    for (var component = 0; component < sourceFields.Length; component++)
                    {
                        if (written[component]) continue;
                        if (Equals(before[component], sourceFields[component].GetValue(target))) continue;

                        failures.Add($"{type.Name}.{property.Name} also wrote component " +
                                     $"{component}, which it does not name");
                    }
                }
            }

            Assert.GreaterOrEqual(swept, 100, "the settable filter matched almost nothing");
            Assert.IsEmpty(failures, Report(failures));
        }
    }
}
