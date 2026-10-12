using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using BH.SDK;
using BH.SDK.Agent;
using BH.SDK.Agent.Messages;
using BH.SDK.Versions;
using BH.Services.Shared.Audio;
using BH.Services.Shared.Storage;
using BH.Shared.Logging;
using Cysharp.Threading.Tasks;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UniRx;
using VContainer.Unity;
using Application = UnityEngine.Application;

namespace BH.Services.Shared.Agent
{
    /// <summary> What the bridge is doing right now. </summary>
    public enum AgentBridgeState
    {
        /// <summary> Not listening. </summary>
        Off,

        /// <summary> Listening, nobody connected. </summary>
        Listening,

        /// <summary> A client passed the handshake. </summary>
        Connected,
    }

    // Sockets live on their own threads; every request runs on the main thread, one at a time, from
    // Tick. State is published from Tick too, so subscribers never run on a socket thread.

    /// <summary> The MCP bridge: a loopback TCP listener that hands JSON-RPC requests to
    /// <see cref="AgentHandlerRegistry"/> on the main thread. Never starts on mobile. </summary>
    public sealed class AgentBridgeService : IStartable, ITickable, IDisposable
    {
        private readonly LocalSettingsService _local;
        private readonly AgentHandlerRegistry _registry;
        private readonly UiSoundSilence _silence;
        private readonly Stopwatch _clock = Stopwatch.StartNew();
        private readonly Subject<AgentBridgeState> _stateChanged = new Subject<AgentBridgeState>();
        private readonly Subject<bool> _stoppedChanged = new Subject<bool>();
        private readonly Subject<string> _callFailureChanged = new Subject<string>();

        private AgentLocalSettings _settings;
        private Run _run;
        private AgentBridgeState _state;
        private bool _inFlight;
        private bool _stopped;
        private string _lastError;
        private string _callFailure;

        // Seconds on _clock when the last paced call ended; negative before the first.
        private double _lastPacedEnd = -1;
        private volatile string _lastCallFailure;

        public AgentBridgeService(LocalSettingsService local, AgentHandlerRegistry registry,
            UiSoundSilence silence)
        {
            _local = local;
            _registry = registry;
            _silence = silence;

            // Read here, not in Start: the settings view initialises first and shows what this holds.
            _settings = AgentLocalSettings.Read(local);
        }

        /// <summary> The state as of the last <see cref="Tick"/>. </summary>
        public AgentBridgeState State => _state;

        /// <summary> Raised on the main thread whenever <see cref="State"/> changes. </summary>
        public IObservable<AgentBridgeState> StateChanged => _stateChanged;

        /// <summary> The stored settings; a copy. </summary>
        public AgentLocalSettings Settings => _settings.Clone();

        /// <summary> Why the last start failed (a port already taken), or null. </summary>
        public string LastError => _lastError;

        /// <summary> The port actually listened on, or 0 when off. </summary>
        public int Port => _run?.Endpoint.Port ?? 0;

        /// <summary> Names the current editor session in the <c>hello</c> answer; empty without a level.
        /// </summary>
        public Func<string> SessionIdSource { get; set; }

        /// <summary> True after the author pressed Stop: every handshake is refused until the bridge is
        /// switched off. Not stored. </summary>
        public bool Stopped => _stopped;

        /// <summary> Raised on the main thread whenever <see cref="Stopped"/> changes. </summary>
        public IObservable<bool> StoppedChanged => _stoppedChanged;

        /// <summary> Why the client's last call ended <c>internal</c> (an exception or a timeout), or null once a
        /// call succeeds again or the client goes. A refusal (stale, busy...) is not a failure. </summary>
        public string CallFailure => _callFailure;

        /// <summary> Raised on the main thread whenever <see cref="CallFailure"/> changes. </summary>
        public IObservable<string> CallFailureChanged => _callFailureChanged;

        public void Start() => Reconfigure();

        /// <summary> Stores <paramref name="value"/> in <c>local.json</c> and starts, stops or restarts the
        /// listener to match it. </summary>
        public void Apply(AgentLocalSettings value)
        {
            _settings = value.Clone();
            _local.Set(AgentLocalSettings.Section, _settings);
            if (!_settings.Enabled) SetStopped(false);
            Reconfigure();
        }

        /// <summary> Disconnects the client, cancels its call in flight and refuses every new handshake with
        /// <see cref="AgentErrorCode.Stopped"/> until the bridge is switched off. Main thread. </summary>
        public void StopClients()
        {
            SetStopped(true);
            _run?.DropClient();
        }

        private void SetStopped(bool stopped)
        {
            if (_run != null) _run.Refusing = stopped;
            if (_stopped == stopped) return;

            _stopped = stopped;
            _stoppedChanged.OnNext(stopped);
        }

        public void Tick()
        {
            var run = _run;

            if (run != null && !_inFlight && run.Queue.TryDequeue(out var call))
            {
                if (call.Abandoned) call.Done.TrySetResult(null);
                else Execute(run, call).Forget();
            }

            var state = run == null ? AgentBridgeState.Off : run.ThreadState;
            if (state != AgentBridgeState.Connected) _lastCallFailure = null;
            PublishCallFailure(_lastCallFailure);

            if (state == _state) return;

            _state = state;
            _stateChanged.OnNext(state);
        }

        // A call may finish off the main thread; its outcome is published from Tick.
        private void PublishCallFailure(string failure)
        {
            if (_callFailure == failure) return;

            _callFailure = failure;
            _callFailureChanged.OnNext(failure);
        }

        public void Dispose()
        {
            StopListening();
            _stateChanged.OnCompleted();
            _stateChanged.Dispose();
            _stoppedChanged.OnCompleted();
            _stoppedChanged.Dispose();
            _callFailureChanged.OnCompleted();
            _callFailureChanged.Dispose();
        }

        private void Reconfigure()
        {
            var wanted = _settings.Enabled && !Application.isMobilePlatform;

            if (_run != null && (!wanted || (_settings.Port != 0 && _settings.Port != _run.Endpoint.Port)))
                StopListening();

            if (wanted && _run == null) StartListening();

            Tick();
        }

        private void StartListening()
        {
            _lastError = null;

            // persistentDataPath and version are main-thread only; both are read here, once.
            var path = AgentEndpoint.PathIn(Application.persistentDataPath);
            var gv = Application.version;
            TcpListener listener = null;

            try
            {
                listener = new TcpListener(IPAddress.Loopback, _settings.Port);
                listener.Start();

                var port = ((IPEndPoint)listener.LocalEndpoint).Port;
                var endpoint = AgentEndpoint.Create(port, Process.GetCurrentProcess().Id, gv);
                endpoint.Write(path);

                // endpoint.json is the default target and the last game to start wins it; this one is ours.
                var instancePath = AgentEndpoint.InstancePath(path, endpoint.Pid);
                endpoint.Write(instancePath);

                _run = new Run(listener, endpoint, path, instancePath) { Refusing = _stopped };
                _run.Begin();
                BHLogger.Log<AgentBridgeService>($"MCP bridge listening on {AgentProtocol.Host}:{port}");
            }
            catch (Exception e)
            {
                _lastError = e.Message;
                BHLogger.LogWarning<AgentBridgeService>($"MCP bridge did not start: {e.Message}");

                try
                {
                    listener?.Stop();
                }
                catch (SocketException)
                {
                }
            }
        }

        private void StopListening()
        {
            var run = _run;
            if (run == null) return;

            _run = null;
            _inFlight = false;
            run.Stop();

            try
            {
                if (AgentEndpoint.TryRead(run.EndpointPath, out var stored, out _) &&
                    stored.Token == run.Endpoint.Token)
                    AgentEndpoint.Delete(run.EndpointPath);

                AgentEndpoint.Delete(run.InstancePath);
            }
            catch (Exception e)
            {
                BHLogger.LogWarning<AgentBridgeService>($"Endpoint file not removed: {e.Message}");
            }
        }

        private async UniTaskVoid Execute(Run run, PendingCall call)
        {
            _inFlight = true;
            AgentResponse response;
            var silence = _silence.Hold();

            try
            {
                response = await Dispatch(run, call);
            }
            catch (Exception e)
            {
                response = Fail(call.Request.Id, ToError(e));
            }
            finally
            {
                ReleaseNextFrame(silence).Forget();
            }

            if (_run == run)
            {
                _inFlight = false;
                _lastCallFailure = response.Error?.Data?.Code == AgentErrorCode.Internal
                    ? response.Error.Message
                    : null;
            }

            call.Done.TrySetResult(response);
        }

        private async UniTask<AgentResponse> Dispatch(Run run, PendingCall call)
        {
            var request = call.Request;
            if (request.Method == AgentProtocol.Methods.Hello) return Ok(request.Id, JToken.FromObject(BuildHello()));

            if (!_registry.TryGet(request.Method, out var handler))
            {
                // The editor registers most methods while its scope lives; it names the session while it does.
                if (SessionIdSource == null)
                {
                    return Fail(request.Id, AgentErrorCode.NoEditor, AgentProtocol.JsonRpcCode.Application,
                        $"{request.Method} needs the level editor, which is not open. Open it with " +
                        "app_navigate \"--editor\", then call again.");
                }

                return Fail(request.Id, new AgentRpcError
                {
                    Code = AgentProtocol.JsonRpcCode.MethodNotFound,
                    Message = $"No such method: {request.Method}.",
                    Data = new AgentErrorData { Code = AgentErrorCode.NotFound },
                });
            }

            using (var timeout = CancellationTokenSource.CreateLinkedTokenSource(run.Cts.Token, call.ClientToken))
            {
                timeout.CancelAfter(TimeSpan.FromSeconds(AgentRules.CallTimeoutSeconds));

                var paced = AgentPacing.IsPaced(request.Method);
                if (paced) await WaitForPace(timeout.Token);

                try
                {
                    var result = await handler(request.Params, timeout.Token)
                        .AttachExternalCancellation(timeout.Token);
                    return Ok(request.Id, result ?? new JObject());
                }
                finally
                {
                    if (paced) Interlocked.Exchange(ref _lastPacedEnd, _clock.Elapsed.TotalSeconds);
                }
            }
        }

        private async UniTask WaitForPace(CancellationToken token)
        {
            var remaining = AgentPacing.Remaining(_settings.OperationDelay, Volatile.Read(ref _lastPacedEnd),
                _clock.Elapsed.TotalSeconds);
            if (remaining > 0)
                await UniTask.Delay(TimeSpan.FromSeconds(remaining), DelayType.Realtime, cancellationToken: token);
        }

        // A frame later, not at once: what a call changed is drawn, and sounds, on the frame after it.
        private static async UniTaskVoid ReleaseNextFrame(IDisposable silence)
        {
            try
            {
                await UniTask.NextFrame();
            }
            finally
            {
                silence.Dispose();
            }
        }

        private HelloResult BuildHello() => new HelloResult
        {
            Protocol = AgentProtocol.Version,
            Gv = Application.version,
            Sv = SdkVersion.Value,
            Mg = ModelGenerations.Current,
            SessionId = SessionIdSource?.Invoke() ?? string.Empty,
        };

        private static AgentRpcError ToError(Exception e)
        {
            switch (e)
            {
                case AgentException agent:
                    return agent.ToRpcError();

                case OperationCanceledException _:
                    return Internal($"The call was cancelled or took longer than {AgentRules.CallTimeoutSeconds} s.");

                default:
                    BHLogger.LogException<AgentBridgeService>(e);
                    return Internal($"{e.GetType().Name}: {e.Message}");
            }
        }

        private static AgentRpcError Internal(string message) => new AgentRpcError
        {
            Code = AgentProtocol.JsonRpcCode.Internal,
            Message = message,
            Data = new AgentErrorData { Code = AgentErrorCode.Internal },
        };

        private static AgentResponse Ok(JToken id, JToken result) => new AgentResponse { Id = id, Result = result };

        private static AgentResponse Fail(JToken id, AgentRpcError error) =>
            new AgentResponse { Id = id, Error = error };

        private static AgentResponse Fail(JToken id, string code, int rpcCode, string message,
            AgentErrorData data = null)
        {
            data = data ?? new AgentErrorData();
            data.Code = code;
            return Fail(id, new AgentRpcError { Code = rpcCode, Message = message, Data = data });
        }

        private sealed class PendingCall
        {
            public readonly AgentRequest Request;
            public readonly CancellationToken ClientToken;

            public readonly TaskCompletionSource<AgentResponse> Done =
                new TaskCompletionSource<AgentResponse>();

            public volatile bool Abandoned;

            public PendingCall(AgentRequest request, CancellationToken clientToken)
            {
                Request = request;
                ClientToken = clientToken;
            }
        }

        // Owns one listening session: both socket threads, the queue and the endpoint. Nothing here
        // touches Unity except BHLogger, which is thread safe.
        private sealed class Run
        {
            private const int HandshakeTimeoutMs = 5000;
            private const int ThreadJoinMs = 2000;
            private const int PollMs = 50;

            private static readonly TimeSpan CallGuard =
                TimeSpan.FromSeconds(AgentRules.CallTimeoutSeconds + 10);

            private readonly TcpListener _listener;
            private readonly object _clientGate = new object();
            private readonly object _writeGate = new object();
            private Thread _acceptThread;
            private TcpClient _client;
            private CancellationTokenSource _clientCts;
            private int _clientActive;
            private volatile AgentBridgeState _threadState = AgentBridgeState.Listening;

            /// <summary> Refuse every handshake with <see cref="AgentErrorCode.Stopped"/>. </summary>
            public volatile bool Refusing;

            public readonly CancellationTokenSource Cts = new CancellationTokenSource();
            public readonly ConcurrentQueue<PendingCall> Queue = new ConcurrentQueue<PendingCall>();
            public readonly AgentEndpoint Endpoint;
            public readonly string EndpointPath;
            public readonly string InstancePath;

            public Run(TcpListener listener, AgentEndpoint endpoint, string endpointPath, string instancePath)
            {
                _listener = listener;
                Endpoint = endpoint;
                EndpointPath = endpointPath;
                InstancePath = instancePath;
            }

            public AgentBridgeState ThreadState => _threadState;

            public void Begin()
            {
                _acceptThread = new Thread(AcceptLoop) { IsBackground = true, Name = "BH.AgentBridge.Accept" };
                _acceptThread.Start();
            }

            public void Stop()
            {
                Cts.Cancel();

                // A Pending() after Stop() throws InvalidOperationException: expected, the loop leaves on it.
                try
                {
                    _listener.Stop();
                }
                catch (SocketException)
                {
                }

                CloseClient();

                // The accept loop polls, so it leaves within PollMs; the timeout only guards a stuck socket.
                _acceptThread?.Join(ThreadJoinMs);

                while (Queue.TryDequeue(out var call)) call.Done.TrySetResult(null);
            }

            /// <summary> Closes the client's socket and cancels its call in flight; the listener stays.
            /// </summary>
            public void DropClient() => CloseClient();

            private void CloseClient()
            {
                lock (_clientGate)
                {
                    _clientCts?.Cancel();

                    try
                    {
                        _client?.Close();
                    }
                    catch (SocketException)
                    {
                    }

                    _client = null;
                }
            }

            // Polls, never blocks in AcceptTcpClient: under IL2CPP a stopped listener does not wake a blocked
            // accept, so Stop() on the main thread would wait out the whole join timeout.
            private void AcceptLoop()
            {
                var token = Cts.Token;

                while (!token.IsCancellationRequested)
                {
                    TcpClient client;

                    try
                    {
                        if (!_listener.Pending())
                        {
                            Thread.Sleep(PollMs);
                            continue;
                        }

                        client = _listener.AcceptTcpClient();
                    }
                    catch (Exception e) when (token.IsCancellationRequested && (e is SocketException ||
                                                  e is InvalidOperationException))
                    {
                        break;
                    }
                    catch (ObjectDisposedException)
                    {
                        break;
                    }
                    catch (Exception e)
                    {
                        BHLogger.LogWarning<AgentBridgeService>($"Accept failed: {e.Message}");
                        Thread.Sleep(200);
                        continue;
                    }

                    if (Interlocked.CompareExchange(ref _clientActive, 1, 0) != 0)
                    {
                        RejectBusy(client);
                        continue;
                    }

                    // Never disposed: a call still running on the main thread may hold a token linked to it.
                    var clientCts = new CancellationTokenSource();

                    lock (_clientGate)
                    {
                        _client = client;
                        _clientCts = clientCts;
                    }

                    new Thread(() => Serve(client, clientCts.Token))
                        { IsBackground = true, Name = "BH.AgentBridge.Client" }.Start();
                }
            }

            private void RejectBusy(TcpClient client)
            {
                try
                {
                    using (client)
                    {
                        Write(client.GetStream(), Fail(null, AgentErrorCode.Busy, AgentProtocol.JsonRpcCode.Application,
                            "Another client is already connected to the game."));
                    }
                }
                catch (Exception e) when (e is IOException || e is SocketException || e is ObjectDisposedException)
                {
                }
            }

            // Reads only what Poll says is there, for the same reason the accept loop polls: a closed
            // socket does not wake a blocked Read, and Stop must free the one client slot.
            private void Serve(TcpClient client, CancellationToken clientToken)
            {
                var token = Cts.Token;

                try
                {
                    using (client)
                    {
                        client.NoDelay = true;

                        var socket = client.Client;
                        var stream = client.GetStream();
                        var framer = new AgentLineFramer();
                        var lines = new List<string>();
                        var buffer = new byte[64 * 1024];
                        var authorised = false;
                        var handshakeDeadline = Environment.TickCount + HandshakeTimeoutMs;

                        while (!token.IsCancellationRequested && !clientToken.IsCancellationRequested)
                        {
                            if (!socket.Poll(PollMs * 1000, SelectMode.SelectRead))
                            {
                                if (!authorised && Environment.TickCount - handshakeDeadline > 0) break;
                                continue;
                            }

                            var read = stream.Read(buffer, 0, buffer.Length);
                            if (read == 0) break;

                            lines.Clear();
                            if (!framer.Push(buffer, 0, read, lines))
                            {
                                Write(stream, Fail(null, AgentErrorCode.InvalidParams,
                                    AgentProtocol.JsonRpcCode.InvalidRequest,
                                    $"A frame is longer than {AgentProtocol.MaxMessageBytes} bytes."));
                                break;
                            }

                            var keep = true;

                            foreach (var line in lines)
                            {
                                keep = HandleLine(line, stream, ref authorised, token, clientToken);
                                if (!keep) break;
                            }

                            if (!keep) break;
                        }
                    }
                }
                catch (Exception e) when (e is IOException || e is SocketException || e is ObjectDisposedException
                                          || e is OperationCanceledException)
                {
                    // The peer went away, the handshake timed out or the bridge is stopping.
                }
                catch (Exception e)
                {
                    BHLogger.LogException<AgentBridgeService>(e);
                }
                finally
                {
                    lock (_clientGate)
                    {
                        _client = null;
                        _clientCts = null;
                    }

                    Interlocked.Exchange(ref _clientActive, 0);
                    if (!token.IsCancellationRequested) _threadState = AgentBridgeState.Listening;
                }
            }

            private bool HandleLine(string line, NetworkStream stream, ref bool authorised, CancellationToken token,
                CancellationToken clientToken)
            {
                AgentRequest request;

                try
                {
                    request = JsonConvert.DeserializeObject<AgentRequest>(line);
                }
                catch (JsonException)
                {
                    request = null;
                }

                if (request == null || string.IsNullOrEmpty(request.Method))
                {
                    Write(stream, Fail(request?.Id, AgentErrorCode.InvalidParams,
                        AgentProtocol.JsonRpcCode.InvalidRequest, "The frame is not a JSON-RPC request."));
                    return authorised;
                }

                if (!authorised)
                {
                    var refusal = CheckHello(request);

                    if (refusal != null)
                    {
                        Write(stream, refusal);
                        return false;
                    }

                    authorised = true;
                    _threadState = AgentBridgeState.Connected;
                }

                var call = new PendingCall(request, clientToken);
                Queue.Enqueue(call);

                AgentResponse response;

                try
                {
                    response = call.Done.Task.Wait((int)CallGuard.TotalMilliseconds, token)
                        ? call.Done.Task.Result
                        : null;
                }
                catch (OperationCanceledException)
                {
                    return false;
                }

                if (response == null)
                {
                    call.Abandoned = true;
                    if (token.IsCancellationRequested) return false;

                    response = Fail(request.Id, AgentErrorCode.Internal, AgentProtocol.JsonRpcCode.Internal,
                        "The game did not answer in time.");
                }

                Write(stream, response);
                return true;
            }

            private AgentResponse CheckHello(AgentRequest request)
            {
                if (request.Method != AgentProtocol.Methods.Hello)
                {
                    return Fail(request.Id, AgentErrorCode.InvalidParams, AgentProtocol.JsonRpcCode.InvalidRequest,
                        "The first request must be hello.");
                }

                HelloRequest hello;

                try
                {
                    hello = request.Params?.ToObject<HelloRequest>();
                }
                catch (JsonException)
                {
                    hello = null;
                }

                if (hello == null || !TokenMatches(hello.Token))
                {
                    return Fail(request.Id, AgentErrorCode.BadToken, AgentProtocol.JsonRpcCode.Application,
                        "The token does not match the game's endpoint file.");
                }

                if (hello.Protocol != AgentProtocol.Version)
                {
                    return Fail(request.Id, AgentErrorCode.ProtocolMismatch, AgentProtocol.JsonRpcCode.Application,
                        $"The game speaks protocol {AgentProtocol.Version}, the client {hello.Protocol}.",
                        new AgentErrorData
                        {
                            ServerProtocol = AgentProtocol.Version,
                            ClientProtocol = hello.Protocol,
                        });
                }

                if (Refusing)
                {
                    return Fail(request.Id, AgentErrorCode.Stopped, AgentProtocol.JsonRpcCode.Application,
                        "The author pressed Stop in the editor. Ask them to switch MCP off and on in Settings > " +
                        "Game Editor before connecting again.");
                }

                return null;
            }

            private bool TokenMatches(string token)
            {
                if (token == null || token.Length != Endpoint.Token.Length) return false;

                return CryptographicOperations.FixedTimeEquals(Encoding.ASCII.GetBytes(token),
                    Encoding.ASCII.GetBytes(Endpoint.Token));
            }

            private void Write(NetworkStream stream, AgentResponse response)
            {
                var bytes = Encoding.UTF8.GetBytes(JsonConvert.SerializeObject(response) +
                                                   AgentProtocol.LineTerminator);

                lock (_writeGate)
                {
                    stream.Write(bytes, 0, bytes.Length);
                    stream.Flush();
                }
            }
        }
    }
}