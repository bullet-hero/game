using System;
using System.Collections.Generic;
using BH.Services.Shared.UI;
using BH.Shared.Localization;

namespace BH.Services.Shared.Levels
{
    // What a level card offers, as a value (UI Toolkit dispatches nothing off a live panel, and this decides
    // which row deletes files). ONE BUILDER FOR BOTH BROWSERS: they may differ in canDelete and actions,
    // never in the SET of rows or their names. An undeletable level KEEPS the row, greyed.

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
