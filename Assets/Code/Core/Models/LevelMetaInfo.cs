using System;
using System.IO;
using BH.Core.Models.Primitives;
using BH.SDK.Models;
using UnityEngine;

namespace BH.Core.Models
{
    public readonly struct LevelMetaInfo : IEquatable<LevelMetaInfo>
    {
        public readonly DirectoryInfo LevelDirectory;
        public readonly LevelMeta Meta;
        public readonly Texture Logo;
        public readonly ResourceId LogoResourceId;
        
        // TODO add Steam folder support
        // TODO add readonly resources support (Addressables, Resources)

        public bool IsValid() => LevelDirectory != null && Meta != null;
        public bool IsNotValid() => LevelDirectory == null || Meta == null;
            
        public LevelMetaInfo(DirectoryInfo levelDirectory, LevelMeta meta)
        {
            LevelDirectory = levelDirectory;
            Meta = meta;
            Logo = null;
            LogoResourceId = ResourceId.Null;
        }
        public LevelMetaInfo(DirectoryInfo levelDirectory, LevelMeta meta, Texture logo, ResourceId logoResourceId)
        {
            LevelDirectory = levelDirectory;
            Meta = meta;
            Logo = logo;
            LogoResourceId = logoResourceId;
        }

        public bool Equals(LevelMetaInfo other)
        {
            return Equals(LevelDirectory, other.LevelDirectory)
                   && Equals(Meta, other.Meta)
                   && Equals(Logo, other.Logo)
                   && LogoResourceId == other.LogoResourceId;
        }
        public override bool Equals(object obj) => obj is LevelMetaInfo other && Equals(other);
        public override int GetHashCode() => HashCode.Combine(LevelDirectory, Meta, Logo, LogoResourceId);
    }
}