using System;
using BH.Player.Models;
using BH.SDK.Models;
using Core.Models;
using Core.Utils;

namespace BH.Services.Shared
{
    public class GameData
    {
        public UserSettings Settings { get; private set; }

        public void AssertSettings()
        {
            if (Settings == null)
                throw new NullReferenceException($"Settings is null");
        }
        public void SetSettings(UserSettings settings)
        {
            Settings = settings;
        }
        public void ClearSettings()
        {
            Settings = null;
        }
        
        public LevelInfo LevelInfo { get; private set; }
        public ResourceContext ResourceContext { get; private set; }

        public void AssertMeta()
        {
            if (LevelInfo.IsNotValid())
                throw new NullReferenceException($"LevelInfo is not valid");
            if (ResourceContext.IsNotValid())
                throw new NullReferenceException($"ResourceContext is not valid");
        }
        public void SetMeta(LevelInfo levelInfo)
        {
            LevelInfo = levelInfo;
            ResourceContext = ResourceUtils.CreateContext(levelInfo);
        }
        public void ClearMeta()
        {
            ResourceContext = default;
            LevelInfo = default;
        }
        
        public LevelPlayerInfo LevelPlayerInfo { get; private set; }
        
        public void AssertPlayerInfo()
        {
            if (!LevelPlayerInfo.Initialized)
                throw new NullReferenceException($"Player Info is not initialized");
        }
        public void SetPlayerInfo(LevelPlayerInfo playerInfo)
        {
            LevelPlayerInfo = playerInfo;
        }
        public void ClearPlayerInfo()
        {
            LevelPlayerInfo = default;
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