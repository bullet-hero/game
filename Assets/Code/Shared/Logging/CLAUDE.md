# CLAUDE.md — Assets/Code/Shared/Logging

Read `Assets/Code/Shared/CLAUDE.md` first — it carries the mental model, the folder index and the
layer-wide conventions. This file is folder-local.


## `Logging/`

- **`BHLogger`** — **use this instead of `Debug.Log`/`Debug.LogWarning`/`Debug.LogError` everywhere**
  (per root CLAUDE.md convention). Prefixes every message with `[TypeName]:` — `TypeName` comes from
  `[CallerMemberName]` by default, or pass `memberNameManual` / the `Log<T>(...)` generic overload to
  override it explicitly. In `UNITY_EDITOR` the prefix is rich-text-colored per type name (via
  `ColorNameCache`, stable random color per name) and newlines are preserved; outside the Editor
  (Android/server), newlines are collapsed to spaces because Android LogCat doesn't handle them, and
  no rich text is emitted (unsupported outside the Editor). Also has `StringBuilder`-taking overloads
  to avoid an intermediate `.ToString()` allocation at call sites that already build one.
- **`ColorNameCache`** — deterministic-but-random `Color32`/hex-string per string key (hashed, RGB
  channels floored to `MinLightColor`+ so it stays legible on a dark log background), cached by hash.
- **`RichTextColorize`** — `string % RichTextColorize.Red` operator sugar for wrapping text in a UGUI
  rich-text `<color>` tag; also `AutoColorize(text)` which auto-wraps `[bracketed]` and `*single-star*`
  spans in two different default colors (used for structured log message formatting).
