using System;
using System.Collections.Generic;
using System.Threading;
using BH.Services.Root.Models;
using BH.Services.Shared.Progress;
using BH.Shared.Logging;
using BH.Shared.Progress;
using Cysharp.Threading.Tasks;
using UniRx;
using UnityEngine;
using VContainer.Unity;

namespace BH.Services.Root.Services
{
    public class ScopeManager : IDisposable
    {
        private readonly LifetimeScope _rootScope;
        private readonly LoadingScreenService _loading;

        private readonly Dictionary<string, LifetimeScope> _scopePrefabs;
        private readonly string _bootKey;

        private LifetimeScope _activeScope;
        private string _activeKey;

        private readonly CancellationTokenSource _cts = new();
        private bool _swapping;

        // One source per load, replaced rather than disposed: the token outlives Swap (the incoming
        // screen links to it), so disposing here would race a child still being built.
        private CancellationTokenSource _loadCts = new();
        private CancellationToken _loadToken;

        private readonly Subject<string> _onLoad = new();
        private readonly Subject<string> _onUnloaded = new();

        public IObservable<string> OnLoad => _onLoad;
        public IObservable<string> OnUnloaded => _onUnloaded;

        /// <summary> The key <see cref="Boot"/> opens, and where an abandoned load goes back to. </summary>
        public string BootKey => _bootKey;

        /// <summary> The key of the screen that is up, or null before the first one is built. </summary>
        public string ActiveKey => _activeKey;

        // Cancelling only cancels the token; where to go next is the caller's (a game screen leaves,
        // the editor cancelling an import stays).

        /// <summary> The token of the load currently in flight. Cancelled by <see cref="CancelLoad"/>
        /// and by nothing else; a screen's own work should link to it. </summary>
        public CancellationToken LoadToken => _loadToken;

        /// <summary> Whether the load in flight has been abandoned by the player. </summary>
        public bool LoadCancelled => _loadToken.IsCancellationRequested;

        /// <summary> Whether a swap is in flight; <see cref="Load"/> drops a second one. </summary>
        public bool IsSwapping => _swapping;

        /// <summary> Abandons the load in flight. Idempotent. </summary>
        public void CancelLoad()
        {
            if (_loadCts == null || _loadCts.IsCancellationRequested) return;

            BHLogger.Log<ScopeManager>("Load cancelled by the player");
            _loadCts.Cancel();
        }

        public ScopeManager(ScopeManagerSettings settings, LifetimeScope rootScope, LoadingScreenService loading)
        {
            _bootKey = settings.BootKey;
            _rootScope = rootScope;
            _loading = loading;

            _scopePrefabs = new Dictionary<string, LifetimeScope>(settings.Bindings.Length);
            foreach (var binding in settings.Bindings)
                _scopePrefabs.Add(binding.Key, binding.Scope);

            _loadToken = _loadCts.Token;

            Application.quitting += OnQuitting;
        }

        // Dispose is too late on the way OUT of the app: Application.quitting fires before the scene
        // teardown that may already have destroyed the PanelRenderer. Unload is idempotent.
        private void OnQuitting()
        {
            _cts.Cancel();
            Unload();
        }

        // Unloading here is deterministic teardown: this service is disposed BEFORE OverlayUIPanelService
        // (reverse registration), whose Dispose releases every panel element. Do not reorder.

        /// <summary> Unloads the active screen before anything the panel depends on goes away. </summary>
        public void Dispose()
        {
            Application.quitting -= OnQuitting;

            _cts.Cancel();
            _cts.Dispose();

            _loadCts?.Cancel();
            _loadCts?.Dispose();
            _loadCts = null;

            Unload();

            _onLoad.Dispose();
            _onUnloaded.Dispose();
        }

        // No loading screen on boot: there is no outgoing screen and the frame wait would be pure delay.

        // An unknown key is not an error (only --editor passes one): fall back to the usual screen.

        /// <summary> Builds the first screen - <paramref name="key"/>, or the boot key when it is
        /// null or bound to nothing. </summary>
        public void Boot(string key = null)
        {
            if (!string.IsNullOrEmpty(key) && !_scopePrefabs.ContainsKey(key))
            {
                BHLogger.LogWarning<ScopeManager>($"No scope is bound to '{key}'; booting '{_bootKey}'");
                key = null;
            }

            Open(string.IsNullOrEmpty(key) ? _bootKey : key);
        }

        // Every swap raises the loading screen; the INCOMING entry point lowers it (EndScreenLoad).
        // Waits two frames for it to be DRAWN: setting display paints only on the next frame, and the
        // teardown of a whole level would otherwise run inside the frame that has not drawn it.
        private const int FramesToPaintLoadingScreen = 2;

        /// <summary> Raises the loading screen on the CURRENT screen, then swaps to <paramref
        /// name="key"/>; the incoming screen's entry point lowers it. </summary>
        public void Load(string key)
        {
            // A second request while the first is still waiting for its frames would tear the same
            // screen down twice. Dropping it is the honest answer - the swap the player asked for is
            // already happening, and the loading screen is already over the button they pressed.
            if (_swapping) return;

            Swap(key).Forget();
        }

        private async UniTaskVoid Swap(string key)
        {
            _swapping = true;

            try
            {
                // A fresh source per load, so a Cancel pressed on the previous one cannot arrive
                // pre-cancelled here. The offer rides on the screen session because that is the one
                // that spans the whole swap - see BeginScreenLoad's own header.
                _loadCts = new CancellationTokenSource();
                _loadToken = _loadCts.Token;

                _loading.BeginScreenLoad(LoadingStage.Unloading, CancelLoad);
                await UniTask.DelayFrame(FramesToPaintLoadingScreen, PlayerLoopTiming.Update, _cts.Token);

                // Cancelled before anything was torn down: staying on the live screen costs nothing.
                if (_loadCts.IsCancellationRequested)
                {
                    _loading.EndScreenLoad();
                    return;
                }

                Unload();
                Open(key);
            }
            catch (OperationCanceledException)
            {
                // The app is going away mid-swap. Whatever was unloaded stays unloaded; building the
                // incoming screen into a container that is being torn down is what must not happen.
            }
            finally
            {
                _swapping = false;
            }
        }

        private void Open(string key)
        {
            _activeKey = key;
            _onLoad.OnNext(_activeKey);

            var scopePrefab = _scopePrefabs[_activeKey];
            BHLogger.Log<ScopeManager>($"Load scope {scopePrefab.GetType().Name}");
            _activeScope = _rootScope.CreateChildFromPrefab(scopePrefab);
        }

        public void Unload()
        {
            if (!_activeScope) return;

            BHLogger.Log<ScopeManager>($"Unload scope {_activeScope.GetType().Name}");
            _activeScope.Dispose();
            _activeScope = null;

            _onUnloaded.OnNext(_activeKey);
            _activeKey = null;
        }
    }
}