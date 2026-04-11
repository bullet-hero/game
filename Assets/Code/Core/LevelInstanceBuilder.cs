using System;
using System.Collections.Generic;
using System.Linq;
using BH.Shared.Collections;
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
            var framerate = srcLevel.Settings.Framerate;
            var seed = srcLevel.Settings.Seed;
            
            var dstLevel = new LevelInstance
            {
                Framerate = framerate,
                Seed = seed,
            };
            
            BuildIds(srcLevel, ref dstLevel.IdsData);
            BuildThemes(srcLevel, ref dstLevel.ThemeData, framerate);
            BuildCamera(srcLevel, ref dstLevel.CameraData, framerate);

            BuildObjects(srcLevel, ref dstLevel.ObjectsData, framerate);
            BuildTextureObjects(srcLevel, ref dstLevel.TextureObjectsData, framerate);

            
            return dstLevel;
        }

        private static void BuildIds(Level srcLevel, ref IdsData idsData)
        {
            var instanceCount = srcLevel.Game.Objects.Count;
            idsData.Frame2Id = new NativeQuickIntervalTree<int, int>(instanceCount, Allocator.Persistent);
            idsData.Id2ParentId = new NativeHashMap<int, int>(instanceCount, Allocator.Persistent);
            
            for (var i = 0; i < instanceCount; i++)
            {
                var obj = srcLevel.Game.Objects[i];
                
                idsData.Frame2Id.Add(obj.StartFrame, obj.EndFrame, obj.ObjectId);
                idsData.Id2ParentId[obj.ObjectId] = obj.ParentObjectId;
            }
            
            idsData.Frame2Id.Build(); // must call everytime when change ids tree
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

        private static void BuildObjects(Level srcLevel, ref ObjectsData objectsData, int framerate)
        {
            const int keyframesCapacity = 2;
            var instanceCount = srcLevel.Game.Objects.Count;
            
            objectsData.Objects = new NativeHashMap<int, ObjectInstance>(instanceCount, Allocator.Persistent);
            objectsData.PosInstance = new NativeListedHashMap<int, PosInstance>(instanceCount, keyframesCapacity, Allocator.Persistent);
            objectsData.RotInstance = new NativeListedHashMap<int, RotInstance>(instanceCount, keyframesCapacity, Allocator.Persistent);
            objectsData.ScaInstance = new NativeListedHashMap<int, ScaInstance>(instanceCount, keyframesCapacity, Allocator.Persistent);
            
            for (var i = 0; i < instanceCount; i++)
            {
                var obj = srcLevel.Game.Objects[i];
                
                var objectInstance = new ObjectInstance(obj);
                objectsData.Objects.Add(obj.ObjectId, objectInstance);

                var pos = obj.Pos.Select(pos => new PosInstance(pos, framerate));
                var rot = obj.Rot.Select(rot => new RotInstance(rot, framerate));
                var sca = obj.Sca.Select(sca => new ScaInstance(sca, framerate));
                
                objectsData.PosInstance.AddRange(obj.ObjectId, pos, obj.Pos.Count);
                objectsData.RotInstance.AddRange(obj.ObjectId, rot, obj.Rot.Count);
                objectsData.ScaInstance.AddRange(obj.ObjectId, sca, obj.Sca.Count);
            }
        }

        private static void BuildTextureObjects(Level srcLevel, ref TextureObjectsData textureObjectsData, int framerate)
        {
            const int keyframesCapacity = 2;
            var instanceCount = srcLevel.Game.Objects.Count;
            
            textureObjectsData.TextureObjects = new NativeHashMap<int, TextureObjectInstance>(instanceCount, Allocator.Persistent);
            textureObjectsData.ClrInstance = new NativeListedHashMap<int, ClrInstance>(instanceCount, keyframesCapacity, Allocator.Persistent);
            
            for (var i = 0; i < instanceCount; i++)
            {
                var obj = srcLevel.Game.Objects[i];
                if (obj is not TextureObject textureObject) continue;
                
                var textureObjectInstance = new TextureObjectInstance(textureObject);
                textureObjectsData.TextureObjects.Add(obj.ObjectId, textureObjectInstance);

                var clr = textureObject.Clr.Select(clr => new ClrInstance(clr, framerate));
                
                textureObjectsData.ClrInstance.AddRange(obj.ObjectId, clr, textureObject.Clr.Count);
            }
        }
        
        // TODO add prefab objects
    }
}