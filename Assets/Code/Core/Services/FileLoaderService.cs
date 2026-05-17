using System;
using System.IO;
using System.Threading;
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

        public async UniTask<UserSettings> LoadSettings(string path, CancellationToken token = default)
        {
            var uri = FileUtils.GetPath(BasePathType.PersistentData, path);
            
            var text = await WebRequestUtils.LoadText(uri, 5, token);
            if (text == null) return null;

            try
            {
                var settings = _serializationService.DeserializeUserSettings(text);
                BHLogger.Log($"Load settings at {uri}", null, nameof(FileLoaderService));
                return settings;
            }
            catch (Exception e)
            {
                BHLogger.LogWarning($"Exception while loading text by uri {uri} ({e})", null, nameof(FileLoaderService));
                return null;
            }
        }
        public async UniTask<Level> LoadLevel(string path, CancellationToken token = default)
        {
            var uri = FileUtils.GetPath(BasePathType.PersistentData, path);
            
            var text = await WebRequestUtils.LoadText(uri, 5, token);
            if (text == null) return null;

            try
            {
                var level = _serializationService.DeserializeLevel(text);
                BHLogger.Log($"Load level at {uri}", null, nameof(FileLoaderService));
                return level;
            }
            catch (Exception e)
            {
                BHLogger.LogWarning($"Exception while loading text by uri {uri} ({e})", null, nameof(FileLoaderService));
                return null;
            }
        }

        public async UniTask SaveSettings(string path, UserSettings settings, CancellationToken token = default)
        {
            var uri = FileUtils.GetPath(BasePathType.PersistentData, path);
            var text = _serializationService.SerializeUserSettings(settings);
            await File.WriteAllTextAsync(uri, text, token);
            BHLogger.Log($"Saved settings at {uri}", null, nameof(FileLoaderService));
        }
        public async UniTask SaveLevel(string path, Level level, CancellationToken token = default)
        {
            var uri = FileUtils.GetPath(BasePathType.PersistentData, path);
            var text = _serializationService.SerializeLevel(level);
            await File.WriteAllTextAsync(uri, text, token);
            BHLogger.Log($"Saved level at {uri}", null, nameof(FileLoaderService));
        }
        
        // Shared for ALL functions because disk write resource is limited
        private static CancellationTokenSource _debounceSharedTokenSource = new();

        public async UniTask DebounceSaveSettings(string path, UserSettings settings,
            float delay = 0.5f, CancellationToken token = default)
        {
            try
            {
                await UniTask.WaitForSeconds(delay, cancellationToken: token);
                
                _debounceSharedTokenSource.Cancel();
                _debounceSharedTokenSource = new CancellationTokenSource();
                
                await SaveSettings(path, settings, _debounceSharedTokenSource.Token);
            }
            catch (OperationCanceledException) { }
        }
        public async UniTask DebounceSaveLevel(string path, Level level,
            float delay = 0.5f, CancellationToken token = default)
        {
            try
            {
                await UniTask.WaitForSeconds(delay, cancellationToken: token);
                
                _debounceSharedTokenSource.Cancel();
                _debounceSharedTokenSource = new CancellationTokenSource();
                
                await SaveLevel(path, level, _debounceSharedTokenSource.Token);
            }
            catch (OperationCanceledException) { }
        }
    }
}