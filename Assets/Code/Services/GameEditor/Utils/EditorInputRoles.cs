using System;
using BH.SDK.Models.Enums.Controls;
using BH.Services.GameEditor.Services;
using UnityEngine.UIElements;
using MouseButton = BH.SDK.Models.Enums.Controls.MouseButton;

namespace BH.Services.GameEditor.Utils
{
    /// <summary> Which part of the editor a gesture landed on. </summary>
    public enum EditorSurface
    {
        /// <summary>The inframe canvas - the only surface the preview avatar competes for.</summary>
        Viewport,

        /// <summary>Any of the five bottom-panel timelines, clips and empty space alike.</summary>
        Timeline,

        /// <summary>The frame hierarchy's rows.</summary>
        Hierarchy,

        /// <summary>The right panel's inspector tabs.</summary>
        Inspector,

        /// <summary>A resource row in the Level Settings tabs.</summary>
        ResourceList,
    }

    /// <summary> What a press that is not the primary one does. </summary>
    public enum PressRole
    {
        None,
        ContextMenu,

        /// <summary>Belongs to the preview avatar, and this screen must keep its hands off it.</summary>
        AvatarSteering,
    }

    /// <summary> What holding a pointer still on something does. </summary>
    public enum HoldRole
    {
        None,

        /// <summary>Kept for the record: this is what a hold used to do before the context menu
        /// took the gesture over, and no branch returns it any more.</summary>
        MultiSelect,

        ContextMenu,
    }

    /// <summary> What the primary drag over a timeline's content does. </summary>
    public enum TimelineDragRole
    {
        /// <summary>Moves the viewport - what a timeline drag always did.</summary>
        Pan,

        /// <summary>Draws a selection box over the frame/lane grid.</summary>
        Marquee,
    }

    /// <summary> What one click on a selectable item does to the selection. </summary>
    public enum SelectionClickAction
    {
        /// <summary>Drop whatever was selected and select this alone.</summary>
        Replace,

        /// <summary>Add this to the selection, or remove it if it was already in.</summary>
        Toggle,
    }

    /// <summary> The editor's polled shortcuts, which fire regardless of UI Toolkit focus. </summary>
    public enum EditorShortcut
    {
        Delete,
        PlayPause,
        Undo,
        Redo,
        Save,
        GizmoDigit,
        Copy,
        Paste,
        Duplicate,
        PackPrefab,
        Fold,
        ContextMenu,
        BeatTap,
        BeatWindow,
        SearchContent,
        SearchCommands,
        TogglePanel,
        ToggleViewportTools,
        TimelineTool,
        TimelineTab,
    }

    /// <summary> Which selections one Delete press acts on. </summary>
    [Flags]
    public enum DeleteTargets : byte
    {
        None = 0,
        Keyframes = 1 << 0,
        Objects = 1 << 2,
        AudioTracks = 1 << 3,
        BeatSegments = 1 << 4,
    }

    // Who owns a given input in this editor, in one table. No signature takes a VisualElement or an
    // InputAction (untestable in EditMode); live sensors pass a bool. Mouse: primary for the editor; finger:
    // takes turns; pen: sides with the mouse. Docs/Editor/EDITOR_VIEWS.md.

    /// <summary>
    /// Every rule deciding which editor feature a given press, hold or shortcut belongs to.
    /// </summary>
    public static class EditorInputRoles
    {
        #region Pointer

        /// <summary>PointerDownEvent.button, which carries no enum of its own.</summary>
        public const int LeftButton = 0;

        public const int RightButton = 1;
        public const int MiddleButton = 2;

        /// <summary>Which button steers the preview avatar while the editor is up - the primary one
        /// belongs to the viewport (pan, select, gizmo drags), so steering takes the other.</summary>
        public const MouseButton AvatarSteeringButton = MouseButton.Right;

        // The viewport's hole: while the avatar exists every touch belongs to it (no pan, pinch, tap-select
        // or gizmo drag). Editing continues through the hierarchy, the timelines and the inspector.

        /// <summary>
        /// Which of the viewport's three jobs one pointer press may do. <paramref name="pointerType"/>
        /// is <see cref="PointerType"/>'s own string; <paramref name="avatarOwnsTouch"/> is whether the
        /// editor's preview player currently exists.
        /// </summary>
        public static ViewportPointerRoles ResolveViewportRoles(string pointerType, int button,
            bool avatarOwnsTouch)
        {
            if (pointerType == PointerType.touch)
                return avatarOwnsTouch ? ViewportPointerRoles.None : ViewportPointerRoles.All;

            if (pointerType != PointerType.mouse) return ViewportPointerRoles.All;

            return new ViewportPointerRoles(
                pans: button is LeftButton or MiddleButton,
                interacts: button == LeftButton,
                selects: button == LeftButton);
        }

        // A lone finger MAY draw a box here, unlike in the viewport, so pointerType stays in the signature:
        // no avatar competes and the view has other ways to move (pinch, surviving finger, scrollbars, middle
        // button). Only the MAIN area answers Marquee, not the ruler or gutter.

        /// <summary>
        /// What the primary drag over a timeline does. <paramref name="pointerType"/> is
        /// <see cref="PointerType"/>'s own string, <paramref name="marqueeToolActive"/> whether the
        /// Marquee tool is the one this timeline resolved, and <paramref name="isMainArea"/> whether
        /// the press landed on the content rather than on the ruler or the lane gutter.
        /// </summary>
        public static TimelineDragRole ResolveTimelineDrag(string pointerType, int button,
            bool marqueeToolActive, bool isMainArea)
        {
            if (!isMainArea) return TimelineDragRole.Pan;
            if (!marqueeToolActive) return TimelineDragRole.Pan;
            if (button != LeftButton) return TimelineDragRole.Pan;

            // Every pointer type answers the same from here, which is itself the record: a finger
            // was considered and kept, rather than never asked about.
            return TimelineDragRole.Marquee;
        }

        // The avatar reaches exactly one surface. Everywhere else the secondary button is free
        // whether a preview player exists or not, and a menu that disappeared from the hierarchy
        // because something unrelated was switched on in the viewport would be unexplainable.

        /// <summary>
        /// What a non-primary press does - the context menu, or nothing because it belongs to the
        /// preview avatar. <paramref name="avatarActive"/> is whether that avatar currently exists.
        /// </summary>
        public static PressRole ResolveSecondaryPress(EditorSurface surface, string pointerType,
            int button, bool avatarActive)
        {
            if (pointerType == PointerType.touch) return PressRole.None; // no second button to press
            if (button != RightButton) return PressRole.None;

            if (surface == EditorSurface.Viewport && avatarActive) return PressRole.AvatarSteering;
            return PressRole.ContextMenu;
        }

        // A hold opens the menu on EVERY pointer, the mouse included: the gesture a phone teaches must not be
        // denied on a desktop. Cost: a press still for Selection.LongPressDelay before a drag opens a menu
        // (LongPressMoveThreshold decides "still"). In the viewport a held finger belongs to the avatar.

        /// <summary> What holding a pointer still on <paramref name="surface"/> does. </summary>
        public static HoldRole ResolveHold(EditorSurface surface, string pointerType, bool avatarActive)
        {
            if (pointerType == PointerType.touch && surface == EditorSurface.Viewport && avatarActive)
                return HoldRole.None;

            return HoldRole.ContextMenu;
        }

        // The input is ONE bool, not "was Ctrl held": a finger has no Ctrl, so the collapse happens once in
        // MultiSelectModeService.AdditiveClick. A non-additive click on an ALREADY-selected item is NOT
        // decided here: the viewport and events timeline toggle it off, the level timeline re-selects it.

        /// <summary> What one click on a selectable item does to the selection. </summary>
        public static SelectionClickAction ResolveSelectionClick(bool additive)
            => additive ? SelectionClickAction.Toggle : SelectionClickAction.Replace;

        // A pinch is not a click: the finger left down restarts the gesture and zeroes the travel the click
        // tolerance measures, so its release would select whatever it rests on. Only the gesture's own
        // history can answer, hence a fifth input rather than one derived from the other four.

        /// <summary> Whether releasing a pointer still selects. Every argument is a fact about that one
        /// gesture: <paramref name="selects"/> is the role it was given, <paramref name="claimed"/> a
        /// gizmo drag that took it over, <paramref name="longPressFired"/> a context menu already opened
        /// through it, <paramref name="pinched"/> a second pointer that joined it at any point, and
        /// <paramref name="movedBeyondClick"/> travel past the click tolerance. </summary>
        public static bool ResolveReleaseSelects(bool selects, bool claimed, bool longPressFired,
            bool pinched, bool movedBeyondClick)
            => selects && !claimed && !longPressFired && !pinched && !movedBeyondClick;

        #endregion

        #region Keyboard

        // The keys this screen takes from the control core come from the live binding (EditorAvatarService,
        // ShortcutKeyBindingMaskBridge): play/pause is rebindable, so a constant would go stale.

        // Shortcuts are polled against the keyboard, so they would fire while typing in a focused UI Toolkit
        // field (Delete in a rename also deletes the object). All seven answer alike; the shortcut stays a
        // parameter so one needing an exception has a place to be written without changing call sites.

        /// <summary> Whether a shortcut may act, given where UI Toolkit focus currently is. </summary>
        public static bool ResolveShortcut(EditorShortcut shortcut, bool isEditingText)
        {
            _ = shortcut;
            return !isEditingText;
        }

        // Arrows are bound to Move alongside WASD and the preview avatar keeps moving whatever holds focus
        // (EditorAvatarService.DriveAvatarGated), so while an avatar exists the arrows are its own, taken
        // from the timelines outright (a key has no surface): the keyboard half of the pointer rule above.

        /// <summary> Whether the timelines' arrow-key navigation may act.
        /// <paramref name="avatarActive"/> is whether the editor's preview player currently exists. </summary>
        public static bool ResolveTimelineNavigation(bool avatarActive, bool isEditingText)
            => !avatarActive && !isEditingText;

        #endregion

        #region Action priority

        // Delete acts on the most specific selection: a keyframe is narrower than its object
        // (KeySelectionService exclusivity only makes the chain unreachable). NO PREFAB-MODE ARM: object
        // selection is scope-relative. Objects and audio tracks are independent sets, returned together.

        /// <summary> Which selections one Delete press acts on. </summary>
        public static DeleteTargets ResolveDeleteTargets(bool hasKeyframes, bool hasObjects,
            bool hasAudioTracks, bool hasBeatSegments = false)
        {
            if (hasKeyframes) return DeleteTargets.Keyframes;

            var targets = DeleteTargets.None;
            if (hasObjects) targets |= DeleteTargets.Objects;
            if (hasAudioTracks) targets |= DeleteTargets.AudioTracks;

            // Beat segments join objects and audio tracks (independent selections on different tabs).
            // Exclusive with keyframes only because EventsTimelineView clears each when the other fills.
            if (hasBeatSegments) targets |= DeleteTargets.BeatSegments;
            return targets;
        }

        // PASTE is routed by the ACTIVE TIMELINE, COPY by the SELECTION: a paste lands where the author
        // looks, a copy has a source (reading the tab for both copied NOTHING for an object selected on the
        // Local tab). Buffers stay per timeline. What a buffer HOLDS: ClipboardDomainPolicy.

        /// <summary> Which domain the given bottom-panel tab copies and pastes. </summary>
        public static ClipboardDomain ResolveClipboardDomain(BottomPanelTab tab) => tab switch
        {
            BottomPanelTab.Level => ClipboardDomain.Objects,
            BottomPanelTab.Local => ClipboardDomain.LocalKeys,
            BottomPanelTab.Audio => ClipboardDomain.AudioTracks,
            BottomPanelTab.Events => ClipboardDomain.EventKeys,
            BottomPanelTab.Prefab => ClipboardDomain.PrefabObjects,
            _ => ClipboardDomain.None,
        };

        // The active tab wins whenever it has something of its own; the chain follows Delete's order
        // (keyframe narrower than object, level objects broadest). Prefab Mode splits one selection into two
        // DOMAINS: the same hasObjects, but a template's objects paste back into a template.

        /// <summary> Which domain one Copy press fills, given the active tab and every selection.
        /// <see cref="ClipboardDomain.None"/> means nothing anywhere is copyable. </summary>
        public static ClipboardDomain ResolveCopyDomain(ClipboardDomain active, bool hasLocalKeys,
            bool hasEventKeys, bool prefabMode, bool hasObjects, bool hasAudioTracks)
        {
            bool CanCopyFrom(ClipboardDomain domain) => domain switch
            {
                ClipboardDomain.LocalKeys => hasLocalKeys,
                ClipboardDomain.EventKeys => hasEventKeys,
                ClipboardDomain.PrefabObjects => hasObjects && prefabMode,
                ClipboardDomain.Objects => hasObjects && !prefabMode,
                ClipboardDomain.AudioTracks => hasAudioTracks,
                _ => false,
            };

            if (CanCopyFrom(active)) return active;

            if (CanCopyFrom(ClipboardDomain.LocalKeys)) return ClipboardDomain.LocalKeys;
            if (CanCopyFrom(ClipboardDomain.EventKeys)) return ClipboardDomain.EventKeys;
            if (CanCopyFrom(ClipboardDomain.PrefabObjects)) return ClipboardDomain.PrefabObjects;
            if (CanCopyFrom(ClipboardDomain.Objects)) return ClipboardDomain.Objects;
            if (CanCopyFrom(ClipboardDomain.AudioTracks)) return ClipboardDomain.AudioTracks;

            return ClipboardDomain.None;
        }

        #endregion
    }
}