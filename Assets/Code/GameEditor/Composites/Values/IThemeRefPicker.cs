using System;
using UnityEngine;

namespace BH.GameEditor.Composites.Values
{
    /// <summary>
    /// Opens the ThemeRef index picker for Color3/Color4ValueView (implemented in Services.GameEditor;
    /// unwired = NRE on click). Both members take the edited keyframe's GLOBAL frame.
    /// </summary>
    public interface IThemeRefPicker
    {
        /// <summary> Opens the picker at globalFrame, preselecting currentIndex, invoking onPicked
        /// once with the newly chosen index if the user confirms (Save), never if cancelled/closed. </summary>
        void Open(int globalFrame, int currentIndex, Action<int> onPicked);

        /// <summary> The theme color resolved for `index` at globalFrame, or null if no level is
        /// loaded at all. </summary>
        Color? ResolveColor(int globalFrame, int index);

        /// <summary> The author's label for that slot of the theme active at globalFrame, when there
        /// is one. False for an unnamed slot, for a game-defined theme (a preset carries colours and
        /// no ThemeData, so a slot name has nowhere to live on one) and for no level at all. </summary>
        bool TryGetSlotName(int globalFrame, int index, out string name);
    }
}
