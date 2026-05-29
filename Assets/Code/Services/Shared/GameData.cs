using System;
using BH.Core.Models;
using BH.Core.Utils;
using BH.GamePlayer.Models;
using BH.SDK.Models;

namespace BH.Services.Shared
{
    public class GameData
    {
        public UserSettings Settings { get; private set; }
        public event Action<UserSettings> OnSettingsChanged;

        public void AssertSettings()
        {
            if (Settings == null)
                throw new NullReferenceException($"Settings is null");
        }
        public void SetSettings(UserSettings settings)
        {
            Settings = settings;
            SettingsChanged();
        }
        public void SettingsChanged()
        {
            OnSettingsChanged?.Invoke(Settings);
        }
        public void ClearSettings()
        {
            Settings = null;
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
        
        public void AssertLevel()
        {
            if (Level == null)
                throw new NullReferenceException($"Level is not selected");
        }
        public void SetLevel(Level level)
        {
            Level = level;
        }
        public void ClearLevel()
        {
            Level = null;
        }

        public void AssertAll()
        {
            AssertSettings();
            AssertMeta();
            AssertPlayerInfo();
            AssertLevel();
        }
        public void ClearAll()
        {
            ClearSettings();
            ClearLevel();
            ClearPlayerInfo();
            ClearMeta();
        }
        
        public bool RootEnabled { get; set; }
    }
}