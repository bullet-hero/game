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

        // How many resources load AT ONCE and how long a fetch waits used to be here too, and both
        // were dead: UserSettings.General carried the player's own copy of each, the settings screen
        // wrote them, and RegistryManager/ResourceManager read these instead. They belong to the
        // player - a fast machine wants more in flight, a phone on a bad connection wants a longer
        // timeout - so the player's copy is the one that survived. Every number LEFT in this asset
        // is a collection reserve, which is the opposite kind of thing: nobody outside this repo can
        // reason about it, and a wrong value is a reallocation rather than a preference.
        // See docs/issues/EDITOR_SETTINGS_HISTORY.md.

        [Header("LevelBuilder Values")] [SerializeField]
        private int _instancesCapacity = 1000;

        public int InstancesCapacity => _instancesCapacity;

        [SerializeField] private int _audioCapacity = 8;
        public int AudioCapacity => _audioCapacity;

        // Not "a few gizmo handles": one selection outline expands into a marching-ants dash per
        // segment (see Services.GameEditor's MarchingLinesPool), so a real editing session sits in
        // the hundreds. It is also the per-frame reserve PlayerService.EnsureLevelCapacity adds on
        // top of the level's own measured peak - too small a number there and the frame buffers
        // reallocate on the first frame the editor draws its own overlays, every single load.

        /// <summary> Expected live "inframe" objects - the ones the editor and avatar create, never
        /// part of a level file. An initial capacity and a reserve, not a cap. </summary>
        [SerializeField] private int _inframeCapacity = 512;

        public int InframeCapacity => _inframeCapacity;

        // Effects and texts are NOT sized off InframeCapacity, and the difference is not a tuning
        // preference: an instance or a shape is a slot in a native buffer, while every effect and
        // text slot is a live GameObject the provider instantiates up front (see GamePlayer's
        // EffectsProvider.CreateEffects / TextsProvider.EnsureCapacity). Reserving the object-count
        // number here asks for hundreds of VisualEffect instances at level load, which exhausts the
        // graphics ring buffer before the level even starts.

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
        // Bounds nested-prefab recursion depth for PrefabMaterializer.Resync's outward propagation -
        // materialization has no per-level-load object pools to size anymore (see PrefabMaterializer's
        // own doc comment: it only runs at edit time).
        //
        // NOT the cycle check, which is bounded by the SDK constant directly: a cycle is a property
        // of the FILE, so a device configured lower would stop seeing cycles every other consumer of
        // the same level still has.
        //
        // The number itself belongs to the SAVE FORMAT, not to this project: a file nesting deeper
        // than PrefabRules.MaxInheritanceLevel cannot be materialized correctly by any consumer, so
        // the SDK is the source of truth and this field only exists to let a device go LOWER. Don't
        // raise it above the SDK constant - the level would then be one this game accepts and every
        // other tool rejects.
        [SerializeField]
        private int _prefabsMaxInheritanceLevel = PrefabRules.MaxInheritanceLevel;

        public int PrefabsMaxInheritanceLevel => _prefabsMaxInheritanceLevel;
    }
}