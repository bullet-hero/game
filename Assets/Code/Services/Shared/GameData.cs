using System;
using BH.Core;
using BH.Core.Models;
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
            ResourceContext = ResourceUtils.CreateContext(metaInfo);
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
        // when ActiveObjectScope == Level.Game.
        public IObjectScope ActiveObjectScope { get; private set; }
        public PrefabId? ActivePrefabId { get; private set; }

        // The placement Prefab Mode was entered through, and the scope/counter that actually hosts
        // IT (the level, or an outer prefab if nested) - NOT ActiveObjectScope, which is the
        // template being edited. Lets scope-aware readers (InspectorView) resolve the placement
        // itself correctly, and lets EditorExtensions.Execute redirect an edit targeting the
        // placement's own id to its real host instead of ActiveObjectScope (see
        // IObjectTargetedOperation) - selecting/editing the placement (e.g. via PrefabTimelineView's
        // root row) must work "as if at the level" even while its own content is being edited.
        // Null outside Prefab Mode.
        public PrefabObject ActivePlacement { get; private set; }
        public IObjectScope ActivePlacementHostScope { get; private set; }
        public IObjectIdCounter ActivePlacementHostCounter { get; private set; }

        public void SetActiveScope(Prefab prefab, PrefabObject placement, IObjectScope hostScope, IObjectIdCounter hostCounter)
        {
            ActiveObjectScope = prefab;
            ActivePrefabId = prefab.PrefabId;
            ActivePlacement = placement;
            ActivePlacementHostScope = hostScope;
            ActivePlacementHostCounter = hostCounter;
        }
        public void ResetActiveScope()
        {
            ActiveObjectScope = Level?.Game;
            ActivePrefabId = null;
            ActivePlacement = null;
            ActivePlacementHostScope = null;
            ActivePlacementHostCounter = null;
        }

        // ObjectId is only unique WITHIN its own scope (see ObjectId's own doc comment) - a
        // Prefab template's own counter and the level's own counter both start from the same base
        // value, so a template's inner id can numerically coincide with an unrelated LEVEL object's
        // id. LevelState/LevelFrameState are always keyed by LEVEL (materialized/outer) ids only -
        // never by a template's raw inner ids (see PrefabMaterializer's own doc comment) - so any
        // consumer that looks up a SELECTED id against LevelState/LevelFrameState (selection
        // outlines, hover highlights, ...) MUST translate through this first instead of using the
        // selected id directly, or it risks resolving to a completely unrelated level object that
        // merely happens to share the same numeric id.
        public bool TryResolveFrameId(ObjectId selectedId, out ObjectId frameId)
        {
            if (ActivePrefabId == null || (ActivePlacement != null && selectedId == ActivePlacement.ObjectId))
            {
                frameId = selectedId;
                return true;
            }
            if (ActivePlacement != null && ActivePlacement.ObjectIds.TryGetValue(selectedId, out var outerId))
            {
                frameId = outerId;
                return true;
            }
            frameId = ObjectId.Null;
            return false;
        }

        public LevelState LevelState;
        
        public TimeData PlayerTime;
        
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
    }
}