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
        // AvatarData is a STRUCT, so this hands out a COPY - and it holds per-avatar bookkeeping that
        // has to survive between frames: _moveCurveScales/_dashCurveScales, the "what did I last
        // write the scale curves with" guard. Anything that mutates the avatar must therefore store
        // it back through SetAvatar, or the guard is written into a temporary and thrown away. That
        // is what happened: every frame compared the avatar's real scale against the never-updated
        // initial one, decided the curves had changed, rebuilt them and bumped the effect's
        // StateVersion - so EffectsProvider Reinited and replayed the graph at frame rate, and the
        // move trail could never live longer than one frame's worth of simulation.
        //
        // A ref-returning getter would make the round trip unnecessary, but the dictionary API for
        // that (CollectionsMarshal.GetValueRefOrNullRef) is not in Unity's .NET profile.

        /// <summary> A COPY of the stored avatar - store it back with SetAvatar after mutating it.
        /// </summary>
        public AvatarData GetAvatar(int avatarId) => _avatars[avatarId];

        /// <summary> Writes an avatar's own state back, so its per-frame bookkeeping survives the
        /// copy GetAvatar handed out. </summary>
        public void SetAvatar(int avatarId, in AvatarData avatarData) => _avatars[avatarId] = avatarData;
    }
}