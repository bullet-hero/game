using System.Collections.Generic;
using System.IO;
using System.Threading;
using BH.Core.Utils;
using BH.SDK.Models;
using BH.SDK.Serialization;
using BH.Shared.Logging;
using Cysharp.Threading.Tasks;

namespace BH.Services.Root.Services
{
    public class LevelsExplorer
    {
        private readonly LevelsCache _levelsCache;
        
        private readonly List<DirectoryInfo> _levelsDirectories;
        private readonly List<LevelMeta> _levelsMeta;
        private readonly SerializationService _serializationService;
        
        public LevelsExplorer(LevelsCache levelsCache)
        {
            _levelsCache = levelsCache;
            
            _levelsDirectories = new List<DirectoryInfo>
            {
                new(PathUtils.GetPath(BasePathType.PersistentData, FileNames.LevelDirectory)),
            };
            _levelsMeta = new List<LevelMeta>();
            _serializationService = new SerializationService();
        }

        public async UniTask Fetch(CancellationToken token)
        {
            foreach (var levelsDirectory in _levelsDirectories)
            {
                if (!levelsDirectory.Exists)
                {
                    BHLogger.Log<LevelsExplorer>($"Create levels directory: {levelsDirectory.FullName}");
                    levelsDirectory.Create();
                    return;
                }
                
                foreach (var levelDirectory in levelsDirectory.EnumerateDirectories())
                {
                    await _levelsCache.RegisterLoad(levelDirectory, token);
                }
            }
        }
    }
}