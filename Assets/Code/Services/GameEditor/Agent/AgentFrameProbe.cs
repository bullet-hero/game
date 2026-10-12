using System;
using BH.Core;
using BH.Core.Models;
using BH.Core.Models.Primitives;
using BH.GamePlayer;
using BH.GamePlayer.Models;
using BH.SDK.Agent;
using BH.SDK.Models.Primitives;
using BH.SDK.Transforms;
using BH.Services.Shared;
using BH.Services.Shared.Agent;
using BH.Shared.Utils;
using Unity.Mathematics;

namespace BH.Services.GameEditor.Agent
{
    // Sound beside the live player only because every Build completes on the main thread and the two never
    // overlap (Docs/Bots/REFLEX_BOT.md section 6). Allocated on first use, freed with the editor scope.

    /// <summary> A second frame build over the editor's <see cref="LevelState"/>, at any frame and without
    /// moving the playhead: what the vision reads look at. A build is reused until the revision moves.
    /// </summary>
    public sealed class AgentFrameProbe : IAgentWorldSpace, IDisposable
    {
        private readonly GameData _gameData;
        private readonly LevelPlayer _player;
        private readonly LevelPlayerSettings _playerSettings;
        private readonly EditorAgentSession _session;

        private LevelFrameStateBuilder _builder;
        private LevelFrameState _frame;
        private bool _allocated;

        private bool _valid;
        private int _builtFrame;
        private int _builtRevision;
        private string _builtSession;

        public AgentFrameProbe(GameData gameData, LevelPlayer player, LevelPlayerSettings playerSettings,
            EditorAgentSession session)
        {
            _gameData = gameData;
            _player = player;
            _playerSettings = playerSettings;
            _session = session;
        }

        /// <summary> The last built frame. Valid only right after <see cref="Build"/>. </summary>
        public ref LevelFrameState Frame => ref _frame;

        /// <summary> The global frame <see cref="Frame"/> holds. </summary>
        public int BuiltFrame => _builtFrame;

        /// <summary> The last build still dropped objects after growing once: the device maximum. </summary>
        public bool Overflowed { get; private set; }

        /// <summary> Builds <paramref name="frame"/> of the open level, or reuses the build already made at
        /// this frame and revision. </summary>
        /// <exception cref="AgentException"> <c>no_level</c> when there is nothing to build. </exception>
        public void Build(int frame)
        {
            if (!_gameData.ValidLevel || !_gameData.LevelState.Initialized)
                throw new AgentException(AgentErrorCode.NoLevel, "The editor has no level open.");

            if (_valid && frame == _builtFrame && _builtRevision == _session.Revision
                && _builtSession == _session.SessionId)
                return;

            BuildAt(ref _gameData.LevelState, frame);
            _valid = true;
            _builtRevision = _session.Revision;
            _builtSession = _session.SessionId;
        }

        /// <summary> Whether <paramref name="effectId"/> names an effect the level plays: its own or a
        /// game-defined preset. </summary>
        public bool HasEffect(EffectId effectId)
            => effectId.IsEnabled() && _gameData.ValidLevel && _gameData.LevelState.Initialized
               && _gameData.LevelState.EffectInstances.States.ContainsKey(effectId);

        /// <summary> Forgets the reusable build; the next <see cref="Build"/> builds anew. </summary>
        public void Invalidate() => _valid = false;

        // Mid-batch: the state already holds the batch's earlier steps, which the revision does not know
        // about yet, so this build is never reused.
        public bool TryWorldToLocal(ref LevelState state, ObjectId id, int globalFrame, float2 world,
            out float2 local, out string error)
        {
            local = default;
            if (!state.Initialized)
            {
                error = "the level is not built, so its frame cannot be probed.";
                return false;
            }

            _valid = false;
            BuildAt(ref state, globalFrame);

            ref var ids = ref _frame.FrameIds;
            if (!ids.Id2Index.TryGetValue(id, out var index))
            {
                error = $"#{id.value} is not in the frame at {globalFrame} (its span or an ancestor's does not " +
                        "play there), so its parent's transform there is unknown.";
                return false;
            }

            var parentIndex = ids.ParentFrameIndexes[index];
            if (parentIndex == FrameIndex.Invalid)
            {
                error = $"the parent of #{id.value} is not in the frame at {globalFrame}.";
                return false;
            }

            var parent = parentIndex == FrameIndex.Camera
                ? _frame.FrameInstances.CameraTransform
                : _frame.FrameInstances.GlobalTransforms[parentIndex];
            var child = _frame.FrameInstances.LocalTransforms[index];

            if (!AgentWorldSpace.TryConvert(parent, child, world, out local))
            {
                error = $"the parent of #{id.value} has a zero scale at frame {globalFrame}; no local position " +
                        "lands on that world point.";
                return false;
            }

            error = null;
            return true;
        }

        public void Dispose()
        {
            if (!_allocated) return;

            _builder.Dispose();
            _frame.Dispose();
            _allocated = false;
            _valid = false;
        }

        private void BuildAt(ref LevelState state, int frame)
        {
            EnsureAllocated();

            var time = FrameUtils.ToTime(frame, state.Settings.Framerate);
            var data = new FrameData(time, frame, false, 1f, _gameData.PlayerTime);
            _builder.Build(ref _frame, ref state, data);

            // As LevelPlayer.Simulate: grow once and build again; what still does not fit is dropped.
            if (_frame.FrameIds.HasOverflow && TryGrow())
                _builder.Build(ref _frame, ref state, data);

            Overflowed = _frame.FrameIds.HasOverflow;
            _builtFrame = frame;
        }

        private void EnsureAllocated()
        {
            if (_allocated) return;

            _builder = new LevelFrameStateBuilder(_playerSettings);
            _frame = new LevelFrameState(_playerSettings.Resolve(_player.Capacities));
            _allocated = true;
        }

        private bool TryGrow()
        {
            ref var ids = ref _frame.FrameIds;
            var required = new FrameCapacities(
                ids.RequiredInstanceCount,
                ids.RequiredShapeOpaqueCount,
                ids.RequiredShapeTransparentCount,
                ids.RequiredEffectInstanceCount,
                ids.RequiredTextInstanceCount,
                ids.RequiredAudioTrackCount);

            var target = _playerSettings.Resolve(FrameCapacities.Scale(required, _playerSettings.GrowthFactor));
            return _frame.EnsureCapacity(target).Any;
        }
    }
}