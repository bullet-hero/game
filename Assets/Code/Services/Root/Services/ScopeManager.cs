using System;
using System.Collections.Generic;
using BH.Services.Root.Models;
using BH.Shared.Logging;
using UniRx;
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
        }
        public void Dispose()
        {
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