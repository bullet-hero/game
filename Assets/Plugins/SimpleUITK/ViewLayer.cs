using System;
using System.Collections.Generic;
using SimpleUITK.Interfaces;
using UnityEngine.UIElements;

namespace SimpleUITK
{
    // A LAYER IS A SUBTREE PLUS THE VIEWS BUILT AGAINST IT, and it exists because a panel outlives
    // the screens drawn into it. One `PanelRenderer` owns the tree for the whole app; a screen's own
    // `.uxml` is instantiated into that tree when the screen loads and removed when it unloads, so
    // nothing has to be destroyed and rebuilt to swap screens - which is what leaves a gap with no
    // panel to draw a loading indicator into.
    //
    // TEARDOWN ORDER IS THE WHOLE CONTRACT: the views are unregistered while their elements are still
    // in the tree, and only then does the subtree leave it. A view releases what it claimed in
    // `HideImpl`/`DisposeImpl` by touching its own elements, so detaching first hands every one of
    // them a subtree that is no longer parented to a panel.
    //
    // Loading is deliberately not this type's problem: it takes a `VisualTreeAsset` that is already
    // in memory and instantiates it synchronously. Whoever owns the layer is free to await an
    // Addressable handle first - the layer never needs to know that happened.

    /// <summary> One screen's subtree inside a shared panel, and the views registered against it. </summary>
    public sealed class ViewLayer : IDisposable
    {
        private readonly IViewManager _manager;

        private bool _disposed;

        /// <summary> The instantiated subtree. Every view of this layer is found inside it. </summary>
        public VisualElement Root { get; }

        /// <summary> Instantiates <paramref name="asset"/> into <paramref name="host"/> as a layer. </summary>
        public ViewLayer(IViewManager manager, VisualElement host, VisualTreeAsset asset,
            string name, params string[] classes)
            : this(manager, host, Instantiate(asset, name), classes)
        {
        }

        /// <summary> Adopts an element that is already built. The asset overload is what a screen
        /// uses; this one is the seam for anything that produced its subtree another way. </summary>
        public ViewLayer(IViewManager manager, VisualElement host, VisualElement root,
            params string[] classes)
        {
            _manager = manager ?? throw new ArgumentNullException(nameof(manager));
            if (host == null) throw new ArgumentNullException(nameof(host));

            Root = root ?? throw new ArgumentNullException(nameof(root));

            // A TemplateContainer lays out at zero size by default, and every screen inside one is
            // absolutely positioned against it - so the layer has to fill its host or nothing in it
            // has anywhere to be. Inline rather than a class because it is what a layer IS, not how
            // it is themed; anything a project wants to say about it comes in through `classes`.
            Root.style.position = new StyleEnum<Position>(Position.Absolute);
            Root.style.left = 0f;
            Root.style.top = 0f;
            Root.style.right = 0f;
            Root.style.bottom = 0f;

            // A LAYER IS NOT A SURFACE. It covers the host, and everything else in that host is its
            // sibling - so a picking layer swallows every press meant for whatever sits below it, and
            // the hit test one layer up (is the pointer over the UI, or over the game?) answers with
            // the container instead of with the thing that was actually clicked. Its children pick
            // normally; only the empty box around them steps aside.
            Root.pickingMode = PickingMode.Ignore;

            foreach (var className in classes)
                Root.AddToClassList(className);

            host.Add(Root);
        }

        private static VisualElement Instantiate(VisualTreeAsset asset, string name)
        {
            if (asset == null) throw new ArgumentNullException(nameof(asset));

            var root = asset.Instantiate();
            root.name = name;
            return root;
        }

        // ALREADY-REGISTERED VIEWS ARE SKIPPED, and that is not defensive coding. A DI container that
        // nests scopes resolves a collection by merging the parent's registrations into the child's,
        // so the list a screen's container hands over includes every view the app-wide container
        // registered before it. Those already belong to whoever registered them; a layer claims only
        // what nothing has claimed yet.

        /// <summary> Registers this layer's own views, under this layer as their owner. </summary>
        public void Register(IReadOnlyList<View> views)
        {
            if (views == null) return;

            foreach (var view in views)
            {
                if (view == null || view.Manager != null) continue;

                _manager.RegisterView(view, this);
            }
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;

            _manager.ClearOwner(this);
            Root.RemoveFromHierarchy();
        }
    }
}