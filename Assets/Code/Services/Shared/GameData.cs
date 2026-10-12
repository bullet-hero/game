using System;
using BH.Core;
using BH.Core.Models;
using BH.Core.Models.Controls;
using BH.Core.Utils;
using BH.GamePlayer.Models;
using BH.SDK.Models;
using BH.SDK.Models.Interfaces;
using BH.SDK.Models.Objects;
using BH.SDK.Models.Primitives;

namespace BH.Services.Shared
{
    public class GameData
    {
        public UserSettings Settings { get; } = new();
        public event Action<UserSettings> OnSettingsChanged;

        public void PullSettings(UserSettings settings)
        {
            Settings.Pull(settings);
            SettingsChanged();
        }

        public void SettingsChanged()
        {
            OnSettingsChanged?.Invoke(Settings);
        }

        public LevelMetaInfo MetaInfo { get; private set; }
        public ResourceContext ResourceContext { get; private set; }

        // A session-wide answer spliced in at SetMeta, like TextureSettings: how a clip loads depends on what
        // this run is FOR. The editor's scope raises it and restores it on Dispose. Raise it before opening a
        // level.

        /// <summary> How this session loads a level's audio - see Core's AudioLoadPlanner. </summary>
        public AudioLoadMode AudioLoadMode { get; set; } =
            AudioLoadPlanner.Resolve(false, InputPlatformRules.Resolve(UnityEngine.Application.isMobilePlatform));

        public void AssertMeta()
        {
            if (MetaInfo.IsNotValid())
                throw new NullReferenceException($"MetaInfo is not valid");
            if (ResourceContext.IsNotValid())
                throw new NullReferenceException($"ResourceContext is not valid");
        }

        public void SetMeta(LevelMetaInfo metaInfo)
        {
            MetaInfo = metaInfo;
            ResourceContext = ResourceUtils.CreateContext(metaInfo, Settings.Graphics.Textures, AudioLoadMode);
        }

        public void ClearMeta()
        {
            ResourceContext = default;
            MetaInfo = default;
        }

        public LevelPlayerInfo PlayerInfo { get; private set; }

        // True while a Game session launched from the editor's Play button is unconsumed: EditorService and
        // the entry points skip the disk and registry reload on the round trip (cleared before leaving to
        // Menu).
        public bool IsEditorRoundTrip => PlayerInfo.Initialized && PlayerInfo.LaunchSource == LaunchSource.Editor;

        public void AssertPlayerInfo()
        {
            if (!PlayerInfo.Initialized)
                throw new NullReferenceException($"Player Info is not initialized");
        }

        public void SetPlayerInfo(LevelPlayerInfo playerInfo)
        {
            PlayerInfo = playerInfo;
        }

        public void ClearPlayerInfo()
        {
            PlayerInfo = default;
        }

        // "BACK TO OPTIONS" CROSSES A SCOPE SWAP, so it is state here: the pause or result window raises it
        // and keeps PlayerInfo; the launching screen reopens with those options and consumes both.
        // Session-only.

        /// <summary> Whether the next screen should reopen the launch options of the run that just
        /// ended, seeded from <see cref="PlayerInfo"/>. </summary>
        public bool ReturnToLaunchOptions { get; private set; }

        /// <summary> Asks the screen that launched the run to reopen its options. PlayerInfo must be
        /// left as it is until <see cref="TryTakeLaunchOptions"/> reads it. </summary>
        public void RequestReturnToLaunchOptions() => ReturnToLaunchOptions = true;

        /// <summary> Consumes the request: true, with the options of the run that ended, when one was
        /// made and PlayerInfo still holds them. The request is cleared either way. </summary>
        public bool TryTakeLaunchOptions(out LevelPlayerInfo options)
        {
            options = PlayerInfo;
            var taken = ReturnToLaunchOptions && PlayerInfo.Initialized;
            ReturnToLaunchOptions = false;
            return taken;
        }

        // The round trip's other half: PlayerInfo is what the RUN was launched with, this is what the EDITOR
        // had (captured by EditorService, consumed by EditorEntryPoint). ClearAll leaves it alone: it is
        // handed over.

        /// <summary> The editor's own playback state, held across an Editor -> Game -> Editor round trip. </summary>
        public EditorPlaybackHandoff EditorPlayback { get; private set; }

        public void SetEditorPlayback(EditorPlaybackHandoff handoff)
        {
            EditorPlayback = handoff;
        }

        public void ClearEditorPlayback()
        {
            EditorPlayback = default;
        }

        public Level Level { get; private set; }
        public bool ValidLevel => Level != null;

        public void AssertLevel()
        {
            if (!ValidLevel)
                throw new NullReferenceException($"Level is not selected");
        }

        public void SetLevel(Level level)
        {
            Level = level;
            ResetActiveScope();
        }

        public void ClearLevel()
        {
            Level = null;
            ResetActiveScope();
        }

        // The dictionary editor operations target: Level.Game, or a Prefab's template in Prefab Mode (null
        // ActivePrefabId = Level.Game, at every depth). THIS PAIR IS WHAT "WHICH IDS" MEANS: an ObjectId is
        // unique only in its scope. Repointed at the INNERMOST open template (PREFAB_MODE.md).
        // Resolved on every read, never cached: a snapshot operation (Raw edit, rule fix, their undo) replaces
        // Level.Game and Level.Resources, and a held reference would keep editing the orphaned copy.
        public IObjectScope ActiveObjectScope
        {
            get
            {
                if (ActivePrefabId is not { } id) return Level?.Game;
                return Level?.Resources?.Prefabs != null && Level.Resources.Prefabs.TryGetValue(id, out var live)
                    ? live
                    : _activePrefab;
            }
        }

        public PrefabId? ActivePrefabId { get; private set; }

        private Prefab _activePrefab;

        public void SetActiveScope(Prefab prefab)
        {
            _activePrefab = prefab;
            ActivePrefabId = prefab.PrefabId;
        }

        public void ResetActiveScope()
        {
            _activePrefab = null;
            ActivePrefabId = null;
        }

        public LevelState LevelState;

        public TimeData PlayerTime;

        // WRITTEN BY THE AVATAR, READ BY WHATEVER IS DRAWN WITH IT ([0, 1], overshoot at spawn): published
        // because app-wide consumers (the in-world cursor) cannot name the driving AvatarController. ONE when
        // unwritten: consumers multiply by it, and zero would hide the cursor on avatar-less screens.

        /// <summary> How much of the avatar is on screen right now - 0 while it is away, 1 while it
        /// is whole. </summary>
        public float AvatarPresence = 1f;

        public void AssertAll()
        {
            AssertMeta();
            AssertPlayerInfo();
            AssertLevel();
        }

        public void ClearAll()
        {
            ClearLevel();
            ClearPlayerInfo();
            ClearMeta();
        }

        public bool RootEnabled { get; set; }

        // SESSION-ONLY, and the persisted half is UserSettings.TutorialCompleted. The menu's entry point runs
        // on every return to the menu, and a player who said yes and left the sandbox before finishing
        // still has the flag unset - without this they would be asked again after every level.

        /// <summary> Whether the tutorial offer was already shown this session. </summary>
        public bool TutorialOfferShown { get; set; }

        // A FIRST LAUNCH IS "THERE WAS NO settings.json", read once at boot and kept for the session,
        // rather than a flag in the file: a stored flag would be a new UserSettings member, i.e. a
        // generation bump (root Rule 11), to record something the file's own absence already says.

        /// <summary> True when this session started without a settings file and wrote the defaults. </summary>
        public bool FirstLaunch { get; set; }

        /// <summary> Whether the first-launch Quick Setup was already shown this session. </summary>
        public bool QuickSetupShown { get; set; }

        /// <summary> Set by Quick Setup right before it opens the sandbox: start the tutorial there even
        /// when it was finished before. The sandbox clears it on start. </summary>
        public bool TutorialRequested { get; set; }
    }
}