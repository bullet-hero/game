using System;
using BH.Core.Models.Groups;
using BH.Core.Services;
using BH.Core.Services.Registries;

namespace BH.Core
{
    // Deliberately NOT unmanaged, and nothing needs it to be: LevelState is a field on GameData that
    // everything takes as `ref LevelState`, and no job ever receives it. The individual *Group
    // structs are what jobs take (BuildInstancesJob's RectInstancesGroup/ShapeInstancesGroup/
    // EffectInstancesGroup/TextInstancesGroup, BuildAudioJob's AudioGroup, ...), so THOSE stay
    // unmanaged - which is why the level's managed data (Texts, Curves) lives in groups of its own
    // beside them rather than as fields on the groups it belongs to.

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