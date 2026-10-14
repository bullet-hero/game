using System;
using System.Collections.Generic;
using System.Linq;
using BH.Core;
using BH.Core.Services;
using BH.Core.Services.Pools;
using BH.Services.Shared;
using BH.Services.Shared.Avatars;
using BH.Shared.Logging;
using UniRx;

namespace BH.Services.Root.Services
{
    public class InframeAvatarService : IDisposable
    {
        private readonly Dictionary<int, AvatarData> _avatars;
        private readonly Dictionary<int, AvatarSkinState> _skinOverrides = new();
        private int _avatarCounter;

        private readonly AvatarSettings _settings;
        private readonly GameData _gameData;
        private readonly InframeObjectIdPool _inframeObjectIdPool;
        private readonly InframeEffectIdPool _inframeEffectIdPool;
        private readonly LevelStateBuilder _stateBuilder;
        private readonly AvatarSkinService _skins;
        private readonly RegistryManager _registry;
        private readonly IDisposable _skinChanged;

        /// <summary> How many cells the worn skin fills - what every avatar's health counts out of. </summary>
        public int FilledCellCount => _skins.Current.FilledCount;

        public InframeAvatarService(AvatarSettings settings, GameData gameData,
            InframeObjectIdPool inframeObjectIdPool, InframeEffectIdPool inframeEffectIdPool,
            LevelStateBuilder stateBuilder, AvatarSkinService skins, RegistryManager registry)
        {
            _avatars = new Dictionary<int, AvatarData>();
            _settings = settings;
            _gameData = gameData;
            _inframeObjectIdPool = inframeObjectIdPool;
            _inframeEffectIdPool = inframeEffectIdPool;
            _stateBuilder = stateBuilder;
            _skins = skins;
            _registry = registry;
            _skinChanged = skins.Changed.Subscribe(_ => ReskinAll());
        }

        public void Dispose()
        {
            _skinChanged.Dispose();
        }

        public int CreateAvatar()
        {
            var avatarId = unchecked(_avatarCounter++);

            var avatarData = new AvatarData();
            avatarData.TakeIds(_inframeObjectIdPool, _inframeEffectIdPool);
            avatarData.Add(_settings.InitData, _stateBuilder, _gameData.PlayerTime, ref _gameData.LevelState);
            ApplySkin(ref avatarData);

            _avatars.Add(avatarId, avatarData);
            BHLogger.Log<InframeAvatarService>($"Create avatar {avatarId}");
            return avatarId;
        }

        public void DestroyAvatar(int avatarId)
        {
            _skinOverrides.Remove(avatarId);
            if (!_avatars.Remove(avatarId, out var avatarData)) return;

            avatarData.Remove(_stateBuilder, ref _gameData.LevelState);
            avatarData.ReturnIds(_inframeObjectIdPool, _inframeEffectIdPool);
            BHLogger.Log<InframeAvatarService>($"Destroy avatar {avatarId}");
        }

        /// <summary> Dresses <paramref name="avatarData"/> in the worn skin. </summary>
        public void ApplySkin(ref AvatarData avatarData)
            => avatarData.SetSkin(_skins.Current, _registry.ShapeMeshes, ref _gameData.LevelState);

        // Another player's avatar wears what the room says (AvatarIdentity, MULTIPLAYER_PLAN.md section 2):
        // their skin, resolved by the caller, in the colours the room shows them in. The local one never.

        /// <summary> Dresses one avatar as a member of a room: <paramref name="skin"/> (null keeps the worn
        /// one) in <paramref name="look"/>'s colours, ring and alpha. </summary>
        public void SetIdentity(int avatarId, AvatarSkinState? skin, in AvatarIdentityLook look)
        {
            if (!_avatars.TryGetValue(avatarId, out var avatarData)) return;

            var state = skin ?? _skins.Current;
            if (look.Recolored)
            {
                state.colors.Clear();
                foreach (var color in look.Colors)
                    if (state.colors.Length < state.colors.Capacity)
                        state.colors.Add(new Unity.Mathematics.float4(color.R, color.G, color.B, color.A));
                if (state.colors.Length > 0) state.colorBackground = state.colors[0];
            }

            if (look.IsLocal && skin == null) _skinOverrides.Remove(avatarId);
            else _skinOverrides[avatarId] = state;

            avatarData.SetSkin(state, _registry.ShapeMeshes, ref _gameData.LevelState);
            avatarData.SetIdentity(look.IsLocal ? default : look.Ring, look.Alpha);
            SetAvatar(avatarId, avatarData);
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

        private void ReskinAll()
        {
            foreach (var avatarId in _avatars.Keys.ToList())
            {
                if (_skinOverrides.ContainsKey(avatarId)) continue;

                var avatarData = GetAvatar(avatarId);
                ApplySkin(ref avatarData);
                SetAvatar(avatarId, avatarData);
            }
        }
    }
}