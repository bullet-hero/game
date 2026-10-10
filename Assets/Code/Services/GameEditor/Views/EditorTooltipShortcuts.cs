using System.Collections.Generic;
using BH.Services.Shared.Keybindings;

namespace BH.Services.GameEditor.Views
{
    // Controls that print a shortcut after their tooltip, keyed by ELEMENT NAME (one row covers every copy
    // of a control), read by TooltipRouter. Not derived from EditorCommandRegistry: commands and buttons
    // drift apart on purpose. Docs/Editor/EDITOR_VIEWS.md "Tooltip shortcuts".

    /// <summary> The editor's control-name to shortcut-id table. </summary>
    public static class EditorTooltipShortcuts
    {
        /// <summary> Every control whose tooltip ends in the shortcut that runs the same thing. </summary>
        public static readonly IReadOnlyDictionary<string, string> Map = new Dictionary<string, string>
        {
            // Viewport tools, left cluster.
            { "undo", ShortcutId.EditorUndo },
            { "redo", ShortcutId.EditorRedo },
            { "save", ShortcutId.EditorSave },
            { "copy", ShortcutId.EditorCopy },
            { "paste", ShortcutId.EditorPaste },
            { "duplicate", ShortcutId.EditorDuplicate },
            { "inspector-delete", ShortcutId.EditorDelete },

            // Flatten Prefab has NO shortcut; Ctrl+G is Pack, the inverse action.

            // Viewport tools, right cluster.
            { "search-content", ShortcutId.EditorSearchContent },
            { "search-commands", ShortcutId.EditorSearchCommands },
            { "open-beat", ShortcutId.EditorBeatWindow },
            { "viewport-tools-toggle", ShortcutId.EditorToggleViewportTools },

            // Transport and the three docked panels. The handles are the only controls whose whole
            // meaning is the shortcut's - an arrow on an edge says nothing on its own.
            { "toggle-play", ShortcutId.EditorPlayPause },
            { "left-panel-handle", ShortcutId.EditorToggleLeftPanel },
            { "right-panel-handle", ShortcutId.EditorToggleRightPanel },
            { "bottom-panel-handle", ShortcutId.EditorToggleBottomPanel },

            // The Z X C V B N block, on every tab that carries it - the magnet and the fold cycle
            // are bound like the four tools, so their tooltips say so like the four tools'.
            { "timeline-tool-selection", ShortcutId.EditorToolSelection },
            { "timeline-tool-edges", ShortcutId.EditorToolEdges },
            { "timeline-tool-scissors", ShortcutId.EditorToolScissors },
            { "timeline-tool-marquee", ShortcutId.EditorToolMarquee },
            { "timeline-snap", ShortcutId.EditorToolSnap },
            { "timeline-expansion-cycle", ShortcutId.EditorExpansionCycle },

            // The beat window's tap button, which used to carry "(hotkey: T)" inside its own
            // localized text - in two languages, and wrong the moment the author rebound it.
            { "beat-tap", ShortcutId.EditorBeatTap },

            // The five tab headers themselves. A Tab element takes a tooltip like any other, and
            // the letter is the whole reason the row exists - nothing on the header says it.
            { "timeline-level-tab", ShortcutId.EditorTabTimelineLevel },
            { "timeline-local-tab", ShortcutId.EditorTabTimelineLocal },
            { "timeline-audio-tab", ShortcutId.EditorTabTimelineAudio },
            { "timeline-events-tab", ShortcutId.EditorTabTimelineEvents },
            { "timeline-prefab-tab", ShortcutId.EditorTabTimelinePrefab },

            // Gizmo modes. GizmoNone is the selection gizmo, which is what `gizmos-selection` is.
            { "gizmos-selection", ShortcutId.GizmoNone },
            { "gizmos-position", ShortcutId.GizmoPosition },
            { "gizmos-rotation", ShortcutId.GizmoRotation },
            { "gizmos-scale", ShortcutId.GizmoScale },
            { "gizmos-size", ShortcutId.GizmoSize },
            { "gizmos-anchors", ShortcutId.GizmoAnchors },
            { "gizmos-pivot", ShortcutId.GizmoPivot },
            { "gizmos-hidden", ShortcutId.GizmoHidden },
        };
    }
}
