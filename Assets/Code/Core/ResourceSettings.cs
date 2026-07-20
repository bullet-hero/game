using UnityEngine;

namespace BH.Core
{
    [CreateAssetMenu(menuName = "Game/Core/" + nameof(ResourceSettings),
        fileName = nameof(ResourceSettings))]
    public class ResourceSettings : ScriptableObject
    {
        [field: Header("Resource Limits")]
        [field: SerializeField] public int MaxGameDefinedTextures { get; private set; } = 64;
        [field: SerializeField] public int MaxGameDefinedFonts { get; private set; } = 64;
        [field: SerializeField] public int MaxGameDefinedAudios { get; private set; } = 64;
        [field: Space]
        [field: SerializeField] public int MaxUserDefinedTextures { get; private set; } = 64;
        [field: SerializeField] public int MaxUserDefinedFonts { get; private set; } = 64;
        [field: SerializeField] public int MaxUserDefinedAudios { get; private set; } = 64;
        
        public int MaxDefinedTexture => MaxGameDefinedTextures + MaxUserDefinedTextures;
        public int MaxDefinedFont => MaxGameDefinedFonts + MaxUserDefinedFonts;
        public int MaxDefinedAudio => MaxGameDefinedAudios + MaxUserDefinedAudios;
        
        [field: Header("Values")]
        [field: SerializeField] public int DefaultUserResourcesCapacity { get; private set; } = 32;
        [field: SerializeField] public int MaxFontTextLength { get; private set; } = 512;
        [field: SerializeField] public int MaxTextAlloc { get; private set; } = 256;
        [field: SerializeField] public int ResourcePoolCapacity { get; private set; } = 16;
        
        [field: SerializeField] public int ResourceLoadingLimitCount { get; private set; } = 2;
        [field: SerializeField] public int ResourceDefaultWebTimeout { get; private set; } = 5;
        
        [field: Header("LevelBuilder Values")]
        [field: SerializeField] public int InstancesCapacity { get; private set; } = 1000;
        [field: SerializeField] public int AudioCapacity { get; private set; } = 8;
        [field: SerializeField] public int InframeCapacity { get; private set; } = 32;
        
        [field: SerializeField] public int ThemesCapacity { get; private set; } = 2;
        [field: SerializeField] public int ThemeKeysCapacity { get; private set; } = 4;
        [field: SerializeField] public int CameraKeysCapacity { get; private set; } = 32;
        [field: SerializeField] public int PlayerKeysCapacity { get; private set; } = 16;
        
        [field: SerializeField] public int TextureInstancesCapacity { get; private set; } = 192;
        [field: SerializeField] public int EffectInstancesCapacity { get; private set; } = 32;
        [field: SerializeField] public int TextInstancesCapacity { get; private set; } = 32;
        [field: SerializeField] public int InstanceKeysCapacity { get; private set; } = 4;
        
        [field: SerializeField] public int CompositeShapeCapacity { get; private set; } = 16;
        [field: SerializeField] public int ShapeKeysCapacity { get; private set; } = 16;
        [field: SerializeField] public int PostProcessingCapacity { get; private set; } = 4;
        
        [field: Header("Prefab Values")]
        [field: SerializeField] public int Prefabs_PoolCapacity { get; private set; } = 1024;
        [field: SerializeField] public int Prefabs_MaxInheritanceLevel { get; private set; } = 8;
        [field: SerializeField] public int Prefabs_ResultsPoolCapacity { get; private set; } = 1024;
        [field: SerializeField] public int Prefabs_ResolveIdsPoolCapacity { get; private set; } = 1024;
        [field: SerializeField] public int Prefabs_ResolveModificationsPoolCapacity { get; private set; } = 1024;
        [field: SerializeField] public int Prefabs_ResolvePrefabsPoolCapacity { get; private set; } = 32;
    }
}