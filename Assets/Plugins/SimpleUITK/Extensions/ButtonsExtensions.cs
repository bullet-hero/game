using System;
using UnityEngine.UIElements;

namespace SimpleUITK.Extensions
{
    public static class ButtonsExtensions
    {
        public static ToggleButtonGroupState CreateSingleOptions(this ToggleButtonGroup group, int index, int length)
        {
            const int ulongBitLength = sizeof(ulong) * 8;
            if (length > ulongBitLength) throw new ArgumentOutOfRangeException(nameof(length));
            if (index < 0 || index >= length) throw new ArgumentOutOfRangeException(nameof(index));
            
            var mask = 1UL << index;
            var state = new ToggleButtonGroupState(mask, length);
            return state;
        }
        public static void SetSingleValueWithoutNotify(this ToggleButtonGroup group, int index, int length)
        {
            var state = group.CreateSingleOptions(index, length);
            group.SetValueWithoutNotify(state);
        }

        public static int GetFirstActiveValue(this ToggleButtonGroupState groupState)
        {
            for (var i = 0; i < groupState.length; i++)
            {
                if (groupState[i])
                    return i;
            }
            return -1;
        }
    }
}