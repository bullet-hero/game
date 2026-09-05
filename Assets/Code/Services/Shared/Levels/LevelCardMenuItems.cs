using System;
using System.Collections.Generic;
using BH.Services.Shared.UI;
using BH.Shared.Localization;

namespace BH.Services.Shared.Levels
{
    // WHAT A LEVEL CARD OFFERS, as a value rather than as UI. It is a static of its own for the
    // reason ShapeMeshGraph and PanelLayoutMath are: UI Toolkit dispatches events only for a control
    // attached to a live panel, so anything decided inside a VisualElement is untestable in EditMode
    // by construction - and what this decides is which row deletes files.
    //
    // ONE BUILDER FOR BOTH BROWSERS, which is the whole point of the browser being one view. The
    // menu and the editor pass different answers for canDelete and hand over different actions; what
    // they may not do is offer a different SET of rows, or name them differently.
    //
    // A LEVEL THAT MAY NOT BE DELETED KEEPS THE ROW, greyed. That is the rule ContextMenuItem's own
    // header states - which actions exist on a surface is part of learning it - and here it is also
    // the honest answer: "this level cannot be deleted" is information, while a menu that silently
    // shrinks to one row reads as the menu being broken.

    /// <summary> The rows a level card's context menu offers. </summary>
    public static class LevelCardMenuItems
    {
        public const string OpenKey = "root_level-browser_open";
        public const string DeleteKey = "root_level-browser_delete";

        /// <summary>
        /// Builds the two rows into <paramref name="output"/>, which is cleared first. The caller
        /// owns the list, so a browser opening a menu per press allocates nothing.
        /// </summary>
        /// <param name="output">The list to fill.</param>
        /// <param name="text">Where the row labels come from.</param>
        /// <param name="canDelete">Whether Delete is offered as an action or as a greyed row.</param>
        /// <param name="open">Runs the Open row.</param>
        /// <param name="delete">Runs the Delete row. Never invoked while canDelete is false.</param>
        public static void Build(List<ContextMenuItem> output, ILocalizedText text,
            bool canDelete, Action open, Action delete)
        {
            if (output == null) return;

            output.Clear();
            output.Add(ContextMenuItem.Of(Label(text, OpenKey), open, iconClass: "ctx-icon--open"));

            // Destructive whether or not it is enabled: the colour says what the row WOULD do, and a
            // greyed row that is also the red one reads as "this is the delete, and you cannot".
            output.Add(ContextMenuItem.Of(Label(text, DeleteKey), canDelete ? delete : null,
                canDelete, destructive: true, iconClass: "ctx-icon--delete"));
        }

        // The key itself when nothing resolves, which is ILocalizedText.Get's own contract - a miss
        // stays legible instead of opening a menu of blank rows.
        private static string Label(ILocalizedText text, string key)
            => text == null ? key : text.Get(key);
    }
}
