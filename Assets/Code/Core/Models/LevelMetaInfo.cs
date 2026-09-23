using System;
using System.IO;
using BH.Core.Models.Primitives;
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

        // WHERE THE LEVEL LIVES, resolved: this folder's full path, or - for a level the game
        // itself ships - the URI its files hang off inside StreamingAssets. It is what every
        // resource of the level resolves against (ResourceUtils.CreateContext -> ResourceContext
        // .LevelBase), which is why it sits beside LevelDirectory rather than being derived from it
        // at each reader: a builtin level HAS no directory and would derive nothing.
        //
        // Every With* below must carry it, and that is not a style point - each one rebuilds the
        // whole struct, so one that reconstructed the base from LevelDirectory would silently blank
        // it for a builtin level the moment EditorService or a format conversion touched it, and
        // every image of that level would stop resolving with nothing thrown.
        public readonly string BaseLocation;

        public readonly LevelMeta Meta;
        public readonly Texture Logo;
        public readonly ResourceId LogoResourceId;

        // Which serialized format level.json/level.blob and metadata.json/metadata.blob are
        // written in for this level - resolved by file extension at load time (PathUtils.FindDataFile)
        // or chosen at creation time, never stored inside Level/LevelMeta itself. Defaults to Json.
        public readonly SerializationType LevelFormat;
        public readonly SerializationType MetaFormat;

        // WHETHER THE LEVEL DOCUMENT IS ENCRYPTED - level.json.gpg rather than level.json. It is a
        // property of the FILE, exactly like the two formats above, which is why it lives here and
        // not on LevelMeta: the metadata is the half that stays readable, so a level that hid its
        // own protection inside its own protected half could never be asked about.
        //
        // Resolved by one file probe during the browser scan (PathUtils.IsLevelProtected), which is
        // what lets a card draw its lock without decrypting anything, and carried through the load
        // so the SAVE path writes back to the same shape it read from.
        public readonly bool LevelProtected;

        // WHEN THE LEVEL DOCUMENT WAS LAST WRITTEN - carried rather than computed, for exactly
        // LevelProtected's reason above: it is a property of the FILE, answerable only by the read,
        // and the browser sorts a whole folder of levels by it on every keystroke. Recomputing it
        // per comparison would stat the disk O(n log n) times while somebody types.
        //
        // Default (DateTime.MinValue) for a level the game ships, which has no file to ask - and
        // that is what puts such a level last in a newest-first list rather than first.
        public readonly DateTime ModifiedUtc;

        // NOTHING STEAM-SHAPED BELONGS IN THIS STRUCT, and the note asking for it was answered one
        // layer up rather than here: a workshop folder is an ordinary directory, so a level read out
        // of one arrives with a real LevelDirectory and a real BaseLocation like any other. What
        // makes it un-editable is its SOURCE - LevelsExplorer.IsWritable answers off ILevelSource,
        // the editor offers to copy instead of opening, and the browser refuses to delete. A flag
        // here would be a second answer to a question that already has one.

        // VALIDITY IS "DID THE READ PRODUCE A LEVEL", not "does it have a folder". Those were the
        // same question while every level was a folder, and a level the game ships is what separates
        // them: it has no DirectoryInfo and is perfectly valid. LevelsCache leans on this as its
        // "load succeeded" answer against LoadMetaInfo's `return default`, so the base has to be
        // part of it - a struct with a Meta and nowhere to read its images from is not a level.
        //
        // The flip side, and the thing worth knowing before touching this: a null LevelDirectory is
        // what makes "the editor cannot open a builtin level" STRUCTURAL rather than remembered.
        // EditorService, AutosaveService, LevelResourcesService and LevelArchiveService all reach
        // for it - and they are all behind EditorService.LoadLevelAsync, which a builtin level never
        // reaches because EditorLevelsView offers to copy it instead.
        public bool IsValid() => Meta != null && !string.IsNullOrEmpty(BaseLocation);
        public bool IsNotValid() => Meta == null || string.IsNullOrEmpty(BaseLocation);

        // COMPUTED RATHER THAN CARRIED, unlike LevelProtected above, and the asymmetry is not an
        // oversight: protection is a property of the FILE that only the read can answer, while the
        // claim is a property of the metadata this struct is already holding. A second copy of it
        // could only ever go stale.
        //
        // A level that makes no claim (ModelGenerations.Invalid) is not newer - it is older than the
        // key, or written by another tool, and reading it is what this build was going to do anyway.
        //
        // COMPARED AGAINST LevelGenerations.Required(), NOT ModelGenerations.Current, because that is
        // the number the WRITER stamped - the two sides of one question have to be the same question.
        // Current is the maximum across every domain there is, settings.json and the statistics files
        // included, none of which a level contains. Under the rule that a generation is assigned
        // forward and never reused the two answers agree anyway, which is exactly why this would have
        // gone unnoticed: it would have been correctness resting on a rule stated in another file.

        /// <summary> Whether the level says it needs a model generation this build does not have. </summary>
        public bool NewerThanThisBuild =>
            NewerFile || (Meta != null && Meta.MinGeneration > LevelGenerations.Required());

        // A LEVEL WHOSE metadata.json IS ITSELF NEWER cannot be described at all - nothing of it was
        // read - and it is still LISTED rather than silently left out, because a folder the player
        // can see on disk and not in the game reads as a bug. So it carries a placeholder Meta that
        // holds its LevelId (the folder's name) and nothing else, and this flag, which is what makes
        // every surface treat it as the stub it is: the card shows the id and a line saying it is
        // from a newer version, and opening it in any way shows the update window instead.

        /// <summary> True when the metadata file itself was refused as newer, so <see cref="Meta"/> is a
        /// placeholder carrying only the LevelId. Nothing may write that placeholder anywhere. </summary>
        public readonly bool NewerFile;

        /// <summary> The stub listed for a folder whose metadata is newer than this build. </summary>
        public static LevelMetaInfo OfNewerFile(DirectoryInfo levelDirectory)
        {
            var meta = new LevelMeta();
            if (Guid.TryParse(levelDirectory.Name, out var guid)) meta.LevelId = new LevelId(guid);

            return new LevelMetaInfo(levelDirectory, levelDirectory.FullName, meta, null, ResourceId.Null,
                SerializationType.Json, SerializationType.Json, false, default, true);
        }

        public LevelMetaInfo(DirectoryInfo levelDirectory, LevelMeta meta,
            SerializationType levelFormat = SerializationType.Json,
            SerializationType metaFormat = SerializationType.Json, bool levelProtected = false,
            DateTime modifiedUtc = default)
            : this(levelDirectory, levelDirectory?.FullName, meta, null, ResourceId.Null,
                levelFormat, metaFormat, levelProtected, modifiedUtc, false)
        {
        }

        public LevelMetaInfo(DirectoryInfo levelDirectory, LevelMeta meta, Texture logo, ResourceId logoResourceId,
            SerializationType levelFormat = SerializationType.Json,
            SerializationType metaFormat = SerializationType.Json, bool levelProtected = false,
            DateTime modifiedUtc = default)
            : this(levelDirectory, levelDirectory?.FullName, meta, logo, logoResourceId,
                levelFormat, metaFormat, levelProtected, modifiedUtc, false)
        {
        }

        /// <summary> A level with no folder behind it - one the game ships, read through URIs. </summary>
        public LevelMetaInfo(string baseLocation, LevelMeta meta, Texture logo, ResourceId logoResourceId,
            SerializationType levelFormat = SerializationType.Json,
            SerializationType metaFormat = SerializationType.Json)
            : this(null, baseLocation, meta, logo, logoResourceId, levelFormat, metaFormat,
                levelProtected: false, modifiedUtc: default, newerFile: false)
        {
        }

        /// <summary> The one that actually assigns; every other ctor and With* routes here. </summary>
        private LevelMetaInfo(DirectoryInfo levelDirectory, string baseLocation, LevelMeta meta,
            Texture logo, ResourceId logoResourceId, SerializationType levelFormat,
            SerializationType metaFormat, bool levelProtected, DateTime modifiedUtc, bool newerFile)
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
        }

        // Level.json's format is only known once LevelLoaderService.LoadLevel resolves it (after
        // LoadMetaInfo already produced this struct's Meta/MetaFormat half) - this carries that
        // resolved format over without re-specifying every other field.
        public LevelMetaInfo WithLevelFormat(SerializationType levelFormat) =>
            new(LevelDirectory, BaseLocation, Meta, Logo, LogoResourceId, levelFormat, MetaFormat,
                LevelProtected, ModifiedUtc, NewerFile);

        // Its counterpart, used when the author converts an already-created level to another format
        // (EditorService.SaveMetaAs): the file on disk moved, so what this struct claims about it has
        // to move with it, or the next ordinary Save would write the old format back.
        public LevelMetaInfo WithMetaFormat(SerializationType metaFormat) =>
            new(LevelDirectory, BaseLocation, Meta, Logo, LogoResourceId, LevelFormat, metaFormat,
                LevelProtected, ModifiedUtc, NewerFile);

        // The same shape again, for the moment protection is added or removed: the next ordinary
        // Save reads this flag to decide which of the two files to write, so a stale one would
        // either leave a protected level writing itself out in the clear or keep asking for a
        // passphrase the author has just deleted.
        public LevelMetaInfo WithLevelProtection(bool levelProtected) =>
            new(LevelDirectory, BaseLocation, Meta, Logo, LogoResourceId, LevelFormat, MetaFormat,
                levelProtected, ModifiedUtc, NewerFile);

        // The fourth of the same shape, for the moment the file this struct describes is REWRITTEN.
        // Nothing re-reads it: LevelsCache keeps the open level's info across the scan that follows
        // (see its Clear(metaInfo)), so a save that did not move this number would leave the browser
        // ordering the level the author has just been editing by when they opened it.
        public LevelMetaInfo WithModifiedUtc(DateTime modifiedUtc) =>
            new(LevelDirectory, BaseLocation, Meta, Logo, LogoResourceId, LevelFormat, MetaFormat,
                LevelProtected, modifiedUtc, NewerFile);

        // The logo is the one part of this struct that can change while a level is open (the editor
        // lets the author set it), and it is a pair - a Texture is meaningless without the
        // ResourceId that owns its lifetime, so the two are always replaced together.

        /// <summary> Repoints this info at a freshly loaded logo, everything else untouched. Pass
        /// (null, ResourceId.Null) for "no logo". </summary>
        public LevelMetaInfo WithLogo(Texture logo, ResourceId logoResourceId) =>
            new(LevelDirectory, BaseLocation, Meta, logo, logoResourceId, LevelFormat, MetaFormat,
                LevelProtected, ModifiedUtc, NewerFile);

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
                   && NewerFile == other.NewerFile;
        }

        public override bool Equals(object obj) => obj is LevelMetaInfo other && Equals(other);

        public override int GetHashCode() => HashCode.Combine(
            HashCode.Combine(LevelDirectory, BaseLocation, Meta, Logo,
                LogoResourceId, LevelFormat, MetaFormat, LevelProtected),
            ModifiedUtc, NewerFile);
    }
}