# CLAUDE.md - Assets/Code/Services/Shared/Storage

Read `Assets/Code/Services/Shared/CLAUDE.md` first - it carries the mental model, the folder index and the
layer-wide conventions. This file is folder-local.


- **`Storage/`** - the second seam, and the same shape as the first: `INativeStorage` (what a
  platform offers beyond `System.IO` - pickers, grants, a store and two streams, all spoken in
  `string`/`Stream`/`IContentStore` and nothing about Android), `NativeStorageProvider` (the field
  `Specifics.Android` installs into), `PickedLocation` (is this string a path or a uri - a REAL
  scheme test, since `C:\Levels` carries a colon where a scheme's would be) and
  `PickedLocationStores` (**the only thing allowed to open a picked location**, which is what lets
  `FileSystemService` keep returning a bare `string` at all). Covered by `Tests/PickedLocationTests`.
  See `Docs/Architecture/ANDROID_STORAGE.md`.
- **`FileSystemService`** - native OS file-picker/reveal-in-explorer wrapper, with TWO backends: the
  vendored Standalone File Browser on desktop and the Editor, and the Storage Access Framework on
  Android (through `NativeStorageProvider`). **Its one `IsSupported` became four capabilities** -
  `CanPickFile`/`CanPickFolder`/`CanSaveFile`, `CanRevealFolder` and `CanUseRawPaths` - because
  Android has the pickers and neither of the other two. **The pickers are `UniTask` on every
  platform** (SAF answers through an Activity result), and **what they return is not always a
  path**: on Android it is a `content://` uri, and the only thing allowed to open one is
  `PickedLocationStores`. Ask `CanUseRawPaths` before handing a picked location to anything that
  takes a path - the Create Level screen's song picker stages a copy where the answer is no, and a
  resource row refuses an `AbsolutePath` there.
  **Registered in `RootScope`**, not in the editor's scope where it started: Settings' profile
  transfer needs a picker on every screen. That is why this assembly references
  `StandaloneFileBrowser` (privately, through `Architecture/Services/Services.Shared.asset`).
- **`LocalSettingsService`** (`local.json`, machine-local, never in a profile): `Docs/Architecture/LOCAL_SETTINGS.md`.
