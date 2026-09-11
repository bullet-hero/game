using System;
using BH.Core.Models.Interfaces;
using BH.Shared.Collections;
using Unity.Collections;
using Unity.Collections.LowLevel.Unsafe;
using UnityEngine;
using UnityEngine.Assertions;

namespace BH.GamePlayer.Utils
{
#if BH_NO_CHECKS
    [Unity.IL2CPP.CompilerServices.Il2CppSetOption(Unity.IL2CPP.CompilerServices.Option.NullChecks, false)]
    [Unity.IL2CPP.CompilerServices.Il2CppSetOption(Unity.IL2CPP.CompilerServices.Option.ArrayBoundsChecks, false)]
#endif
    public static class LevelPlayerMath
    {
        // A KEYFRAME'S OWN CELL IS NOT A STOP, and getting that wrong cost the whole of it. This
        // used to answer an exact frame match with that keyframe on BOTH bounds, which the callers
        // read as "one element" and returned its value unchanged - so for the entire cell the
        // keyframe sits on, the object did not move, and at the next cell the value snapped to
        // wherever the interpolation had got to meanwhile. On a two-keyframe track four cells apart
        // that is a quarter of the motion skipped and then jumped, once per keyframe.
        //
        // The bracket is [last keyframe at or before `frame`, first keyframe after it], and an exact
        // match is simply the LOWER one: at the cell's own start the time-based t is zero, which is
        // that keyframe's value exactly, and it grows across the cell. The value AT a keyframe is
        // therefore unchanged - only the cell after it is no longer frozen.
        //
        // `frame` picks WHICH pair to interpolate, `time` decides HOW FAR - the two are not
        // redundant, and this is the method where that separation is made.

        /// <summary> The two keyframes bracketing <paramref name="frame"/>, equal to each other only
        /// when the frame falls outside the stored range at one end. </summary>
        public static void FindBoundIndexes<TComponent>(ref NativeSlice<TComponent> slice, int frame,
            out int lowestIndex, out int highestIndex) where TComponent : unmanaged, IKeyframeState
        {
            if (slice.Length == 1)
            {
                lowestIndex = 0;
                highestIndex = 0;
                return;
            }

            lowestIndex = -1;
            highestIndex = -1;
            unsafe
            {
                var slicePtr = (TComponent*)slice.GetUnsafeReadOnlyPtr();
                for (var index = 0; index < slice.Length; index++)
                {
                    var indexFrame = slicePtr[index].GetFrame();
                    
                    // <=, so an exact match lands on the LOWER bound and the cell it owns still
                    // interpolates towards the next keyframe. See the header.
                    if (indexFrame <= frame) // update all the time - keep the last one at or before
                        lowestIndex = index;
                    else if (highestIndex == -1) // update only once - first (closest) one above frame
                        highestIndex = index;
                }
            }
            
            // anything must match, if not - this case must catch upper
            Assert.IsTrue(lowestIndex != -1 || highestIndex != -1, "No matches for item");
            
            if (highestIndex == -1) // therefore lowestIndex != -1
            {
                // case if contains only low bound, therefore high = low
                highestIndex = lowestIndex;
                return;
            }
            if (lowestIndex == -1) // therefore highestIndex != -1
            {
                // case if contains only high bound, therefore low = high
                lowestIndex = highestIndex;
                return;
            }
            
            // Case for 2 points, do nothing in this case
            Assert.IsTrue(lowestIndex != -1 && highestIndex != -1, "Both bounds indexes must be initialized");
        }

        /// <summary> Binary-search counterpart of FindBoundIndexes above, specialized for a
        /// NativeSortedList (guaranteed sorted by construction, unlike the general NativeSlice case
        /// above) - O(log n) via UpperBound instead of a linear scan. Same output contract: the two
        /// bracketing indexes to interpolate around `key`, equal to each other only when `key` falls
        /// outside the stored range at one end. Requires list.Length &gt; 0 - per root
        /// CLAUDE.md's "empty keyframe collections are valid data" convention, the caller must check
        /// Length == 0 and use a fallback value BEFORE calling this. </summary>
        public static void FindBoundIndexesSorted<TKey, TValue>(ref NativeSortedList<TKey, TValue> list, TKey key,
            out int lowestIndex, out int highestIndex)
            where TKey : unmanaged, IComparable<TKey> where TValue : unmanaged
        {
            Assert.IsTrue(list.Length > 0, "NativeSortedList is empty - FindBoundIndexesSorted requires at least one entry.");

            // UpperBound, not LowerBound: it answers with the first key STRICTLY above, which makes
            // index-1 the last key at or before - the same bracket the linear twin builds, exact
            // matches and duplicate frames included. The two must agree; FrameMathTests pins it.
            var index = list.UpperBound(key);
            if (index == 0) // key below everything stored - only an upper bound exists
            {
                lowestIndex = highestIndex = 0;
                return;
            }
            if (index == list.Length) // key above everything stored - only a lower bound exists
            {
                lowestIndex = highestIndex = list.Length - 1;
                return;
            }

            // Case for 2 points - by construction (0 < index < list.Length, guaranteed by the two
            // branches above) both indexes are always valid here; mirrors the defensive check in
            // FindBoundIndexes above, adapted since there's no -1 sentinel in the binary-search path.
            lowestIndex = index - 1;
            highestIndex = index;
            Assert.IsTrue(lowestIndex >= 0 && highestIndex < list.Length, "Both bounds indexes must be within range");
        }
    }
}