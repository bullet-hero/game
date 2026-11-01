# AGENTS.md - Assets/Code/GameEditor/Agent

Read `Assets/Code/GameEditor/AGENTS.md` first - it carries the mental model, the folder index and the layer-wide conventions. This file is folder-local.

The domain half of the AI batch (`Docs/Plans/LEVEL_MCP_PLAN_COMPLETED.md`, `edit_batch`): the composite and the step contract. The verbs themselves live in `Services.GameEditor/Agent/Steps`, because they need `KeyOperationTypes`, which this assembly cannot see.

## Invariants

- **The context carries three ref kinds**: object refs, audio refs and the template a pack made. They share one name space, and a verb that takes the wrong kind is refused naming the right one.
- **Nothing is rented before the first `Redo`.** A step can only `Init` operations whose target exists, and a creation mints its id inside its own `Redo`, so the children cannot exist when `Execute` pins the scope. `OpAgentBatch` copies its own `TargetScope`/`TargetCounter` onto each child before that child runs.
- **All or nothing, then an exact replay.** The first failure (a step that does not validate, a child that reports `WasRefused`) undoes the applied children in reverse, releases them AND the rented-but-unrun ones, clears `Children` (or `OperationPool.Release` releases them twice) and refuses. A child that throws gets the same rollback, then rethrows. Later `Redo`/`Undo` replay `Children` like `OpGroup`.
- **The failure outlives the batch in `AgentStepContext`, not in the operation.** `LevelEditor.Execute` releases a refused operation, and `Reset` clears its fields, so the caller owns the context and reads `FailureIndex`/`FailureReason` from it.
- **A refused batch still consumes object ids.** The counter only climbs; a rollback does not hand ids back.
