using System;
using System.IO;
using System.Reflection;
using System.Threading;
using BH.Core.Utils;
using BH.SDK.Serialization;
using BH.SDK.Serialization.Serializers;
using BH.SDK.Versions;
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

        public async UniTask<TValue> Load<TValue>(BasePathType pathType, string path, CancellationToken token = default)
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
                BHLogger.LogError($"Exception while loading json by uri {uri} ({e})", null, nameof(FileLoaderService));
                return default;
            }
        }
        
        public async UniTask Save<TValue>(BasePathType pathType, string path, TValue value,
            CancellationToken token = new())
        {
            var uri = PathUtils.GetPath(pathType, path);
            var text = _serializationService.SerializeData(value);
            await File.WriteAllTextAsync(uri, text, token);
            BHLogger.Log($"Save {typeof(TValue).Name} at {uri}", null, nameof(FileLoaderService));
        }
        
        // Envelope (versioned, format-agnostic) read/write - used for anything that needs Bson
        // support and/or migration, unlike Load/Save above which are JSON-only plain text. TValue
        // must carry a [DataVersion] attribute (every aggregate root - Level, LevelMeta, ThemeData,
        // EffectData, ... - already does); this is the first real caller of
        // IDataSerializer.SerializeEnvelope/DeserializeEnvelope in the app, wiring up serializer
        // machinery that previously only existed in the SDK unused by Core.
        public async UniTask<(TValue Value, SerializationType Format)> LoadEnvelope<TValue>(
            DirectoryInfo directory, string baseFileName, CancellationToken token = default)
        {
            var resolved = PathUtils.FindDataFile(directory, baseFileName);
            if (resolved == null) return (default, SerializationType.Json);

            var (file, format) = resolved.Value;
            try
            {
                var bytes = await File.ReadAllBytesAsync(file.FullName, token);
                var serializer = _serializationService.GetDataSerializer(format);
                var envelope = serializer.DeserializeEnvelope(bytes, typeof(TValue));
                BHLogger.Log($"Load {typeof(TValue).Name} at {file.FullName}", null, nameof(FileLoaderService));
                return (envelope.GetPayload<TValue>(), format);
            }
            // A cancelled load is the caller walking away, not a broken file. Folding it into the
            // catch below logged an error per remaining level every time the browser closed
            // mid-scan, and left the scan itself running against a token nobody was waiting on.
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception e)
            {
                BHLogger.LogError($"Exception while loading envelope at {file.FullName} ({e})", null, nameof(FileLoaderService));
                return (default, format);
            }
        }

        public async UniTask SaveEnvelope<TValue>(DirectoryInfo directory, string baseFileName, TValue value,
            SerializationType format, CancellationToken token = default)
        {
            var attribute = typeof(TValue).GetCustomAttribute<DataVersionAttribute>();
            if (attribute == null)
                throw new InvalidOperationException($"{typeof(TValue).Name} has no [DataVersion] attribute, can't be saved as an envelope.");

            var serializer = _serializationService.GetDataSerializer(format);
            var bytes = serializer.SerializeEnvelope(attribute.Domain, new EnvelopeData(attribute.Version, value));

            var extension = format.ToFileExtension();
            var fileName = Path.Combine(directory.FullName, baseFileName + extension);
            await File.WriteAllBytesAsync(fileName, bytes, token);
            DeleteOtherFormats(directory, baseFileName, extension);
            BHLogger.Log($"Save {typeof(TValue).Name} at {fileName}", null, nameof(FileLoaderService));
        }

        // One (directory, baseFileName) pair means exactly ONE file on disk, and this is what enforces
        // it. Writing level.bson next to an existing level.json used to leave both there, and
        // PathUtils.FindDataFile prefers .json unconditionally - so a format change wrote a file
        // nothing would ever read again and kept loading the stale one. Runs after the write, never
        // before: a failed write must not take the only copy with it. Json/JsonPretty share ".json",
        // so switching between those two overwrites rather than deletes.
        private static void DeleteOtherFormats(DirectoryInfo directory, string baseFileName, string writtenExtension)
        {
            foreach (SerializationType other in Enum.GetValues(typeof(SerializationType)))
            {
                var extension = other.ToFileExtension();
                if (extension == writtenExtension) continue;

                var stale = new FileInfo(Path.Combine(directory.FullName, baseFileName + extension));
                if (!stale.Exists) continue;

                try
                {
                    stale.Delete();
                    BHLogger.Log($"Removed stale {stale.Name}", null, nameof(FileLoaderService));
                }
                catch (Exception e)
                {
                    BHLogger.LogError($"Can't remove stale {stale.FullName} ({e})", null, nameof(FileLoaderService));
                }
            }
        }

        // Shared for ALL functions because disk write resource is limited
        private static CancellationTokenSource debounceSharedTokenSource = new();
        
        public async UniTask DebounceSave<TValue>(BasePathType pathType, string path, TValue value,
            float delay = 0.5f, CancellationToken token = default)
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