using System;
using UnityEngine;
using VContainer.Unity;

namespace BH.Services.Root.Models
{
    [CreateAssetMenu(menuName = "Game/ServicesRoot/" + nameof(ScopeManagerSettings),
        fileName = nameof(ScopeManagerSettings))]
    public class ScopeManagerSettings : ScriptableObject
    {
        [field: SerializeField] public string BootKey { get; private set; }
        [field: SerializeField] public ScopeBinding[] Bindings { get; private set; } = Array.Empty<ScopeBinding>();

        [Serializable]
        public struct ScopeBinding
        {
            [field: SerializeField] public string Key { get; private set; }
            [field: SerializeField] public LifetimeScope Scope { get; private set; }
        }
    }
}