using BH.Core.Models.Interfaces;
using Unity.Collections;
using Unity.Collections.LowLevel.Unsafe;
using UnityEngine;
using UnityEngine.Assertions;

namespace BH.GamePlayer.Utils
{
    public static class LevelPlayerMath
    {
        // TODO make version for binary search (there is guarantee for keyframes in sorted way)
        public static void FindMatchIndexes<TComponent>(ref NativeSlice<TComponent> slice, int frame,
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
                    
                    if (indexFrame < frame) // update all the time
                        lowestIndex = index;
                    else if (indexFrame > frame && highestIndex == -1) // update only once
                        highestIndex = index;
                    else // absolute match
                    {
                        lowestIndex = index;
                        highestIndex = index;
                        return;
                    }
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
    }
}