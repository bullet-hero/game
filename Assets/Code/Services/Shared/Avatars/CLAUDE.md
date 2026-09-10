# CLAUDE.md — Assets/Code/Services/Shared/Avatars

Read `Assets/Code/Services/Shared/CLAUDE.md` first — it carries the mental model, the folder index and the
layer-wide conventions. This file is folder-local.


- **`Avatars/`** — the player-avatar rendering subsystem, moved here from `Services.Game` so both
  `Services.Game` and `Services.GameEditor` (in-editor preview) can share it: `AvatarData` (struct
  holding ~25 `ObjectId`/`EffectId` fields for the avatar's body/eyes/hands/texts;
  `TakeIds`/`ReturnIds`/`Add`/`Remove`/`SetInitData`/`SetSkin`/`SetRun` build/mutate it against
  `LevelStateBuilder`/`LevelState` — the only type here that touches `ObjectId`s/`LevelState`
  directly), `AvatarSettings` (`ScriptableObject`: `InitData`, `FallbackSkin`, `ControllerSettings`,
  `FallbackEmote`, `DefaultRunData` — now a single `RootScope`-level instance shared across screens,
  not registered per-scope), `AvatarController` (pure C# per-frame animation math — blink, squish,
  eyes, hands, emote blending; **the movement itself is the SDK's `AvatarMovement`**, one value this
  class holds and reassigns, and the balance behind it is `AvatarRules` constants rather than fields
  on the settings asset), `AvatarEmote`/`AvatarInitData`/`AvatarRunData`/
  `AvatarShowMask`/`AvatarSkinState` (the plain data models `AvatarController`/`AvatarData` operate
  on — one-time layout, per-frame pose, visibility flags, cosmetics). The generic per-frame lifecycle
  glue (`PlayerService` subscriptions, keybinding wiring) lives in `Services.Root`'s
  `BaseAvatarService`; the live-avatar dictionary lives in `Services.Root`'s `InframeAvatarService`.
  **`AvatarInput` is the whole vocabulary the avatar is steered in**, and it has two shapes, not
  three: either there is a cursor to chase (every `Absolute` and `Relative` mode, on every device) or
  there is a bare direction (every `Direction` mode). The avatar never learns which device is
  driving it, which is what keeps four devices x three modes from arriving at `AvatarController` as
  twelve cases. The chase is deliberate and not a snap — the avatar drives towards `Target` at its
  own move speed and lags behind a fast mouse. It is also **the only thing a bot may produce** (see
  root CLAUDE.md, "Bots").
