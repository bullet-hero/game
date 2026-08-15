using System;
using System.IO;
using BH.Core.Models.Primitives;
using BH.SDK.Models;
using BH.SDK.Serialization.Serializers;
using UnityEngine;

namespace BH.Core.Models
{
    public readonly struct LevelMetaInfo : IEquatable<LevelMetaInfo>
    {
        public readonly DirectoryInfo LevelDirectory;
        public readonly LevelMeta Meta;
        public readonly Texture Logo;
        public readonly ResourceId LogoResourceId;

        // Which serialized format level.json/level.bson and metadata.json/metadata.bson are
        // written in for this level - resolved by file extension at load time (PathUtils.FindDataFile)
        // or chosen at creation time, never stored inside Level/LevelMeta itself. Defaults to Json.
        public readonly SerializationType LevelFormat;
        public readonly SerializationType MetaFormat;

        // TODO add Steam folder support
        // TODO add readonly resources support (Addressables, Resources)

        public bool IsValid() => LevelDirectory != null && Meta != null;
        public bool IsNotValid() => LevelDirectory == null || Meta == null;

        public LevelMetaInfo(DirectoryInfo levelDirectory, LevelMeta meta,
            SerializationType levelFormat = SerializationType.Json, SerializationType metaFormat = SerializationType.Json)
        {
            LevelDirectory = levelDirectory;
            Meta = meta;
            Logo = null;
            LogoResourceId = ResourceId.Null;
            LevelFormat = levelFormat;
            MetaFormat = metaFormat;
        }
        public LevelMetaInfo(DirectoryInfo levelDirectory, LevelMeta meta, Texture logo, ResourceId logoResourceId,
            SerializationType levelFormat = SerializationType.Json, SerializationType metaFormat = SerializationType.Json)
        {
            LevelDirectory = levelDirectory;
            Meta = meta;
            Logo = logo;
            LogoResourceId = logoResourceId;
            LevelFormat = levelFormat;
            MetaFormat = metaFormat;
        }

        // Level.json's format is only known once LevelLoaderService.LoadLevel resolves it (after
        // LoadMetaInfo already produced this struct's Meta/MetaFormat half) - this carries that
        // resolved format over without re-specifying every other field.
        public LevelMetaInfo WithLevelFormat(SerializationType levelFormat) =>
            new(LevelDirectory, Meta, Logo, LogoResourceId, levelFormat, MetaFormat);

        // Its counterpart, used when the author converts an already-created level to another format
        // (EditorService.SaveMetaAs): the file on disk moved, so what this struct claims about it has
        // to move with it, or the next ordinary Save would write the old format back.
        public LevelMetaInfo WithMetaFormat(SerializationType metaFormat) =>
            new(LevelDirectory, Meta, Logo, LogoResourceId, LevelFormat, metaFormat);

        // The logo is the one part of this struct that can change while a level is open (the editor
        // lets the author set it), and it is a pair - a Texture is meaningless without the
        // ResourceId that owns its lifetime, so the two are always replaced together.

        /// <summary> Repoints this info at a freshly loaded logo, everything else untouched. Pass
        /// (null, ResourceId.Null) for "no logo". </summary>
        public LevelMetaInfo WithLogo(Texture logo, ResourceId logoResourceId) =>
            new(LevelDirectory, Meta, logo, logoResourceId, LevelFormat, MetaFormat);

        public bool Equals(LevelMetaInfo other)
        {
            return Equals(LevelDirectory, other.LevelDirectory)
                   && Equals(Meta, other.Meta)
                   && Equals(Logo, other.Logo)
                   && LogoResourceId == other.LogoResourceId
                   && LevelFormat == other.LevelFormat
                   && MetaFormat == other.MetaFormat;
        }
        public override bool Equals(object obj) => obj is LevelMetaInfo other && Equals(other);
        public override int GetHashCode() => HashCode.Combine(LevelDirectory, Meta, Logo, LogoResourceId, LevelFormat, MetaFormat);
    }
}