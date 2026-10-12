using System;
using System.Collections.Generic;
using BH.GameEditor.Agent;
using BH.GameEditor.Services;
using BH.SDK.Agent;
using BH.SDK.Agent.Messages;
using BH.Services.GameEditor.Services;
using BH.Services.Shared.Agent;
using UniRx;
using VContainer.Unity;

namespace BH.Services.GameEditor.Agent
{
    /// <summary> The editor's side of one AI conversation: a revision every edit moves, a session id per
    /// opened level and a bounded log of who changed what. </summary>
    public sealed class EditorAgentSession : IInitializable, IDisposable
    {
        private readonly OperationBuffer _buffer;
        private readonly EditorService _editor;
        private readonly AgentBridgeService _bridge;

        private readonly AgentChangeLog _log = new(AgentRules.ChangeLogCapacity);
        private readonly CompositeDisposable _disposables = new();

        private Func<string> _previousSessionIdSource;
        private OperationNode _lastCurrent;
        private int _aiWriteDepth;

        // Ids of the history nodes the AI made outside a batch (raw edit, rule fix, command, import), so the
        // history shows them as the AI's like the change log does.
        private readonly HashSet<int> _aiNodes = new();

        /// <summary> Moves on every applied edit, undo, redo and history step, and on a level open.
        /// </summary>
        public int Revision { get; private set; }

        /// <summary> A fresh value per opened level; a client holding another one reads a different
        /// level. </summary>
        public string SessionId { get; private set; } = NewSessionId();

        public EditorAgentSession(OperationBuffer buffer, EditorService editor, AgentBridgeService bridge)
        {
            _buffer = buffer;
            _editor = editor;
            _bridge = bridge;
        }

        public void Initialize()
        {
            _lastCurrent = _buffer.Current;

            // BufferUpdated alone: UndoApplied and AnyApplied would count one step twice.
            _buffer.BufferUpdated.Subscribe(_ => OnBufferUpdated()).AddTo(_disposables);
            _editor.LevelOpened.Subscribe(_ => OnLevelOpened()).AddTo(_disposables);

            _previousSessionIdSource = _bridge.SessionIdSource;
            _bridge.SessionIdSource = () => SessionId;
        }

        /// <summary> Marks every buffer update raised before the handle is disposed as the AI's.
        /// </summary>
        public IDisposable BeginAiWrite()
        {
            _aiWriteDepth++;
            return new AiWriteScope(this);
        }

        /// <summary> What changed after <paramref name="revision"/>, oldest first. Truncated is true when the
        /// log no longer reaches back that far. </summary>
        public List<AgentChange> ChangesSince(int revision, out bool truncated)
            => _log.Since(revision, out truncated);

        public void Dispose()
        {
            if (_bridge.SessionIdSource != null) _bridge.SessionIdSource = _previousSessionIdSource;
            _disposables.Dispose();
        }

        private void OnLevelOpened()
        {
            Revision++;
            SessionId = NewSessionId();
            _log.Reset(Revision);
            _lastCurrent = _buffer.Current;
        }

        private void OnBufferUpdated()
        {
            Revision++;

            var current = _buffer.Current;
            var source = _aiWriteDepth > 0 ? AgentChangeSource.Ai : AgentChangeSource.Author;

            // Forward (an edit or a redo): the node now current. Back (an undo): the node left behind.
            if (current != null && current.Parent == _lastCurrent)
            {
                _log.Record(Revision, source, current.NameKey, current.Caption);
                if (source == AgentChangeSource.Ai) _aiNodes.Add(current.Id);
            }
            else if (_lastCurrent != null && _lastCurrent.Parent == current)
                _log.Record(Revision, source, _lastCurrent.NameKey, UndoCaption);
            else
                _log.Record(Revision, source, current?.NameKey, null);

            _lastCurrent = current;
        }

        /// <summary> Whether the AI made <paramref name="node"/>: a batch, or a step it ran in this session.
        /// </summary>
        public bool IsAiNode(OperationNode node)
            => node.NameKey == OpAgentBatch.NameKey || _aiNodes.Contains(node.Id);

        /// <summary> The caption of an entry that took a step back. </summary>
        public const string UndoCaption = "undo";

        private static string NewSessionId() => Guid.NewGuid().ToString("N");

        private sealed class AiWriteScope : IDisposable
        {
            private EditorAgentSession _session;

            public AiWriteScope(EditorAgentSession session) => _session = session;

            public void Dispose()
            {
                if (_session == null) return;
                _session._aiWriteDepth--;
                _session = null;
            }
        }
    }
}
