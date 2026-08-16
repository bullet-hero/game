using System;
using System.Collections.Generic;
using System.Reflection;
using BH.SDK.Versions;

namespace BH.GameEditor.Raw
{
    // [DataVersion] marks an aggregate ROOT - a boundary that gets its own {"version", "value"}
    // envelope in the file and migrates as one unit. Fifteen types carry it today, nested three deep
    // (Level -> GameLevel -> GameEvents), and the tree is the one place that shape is visible at all:
    // every other surface in the editor shows fields, not the envelopes around them.
    //
    // Resolved from the value's RUNTIME type, never from the declared one. A slot typed as an
    // interface (IObjectScope) or a base class can hold a versioned type, and reading the declaration
    // would report the boundary as absent exactly where it matters most.

    /// <summary> The "v1.0" label a versioned aggregate root shows beside its name. </summary>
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
            var attribute = type.GetCustomAttribute<DataVersionAttribute>(false);
            var label = attribute == null ? null : "v" + attribute.Major + "." + attribute.Minor;

            Cache[type] = label;
            return label;
        }
    }
}
