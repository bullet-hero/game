using System;
using System.IO;
using System.Threading;
using BH.Core.Utils;
using BH.SDK.Models.Interfaces.SaveData;
using BH.SDK.Serialization;
using BH.Shared.Logging;
using Cysharp.Threading.Tasks;

namespace BH.Core.Services
{
    public class FileLoaderService
    {
        private readonly SerializationService _serializationService;
        
        public FileLoaderService(SerializationService serializationService)
        {
            _serializationService = serializationService;
        }

        public async UniTask<TValue> Load<TValue>(BasePathType pathType, string path, CancellationToken token = default) where TValue : IData
        {
            var uri = PathUtils.GetPath(pathType, path);
            
            var json = await WebRequestUtils.LoadText(uri, 5, token);
            if (json == null) return default;

            try
            {
                var level = _serializationService.DeserializeData<TValue>(json);
                BHLogger.Log($"Load {typeof(TValue).Name} at {uri}", null, nameof(FileLoaderService));
                return level;
            }
            catch (Exception e)
            {
                BHLogger.LogWarning($"Exception while loading json by uri {uri} ({e})", null, nameof(FileLoaderService));
                return default;
            }
        }
        
        public async UniTask Save<TValue>(BasePathType pathType, string path, TValue value,
            CancellationToken token = new()) where TValue : IData
        {
            var uri = PathUtils.GetPath(pathType, path);
            var text = _serializationService.SerializeData(value);
            await File.WriteAllTextAsync(uri, text, token);
            BHLogger.Log($"Save {typeof(TValue).Name} at {uri}", null, nameof(FileLoaderService));
        }
        
        // Shared for ALL functions because disk write resource is limited
        private static CancellationTokenSource debounceSharedTokenSource = new();
        
        public async UniTask DebounceSave<TValue>(BasePathType pathType, string path, TValue value,
            float delay = 0.5f, CancellationToken token = default) where TValue : IData
        {
            try
            {
                await UniTask.WaitForSeconds(delay, cancellationToken: token);
                
                debounceSharedTokenSource.Cancel();
                debounceSharedTokenSource = new CancellationTokenSource();
                
                await Save(pathType, path, value, debounceSharedTokenSource.Token);
            }
            catch (OperationCanceledException) { }
        }
    }
}