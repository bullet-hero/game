using System;
using System.Collections.Generic;
using System.Reflection;
using BH.SDK.Versions;

namespace BH.GameEditor.Raw
{
    // [ModelGeneration] marks an aggregate ROOT with its own {"g", "v"} envelope, nested up to three deep
    // (Level -> GameLevel -> GameEvents). Resolved from the RUNTIME type: a slot typed as an interface or
    // base class can hold a versioned type, and the declared type would report no boundary.

    /// <summary> The "v1" label a versioned aggregate root shows beside its name. </summary>
    public static class RawVersionUtils
    {
        private static readonly Dictionary<Type, string> Cache = new();

        public static string Resolve(Type type)
        {
            if (type == null) return null;
            if (Cache.TryGetValue(type, out var cached)) return cached;

            // Inherit: false - a snapshot class and its current-shape counterpart carry their own
            // attribute each, and a subtype that is not itself an aggregate root must not borrow its
            // base's envelope.
            var attribute = type.GetCustomAttribute<ModelGenerationAttribute>(false);
            var label = attribute == null ? null : "v" + attribute.Generation;

            Cache[type] = label;
            return label;
        }
    }
}
