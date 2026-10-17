using System;
using System.Collections.Generic;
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

        // Out of the panel until the container is built, so the first frame's binding and style passes
        // skip them; their views detach them again in Initialize. COMPOSITION.md, "ScreenPanel".

        /// <summary> Root-level subtrees kept out of the first frame. </summary>
        internal static readonly string[] DeferredUntilBuilt = { "settings-screen" };

        private readonly DeferredRoots _deferred = new();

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

        /// <summary> Puts the subtrees kept out of the first frame back, for the container to
        /// find. </summary>
        public void RestoreDeferred() => _deferred.Restore();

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

            if (!_built)
            {
                _deferred.Take(root, DeferredUntilBuilt);
                return;
            }

            BHLogger.LogWarning("UI reloaded after the root container was built - every view in the app " +
                                "still points at the previous tree, and no screen can recover from it. " +
                                "Restart play mode.", renderer, nameof(ScreenPanel));
        }
    }

    /// <summary> Subtrees taken out of a tree and put back where they were. </summary>
    internal sealed class DeferredRoots
    {
        private readonly List<(VisualElement Element, VisualElement Parent, int Index)> _taken = new();

        public int Count => _taken.Count;

        /// <summary> Removes every named element found under <paramref name="root"/>, remembering
        /// where it was. A name not found is skipped. Forgets any earlier, unrestored set. </summary>
        public void Take(VisualElement root, IReadOnlyList<string> names)
        {
            _taken.Clear();
            foreach (var name in names)
            {
                var element = root.Q(name);
                var parent = element?.hierarchy.parent;
                if (parent == null) continue;

                _taken.Add((element, parent, parent.hierarchy.IndexOf(element)));
                element.RemoveFromHierarchy();
            }
        }

        /// <summary> Puts every taken element back at its index, last taken first. </summary>
        public void Restore()
        {
            for (var i = _taken.Count - 1; i >= 0; i--)
            {
                var (element, parent, index) = _taken[i];
                parent.hierarchy.Insert(Math.Min(index, parent.hierarchy.childCount), element);
            }

            _taken.Clear();
        }
    }
}