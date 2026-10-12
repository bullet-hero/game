using System.Collections.Generic;
using BH.Services.GameEditor.Models.Search;

namespace BH.Services.GameEditor.Agent
{
    // Every EditorCommandIds constant is in exactly one of the two tables (AgentCommandWhitelistTests), so a
    // new command cannot reach the AI unreviewed: adding one fails the test until it is placed here.

    /// <summary> Which editor commands the AI may run, and why every other one is not. </summary>
    public static class AgentCommandWhitelist
    {
        private const string Clipboard = "The clipboard is the author's.";
        private const string View = "It changes what the author sees, not the level.";
        private const string Window = "It opens a window or a picker the AI cannot answer.";
        private const string Batch = "edit_batch does it with explicit ids and frames.";
        private const string Playhead = "Use playback_set to play or pause, playhead_set to move the playhead.";

        /// <summary> The commands the AI may run, with what each does for it. </summary>
        public static readonly IReadOnlyDictionary<string, string> Allowed = new Dictionary<string, string>
        {
            [EditorCommandIds.Duplicate] =
                "Copies the selected objects as one undo step, the copies starting at the author's playhead " +
                "(move it first with playhead_set) with their timing kept relative; set the selection first " +
                "with selection_set. Touches no clipboard buffer.",
        };

        /// <summary> The commands the AI may not run, each with the reason and what to use instead. </summary>
        public static readonly IReadOnlyDictionary<string, string> Excluded = new Dictionary<string, string>
        {
            [EditorCommandIds.TogglePlay] = Playhead,

            [EditorCommandIds.Undo] = "Use history_undo, which names the step.",
            [EditorCommandIds.Redo] = "Use history_redo, which names the step.",
            [EditorCommandIds.Save] = "Use level_save.",

            [EditorCommandIds.Copy] = Clipboard,
            [EditorCommandIds.Paste] = Clipboard,
            [EditorCommandIds.OpenClipboard] = Clipboard,

            [EditorCommandIds.DeleteSelection] = "Use edit_batch delete, which names the objects.",
            [EditorCommandIds.SelectionSummary] = "Use selection_set; this toggles multi-select mode.",
            [EditorCommandIds.Ping] = View,
            [EditorCommandIds.FoldSelection] = View,

            [EditorCommandIds.AddRect] = "Use edit_batch create: this one lands at the author's playhead.",
            [EditorCommandIds.AddShape] = "Use edit_batch create: this one lands at the author's playhead.",
            [EditorCommandIds.AddEffect] = "Use edit_batch create: this one lands at the author's playhead.",
            [EditorCommandIds.AddText] = "Use edit_batch create: this one lands at the author's playhead.",
            [EditorCommandIds.AddPrefab] = "Use edit_batch create with type prefab.",
            [EditorCommandIds.PlacePrefab] = Window,
            [EditorCommandIds.FlattenPrefab] = "Asks the author to confirm; use edit_batch prefab_flatten.",
            [EditorCommandIds.PackPrefab] = "Use edit_batch prefab_pack, which names the objects.",
            [EditorCommandIds.OpenPrefab] = "Use prefab_mode_enter.",
            [EditorCommandIds.ExitPrefab] = "Use prefab_mode_exit.",
            [EditorCommandIds.AddAudio] = "Use edit_batch audiotrack.",

            [EditorCommandIds.OpenGenerators] = Window,
            [EditorCommandIds.ExportVideo] = "An export writes files and holds the editor for minutes.",
            [EditorCommandIds.OpenBeatWindow] = Window,
            [EditorCommandIds.OpenLevelSettings] = View,
            [EditorCommandIds.OpenEditorSettings] = View,
            [EditorCommandIds.OpenSettings] = View,
            [EditorCommandIds.OpenSearchContent] = Window,
            [EditorCommandIds.OpenSearchCommands] = Window,
            [EditorCommandIds.OpenConsole] = View,

            [EditorCommandIds.ToggleMinimizePanels] = View,
            [EditorCommandIds.ToggleViewportTools] = View,
            [EditorCommandIds.ToggleLeftPanel] = View,
            [EditorCommandIds.ToggleRightPanel] = View,
            [EditorCommandIds.ToggleBottomPanel] = View,
            [EditorCommandIds.ToggleMute] = "It changes what the author hears, not the level.",
            [EditorCommandIds.TogglePostProcessing] = View,
            [EditorCommandIds.TogglePlayerActive] = View,
            [EditorCommandIds.ToggleCamera] = View,
            [EditorCommandIds.ViewportGrid] = View,
            [EditorCommandIds.ViewportColliders] = View,

            [EditorCommandIds.GizmoSelection] = View,
            [EditorCommandIds.GizmoPosition] = View,
            [EditorCommandIds.GizmoRotation] = View,
            [EditorCommandIds.GizmoScale] = View,
            [EditorCommandIds.GizmoSize] = View,
            [EditorCommandIds.GizmoAnchors] = View,
            [EditorCommandIds.GizmoPivot] = View,
            [EditorCommandIds.GizmoHidden] = View,
            [EditorCommandIds.GizmoMagnet] = View,
        };

        public static bool IsAllowed(string id) => id != null && Allowed.ContainsKey(id);

        /// <summary> Why a command is off limits, or null when it is allowed or unknown. </summary>
        public static string ReasonExcluded(string id)
            => id != null && Excluded.TryGetValue(id, out var reason) ? reason : null;
    }
}
