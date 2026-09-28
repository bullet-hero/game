using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using BH.Core.Models.Levels;
using BH.SDK.Models.SettingGroups;
using BH.Services.Shared.Build;
using BH.Specifics.Shared.Steam;
using BH.Shared.Logging;
using Cysharp.Threading.Tasks;
using Steamworks;
using Steamworks.Ugc;

namespace BH.Specifics.Steam
{
    // THE PLAYER'S WORKSHOP CONTENT, ASKED FOR TWO DIFFERENT WAYS. Steam can be QUERIED for what the
    // player is subscribed to - correct per item, independent of where or whether the game is
    // installed - and the disk can be READ for what is actually sitting there. Neither is a superset
    // of the other, which is why both ship.
    //
    // A WORKSHOP ITEM IS ONE FOLDER. Steam gives each item its own folder named by published file id
    // and the author's files sit at the root of it, so an item folder IS a level folder or a collection
    // folder, and this yields one entry per item rather than walking inside them. WHICH of the two it
    // is, is not this type's question: the level and collection sources above it classify each folder
    // (`WorkshopItemClassifier`) and keep their own kind, so one scan serves both.
    //
    // WHICH WAY IS USED IS THE PLAYER'S SETTING, `GeneralSettings.ShowAllFoundContent`, and the two
    // modes are genuinely different questions rather than a strict/lenient dial:
    //
    //   OFF (the default) - the query is the answer. A player who unsubscribed sees the level go
    //   away, which is what unsubscribing is for.
    //
    //   ON - both run every time and the results are merged, with anything only the disk knew about
    //   kept and marked `NotListed`. That is what makes a locally built copy running beside a Steam
    //   library see content at all, and what surfaces a stalled download or a folder dropped in by
    //   hand instead of silently ignoring it.
    //
    // "NO ITEMS" AND "THE QUERY FAILED" ARE DIFFERENT ANSWERS, and keeping them apart is what the
    // whole confidence enum exists for. A player subscribed to nothing gets an empty page, and that
    // is an answer: in OFF mode they see nothing, in ON mode everything on disk is `NotListed`.
    //
    // A FAILED QUERY IS NOT AN EMPTY ONE, and it overrides the setting entirely - BOTH modes then
    // list what is on disk and mark every single entry `Unverified`. Nothing may be called
    // `NotListed` there: that would tell the player a level is missing from their subscriptions on
    // the strength of a network failure. And nothing may be called `Confirmed` either, which is why
    // the OFF mode does not simply fall back to an unmarked folder listing.
    //
    // NOTHING IN THIS FILE IS COVERED BY A TEST, and it cannot be: it is a live client throughout.
    // Everything that CAN be decided without one was pushed out to `Services.Shared`'s
    // `SteamWorkshopPath`, `SteamInstallLocations`, `SteamLibraryFolders` and `SteamWorkshopMerge`,
    // which are pure and tested - this file is the wiring between them and Steamworks.

    /// <summary> Workshop item folders, as Steam lists them and as they sit on disk. </summary>
    public sealed class SteamWorkshopItems
    {
        /// <summary> One item folder and whether Steam vouches for it. </summary>
        public readonly struct Item
        {
            /// <summary> The item's folder. </summary>
            public readonly string Path;

            /// <summary> Confirmed, not listed, or unverified. </summary>
            public readonly LevelSourceConfidence Confidence;

            /// <summary> Built from its parts. </summary>
            public Item(string path, LevelSourceConfidence confidence)
            {
                Path = path;
                Confidence = confidence;
            }
        }

        // Steam pages these fifty at a time. The cap guards against a paging bug becoming an endless
        // run of requests, not against a player subscribing to a lot - crossing it is reported.
        private const int MaxPages = 20;

        private readonly uint _appId;
        private readonly GeneralSettings _settings;

        /// <summary> The settings are held as a LIVE reference, never copied: the player may turn
        /// `ShowAllFoundContent` on while a browser is open, and the next scan must honour it. </summary>
        public SteamWorkshopItems(uint appId, GeneralSettings settings)
        {
            _appId = appId;
            _settings = settings;
        }

        /// <summary> Appends every item folder, with its confidence. </summary>
        public async UniTask CollectAsync(List<Item> output, CancellationToken token)
        {
            if (!SteamRuntime.EnsureInitialized(_appId)) return; // EnsureInitialized said why, once.

            // Collected apart from `output` so a query that fails half way contributes nothing -
            // otherwise the disk half would append its own copy of whatever already landed.
            var subscribed = new List<string>();
            var queried = await TryCollectSubscribed(subscribed, token);

            // Steam could not be asked. Both modes agree here, and both mark everything: what is on
            // disk is all there is to show, and none of it is confirmed or missing - only unchecked.
            if (!queried)
            {
                Append(output, CollectFromDisk(token), LevelSourceConfidence.Unverified);
                return;
            }

            if (!_settings.ShowAllFoundContent)
            {
                Append(output, subscribed, LevelSourceConfidence.Confirmed);
                return;
            }

            foreach (var folder in SteamWorkshopMerge.Combine(subscribed, CollectFromDisk(token)))
            {
                if (token.IsCancellationRequested) return;

                var confidence = folder.Unconfirmed
                    ? LevelSourceConfidence.NotListed
                    : LevelSourceConfidence.Confirmed;
                output.Add(new Item(folder.Path, confidence));
            }
        }

        private static void Append(List<Item> output, List<string> folders, LevelSourceConfidence confidence)
        {
            foreach (var folder in folders)
                output.Add(new Item(folder, confidence));
        }

        /// <summary> Appends the folder of every installed subscribed item, or reports that Steam
        /// could not be asked. False is the only thing that may fall back. </summary>
        private async UniTask<bool> TryCollectSubscribed(List<string> output, CancellationToken token)
        {
            try
            {
                var collected = 0;
                for (var page = 1; page <= MaxPages; page++)
                {
                    var query = Query.All.WhereUserSubscribed(SteamClient.SteamId);
                    var result = await SteamRuntime.AwaitPumped(query.GetPageAsync(page), token);

                    // Null is Steam refusing the request - offline, logged out, rate limited. An
                    // empty page is a real answer and ends the walk without falling back.
                    if (result == null) return ReportRefused(page);

                    var value = result.Value;
                    if (value.ResultCount == 0) return true;

                    foreach (var item in value.Entries)
                    {
                        if (token.IsCancellationRequested) return true;

                        collected++;
                        if (!item.IsInstalled) continue; // Still downloading, or removed by Steam.

                        var directory = item.Directory;
                        if (!string.IsNullOrEmpty(directory)) output.Add(directory);
                    }

                    if (collected >= value.TotalCount) return true;
                }

                BHLogger.LogWarning<SteamWorkshopItems>(
                    $"Stopped after {MaxPages} pages of subscribed workshop items - anything beyond " +
                    "that is not listed. This is a paging guard, not a subscription limit.");
                return true;
            }
            catch (OperationCanceledException)
            {
                return true; // The browser closed mid-scan. Not a failure, and nothing falls back.
            }
            catch (Exception exception)
            {
                BHLogger.LogWarning<SteamWorkshopItems>(
                    $"Steam workshop query failed ({exception.Message}) - reading the content " +
                    "folder from disk instead.");
                return false;
            }
        }

        private static bool ReportRefused(int page)
        {
            BHLogger.LogWarning<SteamWorkshopItems>(
                $"Steam returned no result for page {page} of the subscribed workshop items - the " +
                "client is offline or logged out. Reading the content folder from disk instead.");
            return false;
        }

        /// <summary> Every folder sitting in this app's workshop content directory, whatever Steam
        /// thinks of them. Empty when the directory cannot be located at all. </summary>
        private List<string> CollectFromDisk(CancellationToken token)
        {
            var found = new List<string>();

            var root = LocateContentFolder();
            if (root == null) return found;

            var directory = new DirectoryInfo(root);
            if (!directory.Exists) return found; // Nothing subscribed, or nothing downloaded yet.

            foreach (var item in directory.EnumerateDirectories())
            {
                if (token.IsCancellationRequested) return found;
                found.Add(item.FullName);
            }

            return found;
        }

        // TWO WAYS TO REACH ONE FOLDER, IN ORDER OF HOW MUCH THEY GUESS. `AppInstallDir` is the
        // client's own answer and is never wrong; it just says nothing about an app that was not
        // installed through Steam. Only then does this fall to searching where a Steam client is
        // usually found - see `SteamInstallLocations`, which records that this route was once
        // rejected and why it ships now.
        private string LocateContentFolder()
        {
            var fromInstall = SteamWorkshopPath.Resolve(SteamApps.AppInstallDir(_appId), _appId);
            if (fromInstall != null && Directory.Exists(fromInstall)) return fromInstall;

            foreach (var steamRoot in SteamInstallLocations.Candidates(BuildSpecifications.GetPlatform()))
            {
                if (!Directory.Exists(steamRoot)) continue;

                // The client's own root is a library whether or not the file lists it.
                var found = FirstExisting(steamRoot);
                if (found != null) return found;

                foreach (var library in ReadLibraries(steamRoot))
                {
                    found = FirstExisting(library);
                    if (found != null) return found;
                }
            }

            return fromInstall; // Null unless it existed but was empty - reported by the caller.
        }

        private string FirstExisting(string libraryRoot)
        {
            var path = SteamWorkshopPath.InLibrary(libraryRoot, _appId);
            return path != null && Directory.Exists(path) ? path : null;
        }

        private static List<string> ReadLibraries(string steamRoot)
        {
            try
            {
                var file = SteamLibraryFolders.FileIn(steamRoot);
                return File.Exists(file)
                    ? SteamLibraryFolders.Parse(File.ReadAllText(file))
                    : new List<string>();
            }
            catch (Exception exception) when (exception is IOException
                                              || exception is UnauthorizedAccessException)
            {
                // A library file this process may not read is not a reason to list no levels at all.
                return new List<string>();
            }
        }
    }
}
