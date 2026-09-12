using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text;
using BH.Core.Models.Interfaces;
using BH.Core.Models.States;
using BH.SDK;
using BH.Shared;
using NUnit.Framework;

namespace BH.Core.Tests
{
    // SIXTY-NINE STRUCTS WITH ONE TEST FILE BETWEEN THEM UNTIL NOW, and the one they had
    // (FontSizeKeyStateTests) is about one of them. These are the runtime shapes every keyframe and
    // every level-global value is resolved into - `Core/Models/States/**` (42) and
    // `Core/Models/KeyStates/**` (27) - and they are all read from inside jobs, out of native
    // collections, at sixty frames a second. A defect in one of them is a wrong number on screen,
    // never an exception, which is why a sweep is worth more here than a file per type would be.
    //
    // WHAT MAKES A SWEEP POSSIBLE IS THAT THEY PROMISE NOTHING INDIVIDUALLY. There is deliberately
    // no `IState` - a KeyState is marked by `IKeyframeState` and a State by whichever value-shape
    // interface it answers (`IFloatState`, `IVector2State`, `IColor4X4State`, ...), all of them
    // declared `T : unmanaged` at every use site. So the checkable contract is the one every one of
    // them signed by being stored where they are stored: blittable, safe at `default`, and - for the
    // eight that claim it - a real equality.
    //
    // THREE THINGS ARE DELIBERATELY NOT ASSERTED, because asserting them would be inventing a rule
    // rather than pinning one:
    //
    //   `[Serializable]` - present on most, absent on all eleven Audio states and on ThemeKeyState.
    //     It matters only for inspector serialization, which none of them go through any more; the
    //     attribute is a leftover, not a contract.
    //   a `Default` static - present on 19 of 42, and where it exists it is not always `new()`
    //     (EffectShapeSpreadState.Default carries values and its `Invalid` is the empty one). "Every
    //     state has a Default" and "Default is default(T)" are both false today and neither is a
    //     defect.
    //   the ArgumentOutOfRangeException every SDK-enum-taking constructor throws on an unknown enum
    //     value - real and shared by nearly all of them, but the enum arrives inside a model
    //     interface (`IVector2.GetModelType()`), so reaching that branch needs a stub implementation
    //     per interface rather than a value per type. Worth doing; not worth faking.
    //
    // THE `default(T)` SWEEP IS THE ONE WITH A SHIPPED CRASH BEHIND IT. `LevelState` is a struct
    // held by value, so a session that never loads a level still holds one with every field at its
    // default and still disposes it - see ManagedGroupDefaultStateTests, which is the same lesson
    // one layer up, about the groups rather than about what they hold.

    /// <summary> Every struct under Core/Models/States and Core/Models/KeyStates as a family: they
    /// are blittable, they survive being read at `default`, and the ones claiming equality keep it. </summary>
    public class StateContractTests
    {
        // Below this the namespace filter has stopped matching and the sweep is passing vacuously.
        private const int MinimumSweptTypes = 60;

        private const string StatesNamespace = "BH.Core.Models.States";
        private const string KeyStatesNamespace = "BH.Core.Models.KeyStates";

        #region Discovery

        private static bool InNamespace(Type type, string prefix)
            => type.Namespace != null
                && (type.Namespace == prefix || type.Namespace.StartsWith(prefix + ".", StringComparison.Ordinal));

        private static List<Type> TypesIn(string prefix) => typeof(FloatState).Assembly
            .GetTypes()
            .Where(type => type.IsValueType && !type.IsEnum && !type.IsGenericTypeDefinition)
            .Where(type => InNamespace(type, prefix))
            .Where(type => type.IsPublic || type.IsNestedPublic)
            .OrderBy(type => type.FullName, StringComparer.Ordinal)
            .ToList();

        private static List<Type> States() => TypesIn(StatesNamespace);
        private static List<Type> KeyStates() => TypesIn(KeyStatesNamespace);
        private static List<Type> All() => States().Concat(KeyStates()).ToList();

        private static string Report(List<string> failures)
        {
            var builder = new StringBuilder();
            builder.Append(failures.Count).Append(" state type(s) break the contract:");
            foreach (var failure in failures) builder.Append('\n').Append("  ").Append(failure);
            return builder.ToString();
        }

        #endregion

        // Every one of them is stored in a NativeSortedList, a NativeListedHashMap or a
        // NativeFlattenedList, and every use site constrains T to `unmanaged`. A managed field would
        // therefore not compile at the use site - but a field added to a state that nothing has
        // stored YET compiles fine, and the failure arrives later, in another assembly, as a
        // constraint error nobody connects to the field they added.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void EveryState_IsBlittable()
        {
            var types = All();
            var failures = new List<string>();

            foreach (var type in types)
            {
                var offender = FirstManagedField(type, new HashSet<Type>());
                if (offender != null)
                    failures.Add($"{type.Name} holds a managed field: {offender}");
            }

            Assert.GreaterOrEqual(types.Count, MinimumSweptTypes, "the namespace filter matched almost nothing");
            Assert.IsEmpty(failures, Report(failures));
        }

        /// <summary> The first instance field anywhere under this type that is a reference, named by
        /// its path - a nested struct's own field is what makes the message worth having. </summary>
        private static string FirstManagedField(Type type, HashSet<Type> visited)
        {
            if (!visited.Add(type)) return null;

            foreach (var field in type.GetFields(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance))
            {
                var fieldType = field.FieldType;

                if (fieldType.IsPrimitive || fieldType.IsEnum || fieldType.IsPointer) continue;
                if (!fieldType.IsValueType) return $"{type.Name}.{field.Name} ({fieldType.Name})";

                var nested = FirstManagedField(fieldType, visited);
                if (nested != null) return $"{type.Name}.{field.Name} -> {nested}";
            }

            return null;
        }

        // Reading a state that was never filled in has to answer something rather than throw: the
        // struct arrives zeroed out of a native collection slot, out of a `default(LevelState)`, and
        // out of every frame where a keyframe track is empty (which is legal data - see root
        // CLAUDE.md). Every parameterless getter is called, because which one is safe is not
        // something a reader of the call site can tell.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void EveryState_SurvivesBeingReadAtDefault()
        {
            var types = All();
            var failures = new List<string>();
            var checkedMembers = 0;

            foreach (var type in types)
            {
                var value = Activator.CreateInstance(type);

                foreach (var method in type.GetMethods(BindingFlags.Public | BindingFlags.Instance))
                {
                    if (method.IsGenericMethod || method.GetParameters().Length != 0) continue;
                    if (method.ReturnType == typeof(void)) continue;
                    if (method.DeclaringType == typeof(object) && method.Name == nameof(GetType)) continue;

                    checkedMembers++;
                    var thrown = Catch(() => method.Invoke(value, null));
                    if (thrown != null)
                        failures.Add($"default({type.Name}).{method.Name}() threw {thrown.GetType().Name}: {thrown.Message}");
                }

                foreach (var property in type.GetProperties(BindingFlags.Public | BindingFlags.Instance))
                {
                    if (!property.CanRead || property.GetIndexParameters().Length != 0) continue;

                    checkedMembers++;
                    var thrown = Catch(() => property.GetValue(value));
                    if (thrown != null)
                        failures.Add($"default({type.Name}).{property.Name} threw {thrown.GetType().Name}: {thrown.Message}");
                }
            }

            Assert.Greater(checkedMembers, types.Count, "no readable member was reachable at all");
            Assert.IsEmpty(failures, Report(failures));
        }

        private static Exception Catch(Action action)
        {
            try
            {
                action();
                return null;
            }
            catch (TargetInvocationException invocation)
            {
                return invocation.InnerException ?? invocation;
            }
            catch (Exception exception)
            {
                return exception;
            }
        }

        // The marker is what every generic consumer constrains on, so a KeyState that does not carry
        // it cannot be put on a timeline at all - and the mistake is made by copying a neighbour that
        // happens to declare its value interface first and its marker second.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void EveryKeyState_IsAnIKeyframeState()
        {
            var types = KeyStates();
            var failures = new List<string>();

            foreach (var type in types.Where(type => !typeof(IKeyframeState).IsAssignableFrom(type)))
                failures.Add($"{type.Name} does not implement IKeyframeState");

            Assert.GreaterOrEqual(types.Count, 20, "the namespace filter matched almost nothing");
            Assert.IsEmpty(failures, Report(failures));
        }

        // The eight that claim IEquatable delegate the whole body to StateValuesEquatable, which
        // switches on the variant and compares only the fields that variant uses. What that CANNOT
        // get wrong is checked in StateValuesExtensionsTests; what it can is the wiring - a type
        // whose Equals(object) forgot to unbox, or whose GetHashCode reads a different variant's
        // fields than its Equals does.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void EveryEquatableState_IsReflexiveAndHashesConsistently()
        {
            var failures = new List<string>();
            var checkedTypes = 0;

            foreach (var type in All())
            {
                if (!typeof(IEquatable<>).MakeGenericType(type).IsAssignableFrom(type)) continue;

                checkedTypes++;
                var left = Activator.CreateInstance(type);
                var right = Activator.CreateInstance(type);

                if (!left.Equals(right))
                    failures.Add($"{type.Name}: two default instances are not equal");

                if (left.GetHashCode() != right.GetHashCode())
                    failures.Add($"{type.Name}: two default instances hash differently");

                // Equals(object) must agree with Equals(T) - the boxed path is the one a Dictionary
                // takes, and an implementation that forgot the `is T` unbox returns false for
                // everything and silently makes every key distinct.
                var typed = type.GetMethod(nameof(IEquatable<int>.Equals),
                    BindingFlags.Public | BindingFlags.Instance, null, new[] { type }, null);

                if (typed == null)
                {
                    failures.Add($"{type.Name}: claims IEquatable<{type.Name}> but has no Equals({type.Name})");
                    continue;
                }

                if (!(bool)typed.Invoke(left, new[] { right }))
                    failures.Add($"{type.Name}: Equals({type.Name}) disagrees with Equals(object) on two defaults");
            }

            Assert.GreaterOrEqual(checkedTypes, 8, "no IEquatable state was found at all");
            Assert.IsEmpty(failures, Report(failures));
        }

        // The one concrete table in this family, and the only place `alignment`'s nine rectangular
        // anchors are turned into runtime states. A preset wired to the wrong corner here places
        // every object that uses it one anchor over, in every level, with nothing to say so.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void AlignmentStatePresets_CarryTheAnchorsTheyAreNamedAfter()
        {
            AssertAnchor(AlignmentState.LeftBottomState, alignment.left_bottom, nameof(AlignmentState.LeftBottomState));
            AssertAnchor(AlignmentState.LeftMiddleState, alignment.left_middle, nameof(AlignmentState.LeftMiddleState));
            AssertAnchor(AlignmentState.LeftTopState, alignment.left_top, nameof(AlignmentState.LeftTopState));
            AssertAnchor(AlignmentState.CenterBottomState, alignment.center_bottom, nameof(AlignmentState.CenterBottomState));
            AssertAnchor(AlignmentState.CenterMiddleState, alignment.center_middle, nameof(AlignmentState.CenterMiddleState));
            AssertAnchor(AlignmentState.CenterTopState, alignment.center_top, nameof(AlignmentState.CenterTopState));
            AssertAnchor(AlignmentState.RightBottomState, alignment.right_bottom, nameof(AlignmentState.RightBottomState));
            AssertAnchor(AlignmentState.RightMiddleState, alignment.right_middle, nameof(AlignmentState.RightMiddleState));
            AssertAnchor(AlignmentState.RightTopState, alignment.right_top, nameof(AlignmentState.RightTopState));

            // The default is the centre, which is also what an object with no authored anchor gets.
            AssertAnchor(AlignmentState.DefaultState, alignment.center_middle, nameof(AlignmentState.DefaultState));
        }

        private static void AssertAnchor(AlignmentState state, Unity.Mathematics.float2 anchor, string name)
        {
            var value = state.GetValue();
            Assert.AreEqual(anchor.x, value.x, 1e-5f, $"{name}.x");
            Assert.AreEqual(anchor.y, value.y, 1e-5f, $"{name}.y");
        }
    }
}
