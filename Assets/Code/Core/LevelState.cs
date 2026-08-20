using System;
using BH.Core.Models.Groups;
using BH.Core.Services.Registries;

namespace BH.Core
{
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
        
        // Other
        public AudioGroup Audio;
        public PostProcessingGroup PostProcessing;
        public CompositeShapeGroup CompositeShapes;

        public bool Initialized { get; internal set; }

        public LevelState(ResourceSettings settings, GameResources resources,
            TextureRegistry textureRegistry, ShapeMeshRegistry shapeMeshRegistry)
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
            
            Audio.Dispose();
            PostProcessing.Dispose();
            CompositeShapes.Dispose();
        }
    }
}