using BH.Services.Game.Services;
using UnityEngine;

namespace BH.Services.Game.Models
{
    [CreateAssetMenu(menuName = "Game/Settings/" + nameof(AvatarSettings),
        fileName = nameof(AvatarSettings))]
    public class AvatarSettings : ScriptableObject
    {
        [field: SerializeField] public AvatarInitData InitData { get; private set; } = AvatarInitData.Default;
        [field: SerializeField] public AvatarSkinState FallbackSkin { get; private set; } = AvatarSkinState.Default;
        
        [field: SerializeField] public AvatarService.Settings ControllerSettings { get; private set; } = new();
        [field: SerializeField] public AvatarEmote FallbackEmote { get; private set; } = AvatarEmote.Default;
        [field: SerializeField] public AvatarRunData DefaultRunData { get; private set; } = AvatarRunData.Default;
    }
}