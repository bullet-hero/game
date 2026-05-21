using System.IO;
using BH.SDK.Models;
using UnityEngine;

namespace Core.Models
{
    public readonly struct LevelInfo
    {
        public readonly DirectoryInfo LevelDirectory;
        public readonly LevelMeta Meta;
        public readonly Texture Logo;
            
        // TODO add Steam folder support
        // TODO add readonly resources support (Addressables, Resources)

        public bool IsValid() => LevelDirectory != null && Meta != null;
        public bool IsNotValid() => LevelDirectory == null || Meta == null;
            
        public LevelInfo(DirectoryInfo levelDirectory, LevelMeta meta, Texture logo = null)
        {
            LevelDirectory = levelDirectory;
            Meta = meta;
            Logo = logo;
        }
    }
}