using System;
using BH.Player.Controllers;
using BH.Player.Jobs;
using BH.Player.Math;
using BH.Shared.Utils;
using Core;
using Core.Math;
using Core.Models;
using Unity.Jobs;
using Unity.Mathematics;

namespace BH.Player
{
    public class LevelPlayer : IDisposable
    {
        private readonly LevelInstance _level;
        private readonly LevelPlayerData _data;
        private readonly LevelPlayerSettings _settings;
        private readonly LevelPlayerInstanceData _instanceData;
        
        private readonly BatchMaterialRegistry _batchMaterialRegistry;
        private readonly TextureController _textureController;

        private int _currentFrame = -1;
        
        public LevelPlayer(LevelInstance level, LevelPlayerSettings settings)
        {
            _level = level;
            _settings = settings;
            _data = new LevelPlayerData(settings, _level.Seed);
            _instanceData = new LevelPlayerInstanceData(settings);

            _batchMaterialRegistry = new BatchMaterialRegistry(settings.TextureMaterial);
            InitTextures(settings);
            
            _textureController = new TextureController(settings);
        }
        public void Dispose()
        {
            _textureController.Dispose();
            
            _data.Dispose();
        }

        public void InitTextures(LevelPlayerSettings settings)
        {
            foreach (var texturePreset in settings.TexturePresets)
            {
                var batchMaterialID = _batchMaterialRegistry.Register(texturePreset);
                _data.TextureIndex2MaterialId.Add((int)batchMaterialID.value);
            }
        }

        public void Simulate(float time, bool play)
        {
            var frame = FrameUtils.ToFrame(time, _level.Framerate);
            if (frame == _currentFrame) return;
            _currentFrame = frame;
            
            // Step 1 - calculate frame state

            // TODO make FrameJob
            CalculateIndexes(frame);
            CalculateTheme(frame, time);
            CalculateCamera(frame, time);
            
            if (_instanceData.HasIds)
            {
                var job = new FrameInstancesJob(_data, _instanceData, _level, _settings, frame, time);
                job.Schedule(_instanceData.FrameCount, 32).Complete();
            }
            
            // Step 2 - render frame state
            
            _textureController.Simulate(_instanceData);
            
            // What needs to simulate (in order)
            // 1. TextureObject
            // 2. EffectObject
            // 3. TextObject
            // 4. Audio
        }

        // TODO optimize it in the future, really not optimal
        private void CalculateIndexes(int frame)
        {
            _level.Frame2Id.Query(frame, ref _instanceData.FrameIds);
            
            _instanceData.FrameMapIndexes.Clear();
            for (var i = 0; i < _instanceData.FrameCount; i++)
                _instanceData.FrameMapIndexes.Add(_instanceData.FrameIds[i], i);
            
            for (var i = 0; i < _instanceData.FrameCount; i++)
            {
                var pid = _level.Id2ParentId[_instanceData.FrameIds[i]];
                _instanceData.FrameParentIndexes[i] = pid == 0 ? -1 : _instanceData.FrameMapIndexes[pid];
            }
        }

        private void CalculateTheme(int frame, float time)
        {
            _data.ThemeMatrix = FrameMath.GetTheme(frame, time, ref _level.ThemeKeys, ref _level.Themes);
        }

        private void CalculateCamera(int frame, float time)
        {
            var pos = FrameMath.GetPos(frame, time, ref _level.CameraPos, ref _data.Noise);
            var rot = FrameMath.GetRot(frame, time, ref _level.CameraRot, ref _data.Noise);
            var shake = FrameMath.GetShake(frame, time, ref _level.CameraShake, ref _data.Noise);
            
            var aspect = _level.ScreenLimit.GetGameAspect();
            var zoom = FrameMath.GetZoom(frame, time, ref _level.CameraZoom, ref _data.Noise);
            var screenSize = math.float2(_settings.CameraHeight * aspect, _settings.CameraHeight) * zoom;
            
            _data.CameraContext = new CameraContext(pos + shake, screenSize, rot);
        }
    }
}