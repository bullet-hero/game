using System.Collections.Generic;
using System.Linq;
using System.Threading;
using BH.GameEditor;
using BH.SDK.Agent;
using BH.SDK.Agent.Messages;
using BH.SDK.Models;
using BH.SDK.Rules;
using BH.SDK.Validations;
using BH.Services.GameEditor.Agent.Read;
using BH.Services.GameEditor.Models;
using BH.Services.GameEditor.Services;
using BH.Services.Shared;
using BH.Services.Shared.Agent;
using BH.Services.Shared.Progress;
using BH.Shared.Logging;
using Cysharp.Threading.Tasks;
using Newtonsoft.Json.Linq;

namespace BH.Services.GameEditor.Agent
{
    // The repair is the Rules tab's own session (LevelRulesService): analyze a draft, fix, one OpLevelFixRules.
    // That op swaps the whole level and meta, so the AI flag cannot ride in it.

    /// <summary> <c>validate</c> and <c>validate.fix</c> over the open level and its metadata. </summary>
    public sealed class AgentValidateHandlers
    {
        private const int MaxListed = 50;

        private readonly ValidationFacade _facade = new();

        private readonly LevelEditor _editor;
        private readonly GameData _gameData;
        private readonly EditorAgentSession _session;
        private readonly IAgentWriteGate _gate;
        private readonly BusyGateService _busy;
        private readonly LevelRulesService _rules;

        public AgentValidateHandlers(LevelEditor editor, GameData gameData, EditorAgentSession session,
            IAgentWriteGate gate, BusyGateService busy, LevelRulesService rules)
        {
            _editor = editor;
            _gameData = gameData;
            _session = session;
            _gate = gate;
            _busy = busy;
            _rules = rules;
        }

        /// <summary> Every finding of a level and its metadata, off a copy so the author keeps editing. </summary>
        public async UniTask<List<AgentFinding>> Analyze(Level level, LevelMeta meta, CancellationToken token)
        {
            return await UniTask.RunOnThreadPool(() => Analyze(level.Copy(), meta.Copy()),
                cancellationToken: token);
        }

        /// <summary> Every finding of the two models as they stand; the caller owns them exclusively. </summary>
        public List<AgentFinding> Analyze(Level level, LevelMeta meta)
            => AgentValidationLines.Collect(_facade.Validate(level), _facade.Validate(meta));

        public async UniTask<JToken> Validate(JToken parameters, CancellationToken token)
        {
            var request = Read.AgentRequest.Read<AgentPagedRequest>(parameters);
            if (!_gameData.ValidLevel || _gameData.MetaInfo.Meta == null)
                throw new AgentException(AgentErrorCode.NoLevel, "The editor has no level open.");

            var revision = _session.Revision;
            var findings = await Analyze(_gameData.Level, _gameData.MetaInfo.Meta, token);

            var page = AgentPaging.Page(request, findings.Select(finding => finding.Line).ToList());
            var result = new ValidateResult
            {
                Total = page.Total,
                Offset = page.Offset,
                Lines = page.Lines,
                Errors = findings.Count(finding => finding.Group == RuleGroup.Error),
                Warnings = findings.Count(finding => finding.Group == RuleGroup.Warning),
                Advice = findings.Count(finding => finding.Group == RuleGroup.Advice),
            };
            AgentScope.Stamp(_gameData, _session, result);
            result.Revision = revision;
            return JObject.FromObject(result);
        }

        public UniTask<JToken> ValidateFix(JToken parameters, CancellationToken token)
        {
            var request = Read.AgentRequest.Read<ValidateFixRequest>(parameters);

            AgentWriteGuards.Check(_gameData, _editor, _gate, _session, request.ExpectedRevision);
            AgentWriteGuards.RefuseInPrefabMode(_gameData);
            AgentWriteGuards.RefuseWhenBusy(_busy);

            if (_rules.CurrentState == LevelRulesService.State.Analyzed)
                throw new AgentException(AgentErrorCode.UserBusy,
                    "The author has an analysis open in the Rules tab; retry once it is closed.");

            var rules = request.Rules?.Where(rule => !string.IsNullOrWhiteSpace(rule)).ToHashSet();

            _rules.Analyze();
            if (_rules.CurrentState != LevelRulesService.State.Analyzed)
                throw new AgentException(AgentErrorCode.Refused, "The Rules analysis could not start.",
                    new AgentErrorData { Reason = "analysis unavailable" });

            var result = new ValidateFixResult();
            var saved = false;
            try
            {
                if (rules == null) _rules.FixAll();
                else
                {
                    var unknown = rules.Where(rule => _rules.Issues.All(entry => entry.NameKey != rule)).ToList();
                    if (unknown.Count > 0)
                        throw new AgentException(AgentErrorCode.InvalidParams,
                            $"{string.Join(", ", unknown)}: no finding of the level has that rule; " +
                            "validate_list names the rules it found.");

                    FixMatching(rules);
                }

                foreach (var fix in _rules.Fixes)
                {
                    if (result.Fixes.Count < MaxListed)
                        result.Fixes.Add($"{fix.NameKey} {fix.Root.ToString().ToLowerInvariant()}:{fix.Path} - " +
                                         $"{fix.ValueBefore} -> {fix.ValueAfter}");
                }

                result.FixedCount = _rules.Fixes.Count;
                result.Remaining = _rules.Issues.Count;

                if (result.FixedCount > 0)
                {
                    var before = _session.Revision;
                    using (_session.BeginAiWrite()) _rules.Save();
                    saved = true;

                    if (_session.Revision == before)
                        throw new AgentException(AgentErrorCode.Refused, "The editor refused the repair.",
                            new AgentErrorData { Reason = "repair refused" });
                }
            }
            catch (AgentException)
            {
                throw;
            }
            catch (System.Exception exception)
            {
                BHLogger.LogError<AgentValidateHandlers>($"validate.fix failed: {exception}");
                throw new AgentException(AgentErrorCode.Internal,
                    $"{exception.GetType().Name}: {exception.Message}");
            }
            finally
            {
                if (!saved) _rules.Discard();
            }

            AgentScope.Stamp(_gameData, _session, result);
            return UniTask.FromResult<JToken>(JObject.FromObject(result));
        }

        // One finding at a time, indexes re-read after each: a repair re-analyzes and the list shifts.
        private void FixMatching(HashSet<string> rules)
        {
            var tried = new HashSet<string>();
            for (var guard = 0; guard < 10000; guard++)
            {
                var index = -1;
                for (var i = 0; i < _rules.Issues.Count; i++)
                {
                    var entry = _rules.Issues[i];
                    if (!entry.CanFix || !rules.Contains(entry.NameKey)) continue;
                    if (!tried.Add(AgentValidationLines.KeyOf(entry.NameKey, entry.Root.ToString(), entry.Path)))
                        continue;

                    index = i;
                    break;
                }

                if (index < 0) return;
                _rules.FixOne(index);
            }
        }
    }
}