using System;
using BH.Shared.Extensions;
using UnityEngine.UIElements;

namespace BH.Services.GameEditor.Utils
{
    // A panel nobody can see owes ONE refresh on an edit instead of refreshing synchronously: a hidden or
    // detached root records a debt and polls the parent chain, repaying once. A visible root refreshes at
    // once (dispatch order). Visibility is IsDisplayedInHierarchy plus attachment, never View.IsVisible.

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
