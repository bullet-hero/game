using System;

namespace BH.Services.Shared.UI
{
    // One row of a context menu. Deliberately a plain value rather than a VisualElement: what a
    // surface offers depends on what is under the cursor and what is selected, so the list is rebuilt
    // per opening, and a surface that had to construct UI to describe an action would end up owning
    // the menu's look as well as its contents.
    //
    // A disabled item is SHOWN, not dropped. Which actions exist on a surface is part of learning it,
    // and a menu whose length changes with the selection teaches nothing about what is possible - the
    // greyed row with a reason is what the author can act on.
    //
    // IT KNOWS NOTHING ABOUT COMMANDS. Building a row out of an EditorCommand is the editor's own
    // business and lives in Services.GameEditor's EditorContextMenuItems; this type moved down to
    // Services.Shared when the level browser needed a menu, and dragging the editor's command
    // registry down with it would have brought the whole editor along.

    /// <summary> One entry of a context menu - an action, or a separator between groups. </summary>
    public readonly struct ContextMenuItem
    {
        public readonly string Label;
        public readonly Action Action;
        public readonly bool Enabled;
        public readonly bool IsSeparator;

        /// <summary>Right-aligned hint text, usually the keyboard shortcut doing the same thing.</summary>
        public readonly string Shortcut;

        // A ROLE, not a colour: the row asks to be drawn as the destructive one and ContextMenuView
        // decides that means `btn-dangerous1`, the same class every red button in this project wears.
        // A row that names an irreversible action has to look different from the one above it, and
        // saying so here is what keeps every menu in the game agreeing on which that is.

        /// <summary>Whether this row destroys something and must be drawn as the red one.</summary>
        public readonly bool Destructive;

        // A USS CLASS, NOT A PICTURE, for the same reason Destructive is a role rather than a colour
        // - and for one more that is specific to this type. A menu row is built by whoever owns the
        // surface it opens on, in four different assemblies, and none of them holds an icon asset:
        // they know the ACTION. So a row names the class that draws its verb, Style.uss decides what
        // that looks like, and adding a picture to a menu never becomes a reason to thread an asset
        // reference into a view that had no use for one.
        //
        // Null is ordinary: most rows have no icon, and a row with none simply keeps the label
        // alignment of the rows around it - see `.context-menu-item` in Style.uss.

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