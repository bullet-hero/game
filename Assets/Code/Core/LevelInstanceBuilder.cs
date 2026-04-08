using System;
using BH.Shared.Collections;
using BHSDK.Models;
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
                InstanceCount = instanceCount,
                Framerate = level.Settings.Framerate,
                Seed = level.Settings.Seed,
                
                Frame2Id = new QuickIntervalTree<int, int>(instanceCount),
                Id2ParentId = new NativeHashMap<int, int>(instanceCount, Allocator.Persistent),
                
                Pos = new FlattenedList<PosInstance>(instanceCount, Allocator.Persistent, 2),
                Rot = new FlattenedList<RotInstance>(instanceCount, Allocator.Persistent, 2),
                Sca = new FlattenedList<ScaInstance>(instanceCount, Allocator.Persistent, 2),
            };
            
            for (var i = 0; i < instanceCount; i++)
            {
                var obj = level.Game.Objects[i];
                
                levelInstance.Frame2Id.Add(obj.StartFrame, obj.EndFrame, obj.ObjectId);
                levelInstance.Id2ParentId[obj.ObjectId] = obj.ParentObjectId;
                
                levelInstance.Pos.AddSubArray(obj.Pos, pos => new PosInstance(pos, levelInstance.Framerate));
                levelInstance.Rot.AddSubArray(obj.Rot, rot => new RotInstance(rot, levelInstance.Framerate));
                levelInstance.Sca.AddSubArray(obj.Sca, sca => new ScaInstance(sca, levelInstance.Framerate));
            }
            
            return levelInstance;
        }

        public void Release(LevelInstance levelInstance)
        {
            levelInstance.Dispose();
        }
        
        // TODO add prefab objects
    }
}