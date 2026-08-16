using System;
using System.Collections.Generic;
using BH.Shared.Utils;

namespace BH.GameEditor.Raw
{
    // What can legally go into a polymorphic slot, answered by reflection rather than by a table.
    //
    // The SDK's discriminator is a virtual method on the instance (RectObject.GetModelType, and the
    // *Type enum every value family carries), never an attribute - so there is nothing to scan for
    // and a hand-written "RectObject -> its five subtypes" table would be a second source of truth
    // that drifts from ObjectConverter's switch the first time a subtype is added. Asking the type
    // system instead cannot drift.
    //
    // Known limit, and it is a real one: a concrete type reachable here is not automatically a type
    // ObjectConverter (or the matching JsonConverterCustomType leaf) knows how to WRITE. Inserting one
    // it does not know succeeds and then throws on save. The picker says so rather than hiding the
    // type, because Raw's whole job is to let the author reach data the safe surfaces do not.

    /// <summary> Concrete, constructible types assignable to a slot's declared type. </summary>
    public static class RawTypeCatalog
    {
        private static readonly Dictionary<Type, Type[]> Cache = new();

        public static IReadOnlyList<Type> GetCandidates(Type declaredType)
        {
            if (declaredType == null) return Array.Empty<Type>();
            if (Cache.TryGetValue(declaredType, out var cached)) return cached;

            var candidates = new List<Type>();
            if (IsConstructible(declaredType)) candidates.Add(declaredType);

            // Value types, strings and sealed classes have no subtype to look for, and scanning the
            // whole AppDomain for one is not free - ReflectionUtils.AllTypes is built once, but the
            // assignability sweep across it is not.
            if (!declaredType.IsValueType && declaredType != typeof(string) && !declaredType.IsSealed)
            {
                foreach (var type in ReflectionUtils.GetImplementations(declaredType))
                {
                    if (!IsConstructible(type)) continue;
                    candidates.Add(type);
                }
            }

            candidates.Sort(CompareByName);
            var result = candidates.ToArray();
            Cache[declaredType] = result;
            return result;
        }

        /// <summary> True when the slot leaves a real choice - one candidate needs no picker. </summary>
        public static bool IsPolymorphic(Type declaredType) => GetCandidates(declaredType).Count > 1;

        private static bool IsConstructible(Type type)
        {
            if (type.IsAbstract || type.IsInterface) return false;
            if (type.IsGenericTypeDefinition || type.ContainsGenericParameters) return false;
            if (type.IsValueType) return true; // every struct has an implicit parameterless constructor
            return type.GetConstructor(Type.EmptyTypes) != null;
        }

        private static int CompareByName(Type left, Type right)
            => string.CompareOrdinal(left.Name, right.Name);
    }
}
