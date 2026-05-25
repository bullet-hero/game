using System.Collections.Generic;
using System.IO;
using System.Threading;
using BH.Core.Utils;
using BH.SDK.Models;
using BH.SDK.Serialization;
using BH.Shared.Logging;
using Cysharp.Threading.Tasks;

namespace BH.Services.Menu.Utils
{
    public class PlaylistsExplorer
    {
        private readonly PlaylistsCache _playlistsCache;
        
        private readonly List<DirectoryInfo> _levelsDirectories;
        private readonly List<LevelMeta> _levelsMeta;
        private readonly SerializationService _serializationService;
        
        public PlaylistsExplorer(PlaylistsCache playlistsCache)
        {
            _playlistsCache = playlistsCache;
            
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
                    BHLogger.Log<PlaylistsExplorer>($"Create levels directory: {levelsDirectory.FullName}");
                    levelsDirectory.Create();
                    return;
                }
                
                foreach (var levelDirectory in levelsDirectory.EnumerateDirectories())
                {
                    await _playlistsCache.RegisterLoad(levelDirectory, token);
                }
            }
        }
    }
}