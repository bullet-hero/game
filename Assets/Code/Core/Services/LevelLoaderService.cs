using System.IO;
using System.Threading;
using BH.Core.Models;
using BH.Core.Models.Primitives;
using BH.Core.Utils;
using BH.SDK.Models;
using BH.SDK.Models.Enum.Resources;
using BH.SDK.Rules;
using BH.SDK.Serialization.Serializers;
using Cysharp.Threading.Tasks;

namespace BH.Core.Services
{
    public class LevelLoaderService
    {
        private readonly FileLoaderService _fileLoader;
        private readonly ResourceManager _resourceManager;

        public LevelLoaderService(FileLoaderService fileLoader, ResourceManager resourceManager)
        {
            _fileLoader = fileLoader;
            _resourceManager = resourceManager;
        }
        
        public async UniTask<LevelMetaInfo> LoadMetaInfo(DirectoryInfo levelDirectory, CancellationToken token = new())
        {
            var (meta, metaFormat) = await _fileLoader.LoadEnvelope<LevelMeta>(levelDirectory, FileNames.MetadataFileBaseName, token);
            if (meta == null) return default;

            var resourceId = await _resourceManager.Load(meta.LevelLogo.Uri,
                meta.LevelLogo.UriType, ResourceType.Texture, ResourceUtils.CreateContext(levelDirectory), token);

            if (resourceId == ResourceId.Null)
                return new LevelMetaInfo(levelDirectory, meta, metaFormat: metaFormat);
            var logo = _resourceManager.GetTexture(resourceId);
            return new LevelMetaInfo(levelDirectory, meta, logo, resourceId, metaFormat: metaFormat);
        }
        public void UnloadMetaInfo(LevelMetaInfo metaInfo)
        {
            _resourceManager.Unload(metaInfo.LogoResourceId);
        }

        public async UniTask<(Level Level, SerializationType Format)> LoadLevel(DirectoryInfo levelDirectory, CancellationToken token)
        {
            return await _fileLoader.LoadEnvelope<Level>(levelDirectory, FileNames.LevelFileBaseName, token);
        }

        public void ValidateLevelDirectory(DirectoryInfo levelDirectory)
        {
            if (levelDirectory.Exists) return;
            levelDirectory.Create();
        }
        public async UniTask SaveMetaInfo(DirectoryInfo levelDirectory, LevelMeta meta,
            SerializationType format = SerializationType.Json, CancellationToken token = new())
        {
            await _fileLoader.SaveEnvelope(levelDirectory, FileNames.MetadataFileBaseName, meta, format, token);
        }
        public async UniTask SaveLevel(DirectoryInfo levelDirectory, Level level,
            SerializationType format = SerializationType.Json, CancellationToken token = new())
        {
            await _fileLoader.SaveEnvelope(levelDirectory, FileNames.LevelFileBaseName, level, format, token);
        }

        public async UniTask DeleteLevel(DirectoryInfo levelDirectory)
        {
            if (!levelDirectory.Exists) return;
            
            await UniTask.RunOnThreadPool(() =>
            {
                levelDirectory.Delete(recursive: true);
            });
        }
    }
}