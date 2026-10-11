using System.Collections.Generic;
using BH.SDK.Models.Primitives;
using BH.SDK.Utils;
using BH.Services.GameEditor.Services;
using BH.Services.Shared;
using BH.Services.Shared.Agent;

namespace BH.Services.GameEditor.Agent
{
    /// <summary> <see cref="AgentLocalSettings.RevealAiEdits"/>: after an AI write, selects what it created
    /// or changed and pings it - never while the author is busy, and never to an empty selection. </summary>
    public sealed class AgentRevealService
    {
        /// <summary> Objects one reveal selects at most; a large generator run selects its first ones.
        /// </summary>
        public const int MaxRevealed = 512;

        private readonly AgentBridgeService _bridge;
        private readonly UserActivityMonitor _activity;
        private readonly SelectionService _selection;
        private readonly PingSelectionService _ping;
        private readonly GameData _gameData;

        public AgentRevealService(AgentBridgeService bridge, UserActivityMonitor activity, SelectionService selection,
            PingSelectionService ping, GameData gameData)
        {
            _bridge = bridge;
            _activity = activity;
            _selection = selection;
            _ping = ping;
            _gameData = gameData;
        }

        /// <summary> Selects the ids that still exist in the active scope and pings the first. False when the
        /// setting is off, the author is busy, or none of them exists. </summary>
        public bool Reveal(IEnumerable<ObjectId> ids)
        {
            if (ids == null || !_bridge.Settings.RevealAiEdits || _activity.IsAuthorBusy) return false;

            var scope = _gameData.ActiveObjectScope;
            if (!_gameData.ValidLevel || scope == null) return false;

            var found = new List<ObjectId>();
            var seen = new HashSet<ObjectId>();
            foreach (var id in ids)
            {
                if (found.Count >= MaxRevealed) break;
                if (!SelectionService.IsSelectable(id) || !seen.Add(id) || !scope.TryGetObject(id, out _)) continue;
                found.Add(id);
            }

            if (found.Count == 0) return false;

            _selection.DeselectAll();
            foreach (var id in found) _selection.Select(id);
            _ping.Ping();
            return true;
        }
    }
}
