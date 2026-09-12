using System.Collections.Generic;
using BH.Services.GameEditor.Models.Search;
using BH.Services.GameEditor.Services;
using BH.Services.Shared.UI;

namespace BH.Services.GameEditor.Utils
{
    // The editor's half of ContextMenuItem, and the reason it is a separate file: the item type
    // itself lives in Services.Shared now, so the level browser can open a menu, and
    // EditorCommandRegistry cannot follow it down there. What crosses the boundary is a finished
    // row - a label, an action and an enabled flag - never the registry that produced it.

    /// <summary> Builds context-menu rows out of registered editor commands. </summary>
    public static class EditorContextMenuItems
    {
        // Snapshotting the label, the shortcut and the enabled state HERE rather than holding the
        // command is correct because a menu is rebuilt per opening (see ContextMenuItem's header):
        // what the command said at the moment the menu opened is what it will say for as long as it
        // is up.
        //
        // An unknown id yields a disabled row naming the id rather than nothing at all. A menu entry
        // silently missing is the hardest kind of wiring mistake to notice; a greyed row saying
        // "cmd_editor_undo?" is one nobody can miss.

        /// <summary> One row taken from a registered command, so both surfaces say the same thing. </summary>
        public static ContextMenuItem OfCommand(EditorCommandRegistry registry, string id,
            string iconClass = null)
        {
            if (registry == null || !registry.TryGet(id, out var command))
                return ContextMenuItem.Of($"{id}?", null, enabled: false, iconClass: iconClass);

            return ContextMenuItem.Of(registry.GetLabel(command), () => registry.Execute(id), command.CanExecute,
                registry.GetShortcutDisplay(command.ShortcutId), iconClass: iconClass);
        }

        // THE FIVE ROWS ARE BUILT HERE FOR THE REASON THE IDS ARE SHARED, one step further on.
        // Taking the rows from the command registry already stops three surfaces naming the same
        // action differently; it does nothing about the picture beside the name, and the level
        // timeline's own copy was written without one - so the same menu had icons from the toolbar
        // and from Prefab Mode, and none from the timeline that opens between them. A list this
        // short is exactly the kind that gets copied and then diverges quietly.
        //
        // Audio is NOT here: it adds a track rather than an object, only the toolbar offers it, and
        // it sits behind a separator there. A caller that wants it appends it itself.

        /// <summary> The five object-creating rows, in the order every add menu offers them. </summary>
        public static void AppendAddObjectRows(ICollection<ContextMenuItem> items,
            EditorCommandRegistry registry)
        {
            items.Add(OfCommand(registry, EditorCommandIds.AddRect, "ctx-icon--rect"));
            items.Add(OfCommand(registry, EditorCommandIds.AddShape, "ctx-icon--shape"));
            items.Add(OfCommand(registry, EditorCommandIds.AddEffect, "ctx-icon--effect"));
            items.Add(OfCommand(registry, EditorCommandIds.AddText, "ctx-icon--text"));
            items.Add(OfCommand(registry, EditorCommandIds.AddPrefab, "ctx-icon--prefab"));
        }
    }
}
