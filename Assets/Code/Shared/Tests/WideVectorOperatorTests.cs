using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text;
using NUnit.Framework;

namespace BH.Shared.Tests
{
    // A hand-retyped port, so the defect is a typo that compiles (wrong axis, `&` for `|`). One sweep:
    // the expected value is the component type's own C# operator, computed here. Comparisons return
    // boolN (Unity.Mathematics' convention), so op_Equality is not an equality test. Divisors are non-zero.

    /// <summary> Every operator on long2/3/4 and ulong2/3/4, checked component by component against
    /// the C# operator of the component type. </summary>
    public class WideVectorOperatorTests
    {
        // Chosen to catch the two mistakes a retyping makes: a component read from the wrong field
        // (so no two components may share a value) and a signedness slip (so the signed set spans
        // both signs and reaches past 32 bits).
        private static readonly long[] SignedLeft = { 7L, -13L, 1234567890123L, -5L };
        private static readonly long[] SignedRight = { 3L, 5L, -7L, 11L };

        private static readonly ulong[] UnsignedLeft = { 7UL, 13UL, 1234567890123UL, 5UL };
        private static readonly ulong[] UnsignedRight = { 3UL, 5UL, 7UL, 11UL };

        private static readonly string[] BinaryOperators =
        {
            "op_Addition", "op_Subtraction", "op_Multiply", "op_Division", "op_Modulus",
            "op_BitwiseAnd", "op_BitwiseOr", "op_ExclusiveOr",
        };

        private static readonly string[] ComparisonOperators =
        {
            "op_LessThan", "op_LessThanOrEqual", "op_GreaterThan", "op_GreaterThanOrEqual",
            "op_Equality", "op_Inequality",
        };

        private const int ShiftAmount = 3;

        // Six types times eight binary operators times three overload shapes is 144; below that the
        // reflection filter has stopped matching and the sweep is passing vacuously.
        private const int MinimumCheckedOperators = 144;

        private static readonly Type[] SignedTypes = { typeof(long2), typeof(long3), typeof(long4) };
        private static readonly Type[] UnsignedTypes = { typeof(ulong2), typeof(ulong3), typeof(ulong4) };

        #region Reflection helpers

        /// <summary> The x/y/z/w fields in declaration order - the order every constructor and every
        /// operator body has to agree on. </summary>
        private static FieldInfo[] ComponentFields(Type type)
        {
            var names = new[] { "x", "y", "z", "w" };
            return names
                .Select(name => type.GetField(name, BindingFlags.Public | BindingFlags.Instance))
                .Where(field => field != null)
                .ToArray();
        }

        private static int Arity(Type type) => ComponentFields(type).Length;

        /// <summary> Builds a vector through its all-scalar constructor, which is the one shape every
        /// arity has. </summary>
        private static object Make(Type type, Array components)
        {
            var arity = Arity(type);
            var componentType = ComponentFields(type)[0].FieldType;
            var arguments = new object[arity];
            var parameters = new Type[arity];

            for (var i = 0; i < arity; i++)
            {
                arguments[i] = components.GetValue(i);
                parameters[i] = componentType;
            }

            var constructor = type.GetConstructor(parameters);
            Assert.IsNotNull(constructor, $"{type.Name} has no ({arity} scalar) constructor");
            return constructor.Invoke(arguments);
        }

        private static object[] Read(object vector)
        {
            var fields = ComponentFields(vector.GetType());
            var values = new object[fields.Length];
            for (var i = 0; i < fields.Length; i++) values[i] = fields[i].GetValue(vector);
            return values;
        }

        /// <summary> The one operator overload whose parameters are exactly these, or null. </summary>
        private static MethodInfo Operator(Type type, string name, params Type[] parameters) => type
            .GetMethods(BindingFlags.Public | BindingFlags.Static)
            .FirstOrDefault(method => method.Name == name
                                      && method.GetParameters().Select(parameter => parameter.ParameterType)
                                          .SequenceEqual(parameters));

        private static string Report(List<string> failures)
        {
            var builder = new StringBuilder();
            builder.Append(failures.Count).Append(" operator result(s) disagree with the component type:");
            foreach (var failure in failures) builder.Append('\n').Append("  ").Append(failure);
            return builder.ToString();
        }

        #endregion

        #region The sweep

        // One driver for both signedness families: everything about the check is the same except how
        // the expected component is computed, so that arrives as a delegate rather than as a second
        // copy of the loop.
        private sealed class Family
        {
            public Type[] Types;
            public Array Left;
            public Array Right;
            public Func<string, object, object, object> Apply;
            public Func<string, object, object, bool> Compare;
            public Func<string, object, object> Unary;
            public Func<string, object, int, object> Shift;
        }

        private static Family Signed() => new()
        {
            Types = SignedTypes,
            Left = SignedLeft,
            Right = SignedRight,
            Apply = (name, left, right) => ApplyBinary(name, (long)left, (long)right),
            Compare = (name, left, right) => ApplyComparison(name, (long)left, (long)right),
            Unary = (name, value) => ApplyUnary(name, (long)value),
            Shift = (name, value, amount) => ApplyShift(name, (long)value, amount),
        };

        private static Family Unsigned() => new()
        {
            Types = UnsignedTypes,
            Left = UnsignedLeft,
            Right = UnsignedRight,
            Apply = (name, left, right) => ApplyBinary(name, (ulong)left, (ulong)right),
            Compare = (name, left, right) => ApplyComparison(name, (ulong)left, (ulong)right),
            Unary = (name, value) => ApplyUnary(name, (ulong)value),
            Shift = (name, value, amount) => ApplyShift(name, (ulong)value, amount),
        };

        private static long ApplyBinary(string name, long left, long right) => name switch
        {
            "op_Addition" => unchecked(left + right),
            "op_Subtraction" => unchecked(left - right),
            "op_Multiply" => unchecked(left * right),
            "op_Division" => left / right,
            "op_Modulus" => left % right,
            "op_BitwiseAnd" => left & right,
            "op_BitwiseOr" => left | right,
            "op_ExclusiveOr" => left ^ right,
            _ => throw new ArgumentOutOfRangeException(nameof(name), name, null),
        };

        private static ulong ApplyBinary(string name, ulong left, ulong right) => name switch
        {
            "op_Addition" => unchecked(left + right),
            "op_Subtraction" => unchecked(left - right),
            "op_Multiply" => unchecked(left * right),
            "op_Division" => left / right,
            "op_Modulus" => left % right,
            "op_BitwiseAnd" => left & right,
            "op_BitwiseOr" => left | right,
            "op_ExclusiveOr" => left ^ right,
            _ => throw new ArgumentOutOfRangeException(nameof(name), name, null),
        };

        private static bool ApplyComparison(string name, long left, long right) => name switch
        {
            "op_LessThan" => left < right,
            "op_LessThanOrEqual" => left <= right,
            "op_GreaterThan" => left > right,
            "op_GreaterThanOrEqual" => left >= right,
            "op_Equality" => left == right,
            "op_Inequality" => left != right,
            _ => throw new ArgumentOutOfRangeException(nameof(name), name, null),
        };

        private static bool ApplyComparison(string name, ulong left, ulong right) => name switch
        {
            "op_LessThan" => left < right,
            "op_LessThanOrEqual" => left <= right,
            "op_GreaterThan" => left > right,
            "op_GreaterThanOrEqual" => left >= right,
            "op_Equality" => left == right,
            "op_Inequality" => left != right,
            _ => throw new ArgumentOutOfRangeException(nameof(name), name, null),
        };

        private static long ApplyUnary(string name, long value) => name switch
        {
            "op_UnaryNegation" => unchecked(-value),
            "op_UnaryPlus" => +value,
            "op_OnesComplement" => ~value,
            "op_Increment" => unchecked(value + 1),
            "op_Decrement" => unchecked(value - 1),
            _ => throw new ArgumentOutOfRangeException(nameof(name), name, null),
        };

        private static ulong ApplyUnary(string name, ulong value) => name switch
        {
            "op_UnaryNegation" => unchecked(0UL - value),
            "op_UnaryPlus" => +value,
            "op_OnesComplement" => ~value,
            "op_Increment" => unchecked(value + 1),
            "op_Decrement" => unchecked(value - 1),
            _ => throw new ArgumentOutOfRangeException(nameof(name), name, null),
        };

        private static long ApplyShift(string name, long value, int amount) => name switch
        {
            "op_LeftShift" => value << amount,
            "op_RightShift" => value >> amount,
            _ => throw new ArgumentOutOfRangeException(nameof(name), name, null),
        };

        private static ulong ApplyShift(string name, ulong value, int amount) => name switch
        {
            "op_LeftShift" => value << amount,
            "op_RightShift" => value >> amount,
            _ => throw new ArgumentOutOfRangeException(nameof(name), name, null),
        };

        #endregion

        #region Tests

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void EveryBinaryOperator_IsComponentWise()
        {
            var failures = new List<string>();
            var checkedOperators = 0;

            foreach (var family in new[] { Signed(), Unsigned() })
            {
                foreach (var type in family.Types)
                {
                    var arity = Arity(type);
                    var componentType = ComponentFields(type)[0].FieldType;
                    var left = Make(type, family.Left);
                    var right = Make(type, family.Right);
                    var leftComponents = Read(left);
                    var rightComponents = Read(right);

                    foreach (var name in BinaryOperators)
                    {
                        // (T, T)
                        var vectorVector = Operator(type, name, type, type);
                        if (vectorVector == null) failures.Add($"{type.Name}: no {name}({type.Name}, {type.Name})");
                        else
                        {
                            checkedOperators++;
                            var actual = Read(vectorVector.Invoke(null, new[] { left, right }));
                            for (var i = 0; i < arity; i++)
                            {
                                var expected = family.Apply(name, leftComponents[i], rightComponents[i]);
                                if (!expected.Equals(actual[i]))
                                    failures.Add(
                                        $"{type.Name}.{name}(v, v) component {i}: expected {expected}, got {actual[i]}");
                            }
                        }

                        // (T, scalar) - the scalar is broadcast to every component of the right side.
                        var vectorScalar = Operator(type, name, type, componentType);
                        if (vectorScalar == null)
                            failures.Add($"{type.Name}: no {name}({type.Name}, {componentType.Name})");
                        else
                        {
                            checkedOperators++;
                            var scalar = rightComponents[0];
                            var actual = Read(vectorScalar.Invoke(null, new[] { left, scalar }));
                            for (var i = 0; i < arity; i++)
                            {
                                var expected = family.Apply(name, leftComponents[i], scalar);
                                if (!expected.Equals(actual[i]))
                                    failures.Add(
                                        $"{type.Name}.{name}(v, s) component {i}: expected {expected}, got {actual[i]}");
                            }
                        }

                        // (scalar, T) - and this is the overload a retyping gets backwards, because
                        // it is the only one where the scalar is the LEFT operand and subtraction,
                        // division and modulus all care which side they are on.
                        var scalarVector = Operator(type, name, componentType, type);
                        if (scalarVector == null)
                            failures.Add($"{type.Name}: no {name}({componentType.Name}, {type.Name})");
                        else
                        {
                            checkedOperators++;
                            var scalar = leftComponents[0];
                            var actual = Read(scalarVector.Invoke(null, new[] { scalar, right }));
                            for (var i = 0; i < arity; i++)
                            {
                                var expected = family.Apply(name, scalar, rightComponents[i]);
                                if (!expected.Equals(actual[i]))
                                    failures.Add(
                                        $"{type.Name}.{name}(s, v) component {i}: expected {expected}, got {actual[i]}");
                            }
                        }
                    }
                }
            }

            Assert.GreaterOrEqual(checkedOperators, MinimumCheckedOperators,
                "the reflection filter matched almost nothing");
            Assert.IsEmpty(failures, Report(failures));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void EveryComparisonOperator_IsComponentWiseAndReturnsBoolN()
        {
            var failures = new List<string>();
            var checkedOperators = 0;

            foreach (var family in new[] { Signed(), Unsigned() })
            {
                foreach (var type in family.Types)
                {
                    var arity = Arity(type);
                    var componentType = ComponentFields(type)[0].FieldType;
                    var left = Make(type, family.Left);
                    var right = Make(type, family.Right);
                    var leftComponents = Read(left);
                    var rightComponents = Read(right);

                    foreach (var name in ComparisonOperators)
                    {
                        foreach (var (method, shape) in new[]
                                 {
                                     (Operator(type, name, type, type), "(v, v)"),
                                     (Operator(type, name, type, componentType), "(v, s)"),
                                     (Operator(type, name, componentType, type), "(s, v)"),
                                 })
                        {
                            if (method == null)
                            {
                                failures.Add($"{type.Name}: no {name}{shape}");
                                continue;
                            }

                            checkedOperators++;

                            // The return type is the boolN of the same arity, never bool (the convention).
                            var returned = method.ReturnType;
                            if (returned == typeof(bool) || Arity(returned) != arity)
                            {
                                failures.Add(
                                    $"{type.Name}.{name}{shape} returns {returned.Name}, expected a bool{arity}");
                                continue;
                            }

                            object[] arguments;
                            Func<int, bool> expected;

                            switch (shape)
                            {
                                case "(v, v)":
                                    arguments = new[] { left, right };
                                    expected = i => family.Compare(name, leftComponents[i], rightComponents[i]);
                                    break;
                                case "(v, s)":
                                    arguments = new[] { left, rightComponents[0] };
                                    expected = i => family.Compare(name, leftComponents[i], rightComponents[0]);
                                    break;
                                default:
                                    arguments = new[] { leftComponents[0], right };
                                    expected = i => family.Compare(name, leftComponents[0], rightComponents[i]);
                                    break;
                            }

                            var actual = Read(method.Invoke(null, arguments));
                            for (var i = 0; i < arity; i++)
                            {
                                if (!expected(i).Equals(actual[i]))
                                    failures.Add(
                                        $"{type.Name}.{name}{shape} component {i}: expected {expected(i)}, got {actual[i]}");
                            }
                        }
                    }
                }
            }

            Assert.GreaterOrEqual(checkedOperators, 100, "the reflection filter matched almost nothing");
            Assert.IsEmpty(failures, Report(failures));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void EveryUnaryOperator_IsComponentWise()
        {
            var failures = new List<string>();
            var checkedOperators = 0;

            foreach (var family in new[] { Signed(), Unsigned() })
            {
                foreach (var type in family.Types)
                {
                    var arity = Arity(type);
                    var value = Make(type, family.Left);
                    var components = Read(value);

                    // Discovered, not demanded: which unaries exist is the component type's business.
                    foreach (var name in new[]
                             {
                                 "op_UnaryNegation", "op_UnaryPlus", "op_OnesComplement",
                                 "op_Increment", "op_Decrement",
                             })
                    {
                        var method = Operator(type, name, type);
                        if (method == null) continue;

                        checkedOperators++;
                        var actual = Read(method.Invoke(null, new[] { value }));
                        for (var i = 0; i < arity; i++)
                        {
                            var expected = family.Unary(name, components[i]);
                            if (!expected.Equals(actual[i]))
                                failures.Add($"{type.Name}.{name} component {i}: expected {expected}, got {actual[i]}");
                        }
                    }
                }
            }

            Assert.GreaterOrEqual(checkedOperators, 12, "the reflection filter matched almost nothing");
            Assert.IsEmpty(failures, Report(failures));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void EveryShiftOperator_IsComponentWise()
        {
            var failures = new List<string>();
            var checkedOperators = 0;

            foreach (var family in new[] { Signed(), Unsigned() })
            {
                foreach (var type in family.Types)
                {
                    var arity = Arity(type);
                    var value = Make(type, family.Left);
                    var components = Read(value);

                    foreach (var name in new[] { "op_LeftShift", "op_RightShift" })
                    {
                        var method = Operator(type, name, type, typeof(int));
                        if (method == null)
                        {
                            failures.Add($"{type.Name}: no {name}({type.Name}, int)");
                            continue;
                        }

                        checkedOperators++;
                        var actual = Read(method.Invoke(null, new object[] { value, ShiftAmount }));
                        for (var i = 0; i < arity; i++)
                        {
                            var expected = family.Shift(name, components[i], ShiftAmount);
                            if (!expected.Equals(actual[i]))
                                failures.Add($"{type.Name}.{name} component {i}: expected {expected}, got {actual[i]}");
                        }
                    }
                }
            }

            Assert.GreaterOrEqual(checkedOperators, 12, "the reflection filter matched almost nothing");
            Assert.IsEmpty(failures, Report(failures));
        }

        // The indexer is `fixed` over the struct's storage: check the get against the field and the set.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void EveryIndexer_AddressesTheSameComponentAsTheField()
        {
            var failures = new List<string>();

            foreach (var family in new[] { Signed(), Unsigned() })
            {
                foreach (var type in family.Types)
                {
                    var arity = Arity(type);
                    var fields = ComponentFields(type);
                    var indexer = type.GetProperty("Item", BindingFlags.Public | BindingFlags.Instance);

                    if (indexer == null)
                    {
                        failures.Add($"{type.Name}: no indexer");
                        continue;
                    }

                    var value = Make(type, family.Left);
                    for (var i = 0; i < arity; i++)
                    {
                        var read = indexer.GetValue(value, new object[] { i });
                        if (!fields[i].GetValue(value).Equals(read))
                            failures.Add(
                                $"{type.Name}[{i}] read {read}, field {fields[i].Name} holds {fields[i].GetValue(value)}");
                    }

                    for (var i = 0; i < arity; i++)
                    {
                        var written = Make(type, family.Left);
                        var replacement = family.Right.GetValue(0);
                        indexer.SetValue(written, replacement, new object[] { i });

                        for (var j = 0; j < arity; j++)
                        {
                            var expected = i == j ? replacement : fields[j].GetValue(value);
                            if (!expected.Equals(fields[j].GetValue(written)))
                                failures.Add($"{type.Name}[{i}] = x also moved {fields[j].Name}");
                        }
                    }
                }
            }

            Assert.IsEmpty(failures, Report(failures));
        }

        #endregion
    }
}