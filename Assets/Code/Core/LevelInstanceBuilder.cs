using BHSDK.Models;
using BHSDK.Models.Objects;
using Core.Models;
using Core.Models.Data;
using Core.Models.Keyframes;
using Core.Models.Objects;
using Core.Models.Values;
using Unity.Collections;
using Unity.Mathematics;
using vertoker.UnityIntervalTree.Native;

namespace Core
{
    public class LevelInstanceBuilder
    {
        public LevelInstance Build(Level srcLevel)
        {
            var instanceCount = srcLevel.Game.Objects.Count;
            var framerate = srcLevel.Settings.Framerate;
            var seed = srcLevel.Settings.Seed;
            
            var dstLevel = new LevelInstance
            {
                Framerate = framerate,
                Seed = seed,
                
                Frame2Id = new NativeQuickIntervalTree<int, int>(instanceCount, Allocator.Persistent),
                Id2ParentId = new NativeHashMap<int, int>(instanceCount, Allocator.Persistent),
                
                Objects = new NativeHashMap<int, ObjectInstance>(instanceCount, Allocator.Persistent),
                TextureObjects = new NativeHashMap<int, TextureObjectInstance>(instanceCount, Allocator.Persistent),
            };

            BuildThemes(srcLevel, ref dstLevel.ThemeData, framerate);
            BuildCamera(srcLevel, ref dstLevel.CameraData, framerate);

            for (var i = 0; i < instanceCount; i++)
            {
                var obj = srcLevel.Game.Objects[i];
                
                dstLevel.Frame2Id.Add(obj.StartFrame, obj.EndFrame, obj.ObjectId);
                dstLevel.Id2ParentId[obj.ObjectId] = obj.ParentObjectId;

                var objectInstance = new ObjectInstance(obj, framerate);
                dstLevel.Objects.Add(obj.ObjectId, objectInstance);
                
                if (obj is TextureObject textureObject)
                {
                    var textureObjectInstance = new TextureObjectInstance(textureObject, framerate);
                    dstLevel.TextureObjects.Add(obj.ObjectId, textureObjectInstance);
                }
            }
            
            dstLevel.Frame2Id.Build(); // must call everytime when change ids tree
            
            return dstLevel;
        }

        private static void BuildThemes(Level srcLevel, ref ThemeData themeData, int framerate)
        {
            var themesCapacity = math.max(srcLevel.Game.Themes.Count, 2);
            var themeKeysCapacity = math.max(srcLevel.Game.Events.Themes.Count, 4);
            
            themeData.Matrices = new NativeList<ThemeMatrix>(themesCapacity, Allocator.Persistent);
            themeData.Keyframes = new NativeList<ThemeInstance>(themeKeysCapacity, Allocator.Persistent);
            
            foreach (var theme in srcLevel.Game.Themes)
                themeData.Matrices.Add(new ThemeMatrix(theme));
            foreach (var themeKeyframe in srcLevel.Game.Events.Themes)
                themeData.Keyframes.Add(new ThemeInstance(themeKeyframe, framerate));
        }

        private static void BuildCamera(Level srcLevel, ref CameraData cameraData, int framerate)
        {
            const int cameraKeyframeCapacity = 16;
            var posCapacity = math.max(srcLevel.Game.CameraEvents.Pos.Count, cameraKeyframeCapacity);
            var rotCapacity = math.max(srcLevel.Game.CameraEvents.Rot.Count, cameraKeyframeCapacity);
            var shakeCapacity = math.max(srcLevel.Game.CameraEvents.Shake.Count, cameraKeyframeCapacity);
            var zoomCapacity = math.max(srcLevel.Game.CameraEvents.Zoom.Count, cameraKeyframeCapacity);

            cameraData.ScreenLimit = new ScreenLimitInstance(srcLevel.Settings.ScreenLimit);
            cameraData.Pos = new NativeList<PosInstance>(posCapacity, Allocator.Persistent);
            cameraData.Rot = new NativeList<RotInstance>(rotCapacity, Allocator.Persistent);
            cameraData.Shake = new NativeList<ShakeInstance>(shakeCapacity, Allocator.Persistent);
            cameraData.Zoom = new NativeList<ZoomInstance>(zoomCapacity, Allocator.Persistent);
            
            foreach (var pos in srcLevel.Game.CameraEvents.Pos)
                cameraData.Pos.Add(new PosInstance(pos, framerate));
            foreach (var rot in srcLevel.Game.CameraEvents.Rot)
                cameraData.Rot.Add(new RotInstance(rot, framerate));
            foreach (var shake in srcLevel.Game.CameraEvents.Shake)
                cameraData.Shake.Add(new ShakeInstance(shake, framerate));
            foreach (var zoom in srcLevel.Game.CameraEvents.Zoom)
                cameraData.Zoom.Add(new ZoomInstance(zoom, framerate));
        }
        
        // TODO add prefab objects
    }
}