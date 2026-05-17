using System;
using System.IO;
using UnityEngine;

namespace Core.Utils
{
    public enum BasePathType
    {
        None = 0,
        StreamingAssets = 1,
        PersistentData = 2,
        Data = 3,
    }
    
    public static class FileUtils
    {
        public static string GetPath(BasePathType basePathType, string localPath)
        {
            return basePathType switch
            {
                BasePathType.None => localPath,
                BasePathType.StreamingAssets => Path.Combine(Application.streamingAssetsPath, localPath),
                BasePathType.PersistentData => Path.Combine(Application.persistentDataPath, localPath),
                BasePathType.Data => Path.Combine(Application.dataPath, localPath),
                _ => throw new ArgumentOutOfRangeException(nameof(basePathType), basePathType, null)
            };
        }
    }
}