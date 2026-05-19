using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using BH.Shared.Logging;
using BHSDK.Models;
using Core.Utils;
using Cysharp.Threading.Tasks;

namespace Services.Menu.Utils
{
    public class PlaylistsExplorer
    {
        private readonly List<string> _localDirectories = new();
        
        public PlaylistsExplorer()
        {
            
        }

        public async UniTask Fetch(CancellationToken token)
        {
            foreach (var localDirectory in _localDirectories)
            {
                var directory = PathUtils.GetPath(BasePathType.PersistentData, localDirectory);
                var info = new DirectoryInfo(directory);
                
                if (!info.Exists)
                {
                    BHLogger.Log<PlaylistsExplorer>($"Create level directory: {directory}");
                    info.Create();
                    return;
                }
                
                foreach (var levelDirectory in info.EnumerateDirectories())
                {
                    await UniTask.Yield(token);
                    foreach (var levelFiles in levelDirectory.EnumerateFiles())
                    {
                        if (levelFiles.Name == FileNames.MetadataFileName)
                        {
                            // TODO cache metadata.json
                        }
                    }
                }
            }
        }
    }
}