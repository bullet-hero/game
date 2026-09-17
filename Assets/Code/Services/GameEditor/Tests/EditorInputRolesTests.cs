using BH.Services.GameEditor.Services;
using BH.Services.GameEditor.Utils;
using NUnit.Framework;
using UnityEngine.UIElements;

namespace BH.Services.GameEditor.Tests
{
    // The whole point of one table is that its rows can disagree, so every row is pinned here rather
    // than only the interesting ones. Two halves in particular are regression surfaces: the mouse
    // half of the viewport's roles worked before the finger half existed and must keep working
    // identically, and the avatar's ownership must reach the viewport and nothing else.
    public class EditorInputRolesTests
    {
        #region Viewport roles

        private static ViewportPointerRoles Mouse(int button, bool avatarOwnsTouch = false)
            => EditorInputRoles.ResolveViewportRoles(PointerType.mouse, button, avatarOwnsTouch);

        private static ViewportPointerRoles Touch(bool avatarOwnsTouch)
            => EditorInputRoles.ResolveViewportRoles(PointerType.touch, EditorInputRoles.LeftButton, avatarOwnsTouch);

        private static void AssertRoles(ViewportPointerRoles roles, bool pans, bool interacts, bool selects)
        {
            Assert.AreEqual(pans, roles.Pans, "Pans");
            Assert.AreEqual(interacts, roles.Interacts, "Interacts");
            Assert.AreEqual(selects, roles.Selects, "Selects");
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ResolveViewportRoles_LeftMouse_DoesAllThree()
            => AssertRoles(Mouse(EditorInputRoles.LeftButton), true, true, true);

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ResolveViewportRoles_MiddleMouse_PansOnly()
            => AssertRoles(Mouse(EditorInputRoles.MiddleButton), true, false, false);

        // The one the whole desktop split rests on: the right button is never the viewport's own, so
        // this view must not make an entry for it at all (see EditorInputCameraView.HandlePointerDown).
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ResolveViewportRoles_RightMouse_DoesNothing()
        {
            var roles = Mouse(EditorInputRoles.RightButton);

            AssertRoles(roles, false, false, false);
            Assert.IsFalse(roles.Any);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ResolveViewportRoles_Mouse_IgnoresAvatarOwnership()
        {
            AssertRoles(Mouse(EditorInputRoles.LeftButton, avatarOwnsTouch: true), true, true, true);
            AssertRoles(Mouse(EditorInputRoles.MiddleButton, avatarOwnsTouch: true), true, false, false);
            AssertRoles(Mouse(EditorInputRoles.RightButton, avatarOwnsTouch: true), false, false, false);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ResolveViewportRoles_TouchWithoutAvatar_DoesAllThree()
        {
            var roles = Touch(avatarOwnsTouch: false);

            AssertRoles(roles, true, true, true);
            Assert.IsTrue(roles.Any);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ResolveViewportRoles_TouchWithAvatar_DoesNothing()
        {
            var roles = Touch(avatarOwnsTouch: true);

            AssertRoles(roles, false, false, false);
            Assert.IsFalse(roles.Any);
        }

        // A finger's own button number is whatever UI Toolkit reports for it, and it must not change
        // the answer - the split is asked as "which kind of pointer is this", never as "is button 0
        // down".
        [TestCase(EditorInputRoles.LeftButton)]
        [TestCase(EditorInputRoles.RightButton)]
        [TestCase(EditorInputRoles.MiddleButton)]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ResolveViewportRoles_Touch_IgnoresButton(int button)
        {
            AssertRoles(EditorInputRoles.ResolveViewportRoles(PointerType.touch, button, false), true, true, true);
            AssertRoles(EditorInputRoles.ResolveViewportRoles(PointerType.touch, button, true), false, false, false);
        }

        // A pen is an authoring instrument, not a thumb: it keeps the viewport even while the preview
        // player is up, because nothing steers the avatar with it.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ResolveViewportRoles_Pen_KeepsEverythingWhileAvatarOwnsTouch()
            => AssertRoles(EditorInputRoles.ResolveViewportRoles(PointerType.pen,
                EditorInputRoles.LeftButton, avatarOwnsTouch: true), true, true, true);

        #endregion

        #region Secondary press

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ResolveSecondaryPress_RightMouseWithoutAvatar_OpensContextMenu()
        {
            Assert.AreEqual(PressRole.ContextMenu, EditorInputRoles.ResolveSecondaryPress(
                EditorSurface.Viewport, PointerType.mouse, EditorInputRoles.RightButton, avatarActive: false));
        }

        // The rule the whole feature turns on: with a preview player up, the right button is already
        // steering it, and opening a menu on top would fight the gesture mid-press.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ResolveSecondaryPress_RightMouseWithAvatar_BelongsToSteering()
        {
            Assert.AreEqual(PressRole.AvatarSteering, EditorInputRoles.ResolveSecondaryPress(
                EditorSurface.Viewport, PointerType.mouse, EditorInputRoles.RightButton, avatarActive: true));
        }

        // The avatar only ever claims the viewport. A menu vanishing from the hierarchy because
        // something unrelated was switched on elsewhere would be unexplainable.
        [TestCase(EditorSurface.Timeline)]
        [TestCase(EditorSurface.Hierarchy)]
        [TestCase(EditorSurface.Inspector)]
        [TestCase(EditorSurface.ResourceList)]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ResolveSecondaryPress_OutsideViewport_IgnoresAvatar(EditorSurface surface)
        {
            Assert.AreEqual(PressRole.ContextMenu, EditorInputRoles.ResolveSecondaryPress(
                surface, PointerType.mouse, EditorInputRoles.RightButton, avatarActive: true));
            Assert.AreEqual(PressRole.ContextMenu, EditorInputRoles.ResolveSecondaryPress(
                surface, PointerType.mouse, EditorInputRoles.RightButton, avatarActive: false));
        }

        [TestCase(EditorInputRoles.LeftButton)]
        [TestCase(EditorInputRoles.MiddleButton)]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ResolveSecondaryPress_NonRightButton_DoesNothing(int button)
        {
            Assert.AreEqual(PressRole.None, EditorInputRoles.ResolveSecondaryPress(
                EditorSurface.Timeline, PointerType.mouse, button, avatarActive: false));
        }

        // A finger has no second button, so it never resolves here at all - it reaches the same menu
        // through ResolveHold instead.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ResolveSecondaryPress_Touch_DoesNothing()
        {
            Assert.AreEqual(PressRole.None, EditorInputRoles.ResolveSecondaryPress(
                EditorSurface.Timeline, PointerType.touch, EditorInputRoles.RightButton, avatarActive: false));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ResolveSecondaryPress_Pen_OpensContextMenuLikeAMouse()
        {
            Assert.AreEqual(PressRole.ContextMenu, EditorInputRoles.ResolveSecondaryPress(
                EditorSurface.Hierarchy, PointerType.pen, EditorInputRoles.RightButton, avatarActive: false));
        }

        #endregion

        #region Hold

        [TestCase(EditorSurface.Viewport)]
        [TestCase(EditorSurface.Timeline)]
        [TestCase(EditorSurface.Hierarchy)]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ResolveHold_Touch_OpensContextMenu(EditorSurface surface)
        {
            Assert.AreEqual(HoldRole.ContextMenu, EditorInputRoles.ResolveHold(
                surface, PointerType.touch, avatarActive: false));
        }

        // A pointer that HAS a second button gets the hold as well, so the gesture means the same
        // thing on a phone and on a desktop. PointerType's members are static readonly rather than
        // const, so this cannot be a TestCase.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ResolveHold_PointerWithItsOwnSecondButton_AlsoOpensContextMenu()
        {
            Assert.AreEqual(HoldRole.ContextMenu, EditorInputRoles.ResolveHold(
                EditorSurface.Timeline, PointerType.mouse, avatarActive: false));
            Assert.AreEqual(HoldRole.ContextMenu, EditorInputRoles.ResolveHold(
                EditorSurface.Timeline, PointerType.pen, avatarActive: false));
        }

        // The avatar takes the SECONDARY button, so a mouse in the viewport keeps its primary one
        // whatever the preview player is doing - and while one is up the hold is the only way into
        // that surface's menu at all.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ResolveHold_ViewportMouseWithAvatar_StillOpensContextMenu()
        {
            Assert.AreEqual(HoldRole.ContextMenu, EditorInputRoles.ResolveHold(
                EditorSurface.Viewport, PointerType.mouse, avatarActive: true));
        }

        // Matches ResolveViewportRoles denying a touch all three of its roles: a menu opening on a
        // surface that ignores taps would be the one thing still answering there.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ResolveHold_ViewportTouchWithAvatar_DoesNothing()
        {
            Assert.AreEqual(HoldRole.None, EditorInputRoles.ResolveHold(
                EditorSurface.Viewport, PointerType.touch, avatarActive: true));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ResolveHold_TimelineTouchWithAvatar_StillOpensContextMenu()
        {
            Assert.AreEqual(HoldRole.ContextMenu, EditorInputRoles.ResolveHold(
                EditorSurface.Timeline, PointerType.touch, avatarActive: true));
        }

        #endregion

        #region Timeline drag

        private static TimelineDragRole Drag(string pointerType, int button = EditorInputRoles.LeftButton,
            bool marqueeToolActive = true, bool isMainArea = true)
            => EditorInputRoles.ResolveTimelineDrag(pointerType, button, marqueeToolActive, isMainArea);

        // A FINGER IS TRUSTED HERE AND IS NOT IN THE VIEWPORT, which is the one row of this table
        // worth stating twice: a timeline keeps pinch-zoom, the finger that survives a pinch and two
        // scrollbars while the tool is on, so nothing has to take turns for the box to be drawable.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ResolveTimelineDrag_PrimaryPressWithTheToolOn_DrawsABox()
        {
            Assert.AreEqual(TimelineDragRole.Marquee, Drag(PointerType.mouse));
            Assert.AreEqual(TimelineDragRole.Marquee, Drag(PointerType.touch));
            Assert.AreEqual(TimelineDragRole.Marquee, Drag(PointerType.pen));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ResolveTimelineDrag_WithoutTheTool_Pans()
        {
            Assert.AreEqual(TimelineDragRole.Pan, Drag(PointerType.mouse, marqueeToolActive: false));
            Assert.AreEqual(TimelineDragRole.Pan, Drag(PointerType.touch, marqueeToolActive: false));
        }

        // The desktop escape hatch: the middle button still pans WITH the tool on, so the view can be
        // moved without leaving the tool the author picked.
        [TestCase(EditorInputRoles.MiddleButton)]
        [TestCase(EditorInputRoles.RightButton)]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ResolveTimelineDrag_NonPrimaryButton_PansEvenWithTheTool(int button)
        {
            Assert.AreEqual(TimelineDragRole.Pan, Drag(PointerType.mouse, button));
        }

        // The ruler scrubs the playhead and the lane gutter scrolls; neither has a grid to box.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ResolveTimelineDrag_OutsideTheContent_Pans()
        {
            Assert.AreEqual(TimelineDragRole.Pan, Drag(PointerType.mouse, isMainArea: false));
            Assert.AreEqual(TimelineDragRole.Pan, Drag(PointerType.touch, isMainArea: false));
        }

        #endregion

        #region Selection click

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ResolveSelectionClick_NotAdditive_Replaces()
            => Assert.AreEqual(SelectionClickAction.Replace,
                EditorInputRoles.ResolveSelectionClick(additive: false));

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ResolveSelectionClick_Additive_Toggles()
            => Assert.AreEqual(SelectionClickAction.Toggle,
                EditorInputRoles.ResolveSelectionClick(additive: true));

        #endregion

        #region Release

        private static bool Release(bool selects = true, bool claimed = false, bool longPress = false,
            bool pinched = false, bool moved = false)
            => EditorInputRoles.ResolveReleaseSelects(selects, claimed, longPress, pinched, moved);

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ResolveReleaseSelects_PlainTap_Selects()
            => Assert.IsTrue(Release());

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ResolveReleaseSelects_NoSelectRole_DoesNot()
            => Assert.IsFalse(Release(selects: false));

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ResolveReleaseSelects_GizmoClaimed_DoesNot()
            => Assert.IsFalse(Release(claimed: true));

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ResolveReleaseSelects_ContextMenuOpened_DoesNot()
            => Assert.IsFalse(Release(longPress: true));

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ResolveReleaseSelects_Dragged_DoesNot()
            => Assert.IsFalse(Release(moved: true));

        // The regression this table is here for: a pinch ends one finger at a time, and the second
        // release arrives with NO travel at all, because lifting the first one restarted the survivor's
        // gesture where it stood. Every other input says "ordinary tap" - only the pinch flag does not.

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ResolveReleaseSelects_PinchedButMotionless_DoesNot()
            => Assert.IsFalse(Release(pinched: true, moved: false));

        #endregion

        #region Shortcuts

        [TestCase(EditorShortcut.Delete)]
        [TestCase(EditorShortcut.PlayPause)]
        [TestCase(EditorShortcut.GizmoDigit)]
        [TestCase(EditorShortcut.Copy)]
        [TestCase(EditorShortcut.Paste)]
        [TestCase(EditorShortcut.Duplicate)]
        [TestCase(EditorShortcut.ContextMenu)]
        [TestCase(EditorShortcut.BeatTap)]
        [TestCase(EditorShortcut.BeatWindow)]
        [TestCase(EditorShortcut.SearchContent)]
        [TestCase(EditorShortcut.SearchCommands)]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ResolveShortcut_WhileTypingInAField_IsDenied(EditorShortcut shortcut)
        {
            Assert.IsFalse(EditorInputRoles.ResolveShortcut(shortcut, isEditingText: true));
            Assert.IsTrue(EditorInputRoles.ResolveShortcut(shortcut, isEditingText: false));
        }

        // The arrows are bound to Move alongside WASD, and the preview avatar keeps moving whatever
        // holds focus - so one press must not both walk the player and move a timeline's selection.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ResolveTimelineNavigation_BelongsToTheAvatarWhileOneExists()
        {
            Assert.IsTrue(EditorInputRoles.ResolveTimelineNavigation(avatarActive: false, isEditingText: false));
            Assert.IsFalse(EditorInputRoles.ResolveTimelineNavigation(avatarActive: true, isEditingText: false));
            Assert.IsFalse(EditorInputRoles.ResolveTimelineNavigation(avatarActive: false, isEditingText: true));
        }

        #endregion

        #region Delete priority

        // A keyframe is the narrower edit, so selecting one and pressing Delete must not take the
        // object owning it along.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ResolveDeleteTargets_Keyframes_OutrankEverythingElse()
        {
            var targets = EditorInputRoles.ResolveDeleteTargets(hasKeyframes: true, prefabMode: true,
                hasPrefabHighlight: true, hasObjects: true, hasAudioTracks: true);

            Assert.AreEqual(DeleteTargets.Keyframes, targets);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ResolveDeleteTargets_PrefabHighlight_OutranksObjects()
        {
            var targets = EditorInputRoles.ResolveDeleteTargets(hasKeyframes: false, prefabMode: true,
                hasPrefabHighlight: true, hasObjects: true, hasAudioTracks: true);

            Assert.AreEqual(DeleteTargets.PrefabHighlightedObject, targets);
        }

        // A highlight outside Prefab Mode is stale state, not a target.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ResolveDeleteTargets_PrefabHighlightWithoutPrefabMode_IsIgnored()
        {
            var targets = EditorInputRoles.ResolveDeleteTargets(hasKeyframes: false, prefabMode: false,
                hasPrefabHighlight: true, hasObjects: true, hasAudioTracks: false);

            Assert.AreEqual(DeleteTargets.Objects, targets);
        }

        // Two independent selection sets on two different tabs - neither shadows the other.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ResolveDeleteTargets_ObjectsAndAudioTracks_AreBothReturned()
        {
            var targets = EditorInputRoles.ResolveDeleteTargets(hasKeyframes: false, prefabMode: false,
                hasPrefabHighlight: false, hasObjects: true, hasAudioTracks: true);

            Assert.AreEqual(DeleteTargets.Objects | DeleteTargets.AudioTracks, targets);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ResolveDeleteTargets_NothingSelected_IsNone()
        {
            var targets = EditorInputRoles.ResolveDeleteTargets(hasKeyframes: false, prefabMode: false,
                hasPrefabHighlight: false, hasObjects: false, hasAudioTracks: false);

            Assert.AreEqual(DeleteTargets.None, targets);
        }

        #endregion

        #region Clipboard routing

        [TestCase(BottomPanelTab.Level, ClipboardDomain.Objects)]
        [TestCase(BottomPanelTab.Local, ClipboardDomain.LocalKeys)]
        [TestCase(BottomPanelTab.Audio, ClipboardDomain.AudioTracks)]
        [TestCase(BottomPanelTab.Events, ClipboardDomain.EventKeys)]
        [TestCase(BottomPanelTab.Prefab, ClipboardDomain.PrefabObjects)]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ResolveClipboardDomain_MapsEveryTabToItsOwnDomain(BottomPanelTab tab, ClipboardDomain expected)
        {
            Assert.AreEqual(expected, EditorInputRoles.ResolveClipboardDomain(tab));
        }

        private static ClipboardDomain Copy(ClipboardDomain active, bool hasLocalKeys = false,
            bool hasEventKeys = false, bool prefabMode = false, bool hasPrefabHighlight = false,
            bool hasObjects = false, bool hasAudioTracks = false)
            => EditorInputRoles.ResolveCopyDomain(active, hasLocalKeys, hasEventKeys, prefabMode,
                hasPrefabHighlight, hasObjects, hasAudioTracks);

        // The bug this fallback exists for: an object selected while the Local tab is open used to
        // copy nothing at all, because the domain was read off the tab alone.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ResolveCopyDomain_ObjectSelectedOnAnotherTab_CopiesTheObjects()
        {
            Assert.AreEqual(ClipboardDomain.Objects,
                Copy(ClipboardDomain.LocalKeys, hasObjects: true));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ResolveCopyDomain_ActiveTabHasSomething_OutranksEveryFallback()
        {
            Assert.AreEqual(ClipboardDomain.LocalKeys,
                Copy(ClipboardDomain.LocalKeys, hasLocalKeys: true, hasObjects: true,
                    hasAudioTracks: true));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ResolveCopyDomain_Keyframes_OutrankObjectsAndTracks()
        {
            Assert.AreEqual(ClipboardDomain.LocalKeys,
                Copy(ClipboardDomain.Objects, hasLocalKeys: true, hasAudioTracks: true));
            Assert.AreEqual(ClipboardDomain.EventKeys,
                Copy(ClipboardDomain.Objects, hasEventKeys: true, hasAudioTracks: true));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ResolveCopyDomain_ObjectsOutrankAudioTracks()
        {
            Assert.AreEqual(ClipboardDomain.Objects,
                Copy(ClipboardDomain.EventKeys, hasObjects: true, hasAudioTracks: true));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ResolveCopyDomain_AudioTracksAlone_AreReachable()
        {
            Assert.AreEqual(ClipboardDomain.AudioTracks,
                Copy(ClipboardDomain.LocalKeys, hasAudioTracks: true));
        }

        // SelectionService is a no-op inside Prefab Mode, so whatever it still holds is the level
        // selection from BEFORE the template was opened - copying that from a prefab timeline would
        // pull objects the author cannot even see into the buffer.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ResolveCopyDomain_PrefabMode_NeverFallsBackToLevelObjects()
        {
            Assert.AreEqual(ClipboardDomain.PrefabObjects,
                Copy(ClipboardDomain.LocalKeys, prefabMode: true, hasPrefabHighlight: true,
                    hasObjects: true));
            Assert.AreEqual(ClipboardDomain.None,
                Copy(ClipboardDomain.Objects, prefabMode: true, hasObjects: true));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ResolveCopyDomain_PrefabHighlightWithoutPrefabMode_IsIgnored()
        {
            Assert.AreEqual(ClipboardDomain.None,
                Copy(ClipboardDomain.LocalKeys, hasPrefabHighlight: true));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ResolveCopyDomain_NothingSelected_IsNone()
        {
            Assert.AreEqual(ClipboardDomain.None, Copy(ClipboardDomain.Objects));
            Assert.AreEqual(ClipboardDomain.None, Copy(ClipboardDomain.None));
        }

        #endregion
    }
}