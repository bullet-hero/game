using BH.Shared.Extensions;
using UnityEngine.UIElements;

namespace BH.Services.Root.Utils
{
    /// <summary>
    /// Applies <see cref="UIElementsExtensions.ClearGroupTransformsDeep"/> to a screen's whole UI tree,
    /// and keeps applying it to the popups that open on top of it - see the extension's own comment for
    /// what the group transform breaks and why the hint has to be cleared in code.
    /// </summary>
    public static class PanelClipFix
    {
        // A dropdown menu is NOT a descendant of the screen root: it is attached to the panel's own root
        // container so it can overhang the field that opened it, and it is built fresh on every open, so
        // one pass at startup reaches none of them. Hence the per-click pass below.
        //
        // That pass asks nothing about WHAT was clicked any more. The previous version only ran when the
        // click landed inside a DropdownField or a `unity-base-popup-field`, which is a guess about which
        // controls open popups - and every control it guessed wrong about (a selector modal, a control
        // that opens on pointer UP, anything custom) kept the broken menu. Sweeping unconditionally costs
        // one walk over whatever the panel holds BESIDE this screen, which is nothing at all on the
        // overwhelming majority of clicks.

        /// <summary> Fixes this screen's own tree once, then every popup it opens. </summary>
        public static void Apply(VisualElement documentRoot)
        {
            if (documentRoot == null) return;

            documentRoot.ClearGroupTransformsDeep();

            // TrickleDown, not the default bubble phase: a popup field handles its own pointer-down and
            // stops the event there, so a bubbling hook on the screen root never sees the click that
            // opened the menu. Going down, the root is reached first and nothing can take the event away.
            documentRoot.RegisterCallback<PointerDownEvent>(OnPointerEvent, TrickleDown.TrickleDown);
            documentRoot.RegisterCallback<PointerUpEvent>(OnPointerEvent, TrickleDown.TrickleDown);
        }

        private static void OnPointerEvent(EventBase evt)
        {
            if (evt.currentTarget is not VisualElement root) return;

            // Deferred by a frame: the menu is built inside the control's own handler, which has not run
            // yet on the way down, and a control that opens on pointer up needs the same wait anyway.
            root.schedule.Execute(() => FixOpenPopups(root)).ExecuteLater(0);
        }

        // Everything the panel holds BESIDE this screen, rather than a query for one control's class
        // name: the same "attached to the panel root, built in code, clipped by a stencil" shape belongs
        // to every popup UI Toolkit opens. The screen's own tree was swept at startup and is skipped
        // here, so this walks a menu, not a level editor.
        private static void FixOpenPopups(VisualElement root)
        {
            var panelRoot = root.panel?.visualTree;
            if (panelRoot == null) return;

            foreach (var child in panelRoot.hierarchy.Children())
            {
                if (ReferenceEquals(child, root) || child.Contains(root)) continue;
                child.ClearGroupTransformsDeep();
            }
        }
    }
}
