using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using SimpleUITK.Interfaces;
using UnityEngine;

namespace SimpleUITK
{
    public class ViewManager : IViewManager
    {
        /// <summary> List of ALL types </summary>
        private readonly Dictionary<Type, View> _registry = new();

        /// <summary> List of all active types, contains only from registry </summary>
        // IMPORTANT: by behaviour - it's Stack, but for modification optimizations - it's List
        private readonly List<View> _stack = new();

        /// <summary> Scratch space for <see cref="ClearOwner"/>, which cannot walk the registry it
        /// is removing from. </summary>
        private readonly List<View> _ownerBuffer = new();

        private int _lastWindowIndex = NoWindowIndex;
        private const int NoWindowIndex = -1;

        public ViewManagerConfig Config { get; }

        public IReadOnlyDictionary<Type, View> Registry => _registry;
        public int RegistryCount => _registry.Count;
        public bool RegistryIsEmpty => _registry.Count == 0;

        public IEnumerable<View> Stack => _stack;
        public int StackCount => _stack.Count;
        public bool StackIsEmpty => _stack.Count == 0;

        public ViewManager()
        {
            Config = new ViewManagerConfig();
        }

        public ViewManager(ViewManagerConfig config)
        {
            Config = config;
        }

        public void Clear()
        {
            foreach (var view in Registry.Values)
            {
                try
                {
                    // Hide before disposing, exactly like UnregisterView does. A view that
                    // subscribes to something outside itself in ShowImpl releases it in HideImpl,
                    // so disposing a still-visible view left those subscriptions alive after the
                    // whole screen was gone - the next key press then reached a dead view.
                    HideForce(view);
                    Dispose(view);
                }
                catch (Exception exception)
                {
                    Debug.LogException(exception);
                }
            }

            _stack.Clear();
            _registry.Clear();
        }

        public void RegisterView(View view, object owner = null)
        {
            if (AssertEmptyView(view)) return;

            _registry.Add(view.GetType(), view);
            view.Manager = this;
            view.Owner = owner;
            Initialize(view);

            if (Config.HideViewOnRegistry)
                HideForceOnRegistry(view);
        }

        public void UnregisterView(View view)
        {
            if (view == null) return; // Deinitialization must not execute any exception
            UnregisterView(view.GetType());
        }

        public void UnregisterView(Type viewType)
        {
            // Try remove from registry
            if (_registry.Remove(viewType, out var view))
            {
                // Hide view (not always) and remove from stack
                InternalHide(view);

                Dispose(view);
                view.Manager = null;
                view.Owner = null;
            }
        }

        // ONE MANAGER, SEVERAL LIFETIMES, and this is what keeps them apart. The manager is app-wide
        // (it is registered on the root container), while a screen's views live and die with that
        // screen - so unloading one may not be `Clear()`, which would take the app-wide views down
        // with it. `Clear()` stays for the one case that really does end everything: quitting.
        //
        // Snapshotted before anything is removed, because unregistering mutates the registry this
        // walks - and taken in REVERSE, so a view that adopted another in its own Initialize is torn
        // down before the one it adopted (registration order is what `_registry` preserves).

        /// <summary> Unregisters every view registered under <paramref name="owner"/>, leaving the
        /// rest of the registry alone. </summary>
        public void ClearOwner(object owner)
        {
            if (RegistryIsEmpty) return;

            _ownerBuffer.Clear();
            foreach (var view in _registry.Values)
            {
                if (ReferenceEquals(view.Owner, owner))
                    _ownerBuffer.Add(view);
            }

            for (var i = _ownerBuffer.Count - 1; i >= 0; i--)
            {
                try
                {
                    UnregisterView(_ownerBuffer[i].ViewType);
                }
                catch (Exception exception)
                {
                    // Same guarantee Clear() makes: one view that throws on the way out must not
                    // leave the rest of the layer registered against a screen that is already gone.
                    Debug.LogException(exception);
                }
            }

            _ownerBuffer.Clear();
        }

        public bool InStack<TView>() where TView : View => InStack(typeof(TView));

        public bool InStack(Type viewType)
        {
            if (StackIsEmpty) return false;
            var view = FindInStack(viewType);
            return view != null;
        }

        public bool InRegistry<TView>() where TView : View => InRegistry(typeof(TView));

        public bool InRegistry(Type viewType)
        {
            if (RegistryIsEmpty) return false;
            var view = FindInRegistry(viewType);
            return view != null;
        }

        public bool InStackFront<TView>() where TView : View => InStackFront(typeof(TView));

        public bool InStackFront(Type viewType)
        {
            if (StackIsEmpty) return false;
            var view = _stack.Last();
            return view.ViewType == viewType;
        }

        public bool IsVisible<TView>() where TView : View => IsVisible(typeof(TView));

        public bool IsVisible(Type viewType)
        {
            var view = FindInRegistry(viewType);
            if (AssertEmptyView(view, viewType)) return false;

            var viewIndex = _stack.IndexOf(view);
            if (viewIndex == -1) return false;

            // means view is last "Window" or any next "View" after it
            return viewIndex >= _lastWindowIndex;
        }

        public TView Show<TView>() where TView : View => (TView)Show(typeof(TView));

        public View Show(Type viewType)
        {
            var view = FindInRegistry(viewType);
            if (AssertEmptyView(view, viewType)) return null;
            if (view.Manager != this)
                throw new ArgumentException($"View is not owned by this manager");

            InternalShow(view);
            return view;
        }

        public TView Hide<TView>() where TView : View => (TView)Hide(typeof(TView));

        public View Hide(Type viewType)
        {
            var view = FindInRegistry(viewType);
            if (AssertEmptyView(view, viewType)) return null;
            if (view.Manager != this)
                throw new ArgumentException($"View is not owned by this manager");

            InternalHide(view);
            return view;
        }

        public void UpdateMode<TView>(ManagedMode mode) where TView : View => UpdateMode(typeof(TView), mode);

        public void UpdateMode(Type viewType, ManagedMode mode)
        {
            var view = FindInRegistry(viewType);
            if (AssertEmptyView(view, viewType)) return;
            if (view.Manager != this)
                throw new ArgumentException($"View is not owned by this manager");

            // if (view.ManagedMode == mode) return;
            if (view.ManagedMode == ManagedMode.Window && mode == ManagedMode.View) // lower
            {
                var viewIndex = _stack.IndexOf(view);
                if (viewIndex == -1) return;
                if (viewIndex == _lastWindowIndex)
                {
                    var counter = viewIndex - 1;
                    while (counter >= 0)
                    {
                        var prevView = _stack[counter];
                        ShowForce(prevView);
                        if (prevView.ManagedMode == ManagedMode.Window) break;
                        counter--;
                    }

                    _lastWindowIndex = counter;
                }
            }
            else if (view.ManagedMode == ManagedMode.View && mode == ManagedMode.Window) // upper
            {
                var viewIndex = _stack.IndexOf(view);
                if (viewIndex > _lastWindowIndex)
                {
                    var startIndex = _lastWindowIndex >= 0 ? _lastWindowIndex : 0;
                    for (var i = startIndex; i < viewIndex; i++)
                        HideForce(_stack[i]);
                    _lastWindowIndex = viewIndex;
                }
            }

            view.ManagedMode = mode;
        }

        public void BackUntil<TView>(bool include = false)
            where TView : View => BackUntil(typeof(TView), include);

        public void BackUntil(Type viewType, bool include = false)
        {
            while (!StackIsEmpty && _stack.Last().ViewType != viewType)
                InternalBack();
            if (include && !StackIsEmpty)
                InternalBack();
        }

        public void Back()
        {
            InternalBack();
        }

        public void HideAll()
        {
            while (!StackIsEmpty)
                InternalBack();
        }

        public TView FindInRegistry<TView>() where TView : View => (TView)FindInRegistry(typeof(TView));
        public View FindInRegistry(Type viewType) => _registry.GetValueOrDefault(viewType);
        public TView FindInStack<TView>() where TView : View => (TView)FindInStack(typeof(TView));

        public View FindInStack(Type viewType) =>
            _stack.FirstOrDefault(view => view != null && view.ViewType == viewType);

        private bool AssertEmptyView(View view)
        {
            if (view == null)
            {
                const string message = "View has been destroyed or null";

                if (Config.ThrowException)
                    throw new ArgumentNullException(nameof(view));

                Debug.LogError(message);
                return true;
            }

            return false;
        }

        private bool AssertEmptyView(View view, Type viewType)
        {
            if (view == null)
            {
                const string message = "View of type {0} has been destroyed or null";

                if (Config.ThrowException)
                    throw new ArgumentNullException(viewType.Name);

                Debug.LogErrorFormat(message, viewType.Name);
                return true;
            }

            return false;
        }

        // Internals

        private void InternalShow(View view)
        {
            if (view.IsVisible) return;

            if (view.ManagedMode == ManagedMode.Window)
            {
                if (!StackIsEmpty)
                {
                    var startIndex = _lastWindowIndex >= 0 ? _lastWindowIndex : 0;
                    for (var i = startIndex; i < StackCount; i++)
                        HideForce(_stack[i]);
                }

                _lastWindowIndex = StackCount;
            }

            // Show and add to stack
            ShowForce(view);
            _stack.Add(view);

            // AFTER the show, not before it, and a view with View.DetachWhenHidden is why: while
            // hidden its subtree is out of the panel entirely, so BringToFront had no parent to
            // reorder within and silently did nothing - the window then came back at whatever
            // sibling index it was detached from instead of on top. ShowForce is what puts it back.
            // For every other view the two orders are indistinguishable.

            // Put in front of everyone, no other sorting needed
            if (Config.AutoSorting)
                view.Root.BringToFront();
        }

        private void InternalHide(View view)
        {
            if (StackIsEmpty) return;

            var viewIndex = _stack.IndexOf(view);
            if (viewIndex == -1) return;

            // Remove from stack and hide
            _stack.RemoveAt(viewIndex);
            HideForce(view);

            if (view.ManagedMode == ManagedMode.Window)
                InternalShowUntilWindow();
        }

        private void InternalBack()
        {
            if (StackIsEmpty) return;

            var lastIndex = StackCount - 1;
            var view = _stack[lastIndex];

            // Delete from stack and hide
            _stack.RemoveAt(lastIndex);
            HideForce(view);

            if (view.ManagedMode == ManagedMode.Window)
                InternalShowUntilWindow();
        }

        private void InternalShowUntilWindow()
        {
            var counter = StackCount - 1;
            while (counter >= 0)
            {
                var prevView = _stack[counter];
                ShowForce(prevView);

                if (prevView.ManagedMode == ManagedMode.Window)
                {
                    _lastWindowIndex = counter;
                    return;
                }

                counter--;
            }

            _lastWindowIndex = NoWindowIndex;
        }

#if UNITY_EDITOR
        private const string LogPrefix = "[<b><color=#8CB6C1>ViewManager</color></b>]: ";
#else
		private const string LogPrefix = "[ViewManager]: ";
#endif

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private void ShowForce(View view)
        {
            if (view.IsVisible) return;
            if (Config.LogShowHide)
                Debug.Log(LogPrefix + $"Show {view.ViewName}");
            view.ShowManaged();
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private void HideForce(View view)
        {
            if (!view.IsVisible) return;
            if (Config.LogShowHide)
                Debug.Log(LogPrefix + $"Hide {view.ViewName}");
            view.HideManaged();
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private void HideForceOnRegistry(View view)
        {
            if (!view.IsVisible) return;
            if (Config.LogHideOnRegistry)
                Debug.Log(LogPrefix + $"Hide {view.ViewName}");
            view.HideManaged();
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private void Initialize(View view)
        {
            if (Config.LogInitializeDispose)
                Debug.Log(LogPrefix + $"Initialize {view.ViewName}");
            view.InitializeManaged();
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private void Dispose(View view)
        {
            if (Config.LogInitializeDispose)
                Debug.Log(LogPrefix + $"Dispose {view.ViewName}");
            view.DisposeManaged();
        }
    }
}