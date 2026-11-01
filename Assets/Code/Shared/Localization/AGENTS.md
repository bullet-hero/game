# AGENTS.md - Assets/Code/Shared/Localization

Read `Assets/Code/Shared/AGENTS.md` first - it carries the mental model, the folder index and the
layer-wide conventions. This file is folder-local.


## `Localization/`

The contract every layer above resolves text through, and the two helpers built on it. It sits in
`Shared` rather than in `Services.Shared` because the DOMAIN layer needs it too: `GameEditor`'s
`Composites/Values/*ValueView` own enum dropdowns whose choices a player reads, and that assembly
depends on nothing above `Core`.

- **`ILocalizedText`** - `TryGet`/`Get`/`GetOr`/`Get(key, args)`, `LanguageChanged`,
  `KeysWithPrefix`, `AvailableLanguages`. No Unity Localization types anywhere in it, which is what
  lets every layer reference it; the one implementation is `Services.Root`'s
  `LocalizationTextService`.
- **`EnumKeys`** - `enum_<type-kebab>_<value-kebab>`, derived rather than written per value, so a
  member added to an enum names itself. `ToKebabCase` keeps an acronym whole (`MSAAMode` ->
  `msaa-mode`).
- **`LocalizedBinder`** - keeps text SET FROM C# following the language: one subscription per
  application, elements held weakly, dead entries pruned on the next apply.
- **`LocalizedEnumDropdown<T>`** - a `DropdownField` whose choices are localized and whose value is
  read back BY INDEX, which is the whole point: `Enum.Parse(dropdown.value)` throws the moment
  "Loop" reads «Зациклить», and only in the language nobody develops in.
- **`HanScript`** - which Han script a language code is read in (`IsTraditional`, `Tag`, which
  answers `ja` too and null for `ko` on purpose - Hangul has its own face, so nothing reorders);
  the font fallback order, UniText's language and `SiteLinks`' `/zh/` vs
  `/zh-Hant/` share it.
