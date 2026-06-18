using UnityEngine;

namespace BH.Services.Shared
{
    [CreateAssetMenu(menuName = "Game/ServicesShared/" + nameof(GameSettings),
        fileName = nameof(GameSettings))]
    public class GameSettings : ScriptableObject
    {
        [field: SerializeField] public float DamageTimeout { get; private set; } = 1f;
    }
}