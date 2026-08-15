using System;
using UnityEngine;
using VContainer.Unity;

namespace BH.Services.Root.Models
{
    [CreateAssetMenu(menuName = "Game/ServicesRoot/" + nameof(ScopeManagerSettings),
        fileName = nameof(ScopeManagerSettings))]
    public class ScopeManagerSettings : ScriptableObject
    {
        [SerializeField] private string _bootKey;
        public string BootKey => _bootKey;
        
        [SerializeField] private ScopeBinding[] _bindings = Array.Empty<ScopeBinding>();
        public ScopeBinding[] Bindings => _bindings;

        [Serializable]
        public struct ScopeBinding
        {
            [SerializeField] private string _key;
            public string Key => _key;
            [SerializeField] private LifetimeScope _scope;
            public LifetimeScope Scope => _scope;
        }
    }
}