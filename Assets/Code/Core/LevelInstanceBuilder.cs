using BHSDK.Models;
using Core.Extensions;
using Core.Instances;
using Core.Models;
using Core.Models.Components;
using Core.Models.Values;
using Jamarino.IntervalTree;
using Unity.Collections;
using Unity.Mathematics;

namespace Core
{
    public class LevelInstanceBuilder
    {
        private readonly InstanceManager _instanceManager;

        public LevelInstanceBuilder(InstanceManager instanceManager)
        {
            _instanceManager = instanceManager;
        }

        public LevelInstance Build(Level level)
        {
            // TODO fill it

            var instanceCount = level.Game.Objects.Count;
            var levelInstance = new LevelInstance
            {
                Framerate = level.Settings.Framerate,
                Seed = level.Settings.Seed,
                Frame2InstanceId = new QuickIntervalTree<int, int>(instanceCount),
                Pos = new FlattenedArray<PosInstance>(instanceCount, Allocator.Persistent),
                Rot = new FlattenedArray<RotInstance>(instanceCount, Allocator.Persistent),
                Sca = new FlattenedArray<ScaInstance>(instanceCount, Allocator.Persistent),
            };

            for (var i = 0; i < instanceCount; i++)
            {
                var obj = level.Game.Objects[i];
                var instanceId = _instanceManager.AllocateInstanceId();
                
                levelInstance.Frame2InstanceId.Add(obj.StartFrame, obj.EndFrame, instanceId);
                levelInstance.Pos.MoveNext(obj.Pos, pos => new PosInstance(pos), i);
                levelInstance.Rot.MoveNext(obj.Rot, rot => new RotInstance(rot), i);
                levelInstance.Sca.MoveNext(obj.Sca, sca => new ScaInstance(sca), i);
            }
            
            return levelInstance;
        }
        
        // TODO add parent objects
        // TODO add prefab objects
    }
}