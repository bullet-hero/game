using System;
using System.Collections.Generic;
using System.Threading;
using BH.Core.Utils;
using BH.GameEditor;
using BH.SDK.Agent;
using BH.SDK.Agent.Messages;
using BH.SDK.Models.Interfaces;
using BH.SDK.Models.Primitives;
using BH.Services.GameEditor.Agent.Read;
using BH.Services.GameEditor.Services;
using BH.Services.Shared;
using BH.Services.Shared.Agent;
using BH.Services.Shared.Progress;
using BH.Shared.Logging;
using Cysharp.Threading.Tasks;
using Newtonsoft.Json.Linq;

namespace BH.Services.GameEditor.Agent
{
    /// <summary> <c>command.list</c> and <c>command.run</c>: the author's argument-free commands, through
    /// the same registry the palette runs, restricted to <see cref="AgentCommandWhitelist"/>. </summary>
    public sealed class AgentCommandHandlers
    {
        private readonly LevelEditor _editor;
        private readonly GameData _gameData;
        private readonly EditorAgentSession _session;
        private readonly IAgentWriteGate _gate;
        private readonly BusyGateService _busy;
        private readonly EditorCommandRegistry _commands;

        public AgentCommandHandlers(LevelEditor editor, GameData gameData, EditorAgentSession session,
            IAgentWriteGate gate, BusyGateService busy, EditorCommandRegistry commands)
        {
            _editor = editor;
            _gameData = gameData;
            _session = session;
            _gate = gate;
            _busy = busy;
            _commands = commands;
        }

        public UniTask<JToken> List(JToken parameters, CancellationToken token)
        {
            var request = Read.AgentRequest.Read<CommandListRequest>(parameters);

            // No UI labels: they come in the author's language and tell the AI nothing the id does not.
            var lines = new List<string>();
            foreach (var pair in AgentCommandWhitelist.Allowed)
            {
                var state = _commands.TryGet(pair.Key, out var command) && command.CanExecute
                    ? "available"
                    : "unavailable now";
                lines.Add($"{pair.Key} allowed ({state}): {pair.Value}");
            }

            if (request.All == true)
                foreach (var pair in AgentCommandWhitelist.Excluded)
                    lines.Add($"{pair.Key} excluded: {pair.Value}");

            // The note goes after the page, so total counts commands only.
            var result = AgentPaging.Page(request, lines);
            if (request.All != true)
                result.Lines.Add($"({AgentCommandWhitelist.Excluded.Count} more commands are excluded; all: true " +
                                 "lists them with the tool to use instead)");
            AgentScope.Stamp(_gameData, _session, result);
            return UniTask.FromResult<JToken>(JObject.FromObject(result));
        }

        public UniTask<JToken> Run(JToken parameters, CancellationToken token)
        {
            var request = Read.AgentRequest.Read<CommandRunRequest>(parameters);
            if (string.IsNullOrWhiteSpace(request.Id))
                throw new AgentException(AgentErrorCode.InvalidParams, "id is required; command_list prints it.");

            if (!AgentCommandWhitelist.IsAllowed(request.Id))
            {
                var reason = AgentCommandWhitelist.ReasonExcluded(request.Id);
                if (reason == null)
                    throw new AgentException(AgentErrorCode.NotFound,
                        $"There is no command {request.Id}; command_list prints them.");

                throw new AgentException(AgentErrorCode.Forbidden,
                    $"{request.Id} is not available to the AI. {reason}");
            }

            AgentWriteGuards.Check(_gameData, _editor, _gate, _session, request.ExpectedRevision);
            AgentWriteGuards.RefuseWhenBusy(_busy);

            if (!_commands.TryGet(request.Id, out var command))
                throw new AgentException(AgentErrorCode.NotFound,
                    $"{request.Id} is not registered right now; the editor screen has to be open.");

            if (!command.CanExecute)
                throw new AgentException(AgentErrorCode.Refused,
                    $"{request.Id} is not available right now (for Duplicate: nothing is selected).",
                    new AgentErrorData { Reason = "unavailable" });

            var before = _session.Revision;
            var scope = _gameData.ActiveObjectScope;
            var existed = new HashSet<ObjectId>(scope.Objects.Keys);
            try
            {
                using (_session.BeginAiWrite()) _commands.Execute(request.Id);
            }
            catch (Exception exception)
            {
                BHLogger.LogError<AgentCommandHandlers>($"command.run {request.Id} failed: {exception}");
                throw new AgentException(AgentErrorCode.Internal, $"{exception.GetType().Name}: {exception.Message}");
            }

            var result = new CommandRunResult { Id = request.Id, Changed = _session.Revision != before };
            Report(scope, existed, result);
            AgentScope.Stamp(_gameData, _session, result);
            return UniTask.FromResult<JToken>(JObject.FromObject(result));
        }

        // A command answers with no ids of its own, so what it made is read off the scope.
        private static void Report(IObjectScope scope, HashSet<ObjectId> existed, CommandRunResult result)
        {
            var cache = new Dictionary<ObjectId, FrameSpan>();
            foreach (var id in scope.Objects.Keys)
            {
                if (existed.Contains(id)) continue;

                (result.Created ??= new List<int>()).Add(id.value);
                if (FrameSpanFitMath.TryResolve(scope, id, cache, out _)) continue;

                (result.Warnings ??= new List<string>()).Add(
                    $"#{id.value} never plays: its parent's span leaves none of its frames " +
                    "(object_explain says why).");
            }

            result.Created?.Sort();
        }
    }
}