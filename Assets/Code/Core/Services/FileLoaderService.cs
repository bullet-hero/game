using System;
using System.IO;
using System.Threading;
using BH.Shared.Logging;
using BHSDK.Models;
using BHSDK.Models.Interfaces.SaveData;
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

        public async UniTask<TValue> Load<TValue>(BasePathType pathType, string path, CancellationToken token = default) where TValue : IData
        {
            var uri = PathUtils.GetPath(pathType, path);
            
            var json = await WebRequestUtils.LoadText(uri, 5, token);
            if (json == null) return default;

            try
            {
                var level = _serializationService.DeserializeData<TValue>(json);
                BHLogger.Log($"Load level at {uri}", null, nameof(FileLoaderService));
                return level;
            }
            catch (Exception e)
            {
                BHLogger.LogWarning($"Exception while loading json by uri {uri} ({e})", null, nameof(FileLoaderService));
                return default;
            }
        }
        
        public async UniTask Save<TValue>(BasePathType pathType, string path, TValue value,
            CancellationToken token = default) where TValue : IData
        {
            var uri = PathUtils.GetPath(pathType, path);
            var text = _serializationService.SerializeData(value);
            await File.WriteAllTextAsync(uri, text, token);
            BHLogger.Log($"Saved {typeof(TValue).Name} at {uri}", null, nameof(FileLoaderService));
        }
        
        // Shared for ALL functions because disk write resource is limited
        private static CancellationTokenSource _debounceSharedTokenSource = new();
        
        public async UniTask DebounceSave<TValue>(BasePathType pathType, string path, TValue value,
            float delay = 0.5f, CancellationToken token = default) where TValue : IData
        {
            try
            {
                await UniTask.WaitForSeconds(delay, cancellationToken: token);
                
                _debounceSharedTokenSource.Cancel();
                _debounceSharedTokenSource = new CancellationTokenSource();
                
                await Save(pathType, path, value, _debounceSharedTokenSource.Token);
            }
            catch (OperationCanceledException) { }
        }
    }
}