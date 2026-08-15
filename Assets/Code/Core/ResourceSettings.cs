using BH.SDK.Rules;
using UnityEngine;

namespace BH.Core
{
    [CreateAssetMenu(menuName = "Game/Core/" + nameof(ResourceSettings),
        fileName = nameof(ResourceSettings))]
    public class ResourceSettings : ScriptableObject
    {
        [Header("Resource Limits")]
        
        [SerializeField] private int _initialDefinedTextures = 16;
        public int InitialDefinedTextures => _initialDefinedTextures;
        
        [SerializeField] private int _initialDefinedFonts = 4;
        public int InitialDefinedFonts => _initialDefinedFonts;
        
        [SerializeField] private int _initialDefinedAudios = 8;
        public int InitialDefinedAudios => _initialDefinedAudios;
        
        [Header("Values")]
        
        [SerializeField] private int _defaultUserResourcesCapacity = 32;
        public int DefaultUserResourcesCapacity => _defaultUserResourcesCapacity;
        
        [SerializeField] private int _resourcePoolCapacity = 16;
        public int ResourcePoolCapacity => _resourcePoolCapacity;
        
        [SerializeField] private int _resourceLoadingLimitCount = 2;
        public int ResourceLoadingLimitCount => _resourceLoadingLimitCount;
        
        [SerializeField] private int _resourceDefaultWebTimeout = 5;
        public int ResourceDefaultWebTimeout => _resourceDefaultWebTimeout;
        
        [Header("LevelBuilder Values")]
        
        [SerializeField] private int _instancesCapacity = 1000;
        public int InstancesCapacity => _instancesCapacity;
        
        [SerializeField] private int _audioCapacity = 8;
        public int AudioCapacity => _audioCapacity;
        
        [SerializeField] private int _inframeCapacity = 32;
        public int InframeCapacity => _inframeCapacity;
        
        
        [SerializeField] private int _themesCapacity = 2;
        public int ThemesCapacity => _themesCapacity;
        
        [SerializeField] private int _themeKeysCapacity = 4;
        public int ThemeKeysCapacity => _themeKeysCapacity;
        
        [SerializeField] private int _cameraKeysCapacity = 32;
        public int CameraKeysCapacity => _cameraKeysCapacity;
        
        [SerializeField] private int _playerKeysCapacity = 16;
        public int PlayerKeysCapacity => _playerKeysCapacity;
        
        
        [SerializeField] private int _shapeInstancesCapacity = 192;
        public int ShapeInstancesCapacity => _shapeInstancesCapacity;
        
        [SerializeField] private int _effectInstancesCapacity = 32;
        public int EffectInstancesCapacity => _effectInstancesCapacity;
        
        [SerializeField] private int _textInstancesCapacity = 32;
        public int TextInstancesCapacity => _textInstancesCapacity;
        
        [SerializeField] private int _instanceKeysCapacity = 4;
        public int InstanceKeysCapacity => _instanceKeysCapacity;
        
        
        [SerializeField] private int _compositeShapeCapacity = 16;
        public int CompositeShapeCapacity => _compositeShapeCapacity;
        
        [SerializeField] private int _shapeKeysCapacity = 16;
        public int ShapeKeysCapacity => _shapeKeysCapacity;
        
        [SerializeField] private int _postProcessingCapacity = 4;
        public int PostProcessingCapacity => _postProcessingCapacity;
        
        [Header("Prefab Values")]
        // Bounds nested-prefab recursion depth for both PrefabMaterializer.Resync's outward
        // propagation and its cycle check - materialization has no per-level-load object pools to
        // size anymore (see PrefabMaterializer's own doc comment: it only runs at edit time).
        //
        // The number itself belongs to the SAVE FORMAT, not to this project: a file nesting deeper
        // than PrefabRules.MaxInheritanceLevel cannot be materialized correctly by any consumer, so
        // the SDK is the source of truth and this field only exists to let a device go LOWER. Don't
        // raise it above the SDK constant - the level would then be one this game accepts and every
        // other tool rejects.
        [SerializeField] private int _prefabsMaxInheritanceLevel = PrefabRules.MaxInheritanceLevel;
        public int PrefabsMaxInheritanceLevel => _prefabsMaxInheritanceLevel;
    }
}