using System;
using BH.Shared.Extensions;
using UnityEngine.UIElements;

namespace BH.Services.GameEditor.Utils
{
    // A PANEL NOBODY CAN SEE DOES NOT REFRESH ON AN EDIT, IT OWES ONE. Every inspector and level
    // panel subscribed to LevelEditor.AnyApplied used to refresh synchronously whether or not it was
    // on screen, and several of those refreshes walk the level (override toggles, track bindings).
    // This is InspectorResolvedView's debt-and-poll shape made reusable: a request while the root is
    // hidden or detached records the debt and starts a cheap parent-chain poll, which repays it once
    // and stops. A visible root refreshes synchronously, exactly as the subscriber did before, since
    // deferring it would reorder it against the other listeners of the same dispatch.
    //
    // Visibility is IsDisplayedInHierarchy plus panel attachment, never View.IsVisible: for the
    // inspectors that flag means "bound", and they stay bound while the right panel is closed.

    /// <summary> Runs a refresh now when its root is on screen, otherwise once it next is. </summary>
    public sealed class HiddenRefreshGate : IDisposable
    {
        /// <summary> How often a hidden root is re-checked; only walks the parent chain. </summary>
        private const long RetryIntervalMs = 200;

        private readonly VisualElement _root;
        private readonly Action _refresh;
        private IVisualElementScheduledItem _retry;
        private bool _owed;

        public HiddenRefreshGate(VisualElement root, Action refresh)
        {
            _root = root ?? throw new ArgumentNullException(nameof(root));
            _refresh = refresh ?? throw new ArgumentNullException(nameof(refresh));
        }

        private bool IsShown => _root.panel != null && _root.IsDisplayedInHierarchy();

        /// <summary> Refreshes now if shown; otherwise records the debt and polls until shown. </summary>
        public void Request()
        {
            if (IsShown)
            {
                StopRetry();
                _owed = false;
                _refresh();
                return;
            }

            _owed = true;
            _retry ??= _root.schedule.Execute(CheckShown).Every(RetryIntervalMs);
        }

        public void Dispose()
        {
            StopRetry();
            _owed = false;
        }

        private void CheckShown()
        {
            if (!_owed)
            {
                StopRetry();
                return;
            }

            if (!IsShown) return;

            StopRetry();
            _owed = false;
            _refresh();
        }

        private void StopRetry()
        {
            _retry?.Pause();
            _retry = null;
        }
    }
}
