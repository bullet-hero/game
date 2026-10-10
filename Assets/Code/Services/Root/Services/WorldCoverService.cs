using System;
using System.Collections.Generic;
using BH.Services.Root.Utils;
using BH.Shared.Rendering;
using UniRx;
using UnityEngine;
using UnityEngine.UIElements;
using VContainer.Unity;

namespace BH.Services.Root.Services
{
    // Disables the world camera while an opaque full-screen covers-world element is displayed: rendering
    // stops, simulation never does. The UI still needs a frame, so a presenter outside the game screen
    // clears and composites it. Docs/Architecture/UI_LAYOUT.md, Docs/Issues/UI_FILL_HISTORY.md

    /// <summary> Turns the world camera off while an opaque full-screen element covers it. </summary>
    public class WorldCoverService : ITickable, IDisposable
    {
        /// <summary> The USS class an opaque, full-screen element carries. </summary>
        public const string CoversWorldClass = "covers-world";

        private const string PresenterName = "BH World Cover Presenter";

        private readonly Camera _camera;
        private readonly Func<VisualElement> _root;
        private readonly CompositeDisposable _disposables = new();
        private readonly List<VisualElement> _candidates = new();

        private Camera _presenter;
        private bool _cameraDisabled;
        private bool _stale = true;

        public WorldCoverService(Camera camera, ScreenPanel panel, ScopeManager scopes)
            : this(camera, () => panel?.Root)
        {
            // Both fire around a screen's layer rather than after it is built - OnLoad before the
            // scope exists at all - so they only mark the set stale, and the next tick rebuilds it.
            scopes.OnLoad.Subscribe(_ => Invalidate()).AddTo(_disposables);
            scopes.OnUnloaded.Subscribe(_ => Invalidate()).AddTo(_disposables);
        }

        internal WorldCoverService(Camera camera, Func<VisualElement> root)
        {
            _camera = camera;
            _root = root;
        }

        /// <summary> Rebuilds the set of cover candidates on the next tick. Called on every screen
        /// swap; a caller that adds a `covers-world` element at runtime owes one too. </summary>
        public void Invalidate() => _stale = true;

        public void Tick()
        {
            if (_camera == null) return;

            if (_stale) Rescan();

            if (!IsCovered())
            {
                Uncover();
                return;
            }

            if (!_cameraDisabled)
            {
                _camera.enabled = false;
                _cameraDisabled = true;
            }

            // Re-checked every frame rather than decided once: a screen swap under a cover moves the
            // game's presenter in or out, and two presenters would composite the UI twice.
            var needsPresenter = OverlayUICompositeFeature.LevelFrame == null;
            if (needsPresenter)
            {
                EnsurePresenter();
                _presenter.backgroundColor = _camera.backgroundColor;
                if (!_presenter.enabled) _presenter.enabled = true;
            }
            else if (_presenter != null && _presenter.enabled)
            {
                _presenter.enabled = false;
            }
        }

        private void Rescan()
        {
            var root = _root();

            // Left stale while there is no tree yet - the panel is built a frame or two into the run.
            if (root == null) return;

            _candidates.Clear();
            root.Query(className: CoversWorldClass).ToList(_candidates);
            _stale = false;
        }

        private bool IsCovered()
        {
            var root = _root();
            if (root == null) return false;

            for (var i = 0; i < _candidates.Count; i++)
                if (IsDisplayedUnder(_candidates[i], root))
                    return true;

            return false;
        }

        // Displayed all the way up to the root: a DetachWhenHidden view keeps display:flex itself. Inline and
        // resolved style are both read (views hide through the inline one).
        private static bool IsDisplayedUnder(VisualElement element, VisualElement root)
        {
            for (var e = element; e != null; e = e.hierarchy.parent)
            {
                if (e.style.display.keyword == StyleKeyword.Undefined &&
                    e.style.display.value == DisplayStyle.None) return false;
                if (e.resolvedStyle.display == DisplayStyle.None) return false;
                if (e == root) return true;
            }

            return false;
        }

        private void Uncover()
        {
            if (_presenter != null && _presenter.enabled) _presenter.enabled = false;
            if (!_cameraDisabled) return;

            _cameraDisabled = false;
            if (_camera != null) _camera.enabled = true;
        }

        private void EnsurePresenter()
        {
            if (_presenter != null) return;

            _presenter = LevelFramePresenter.Create(PresenterName, _camera.depth + 1);
            _presenter.clearFlags = CameraClearFlags.SolidColor;
        }

        public void Dispose()
        {
            _disposables.Dispose();
            Uncover();

            if (_presenter == null) return;

            // Immediate outside Play mode: an EditMode test disposes this, and Destroy refuses there.
            if (Application.isPlaying) UnityEngine.Object.Destroy(_presenter.gameObject);
            else UnityEngine.Object.DestroyImmediate(_presenter.gameObject);
            _presenter = null;
        }
    }
}