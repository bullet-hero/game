using BH.Shared.Extensions;
using UnityEngine.UIElements;

namespace BH.Services.Root.Utils
{
    /// <summary>
    /// Applies <see cref="UIElementsExtensions.ClearGroupTransforms"/> to a screen's whole UI tree,
    /// and keeps applying it to the dropdown menus that open on top of it - see the extension's own
    /// comment for what the group transform breaks and why the hint has to be cleared in code.
    /// </summary>
    public static class PanelClipFix
    {
        // A dropdown menu is NOT a descendant of the screen root: GenericDropdownMenu attaches it to
        // the panel's own root container so it can overhang the field that opened it. It is also
        // built fresh on every open, so one pass at startup reaches none of them - the pass has to
        // re-run per open, which is what the pointer-down hook below is for.
        private const string PopupFieldClass = "unity-base-popup-field"; // BasePopupField.ussClassName
        private const string DropdownMenuClass = "unity-base-dropdown";  // GenericDropdownMenu.ussClassName

        /// <summary> Fixes this screen's own tree once, then every dropdown menu it opens. </summary>
        public static void Apply(VisualElement documentRoot)
        {
            if (documentRoot == null) return;

            documentRoot.ClearGroupTransforms();
            documentRoot.RegisterCallback<PointerDownEvent>(OnPointerDown);
        }

        private static void OnPointerDown(PointerDownEvent evt)
        {
            if (evt.currentTarget is not VisualElement root) return;
            if (!OpensDropdown(evt.target as VisualElement)) return;

            // Deferred by a frame rather than run inline: the menu is built inside the field's own
            // handler, which has already run by the time this bubbles up here - but a control that
            // opens on pointer UP would not exist yet, and one frame costs nothing either way.
            root.schedule.Execute(() => FixOpenMenus(root)).ExecuteLater(0);
        }

        private static bool OpensDropdown(VisualElement target)
        {
            for (var element = target; element != null; element = element.hierarchy.parent)
                if (element is DropdownField || element.ClassListContains(PopupFieldClass)) return true;
            return false;
        }

        private static void FixOpenMenus(VisualElement root)
        {
            // From the PANEL root, not this screen's - see the class comment on where a menu lives.
            var panelRoot = root.panel?.visualTree;
            panelRoot?.Query<VisualElement>(className: DropdownMenuClass)
                .ForEach(menu => menu.ClearGroupTransforms());
        }
    }
}
