using BH.Shared.Extensions;
using BH.Shared.Logging;
using UnityEngine.UIElements;

namespace BH.Services.Root.Utils
{
    /// <summary> The app's one <see cref="PanelRenderer"/> plus the root element of its loaded tree. </summary>
    public sealed class ScreenPanel
    {
        // The two halves of `Root.uxml`, named here because a screen has to find the first one and
        // nothing may reorder them: everything a `ViewLayer` adds goes into the screen host, every
        // surface that must stay above a screen sits in the overlay host AFTER it. `AutoSorting`
        // brings a shown view to the front of its OWN parent, so a screen can never rise above the
        // loading indicator or the error window while the two hosts are siblings in this order.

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

        // Reloads BEFORE the container is built are ordinary startup traffic (the tree is built once and
        // may be refreshed again as the asset's dirty flag is processed), so only a later one is reported.
        //
        // The VERSION is what separates a genuine rebuild from a redundant callback - the parameter
        // exists for exactly that, per the overload it replaced - and the difference matters here:
        // a reload carrying the version already captured left every view pointing at a tree that is
        // still the live one, which is not the unrecoverable case the warning below describes.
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