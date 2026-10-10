using System;
using System.Collections.Generic;

namespace BH.Services.Shared.Keybindings
{
    /// <summary> Which screens a shortcut may act on. </summary>
    [Flags]
    public enum ShortcutContext : byte
    {
        None = 0,

        /// <summary>Every screen, and the only context a shortcut belongs to when no one screen owns it.</summary>
        Global = 1 << 0,

        Menu = 1 << 1,
        Game = 1 << 2,
        Editor = 1 << 3,

        All = Global | Menu | Game | Editor,
    }

    // Press vs Hold decides both matching (ShortcutBinding.Matches) and conflicts: see
    // Docs/Architecture/KEYBINDINGS.md

    /// <summary> Whether a shortcut fires on a press or answers "is it down right now". </summary>
    public enum ShortcutKind : byte
    {
        /// <summary>Edge-triggered. Modifiers must match EXACTLY.</summary>
        Press = 0,

        /// <summary>Level-read. The named modifiers must be down; others are ignored.</summary>
        Hold = 1,
    }

    /// <summary> One shortcut's shipped definition. </summary>
    public readonly struct ShortcutEntry
    {
        public readonly string Id;

        /// <summary>Which section of the settings screen it appears under.</summary>
        public readonly string Category;

        /// <summary>English, and the fallback <see cref="LabelKey"/> resolves to when the table
        /// carries no entry - which is why it stays here rather than moving into the table whole.</summary>
        public readonly string Label;

        // Built from the id, so the key scanner cannot see it: the orphan audit lists these as unreferenced.

        /// <summary>Its localization key, in the settings screen's own grammar.</summary>
        public readonly string LabelKey;

        public readonly ShortcutContext Contexts;
        public readonly ShortcutKind Kind;

        /// <summary>What it is bound to out of the box, canonical, possibly with alternates.</summary>
        public readonly string DefaultBinding;

        public ShortcutEntry(string id, string category, string label, ShortcutContext contexts,
            ShortcutKind kind, string defaultBinding)
        {
            Id = id;
            Category = category;
            Label = label;
            LabelKey = "settings_keybindings_" + id.Replace('.', '_');
            Contexts = contexts;
            Kind = kind;
            DefaultBinding = defaultBinding;
        }
    }

    // Code, not an asset. Renaming an id silently drops every settings.json override of it.
    // Why defaults live here: Docs/Architecture/KEYBINDINGS.md

    /// <summary> Every shortcut the game ships, its default binding, and where it applies. </summary>
    public static class ShortcutCatalog
    {
        // Category keys stay LITERALS, unlike the id-built row labels, so the key audit can see them.
        public static class Category
        {
            public const string Playback = "Playback";
            public const string PlaybackKey = "settings_keybindings_category_playback";
            public const string Edit = "Edit";
            public const string EditKey = "settings_keybindings_category_edit";
            public const string Selection = "Selection";
            public const string SelectionKey = "settings_keybindings_category_selection";
            public const string View = "View";
            public const string ViewKey = "settings_keybindings_category_view";
            public const string Gizmos = "Gizmos";
            public const string GizmosKey = "settings_keybindings_category_gizmos";
            public const string Timeline = "Timeline";
            public const string TimelineKey = "settings_keybindings_category_timeline";
            public const string Navigation = "Navigation";
            public const string NavigationKey = "settings_keybindings_category_navigation";
            public const string Window = "Window";
            public const string WindowKey = "settings_keybindings_category_window";
        }

        /// <summary> The localization key for a category name, or the name itself for one this does
        /// not know - which keeps an unknown header legible rather than blank. </summary>
        public static string CategoryKey(string category)
        {
            switch (category)
            {
                case Category.Playback: return Category.PlaybackKey;
                case Category.Edit: return Category.EditKey;
                case Category.Selection: return Category.SelectionKey;
                case Category.View: return Category.ViewKey;
                case Category.Gizmos: return Category.GizmosKey;
                case Category.Timeline: return Category.TimelineKey;
                case Category.Navigation: return Category.NavigationKey;
                case Category.Window: return Category.WindowKey;
                default: return category;
            }
        }

        private static readonly ShortcutEntry[] EntriesArray =
        {
            Press(ShortcutId.EditorPlayPause, Category.Playback, "Play / Pause", "space"),

            Press(ShortcutId.EditorUndo, Category.Edit, "Undo", "ctrl+z"),
            // Two alternates because both are muscle memory, and neither audience should have to
            // learn the other's.
            Press(ShortcutId.EditorRedo, Category.Edit, "Redo", "ctrl+y|ctrl+shift+z"),
            Press(ShortcutId.EditorSave, Category.Edit, "Save Level", "ctrl+s"),

            Press(ShortcutId.EditorCopy, Category.Edit, "Copy", "ctrl+c"),
            Press(ShortcutId.EditorPaste, Category.Edit, "Paste", "ctrl+v"),
            Press(ShortcutId.EditorDuplicate, Category.Edit, "Duplicate", "ctrl+d"),
            // Ctrl+G for the reason every drawing tool uses it: packing a selection into one
            // placement is grouping, and the author already knows where that lives.
            Press(ShortcutId.EditorPackPrefab, Category.Edit, "Create Prefab From Selection", "ctrl+g"),

            Press(ShortcutId.EditorDelete, Category.Selection, "Delete Selection", "delete"),
            // Held, so it may share Ctrl with the timeline's pan modifier - see ShortcutKind.
            Hold(ShortcutId.EditorMultiSelect, Category.Selection, "Multi-Select Modifier", "ctrl"),
            // Escape is unavailable for this: it is an InputAction on the Cancel usage (KEYBINDINGS.md).
            Press(ShortcutId.EditorDeselect, Category.Selection, "Deselect All", "ctrl+shift+a"),
            // Beside Ctrl+E, which folds a selection - the same finger, and both are "get me out of
            // this level of detail". Ctrl+E itself is taken, hence the Shift.
            Press(ShortcutId.EditorPrefabExit, Category.Selection, "Exit Prefab Mode", "ctrl+shift+e"),

            Press(ShortcutId.EditorSearchContent, Category.View, "Search Content", "ctrl+f"),
            // Ctrl+Shift+P rather than Ctrl+P: the browser owns Ctrl+P on WebGL and will not give
            // it back.
            Press(ShortcutId.EditorSearchCommands, Category.View, "Run Command", "ctrl+shift+p"),

            // Ctrl+arrow, one direction per surface - see ShortcutId's own note for why not a bare
            // arrow. Sharing Ctrl with the multi-select and pan modifiers is not a conflict and is
            // not reported as one: a Hold consumes nothing (see ShortcutKind).
            Press(ShortcutId.EditorToggleLeftPanel, Category.View, "Toggle Left Panel", "ctrl+left_arrow"),
            Press(ShortcutId.EditorToggleRightPanel, Category.View, "Toggle Right Panel", "ctrl+right_arrow"),
            Press(ShortcutId.EditorToggleBottomPanel, Category.View, "Toggle Bottom Panel", "ctrl+down_arrow"),
            Press(ShortcutId.EditorToggleViewportTools, Category.View, "Toggle Viewport Tools", "ctrl+up_arrow"),

            // Hold, not a toggle: a bare key, so EditorPreviewModeService refuses it while a text field has
            // focus (a polled shortcut has no focus scope of its own).
            Hold(ShortcutId.EditorPreview, Category.View, "Preview (hold)", "backquote"),

            // Z X C V B N mirror the toolbar block left to right; a tab with fewer tools drops from the
            // RIGHT, and a press it cannot honour does nothing (TimelineToolShortcuts). KEYBINDINGS.md
            Press(ShortcutId.EditorExpansionCycle, Category.Timeline, "Tool: Cycle Folding", "z"),
            Press(ShortcutId.EditorToolSnap, Category.Timeline, "Tool: Snapping", "x"),
            Press(ShortcutId.EditorToolSelection, Category.Timeline, "Tool: Selection", "c"),
            Press(ShortcutId.EditorToolMarquee, Category.Timeline, "Tool: Marquee", "v"),
            Press(ShortcutId.EditorToolScissors, Category.Timeline, "Tool: Scissors", "b"),
            Press(ShortcutId.EditorToolEdges, Category.Timeline, "Tool: Edges", "n"),
            // Ctrl+E, not a bare letter: it acts on the SELECTION and is pressed from the inspector too.
            Press(ShortcutId.EditorFold, Category.Timeline, "Fold Selection in Timeline", "ctrl+e"),

            // Q W E R T over the tab strip, left to right - see ShortcutId's own note for why the
            // row rather than the digits (those are the gizmos) and why T came free.
            Press(ShortcutId.EditorTabTimelineLevel, Category.Timeline, "Tab: Level Timeline", "q"),
            Press(ShortcutId.EditorTabTimelineLocal, Category.Timeline, "Tab: Local Timeline", "w"),
            Press(ShortcutId.EditorTabTimelineAudio, Category.Timeline, "Tab: Audio Timeline", "e"),
            Press(ShortcutId.EditorTabTimelineEvents, Category.Timeline, "Tab: Events Timeline", "r"),
            Press(ShortcutId.EditorTabTimelinePrefab, Category.Timeline, "Tab: Prefab Timeline", "t"),

            // Shipped UNBOUND on purpose: the tap wants a bare key and the home row went to the tabs.
            Press(ShortcutId.EditorBeatTap, Category.Timeline, "Tap Tempo", ""),
            // The surface the tap belongs to, and now the only way to it from the keyboard.
            Press(ShortcutId.EditorBeatWindow, Category.Timeline, "Beat Grid Window", "shift+t"),

            Hold(ShortcutId.TimelinePanModifier, Category.Timeline, "Pan Modifier (wheel)", "ctrl"),
            Hold(ShortcutId.TimelineZoomModifier, Category.Timeline, "Zoom Modifier (wheel)", "shift"),

            Press(ShortcutId.GizmoNone, Category.Gizmos, "Gizmo: Selection", "digit1"),
            Press(ShortcutId.GizmoPosition, Category.Gizmos, "Gizmo: Position", "digit2"),
            Press(ShortcutId.GizmoRotation, Category.Gizmos, "Gizmo: Rotation", "digit3"),
            Press(ShortcutId.GizmoScale, Category.Gizmos, "Gizmo: Scale", "digit4"),
            Press(ShortcutId.GizmoSize, Category.Gizmos, "Gizmo: Size", "digit5"),
            Press(ShortcutId.GizmoAnchors, Category.Gizmos, "Gizmo: Anchors", "digit6"),
            Press(ShortcutId.GizmoPivot, Category.Gizmos, "Gizmo: Pivot", "digit7"),
            // Last in the strip, first on the keyboard - see ShortcutId for why the digit is zero.
            Press(ShortcutId.GizmoHidden, Category.Gizmos, "Gizmo: Hidden", "digit0"),

            // Global: the one shortcut about the window rather than a screen; desktop-only in the consumer.
            Global(ShortcutId.ToggleFullscreen, Category.Window, "Toggle Fullscreen", "f11"),

            // Menu and Game only: the editor owns Ctrl+S for the level.
            new(ShortcutId.SettingsSave, Category.Window, "Save Settings",
                ShortcutContext.Menu | ShortcutContext.Game, ShortcutKind.Press, "ctrl+s"),

            Nav(ShortcutId.NavigateUp, "Navigate Up", "up_arrow"),
            Nav(ShortcutId.NavigateDown, "Navigate Down", "down_arrow"),
            Nav(ShortcutId.NavigateLeft, "Navigate Left", "left_arrow"),
            Nav(ShortcutId.NavigateRight, "Navigate Right", "right_arrow"),
        };

        private static readonly Dictionary<string, ShortcutEntry> ById = BuildIndex();

        /// <summary> Every entry, in the order the settings screen lays them out. </summary>
        public static IReadOnlyList<ShortcutEntry> Entries => EntriesArray;

        /// <summary> The definition of one shortcut, or false for an id the game does not have -
        /// which is what a settings file written by a newer build carries. </summary>
        public static bool TryGet(string shortcutId, out ShortcutEntry entry)
        {
            entry = default;
            return !string.IsNullOrEmpty(shortcutId) && ById.TryGetValue(shortcutId, out entry);
        }

        /// <summary> Whether the catalog knows this id at all. </summary>
        public static bool Contains(string shortcutId) => TryGet(shortcutId, out _);

        private static ShortcutEntry Press(string id, string category, string label, string binding)
            => new(id, category, label, ShortcutContext.Editor, ShortcutKind.Press, binding);

        private static ShortcutEntry Hold(string id, string category, string label, string binding)
            => new(id, category, label, ShortcutContext.Editor, ShortcutKind.Hold, binding);

        private static ShortcutEntry Nav(string id, string label, string binding)
            => new(id, Category.Navigation, label, ShortcutContext.Global, ShortcutKind.Press, binding);

        private static ShortcutEntry Global(string id, string category, string label, string binding)
            => new(id, category, label, ShortcutContext.Global, ShortcutKind.Press, binding);

        private static Dictionary<string, ShortcutEntry> BuildIndex()
        {
            var index = new Dictionary<string, ShortcutEntry>(EntriesArray.Length);
            foreach (var entry in EntriesArray) index[entry.Id] = entry;
            return index;
        }
    }
}