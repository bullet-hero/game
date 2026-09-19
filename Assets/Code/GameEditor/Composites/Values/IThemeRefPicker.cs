using System;
using UnityEngine;

namespace BH.GameEditor.Composites.Values
{
    /// <summary>
    /// Opens the ThemeRef color-index picker modal for Color3ValueView/Color4ValueView. Declared
    /// here (GameEditor asmdef - engine/UI agnostic, depends only on Core/Shared per root CLAUDE.md)
    /// so the actual implementation (ThemeRefSelectorView, Services.GameEditor - needs GameData/
    /// EditorSettings/the currently open Level) can be passed down as a plain constructor
    /// dependency instead of reached through a static/global lookup. Every Color3ValueView/
    /// Color4ValueView call site (~8 of them across Services.GameEditor) must supply a real
    /// instance - there's no null-safe default, an unwired instance throws a NullReferenceException
    /// the moment the ThemeRef button is clicked rather than silently doing nothing.
    ///
    /// Both members take an explicit GLOBAL frame - a ThemeRef value is authored per-keyframe, so
    /// resolving/picking it must reflect the frame of whatever keyframe is actually being edited
    /// (Color3ValueView/Color4ValueView.SetGlobalFrame, see IThemeRefAware), never the level
    /// editor's own scrub/playhead position.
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
