namespace BH.Services.GameEditor.Models.Search
{
    // The ids, in one place, so a registration and a call site cannot drift apart on a typo. Shaped
    // like LevelEditorOperation.OperationNameKey ("op_level_object_name") for the same reason that one
    // is: a localization-key-looking string rather than a display string, so the day these get
    // translated nothing has to be renamed.
    //
    // Only ARGUMENT-FREE actions are here - see EditorCommand. "Create Rect Here" is not a command and
    // has no id; "Add Rect", which the toolbar already offers and which places the object by the
    // editor's own rules, is one.

    /// <summary> Ids of the editor's registered commands. </summary>
    public static class EditorCommandIds
    {
        public const string TogglePlay = "cmd_editor_toggle-play";

        public const string Undo = "cmd_editor_undo";
        public const string Redo = "cmd_editor_redo";
        public const string Save = "cmd_editor_save";

        public const string Copy = "cmd_editor_copy";
        public const string Paste = "cmd_editor_paste";
        public const string Duplicate = "cmd_editor_duplicate";
        public const string OpenClipboard = "cmd_editor_open-clipboard";

        public const string DeleteSelection = "cmd_editor_delete-selection";
        public const string SelectionSummary = "cmd_editor_selection-summary";
        public const string Ping = "cmd_editor_ping";
        public const string FoldSelection = "cmd_editor_fold-selection";

        public const string AddRect = "cmd_editor_add-rect";
        public const string AddShape = "cmd_editor_add-shape";
        public const string AddEffect = "cmd_editor_add-effect";
        public const string AddText = "cmd_editor_add-text";
        public const string AddPrefab = "cmd_editor_add-prefab";
        public const string PlacePrefab = "cmd_editor_place-prefab";
        public const string FlattenPrefab = "cmd_editor_flatten-prefab";
        public const string PackPrefab = "cmd_editor_pack-prefab";
        public const string OpenPrefab = "cmd_editor_open-prefab";
        public const string ExitPrefab = "cmd_editor_exit-prefab";
        public const string AddAudio = "cmd_editor_add-audio";

        public const string OpenGenerators = "cmd_editor_open-generators";
        public const string ExportVideo = "cmd_editor_export-video";
        public const string OpenBeatWindow = "cmd_editor_open-beat";
        public const string OpenLevelSettings = "cmd_editor_open-level-settings";
        public const string OpenEditorSettings = "cmd_editor_open-editor-settings";
        public const string OpenSettings = "cmd_editor_open-settings";
        public const string OpenSearchContent = "cmd_editor_open-search-content";
        public const string OpenSearchCommands = "cmd_editor_open-search-commands";
        public const string OpenConsole = "cmd_editor_open-console";

        public const string ToggleMinimizePanels = "cmd_editor_toggle-minimize-panels";
        public const string ToggleViewportTools = "cmd_editor_toggle-viewport-tools";
        public const string ToggleLeftPanel = "cmd_editor_toggle-left-panel";
        public const string ToggleRightPanel = "cmd_editor_toggle-right-panel";
        public const string ToggleBottomPanel = "cmd_editor_toggle-bottom-panel";
        public const string ToggleMute = "cmd_editor_toggle-mute";
        public const string TogglePostProcessing = "cmd_editor_toggle-postprocessing";
        public const string TogglePlayerActive = "cmd_editor_toggle-player";
        public const string ToggleCamera = "cmd_editor_toggle-camera";
        public const string ViewportGrid = "cmd_editor_viewport-grid";
        public const string ViewportColliders = "cmd_editor_viewport-colliders";

        public const string GizmoSelection = "cmd_editor_gizmo-selection";
        public const string GizmoPosition = "cmd_editor_gizmo-position";
        public const string GizmoRotation = "cmd_editor_gizmo-rotation";
        public const string GizmoScale = "cmd_editor_gizmo-scale";
        public const string GizmoSize = "cmd_editor_gizmo-size";
        public const string GizmoAnchors = "cmd_editor_gizmo-anchors";
        public const string GizmoPivot = "cmd_editor_gizmo-pivot";
        public const string GizmoHidden = "cmd_editor_gizmo-hidden";
        public const string GizmoMagnet = "cmd_editor_gizmo-magnet";

        // LOCALIZATION KEYS, not captions - the palette prints a category under every result, so it
        // was the one line of a translated row still reading English. A command's own LABEL resolves
        // through EditorCommandRegistry.GetLabel against its id; a category has no id, so the key is
        // the constant.

        /// <summary>Categories, which the palette groups and matches nothing against.</summary>
        public static class Category
        {
            public const string Playback = "cmd_category_playback";
            public const string Edit = "cmd_category_edit";
            public const string Create = "cmd_category_create";
            public const string Selection = "cmd_category_selection";
            public const string View = "cmd_category_view";
            public const string Gizmos = "cmd_category_gizmos";
            public const string Level = "cmd_category_level";
        }
    }
}