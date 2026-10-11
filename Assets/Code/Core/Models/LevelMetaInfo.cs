using System;
using System.IO;
using BH.Core.Models.Primitives;
using BH.Core.Utils;
using BH.SDK.Models;
using BH.SDK.Models.Primitives;
using BH.SDK.Serialization.Serializers;
using BH.SDK.Versions;
using UnityEngine;

namespace BH.Core.Models
{
    public readonly struct LevelMetaInfo : IEquatable<LevelMetaInfo>
    {
        public readonly DirectoryInfo LevelDirectory;

        // Where the level lives, resolved: a folder path or, for a shipped level, a StreamingAssets URI. A
        // builtin level HAS no directory, so nothing derives from LevelDirectory. Every With* must carry it:
        // rebuilding the struct without it silently blanks a builtin level's images, with nothing thrown.
        public readonly string BaseLocation;

        public readonly LevelMeta Meta;
        public readonly Texture Logo;
        public readonly ResourceId LogoResourceId;

        // Which serialized format level.json/level.blob and metadata.json/metadata.blob are
        // written in for this level - resolved by file extension at load time (PathUtils.FindDataFile)
        // or chosen at creation time, never stored inside Level/LevelMeta itself. Defaults to Json.
        public readonly SerializationType LevelFormat;
        public readonly SerializationType MetaFormat;

        // Whether the level document is encrypted (level.json.gpg): a property of the FILE, so it lives here
        // and not on LevelMeta, the half that stays readable. One probe during the scan
        // (PathUtils.IsLevelProtected); carried so the SAVE path writes back the shape it read.
        public readonly bool LevelProtected;

        // When the document was last written: carried, since the browser sorts by it on every keystroke and a
        // per-comparison stat would hit the disk O(n log n) times. Default (MinValue) sorts a shipped level
        // last.
        public readonly DateTime ModifiedUtc;

        // Nothing Steam-shaped belongs here: a workshop level is an ordinary directory, and what makes it
        // un-editable is its SOURCE (LevelsExplorer.IsWritable answers off ILevelSource). A flag would be a
        // second answer.

        // Valid is "did the read produce a level", not "has a folder": a shipped level has no DirectoryInfo.
        // A null LevelDirectory is what makes "the editor cannot open a builtin level" STRUCTURAL.
        public bool IsValid() => Meta != null && !string.IsNullOrEmpty(BaseLocation);
        public bool IsNotValid() => Meta == null || string.IsNullOrEmpty(BaseLocation);

        // Computed, not carried (unlike LevelProtected): the claim is in the metadata this struct already
        // holds, and a copy could only go stale. A level with no claim is not newer. Compared against
        // LevelGenerations.Required(), NOT ModelGenerations.Current: that is the number the WRITER stamped.

        /// <summary> Whether the level says it needs a model generation this build does not have. </summary>
        public bool NewerThanThisBuild =>
            NewerFile || (Meta != null && Meta.MinGeneration > LevelGenerations.Required());

        // A level whose metadata.json is itself NEWER is still LISTED (a folder visible on disk and not in
        // the game reads as a bug): a placeholder Meta holding the LevelId plus this flag, so every surface
        // shows the stub and opening it shows the update window.

        /// <summary> True when the metadata file itself was refused as newer, so <see cref="Meta"/> is a
        /// placeholder carrying only the LevelId. Nothing may write that placeholder anywhere. </summary>
        public readonly bool NewerFile;

        /// <summary> The folder's metadata was missing or unreadable, so <see cref="Meta"/> is a placeholder
        /// (<see cref="OfMissingMeta"/>). Only the editor's repair may write it. </summary>
        public readonly bool MetaMissing;

        /// <summary> The folder holds no level document, plain or encrypted. Never true together with
        /// <see cref="MetaMissing"/>. </summary>
        public readonly bool LevelMissing;

        /// <summary> The stub listed for a folder whose metadata is newer than this build. </summary>
        public static LevelMetaInfo OfNewerFile(DirectoryInfo levelDirectory)
        {
            var meta = new LevelMeta();
            if (Guid.TryParse(levelDirectory.Name, out var guid)) meta.LevelId = new LevelId(guid);

            return new LevelMetaInfo(levelDirectory, levelDirectory.FullName, meta, null, ResourceId.Null,
                SerializationType.Json, SerializationType.Json, false, default, true, false, false);
        }

        /// <summary> The stub listed for a folder that holds a level document and no readable
        /// metadata. </summary>
        public static LevelMetaInfo OfMissingMeta(DirectoryInfo levelDirectory, bool levelProtected,
            DateTime modifiedUtc)
        {
            var meta = LevelMetaRepair.CreatePlaceholder(levelDirectory);

            return new LevelMetaInfo(levelDirectory, levelDirectory.FullName, meta, null, ResourceId.Null,
                SerializationType.Json, SerializationType.Json, levelProtected, modifiedUtc,
                newerFile: false, metaMissing: true, levelMissing: false);
        }

        public LevelMetaInfo(DirectoryInfo levelDirectory, LevelMeta meta,
            SerializationType levelFormat = SerializationType.Json,
            SerializationType metaFormat = SerializationType.Json, bool levelProtected = false,
            DateTime modifiedUtc = default)
            : this(levelDirectory, levelDirectory?.FullName, meta, null, ResourceId.Null,
                levelFormat, metaFormat, levelProtected, modifiedUtc, false, false, false)
        {
        }

        public LevelMetaInfo(DirectoryInfo levelDirectory, LevelMeta meta, Texture logo, ResourceId logoResourceId,
            SerializationType levelFormat = SerializationType.Json,
            SerializationType metaFormat = SerializationType.Json, bool levelProtected = false,
            DateTime modifiedUtc = default)
            : this(levelDirectory, levelDirectory?.FullName, meta, logo, logoResourceId,
                levelFormat, metaFormat, levelProtected, modifiedUtc, false, false, false)
        {
        }

        /// <summary> A level with no folder behind it - one the game ships, read through URIs. </summary>
        public LevelMetaInfo(string baseLocation, LevelMeta meta, Texture logo, ResourceId logoResourceId,
            SerializationType levelFormat = SerializationType.Json,
            SerializationType metaFormat = SerializationType.Json)
            : this(null, baseLocation, meta, logo, logoResourceId, levelFormat, metaFormat,
                levelProtected: false, modifiedUtc: default, newerFile: false, metaMissing: false,
                levelMissing: false)
        {
        }

        /// <summary> The one that actually assigns; every other ctor and With* routes here. </summary>
        private LevelMetaInfo(DirectoryInfo levelDirectory, string baseLocation, LevelMeta meta,
            Texture logo, ResourceId logoResourceId, SerializationType levelFormat,
            SerializationType metaFormat, bool levelProtected, DateTime modifiedUtc, bool newerFile,
            bool metaMissing, bool levelMissing)
        {
            LevelDirectory = levelDirectory;
            BaseLocation = baseLocation;
            Meta = meta;
            Logo = logo;
            LogoResourceId = logoResourceId;
            LevelFormat = levelFormat;
            MetaFormat = metaFormat;
            LevelProtected = levelProtected;
            ModifiedUtc = modifiedUtc;
            NewerFile = newerFile;
            MetaMissing = metaMissing;
            LevelMissing = levelMissing;
        }

        // Level.json's format is only known once LevelLoaderService.LoadLevel resolves it (after
        // LoadMetaInfo already produced this struct's Meta/MetaFormat half) - this carries that
        // resolved format over without re-specifying every other field.
        public LevelMetaInfo WithLevelFormat(SerializationType levelFormat) =>
            new(LevelDirectory, BaseLocation, Meta, Logo, LogoResourceId, levelFormat, MetaFormat,
                LevelProtected, ModifiedUtc, NewerFile, MetaMissing, LevelMissing);

        // Its counterpart, used when the author converts an already-created level to another format
        // (EditorService.SaveMetaAs): the file on disk moved, so what this struct claims about it has
        // to move with it, or the next ordinary Save would write the old format back.
        public LevelMetaInfo WithMetaFormat(SerializationType metaFormat) =>
            new(LevelDirectory, BaseLocation, Meta, Logo, LogoResourceId, LevelFormat, metaFormat,
                LevelProtected, ModifiedUtc, NewerFile, MetaMissing, LevelMissing);

        // Same shape again for protection added or removed: the next Save reads this flag to pick the file to
        // write, and a stale one would write a protected level in the clear.
        public LevelMetaInfo WithLevelProtection(bool levelProtected) =>
            new(LevelDirectory, BaseLocation, Meta, Logo, LogoResourceId, LevelFormat, MetaFormat,
                levelProtected, ModifiedUtc, NewerFile, MetaMissing, LevelMissing);

        // Same shape for a REWRITE of the file: nothing re-reads it (LevelsCache keeps the open level's
        // info), so a save that did not move this would leave the browser ordering by when the author opened
        // it.
        public LevelMetaInfo WithModifiedUtc(DateTime modifiedUtc) =>
            new(LevelDirectory, BaseLocation, Meta, Logo, LogoResourceId, LevelFormat, MetaFormat,
                LevelProtected, modifiedUtc, NewerFile, MetaMissing, LevelMissing);

        /// <summary> This info with the level document marked present or absent. </summary>
        public LevelMetaInfo WithLevelMissing(bool levelMissing) =>
            new(LevelDirectory, BaseLocation, Meta, Logo, LogoResourceId, LevelFormat, MetaFormat,
                LevelProtected, ModifiedUtc, NewerFile, MetaMissing, levelMissing);

        /// <summary> This info with a real metadata document in place of the placeholder. </summary>
        public LevelMetaInfo WithRepairedMeta(LevelMeta meta, SerializationType metaFormat) =>
            new(LevelDirectory, BaseLocation, meta, Logo, LogoResourceId, LevelFormat, metaFormat,
                LevelProtected, ModifiedUtc, NewerFile, false, LevelMissing);

        // The logo is the one part of this struct that can change while a level is open (the editor
        // lets the author set it), and it is a pair - a Texture is meaningless without the
        // ResourceId that owns its lifetime, so the two are always replaced together.

        /// <summary> Repoints this info at a freshly loaded logo, everything else untouched. Pass
        /// (null, ResourceId.Null) for "no logo". </summary>
        public LevelMetaInfo WithLogo(Texture logo, ResourceId logoResourceId) =>
            new(LevelDirectory, BaseLocation, Meta, logo, logoResourceId, LevelFormat, MetaFormat,
                LevelProtected, ModifiedUtc, NewerFile, MetaMissing, LevelMissing);

        public bool Equals(LevelMetaInfo other)
        {
            return Equals(LevelDirectory, other.LevelDirectory)
                   && BaseLocation == other.BaseLocation
                   && Equals(Meta, other.Meta)
                   && Equals(Logo, other.Logo)
                   && LogoResourceId == other.LogoResourceId
                   && LevelFormat == other.LevelFormat
                   && MetaFormat == other.MetaFormat
                   && LevelProtected == other.LevelProtected
                   && ModifiedUtc == other.ModifiedUtc
                   && NewerFile == other.NewerFile
                   && MetaMissing == other.MetaMissing
                   && LevelMissing == other.LevelMissing;
        }

        public override bool Equals(object obj) => obj is LevelMetaInfo other && Equals(other);

        public override int GetHashCode() => HashCode.Combine(
            HashCode.Combine(LevelDirectory, BaseLocation, Meta, Logo,
                LogoResourceId, LevelFormat, MetaFormat, LevelProtected),
            ModifiedUtc, NewerFile, MetaMissing, LevelMissing);
    }
}