using System;
using BH.Core.Models.Groups;
using BH.Core.Services;
using BH.Core.Services.Registries;
using BH.Core.Utils;

namespace BH.Core
{
    // Deliberately NOT unmanaged: it is a `ref LevelState` field on GameData and no job receives it. The
    // *Group structs are what jobs take and stay unmanaged, so managed data (Texts, Curves) gets groups of
    // its own.

    public struct LevelState : IDisposable
    {
        public SettingsGroup Settings;
        
        // Data
        public IdsGroup Ids;
        public ThemesGroup Themes;
        public CameraGroup Camera;
        public PlayerGroup Player;
        
        // Game
        public RectInstancesGroup Instances;
        public ShapeInstancesGroup ShapeInstances;
        public EffectInstancesGroup EffectInstances;
        public TextInstancesGroup TextInstances;

        // Managed - the level data that cannot live in the unmanaged groups above (see the note on
        // the type), each one still a group of its own so it disposes and reads like every other.
        public TextsGroup Texts;
        public CurvesGroup Curves;
        public ColorCurvesGroup ColorCurves;
        
        // Other
        public AudioGroup Audio;
        public PostProcessingGroup PostProcessing;
        public CompositeShapeGroup CompositeShapes;

        public bool Initialized { get; internal set; }

        public LevelState(ResourceSettings settings, GameResources resources,
            TextureRegistry textureRegistry, ShapeMeshRegistry shapeMeshRegistry,
            LocalizationService localization)
        {
            Settings = SettingsGroup.CreateDefault();
            Ids = new IdsGroup(settings.InstancesCapacity, settings.InframeCapacity, settings.AudioCapacity);
            Themes = new ThemesGroup(settings.ThemesCapacity, settings.ThemeKeysCapacity);
            Camera = new CameraGroup(settings.CameraKeysCapacity);
            Player = new PlayerGroup(settings.PlayerKeysCapacity);
            
            Instances = new RectInstancesGroup(settings.InstancesCapacity, settings.InstanceKeysCapacity);
            ShapeInstances = new ShapeInstancesGroup(settings.ShapeInstancesCapacity,
                settings.InstanceKeysCapacity, settings.InitialDefinedTextures,
                (resources.ShapePresets != null ? resources.ShapePresets.Count : 0)
                + settings.CompositeShapeCapacity);
            ShapeInstances.AddGameDefined(resources, textureRegistry, shapeMeshRegistry);
            EffectInstances = new EffectInstancesGroup(settings.EffectInstancesCapacity);
            TextInstances = new TextInstancesGroup(settings.TextInstancesCapacity, settings.InstanceKeysCapacity);
            Texts = new TextsGroup(settings.TextInstancesCapacity, localization);
            Curves = new CurvesGroup(settings.EffectInstancesCapacity);
            ColorCurves = new ColorCurvesGroup(settings.PostProcessingCapacity);
            
            Audio = new AudioGroup(settings.AudioCapacity, settings.InstanceKeysCapacity);
            PostProcessing = new PostProcessingGroup(settings.PostProcessingCapacity);
            CompositeShapes = new CompositeShapeGroup(settings.CompositeShapeCapacity, settings.ShapeKeysCapacity);
            Initialized = true;
        }
        // Reserved BEFORE the build (the sweep appends one at a time, so later is too late), for the groups
        // Shrink also leaves out: the level-global ones, bounded by LevelRules/ValueRules rather than by
        // object count.

        /// <summary> Reserves room for one level's objects, so the build sweep does not grow these
        /// collections by doubling. Never shrinks anything - see Utils/LevelCapacityEstimate. </summary>
        public void EnsureCapacity(in LevelCapacityEstimate estimate)
        {
            if (!Initialized) return;

            Ids.EnsureCapacity(estimate);
            Instances.EnsureCapacity(estimate);
            ShapeInstances.EnsureCapacity(estimate);
            EffectInstances.EnsureCapacity(estimate);
            TextInstances.EnsureCapacity(estimate);
        }

        // A closed level's memory goes back HERE: an emptied native collection keeps every byte it reserved.
        // Call it ONLY with the level already removed (TrimExcess renumbers). When: LevelStateShrinkPolicy.
        public void Shrink()
        {
            if (!Initialized) return;

            Ids.Shrink();
            Instances.Shrink();
            ShapeInstances.Shrink();
            EffectInstances.Shrink();
            TextInstances.Shrink();
        }

        public void Dispose()
        {
            Initialized = false;
            Ids.Dispose();
            Themes.Dispose();
            Camera.Dispose();
            Player.Dispose();
            
            Instances.Dispose();
            ShapeInstances.Dispose();
            EffectInstances.Dispose();
            TextInstances.Dispose();
            Texts.Dispose();
            Curves.Dispose();
            ColorCurves.Dispose();
            
            Audio.Dispose();
            PostProcessing.Dispose();
            CompositeShapes.Dispose();
        }
    }
}