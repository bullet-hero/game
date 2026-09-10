# CLAUDE.md — Assets/Code/Services/Shared/Storage

Read `Assets/Code/Services/Shared/CLAUDE.md` first — it carries the mental model, the folder index and the
layer-wide conventions. This file is folder-local.


- **`Storage/`** — the second seam, and the same shape as the first: `INativeStorage` (what a
  platform offers beyond `System.IO` — pickers, grants, a store and two streams, all spoken in
  `string`/`Stream`/`IContentStore` and nothing about Android), `NativeStorageProvider` (the field
  `Specifics.Android` installs into), `PickedLocation` (is this string a path or a uri — a REAL
  scheme test, since `C:\Levels` carries a colon where a scheme's would be) and
  `PickedLocationStores` (**the only thing allowed to open a picked location**, which is what lets
  `FileSystemService` keep returning a bare `string` at all). Covered by `Tests/PickedLocationTests`.
  See root CLAUDE.md, "Reaching the file system on Android".
