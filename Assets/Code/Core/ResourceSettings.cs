using BH.SDK.Rules;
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
        // Bounds nested-prefab recursion depth for both PrefabMaterializer.Resync's outward
        // propagation and its cycle check - materialization has no per-level-load object pools to
        // size anymore (see PrefabMaterializer's own doc comment: it only runs at edit time).
        //
        // The number itself belongs to the SAVE FORMAT, not to this project: a file nesting deeper
        // than PrefabRules.MaxInheritanceLevel cannot be materialized correctly by any consumer, so
        // the SDK is the source of truth and this field only exists to let a device go LOWER. Don't
        // raise it above the SDK constant - the level would then be one this game accepts and every
        // other tool rejects.
        [field: SerializeField] public int Prefabs_MaxInheritanceLevel { get; private set; }
            = PrefabRules.MaxInheritanceLevel;
    }
}