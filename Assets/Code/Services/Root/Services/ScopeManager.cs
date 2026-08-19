using System;
using System.Collections.Generic;
using BH.Services.Root.Models;
using BH.Shared.Logging;
using UniRx;
using UnityEngine;
using VContainer.Unity;

namespace BH.Services.Root.Services
{
    public class ScopeManager : IDisposable
    {
        private readonly LifetimeScope _rootScope;
        
        private readonly Dictionary<string, LifetimeScope> _scopePrefabs;
        private readonly string _bootKey;
        
        private LifetimeScope _activeScope;
        private string _activeKey;

        private readonly Subject<string> _onLoad = new();
        private readonly Subject<string> _onUnloaded = new();

        public IObservable<string> OnLoad => _onLoad;
        public IObservable<string> OnUnloaded => _onUnloaded;

        public ScopeManager(ScopeManagerSettings settings, LifetimeScope rootScope)
        {
            _bootKey = settings.BootKey;
            _rootScope = rootScope;

            _scopePrefabs = new Dictionary<string, LifetimeScope>(settings.Bindings.Length);
            foreach (var binding in settings.Bindings)
                _scopePrefabs.Add(binding.Key, binding.Scope);

            Application.quitting += OnQuitting;
        }

        // Dispose alone is too late on the way OUT of the app, and that is not the same failure the note
        // below describes. Disposing the root scope is driven by `LifetimeScope.OnDestroy`, which Unity
        // runs while it is already tearing the scene down - by then the screen's `PanelRenderer` object
        // may itself have been destroyed, its panel has released every element, and the ordering this
        // class exists to guarantee has nothing left to guarantee. `Application.quitting` fires BEFORE
        // any of that (it precedes OnApplicationQuit/OnDisable/OnDestroy), so the screen unloads against
        // a live tree exactly as it does on an ordinary screen swap.
        //
        // Unload is idempotent, so the Dispose that follows finds nothing to do and the normal
        // screen-swap path is untouched.
        private void OnQuitting() => Unload();
        // Unloading here is what gives the app a DETERMINISTIC teardown, and leaving it out is not a
        // missing nicety - it breaks the screen's UI teardown outright. The screen's visual tree
        // belongs to a `PanelRenderer` fed by the one shared `PanelSettings`, and `Services.Root`'s
        // `OverlayUIPanelService.Dispose` clears that asset's `targetTexture`, which makes UI Toolkit
        // release every element of the panel. VContainer disposes in reverse registration order, so
        // this service is torn down BEFORE that one - meaning the screen either unloads right here,
        // while its tree is still alive, or it waits for Unity to destroy its GameObject on its own
        // and `RootChildService.Dispose` then walks a released tree ("You can't modify a VisualElement
        // after its resources are released", thrown once per view that touches its own elements).
        //
        // Ordering it the other way round is not an option: the panel must have a target before the
        // first screen is created from `Boot()`, which is why `OverlayUIPanelService` is registered
        // first in the first place.

        /// <summary> Unloads the active screen before anything the panel depends on goes away. </summary>
        public void Dispose()
        {
            Application.quitting -= OnQuitting;
            Unload();

            _onLoad.Dispose();
            _onUnloaded.Dispose();
        }

        public void Boot() => Load(_bootKey);
        
        public void Load(string key)
        {
            if (_activeScope) Unload();

            _activeKey = key;
            _onLoad.OnNext(_activeKey);
            
            var scopePrefab = _scopePrefabs[_activeKey];
            BHLogger.Log<ScopeManager>($"Load scope {scopePrefab.GetType().Name}");
            var childScope = _rootScope.CreateChildFromPrefab(scopePrefab);
            _activeScope = childScope;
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