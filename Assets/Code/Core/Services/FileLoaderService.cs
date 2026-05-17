using System;
using System.IO;
using BH.Shared.Logging;
using BHSDK.Models;
using BHSDK.Serialization;
using Core.Utils;
using Cysharp.Threading.Tasks;
using Newtonsoft.Json;

namespace Core.Services
{
    public class FileLoaderService
    {
        private readonly SerializationService _serializationService;
        
        public FileLoaderService()
        {
            var settings = new SerializationSettings(Formatting.Indented);
            var compatibilityService = new CompatibilityService();
            _serializationService = new SerializationService(settings, compatibilityService);
        }

        public async UniTask<UserSettings> LoadSettings(string path)
        {
            var uri = FileUtils.GetPath(BasePathType.StreamingAssets, path);
            
            var text = await WebRequestUtils.LoadText(uri, 5);
            if (text == null) return null;

            try
            {
                var settings = _serializationService.DeserializeUserSettings(text);
                return settings;
            }
            catch (Exception e)
            {
                BHLogger.LogWarning($"Exception while loading text by uri {uri} ({e})", null, nameof(FileLoaderService));
                return null;
            }
        }
        public async UniTask<Level> LoadLevel(string path)
        {
            var uri = FileUtils.GetPath(BasePathType.StreamingAssets, path);
            
            var text = await WebRequestUtils.LoadText(uri, 5);
            if (text == null) return null;

            try
            {
                var level = _serializationService.DeserializeLevel(text);
                return level;
            }
            catch (Exception e)
            {
                BHLogger.LogWarning($"Exception while loading text by uri {uri} ({e})", null, nameof(FileLoaderService));
                return null;
            }
        }

        public async UniTask SaveSettings(string path, UserSettings settings)
        {
            var uri = FileUtils.GetPath(BasePathType.StreamingAssets, path);
            var text = _serializationService.SerializeUserSettings(settings);
            await File.WriteAllTextAsync(uri, text);
            BHLogger.Log($"Saved settings at {uri}", null, nameof(FileLoaderService));
        }
        public async UniTask SaveLevel(string path, Level level)
        {
            var uri = FileUtils.GetPath(BasePathType.StreamingAssets, path);
            var text = _serializationService.SerializeLevel(level);
            await File.WriteAllTextAsync(uri, text);
            BHLogger.Log($"Saved level at {uri}", null, nameof(FileLoaderService));
        }
    }
}