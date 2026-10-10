using System;
using System.Collections.Generic;
using BH.Core;
using BH.Core.Services;
using BH.Core.Services.Pools;
using BH.Services.Shared;
using BH.Services.Shared.Avatars;
using BH.Shared.Logging;

namespace BH.Services.Root.Services
{
    public class InframeAvatarService : IDisposable
    {
        private readonly Dictionary<int, AvatarData> _avatars;
        private int _avatarCounter;

        private readonly AvatarSettings _settings;
        private readonly GameData _gameData;
        private readonly InframeObjectIdPool _inframeObjectIdPool;
        private readonly InframeEffectIdPool _inframeEffectIdPool;
        private readonly LevelStateBuilder _stateBuilder;
        
        public InframeAvatarService(AvatarSettings settings, GameData gameData,
            InframeObjectIdPool inframeObjectIdPool, InframeEffectIdPool inframeEffectIdPool,
            LevelStateBuilder stateBuilder)
        {
            _avatars = new Dictionary<int, AvatarData>();
            _settings = settings;
            _gameData = gameData;
            _inframeObjectIdPool = inframeObjectIdPool;
            _inframeEffectIdPool = inframeEffectIdPool;
            _stateBuilder = stateBuilder;
        }
        public void Dispose()
        {
            
        }

        public int CreateAvatar()
        {
            var avatarId = unchecked(_avatarCounter++);
            
            var avatarData = new AvatarData();
            avatarData.TakeIds(_inframeObjectIdPool, _inframeEffectIdPool);
            avatarData.Add(_settings.InitData, _stateBuilder, _gameData.PlayerTime, ref _gameData.LevelState);
            avatarData.SetSkin(_settings.FallbackSkin, ref _gameData.LevelState);
            
            _avatars.Add(avatarId, avatarData);
            BHLogger.Log<InframeAvatarService>($"Create avatar {avatarId}");
            return avatarId;
        }
        public void DestroyAvatar(int avatarId)
        {
            if (!_avatars.Remove(avatarId, out var avatarData)) return;

            avatarData.Remove(_stateBuilder, ref _gameData.LevelState);
            avatarData.ReturnIds(_inframeObjectIdPool, _inframeEffectIdPool);
            BHLogger.Log<InframeAvatarService>($"Destroy avatar {avatarId}");
        }
        // AvatarData is a STRUCT: this hands out a COPY holding per-avatar bookkeeping (_moveCurveScales),
        // so a mutation must go back through SetAvatar, or the guard is lost and the effect Reinits every
        // frame. No ref-returning getter: CollectionsMarshal is not in Unity's .NET profile.

        /// <summary> A COPY of the stored avatar - store it back with SetAvatar after mutating it.
        /// </summary>
        public AvatarData GetAvatar(int avatarId) => _avatars[avatarId];

        /// <summary> Writes an avatar's own state back, so its per-frame bookkeeping survives the
        /// copy GetAvatar handed out. </summary>
        public void SetAvatar(int avatarId, in AvatarData avatarData) => _avatars[avatarId] = avatarData;
    }
}