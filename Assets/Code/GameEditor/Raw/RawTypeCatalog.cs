using System;
using System.Collections.Generic;
using BH.Shared.Utils;

namespace BH.GameEditor.Raw
{
    // By reflection, not a table (a hand-written subtype list would drift from ObjectConverter's switch).
    // Known limit: a type reachable here may be one ObjectConverter cannot WRITE; inserting it throws on
    // save. The picker says so rather than hiding it.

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
