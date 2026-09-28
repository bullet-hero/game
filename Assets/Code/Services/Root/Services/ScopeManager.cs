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

        // ONE SOURCE PER LOAD, replaced rather than disposed. A load's token outlives `Swap` - the
        // incoming screen's entry point links to it for the whole of Reading/Resources/Building - so
        // disposing it here would race a linked child that is still being built. Dropping the field
        // reference is enough: nothing holds a finished load's source once its entry point's own
        // linked source has been disposed by the `using` that made it, and a CancellationTokenSource
        // with no registrations left needs no Dispose to be collected.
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

        // WHAT CANCELLING MEANS IS THE CALLER'S, NOT THIS CLASS'S. This only cancels the token; where
        // to go afterwards is decided by whoever was doing the work, because the answers genuinely
        // differ - a game screen whose level never loaded has to leave, while the editor cancelling
        // an import stays exactly where it is with the level it already had.

        /// <summary> The token of the load currently in flight. Cancelled by <see cref="CancelLoad"/>
        /// and by nothing else; a screen's own work should link to it. </summary>
        public CancellationToken LoadToken => _loadToken;

        /// <summary> Whether the load in flight has been abandoned by the player. </summary>
        public bool LoadCancelled => _loadToken.IsCancellationRequested;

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

        // Dispose alone is too late on the way OUT of the app, and that is not the same failure the note
        // below describes. Disposing the root scope is driven by `LifetimeScope.OnDestroy`, which Unity
        // runs while it is already tearing the scene down - by then the app's `PanelRenderer` object may
        // itself have been destroyed, its panel has released every element, and the ordering this class
        // exists to guarantee has nothing left to guarantee. `Application.quitting` fires BEFORE any of
        // that (it precedes OnApplicationQuit/OnDisable/OnDestroy), so the screen unloads against a live
        // tree exactly as it does on an ordinary screen swap.
        //
        // Unload is idempotent, so the Dispose that follows finds nothing to do and the normal
        // screen-swap path is untouched.
        private void OnQuitting()
        {
            _cts.Cancel();
            Unload();
        }

        // Unloading here is what gives the app a DETERMINISTIC teardown, and leaving it out is not a
        // missing nicety - it breaks the screen's UI teardown outright. The app's visual tree belongs
        // to one `PanelRenderer` fed by the shared `PanelSettings`, and `Services.Root`'s
        // `OverlayUIPanelService.Dispose` clears that asset's `targetTexture`, which makes UI Toolkit
        // release every element of the panel. VContainer disposes in reverse registration order, so
        // this service is torn down BEFORE that one - meaning the screen either unloads right here,
        // while the tree is still alive, or its views are disposed against a released one ("You can't
        // modify a VisualElement after its resources are released", thrown once per view that touches
        // its own elements).
        //
        // Ordering it the other way round is not an option: the panel must have a target before it is
        // built at all, which is why `RootScope` initializes `OverlayUIPanelService` by hand in `Awake`
        // and hands the instance over here.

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

        // NO LOADING SCREEN ON BOOT, and it is the one transition that genuinely has nothing to cover:
        // there is no outgoing screen to tear down, the player is looking at the engine's own splash
        // rather than at anything of ours, and the indicator would appear only to be replaced by the
        // menu it was standing in for. Every other transition goes through `Load`, which raises it.
        //
        // Building the first screen directly also skips the frame wait `Load` takes, which would
        // otherwise be added to the boot for no one to see.

        // THE KEY IS AN ARGUMENT AND AN UNKNOWN ONE IS NOT AN ERROR. The only caller that passes one
        // is the command line (`--editor`), and a key nothing binds has to leave the game opening
        // its usual screen: `_scopePrefabs[key]` would throw here, on the one code path that has no
        // screen to report an exception on and nothing to fall back to.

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

        // EVERY screen swap raises the loading screen, and the INCOMING screen's entry point is what
        // lowers it (`LoadingScreenService.EndScreenLoad`) - see that method for why the pair is named
        // rather than a `using`. Opening it here rather than at each call site is what makes both Play
        // buttons and both exits out of a run covered without anyone opting in.
        //
        // THE SWAP WAITS FOR THE INDICATOR TO BE DRAWN, and that wait is the whole reason this is not a
        // plain method any more. Raising the screen only sets `display` on an element; the frame that
        // paints it is the next one. Tearing the outgoing screen down in the same call therefore ran the
        // entire swap - which on the way out of a run is a whole level being disposed - inside the frame
        // that had not drawn the indicator yet, and the player saw the old screen freeze and then the
        // new one, with the loading screen appearing for the 40-50 ms left over at the end.
        //
        // Two frames rather than one, deliberately: one is the minimum that can work and leaves nothing
        // for a dropped or long frame, and the cost is paid once per swap against a wait measured in
        // hundreds of milliseconds.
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

                // CANCELLED BEFORE ANYTHING WAS TORN DOWN, which is the one case this class can
                // answer by itself: the screen behind the indicator is still the live one, so
                // staying on it costs nothing and loses nothing. Every later cancel lands inside the
                // incoming screen's entry point, which is the only thing that knows what it started.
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