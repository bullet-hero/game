using BH.Shared.Extensions;
using BH.Shared.Logging;
using UnityEngine.UIElements;

namespace BH.Services.Root.Utils
{
    /// <summary> The app's one <see cref="PanelRenderer"/> plus the root element of its loaded tree. </summary>
    public sealed class ScreenPanel
    {
        // The two halves of Root.uxml, order fixed: a ViewLayer adds into the screen host, and surfaces that
        // stay above a screen sit in the overlay host AFTER it (AutoSorting fronts a view only within its own
        // parent).

        /// <summary> Where a screen's <see cref="SimpleUITK.ViewLayer"/> is added. </summary>
        public const string ScreenHostName = "screen-host";

        /// <summary> Where the surfaces that outlive every screen live. </summary>
        public const string OverlayHostName = "overlay-host";

        /// <summary> The component that renders the app's panel. </summary>
        public PanelRenderer Renderer { get; }

        /// <summary> The root of the tree loaded from `Root.uxml`. </summary>
        public VisualElement Root { get; private set; }

        private bool _built;
        private int _version = int.MinValue;

        public ScreenPanel(PanelRenderer renderer)
        {
            Renderer = renderer;
            renderer.RegisterUIReloadCallback(OnUIReload);
        }

        /// <summary> Called once the root container has been built against <see cref="Root"/>. </summary>
        public void MarkBuilt() => _built = true;

        // Reloads before the container is built are normal startup traffic; only a later one is reported. The
        // VERSION tells a real rebuild from a redundant callback: a reload at the captured version leaves
        // every view on the still-live tree.
        private void OnUIReload(PanelRenderer renderer, VisualElement root, int version)
        {
            if (version == _version) return;
            _version = version;

            Root = root;

            // Every screen, every modal and every pooled row this panel will ever hold is a
            // descendant of this element, so one registration is what keeps a localized caption from
            // reaching the field it captions as a value change - see StopLabelValueEchoes.
            root.StopLabelValueEchoes();

            if (!_built) return;

            BHLogger.LogWarning("UI reloaded after the root container was built - every view in the app " +
                                "still points at the previous tree, and no screen can recover from it. " +
                                "Restart play mode.", renderer, nameof(ScreenPanel));
        }
    }
}