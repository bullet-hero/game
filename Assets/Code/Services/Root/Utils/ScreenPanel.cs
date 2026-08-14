using BH.Shared.Logging;
using UnityEngine.UIElements;

namespace BH.Services.Root.Utils
{
    /// <summary> A screen's <see cref="PanelRenderer"/> plus the root element of its loaded tree. </summary>
    public sealed class ScreenPanel
    {
        /// <summary> The component that renders this screen's panel. </summary>
        public PanelRenderer Renderer { get; }

        /// <summary> The root of the tree loaded from the screen's own `.uxml`. </summary>
        public VisualElement Root { get; private set; }

        private bool _built;

        public ScreenPanel(PanelRenderer renderer)
        {
            Renderer = renderer;
            renderer.RegisterUIReloadCallback(OnUIReload);
        }

        /// <summary> Called once the screen's container has been built against <see cref="Root"/>. </summary>
        public void MarkBuilt() => _built = true;

        // Reloads BEFORE the container is built are ordinary startup traffic (the tree is built once and
        // may be refreshed again as the asset's dirty flag is processed), so only a later one is reported.
        private void OnUIReload(PanelRenderer renderer, VisualElement root)
        {
            Root = root;
            if (!_built) return;

            BHLogger.LogWarning("UI reloaded after the screen was built - every view registered in this " +
                "screen's container still points at the previous tree. Reopen the screen.",
                renderer, nameof(ScreenPanel));
        }
    }
}
