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

        /// <summary>English, drawn as-is until the string table has an id for <see cref="LabelKey"/>.</summary>
        public readonly string Label;

        // Carried from day one and read by nothing yet. The keys only exist once someone adds the
        // rows to the localization sheet and pulls the minted numeric ids back, and populating this
        // now makes that a data change rather than a code change.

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
        public static class Category
        {
            public const string Playback = "Playback";
            public const string Edit = "Edit";
            public const string Selection = "Selection";
            public const string View = "View";
            public const string Gizmos = "Gizmos";
            public const string Timeline = "Timeline";
            public const string Navigation = "Navigation";
            public const string Window = "Window";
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

            // V / N / C, the set every non-linear editor already uses for pointer, trim and razor -
            // and three letters nothing else here wants (Ctrl+C and Ctrl+V are taken, the bare keys
            // are not; T is Tap Tempo, which is why Trim is not on it). They act on the timeline in
            // the tab that is up and do NOTHING where that timeline has no such tool, rather than
            // falling back onto Selection - see TimelineToolShortcuts.
            Press(ShortcutId.EditorToolSelection, Category.Timeline, "Tool: Selection", "v"),
            Press(ShortcutId.EditorToolTrim, Category.Timeline, "Tool: Trim", "n"),
            Press(ShortcutId.EditorToolBlade, Category.Timeline, "Tool: Blade", "c"),
            // Ctrl+E rather than a bare letter: folding acts on the SELECTION, which means it is
            // pressed while the author is somewhere in the inspector or the hierarchy as often as
            // on the timeline itself, and every bare key in this category is already a tool or the
            // tap. E for expand, and nothing else here wants it.
            Press(ShortcutId.EditorFold, Category.Timeline, "Fold Selection in Timeline", "ctrl+e"),

            // A bare key rather than a combination: it is pressed dozens of times in a row, in time
            // with the music, and a modifier would be held down through the whole run.
            Press(ShortcutId.EditorBeatTap, Category.Timeline, "Tap Tempo", "t"),
            // Beside the tap it opens the surface for: t taps, shift+t is where tapping happens.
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

            // F11 BECAUSE EVERY OTHER WINDOW ON THE DESKTOP USES IT, and nothing in this game
            // competes for it - it is the one shortcut a player arrives already knowing. Global,
            // so it answers on every screen; whether it does anything at all is the consumer's
            // question, and the answer is "on desktop", where a window exists to be resized.
            Global(ShortcutId.ToggleFullscreen, Category.Window, "Toggle Fullscreen", "f11"),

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
