using System;
using System.Collections.Generic;
using System.Threading;
using BH.Core.Services;
using BH.GameEditor;
using BH.GameEditor.Services;
using BH.SDK.Agent;
using BH.SDK.Agent.Messages;
using BH.SDK.Models.Primitives;
using BH.SDK.Utils;
using BH.Services.GameEditor.Services;
using BH.Services.GameEditor.Utils;
using BH.Services.Shared;
using BH.Services.Shared.Agent;
using BH.Services.Shared.Progress;
using BH.Shared.Localization;
using Cysharp.Threading.Tasks;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace BH.Services.GameEditor.Agent.Read
{
    /// <summary> <c>session.status</c>, the history calls, <c>changes.since</c> and the author's selection. </summary>
    public sealed class AgentSessionHandlers
    {
        public const string EditorScreen = "editor";

        private readonly GameData _gameData;
        private readonly EditorService _editorService;
        private readonly EditorAgentSession _session;
        private readonly LevelEditor _editor;
        private readonly OperationBuffer _buffer;
        private readonly SelectionService _selection;
        private readonly UserActivityMonitor _activity;
        private readonly BusyGateService _busy;
        private readonly LocalizationService _localization;
        private readonly ILocalizedText _text;

        public AgentSessionHandlers(GameData gameData, EditorService editorService, EditorAgentSession session,
            LevelEditor editor, OperationBuffer buffer, SelectionService selection, UserActivityMonitor activity,
            BusyGateService busy, LocalizationService localization, ILocalizedText text)
        {
            _text = text;
            _gameData = gameData;
            _editorService = editorService;
            _session = session;
            _editor = editor;
            _buffer = buffer;
            _selection = selection;
            _activity = activity;
            _busy = busy;
            _localization = localization;
        }

        public UniTask<JToken> SessionStatus(JToken parameters, CancellationToken token)
        {
            var open = HasLevel();
            var prefabMode = _gameData.ActivePrefabId != null;

            var result = AgentScope.Stamp(_gameData, _session, new SessionStatusResult
            {
                Screen = EditorScreen,
                AuthorBusy = _activity.IsAuthorBusy,
                Rights = new AgentRights
                {
                    Write = open && !_editor.IsLocked && !_activity.IsWriteBlocked,
                    OpenLevels = !prefabMode && !_busy.IsBusy,
                    Save = open && !_busy.IsBusy,
                    PrefabMode = open && !_activity.IsWriteBlocked,
                },
            });

            if (open)
            {
                result.LevelId = _gameData.MetaInfo.Meta.LevelId.value.ToString();
                result.LevelName = _localization.Resolve(_gameData.MetaInfo.Meta.LevelName);
            }

            return Done(result);
        }

        public UniTask<JToken> HistoryGet(JToken parameters, CancellationToken token)
        {
            var request = AgentRequest.Read<HistoryGetRequest>(parameters);
            RequireLevel();

            var lines = AgentHistoryLines.Build(_buffer.Graph, DateTime.Now, _session.IsAiNode, EnglishName);
            return Done(AgentScope.Stamp(_gameData, _session, AgentPaging.Page(request, lines)));
        }

        public UniTask<JToken> HistoryUndo(JToken parameters, CancellationToken token) => Step(parameters, true);

        public UniTask<JToken> HistoryRedo(JToken parameters, CancellationToken token) => Step(parameters, false);

        public UniTask<JToken> ChangesSince(JToken parameters, CancellationToken token)
        {
            var request = AgentRequest.Read<ChangesSinceRequest>(parameters);
            RequireLevel();

            var result = AgentScope.Stamp(_gameData, _session, new ChangesSinceResult());
            result.Changes = _session.ChangesSince(request.Revision, out var truncated);
            foreach (var change in result.Changes) change.Name ??= EnglishName(change.NameKey);
            result.Truncated = truncated;
            return Done(result);
        }

        public UniTask<JToken> SelectionGet(JToken parameters, CancellationToken token)
        {
            RequireLevel();
            return Done(SelectionOf());
        }

        public UniTask<JToken> SelectionSet(JToken parameters, CancellationToken token)
        {
            var request = AgentRequest.Read<SelectionSetRequest>(parameters);
            RequireLevel();

            if (_activity.IsWriteBlocked)
                throw new AgentException(AgentErrorCode.UserBusy,
                    "The author is dragging or scrubbing; retry in a moment.");

            var scope = _gameData.ActiveObjectScope;
            var missing = new List<int>();
            foreach (var id in request.Ids ?? new List<int>())
                if (!scope.TryGetObject(new ObjectId(id), out _))
                    missing.Add(id);

            if (missing.Count > 0)
                throw new AgentException(AgentErrorCode.NotFound,
                    $"No object with id {string.Join(", ", missing)} in this scope; nothing was selected.");

            _selection.DeselectAll();
            foreach (var id in request.Ids ?? new List<int>()) _selection.Select(new ObjectId(id));
            return Done(SelectionOf());
        }

        private UniTask<JToken> Step(JToken parameters, bool undo)
        {
            var request = AgentRequest.Read<HistoryStepRequest>(parameters);

            // The order is the contract, as in the batch runner.
            RequireLevel();
            if (_editor.IsLocked) throw new AgentException(AgentErrorCode.Locked, "The editor is read-only right now.");
            if (_activity.IsWriteBlocked)
                throw new AgentException(AgentErrorCode.UserBusy,
                    "The author is dragging or scrubbing; retry in a moment.");
            if (request.ExpectedRevision.HasValue && request.ExpectedRevision.Value != _session.Revision)
                throw new AgentException(AgentErrorCode.Stale,
                    $"The level is at revision {_session.Revision}, not {request.ExpectedRevision.Value}. " +
                    AgentHintTexts.Of(AgentHintKey.StaleRead),
                    new AgentErrorData { Revision = _session.Revision });

            // An undo names the node it leaves, a redo the node it arrives at.
            var left = _buffer.Graph.Current;
            bool applied;
            using (_session.BeginAiWrite())
                applied = (undo ? _editor.Undo(_gameData) : _editor.Redo(_gameData)) != null;

            var result = new HistoryStepResult { Applied = applied };
            if (applied)
                result.Step = AgentHistoryLines.Describe(undo ? left : _buffer.Graph.Current, _session.IsAiNode,
                    EnglishName);

            return Done(AgentScope.Stamp(_gameData, _session, result));
        }

        // The History tab's own words, in English whatever the author's language; null for an unknown key.
        private string EnglishName(string nameKey)
            => nameKey != null && _text != null && _text.TryGetTemplate(nameKey, "en", out var name)
                                && !string.IsNullOrWhiteSpace(name)
                ? name
                : null;

        private SelectionResult SelectionOf()
        {
            var result = AgentScope.Stamp(_gameData, _session, new SelectionResult());
            foreach (var id in _selection.SelectedIds) result.Ids.Add(id.value);
            result.Ids.Sort();
            return result;
        }

        private bool HasLevel()
            => _editorService.HasOpenLevel && _gameData.ValidLevel && _gameData.MetaInfo.IsValid();

        private void RequireLevel()
        {
            if (!HasLevel()) throw new AgentException(AgentErrorCode.NoLevel, "The editor has no level open.");
        }

        private static UniTask<JToken> Done(AgentResultBase result)
            => UniTask.FromResult<JToken>(JObject.FromObject(result));
    }
}