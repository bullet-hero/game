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

            return ContextMenuItem.Of(command.Label, () => registry.Execute(id), command.CanExecute,
                registry.GetShortcutDisplay(command.ShortcutId), iconClass: iconClass);
        }
    }
}
