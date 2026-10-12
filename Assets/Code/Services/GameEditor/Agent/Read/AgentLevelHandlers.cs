using System;
using System.Collections.Generic;
using System.Threading;
using BH.Core.Models;
using BH.Core.Services;
using BH.SDK.Agent;
using BH.SDK.Agent.Messages;
using BH.SDK.Models.Enums.Meta;
using BH.Services.GameEditor.Services;
using BH.Services.GameEditor.Views;
using BH.Services.Root.Models;
using BH.Services.Root.Services;
using BH.Services.Shared;
using BH.Services.Shared.Agent;
using BH.Services.Shared.Progress;
using Cysharp.Threading.Tasks;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using SimpleUITK;
using UniRx;

namespace BH.Services.GameEditor.Agent.Read
{
    // The AI never deletes a level, never writes over another, never publishes. Nothing here takes the busy
    // slot: EditorService's entry points do, and a taken slot makes them return silently.

    /// <summary> <c>level.list</c>, <c>level.open</c>, <c>level.create</c> and <c>level.save</c>: the calls that
    /// swap or write the whole level, through the editor's own entry points. </summary>
    public sealed class AgentLevelHandlers
    {
        private readonly GameData _gameData;
        private readonly EditorService _editor;
        private readonly EditorAgentSession _session;
        private readonly LevelDirtyService _dirty;
        private readonly BusyGateService _busy;
        private readonly LevelsCache _cache;
        private readonly LevelsExplorer _explorer;
        private readonly LevelProtectionService _protection;
        private readonly LocalizationService _localization;
        private readonly ViewManager _views;
        private readonly PlayData _playData;
        private readonly PlayerService _player;

        public AgentLevelHandlers(GameData gameData, EditorService editor, EditorAgentSession session,
            LevelDirtyService dirty, BusyGateService busy, LevelsCache cache, LevelsExplorer explorer,
            LevelProtectionService protection, LocalizationService localization, ViewManager views,
            PlayData playData, PlayerService player)
        {
            _playData = playData;
            _player = player;
            _gameData = gameData;
            _editor = editor;
            _session = session;
            _dirty = dirty;
            _busy = busy;
            _cache = cache;
            _explorer = explorer;
            _protection = protection;
            _localization = localization;
            _views = views;
        }

        public async UniTask<JToken> LevelList(JToken parameters, CancellationToken token)
        {
            var request = AgentRequest.Read<LevelListRequest>(parameters);

            // Fetch only adds, and the browser may never have been opened this session.
            if (!_busy.IsBusy) await _explorer.Fetch(token);

            var rows = new List<(string Name, string Line)>();
            foreach (var info in _cache.List)
            {
                if (info.Meta == null || info.NewerFile) continue;

                var name = _localization.Resolve(info.Meta.LevelName);
                var id = info.Meta.LevelId.value.ToString();
                if (!string.IsNullOrEmpty(request.Filter)
                    && name.IndexOf(request.Filter, StringComparison.OrdinalIgnoreCase) < 0
                    && id.IndexOf(request.Filter, StringComparison.OrdinalIgnoreCase) < 0)
                    continue;

                rows.Add((name, Describe(info, id, name)));
            }

            rows.Sort((a, b) => string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase));

            var lines = new List<string>(rows.Count);
            foreach (var row in rows) lines.Add(row.Line);
            return JObject.FromObject(AgentScope.Stamp(_gameData, _session, AgentPaging.Page(request, lines)));
        }

        public async UniTask<JToken> LevelOpen(JToken parameters, CancellationToken token)
        {
            var request = AgentRequest.Read<LevelOpenRequest>(parameters);
            if (string.IsNullOrWhiteSpace(request.Id))
                throw new AgentException(AgentErrorCode.InvalidParams, "id is required; level_list prints it.");

            if (_gameData.ActivePrefabId != null) throw PrefabMode();
            if (_busy.IsBusy) throw Busy();

            if (!AgentLevelRules.TryFind(_cache.List, request.Id, out var info))
            {
                await _explorer.Fetch(token);
                if (!AgentLevelRules.TryFind(_cache.List, request.Id, out info))
                    throw new AgentException(AgentErrorCode.NotFound, $"There is no level {request.Id}.");
            }

            var refusal = AgentLevelRules.OpenRefusal(info, _explorer.IsWritable(info), IsDirty(),
                info.LevelProtected && !_protection.Has(info.Meta.LevelId));
            if (refusal != null) throw refusal;

            var opened = false;
            using (_editor.LevelOpened.Subscribe(_ => opened = true))
                await _editor.LoadLevelAsync(info, token);

            if (!opened || _editor.LastLoadResult != ProtectedLoadResult.Ok)
                throw new AgentException(AgentErrorCode.Internal,
                    $"The level did not open (load result {_editor.LastLoadResult}, " +
                    $"{(opened ? "opened" : "no open event")}). The editor may now have no level open; " +
                    "check session_status.");

            Opened();
            return JObject.FromObject(OpenResult());
        }

        public async UniTask<JToken> LevelCreate(JToken parameters, CancellationToken token)
        {
            var request = AgentRequest.Read<LevelCreateRequest>(parameters);
            var generated = AgentLevelRules.Build(request);

            if (_gameData.ActivePrefabId != null) throw PrefabMode();
            if (_busy.IsBusy) throw Busy();
            if (IsDirty())
                throw new AgentException(AgentErrorCode.UnsavedChanges,
                    "The open level has unsaved changes and a new level replaces it. Call level_save first.");

            // The Create tab's own choice of format, for both documents.
            var format = _gameData.Settings.GameEditor.Serialization.LevelMode;

            var opened = false;
            using (_editor.LevelOpened.Subscribe(_ => opened = true))
                await _editor.CreateLevelAsync(generated.Level, generated.Meta, format, format, token);

            if (!opened)
                throw new AgentException(AgentErrorCode.Internal,
                    "The level was not created. The editor may now have no level open; check session_status.");

            Opened();
            return JObject.FromObject(OpenResult());
        }

        public async UniTask<JToken> LevelSave(JToken parameters, CancellationToken token)
        {
            if (!_gameData.ValidLevel || !_editor.HasOpenLevel)
                throw new AgentException(AgentErrorCode.NoLevel, "The editor has no level open.");
            if (_busy.IsBusy) throw Busy();

            var saved = false;
            using (_editor.LevelSaved.Subscribe(announced => saved |= announced))
                await _editor.Save(token);

            if (!saved)
                throw new AgentException(AgentErrorCode.Internal, "The save did not complete; the level is not saved.");

            return JObject.FromObject(AgentScope.Stamp(_gameData, _session, new LevelSaveResult { Saved = true }));
        }

        // A load starts playback (PlayerService.InitLevel restarts the level), and playback reads as the
        // author's: left running, it would refuse every capture the AI opened the level for. It has run a
        // frame or more by now, so the playhead goes back to the first.
        private void Opened()
        {
            _playData.playLevel = false;
            _player.SeekFrame(BH.SDK.Rules.FrameRules.MinFrame);
            _views.Hide<EditorSettingsView>();
        }

        private string Describe(LevelMetaInfo info, string id, string name)
        {
            var flags = _explorer.IsWritable(info) ? "writable" : "read-only";
            if (info.LevelProtected) flags += " protected";
            if (info.NewerThanThisBuild) flags += " newer-build";
            if (IsOpen(info)) flags += " open";

            var ai = info.Meta.LevelAiGenerated == AiGeneration.Yes ? " ai" : string.Empty;
            return $"{id} \"{name.Replace('"', '\'')}\" {flags}{ai} source:{_cache.SourceOf(info)}";
        }

        private bool IsOpen(LevelMetaInfo info)
            => _editor.HasOpenLevel && _gameData.MetaInfo.IsValid()
                                    && _gameData.MetaInfo.Meta.LevelId.Equals(info.Meta.LevelId);

        private bool IsDirty() => _gameData.ValidLevel && _dirty.IsDirty;

        private LevelOpenResult OpenResult()
            => AgentScope.Stamp(_gameData, _session, new LevelOpenResult
            {
                LevelId = _gameData.MetaInfo.Meta.LevelId.value.ToString(),
                LevelName = _localization.Resolve(_gameData.MetaInfo.Meta.LevelName),
            });

        private static AgentException Busy()
            => new(AgentErrorCode.Busy, "A save or an export is running; retry in a moment.");

        private static AgentException PrefabMode()
            => new(AgentErrorCode.PrefabMode, AgentHintTexts.Of(AgentHintKey.PrefabMode));
    }
}
