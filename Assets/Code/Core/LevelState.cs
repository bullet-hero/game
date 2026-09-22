using System;
using BH.Core.Models.Groups;
using BH.Core.Services;
using BH.Core.Services.Registries;
using BH.Core.Utils;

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
        // THE ONE PLACE A CLOSED LEVEL'S MEMORY GOES BACK, and it is a lifetime boundary rather than
        // a cleanup: RemoveLevel empties the collections, and a native collection that empties keeps
        // every byte it reserved, so without this the session's floor is the heaviest level it ever
        // opened. It is the same call LevelPlayer.ResetCapacity already makes for the per-frame
        // buffers, one layer down - see Utils/LevelStateShrinkPolicy for when it is worth making, and
        // Bots/CLAUDE.md for the "allocate once, never give back" rule this does NOT contradict: that
        // one is about GamePlayer's per-tick buffers, which have no boundary to do this at.
        //
        // CALL IT ONLY WITH THE LEVEL ALREADY REMOVED. Every TrimExcess below compacts and renumbers,
        // which invalidates live enumerators and is meaningless while anything is still being read.
        //
        // The groups NOT listed are the level-global ones - Camera, Player, Themes, PostProcessing,
        // Audio, CompositeShapes, Settings - whose collections are keyed by track or by resource and
        // bounded by LevelRules/ValueRules rather than by object count. They do not grow with a level
        // and trimming them would cost the next one a rehash for kilobytes.
        // CALLED BEFORE THE BUILD, not after it, and that ordering is the whole point: the sweep
        // appends one object at a time, so anything reserved afterwards is reserved too late. The
        // groups left out are the ones Shrink leaves out too - level-global, keyed by track or by
        // resource, and no bigger for a heavy level than for a light one.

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