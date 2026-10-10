using BH.SDK.Rules;
using UnityEngine;

namespace BH.Core
{
    [CreateAssetMenu(menuName = "Game/Core/" + nameof(ResourceSettings),
        fileName = nameof(ResourceSettings))]
    public class ResourceSettings : ScriptableObject
    {
        [Header("Resource Limits")] [SerializeField]
        private int _initialDefinedTextures = 16;

        public int InitialDefinedTextures => _initialDefinedTextures;

        [SerializeField] private int _initialDefinedFonts = 4;
        public int InitialDefinedFonts => _initialDefinedFonts;

        [SerializeField] private int _initialDefinedAudios = 8;
        public int InitialDefinedAudios => _initialDefinedAudios;

        [Header("Values")] [SerializeField] private int _defaultUserResourcesCapacity = 32;
        public int DefaultUserResourcesCapacity => _defaultUserResourcesCapacity;

        [SerializeField] private int _resourcePoolCapacity = 16;
        public int ResourcePoolCapacity => _resourcePoolCapacity;

        // Concurrency and fetch timeout live in UserSettings.General (the player's, not the project's); every
        // number left here is a collection reserve, where a wrong value is a reallocation.
        // EDITOR_SETTINGS_HISTORY.md

        [Header("LevelBuilder Values")] [SerializeField]
        private int _instancesCapacity = 1000;

        public int InstancesCapacity => _instancesCapacity;

        [SerializeField] private int _audioCapacity = 8;
        public int AudioCapacity => _audioCapacity;

        // A selection outline expands into a marching-ants dash per segment (MarchingLinesPool): hundreds in
        // a real session. Also the per-frame reserve PlayerService.EnsureLevelCapacity adds on top of the
        // level's peak.

        /// <summary> Expected live "inframe" objects - the ones the editor and avatar create, never
        /// part of a level file. An initial capacity and a reserve, not a cap. </summary>
        [SerializeField] private int _inframeCapacity = 512;

        public int InframeCapacity => _inframeCapacity;

        // Effects and texts are NOT sized off InframeCapacity: each slot is a live GameObject instantiated up
        // front (EffectsProvider.CreateEffects, TextsProvider.EnsureCapacity); hundreds exhaust the graphics
        // ring buffer.

        /// <summary> Inframe effects reserved on top of a level's own peak. One VisualEffect
        /// GameObject each. </summary>
        [SerializeField] private int _inframeEffectsCapacity = 32;

        public int InframeEffectsCapacity => _inframeEffectsCapacity;

        /// <summary> Inframe texts reserved on top of a level's own peak. One text GameObject
        /// each. </summary>
        [SerializeField] private int _inframeTextsCapacity = 32;

        public int InframeTextsCapacity => _inframeTextsCapacity;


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
        // Bounds PrefabMaterializer.Resync's outward propagation (not the cycle check: a cycle is a property
        // of the FILE). The number belongs to the format (PrefabRules.MaxInheritanceLevel): a device may go
        // LOWER, never higher.
        [SerializeField]
        private int _prefabsMaxInheritanceLevel = PrefabRules.MaxInheritanceLevel;

        public int PrefabsMaxInheritanceLevel => _prefabsMaxInheritanceLevel;
    }
}