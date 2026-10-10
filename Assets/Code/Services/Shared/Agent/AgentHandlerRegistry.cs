using System;
using System.Collections.Generic;
using System.Threading;
using BH.SDK.Agent;
using Cysharp.Threading.Tasks;
using Newtonsoft.Json.Linq;

namespace BH.Services.Shared.Agent
{
    /// <summary> A bridge method's implementation: the request's params in, the result object out. </summary>
    public delegate UniTask<JToken> AgentHandler(JToken parameters, CancellationToken token);

    // The latest registration of a method answers it, and disposing it restores the previous one: the
    // editor's session.status takes over from the root one while the editor scope lives.

    /// <summary> Which handler answers which bridge method. Used on the main thread. </summary>
    public sealed class AgentHandlerRegistry
    {
        private readonly object _gate = new object();
        private readonly Dictionary<string, List<AgentHandler>> _handlers = new Dictionary<string, List<AgentHandler>>();

        /// <summary> Makes <paramref name="handler"/> answer <paramref name="method"/> until disposed.
        /// </summary>
        public IDisposable Register(string method, Func<JToken, CancellationToken, UniTask<JToken>> handler)
        {
            if (string.IsNullOrEmpty(method)) throw new ArgumentException("A method name is required.", nameof(method));
            if (handler == null) throw new ArgumentNullException(nameof(handler));
            if (method == AgentProtocol.Methods.Hello)
                throw new ArgumentException("hello is the handshake and has no handler.", nameof(method));

            var entry = new AgentHandler(handler);

            lock (_gate)
            {
                if (!_handlers.TryGetValue(method, out var list)) _handlers[method] = list = new List<AgentHandler>();
                list.Add(entry);
            }

            return new Registration(this, method, entry);
        }

        /// <summary> The handler currently answering <paramref name="method"/>. </summary>
        public bool TryGet(string method, out AgentHandler handler)
        {
            lock (_gate)
            {
                if (method != null && _handlers.TryGetValue(method, out var list) && list.Count > 0)
                {
                    handler = list[list.Count - 1];
                    return true;
                }
            }

            handler = null;
            return false;
        }

        private void Remove(string method, AgentHandler entry)
        {
            lock (_gate)
            {
                if (!_handlers.TryGetValue(method, out var list)) return;

                list.Remove(entry);
                if (list.Count == 0) _handlers.Remove(method);
            }
        }

        private sealed class Registration : IDisposable
        {
            private readonly AgentHandlerRegistry _owner;
            private readonly string _method;
            private readonly AgentHandler _entry;
            private int _disposed;

            public Registration(AgentHandlerRegistry owner, string method, AgentHandler entry)
            {
                _owner = owner;
                _method = method;
                _entry = entry;
            }

            public void Dispose()
            {
                if (Interlocked.Exchange(ref _disposed, 1) == 0) _owner.Remove(_method, _entry);
            }
        }
    }
}
