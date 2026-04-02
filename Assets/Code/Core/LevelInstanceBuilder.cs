using BHSDK.Models;
using Core.Extensions;
using Core.Models;
using Core.Models.Components;
using Core.Models.Values;
using Jamarino.IntervalTree;
using Unity.Collections;

namespace Core
{
    public class LevelInstanceBuilder
    {
        private readonly InstanceIdManager _instanceIdManager;

        public LevelInstanceBuilder(InstanceIdManager instanceIdManager)
        {
            _instanceIdManager = instanceIdManager;
        }

        public LevelInstance Build(Level level)
        {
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
                var instanceId = _instanceIdManager.AllocateInstanceId();
                
                levelInstance.Frame2InstanceId.Add(obj.StartFrame, obj.EndFrame, instanceId);
                levelInstance.Pos.MoveNext(obj.Pos, pos => new PosInstance(pos, levelInstance.Framerate), i);
                levelInstance.Rot.MoveNext(obj.Rot, rot => new RotInstance(rot, levelInstance.Framerate), i);
                levelInstance.Sca.MoveNext(obj.Sca, sca => new ScaInstance(sca, levelInstance.Framerate), i);
            }
            
            return levelInstance;
        }
        
        // TODO add parent objects
        // TODO add prefab objects
    }
}