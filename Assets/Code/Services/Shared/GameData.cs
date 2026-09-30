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

        // A SESSION-WIDE ANSWER, SPLICED IN AT SetMeta rather than carried per resource, exactly as
        // TextureSettings is: which mode a clip loads under is a property of what this run of the
        // game is FOR, not of any one track. The default is the game's - the editor's scope raises
        // it for its own lifetime and puts it back on Dispose (EditorEntryPoint), the same shape
        // EditorAudioMuteService and EditorPostProcessingService already use for their LevelPlayer
        // flags. Leaving it raised would carry the editor's memory bill into every level played
        // afterwards.
        //
        // It is read at SetMeta, so a screen must raise it before it opens a level - which the
        // editor's scope does, since it starts before anything is loaded into it. The one path that
        // reads a stale answer is the Editor to Game round trip (see IsEditorRoundTrip), which skips
        // the registry reload on purpose: those clips stay decoded until the next real load, and
        // re-loading them to save memory would cost the round trip the very thing it exists for.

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

        // True while a Game session was launched from EditorLevelView's Play button and hasn't
        // been consumed yet (cleared before leaving to Menu/exiting - see GamePauseView/
        // GameResultView) - the signal EditorService/GameEntryPoint/EditorEntryPoint use to skip
        // the redundant disk reload + registry reload/unload on the Editor <-> Game round trip.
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

        // "BACK TO OPTIONS" CROSSES A SCOPE SWAP, so it is state here rather than an argument: the
        // pause or result window raises it and keeps PlayerInfo as the run was launched with, and the
        // screen that launched the run - the menu's level screen, the editor's Play tab - reopens
        // with those same options and consumes both. Session-only, never persisted.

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

        // THE ROUND TRIP'S OTHER HALF. PlayerInfo carries what the RUN was launched with; this
        // carries what the EDITOR had before it - captured by EditorService on the way out and
        // consumed by EditorEntryPoint on the way back, the two crossings that skip InitLevel.
        // Left alone by ClearAll for the same reason PlayerInfo's own pair is explicit: it is
        // handed over, not part of what a level being loaded means.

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

        // Which object dictionary editor operations currently target - Level.Game by default, or a
        // Prefab's own template while Prefab Mode is editing its content (see
        // Services.GameEditor's PrefabModeService/EditorExtensions). ActivePrefabId is null exactly
        // when ActiveObjectScope == Level.Game. Prefab Mode does not track which specific placement
        // it was entered through here any more.
        //
        // THIS PAIR IS WHAT "WHICH IDS" MEANS. An ObjectId is unique only inside its own scope, and
        // Services.GameEditor's SelectionService holds ids of whatever this points at - so a surface
        // that resolves a selected id against LevelState/LevelFrameState has to check ActivePrefabId
        // first, and one that resolves through ActiveObjectScope never does.
        //
        // SESSIONS NEST and this pair does not: PrefabModeService owns the stack of open templates
        // and repoints these two at the INNERMOST one on every push and pop, keeping its own
        // ActivePlacement/ActivePrefab (the top of that stack) for breadcrumb/UI-label purposes.
        // "ActivePrefabId is null exactly when ActiveObjectScope == Level.Game" holds at every
        // depth - it means "no template open", never "no NESTED template open".
        public IObjectScope ActiveObjectScope { get; private set; }
        public PrefabId? ActivePrefabId { get; private set; }

        public void SetActiveScope(Prefab prefab)
        {
            ActiveObjectScope = prefab;
            ActivePrefabId = prefab.PrefabId;
        }

        public void ResetActiveScope()
        {
            ActiveObjectScope = Level?.Game;
            ActivePrefabId = null;
        }

        public LevelState LevelState;

        public TimeData PlayerTime;

        // WRITTEN BY THE AVATAR, READ BY WHATEVER IS DRAWN WITH IT. One number, [0, 1] except for
        // the spawn's brief overshoot: how much of the avatar is currently there. It is published
        // rather than asked for because the things that have to agree with it - the in-world cursor
        // today - are registered app-wide and cannot name whichever AvatarController is driving.
        //
        // ONE, NOT ZERO, WHEN NOBODY HAS WRITTEN IT. Every consumer multiplies by it, so the
        // default has to mean "fully present"; a zeroed field would hide a cursor on every screen
        // that has no avatar at all.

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