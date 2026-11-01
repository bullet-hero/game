# AGENTS.md - Assets/Code/Services/Shared/ViewsUnmanaged

Read `Assets/Code/Services/Shared/AGENTS.md` first - it carries the mental model, the folder index and the
layer-wide conventions. This file is folder-local.


- **`ViewsUnmanaged/DangerousActionView.cs`** - the generic "are you sure", moved down with it and
  for the same reason: from `EditorScreen.uxml` it was unreachable from the two settings screens
  drawn over that one, which is why `LevelBackupsView` and the Raw tab each grew a confirm of their
  own. **`ViewsUnmanaged/LevelDeleteView.cs`** is the one that is NOT generic - deleting a level
  comes back with three facts (confirmed, take the statistics, take the backups), so it takes
  `CopyLevelView`'s `AskAsync` shape instead. It is the only delete window in the game: both
  browsers and the editor's Dangerous Zone open it.

- **`ViewsUnmanaged/LoadingImageView.cs`** - the three-dot pulsing loading indicator (`ITickable`,
  drives per-circle `opacity` via `BHMath.PingPong01` with a phase offset per dot). Used by both
  `Services.Menu` (`LevelsView`), `Services.GameEditor` (`EditorLevelsView`) and `Services.Root`
  (`LoadingScreenView`) - any future level-list
  screen that needs a loading state should reuse this rather than re-implementing the pulse.

- **`ViewsUnmanaged/LevelPassphraseView.cs`** - one prompt, two screens, constructed by hand for
  the reason `LoadingImageView` is (both level browsers live in different assemblies with different
  scopes). **It is raised BEFORE the scope switch**, which is the whole design: the passphrase is
  cached first, so by the time the game or the editor loads, nothing downstream knows the level was
  protected. The level card stays visible behind it - `metadata.json` is never encrypted, so
  blacking the level out would hide information the screen already has.

- **`ViewsUnmanaged/PlayerLifeOptionsView.cs`** / **`PlayerSpeedOptionsView.cs`** - paired
  slider+preset-toggle-group controls for picking life count (0/1/3/5-or-custom) and playback speed
  (0.5/1.0/2.0-or-custom) before starting a level. Both follow the same shape: options group and
  slider are kept in sync in both directions (`OptionsChanged`/`SliderChanged`), and any value outside
  the fixed presets falls into a `default:`/custom bucket highlighted in the last toggle option. Consumed
  by `Services.Menu`'s `LevelView` (level-detail screen) and `Services.GameEditor`'s
  `EditorLevelView`; if `Services.Game` ever needs the same "choose lives/speed" control, reuse these rather than duplicating
  the sync logic.

Why these modals are shaped as they are (consent, delete, filters, passphrase, update required): `Docs/Architecture/SHARED_UI.md`.
