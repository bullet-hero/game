# CLAUDE.md - `Assets/Code/Services/Shared/Agent`

Read `Assets/Code/Services/Shared/CLAUDE.md` first - it carries the layer's mental model and conventions.
This file is folder-local.

The game's half of the MCP bridge: a loopback TCP listener that an MCP server process (the `BH.MCP` submodule)
connects to. The plan is `Docs/Plans/LEVEL_MCP_PLAN_COMPLETED.md`; the wire contract (method names, error codes,
limits, the endpoint file) is the SDK's `Agent/`, never restated here. **Registered in `RootScope`**, so
one bridge serves every screen; the editor adds its handlers while its scope lives.
The design (transport, queue, revisions, author priority, the server in builds):
`Docs/Architecture/LEVEL_MCP.md`. `AgentServerFiles` owns where the server sits inside a player; the
build step and Copy client config both resolve through it.

## Mental model

- **Sockets on their own threads, everything else on the main thread.** `AgentBridgeService` runs an
  accept thread and one serve thread per client. A request is validated on the serve thread and queued;
  `Tick` runs it, strictly one at a time, and the serve thread waits for the answer before reading the
  next frame. `Tick` also publishes `State`, so `StateChanged` subscribers never run on a socket thread.
- **Handlers are registered, not known.** `AgentHandlerRegistry.Register` returns the registration; the
  LATEST one for a method answers, and disposing it brings the previous back. That is how the editor's
  `session.status` overrides the root one and gives it back when its scope ends.
- **Errors are `AgentException`.** A handler throws it with an `AgentErrorCode`; anything else becomes
  `internal` and is logged. A call that outlives `AgentRules.CallTimeoutSeconds` is cancelled through its
  token and answered `internal`.

## Invariants

- **`Application.persistentDataPath` and `Application.version` are read in `StartListening`**, on the main
  thread, and nowhere else. Socket threads touch no Unity API but `BHLogger`.
- **Never starts on mobile**, whatever the settings say (`Application.isMobilePlatform`).
- **Both socket threads poll, never block** (`Pending()` before accept, `Socket.Poll` before read): under
  IL2CPP a closed socket does not wake a blocked accept or read, so `Stop()` waited out its whole join on
  the main thread (a visible hitch on switching MCP off), and a dropped client could keep the one client slot.
  The throw a `Pending()` makes after `Stop()` is a clean shutdown only while the run's token is cancelled.
- **One client at a time.** A second connection is answered `busy` and closed from the accept thread.
- **The endpoint file is deleted only when it still carries this run's token**, so a second game instance
  that took the file over keeps it. The game's own `instances/<pid>.json` is always deleted.
- **Stop is `StopClients`** (the editor's AI badge): the client is dropped, its call in flight cancelled through
  the per-client token, and every later handshake refused `stopped` until the bridge is switched off (the badge
  hides while stopped, so it offers no Allow). Not stored.
- **`CallFailure` is written off the main thread and published from `Tick`**: a call may finish on a pool
  thread, and the badge subscribing to it is UI.
- **Every call is made in `UiSoundSilence`, and a paced one waits out `OperationDelay` first**
  (`AgentPacing`: writes yes, reads and the transport/playhead never). `Docs/Architecture/LEVEL_MCP.md`.
- **Settings change through `Apply`**, which writes the `mcp` section of `local.json` and restarts the
  listener when `Enabled` or a fixed `Port` changed. `local.json` is not an SDK model: no generation.
  The only caller is `Services.Root`'s `McpSettingsView`; `LocalSettingsService` has no change event.

## Traps

- **`AgentLineFramer` works on bytes**, so a UTF-8 character split across two reads is safe; it rejects a
  line over its limit and stays rejected.
- **`hello` has no handler** and cannot be registered: the bridge answers it itself, on the main thread,
  because `sessionId` is session state. `SessionIdSource` is how the editor names it.
- **A tick runs only while the player loop does.** A stalled Editor stalls the bridge; the server's own
  guard answers `internal` after `AgentRules.CallTimeoutSeconds` plus a margin.
