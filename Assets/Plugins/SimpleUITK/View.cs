using System;
using System.Runtime.CompilerServices;
using SimpleUITK.Interfaces;
using UnityEngine.UIElements;

namespace SimpleUITK
{
    // VISIBILITY IS STATE HERE, NOT A STYLE READ BACK, and that is what makes DetachWhenHidden
    // possible at all. `IsVisible` used to be `Root.style.display.value == DisplayStyle.Flex`, so a
    // view hidden any other way than by writing that one inline property went on answering "visible"
    // - and a detached element keeps its `display` at `Flex`. `ViewManager.ShowForce` opens with
    // `if (view.IsVisible) return;`, so such a view could never be shown again. Holding the answer
    // in a field takes the how out of the contract; the field is seeded from the same inline style
    // the property used to read, so a view authored hidden in UXML still starts hidden.
    //
    // SHOW AND HIDE RUN THROUGH ApplyShow/ApplyHide RATHER THAN CALLING ShowImpl/HideImpl DIRECTLY.
    // Those two are virtual and overridden across the project, and an override is free to forget its
    // `base` call - so anything that must happen on every show, for every view, cannot live in the
    // base implementation. The order inside them is the one `ViewLayer` states for teardown and for
    // the same reason: a view touches its own elements in ShowImpl/HideImpl, so it is attached
    // BEFORE ShowImpl and detached AFTER HideImpl, never the other way round.

    /// <summary> One UI surface: an element subtree plus the code bound to it. </summary>
    public class View : IDisposable
    {
        public VisualElement Root { get; }
        public IViewManager Manager { get; internal set; }
        public ManagedMode ManagedMode { get; internal set; }
        public bool Initialized { get; internal set; }

        // Who registered this view, so a manager shared by several lifetimes can drop one of them
        // without touching the others - see ViewLayer. Null means "belongs to whoever owns the
        // manager itself" and is the state every view registered without an owner stays in.

        /// <summary> The object that registered this view, or null. </summary>
        public object Owner { get; internal set; }

        private bool _visible;

        private VisualElement _detachedParent;
        private int _detachedIndex;

        public bool IsManaged => Manager != null;
        public bool IsVisible => _visible;
        public Type ViewType => GetType().UnderlyingSystemType;
        public string ViewName => GetType().Name;

        /// <summary> True while this view's subtree is out of the panel - see <see cref="DetachWhenHidden"/>. </summary>
        public bool IsDetached => _detachedParent != null;

        /// <summary> The panel this view belongs to, whether or not its subtree is attached right now -
        /// the panel of the parent it was detached from while <see cref="IsDetached"/>. Null only when the
        /// view is on no panel at all (never added, or the screen was torn down). </summary>
        public IPanel HostPanel => _detachedParent != null ? _detachedParent.panel : Root?.panel;

        // `display: none` takes a subtree out of layout and out of drawing, but NOT out of the
        // panel: UI Toolkit's per-frame UpdatePanels walk (bindings, styles, layout, transform)
        // still visits every element in it. Measured on the editor screen, where closed windows are
        // 18 211 of the tree's 18 318 elements: detaching them took UpdatePanels from 3.98 ms to
        // 0.09 ms and the whole main thread from 8.08 ms to 3.51 ms. Docs/Plans/UI_PANEL_COST_PLAN_COMPLETED.md
        // carries the numbers and the list of what detaching breaks.
        //
        // OPT-IN PER VIEW, because it is not free: an element out of the panel gets no scheduled
        // items (`element.schedule` stops until it is back), so a view whose own machinery lives on
        // the scheduler must not turn this on. It suits a top-level modal window and nothing else -
        // the docked panels and tabs need virtualization instead, which is a different job.

        /// <summary> Whether hiding this view also removes its subtree from the panel, so the
        /// per-frame panel walk stops visiting it. Off by default. </summary>
        protected virtual bool DetachWhenHidden => false;

        // Why a view has to declare this at all, and why both ends of the stack are needed rather
        // than one, is `ViewStackOrder`'s own header. Applied on every show, after the attach - a
        // detached subtree has no parent to reorder within, which is the same ordering
        // `ViewManagerConfig.AutoSorting` had to be moved for.

        /// <summary> Where this view puts itself among its siblings when shown. `Keep` by default. </summary>
        protected virtual ViewStackOrder StackOrderOnShow => ViewStackOrder.Keep;

        public View(VisualElement root)
        {
            Root = root ?? throw new ArgumentNullException(nameof(root));
            Manager = null;
            ManagedMode = ManagedMode.Window;
            _visible = ReadVisibilityFromStyle();
        }

        public View(VisualElement root, ManagedMode managedMode)
        {
            Root = root ?? throw new ArgumentNullException(nameof(root));
            Manager = null;
            ManagedMode = managedMode;
            _visible = ReadVisibilityFromStyle();
        }

        // A view authored hidden in UXML never receives a Hide to detach on - `ViewManager`'s own
        // HideForceOnRegistry declines the moment it reads IsVisible as false - so the one detach it
        // will ever get has to happen here. After InitializeImpl, because that is where a view
        // queries and binds its own elements.
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void Initialize()
        {
            if (Initialized) return;
            Initialized = true;

            using var _ = new StageScope(this, ViewStage.Initialize);

            InitializeImpl();

            if (!_visible) Detach();
        }

        // Reattached before DisposeImpl, which is the teardown contract ViewLayer's header states:
        // a view releases what it claimed by touching its own elements, and handing it a subtree
        // that is no longer parented to a panel is exactly what that warning is about.
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void Dispose()
        {
            if (!Initialized) return;
            Initialized = false;

            using var _ = new StageScope(this, ViewStage.Dispose);

            Attach();
            DisposeImpl();
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal void InitializeManaged()
        {
            using var _ = new StageScope(this, ViewStage.Initialize);

            InitializeImpl();
            if (!_visible) Detach();
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal void DisposeManaged()
        {
            using var _ = new StageScope(this, ViewStage.Dispose);

            Attach();
            DisposeImpl();
        }

        protected virtual void InitializeImpl() // do not call it directly
        {
        }

        protected virtual void DisposeImpl() // do not call it directly
        {
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void SetManagedMode(ManagedMode mode)
        {
            if (IsManaged)
                Manager.UpdateMode(ViewType, mode);
            else ManagedMode = mode;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void SetVisible(bool visible)
        {
            if (visible) Show();
            else Hide();
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void Show()
        {
            if (IsManaged)
                Manager.Show(ViewType);
            else ApplyShow();
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void Hide()
        {
            if (IsManaged)
                Manager.Hide(ViewType);
            else ApplyHide();
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal void ShowManaged() => ApplyShow();

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal void HideManaged() => ApplyHide();

        private void ApplyShow()
        {
            using var _ = new StageScope(this, ViewStage.Show);

            Attach();
            ApplyStackOrder();
            _visible = true;
            ShowImpl();
        }

        private void ApplyHide()
        {
            using var _ = new StageScope(this, ViewStage.Hide);

            _visible = false;
            HideImpl();
            Detach();
        }

        private void ApplyStackOrder()
        {
            switch (StackOrderOnShow)
            {
                case ViewStackOrder.Back:
                    Root.SendToBack();
                    break;

                case ViewStackOrder.Front:
                    Root.BringToFront();
                    break;
            }
        }

        protected virtual void ShowImpl() // do not call it directly
        {
            Root.style.display = new StyleEnum<DisplayStyle>(DisplayStyle.Flex);
        }

        protected virtual void HideImpl() // do not call it directly
        {
            Root.style.display = new StyleEnum<DisplayStyle>(DisplayStyle.None);
        }

        // ==================== Detach ====================

        // The parent AND the index, because sibling order is load-bearing: ScreenPanel's two hosts
        // are ordered so a screen can never rise above the loading indicator or the error window,
        // and AutoSorting moves a shown view within its own parent only.
        private void Detach()
        {
            if (!DetachWhenHidden) return;

            var parent = Root.hierarchy.parent;
            if (parent == null) return; // already out, or never added

            _detachedParent = parent;
            _detachedIndex = parent.hierarchy.IndexOf(Root);

            BlurFocusInside();
            Root.RemoveFromHierarchy();
        }

        private void Attach()
        {
            if (_detachedParent == null) return;

            // Clamped rather than trusted: siblings may have come and gone while this view was out,
            // and an index past the end throws where landing at the end does not.
            var count = _detachedParent.hierarchy.childCount;
            var index = _detachedIndex < count ? _detachedIndex : count;

            _detachedParent.hierarchy.Insert(index, Root);
            _detachedParent = null;
        }

        // UI Toolkit leaves a focused element focused when it is merely displayed away, and detaching
        // is worse than that: the focus controller would go on holding an element that is no longer
        // in the panel, so the keyboard reaches a window nobody can see.
        private void BlurFocusInside()
        {
            var focused = Root.panel?.focusController?.focusedElement as VisualElement;
            if (focused == null) return;
            if (focused != Root && !Root.Contains(focused)) return;

            focused.Blur();
        }

        private bool ReadVisibilityFromStyle()
            => Root.style.display.value == DisplayStyle.Flex;
    }
}