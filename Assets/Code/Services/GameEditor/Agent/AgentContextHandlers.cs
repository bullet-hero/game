using System;
using System.IO;
using System.Threading;
using BH.GameEditor;
using BH.SDK.Agent;
using BH.SDK.Agent.Messages;
using BH.SDK.Models;
using BH.Services.GameEditor.Agent.Read;
using BH.Services.Root.Services;
using BH.Services.Shared;
using BH.Services.Shared.Agent;
using BH.Services.Shared.Progress;
using Cysharp.Threading.Tasks;
using Newtonsoft.Json.Linq;
using AgentRequest = BH.Services.GameEditor.Agent.Read.AgentRequest;

namespace BH.Services.GameEditor.Agent
{
    // The handler's own write (not an EditorService method), so it takes the busy slot itself. Prefab Mode is
    // no refusal: the folder belongs to the level whichever scope the author edits.

    /// <summary> <c>context.list</c>, <c>context.read</c>, <c>context.write</c>: the open level's <c>ai/</c>
    /// folder, written straight to disk and never through the history. </summary>
    public sealed class AgentContextHandlers
    {
        private readonly GameData _gameData;
        private readonly LevelEditor _editor;
        private readonly EditorAgentSession _session;
        private readonly BusyGateService _busy;
        private readonly LevelsExplorer _explorer;
        private readonly AiContextFolder _folder;

        public AgentContextHandlers(GameData gameData, LevelEditor editor, EditorAgentSession session,
            BusyGateService busy, LevelsExplorer explorer, AiContextFolder folder)
        {
            _gameData = gameData;
            _editor = editor;
            _session = session;
            _busy = busy;
            _explorer = explorer;
            _folder = folder;
        }

        public UniTask<JToken> List(JToken parameters, CancellationToken token)
        {
            var levelFolder = OpenLevelFolder();
            var result = new ContextListResult
            {
                Exists = AiContextFolder.Exists(levelFolder),
                Share = AiContextFolder.ReadShare(levelFolder),
                Writable = levelFolder != null && _explorer.IsWritable(_gameData.MetaInfo),
                MaxFileBytes = AgentRules.MaxContextFileBytes,
                MaxFolderBytes = AgentRules.MaxContextFolderBytes,
            };

            foreach (var file in AiContextFolder.ListFiles(levelFolder))
            {
                result.TotalBytes += file.Value;
                if (file.Key == FileNames.AiManifestFile) continue;

                result.Files.Add(new ContextFileEntry { Name = file.Key, Bytes = file.Value });
            }

            if (result.Files.Count == 0) result.Hints = AgentHintTexts.Build(new[] { AgentHintKey.ContextMissing });
            return UniTask.FromResult<JToken>(JObject.FromObject(AgentScope.Stamp(_gameData, _session, result)));
        }

        public UniTask<JToken> Read(JToken parameters, CancellationToken token)
        {
            var request = AgentRequest.Read<ContextReadRequest>(parameters);
            var levelFolder = OpenLevelFolder();
            var name = FileOf(request.File);

            var text = AiContextFolder.ReadText(levelFolder, name);
            var result = new ContextReadResult
            {
                File = name,
                Exists = text != null,
                Content = text ?? string.Empty,
                Bytes = text == null ? 0 : new FileInfo(Path.Combine(AiContextFolder.DirectoryOf(levelFolder), name)).Length,
            };

            if (text == null) result.Hints = AgentHintTexts.Build(new[] { AgentHintKey.ContextMissing });
            return UniTask.FromResult<JToken>(JObject.FromObject(AgentScope.Stamp(_gameData, _session, result)));
        }

        public UniTask<JToken> Write(JToken parameters, CancellationToken token)
        {
            var request = AgentRequest.Read<ContextWriteRequest>(parameters);
            var levelFolder = OpenLevelFolder();
            if (levelFolder == null)
                throw new AgentException(AgentErrorCode.Forbidden,
                    "The open level has no folder on disk to keep its context in.");

            if (!_explorer.IsWritable(_gameData.MetaInfo))
                throw new AgentException(AgentErrorCode.Forbidden,
                    "The open level is read-only (shipped or subscribed); its context cannot be written. " +
                    "The author can make an editable copy.");

            if (_editor.IsLocked)
                throw new AgentException(AgentErrorCode.Locked, "The editor is read-only right now.");

            var name = FileOf(request.File);
            CheckRequest(request, name);

            if (!_busy.TryEnter(out var slot))
                throw new AgentException(AgentErrorCode.Busy, "A save or an export is running; retry in a moment.");

            AiContextWrite written;
            using (slot)
            {
                var text = request.AppendSection == null
                    ? request.Content
                    : AiContextDocument.AppendSection(Existing(levelFolder, name), request.AppendSection.Heading,
                        request.AppendSection.Text);
                written = AiContextFolder.Write(levelFolder, name, text);
            }

            _folder.NotifyChanged();

            var result = new ContextWriteResult
            {
                File = name,
                Bytes = written.Bytes,
                Created = written.Created,
                FolderCreated = written.FolderCreated,
                Hints = AgentHintTexts.Build(new[] { AgentHintKey.ContextNotUndoable }),
            };
            return UniTask.FromResult<JToken>(JObject.FromObject(AgentScope.Stamp(_gameData, _session, result)));
        }

        // The level's own folder; null for a level with none (a shipped one), which reads as an empty ai/.
        private string OpenLevelFolder()
        {
            if (!_gameData.ValidLevel || _gameData.MetaInfo.Meta == null)
                throw new AgentException(AgentErrorCode.NoLevel, "The editor has no level open.");

            var directory = _gameData.MetaInfo.LevelDirectory;
            return directory != null && Directory.Exists(directory.FullName) ? directory.FullName : null;
        }

        private static string FileOf(string file)
            => string.IsNullOrWhiteSpace(file) ? FileNames.AiContextFile : file.Trim();

        private static void CheckRequest(ContextWriteRequest request, string name)
        {
            var hasContent = request.Content != null;
            var hasSection = request.AppendSection != null;
            if (hasContent == hasSection)
                throw new AgentException(AgentErrorCode.InvalidParams,
                    "Give exactly one of content (the whole file) or heading with text (appended under that " +
                    "heading).");

            if (!hasSection)
            {
                CheckJson(request.Content, name);
                return;
            }

            if (!string.Equals(Path.GetExtension(name), ".md", StringComparison.Ordinal))
                throw new AgentException(AgentErrorCode.InvalidParams,
                    $"heading and text append a markdown section; {name} is not a .md file. Send content instead.");

            if (AiContextDocument.NormalizeHeading(request.AppendSection.Heading).Length == 0)
                throw new AgentException(AgentErrorCode.InvalidParams, "heading is empty.");

            if (string.IsNullOrWhiteSpace(request.AppendSection.Text))
                throw new AgentException(AgentErrorCode.InvalidParams, "text is empty.");
        }

        // A .json the next session cannot parse is worse than no file: refused here, with the parser's reason.
        private static void CheckJson(string content, string name)
        {
            if (!string.Equals(Path.GetExtension(name), ".json", StringComparison.Ordinal)) return;

            try
            {
                JToken.Parse(content);
            }
            catch (Newtonsoft.Json.JsonReaderException exception)
            {
                throw new AgentException(AgentErrorCode.InvalidParams, $"{name} is not valid JSON: {exception.Message}");
            }
        }

        // A CONTEXT.md that does not exist yet grows from the skeleton, so its sections keep their order.
        private static string Existing(string levelFolder, string name)
            => AiContextFolder.ReadText(levelFolder, name)
               ?? (name == FileNames.AiContextFile ? AiContextDocument.Skeleton : string.Empty);
    }
}
