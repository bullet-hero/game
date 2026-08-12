using UnityEngine;

namespace BH.Services.Shared.Avatars
{
    [CreateAssetMenu(menuName = "Game/Settings/" + nameof(AvatarSettings),
        fileName = nameof(AvatarSettings))]
    public class AvatarSettings : ScriptableObject
    {
        [SerializeField] private AvatarInitData _initData = AvatarInitData.Default;
        public AvatarInitData InitData => _initData;
        [SerializeField] private AvatarSkinState _fallbackSkin = AvatarSkinState.Default;
        public AvatarSkinState FallbackSkin => _fallbackSkin;
        
        [SerializeField] private AvatarController.Settings _controllerSettings = new();
        public AvatarController.Settings ControllerSettings => _controllerSettings;
        [SerializeField] private AvatarEmote _fallbackEmote = AvatarEmote.Default;
        public AvatarEmote FallbackEmote => _fallbackEmote;
        [SerializeField] private AvatarRunData _defaultRunData = AvatarRunData.Default;
        public AvatarRunData DefaultRunData => _defaultRunData;
    }
}