using BH.Shared.Collections;
using BHSDK.Models;
using BHSDK.Models.Events;
using BHSDK.Models.Objects;
using Core.Models;
using Core.Models.Interfaces;
using Core.Models.Keyframes;
using Core.Models.Objects;
using Core.Models.Values;
using Jamarino.IntervalTree;
using Jamarino.IntervalTree.Native;
using Unity.Collections;
using Unity.Mathematics;

namespace Core
{
    public class LevelInstanceBuilder
    {
        public const int InstanceKeyframeCapacity = 2;
        
        public LevelInstance Build(Level srcLevel)
        {
            var instanceCount = srcLevel.Game.Objects.Count;
            
            var dstLevel = new LevelInstance
            {
                Framerate = srcLevel.Settings.Framerate,
                Seed = srcLevel.Settings.Seed,
                
                Frame2Id = new NativeQuickIntervalTree<int, int>(instanceCount, Allocator.Persistent),
                Id2Index = new NativeHashMap<int, int>(instanceCount, Allocator.Persistent),
                Id2ParentId = new NativeHashMap<int, int>(instanceCount, Allocator.Persistent),
                
                Objects = new NativeList<ObjectInstance>(instanceCount, Allocator.Persistent),
                Pos = new FlattenedList<PosInstance>(instanceCount, Allocator.Persistent, InstanceKeyframeCapacity),
                Rot = new FlattenedList<RotInstance>(instanceCount, Allocator.Persistent, InstanceKeyframeCapacity),
                Sca = new FlattenedList<ScaInstance>(instanceCount, Allocator.Persistent, InstanceKeyframeCapacity),
                
                // TODO make separate count for each type
                TextureObjects = new NativeList<TextureObjectInstance>(instanceCount, Allocator.Persistent),
                Clr = new FlattenedList<ClrInstance>(instanceCount, Allocator.Persistent, InstanceKeyframeCapacity),
            };

            BuildThemes(srcLevel, dstLevel);
            BuildCamera(srcLevel, dstLevel);

            for (var i = 0; i < instanceCount; i++)
            {
                var obj = srcLevel.Game.Objects[i];
                
                dstLevel.Frame2Id.Add(obj.StartFrame, obj.EndFrame, obj.ObjectId);
                dstLevel.Id2Index[obj.ObjectId] = i;
                dstLevel.Id2ParentId[obj.ObjectId] = obj.ParentObjectId;
                
                dstLevel.Objects.Add(new ObjectInstance(obj));
                dstLevel.Pos.AddSubArray(obj.Pos, pos => new PosInstance(pos, dstLevel.Framerate));
                dstLevel.Rot.AddSubArray(obj.Rot, rot => new RotInstance(rot, dstLevel.Framerate));
                dstLevel.Sca.AddSubArray(obj.Sca, sca => new ScaInstance(sca, dstLevel.Framerate));

                if (obj is TextureObject textureObject)
                {
                    dstLevel.TextureObjects.Add(new TextureObjectInstance(textureObject));
                    dstLevel.Clr.AddSubArray(textureObject.Clr, clr => new ClrInstance(clr, dstLevel.Framerate));
                }
            }
            
            dstLevel.Frame2Id.Build(); // must call everytime when added to tree
            
            return dstLevel;
        }

        private static void BuildThemes(Level srcLevel, LevelInstance dstLevel)
        {
            var themesCapacity = math.max(srcLevel.Game.Themes.Count, 2);
            var themeKeysCapacity = math.max(srcLevel.Game.Events.Themes.Count, 4);
            
            dstLevel.Themes = new NativeList<ThemeMatrix>(themesCapacity, Allocator.Persistent);
            dstLevel.ThemeKeys = new NativeList<ThemeInstance>(themeKeysCapacity, Allocator.Persistent);
            
            foreach (var theme in srcLevel.Game.Themes)
                dstLevel.Themes.Add(new ThemeMatrix(theme));
            foreach (var themeKeyframe in srcLevel.Game.Events.Themes)
                dstLevel.ThemeKeys.Add(new ThemeInstance(themeKeyframe, dstLevel.Framerate));
        }

        private static void BuildCamera(Level srcLevel, LevelInstance dstLevel)
        {
            const int cameraKeyframeCapacity = 16;
            var posCapacity = math.max(srcLevel.Game.CameraEvents.Pos.Count, cameraKeyframeCapacity);
            var rotCapacity = math.max(srcLevel.Game.CameraEvents.Rot.Count, cameraKeyframeCapacity);
            var shakeCapacity = math.max(srcLevel.Game.CameraEvents.Shake.Count, cameraKeyframeCapacity);
            var zoomCapacity = math.max(srcLevel.Game.CameraEvents.Zoom.Count, cameraKeyframeCapacity);

            dstLevel.ScreenLimit = new ScreenLimitInstance(srcLevel.Settings.ScreenLimit);
            dstLevel.CameraPos = new NativeList<PosInstance>(posCapacity, Allocator.Persistent);
            dstLevel.CameraRot = new NativeList<RotInstance>(rotCapacity, Allocator.Persistent);
            dstLevel.CameraShake = new NativeList<ShakeInstance>(shakeCapacity, Allocator.Persistent);
            dstLevel.CameraZoom = new NativeList<ZoomInstance>(zoomCapacity, Allocator.Persistent);
            
            foreach (var pos in srcLevel.Game.CameraEvents.Pos)
                dstLevel.CameraPos.Add(new PosInstance(pos, dstLevel.Framerate));
            foreach (var rot in srcLevel.Game.CameraEvents.Rot)
                dstLevel.CameraRot.Add(new RotInstance(rot, dstLevel.Framerate));
            foreach (var shake in srcLevel.Game.CameraEvents.Shake)
                dstLevel.CameraShake.Add(new ShakeInstance(shake, dstLevel.Framerate));
            foreach (var zoom in srcLevel.Game.CameraEvents.Zoom)
                dstLevel.CameraZoom.Add(new ZoomInstance(zoom, dstLevel.Framerate));
        }
        
        // TODO add prefab objects
    }
}