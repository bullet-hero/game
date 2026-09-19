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

    // Who owns a given input in this editor, in one table. Every rule here used to live next to
    // whichever piece happened to consume it - the viewport's roles here, the avatar's stolen button
    // and key there, a hold's meaning in three separate gesture implementations, a focus guard
    // copy-pasted into four services - and no single file said what the editor does with a press.
    //
    // Nothing in these signatures is a VisualElement or an InputAction, and that is deliberate: a
    // PointerDownEvent cannot be constructed in an EditMode test, and KeybindingsService resolves its
    // InputActions in its field initializers, so a rule written against either is untestable by
    // construction. The live sensors stay where they are (UIFocusUtils reads the focused element,
    // EditorAvatarService knows whether the avatar exists) and hand their answer over as a bool.
    //
    // Three things the table itself asserts, none of them obvious from any one call site:
    //
    // A mouse has a second button, so the editor keeps the primary one (pan, select, drag a gizmo)
    // and whatever else wants a press takes the secondary one. A finger has neither a second button
    // nor a modifier key, so the same conflicts are resolved by taking turns instead - which is why
    // the avatar's own toggle, and nothing else, redistributes ownership.
    //
    // A pen sides with the mouse rather than with the finger: it is an authoring instrument, precise
    // enough to grab a handle, and nothing steers the avatar with it.
    //
    // One table for every platform, including a desktop with a touchscreen. Branching on PlatformKind
    // would mean the same gesture on the same screen means two different things depending on what the
    // build thinks it is running on.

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

        // The hole in the viewport's own table: while the avatar exists, every touch belongs to it and
        // the viewport goes deaf - not pan, not pinch (its second finger never becomes an entry
        // either), not tap-to-select, not a gizmo drag. Editing continues through the hierarchy, the
        // timelines and the inspector, which are not the viewport.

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

        // A LONE FINGER MAY DRAW A BOX HERE, WHICH THE VIEWPORT WOULD NEVER ALLOW, and pointerType
        // stays in the signature so that difference is written down rather than implied. In the
        // viewport a touch takes turns with the avatar because there is no second button to move
        // steering onto; a timeline has no such competitor and keeps three other ways to move the
        // view while the tool is on - pinch-zoom, the finger that survives a pinch, and its two
        // scrollbars. A mouse keeps the middle button for the same job, which is the desktop escape
        // hatch out of the tool without leaving it.
        //
        // Only the MAIN area answers Marquee: the frame ruler scrubs the playhead and the lane
        // gutter scrolls, and neither has a grid to box.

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

        // A hold opens the menu on EVERY pointer, and letting the mouse in was a deliberate reversal:
        // this table used to give it None on the grounds that it already has a second button, and that
        // a slower way in would open a menu on every paused drag. The gesture is the one thing a phone
        // teaches that a desktop then denies, and an author who learned it on one device was told it
        // does not exist on the other. The cost is real and is bounded by exactly one number - a press
        // that sits still for GameEditorSettings.Selection.LongPressDelay before it starts dragging opens a menu it
        // did not ask for, and LongPressMoveThreshold is what decides how still "still" is - so those
        // two are the knobs this gesture is tuned by, on every pointer at once.
        //
        // In the viewport a held FINGER belongs to the avatar for the same reason every other touch
        // there does - ResolveViewportRoles denies it all three roles, and a menu opening on a surface
        // that ignores taps would be the one thing still answering. A mouse keeps all three whatever
        // the avatar is doing, since the avatar takes the SECONDARY button and never the primary one,
        // so its hold stays - and while a preview player is up it is the only way into the viewport's
        // menu that is left, the right-click one being steering by then.

        /// <summary> What holding a pointer still on <paramref name="surface"/> does. </summary>
        public static HoldRole ResolveHold(EditorSurface surface, string pointerType, bool avatarActive)
        {
            if (pointerType == PointerType.touch && surface == EditorSurface.Viewport && avatarActive)
                return HoldRole.None;

            return HoldRole.ContextMenu;
        }

        // The input is ONE bool rather than "was Ctrl held", and that is the whole point: a finger has
        // no Ctrl key, so collapsing "the mode applies right now OR Ctrl is down" happens once, in
        // MultiSelectModeService.AdditiveClick, and no view reads a keyboard modifier directly.
        //
        // What a click on an ALREADY-selected item does when not additive is deliberately NOT decided
        // here: the viewport and the events timeline toggle it off, the level timeline re-selects it,
        // and those are existing, separately-reasoned behaviours rather than an inconsistency to
        // flatten as a side effect of this table.

        /// <summary> What one click on a selectable item does to the selection. </summary>
        public static SelectionClickAction ResolveSelectionClick(bool additive)
            => additive ? SelectionClickAction.Toggle : SelectionClickAction.Replace;

        // A pinch is not a click, and the finger still down when the other one leaves is the case this
        // exists for: the viewport restarts the gesture from where that finger stands, which zeroes the
        // travel the click tolerance measures, so its release reads as a tap on whatever it happens to
        // be resting on - a selection the author never made, at the end of every zoom. Neither the
        // tolerance nor a drag flag can answer it, since the finger genuinely has not moved since the
        // pinch ended; only the gesture's own history can, which is why it is a fifth input rather than
        // something derived from the other four.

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

        // Which keys this screen takes from the control core used to be a const here
        // (KeyBindingMask.Space), and it is gone: play/pause is rebindable now, so a frozen claim
        // would take a key this screen no longer uses and leave the one it does. EditorAvatarService
        // derives it from the live binding instead, through ShortcutKeyBindingMaskBridge.

        // Every shortcut here is polled against the keyboard, so it fires while the author is typing
        // into a field that has UI Toolkit focus - without this, Delete-ing a character while
        // renaming an object also deletes the object, a digit typed into a number field switches the
        // active gizmo, and Space typed anywhere toggles playback.
        //
        // All seven currently answer the same way, so the shortcut itself changes nothing yet. It is
        // still a parameter rather than an implied one, for two reasons: the next shortcut needing an
        // exception (a clipboard action a text field should handle ITSELF rather than merely be
        // spared from) has a place to be written down without every call site changing shape, and a
        // guard that names what it is asking about reads as a rule rather than as a stray negation.

        /// <summary> Whether a shortcut may act, given where UI Toolkit focus currently is. </summary>
        public static bool ResolveShortcut(EditorShortcut shortcut, bool isEditingText)
        {
            _ = shortcut;
            return !isEditingText;
        }

        // The arrow keys are bound to Move alongside WASD (InputSystem_Actions, the Player map), and
        // the preview avatar deliberately keeps moving whatever holds focus - see
        // EditorAvatarService.DriveAvatarGated. So while an avatar exists the arrows are its own:
        // one press that walked the player across the canvas AND moved the selection on the timeline
        // behind it belongs to neither. This is the keyboard half of the same rule the pointer
        // regions above state - the avatar is the one thing that redistributes ownership - except
        // that a key has no surface, so it is taken from the timelines outright rather than from one
        // of them.

        /// <summary> Whether the timelines' arrow-key navigation may act.
        /// <paramref name="avatarActive"/> is whether the editor's preview player currently exists. </summary>
        public static bool ResolveTimelineNavigation(bool avatarActive, bool isEditingText)
            => !avatarActive && !isEditingText;

        #endregion

        #region Action priority

        // Delete acts on "whatever is selected", which has one most-specific answer: a keyframe is a
        // narrower edit than the object owning it, so selecting one and pressing Delete must not take
        // the object with it. Keyframes and objects are mutually exclusive by design
        // (KeySelectionService clears one when the other fills) - the chain is written out anyway,
        // since the priority is the rule and the exclusivity is only what makes it unreachable in
        // practice. THERE IS NO PREFAB-MODE ARM: the object selection is scope-relative, so a
        // template's objects arrive through Objects like the level's do.
        //
        // Objects and audio tracks are NOT exclusive with each other: they are independent selection
        // sets on different tabs, so both are returned together rather than the first one winning.

        /// <summary> Which selections one Delete press acts on. </summary>
        public static DeleteTargets ResolveDeleteTargets(bool hasKeyframes, bool hasObjects,
            bool hasAudioTracks, bool hasBeatSegments = false)
        {
            if (hasKeyframes) return DeleteTargets.Keyframes;

            var targets = DeleteTargets.None;
            if (hasObjects) targets |= DeleteTargets.Objects;
            if (hasAudioTracks) targets |= DeleteTargets.AudioTracks;

            // Beat segments join objects and audio tracks rather than outranking them, for their own
            // reason: the three live on different tabs and the selections are independent, so one
            // press acting on all of them is the same rule already applied to the other two. It is
            // exclusive with keyframes only because EventsTimelineView clears each when the other
            // fills - a click cannot leave both a keyframe and a segment picked.
            if (hasBeatSegments) targets |= DeleteTargets.BeatSegments;
            return targets;
        }

        // PASTE is routed by the ACTIVE TIMELINE, COPY by the SELECTION, and the asymmetry is the
        // point rather than an inconsistency: a paste has to land somewhere and the only honest
        // answer to where is the timeline the author is looking at, while a copy has a source and
        // therefore a most-specific answer, exactly as Delete does. Reading the tab for both meant
        // Ctrl+C on an object selected while the Local tab was open copied NOTHING - the domain
        // resolved to LocalKeys, which held no selection, and the object never reached a buffer.
        //
        // Every timeline still keeps its own buffer, so copied clips can never be pasted over
        // keyframes: the fallback picks which buffer is FILLED, never which one a paste reads.
        //
        // Only the routing lives here. What a buffer HOLDS - its content flags, its count, the label
        // the modal draws - stays in ClipboardDomainPolicy, which is about the buffer rather than
        // about input.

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

        // The active tab wins whenever it has something of its own, which is what keeps the ordinary
        // case - author looking at the timeline they are copying from - exactly as it was; the chain
        // below only answers when it does not. Its order is Delete's own reasoning: a keyframe is a
        // narrower edit than the object owning it, and level objects come last because they are the
        // broadest thing a Ctrl+C can mean.
        //
        // PREFAB MODE SPLITS ONE SELECTION INTO TWO DOMAINS, and that is all it does here: the object
        // selection is scope-relative, so the same hasObjects answers for the level's objects outside
        // a template and for the template's own objects inside one. Which BUFFER they land in still
        // differs - a template's objects paste back into a template - which is why the two domains
        // stay and the flag picks between them rather than both being offered.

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