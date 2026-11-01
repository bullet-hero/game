# AGENTS.md - Assets/Code/Shared/States

Read `Assets/Code/Shared/AGENTS.md` first - it carries the mental model, the folder index and the
layer-wide conventions. This file is folder-local.


## `States/`

A minimal generic FSM, deliberately Unity-`MonoBehaviour`-agnostic (plain C# classes).

- **`IState`** (`Enter`/`Exit`) is the only required contract; **`IStateTickable`**/
  **`IStateFixedTickable`** are opt-in per-state (implement only if a state needs per-frame/
  per-fixed-frame work - the state machine itself doesn't call `Tick`/`FixedTick` automatically,
  the *owner* of the machine is expected to route its own Update/FixedUpdate into
  `CurrentState as IStateTickable`).
- **`State`** - abstract base implementing `IState` with no-op `Enter`/`Exit` and a `StateMachine`
  back-reference (set by `StateMachine.Create<T>`/`Add<T>`, not by the state itself).
- **`StateMachine`** - register states via `Add<TState>()` (creates + registers) or `Add(instance)`,
  transition via `Enter<TState>()`/`TryEnter<TState>()` (the `Try` variant returns `false` instead of
  `Debug.LogError`-ing on an unregistered state or a same-state re-entry attempt). `LogActions`
  (protected, default `false`) opts a subclass into `Debug.Log` transition tracing. Implements
  `IStateMachine` (`States`, `CurrentState`, `CurrentTypeIs<TState>()`/`CurrentTypeIs(Type)`,
  `TryEnter<TState>`/`Enter<TState>`/`ExitCurrent()`) - the abstraction point for DI/mocking a
  consumer that only needs to drive/query a state machine, not construct one.
