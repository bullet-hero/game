using System.IO;
using System.Threading;
using BH.Core.Models;
using BH.Core.Models.Primitives;
using BH.Core.Utils;
using BH.SDK.Models;
using BH.SDK.Models.Enum.Resources;
using BH.SDK.Rules;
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
            var fileName = Path.Combine(levelDirectory.FullName, FileNames.MetadataFileName);
            var fileInfo = new FileInfo(fileName);
            if (!fileInfo.Exists) return default;

            var meta = await _fileLoader.Load<LevelMeta>(BasePathType.None, fileInfo.FullName, token);
            if (meta == null) return default;
            
            var resourceId = await _resourceManager.Load(meta.LevelLogo.Uri,
                meta.LevelLogo.UriType, ResourceType.Texture, ResourceUtils.CreateContext(levelDirectory), token);
            
            if (resourceId == ResourceId.Null)
                return new LevelMetaInfo(levelDirectory, meta);
            var logo = _resourceManager.GetTexture(resourceId);
            return new LevelMetaInfo(levelDirectory, meta, logo, resourceId);
        }
        public void UnloadMetaInfo(LevelMetaInfo metaInfo)
        {
            _resourceManager.Unload(metaInfo.LogoResourceId);
        }
        
        public async UniTask<Level> LoadLevel(DirectoryInfo levelDirectory, CancellationToken token)
        {
            var fileName = Path.Combine(levelDirectory.FullName, FileNames.LevelFileName);
            var fileInfo = new FileInfo(fileName);
            if (!fileInfo.Exists) return null;
            
            var level = await _fileLoader.Load<Level>(BasePathType.None, fileInfo.FullName, token);
            return level;
        }

        public void ValidateLevelDirectory(DirectoryInfo levelDirectory)
        {
            if (levelDirectory.Exists) return;
            levelDirectory.Create();
        }
        public async UniTask SaveMetaInfo(DirectoryInfo levelDirectory, LevelMeta meta, CancellationToken token = new())
        {
            var fileName = Path.Combine(levelDirectory.FullName, FileNames.MetadataFileName);
            var fileInfo = new FileInfo(fileName);
            
            await _fileLoader.Save(BasePathType.None, fileInfo.FullName, meta, token);
        }
        public async UniTask SaveLevel(DirectoryInfo levelDirectory, Level level, CancellationToken token = new())
        {
            var fileName = Path.Combine(levelDirectory.FullName, FileNames.LevelFileName);
            var fileInfo = new FileInfo(fileName);
            
            await _fileLoader.Save(BasePathType.None, fileInfo.FullName, level, token);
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