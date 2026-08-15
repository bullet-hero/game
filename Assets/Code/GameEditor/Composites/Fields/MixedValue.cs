using System;
using System.Collections.Generic;

namespace BH.GameEditor.Composites.Fields
{
    // Which parts of a multi-field editor the selected targets disagree on. A single bool is not
    // enough and never was: three selected positions can share an X and differ in Y, and the
    // honest reading of that is "8" beside a dash, not two dashes. Type is a fourth, independent
    // axis - the same three positions can all be a plain Vector2Value and differ only in numbers,
    // or one of them can be a RandomRect while the others are not.

    [Flags]
    public enum ValueMixedMask
    {
        None = 0,

        /// <summary> The polymorphic variant differs (Value vs RandomMinMax vs ...). </summary>
        Type = 1 << 0,

        X = 1 << 1,
        Y = 1 << 2,
        Z = 1 << 3,
        W = 1 << 4,

        All = Type | X | Y | Z | W,
    }

    /// <summary>
    /// Do the selected targets agree? Pure comparison helpers - what to DO about a disagreement is
    /// <see cref="MixedValueUI"/>'s job.
    /// </summary>
    public static class MixedValue
    {
        /// <summary>
        /// True (with the shared value) when every item agrees. An empty set has nothing to
        /// disagree about, so it reports agreement on <c>default</c> - callers that care about
        /// "nothing bound" check the count themselves, exactly as they already do.
        /// </summary>
        public static bool TryGetCommon<TItem, TField>(IReadOnlyList<TItem> items, Func<TItem, TField> select,
            out TField common, IEqualityComparer<TField> comparer = null)
        {
            comparer ??= EqualityComparer<TField>.Default;

            if (items == null || items.Count == 0)
            {
                common = default;
                return true;
            }

            common = select(items[0]);
            for (var i = 1; i < items.Count; i++)
            {
                if (comparer.Equals(common, select(items[i]))) continue;
                return false;
            }
            return true;
        }

        public static bool AllEqual<TItem, TField>(IReadOnlyList<TItem> items, Func<TItem, TField> select,
            IEqualityComparer<TField> comparer = null)
            => TryGetCommon(items, select, out _, comparer);

        public static ValueMixedMask Mask<TItem>(IReadOnlyList<TItem> items, Func<TItem, float> x)
            => AllEqual(items, x) ? ValueMixedMask.None : ValueMixedMask.X;

        public static ValueMixedMask Mask<TItem>(IReadOnlyList<TItem> items,
            Func<TItem, float> x, Func<TItem, float> y)
            => Mask(items, x)
               | (AllEqual(items, y) ? ValueMixedMask.None : ValueMixedMask.Y);

        public static ValueMixedMask Mask<TItem>(IReadOnlyList<TItem> items,
            Func<TItem, float> x, Func<TItem, float> y, Func<TItem, float> z)
            => Mask(items, x, y)
               | (AllEqual(items, z) ? ValueMixedMask.None : ValueMixedMask.Z);

        public static ValueMixedMask Mask<TItem>(IReadOnlyList<TItem> items,
            Func<TItem, float> x, Func<TItem, float> y, Func<TItem, float> z, Func<TItem, float> w)
            => Mask(items, x, y, z)
               | (AllEqual(items, w) ? ValueMixedMask.None : ValueMixedMask.W);

        /// <summary> Adds <see cref="ValueMixedMask.Type"/> when the polymorphic variants differ. </summary>
        public static ValueMixedMask WithType<TItem, TType>(this ValueMixedMask mask,
            IReadOnlyList<TItem> items, Func<TItem, TType> selectType)
            => AllEqual(items, selectType) ? mask : mask | ValueMixedMask.Type;
    }
}
