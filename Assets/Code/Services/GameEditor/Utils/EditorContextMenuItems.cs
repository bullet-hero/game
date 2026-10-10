using System.Collections.Generic;
using BH.Services.GameEditor.Models.Search;
using BH.Services.GameEditor.Services;
using BH.Services.Shared.UI;

namespace BH.Services.GameEditor.Utils
{
    // The editor's half of ContextMenuItem (the type lives in Services.Shared, which EditorCommandRegistry
    // cannot follow): a finished row crosses the boundary, never the registry.

    /// <summary> Builds context-menu rows out of registered editor commands. </summary>
    public static class EditorContextMenuItems
    {
        // Label, shortcut and enabled state are snapshotted: a menu is rebuilt per opening. An unknown id
        // yields a disabled row naming it ("cmd_editor_undo?"), not a silently missing entry.

        /// <summary> One row taken from a registered command, so both surfaces say the same thing. </summary>
        public static ContextMenuItem OfCommand(EditorCommandRegistry registry, string id,
            string iconClass = null)
        {
            if (registry == null || !registry.TryGet(id, out var command))
                return ContextMenuItem.Of($"{id}?", null, enabled: false, iconClass: iconClass);

            return ContextMenuItem.Of(registry.GetLabel(command), () => registry.Execute(id), command.CanExecute,
                registry.GetShortcutDisplay(command.ShortcutId), iconClass: iconClass);
        }

        // The five rows are built here so the icons are shared too, not only the ids (a per-timeline copy
        // diverged). Audio is NOT here: it adds a track, only the toolbar offers it, a caller appends it.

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
