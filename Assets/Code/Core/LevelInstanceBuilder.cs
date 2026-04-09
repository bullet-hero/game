using BH.Shared.Collections;
using BHSDK.Models;
using BHSDK.Models.Events;
using BHSDK.Models.Objects;
using Core.Models;
using Core.Models.Components;
using Jamarino.IntervalTree;
using Unity.Collections;

namespace Core
{
    public class LevelInstanceBuilder
    {
        public LevelInstance Build(Level level)
        {
            var instanceCount = level.Game.Objects.Count;
            
            var levelInstance = new LevelInstance
            {
                Framerate = level.Settings.Framerate,
                Seed = level.Settings.Seed,
                
                Frame2Id = new QuickIntervalTree<int, int>(instanceCount),
                Id2Index = new NativeHashMap<int, int>(instanceCount, Allocator.Persistent),
                Id2ParentId = new NativeHashMap<int, int>(instanceCount, Allocator.Persistent),
                
                Themes = new NativeList<ThemeMatrix>(level.Game.Themes.Count, Allocator.Persistent),
                ThemeKeys = new NativeList<ThemeInstance>(level.Game.Events.Themes.Count, Allocator.Persistent),
                
                Objects = new NativeList<ObjectInstance>(instanceCount, Allocator.Persistent),
                Pos = new FlattenedList<PosInstance>(instanceCount, Allocator.Persistent, 2),
                Rot = new FlattenedList<RotInstance>(instanceCount, Allocator.Persistent, 2),
                Sca = new FlattenedList<ScaInstance>(instanceCount, Allocator.Persistent, 2),
                
                // TODO make separate count for each type
                TextureObjects = new NativeList<TextureObjectInstance>(instanceCount, Allocator.Persistent),
                Clr = new FlattenedList<ClrInstance>(instanceCount, Allocator.Persistent, 2),
                
                CameraContext = new CameraContext(), // TODO add camera info
            };
            
            for (var i = 0; i < instanceCount; i++)
            {
                var obj = level.Game.Objects[i];
                
                levelInstance.Frame2Id.Add(obj.StartFrame, obj.EndFrame, obj.ObjectId);
                levelInstance.Id2Index[obj.ObjectId] = i;
                levelInstance.Id2ParentId[obj.ObjectId] = obj.ParentObjectId;
                
                levelInstance.Objects.Add(new ObjectInstance(obj));
                levelInstance.Pos.AddSubArray(obj.Pos, pos => new PosInstance(pos, levelInstance.Framerate));
                levelInstance.Rot.AddSubArray(obj.Rot, rot => new RotInstance(rot, levelInstance.Framerate));
                levelInstance.Sca.AddSubArray(obj.Sca, sca => new ScaInstance(sca, levelInstance.Framerate));

                if (obj is TextureObject textureObject)
                {
                    levelInstance.TextureObjects.Add(new TextureObjectInstance(textureObject));
                    levelInstance.Clr.AddSubArray(textureObject.Clr, clr => new ClrInstance(clr, levelInstance.Framerate));
                }
            }

            foreach (var theme in level.Game.Themes)
                levelInstance.Themes.Add(new ThemeMatrix(theme));
            foreach (var themeKeyframe in level.Game.Events.Themes)
                levelInstance.ThemeKeys.Add(new ThemeInstance(themeKeyframe, levelInstance.Framerate));
            
            return levelInstance;
        }

        public void Release(LevelInstance levelInstance)
        {
            levelInstance.Dispose();
        }
        
        // TODO add prefab objects
    }
}