using System;

namespace BH.Services.GameEditor.Models
{
    // One row of a context menu. Deliberately a plain value rather than a VisualElement: what a
    // surface offers depends on what is under the cursor and what is selected, so the list is rebuilt
    // per opening, and a surface that had to construct UI to describe an action would end up owning
    // the menu's look as well as its contents.
    //
    // A disabled item is SHOWN, not dropped. Which actions exist on a surface is part of learning it,
    // and a menu whose length changes with the selection teaches nothing about what is possible - the
    // greyed row with a reason is what the author can act on.

    /// <summary> One entry of a context menu - an action, or a separator between groups. </summary>
    public readonly struct ContextMenuItem
    {
        public readonly string Label;
        public readonly Action Action;
        public readonly bool Enabled;
        public readonly bool IsSeparator;

        /// <summary>Right-aligned hint text, usually the keyboard shortcut doing the same thing.</summary>
        public readonly string Shortcut;

        private ContextMenuItem(string label, Action action, bool enabled, bool isSeparator, string shortcut)
        {
            Label = label;
            Action = action;
            Enabled = enabled;
            IsSeparator = isSeparator;
            Shortcut = shortcut;
        }

        public static ContextMenuItem Of(string label, Action action, bool enabled = true, string shortcut = null)
            => new(label, action, enabled, isSeparator: false, shortcut);

        // Snapshotting the label, the shortcut and the enabled state HERE rather than holding the
        // command is correct because a menu is rebuilt per opening (see this file's header): what the
        // command said at the moment the menu opened is what it will say for as long as it is up.
        //
        // An unknown id yields a disabled row naming the id rather than nothing at all. A menu entry
        // silently missing is the hardest kind of wiring mistake to notice; a greyed row saying
        // "cmd_editor_undo?" is one nobody can miss.

        /// <summary> One row taken from a registered command, so both surfaces say the same thing. </summary>
        public static ContextMenuItem OfCommand(Services.EditorCommandRegistry registry, string id)
        {
            if (registry == null || !registry.TryGet(id, out var command))
                return new ContextMenuItem($"{id}?", null, enabled: false, isSeparator: false, null);

            return new ContextMenuItem(command.Label, () => registry.Execute(id),
                command.CanExecute, isSeparator: false, registry.GetShortcutDisplay(command.ShortcutId));
        }

        public static ContextMenuItem Separator()
            => new(null, null, enabled: false, isSeparator: true, shortcut: null);
    }
}
