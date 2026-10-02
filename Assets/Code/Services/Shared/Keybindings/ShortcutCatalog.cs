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

    // Press and Hold are not two flavours of the same thing, and the difference decides both how a
    // binding matches (ShortcutBinding's two Matches methods) and whether two bindings conflict at
    // all. A Hold consumes nothing: two held shortcuts may share a modifier, and one may share it
    // with a pressed shortcut, because holding Ctrl is not an event anybody claims.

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

        // BUILT FROM THE ID, which no scanner can follow: `Audit Orphan Entries` lists all 37 of
        // these as unreferenced, and that is accepted rather than fixed. The alternative is 37 more
        // literals kept in step with 37 ids by hand, and the id is already the thing that names a
        // shortcut. The eight CATEGORY keys are literals for the opposite reason - see Category.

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

    // The shipped defaults, and the only place that knows a shortcut exists at all. It is code
    // rather than an asset for the reason InputPlatformRules states in its own header: the very
    // first settings file is built before any asset could have loaded, and an asset that failed to
    // load would leave the player with no shortcuts and no way to say so.
    //
    // A settings file stores only what DIFFERS from this, which is what makes improving a default
    // reach everyone who never rebound it - and what makes "reset" a removal rather than a write.
    // Adding an entry here is therefore always safe; renaming an existing id is not, since every
    // settings.json carrying that id silently stops applying.

    /// <summary> Every shortcut the game ships, its default binding, and where it applies. </summary>
    public static class ShortcutCatalog
    {
        // A CATEGORY CARRIES ITS KEY AS A LITERAL, and a row's does not. ShortcutEntry.LabelKey is
        // BUILT from the id, which makes it invisible to LocalizationKeyAudit - the price paid once,
        // for 37 rows, because an id is the only thing that can name them. There is no such excuse
        // for eight headers, and a literal is what lets `Audit Keys` fail the build on a header
        // whose text was never written.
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
            // Ctrl+Shift+A is where every drawing tool puts "deselect all", so it costs nothing to
            // learn. Escape was the other candidate and is not available: it is an InputAction on
            // the Cancel usage rather than a catalog entry (see KEYBINDINGS.md), the editor already
            // spends it on the settings screen, and a timeline marquee spends it again.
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

            // HELD RATHER THAN TOGGLED, and that is the whole feature: the author wants to see the
            // level with nothing in front of it for a second, not to enter a mode they then have to
            // leave. Backquote because it is the one key no panel, field or timeline wants, and it
            // is where every engine puts "get out of the way".
            //
            // A bare key with no modifier, so it must never fire while a text field has focus -
            // EditorPreviewModeService is what refuses it there, since a polled shortcut has no
            // focus scope of its own (see ShortcutId's note on the arrow family).
            Hold(ShortcutId.EditorPreview, Category.View, "Preview (hold)", "backquote"),

            // Z X C V B N, ONE BLOCK ON THE KEYBOARD MATCHING ONE BLOCK ON THE TOOLBAR, left to
            // right: fold, magnet, Selection, Marquee, Scissors, Edges - and that mapping is the
            // whole rule, which is why it outranks the V/N/C set non-linear editors use for
            // pointer/trim/razor. The order is by how often a tool is pressed, so the two an author
            // lives in (Selection, Marquee) sit under the strongest fingers.
            //
            // A TIMELINE WITH FEWER TOOLS DROPS THEM FROM THE RIGHT - Local has Z X C V and no
            // B or N - so the block never gains a hole and no letter means a different tool
            // depending on which tab is up. A press the active tab cannot honour does NOTHING
            // rather than falling back onto Selection; see TimelineToolShortcuts.
            Press(ShortcutId.EditorExpansionCycle, Category.Timeline, "Tool: Cycle Folding", "z"),
            Press(ShortcutId.EditorToolSnap, Category.Timeline, "Tool: Snapping", "x"),
            Press(ShortcutId.EditorToolSelection, Category.Timeline, "Tool: Selection", "c"),
            Press(ShortcutId.EditorToolMarquee, Category.Timeline, "Tool: Marquee", "v"),
            Press(ShortcutId.EditorToolScissors, Category.Timeline, "Tool: Scissors", "b"),
            Press(ShortcutId.EditorToolEdges, Category.Timeline, "Tool: Edges", "n"),
            // Ctrl+E rather than a bare letter: folding acts on the SELECTION, which means it is
            // pressed while the author is somewhere in the inspector or the hierarchy as often as
            // on the timeline itself, and every bare key in this category is already a tool or the
            // tap. E for expand, and nothing else here wants it.
            Press(ShortcutId.EditorFold, Category.Timeline, "Fold Selection in Timeline", "ctrl+e"),

            // Q W E R T over the tab strip, left to right - see ShortcutId's own note for why the
            // row rather than the digits (those are the gizmos) and why T came free.
            Press(ShortcutId.EditorTabTimelineLevel, Category.Timeline, "Tab: Level Timeline", "q"),
            Press(ShortcutId.EditorTabTimelineLocal, Category.Timeline, "Tab: Local Timeline", "w"),
            Press(ShortcutId.EditorTabTimelineAudio, Category.Timeline, "Tab: Audio Timeline", "e"),
            Press(ShortcutId.EditorTabTimelineEvents, Category.Timeline, "Tab: Events Timeline", "r"),
            Press(ShortcutId.EditorTabTimelinePrefab, Category.Timeline, "Tab: Prefab Timeline", "t"),

            // SHIPPED UNBOUND, and that is a default rather than an omission: the tap wants a bare
            // key (it is pressed in time with the music, so a modifier would be held through the
            // whole run) and the home row went to the tabs. The Beat Grid window below is where
            // tapping is actually done and carries a button for it, so the gesture is not lost - and
            // an author who wants the key back binds one, which is the whole point of the catalog
            // being defaults rather than constants.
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

            // F11 BECAUSE EVERY OTHER WINDOW ON THE DESKTOP USES IT, and nothing in this game
            // competes for it - it is the one shortcut a player arrives already knowing. Global,
            // so it answers on every screen; whether it does anything at all is the consumer's
            // question, and the answer is "on desktop", where a window exists to be resized.
            Global(ShortcutId.ToggleFullscreen, Category.Window, "Toggle Fullscreen", "f11"),

            // CTRL+S BECAUSE IT IS WHAT SAVE IS EVERYWHERE, and the editor already owns it for the
            // level - so this one lives in the menu's and the game's contexts only. Settings opened
            // over the editor keep saving the level on Ctrl+S; settings are written on every change
            // anyway, so the shortcut is a "make sure", not the only way a change lands.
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