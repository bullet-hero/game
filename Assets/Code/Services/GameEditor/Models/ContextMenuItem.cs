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

        public static ContextMenuItem Separator()
            => new(null, null, enabled: false, isSeparator: true, shortcut: null);
    }
}
