# ZIP_ARCHIVE_PLAN.md — ZIP as the second archive format, and the package → archive rename

> **Status:** executed 2026-09-16. What it produced is recorded in
> `Docs/Issues/ARCHIVE_HISTORY.md`, including the external-tool run and the one defect that run
> found: SharpZipLib encodes an AES password with the machine's ANSI code page rather than UTF-8,
> so a Cyrillic password produced an archive no other tool could open.
>
> **Left for the author:** the final Unity run (Play Mode was entered while it was queued), the
> `Strings.csv` push to the Google Sheet - four unrelated rows differ there and a push would
> overwrite them - and the decision about `Assets/link.xml`, which two documents still claim
> exists.

## Goal

A level imports and exports as `.zip` as well as `.tar.gz` — passphrase protection included, in two
schemes — 7z is detected and refused by name rather than misread, and every spelling of "package"
across code, strings and documents becomes "archive".

## Context

The level-package feature was built around one container, tar.gz (`Docs/Issues/ARCHIVE_HISTORY.md`).
The criterion for that choice was that something other than this game opens it, and ZIP was rejected
in the same breath. But ZIP is what Windows Explorer opens on a double click and what a player
actually receives from another player. So ZIP joins it as a second first-class format — and brings
back the one thing tar.gz structurally gave up, random access to an entry through the central
directory.

The author's decisions, taken while planning this, are settled and are not to be re-opened:

1. **7z is detection only.** No managed 7z implementation exists without new dependencies:
   SharpCompress pulls `Microsoft.Bcl.AsyncInterfaces` + `System.Text.Encoding.CodePages` (the same
   `CS0433` class of breakage `System.Threading.Tasks.Extensions` already caused here) and its 1.0.0
   no longer targets netstandard2.1; every `SevenZipSharp`-shaped package wraps a native `7z.dll`,
   which does not ship to Android or iOS; LZMA-SDK 22.1.1 (zero dependencies, public domain) carries
   the codec and no container at all. So 7z is sniffed by magic and answered `Unsupported`, and the
   deferred plan is written into the design record.
2. **The rename is end to end** — code, namespaces, report codes, localization keys, documents.
3. **Two protection schemes.** WinZip AE-2 AES-256 inside the format (`.zip`, which any archiver
   opens by asking for the password) and the OpenPGP layer on the outside (`.zip.gpg`,
   `.tar.gz.gpg`). The plan shipped with OpenPGP as the default; **the author moved the default to
   the zip's own AES on the same day**, and the ranking in the dropdown became AES, then
   `.tar.gz.gpg`, then `.zip.gpg` - see `Docs/Issues/ARCHIVE_HISTORY.md`.
4. **The export dropdown stays flat** — the enum simply grows — plus a section header above it.

No new dependency: SharpZipLib 1.4.2
(`Assets/Packages/SharpZipLib.1.4.2/lib/netstandard2.1`, zero-dependency group) is already here and
does ZIP whole, AES included.

## Decisions

**Folders.** `Services/Archive/` is already taken by the format layer, so `Services/Package/` cannot
move into it:

| Now | After |
|---|---|
| `Assets/Plugins/BulletHeroSDK/Services/Archive/` | stays the format layer: `ArchivePolicy`, `ArchiveLimits`, `ArchiveEntrySource`, `TarGzService`, **`ZipService`**, **`ArchiveFormat`**, **`ArchiveFormatSniffer`**, **`ArchiveProtection`**, **`NonSeekableWrite`** |
| `Assets/Plugins/BulletHeroSDK/Services/Package/` | **`Assets/Plugins/BulletHeroSDK/Services/LevelArchive/`**, namespace `BH.SDK.Services.LevelArchive` |

The format layer knows nothing about levels — that is the claim `ArchiveEntrySource` is shaped
around ("how to open it", never "the bytes"). Nesting the level layer inside it would end that.

**`LevelExportMode` stays flat, and 2 and 3 stay tar.gz** so the dropdown order the author is used
to does not move:

```
Folder = 0, FolderProtectedLevel = 1,
TarGz = 2, TarGzProtected = 3,          // .tar.gz, .tar.gz.gpg
Zip = 4, ZipProtected = 5,              // .zip, .zip.gpg
ZipEncrypted = 6,                       // .zip, WinZip AE-2 AES-256 inside the format
```

plus `Format()` → `ArchiveFormat`, `Protection()` → `ArchiveProtection { None, OpenPgp, ZipAes256 }`,
`Extension()` and `FromIndex(int)`. `IsArchive()`/`IsProtected()` keep their meaning, which is what
leaves `RefreshPassphraseRow()` untouched. The values are serialized nowhere — checked, the type
occurs only in `LevelPackageService.cs` and `LevelDangerousView.cs`.

**`ArchivePolicy.MaxNameBytes = 100` stays, and applies to every format ON WRITE**, zip and folder
included. The point of the cap is that one level exported three ways carries the same file names;
relax it for zip and `level.json` starts referring to a name the other export does not have. Rename
the constant to `MaxEntryNameBytes` — its current name now lies, since this is a shared budget set
by the tightest format rather than a tar fact — and reword the message in `TarGzService`.
**It is not applied on read**: there, only `ContentPath.TryValidate` plus a generous 255-byte ceiling,
or somebody's ordinary `zip -r` stops importing, which is the whole reason zip is being added.

**Zip determinism.** `ZipOutputStream` writes different bytes depending on whether the destination is
seekable (it patches the local header) or not (it writes a data descriptor), and
`PickedLocationStores.OpenWriteStream` is seekable on desktop and almost certainly not on Android
SAF. So the destination is always wrapped in `NonSeekableWrite` and one shape is written everywhere.
`DateTime = ArchivePolicy.PinnedModTime` (1980-01-01 UTC, DOS time `0x00210000` on any machine),
`HostSystem = Unix`, `ExternalFileAttributes = S_IFREG | 0644`, `SetLevel` with a literal number
(`Optimal → 9`), `UseZip64.Dynamic` stated explicitly, `IsUnicodeText = true`. `ZipStrings` is a
process-wide global and is not touched at all. An AES archive cannot be byte-reproducible (random
salt), exactly like a `.gpg`.

**The four unpack checks, for zip.** A mirror of tar's, with two differences that are new:

- name: `ContentPath.TryValidate`, the `./` strip, refusal of a backslash, and **refusal of a
  duplicate name inside one archive** — the zip-specific attack where a scanner sees the first entry
  and the extractor writes the second;
- the store is rooted by construction — unchanged;
- limits **twice**: a cheap refusal from the central directory before unpacking, and a hard byte
  counter while copying, because the declared `Size` is attacker-controlled (a zip bomb declares 1 KB
  and inflates to 10 GB). tar has no such split — there the header size IS the payload length;
- entry type, in place of `TypeFlag`: the high 16 bits of `ExternalFileAttributes` must be
  `S_IFREG (0x8000)` or 0. `S_IFLNK 0xA000`, FIFO, chardev, blockdev and socket are refused, at any
  `HostSystem` rather than only Unix. Compression method is a whitelist of `Stored`/`Deflated` (plus
  `WinZipAES` as the header-level method); an encrypted entry with no passphrase answers
  `PassphraseRequired`; spanned/multi-disk (`PK\x07\x08`, `PK00`, a non-zero disk number) is
  `NotAPackage`; zip64 is allowed.

**Two zip readers, on purpose.** `ZipFile` is the main one — it needs a seekable stream, which the
level reader already requires, reads the central directory, does AES, and with
`SkipLocalEntryTestsOnLocate = false` cross-checks the local header against the central one for free,
which tar has no equivalent of. `ZipInputStream` is only for `ReadLeadingAsync`: it **cannot read
AES** (`CanDecompressEntry` drops `WinZipAES`), only legacy ZipCrypto. ZipCrypto is read because it
is free, and **never written** — it is broken, and offering it would be offering protection that is
not there.

**Mapping SharpZipLib's exceptions** (mirror what `PgpSymmetricService` does with the MDC):
`"No password available for AES encrypted stream"` → `PassphraseRequired`; `"Invalid password for
AES"` and `"Invalid password"` → `WrongPassphrase`; `"AES Authentication Code does not match"` →
`Damaged`; a truncated central directory throws from the `ZipFile` constructor and is `Damaged`, not
`NotAPackage`. AE-2's verifier is two bytes, so 1 wrong password in 65536 reaches the HMAC and reads
as `Damaged` — a property of the format, and it belongs in the document.

## Files

**Created** (`Assets/Plugins/BulletHeroSDK/Services/Archive/`): `ZipService.cs`, `ArchiveFormat.cs`,
`ArchiveFormatSniffer.cs`, `ArchiveProtection.cs`, `NonSeekableWrite.cs`.

**Renamed** (`git mv`, `.meta` alongside): `Services/Package/` → `Services/LevelArchive/`;
`LevelPackageBuilder`/`Writer`/`Reader`/`Content`/`Plan`/`Options` → `LevelArchive*`;
`LevelPackageOpenResult` → `LevelArchiveOpenResult`; `PackageFile` → `ArchiveFile`;
`Generators/Import/LevelPackageGenerator.cs` → `LevelArchiveGenerator.cs` (`NameKey` →
`gen_level_archive`); `Generators/External/ILevelPackageInput.cs` → `ILevelArchiveInput.cs`. Report
codes `package.*` → `archive.*`, both sets (builder and generator).

**Edited in the SDK**: `Models/FileNames.cs` — `PackageExtension` becomes `TarGzExtension`,
`ZipExtension` and `SevenZipExtension` (the last one only ever appears in a message);
`Services/Archive/ArchivePolicy.cs` — `MaxNameBytes` → `MaxEntryNameBytes`; `TarGzService.cs` — the
message text, and `CurrentDirectoryPrefix` moves somewhere both services can reach.

**Host**: `Assets/Code/Services/GameEditor/Services/LevelPackageService.cs` →
`LevelArchiveService.cs`; `EditorScope.cs` (registration); `ViewsUnmanaged/LevelDangerousView.cs`;
`ViewsUnmanaged/EditorCreateLevelView.cs`; `Assets/UI Toolkit/UXML/Editor/LevelSettingsScreen.uxml`
(~975-998); `Assets/Code/Specifics/Shared/Storage/SafMimeTypes.cs`.

**The save-dialog table.** The `name + ".tar"` + `"gz"` trick exists because the dialog filters on
one extension and appends it itself; `.zip` is the one spelling that needs no trick.

| Mode | defaultName | extension | File |
|---|---|---|---|
| TarGz | `name + ".tar"` | `gz` | `<id>.tar.gz` |
| TarGzProtected | `name + TarGzExtension` | `gpg` | `<id>.tar.gz.gpg` |
| Zip / ZipEncrypted | `name` | `zip` | `<id>.zip` |
| ZipProtected | `name + ZipExtension` | `gpg` | `<id>.zip.gpg` |

The import filter `PackageExtensions = "gz,gpg,tar"` becomes `ArchiveExtensions =
"zip,gz,gpg,tar,7z"`. 7z is in that list deliberately: format is sniffed, not filtered, so a player
who picks one must be told "this build does not read 7z yet" rather than be unable to pick it.
`SafMimeTypes` gains `7z → application/x-7z-compressed`, and `PackageMimeTypes()` becomes
`ArchiveMimeTypes()` carrying zip and 7z.

## Steps

**Phase 0 — the rename alone, no behaviour.** `git mv` the folder and the files with their `.meta`,
then types, namespaces, report codes, `FileNames`, the generator, the host service, and the element
names `package-export-*` → `archive-export-*` in both the UXML and the `root.Q<>` calls. Before
renaming `gen_level_package`, grep `Assets/Code` for the literal — the precedent is
`LevelCoreView.cs:48-49`, which holds `mod_content_remover` and `mod_framerate_remap` as strings.
*Check:* `dotnet test` green, and no `LevelPackage` left in a grep.

**Phase 1 — `ArchiveFormat` + `ArchiveFormatSniffer`.** Magic numbers, in this order: `1F 8B` →
TarGz; `50 4B 03 04|05 06|07 08|30 30` → Zip; `37 7A BC AF 27 1C` → SevenZip; `LooksLikeOpenPgp`
**last**, because it is a packet-tag test and the loosest of the four. The reader's `PeekAsync` goes
from 4 bytes to 8. A 7z answers `Unsupported` immediately, without being opened.
*Check:* `ArchiveFormatSnifferTests`; a real `.7z` is refused by the import control.

**Phase 2 — `ZipService`, the write path, no encryption** plus `NonSeekableWrite`.
*Check:* `unzip -t`, Windows Explorer, `7z l -slt` (host OS, attributes, method, and the absence of
timestamp extra fields), and two packs of the same content producing identical bytes.

**Phase 3 — `ZipService`, the read path and the four checks.**
*Check:* the hostile corpus is refused; zips from Info-ZIP (`zip -r`), `7z a -tzip` and Explorer's
"Send to → Compressed folder" (`HostSystem = 0`) all import.

**Phase 4 — wiring the level layer.** `LevelArchiveOptions` gains `Format` and `Protection` — they
belong there rather than in a signature, because that class is already the one place the host maps
`LevelExportMode` into. `WriteArchiveAsync` grows a third branch: `None` → the matching `PackAsync`;
`OpenPgp` → as today, streaming
`PgpSymmetricService.EncryptAsync(stream => <Format>Service.PackAsync(...))` with the inner name
`level<ext>`; `ZipAes256` → `ZipService.PackEncryptedAsync`. `ZipAes256 + TarGz` throws
`ArgumentException` on the first line — an impossible state caught by the type rather than by a
comment. The reader dispatches on the sniffer, and its OpenPGP branch **re-sniffs the plaintext**,
which can now be either container (today it hard-codes `IsGzip`). `LevelArchiveOpenResult` does not
grow: `Unsupported` already means "a real archive this build cannot read".
*Check:* `LevelArchiveRoundTripTests` across both formats.

**Phase 5 — WinZip AES-256.** `zip.Password` plus `entry.AESKeySize = 256`.
*Check:* 7-Zip opens it with the password; **Explorer does not open an AES zip — confirm that and
write it down**, it is the price of the option; the three wrong-password branches give three answers.

**Phase 6 — the host.** `LevelArchiveService`, the picker table, the filters, the MIME types.
*Check:* a manual save and open on desktop.

**Phase 7 — UI.**
- Section header: a new `<ui:Label name="archive-export-header" class="text1">` above line 975 of
  `LevelSettingsScreen.uxml`, modelled on `resource-meta-header` in the same file (~1519), bound to
  the new key.
- **Take the hard-coded `choices` out of the UXML** — UXML cannot bind `choices`. Fill them from
  `LevelDangerousView` through `_loc`, refilling on `_loc.LanguageChanged`; the precedent is
  `RefreshCopyCaption()` in this same file, with its "a binding cannot be given a key" comment. The
  trap: rewriting `choices` resets `index`, so save and restore it around the refill.
- `SelectedExportMode()` → `LevelExportModeExtensions.FromIndex(index)`; the bound moves into the SDK.
- The dropdown goes from 4 items to 7 — check the narrowest layout, `dropdown1` has no scroll of its own.
- Import: **no format dropdown**. The format is sniffed, and a dropdown would be a second source of
  truth for the bytes to contradict. Instead the label that says `{0} file(s)` says the format and
  the level's name, and on `SevenZip` it says "7z is not supported yet" before anything is opened.

**Phase 8 — localization, documents, the external-tool run.**

## Localization

Through the `localization-sync` skill, and `Assets/Addressables/CLAUDE.md` before it. UXML binds by
**numeric id**, not by key name, so each rename is done as a *rename* that keeps its id and **never**
as delete-plus-add — then no binding breaks. `Strings.csv` is patched **as BYTES**, preserving the
mixed CRLF/LF and the BOM (`guide_workflow_sharing_body` is multi-line and would be reflowed first).
Order: CSV → import into the table → export the table back → push the sheet. Code and table land in
one commit: `LocalizationTableTests` fails on a literal with no entry, `LocalizationCoverageTests` on
a grammar violation.

Renamed, ids kept: `settings_level-settings_export-package` → `…export-archive`;
`…_package-export` → `…_archive-export`; `…_package-passphrase` → `…_archive-passphrase`;
`editor_package_*` → `editor_archive_*`; `gen_level_package` → `gen_level_archive`;
`hint_gen_level_package_header/_body` → `hint_gen_level_archive_*`;
`editor_create-level_package-*` → `editor_create-level_archive-*` (the last one → `-not-archive`).

Rewritten in substance: `hint_editor_level-export_header/_body` (today only `.tar.gz`) and
`guide_workflow_sharing_*` (three formats, five shapes, two passphrase schemes now) — a player-facing
surface, so written with the `kostya-churakov-style` skill.

New: `settings_level-settings_export-section` (Level export); seven
`settings_level-settings_export-mode_*` (folder / folder-protected / targz / targz-protected / zip /
zip-protected / zip-encrypted); `editor_create-level_archive-sevenzip`;
`editor_create-level_archive-format`. All obey `<scope>_<domain>[_<sub>]_<key>`: three segments
minimum, single `_`, kebab inside — which is what `BH.Shared.Utils.LocalizationKeyFormat` checks.

## Tests

The three-attribute rule is `.claude/rules/tests.md`. New in `BH.SDK.Tests`:

- `Tests/Services/ZipServiceTests.cs` — a case-for-case mirror of `TarGzServiceTests`: round trip
  (`3_normal`); two packs, identical bytes (`3_normal`); the four checks — `..`, backslash, rooted
  name, duplicate (`2_easy`); a symlink entry with `ExternalFileAttributes = 0xA1FF0000` refused
  (`3_normal`); a directory skipped after its type is checked (`2_easy`); an exotic compression
  method refused (`2_easy`); the three limits (`3_normal`); **a zip bomb** — small declared size,
  large inflation (`4_hard`); AES round trip, wrong password, and `ZipInputStream` failing to read an
  AES entry (`4_hard`); `ReadLeadingAsync` stopping early and `ReadEntriesAsync` taking an entry from
  the middle (`3_normal`).
- `Tests/Services/ArchiveFormatSnifferTests.cs` — every magic number and short buffers (`1_very_easy`).

Renamed or widened: `LevelPackageBuilderTests` → `LevelArchiveBuilderTests` (codes `archive.*`);
`LevelPackageRoundTripTests` → `LevelArchiveRoundTripTests`, its cases gaining a
`[TestCase(ArchiveFormat.TarGz)] [TestCase(ArchiveFormat.Zip)]` axis plus new ones (`.zip.gpg` opens;
a zip holding `level.json.gpg` asks for the passphrase; a 7z header answers `Unsupported`);
`LevelPackageGeneratorTests` → `LevelArchiveGeneratorTests`; `TarGzServiceTests` — only
`MaxEntryNameBytes` and the message text.

Host: `Services.GameEditor.Tests` — `LevelArchiveServiceTests` (the `PickAsync` table, `1_very_easy`;
`LevelExportMode` → `LevelArchiveOptions`, `2_easy`). `Specifics.Shared.Tests` — the `zip` and `7z`
rows of `SafMimeTypesTests`.

## Verification

Unity MCP does not come up right now (`ConnectionRefused`), so:

1. `dotnet test Assets/Plugins/BulletHeroSDK/Tests/BH.SDK.Tests.csproj` — the whole SDK headless
   (2076 tests as a baseline). When the Editor is back, the run modes are `Docs/TESTING.md`; at
   minimum Pinpoint assemblies over `BH.SDK.Tests`, `Core.Tests`, `Services.GameEditor.Tests`,
   `Services.Shared.Tests`, `Specifics.Shared.Tests`.
2. External tools, in the shape of the 2026-09-06 run already recorded in the history: a throwaway
   `Main` writes every archive shape, then `unzip -l` / `unzip -t`; a double click in Windows
   Explorer (and confirmation that it does NOT open the AES zip); `7z l -slt`, `7z t`,
   `7z x -p<pw>`; `gpg -o x.zip -d x.zip.gpg && unzip -t x.zip`; `tar tzf x.tar.gz` to prove the tar
   path did not move.
3. The other direction: import zips made by Info-ZIP, by 7-Zip and by Explorer.
4. A hostile corpus, about twenty lines of Python `zipfile`: `zip --symlinks`, a `../` name, a
   duplicate name, a zip bomb.
5. Record the run, with tool versions, in the history document.

**By hand in the Editor:** Level Settings → Dangerous Zone — the section header is there, the
dropdown has seven items, the passphrase row appears on four of them, and each of the seven writes a
file with the expected name; changing language does not reset the selected mode. Create Level — pick
a `.zip`, a `.zip.gpg` (passphrase), a `.7z` (refusal) and a `.tar.gz`, and the label names the
format and the level.

## Documents

- `Docs/Issues/ARCHIVE_HISTORY.md` → **`Docs/Issues/ARCHIVE_HISTORY.md`** (`git mv`), with the two
  links updated: the root `CLAUDE.md` map row and `Assets/Plugins/BulletHeroSDK/Services/CLAUDE.md`.
  Inside: add the status line the file is missing (`Docs/Issues/README.md` requires it); a `.zip`
  section beside the `.tar.gz` one; **rewrite "What ZIP bought that we gave up"** — random access is
  no longer given up, it is a property of one of the two formats, and the consumer has a name;
  **move "ZIP + AES-256" out of the rejected list** into a new `## Password protection — two schemes`
  carrying the price (the password is a `string` and cannot be zeroed; Explorer will not open an AES
  zip; AE-2 is a vendor extension; the archive is not reproducible; the verifier is 1/65536); add
  SharpCompress, the SevenZipSharp wrappers and LZMA-SDK to the rejected list; add
  `## The 7z plan, deferred`; and fix the stale "no import or export on mobile" (SAF exists now).
- `.claude/rules/dependencies.md` — SharpZipLib is now "tar and zip".
- `Assets/Plugins/BulletHeroSDK/Services/CLAUDE.md` — the line *"tar.gz — and its unpack refuses a
  link entry, which is the one attack surface tar has that ZIP did not"* becomes **false**: zip has
  its own symlink surface plus two tar does not have (a lying declared size, duplicate names).
  Rewrite the whole entry.
- `Assets/Plugins/BulletHeroSDK/CLAUDE.md` (folder index), the root `CLAUDE.md` (map row),
  `Assets/Code/Services/GameEditor/**/CLAUDE.md` (the `LevelPackageService` mention),
  `Docs/Architecture/ANDROID_STORAGE.md` (MIME list and picker filter),
  `Assets/Plugins/BulletHeroSDK/Docs/BUILD_CLIENT.md` (export compliance — a second AES to declare).
- Versions (`version-bump` skill): `sv` yes, and it is a breaking library change (public types
  renamed). `mg` no — no model is touched. `gv` by the usual rules.

## Risks

1. **`Assets/link.xml` is missing** — verified. It was added in `b4d91b8a` and lost in `030b96d6`
   (`git show 030b96d6^:Assets/link.xml` recovers it), while `.claude/rules/dependencies.md` and the
   package history both state it exists and preserves BouncyCastle and SharpZipLib whole. Zip is
   referenced directly rather than reflectively, so this work needs no new entry — but either the
   file comes back or both documents get corrected. Leaving two documents lying is not an option.
2. **The working tree is being edited in parallel** (99 changed files while this was planned, and the
   documents moved into `Docs/Plans/`). Re-check the `Docs/` layout before the documentation phase.
3. **`ZipOutputStream.Password` is a `string`** while everything else here carries `char[]` precisely
   so it can be zeroed. The AES option cannot keep that discipline: build the string as late as
   possible, inside `ZipService`, and drop the reference. This is an argument for PGP staying the
   default, and the document has to carry it.
4. **`new ZipFile(...)` reads the central directory in its constructor** — a truncated zip throws
   there, so wrap the constructor itself.
5. **`PK\x05\x06` is a valid empty zip**: the sniffer says `Zip`, no `level.json` is found and the
   answer is `NotAPackage` — correct, but only if `ZipService` does not throw first.
6. **Roslyn is untouched** — the only file changing under `Models/` is `FileNames.cs`, a static
   constant holder with no attributes, so `roslyn-rebuild` is not needed and `mg` does not move. If
   that changes, the skill is mandatory.
7. **No generator presets exist on disk** — verified: a generator's identity is `IGenerator.NameKey`
   and `GeneratorRegistry` keys on it, but nothing in the repository writes generator parameters to a
   file. So `gen_level_package` is renamed now, while it is free; the generator's own header should
   note that `NameKey` is the identity a future preset file will start storing.

## Out of scope

- **Reading or writing 7z** — detection and refusal only; the deferred plan lives in
  `ARCHIVE_HISTORY.md`.
- **Writing ZipCrypto** — somebody else's is read, ours is never written.
- Exporting the device resource library (themes, effects, shapes, prefabs), as before.
- Replacing an entry in place inside an archive — `PeekMetaAsync` reads, it does not write.
- iOS and WebGL: `IsSupported` stays false where there is no native picker.
