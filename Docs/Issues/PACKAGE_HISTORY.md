# PACKAGE_HISTORY.md — level import, export, archiving and password protection

Design record for the level **package** feature: exporting a level as a folder or an archive
(optionally password-protected), importing one back as a level generator, and keeping a level's
document encrypted on disk.

**This file supersedes four earlier documents and is the only one left.** They were written in this
order and each replaced the one before it; all three are now deleted and their reasoning is folded
in below, under "Rejected alternatives", because the container and encryption formats are
*permanent* choices — player-data longevity is a stated reason the SDK is open — and a reader who
finds an abandoned plan has no way to tell it from the live one.

| Deleted | It chose | Why it is gone |
|---|---|---|
| `SDK/Services/ARCHIVE-PLAN.md` | ZIP via `System.IO.Compression` | Superseded by tar.gz; its ZIP reasoning is preserved below |
| `SDK/Services/CRYPTO-FORMATS-TEMP.md` | compared ZIP+AES vs tar.gz+OpenPGP | A working note; its conclusion is the live format |
| `Docs/Issues/PACKAGE_HISTORY.md` (old) | `.bhlevel` + an in-house `BHENC` container | The author rejected an in-house format outright: open standards only |
| `SDK/Services/IMPORT-EXPORT-PLAN.md` | tar.gz + OpenPGP | Built. This file is what it became |

---

## What was built

Three artifacts, and the test of every one of them is that something other than this game opens it:

| What | File | What opens it outside the game |
|---|---|---|
| Level archive | `<name>.tar.gz` | `tar -xzf`, Windows 11 Explorer, 7-Zip, Keka, Ark |
| Password-protected archive | `<name>.tar.gz.gpg` | `gpg -d <file> \| tar -xz` |
| Password-protected level | `level.json.gpg` / `level.blob.gpg` | `gpg -d level.json.gpg` |

**Open standards only** — no in-house container. That is the author's decision, and it is what
killed the `BHENC` design recorded below.

### The layers, bottom up

```
BulletHeroSDK                 noEngineReferences, BCL + 2 NuGet packages
  Services/Content/           IContentStore + Directory/Memory implementations, ContentPath
  Services/Archive/           TarGzService, ArchivePolicy, ArchiveLimits, ArchiveEntrySource
  Services/Crypto/            PgpSymmetricService, PgpEncryptOptions, PgpOpenOutcome
  Services/Package/           LevelPackageBuilder / Writer / Reader / Plan / Content
  Generators/Import/          LevelPackageGenerator (gen_level_package)
        ^
Core                          PathUtils probes, FileLoaderService protected envelopes
Services.Root                 LevelProtectionService (the session's passphrases)
Services.GameEditor           LevelPackageService, the export row, the import control
```

`BulletHeroSDK.UnityExtensions` and `UnityIntegration` are untouched: the SDK's asynchrony is plain
BCL, no engine.

### Decisions taken by the author, recorded so they are not re-opened

1. Encryption is **both** a transport property and an on-disk property. A protected level asks for
   its passphrase on every open and holds it in RAM for the session.
2. Only `level.*` is ever encrypted. `metadata.*`, the cover art and the media stay readable, so the
   level browser renders a card without the passphrase. What is protected is the **content**.
3. Export **collects** external resources into the package and **drops** everything the level does
   not reference.
4. `CryptographyService`'s defects are fixed as part of this work.
5. **The "the SDK reads no files" rule is lifted.** Every header that stated it as a motive has been
   corrected rather than left to mislead the next reader.

---

## The formats

### `<name>.tar.gz`

POSIX ustar inside gzip: `TarOutputStream` over the BCL's `GZipStream` at `CompressionLevel.Optimal`
(`SmallestSize` does not exist on netstandard2.1).

- Entry names are relative, `/`-separated, with no leading `/`, no `..`, no `\` and no drive letter.
- **Order: `metadata.*` first, then `level.*`, then media.** A reader that only wants the level card
  decompresses the first few kilobytes and stops instead of pulling 40 MB of song. This is the
  mitigation for what the format cannot do (see "What ZIP bought that we gave up").
- Determinism: `ModTime` pinned to 1980-01-01 UTC, `UserId`/`GroupId` = 0, empty user and group
  names, mode 0644. Otherwise packing the same level twice yields different bytes and defeats the
  hash-based dedup the backend will want.

**Unpacking performs four checks, and one of them is new relative to ZIP:**

1. The entry name is validated (`..`, rooted paths, `\`, drive letters).
2. The resulting path must resolve inside the store's root — with `DirectoryContentStore` that is a
   property of the type rather than a line of code.
3. Caps on entry count, per-entry size and total uncompressed size (a tar bomb and a gzip bomb). On
   the backend this cap is the only thing standing between an upload and the disk.
4. **The entry type must be a regular file or a directory.** A `TarHeader.TypeFlag` outside
   `LF_NORMAL`/`LF_OLDNORM`/`LF_DIR` is refused. **ZIP had nothing like this**: tar carries symbolic
   and hard links, and a symlink pointing outward is the classic directory-traversal attack that the
   first three checks do not catch. Changing container format added attack surface in exactly one
   place, and this is it.

**Correction found during implementation: entry names are capped at 100 bytes, not ustar's
100 + 155.** SharpZipLib's `TarHeader` writes the name field and has no way to fill the `prefix`
field, so a longer name would be silently truncated into a different file. `LevelPackageBuilder`
renames what does not fit and reports it — and it does so for a folder export too, because two
exports that disagree about what a file is called are two different levels.

### `.gpg` — OpenPGP symmetric

Exactly what `gpg --symmetric --cipher-algo AES256` produces: SKESK v4, S2K type 3 (iterated and
salted) with SHA-256; SEIPD **v1** (CFB + MDC) with AES-256; inside, a Literal Data packet of format
`'b'` carrying the inner file name and a pinned mtime.

**Why SEIPD v1 rather than v2/AEAD from RFC 9580.** GnuPG does not implement the new RFC 9580 formats
(its developers went to LibrePGP), and gpg is the external tool this format was chosen for. SEIPD v1
is read by everything: gpg, Sequoia, OpenPGP.js, GopenPGP. Writing v2 would mean writing what the
main external tool cannot open. The reader answers `Unsupported` with a clear message rather than
failing obscurely.

- Compression inside the PGP message: `Zip` for a level document (text, compresses well),
  `Uncompressed` for a `.tar.gz` (already compressed). The uncompressed case skips the compressed
  packet entirely rather than writing one that compresses nothing, which is what gpg does under
  `--compress-algo 0`.
- **The `...Utf8` overloads are mandatory, and this is not a style point.** The plain
  `AddMethod`/`GetDataStream` encode the passphrase byte-per-`char`, while gpg treats a passphrase as
  UTF-8. For an ASCII passphrase there is no difference; for a Cyrillic one a file encrypted by the
  game will not open in gpg and vice versa. The audience is Russian-speaking, so this is a default
  failure, not an edge case — and it is silent, since both sides simply report a wrong passphrase.
- **`Verify()` is always called.** The MDC is what separates "wrong passphrase" (BouncyCastle throws
  `PgpDataValidationException` out of `GetDataStreamUtf8`) from "the file was altered". Those are two
  different messages in the UI, and the distinction is the practical reason encrypt-then-authenticate
  matters here at all. A message carrying **no** integrity packet is refused outright rather than
  opened unauthenticated.
- `.asc` (ASCII armor) is not used — a third larger for nothing.

**Correction found during implementation: BouncyCastle's `itCount` parameter is the CODED S2K
octet (0–255), not a count of anything.** Nothing in its own documentation says so, and any honest
number throws `ArgumentOutOfRangeException`. The SDK's API speaks in bytes — which is the unit S2K
work is genuinely measured in — and `PgpSymmetricService.ToCodedS2K` rounds up to the nearest rung
the format can express. The shipped default is 16 MB of SHA-256, a quarter of gpg's own, chosen
because what this protects is a level file on the player's own disk and the game runs on phones.

**On disk a protected level is `level.json.gpg` / `level.blob.gpg`.** The inner extension stays in
the name because that is what gpg itself does, and because it also answers "which `SerializationType`
is this" without a header byte or a guess.

### What ZIP bought that we gave up

`ARCHIVE-PLAN.md` chose ZIP for one main reason: **random access to an entry**. `metadata.json` can
be read out of a 50 MB ZIP without touching the audio, which is what a level browser, a listing page
and an import preview all want. `tar.gz` is a stream format and structurally cannot do this; the same
goes for "replace one texture without rewriting the archive".

The mitigation is entry order (documents first), and it is enough for previews. In-place entry
replacement is dropped: on the backend `metadata` will live in the database beside the package rather
than being dug out of it, which is the better shape for a listing anyway.

---

## Rejected alternatives

- **ZIP + AES-256 (WinZip AE-2)**, via SharpZipLib. Friendliest for a non-technical team — 7-Zip,
  WinRAR, PeaZip and Keka open it with no extra knowledge. Rejected because the AES zone in ZIP is a
  WinZip extension rather than a formal standard, and because one scheme (OpenPGP) covering both a
  single document and a whole folder is worth more than drag-and-drop convenience for an audience
  that already has a CI pipeline in it.
- **An in-house binary container** — a `BHENC\0` magic, PBKDF2-HMAC-SHA256, AES-256-CBC then
  HMAC-SHA256, an authenticated header carrying the KDF parameters and a `payloadKind` byte. It was
  a careful design, modelled on Fernet, age, RFC 8018's PBES2 and JWE, and it is gone for one
  reason: **it opens in nothing**. Open standards mean the artifacts stay openable by tools people
  already have, which is the whole point of the format outliving the game.
- **AES-GCM instead of CBC+HMAC.** `System.Security.Cryptography.AesGcm` exists in the Editor's Mono
  but whether it is backed on IL2CPP/Android/iOS is a bet a shipped game should not make in the
  crypto path. Moot now that the format is OpenPGP.
- **`PgpCore`** — a wrapper over the same BouncyCastle plus a layer of its own. BouncyCastle's API is
  enough here, and an extra dependency in the SDK costs more than the convenience.
- **`Sodium.Core` / `NSec.Cryptography`** — the official packages carry no native binaries for iOS
  arm64 / Android arm64-v8a, so they are a native plugin rather than "NuGet only".
- **`DotNetZip` / `Ionic.Zip`** — reported problems under IL2CPP AOT.
- **`BrotliStream`** — the same platform bet as AES-GCM, refused for the same reason.

---

## Dependencies

- **`BouncyCastle.Cryptography` 2.7.0** — netstandard2.0 group, **zero dependencies**. Pure managed,
  no P/Invoke and no `Reflection.Emit`, so AOT/IL2CPP-safe. Successor to the dead
  `Portable.BouncyCastle`.
- **`SharpZipLib` 1.4.2** — the **netstandard2.1** group landed, which has zero dependencies; the
  netstandard2.0 group would have pulled `System.Memory` and `System.Threading.Tasks.Extensions`.
  Verified after install that neither arrived.
- `com.unity.sharp-zip-lib` was removed from `Packages/manifest.json` — it sat at `depth: 0`, nothing
  depended on it, and it was never referenced by a single line of code.
- `Assets/link.xml` preserves both assemblies whole. BouncyCastle under Unity Android has
  historically failed at the linker step with `Failed to resolve assembly`.
- `System.Threading.Tasks.Extensions` is **not** installed: `ValueTask` and friends live in
  `mscorlib` at `apiCompatibilityLevel: 6`, and the package's netstandard2.1 folder is an empty
  placeholder anyway — while its netstandard2.0 folder would define `ValueTask` twice (`CS0433`).

---

## What goes into a package

Composition is computed **from the model**, never from a directory listing.

| `ResourceUriType` | What export does |
|---|---|
| `LevelPath` | pack the file from the store; missing on disk → report |
| `AbsolutePath` | **collect**: copy into the package, rewrite the key to `LevelPath` in the exported copy |
| `DirectUrl`, `StreamingAssets` | cannot travel inside a package — report, leave the key alone |

**Why collecting is not optional.** `EditorCreateLevelView` sets `UriType = AbsolutePath` for the
audio file a level is created around, so the single most common way to start a level produces one
whose song lives outside the level folder. Packing the folder as-is would ship those levels silently
mute.

**The rewrite happens on `Level.Copy()`**, never on the live model — the author asked for an export,
not for an edit of their working level. One source is packed once even when several resources point
at it; two different files sharing a name get two names. **Unreferenced files in the level folder are
dropped**, with a count in the report: silent inclusion and silent dropping are equally wrong.

---

## On-disk protection

- `PathUtils.FindProtectedDataFile` / `IsLevelProtected` — a **separate** probe rather than a third
  branch in `FindDataFile`, because only a level document is ever encrypted: themes, effects, shapes
  and prefabs are library files shared across levels.
- `FileLoaderService.DeleteOtherFormats` sweeps the `.gpg` twins too. **This is the bug the method
  exists to prevent, one layer down**: removing a level's protection writes `level.json` and would
  leave `level.json.gpg` beside it, where the probe finds the encrypted one and asks forever for a
  passphrase the author has just deleted.
- The encrypted twin **wins** when both are present. That only happens when something outside this
  code puts a stale plain file back — a restored backup, an unpacked export — and preferring the
  plain one would open a protected level without asking.
- `LevelMetaInfo.LevelProtected` is resolved by one file probe during the browser scan, which is what
  lets a card draw its lock without decrypting anything, and carried through the load so the save
  path writes back to the shape it read from.
- `Services.Root`'s `LevelProtectionService` holds `LevelId -> char[]` **in RAM only**: never
  serialized, never logged, wiped on `Forget`/`Clear`/`Dispose`. `char[]` rather than `string`
  because a string cannot be zeroed. That is a real limit rather than a guarantee — the passphrase
  already exists as a string in the text field it was typed into — and doing the possible half is not
  made pointless by the impossible one.
- The prompt is raised from **both** level browsers before the scope switch, so everything downstream
  opens the level without knowing it was protected. A cached passphrase that turns out wrong is
  forgotten, so the next click asks again.

---

## The external-tool check, run on 2026-09-06

The check the formats were chosen for, and the one thing the Editor's own suite structurally cannot
answer: a test that packs with `TarGzService` and unpacks with `TarGzService` proves the pair agrees
with itself. So this was run **outside Unity**, against the engine-free build (`dotnet build` of
`BH.SDK.csproj` plus the test project for `MockData`), with a console harness driving the writer and
the reader while `tar` and `gpg` did the other half. That the SDK compiles without an engine at all
is what made it runnable — see `BH.SDK.csproj`'s own header.

**The tools**: GnuPG 2.4.8 / libgcrypt 1.11.2, GNU tar 1.35, bsdtar 3.8.1 (Windows' own
`System32\tar.exe`, i.e. what Explorer ships), 7-Zip 25.01. Windows 11.

**The subject** was `MockData.CreateTestLevel()` plus a level store holding `logo.png`, a 64 KB
`song.ogg` and a `nested/extra.bin`, and — deliberately — one audio resource pointing at an
`AbsolutePath` file OUTSIDE the level folder, which is what creating a level around a song produces
and the one file a package COLLECTS rather than copies. The passphrase, wherever a non-ASCII one is
named below, was `пароль-Ünïcode-日本語` handed to gpg as raw UTF-8 through `--passphrase-file`.

### The game writes, the tools read

- `tar -tzf` lists all six entries, `metadata.json` and `level.json` **first**, in that order.
- `tar -xzf` extracts them; both documents come out **byte-identical** to what the serializer
  produced, `nested/extra.bin` keeps its subdirectory, and the collected external file arrives as
  `outside-the-level.ogg` at the package root.
- `gpg -d protected.tar.gz.gpg | tar -tz` lists the same six, ASCII passphrase and non-ASCII
  passphrase alike; gpg reports `AES256.CFB encrypted data` / `encrypted with 1 passphrase`. Piping
  it into `tar -xz` yields files identical to the plain package's.
- A protected FOLDER: `gpg -d level.json.gpg` reproduces the level document exactly, while
  `metadata.json` beside it stays plain text a browser can read without the passphrase — which is
  the whole point of that shape.
- **bsdtar** — the implementation behind Explorer's own "Extract All" — lists and extracts it
  identically to GNU tar.
- **7-Zip** opens it in its ordinary two steps: the gzip layer, then the tar inside, with all six
  entries and their sizes. (`7z l -ttar` on the `.tar.gz` refuses, and that is 7-Zip's type forcing
  rather than anything about the file.)

### The tools write, the game reads

Ten cases, all through `LevelPackageReader`, each checked by comparing the level document that came
back against the bytes that went in:

- a `.tar.gz` packed by **GNU tar** — opens;
- the same with the two documents packed **LAST** — also opens, which pins that leading-entry order
  is a performance property (a listing reads a few kilobytes) and never a requirement;
- our archive encrypted by `gpg -c --cipher-algo AES256`, ASCII passphrase — opens;
- the same with the non-ASCII passphrase — opens, which is what proves the `...Utf8` overloads on
  both sides at once;
- GNU tar's own archive encrypted by `gpg -c`, non-ASCII passphrase — opens;
- **a bare `gpg -c` with no `--cipher-algo` at all** — opens, because gpg 2.4 already writes exactly
  what this reads: `--list-packets` says `cipher 9, aead 0, s2k 3, hash 8`, i.e. AES-256 and
  SEIPD v1. So the flag in the instructions is a belt-and-braces, not a requirement to hand a player;
- a folder whose `level.json.gpg` **gpg** wrote next to a plain `metadata.json` — opens, and reports
  the level as protected;
- `level.json` encrypted by `gpg -c` on its own — decrypts, and the inner filename survives;
- `gpg --force-ocb` (SEIPD v2 / RFC 9580) — refused as **`Unsupported`**, by name, which is what
  `PgpSymmetricService`'s header promised it would do rather than failing obscurely;
- a wrong passphrase against a good file — **`WrongPassphrase`**, a different answer from the above,
  which is the practical reason `Verify()` is always called.

Nothing was changed by this run; it is a check, and it passed. The harness itself was scratch and is
not in the repo — reproducing it is `dotnet build` of the two SDK projects plus a `Main` that calls
`LevelPackageBuilder.BuildAsync` → `LevelPackageWriter` → `LevelPackageReader`, with the `gpg`/`tar`
invocations above in between.

---

## Status

**Done and covered by tests** (3800+ EditMode tests green at the time of writing):

- Phase 0 — dependencies, `link.xml`, `com.unity.sharp-zip-lib` removed.
- Phase 1 — `IContentStore`, `ContentPath`, `DirectoryContentStore`, `MemoryContentStore`.
- Phase 2 — `TarGzService`, `PgpSymmetricService`, `CryptographyService`'s two defects fixed
  (a constant-seeded `System.Random` for salt and IV; an unguarded length in `DecryptAES`).
- Phase 3 — `LevelPackageBuilder` / `Writer` / `Reader`, and `SerializationService`'s byte-level
  envelope pair.
- Phase 4 — export from Level Settings → Dangerous Zone, four modes.
- Phase 5 — `gen_level_package` and the import control on Create Level.
- Phase 6 — protected documents end to end: probes, the sweep, `LevelProtectionService`, the prompt
  in both browsers, the lock badge, the Protect row.
- Phase 7 — this document, the corrected headers, the hint entries.
- The **external-tool check**, run on 2026-09-06 against GnuPG 2.4.8, GNU tar 1.35, bsdtar 3.8.1
  and 7-Zip 25.01 — both directions, non-ASCII passphrase included. Its own section above is the
  record; it is not part of the EditMode suite, and could not be.

**Not done, and stated rather than discovered:**

- **No import or export on mobile.** `FileSystemService.IsSupported` is false on Android/iOS/WebGL —
  `StandaloneFileBrowser` never assigns a platform wrapper there. The buttons disable themselves.
  With mobile a first-class target this is a real gap, and it is fixed by a different mechanism
  entirely (Android SAF, the iOS document picker, a share sheet), not by widening this one.
- **No Android build has been made.** Whether the linker keeps BouncyCastle is the one thing the
  Editor cannot answer.
- **Random access to an entry inside a package is gone** — the price of tar.gz.
- **A passphrase protects content, not ownership.** The bytes are on the player's disk and this SDK
  is open; anyone with the file and the passphrase can always decrypt. Not a DRM claim.
- **Exporting the device-wide resource library** (themes, effects, shapes, prefabs under
  `resources/`) is out of scope: those are materialized into a level rather than referenced outward.
- `Assets/Plugins/BulletHeroSDK/Docs/BUILD_CLIENT.md` carries the export-compliance note: the App Store, Google Play and the
  console platforms all ask an encryption questionnaire. AES is nearly always a formality, but it has
  to be declared.
