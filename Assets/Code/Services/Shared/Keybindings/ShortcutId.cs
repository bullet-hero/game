namespace BH.Services.Shared.Keybindings
{
    // const string, not an enum: these are dictionary KEYS in a user-edited file, so an unknown or
    // retired id must be ignored, not cast. Renaming one breaks every settings.json carrying it.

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

        // The two toggles beside the tools: Z X C V B N is one block on the keyboard and on every toolbar.
        public const string EditorToolSnap = "editor.tool_snap";
        public const string EditorExpansionCycle = "editor.expansion_cycle";

        public const string EditorFold = "editor.fold";

        // Tabs Q W E R T sit over lvl / lcl / aud / evt / pfb as the strip draws them; T was Tap Tempo's.
        // Bare letters: same focus refusal as the tools (EditorInputRoles.ResolveShortcut).

        public const string EditorTabTimelineLevel = "editor.tab_timeline_level";
        public const string EditorTabTimelineLocal = "editor.tab_timeline_local";
        public const string EditorTabTimelineAudio = "editor.tab_timeline_audio";
        public const string EditorTabTimelineEvents = "editor.tab_timeline_events";
        public const string EditorTabTimelinePrefab = "editor.tab_timeline_prefab";
        public const string EditorBeatTap = "editor.beat_tap";
        public const string EditorBeatWindow = "editor.beat_window";

        // Ctrl+arrows because these are POLLED with no focus scope; bare arrows belong to nav.* and the
        // preview avatar. Left, right, down name docked panels, up the floating tool clusters.

        public const string EditorToggleLeftPanel = "editor.panel_left";
        public const string EditorToggleRightPanel = "editor.panel_right";
        public const string EditorToggleBottomPanel = "editor.panel_bottom";

        /// <summary>The viewport's own tool clusters - no panel, hence the fourth arrow.</summary>
        public const string EditorToggleViewportTools = "editor.viewport_tools";

        /// <summary>Held, not pressed - the "and this one too" modifier.</summary>
        public const string EditorMultiSelect = "editor.multi_select";

        // Keyboard half of two buttons (multi-select-status, prefab-mode-status) in a hideable overlay.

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

        // Not about the game: it belongs to the window, hence Global and the only id carrying no screen.

        /// <summary>Desktop only - a phone has one window and it is the screen.</summary>
        public const string ToggleFullscreen = "window.toggle_fullscreen";

        /// <summary>Writes settings.json now, while the settings screen is open. Not in the editor's
        /// context, where the same keys save the level.</summary>
        public const string SettingsSave = "window.settings_save";

        #endregion

        #region Navigation

        // One family for every list-shaped surface: rebinding "navigate left" means it everywhere.

        public const string NavigateUp = "nav.up";
        public const string NavigateDown = "nav.down";
        public const string NavigateLeft = "nav.left";
        public const string NavigateRight = "nav.right";

        #endregion
    }
}