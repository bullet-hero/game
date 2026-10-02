namespace BH.Services.Shared.Keybindings
{
    // const string rather than an enum, and for the same reason EditorCommandIds is: these are the
    // KEYS of a dictionary in a file people edit. An unknown id there has to be a warning the
    // resolver ignores, not a cast that fails, and an id that is retired has to keep decoding to
    // nothing rather than silently becoming whichever enum member inherited its number.
    //
    // The dot-separated prefix is a namespace, not a hierarchy anything walks: it is what makes an
    // id readable in a diff and what the settings screen groups by when the catalog's own Category
    // is not enough. Renaming one is a breaking change for every settings.json that carries it, so
    // treat these like the SDK treats Names.

    /// <summary> Every shortcut the game has, addressed by the id its binding is stored under. </summary>
    public static class ShortcutId
    {
        #region Editor

        public const string EditorPlayPause = "editor.play_pause";

        public const string EditorUndo = "editor.undo";
        public const string EditorRedo = "editor.redo";
        public const string EditorSave = "editor.save";

        public const string EditorCopy = "editor.copy";
        public const string EditorPaste = "editor.paste";
        public const string EditorDuplicate = "editor.duplicate";
        public const string EditorPackPrefab = "editor.pack_prefab";
        public const string EditorDelete = "editor.delete";

        public const string EditorSearchContent = "editor.search_content";
        public const string EditorSearchCommands = "editor.search_commands";

        // The timeline's four tools. Bare letters like the gizmo digits beside them, and for the
        // same reason: they are pressed constantly while editing, and a modifier held through every
        // press is what makes a tool palette not worth using from the keyboard.
        public const string EditorToolSelection = "editor.tool_selection";
        public const string EditorToolEdges = "editor.tool_edges";
        public const string EditorToolScissors = "editor.tool_scissors";
        public const string EditorToolMarquee = "editor.tool_marquee";

        // THE TWO TOGGLES BESIDE THEM, on the same rung and for the same reason. Z X C V B N is one
        // block on the keyboard and one block on every timeline's toolbar, left to right: fold,
        // magnet, Selection, Marquee, Scissors, Edges. A timeline that carries fewer tools drops
        // them from the RIGHT (Local has Z X C V and nothing else), so the block never gains a hole
        // and the four letters an author presses most never move between tabs.
        public const string EditorToolSnap = "editor.tool_snap";
        public const string EditorExpansionCycle = "editor.expansion_cycle";

        public const string EditorFold = "editor.fold";

        // THE FIVE TIMELINE TABS, LEFT TO RIGHT ON THE HOME ROW, and the order is the whole
        // mnemonic: Q W E R T sit over lvl / lcl / aud / evt / pfb exactly as the tab strip draws
        // them. Bare letters like the tools beside them and for the same reason - a tab is switched
        // dozens of times a minute while editing - which is also why they go through the same focus
        // refusal (EditorInputRoles.ResolveShortcut) rather than reaching the panel service raw.
        //
        // T IS WHAT TAP TEMPO GAVE UP. The tap had it because it is pressed in time with the music
        // and cannot hold a modifier; it is still reachable from the Beat Grid window on Shift+T,
        // which is where tapping actually happens, so it ships unbound rather than moved onto a
        // letter nobody would guess.

        public const string EditorTabTimelineLevel = "editor.tab_timeline_level";
        public const string EditorTabTimelineLocal = "editor.tab_timeline_local";
        public const string EditorTabTimelineAudio = "editor.tab_timeline_audio";
        public const string EditorTabTimelineEvents = "editor.tab_timeline_events";
        public const string EditorTabTimelinePrefab = "editor.tab_timeline_prefab";
        public const string EditorBeatTap = "editor.beat_tap";
        public const string EditorBeatWindow = "editor.beat_window";

        // ONE FAMILY ON THE FOUR ARROWS, and the direction IS the answer: left, right and down name
        // the panels docked on those edges, up names the tool clusters floating over the viewport -
        // the one arrow with no panel behind it. Nothing has to be remembered.
        //
        // Ctrl rather than a bare arrow, and the reason is that these are POLLED and therefore have
        // no focus scope. The nav.* family already ships on the bare arrows, but it is matched
        // against a KeyDownEvent and so reaches the hierarchy only while the hierarchy holds focus;
        // these fire wherever the author is looking, so bare arrows would fold a panel every time a
        // selection was walked down a list - and would still steer the preview avatar, whose Move is
        // on the arrows too.

        public const string EditorToggleLeftPanel = "editor.panel_left";
        public const string EditorToggleRightPanel = "editor.panel_right";
        public const string EditorToggleBottomPanel = "editor.panel_bottom";

        /// <summary>The viewport's own tool clusters - no panel, hence the fourth arrow.</summary>
        public const string EditorToggleViewportTools = "editor.viewport_tools";

        /// <summary>Held, not pressed - the "and this one too" modifier.</summary>
        public const string EditorMultiSelect = "editor.multi_select";

        // THE KEYBOARD HALF OF TWO CONTROLS THAT ALREADY EXISTED. Both are one press of a button in
        // the viewport's tool overlay (multi-select-status, prefab-mode-status), and that overlay is
        // hideable and a long way from the timeline - which is exactly where a keyframe selection is
        // built and where dropping it is wanted most.

        /// <summary>Drops every selection at once - objects, keyframes, audio and beat.</summary>
        public const string EditorDeselect = "editor.deselect";

        /// <summary>Leaves every open Prefab Mode session, back out to the level.</summary>
        public const string EditorPrefabExit = "editor.prefab_exit";

        /// <summary>Held, not pressed - everything the editor draws OVER the level gets out of the
        /// way for as long as it is down.</summary>
        public const string EditorPreview = "editor.preview";

        #endregion

        #region Gizmos

        public const string GizmoNone = "editor.gizmo.none";
        public const string GizmoPosition = "editor.gizmo.position";
        public const string GizmoRotation = "editor.gizmo.rotation";
        public const string GizmoScale = "editor.gizmo.scale";
        public const string GizmoSize = "editor.gizmo.size";
        public const string GizmoAnchors = "editor.gizmo.anchors";
        public const string GizmoPivot = "editor.gizmo.pivot";

        // DIGIT ZERO, BELOW THE ONE, and the keyboard says the rest: the gizmo digits run 1..7 left
        // to right along the strip, and the rung with LESS drawn than the selection gizmo sits one
        // step before it. Zero is also the only digit the row had left.
        public const string GizmoHidden = "editor.gizmo.hidden";

        #endregion

        #region Timeline

        /// <summary>Held: this modifier plus the wheel scrolls the timeline sideways.</summary>
        public const string TimelinePanModifier = "timeline.pan_modifier";

        /// <summary>Held: this modifier plus the wheel zooms the timeline.</summary>
        public const string TimelineZoomModifier = "timeline.zoom_modifier";

        #endregion

        #region Window

        // THE ONE SHORTCUT THAT IS NOT ABOUT THE GAME AT ALL. It belongs to the window the game is
        // drawn in, which is why it is Global rather than owned by a screen and why it is the only
        // entry whose id carries no screen in it - the same gesture on the menu, in a run and in
        // the editor, because the thing it acts on is the same in all three.

        /// <summary>Desktop only - a phone has one window and it is the screen.</summary>
        public const string ToggleFullscreen = "window.toggle_fullscreen";

        /// <summary>Writes settings.json now, while the settings screen is open. Not in the editor's
        /// context, where the same keys save the level.</summary>
        public const string SettingsSave = "window.settings_save";

        #endregion

        #region Navigation

        // One family for every list-shaped surface - the timelines, the frame hierarchy, the raw
        // view - even though left/right seeks in one and folds in the others. Someone rebinding
        // "navigate left" means it everywhere, and splitting it would put four more near-identical
        // rows on the settings screen to express a distinction nobody asked for.

        public const string NavigateUp = "nav.up";
        public const string NavigateDown = "nav.down";
        public const string NavigateLeft = "nav.left";
        public const string NavigateRight = "nav.right";

        #endregion
    }
}