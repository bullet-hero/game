using System.IO;
using System.Threading;
using BH.SDK.Models;
using BH.SDK.Models.Enum.Resources;
using BH.SDK.Models.Resources;
using BH.SDK.Serialization;
using Core.Models;
using Core.Utils;
using Cysharp.Threading.Tasks;

namespace Core.Services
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
        
        public async UniTask<LevelInfo> LoadMetaInfo(DirectoryInfo levelDirectory, CancellationToken token)
        {
            var fileName = Path.Combine(levelDirectory.FullName, FileNames.MetadataFileName);
            var fileInfo = new FileInfo(fileName);
            if (!fileInfo.Exists) return default;

            var meta = await _fileLoader.Load<LevelMeta>(BasePathType.None, fileInfo.FullName, token);
            if (meta == null) return default;
            
            var resourceId = await _resourceManager.Load(meta.LevelLogo.Uri,
                meta.LevelLogo.UriType, ResourceType.Texture, ResourceUtils.CreateContext(levelDirectory), token);
            var logo = resourceId == Resource.UninitializedId ? null : _resourceManager.GetTexture(resourceId);
            var info = new LevelInfo(levelDirectory, meta, logo);
            return info;
        }
        
        public async UniTask<Level> LoadLevel(DirectoryInfo levelDirectory, CancellationToken token)
        {
            var fileName = Path.Combine(levelDirectory.FullName, FileNames.LevelFileName);
            var fileInfo = new FileInfo(fileName);
            if (!fileInfo.Exists) return null;
            
            var level = await _fileLoader.Load<Level>(BasePathType.None, fileInfo.FullName, token);
            return level;
        }
    }
}