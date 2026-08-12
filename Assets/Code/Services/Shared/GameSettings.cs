using UnityEngine;

namespace BH.Services.Shared
{
    [CreateAssetMenu(menuName = "Game/ServicesShared/" + nameof(GameSettings),
        fileName = nameof(GameSettings))]
    public class GameSettings : ScriptableObject
    {
        [SerializeField] private float _damageTimeout = 1f;
        public float DamageTimeout => _damageTimeout;
    }
}