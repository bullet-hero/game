using BH.Shared.Logging;
using UnityEngine.UIElements;

namespace BH.Services.Root.Utils
{
    // One screen's UI: the `PanelRenderer` component and the root of the tree it loaded. It exists
    // because `PanelRenderer.rootVisualElement` is INTERNAL to Unity's own assembly - the component that
    // replaced `UIDocument` (deprecated in Unity 6.5) deliberately does not hand out its tree, and the
    // documented way to reach it is a UI-reload callback, which passes the root as a plain
    // `VisualElement`. Everything downstream wants that root, so it is captured once, here.
    //
    // The capture is synchronous, and that is a property of the component rather than a hope: the visual
    // tree is built when the component is created or when its `panelSettings`/`visualTreeAsset` change,
    // and registering a callback on an already-loaded tree invokes it immediately. The scope therefore
    // still builds its container in one pass, exactly as it did with `UIDocument`.
    //
    // A LATER reload is a different matter and is only reported, not handled: by then the screen's whole
    // DI container has been built against the previous root, so every registered view points into a tree
    // that is gone. That happens on Live Reload of a `.uxml` in the Editor, where reopening the screen is
    // the fix; there was no way to even notice it under `UIDocument`.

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
