using System.Collections.Generic;
using BH.Services.Root.Models;
using BH.Shared.Logging;
using VContainer.Unity;

namespace BH.Services.Root.Services
{
    public class ScopeManager
    {
        private readonly LifetimeScope _rootScope;
        
        private readonly Dictionary<string, LifetimeScope> _scopePrefabs;
        private readonly string _bootKey;
        private LifetimeScope _activeScope;

        public ScopeManager(ScopeManagerSettings settings, LifetimeScope rootScope)
        {
            _bootKey = settings.BootKey;
            _rootScope = rootScope;

            _scopePrefabs = new Dictionary<string, LifetimeScope>(settings.Bindings.Length);
            foreach (var binding in settings.Bindings)
                _scopePrefabs.Add(binding.Key, binding.Scope);
        }

        public void Boot() => Load(_bootKey);
        
        public void Load(string key)
        {
            if (_activeScope) Unload();
            
            var scopePrefab = _scopePrefabs[key];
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
        }
    }
}