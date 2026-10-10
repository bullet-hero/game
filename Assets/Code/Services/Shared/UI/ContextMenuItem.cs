using System;

namespace BH.Services.Shared.UI
{
    // A plain value, not a VisualElement: the list is rebuilt per opening and a surface must not own the
    // menu's look. A disabled item is SHOWN (a greyed row with a reason teaches what is possible). It knows
    // nothing about EditorCommand: that stays in Services.GameEditor's EditorContextMenuItems.

    /// <summary> One entry of a context menu - an action, or a separator between groups. </summary>
    public readonly struct ContextMenuItem
    {
        public readonly string Label;
        public readonly Action Action;
        public readonly bool Enabled;
        public readonly bool IsSeparator;

        /// <summary>Right-aligned hint text, usually the keyboard shortcut doing the same thing.</summary>
        public readonly string Shortcut;

        // A ROLE, not a colour: ContextMenuView maps it to btn-dangerous1, so every menu agrees on which row
        // is red.

        /// <summary>Whether this row destroys something and must be drawn as the red one.</summary>
        public readonly bool Destructive;

        // A USS class, not a picture: rows are built in four assemblies, none holding an icon asset, and
        // Style.uss decides the look. Null is ordinary: a row without one keeps the label alignment
        // (.context-menu-item).

        /// <summary>The USS class that draws this row's picture, or null for a plain row.</summary>
        public readonly string IconClass;

        private ContextMenuItem(string label, Action action, bool enabled, bool isSeparator,
            string shortcut, bool destructive, string iconClass)
        {
            Label = label;
            Action = action;
            Enabled = enabled;
            IsSeparator = isSeparator;
            Shortcut = shortcut;
            Destructive = destructive;
            IconClass = iconClass;
        }

        public static ContextMenuItem Of(string label, Action action, bool enabled = true,
            string shortcut = null, bool destructive = false, string iconClass = null)
            => new(label, action, enabled, isSeparator: false, shortcut, destructive, iconClass);

        public static ContextMenuItem Separator()
            => new(null, null, enabled: false, isSeparator: true, shortcut: null,
                destructive: false, iconClass: null);
    }
}