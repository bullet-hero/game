# Level browser

One browser, `Services.Shared/Levels/LevelBrowserView` (`Levels/LevelBrowserView.cs`), hosted by the
menu's `LevelsView` and the editor's `EditorLevelsView` over one `LevelBrowser.uxml`. It replaced two
near-identical copies, down to both having a `search` field whose handler was a `Debug.Log`; neither
had ever filtered anything. `Assets/Code/Services/Shared/Levels/CLAUDE.md` keeps the invariants as
one-liners; this file holds what each host keeps, the filter model, the ordering, the pooled-cell
rules and the reasons behind the smaller decisions the code carries as one-line pointers.

## Hosts and state

- **What the hosts keep is what actually differed**: what choosing a row means (play it, or open it
  for editing), and the editor's busy gate and unsaved-changes guard. Everything else is the browser.
- **`LevelBrowserStates` is a Root singleton** because the browsers are not: each lives in a screen
  scope torn down on every trip to the game, and a filter held by the view went with it. One state per
  host, since the two lists answer different questions (what to play, what to edit) and the editor's
  has no progress to filter by. `LevelFilter` is session state and never written to disk: a restart
  starts clean (a remembered filter hides levels from somebody who forgot asking), and keeping it out
  of `UserSettings` leaves the settings model and its generation untouched.
- **The progress source is optional and its absence is the feature.** Only the menu hands one over;
  with none, no badge is drawn and no statistics file is opened, which is what "the editor lists
  levels without loading anything about them" means in practice.
- **The delete policy is the host's answer** (`SetDeletePolicy`), because it is not the same question
  in the two of them: the menu asks only `LevelsExplorer.IsRemovable`, the editor also refuses the
  level it currently has open - that one is deleted through `EditorService.Delete`, which disposes it.
  Absent means nothing is deletable. `DeleteRequested` is the browser's whole part in it; confirming
  and carrying it out is the host's, exactly as opening a row is.
- **Removable is wider than writable.** A read-only source may implement `Core`'s
  `IReleasableLevelSource`; the workshop does (unsubscribe). `LevelDeleteService` releases first and
  deletes the folder only when that succeeded - no running Steam client means no delete, since the
  next download would put the folder back (see "Level sources").
- **`LevelWritability` decides opening for editing and deleting** from the browser (one rule, not two
  copies; `Levels/LevelWritability`, `Tests/LevelWritabilityTests`). It was lifted out of the editor's
  own browser host once the menu's browser needed the same answer. The FOLDER is checked first, since
  it cannot be absent, and `ILevelSource.IsWritable` then covers a workshop folder with no extra
  branch (it depends on the level being attributed to a source, which is scan state). A folder with no resolvable source is treated as writable: the only thing
  downstream does with a "no" is refuse, and refusing the player's own level because a scan had not
  attributed it yet is worse; the destructive caller additionally requires the folder.
- **`LevelCacheOrphans` refuses on an empty known set.** Statistics and backups live outside the level
  folder so progress survives zipping, sharing and deleting; they outlive the level too. The known set
  comes from a scan of every source, which comes back empty for reasons unrelated to owning no levels (a
  folder not yet created, a permission failure, a cancelled walk, a source that threw); treating that as
  "every file is an orphan" would delete the device's whole history from a button promising a cleanup.
  `Levels/LevelCacheOrphans` is pure: which kept files belong to levels no source lists any more
  (`Tests/LevelCacheOrphansTests`).
- **`LevelCardMenuItems` is a static returning values** for the reason `ShapeMeshGraph` is: UI Toolkit
  dispatches events only for a control on a live panel, and what it decides is which row deletes
  files. Both browsers pass different `canDelete` answers and actions but may not offer a different
  SET of rows or name them differently. A level that may not be deleted KEEPS the row, greyed: a menu
  that silently shrinks reads as broken, while a greyed row is information. The rows are built by
  `Levels/LevelCardMenuItems`, a static over plain values (`Tests/LevelCardMenuItemsTests`).
- **A card carries a CONTEXT MENU, opened by a hold or by a right click.** The pooled cells register
  both gestures once, in `EnsureCells` beside the click (a cell is rebound per keystroke, so per-bind
  registration piles up for the session). Hold and right click open the same menu: a hold works on
  every pointer and a right click is the fast way on a desktop.
- **The hold has to SWALLOW the click that follows it.** `LongPressGesture` deliberately does not
  consume the press - in the hierarchy that is the point - so without the guard a hold would open the
  menu *and* open the level behind it. A fresh pointer-down clears the mark, which is what keeps a hold
  that wandered off the card from eating an unrelated click later. The click handler also takes button
  0 only, since the secondary press has a gesture of its own.
- **The click handler tests `button > 0`, not "not left".** `UINavigationService` builds the pad's
  submit `ClickEvent` and an event built rather than dispatched from a device carries `button = -1`
  (the setter is `internal`); rejecting "not left" turned away the pad, which could focus a card and
  never open it.
- **The context menu belongs to the panel** and outlives the screen that opened it: it is
  `Services.Shared`'s `ContextMenuView` in the panel's `overlay-host`, so it survives a screen swap.
  Hence every host calls `CloseMenu()` when it hides, or a menu of level actions stays over whatever
  comes next, and the browser's `Dispose` calls `Hide()`. The Filters window is the panel's too.
- **The layout classes go on the element carrying `.browser`, never on the TemplateContainer**: both
  hosts reach the browser through `<ui:Instance>`, so what `root.Q(name)` returns is the container and
  the browser proper is its child. Writing `browser--grid` on the container left the inner element's
  authored `browser--list` in place, both matched the content-container rule at one specificity, the
  LATER rule in the sheet won, and the grid laid out as a column - the toggle looked like it did
  nothing at all. That is a trap for any shared template whose behaviour is a class on its own root.
- **The grid/list toggle is the one control the editor's search does not have**, and levels are the
  one domain that earns it: a cover is worth seeing and so is a description, and no single cell shape
  shows both. **Where each host STARTS is a setting** - `InterfaceSettings.LevelsLayout` for the menu
  (Grid, the cover leads) and `EditorInterfaceSettings.LevelsLayout` for the editor (List, an author
  finds a level by name) - applied by `ApplyDefaultLayout` from the host's `ShowImpl`, and re-applied
  only when the SETTING moved, so a session toggle survives reopening. The orientation does not pick it.
- **`browser-leading` is an empty slot at the head of the search row**, for whatever the host wants
  beside the field - the menu moves its own Back button into it, so the two share one line instead of
  Back owning a row. Back stays authored in the SCREEN's markup, because it belongs to the screen: the
  editor's copy of the browser has no Back at all.

## Level sources

`ILevelSource` is a plug, not a path: a Steam build reads the workshop folder as well as the player's own,
and levels the game ships come out of StreamingAssets, which on Android is zip entries with no directory.
So **a source YIELDS ENTRIES**, and the browser never learns whether it is listing a directory.

- **Collection is async and cancellable** (a metadata load per level, and a browser closed mid-scan must
  stop). The source id is a STABLE STRING, not an enum, because which sources exist is a property of the
  build spec; it doubles as the localization suffix of the filter chip (`level-source_<id>`), so renaming
  one is a text change too.
- **`DirectoryLevelSource`'s "may create itself" is a constructor argument.** The player's own folder is
  created on first run; a workshop folder never is, since it belongs to the store and its absence means
  "subscribed to nothing" or "store not installed". A missing folder is otherwise a non-event (`continue`,
  never `return`, or the first absent source truncates the scan of the rest).
- **A read-only source can still let go of a level** (`IReleasableLevelSource`): a workshop folder is
  Steam's, and deleting it alone is undone by the next download, so removal is the SOURCE's step first (end
  the subscription) and only then the ordinary folder delete. A shipped catalogue has no such step and its
  levels stay undeletable.
- **`LevelLocation` is the half of an entry that says where to read from.** `LevelSourceEntry` also carries
  `SourceId` and the confidence, which are facts about the scan that `Core` must never read. A folder is
  probed for `.json`/`.blob`; an ADDRESSED level (StreamingAssets) states both formats up front from
  `index.json`, because `File.Exists` cannot probe zip entries.
- **`LevelSourceConfidence` holds three different facts, not degrees of one.** `NotListed` is the source
  answering and not naming the level; `Unverified` is the source not answering at all - telling a player
  "not in your subscriptions" when the truth is "we could not reach Steam" would be a claim about their
  account made out of a network failure. `Confirmed` is ZERO, so a source with one way of looking never
  names it. The enum is generic and the wording is the browser's (it ships Steam's, the only source that
  looks twice).
- **The shipped levels are ordinary level folders** inside the build, byte for byte, including a
  `level.json` whose resources use `ResourceUriType.LevelPath`. Nothing rewrites uris: a level resolves
  against a BASE (`ResourceContext.LevelBase`) and the source hands over a StreamingAssets uri. That is why
  a copy is exact. Not writable: the editor asks `ILevelSource.IsWritable` and offers a copy, and the
  `LevelMetaInfo` has a null `LevelDirectory`, which makes "the editor cannot open this" structural.
  Not Addressables: a catalogue key is the one location no other tool can open.
- **`BuiltinLevelIndex` is a catalogue, not an optimisation** (`Directory.GetFiles` throws and `File.Exists`
  lies on Android; `BUILTIN_LEVELS_HISTORY.md`). It states each level's two formats as STRINGS (a baker writes
  it and a person reads the diff; `"json"` survives a renumbering) and is read plainly, not through
  `SerializationService`, whose envelope would wrap a file that has no `[ModelGeneration]`.
- **A missing index is silent, a broken one is not.** `logFailures: false` suppresses the transport's report
  (a 404 logged a stack trace per browser opening); the sentence "this build ships no builtin levels" is
  written once per session, since it is about the BUILD. An index that EXISTS and cannot be parsed reports
  every time: unreadable is a fault, absent is a fact.
- **`LevelMetaInfo` carries what only the read can answer**: `LevelProtected` (one probe during the scan, so
  a card draws its lock without decrypting, and the SAVE path writes back the shape it read) and
  `ModifiedUtc` (the browser sorts on it per keystroke; default sorts a shipped level last). Every `With*`
  must pass `BaseLocation` through, or a builtin level's images silently stop resolving. Whether the level
  needs a newer generation is COMPUTED against `LevelGenerations.Required()` (the number the writer stamped),
  not carried and not `ModelGenerations.Current`. A level whose `metadata.json` is itself newer is still
  LISTED as a stub holding its id, because a folder visible on disk and absent in the game reads as a bug.
- **Collections follow the same shape** (`ICollectionSource`, `DirectoryCollectionSource`): only the
  player's own `resources/collections/` is writable, a subfolder without a manifest is not offered (levels
  and collections share a Workshop folder), and an entry is a folder, never an address.

## The root half: cache, explorer, delete, cleanup

`Services.Root` holds the browser's data source pair (`Services/LevelsCache.cs` /
`Services/LevelsExplorer.cs`) and the two services that remove what a level leaves behind
(`Services/LevelDeleteService.cs`, `Services/LevelCacheCleanupService.cs`).

- **`LevelsExplorer.IsWritable(info)` is the one answer to "may this level be written to"** - edited
  in place, or deleted - and it lives there because that is the type holding both halves of it: the
  source list, and (through the cache) which source each level came from. The rule itself is
  `Services.Shared`'s `LevelWritability` (above).
- **`LevelsExplorer.Fetch` walks every registered `ILevelSource`** and calls `LevelsCache.RegisterLoad`
  per entry - a folder for the player's own levels, an address for the ones the game ships. `Fetch`
  only ADDS. **Two fetches may overlap** (a browser opening while MCP's `level_list` fetches): each
  collects into a list of its own, and `RegisterLoad` keeps the first entry when the same folder was
  registered during its metadata read, instead of throwing on the duplicate key.
- **A fetch over levels the cache already lists raises no `EntriesUpdated`**, so the menu browser asks
  its pending `--level` once on show as well as on every update; otherwise a level named by an MCP
  navigation after the editor had filled the cache never opened.
- **`LevelsCache` keys on the level's RESOLVED BASE** (a folder's full path, or the URI a builtin level
  hangs off), caches `LevelMetaInfo` per level, and exposes `List` + `EntriesUpdated` (UniRx
  `Subject<Unit>`) for UI to rebuild off. **That key is also the dedup**: one folder reached through
  two configured sources was once loaded once and then LISTED TWICE, because a cache hit fell through
  to the same `_list.Add` a miss did. It returns early, which also settles which source owns a shared
  folder - the FIRST that offered it, matching the order `RootScope` composes them in.
  `Clear(metaInfo)` is the special case used right after loading a level into the editor: it keeps
  only that one entry cached (so re-opening the level browser does not need to re-scan disk) while
  unloading every other cached entry's resources.
- **`LevelDeleteService` deletes a level the player is NOT editing**, which is a different operation
  from `EditorService.Delete`: there is no open level to dispose, only a row, a folder and whatever
  the player ticked to take with it. Busy slot, `LoadingStage.Deleting`, the folder FIRST (a process
  that dies midway then leaves orphans the Settings cleanup sweeps, rather than a level that plays and
  has silently lost its history), then the optional statistics and backups, then `LevelsCache.Clear()`
  **plus** `LevelsExplorer.Fetch` - `Fetch` only ADDS, so the row for a level that is gone would
  otherwise stay listed.
- **`LevelCacheCleanupService` + `ViewsUnmanaged/CacheCleanupView.cs` are the four buttons on
  Settings > Other.** Statistics and backups live outside the level folder on purpose, so they outlive
  it and nothing else collects what was left behind. **The plan is resolved BEFORE the confirmation
  and applied after it**: the question names a count, and counting again on confirm would name a
  different moment. An orphan sweep rescans every source and REFUSES on an empty result
  (`LevelCacheOrphans`, above). All four ask through `DangerousActionView`, the orphan sweeps included.
- **`StatisticsStore` and `LevelBackupService` carry the deletion half**: `ListStoredLevels`/
  `ListBackedUpLevels` (a directory listing, which is what "one file per level" was for),
  `DeleteLevelAsync`/`DeleteBackups` and `ClearAllAsync`/`ClearAllBackups`. Dropping the in-memory
  cache is not tidiness there but the operation itself - `_levels` holds the second copy,
  `TryGetBadge` answers a browser out of it, and `FlushAsync` would write it straight back over the
  file that was just removed. `StatisticsService` wraps them only to announce `BadgeUpdated`, and
  `Global` is `Reset()`, never reassigned, for the reason `LoadAsync` already records.

## Rows and cells

- **Three marks, each a picture.** The cell is 180px wide in grid layout, none needs translating, and a
  glyph (the padlock emoji, the check mark) is drawn by whatever font the platform resolves, at a
  different weight per device and in colour on some. The classes are named in the view and drawn in
  `LevelBrowserStyle.uss`; `SearchCell` takes a class and never learns the iconography.
- **A bot clear is a third answer.** The game's promise is that a bot cannot cheat (it produces the
  same `AvatarInput` a player does), so a bot clear is a real clear and the card says the level was
  finished, without claiming the player finished it (`LevelProgressBadge.ClearedUnassisted` carries
  what is read and the one case it can get wrong).
- **Every source has a ground of its own in both hosts** - a card is TINTED BY ITS SOURCE
  (`.browser-cell--source-<id>`, `--color-background-source-*`): the player's own levels keep the plain
  plate, builtin takes a cool cast, Workshop a slightly bluer one. It replaced a read-only tint only
  the editor asked for - the source is the fact behind it. The source id completes the class and a
  source with no rule in `LevelBrowserStyle.uss` keeps the plain plate. The class is written on every
  bind, both ways, because cells are pooled.
- **A cell gets its ground from the HOST surface, not from `SearchCell`.** In the editor the browser
  sits inside a `bg1` modal; on the menu it is laid straight over the live background, so
  `LevelBrowserStyle.uss` gives `.browser .search-cell` a plate and scales the cell up (the picture
  doubles, the type grows by half). Every one of those rules is scoped under `.browser` on purpose:
  the same element draws thirty-row pickers in the editor and must stay compact there.
- **Length and rating share the type slot**, in that order: one short token each, and a 180px grid cell
  has room for one line. Either may be absent (unrated, or metadata predating the duration field) and
  the separator goes with it. Progress takes the action slot, which this browser never used otherwise:
  the lock owns the badge icon, the source name owns the tag. A level nobody played draws nothing at
  all (a row of zeroes reads as played badly), and a confirmed level draws nothing in the badge slot
  (a mark on the ordinary case is noise).
- **The difficulty LEADS the type slot as a picture** (`SearchCell.SetTypeIcon`, a USS class from
  `DifficultyIcon.ClassOf`), moving with the length between the layouts. Never on the cover: the
  author refused anything covering a logo. An unrated level and a newer file draw nothing.
- **The newer-version word comes first**, ahead of every confidence state, because it is the only one
  that changes what OPENING does. It is answered off metadata alone (the browser never touches
  `level.json`), which is why the claim lives in that file: otherwise the word could only appear after a
  thirteen-megabyte read that already failed.
- **Chip state marks both on and off.** The shared `.search-filter` class is authored at opacity 0.55 and
  looks switched off by itself, so a chip that is on must say so.
- **Labels the view writes itself** (source chips, sort button, bar, the cells' source tag, confidence
  word and resolved level name) are read once from the table, so a language switch rewrites them; the
  uxml's bound strings follow on their own.
- **Names and descriptions are flattened to one line on the way to the screen.** They are the author's
  text and may carry newlines; `white-space: nowrap` stops wrapping but still honours a break in the
  string, so a three-line description made a three-line row and the ellipsis never appeared. The
  flatten is LENGTH-PRESERVING (one character in, one out): `SearchMatcher` scored the original string
  and `SearchHighlight` marks by index into it, so collapsing whitespace would move marks onto the wrong
  letters. Nothing is trimmed by count; the cell's width decides and the ellipsis says so. It allocates
  only when there is something to flatten.
- **`FormatDuration` prints the clock a player reads**, FLOORED (119.9 s reads 1:59; 2:00 would be wrong
  in the one direction a player notices). Three coarse buckets used to be a filter and are gone:
  "short" and "long" are relative to a library nobody has the same copy of, and the number is exact;
  the Filters window takes two absolute bounds for the same reason. The upper bound is
  `LevelFilterMath`'s, shared so the filter and the card agree on which lengths exist, and it is not
  tidying: a float past `int.MaxValue` lands on `int.MinValue` when cast and printed
  "-35791394:-08" for a builtin level whose blob was read one member out of step. Junk reads as no
  length like every other unknown.

## Search, order, bar

- **It reuses the search stack's VOCABULARY, not its pipeline.** `SearchCell` draws the rows,
  `SearchMatcher` ranks them, `SearchHighlight` marks the matched characters - so a level row looks
  and sorts like a shape row. It does NOT go through `SearchService`/`SearchIndexService`: that index
  is built around the CONTENTS of one level being edited, and registering levels as a thirteenth
  domain would put every level on disk into the editor's command palette.
- **Three fields, ranked title, author, tag**, all matched with the SAME matcher so "vrtkr" finds
  "vertoker" in a name exactly as in a title; a weaker second rule would make one query behave
  differently depending on where it hit. The tier keeps a weaker field below a stronger one, the score
  ranks within a tier, and the highlight lands on the title only (the one string a cell draws into).
- **One comparator, not five sorts**: every order but Relevance still has to break its own ties and the
  title breaks all of them, so the fallback is written once. Relevance ranks by first-hit field, then
  score, then title (an empty query is alphabetical for free). The other four IGNORE the score on
  purpose - a player who asked for the longest levels wants that list, not one nudged by how well each
  name matched - which is the cost of Recent being the default. Reversed turns the order's own key and
  nothing else: unknown length stays last whichever way lengths run, the title tie-break keeps A to Z,
  and every key is read from the row, resolved once per rebuild.
- **`LevelSort` has no direction in the enum** (a doubled menu would serve the reversed case with five
  more items where one button serves it for all); Relevance has none to turn. Recent is the default
  because the screen opens with nothing typed, so there is no relevance to rank by, and the wanted
  level is overwhelmingly the one last worked on; alphabetical was the old answer to the same empty
  field and says the least on a folder of two hundred levels. A typed query therefore only FILTERS.
  Ordering is FIVE orders plus a session `Reversed` flag (`LevelSort`, one comparator in `Compare`).
- **Recent sorts by when `level.json` itself was last written, and the date is CARRIED, not
  computed** - `LevelMetaInfo.ModifiedUtc`, one file probe during the scan that is already walking the
  folder (`PathUtils.GetLevelModifiedUtc`, beside `IsLevelProtected` and there for the same reason).
  The browser re-sorts on every keystroke; stat-ing the disk per comparison would be O(n log n) file
  probes while somebody types.
  - **The LEVEL DOCUMENT, not the folder and not `metadata.json`.** A folder's timestamp moves for a
    cover swap or an autosave, and `metadata.json` is written by a rename too - neither answers "when
    did the author last work on this".
  - **Three places stamp it themselves**, because nothing re-reads the file afterwards:
    `EditorService.CreateLevelAsync`, `EditorService.SaveInternal` (`WithModifiedUtc`) and
    `LevelCopyService.CopyAsync`. `LevelsCache.Clear(metaInfo)` keeps the OPEN level's info across the
    scan that follows, so a save that did not move the number would leave the level the author has
    just been editing sorted by when they opened it.
  - **A level the game ships has no file to ask**, gets the default date, and sorts last - which is
    where it belongs in a newest-first list and costs no special case in the comparator.
  - **The cost is stated rather than discovered**: with Recent live a typed query FILTERS but no longer
    RANKS, exactly as Duration and Progress already behave. Best match is one menu item away.
- **Two refresh events differ in cost**: `RefreshRequested` redraws levels already in hand, while the
  other sends the host back to its sources (a folder walk and a metadata read per level). Folding them
  together would rescan the disk while somebody types.
- **One rebuild per frame**: a scan publishes levels one at a time (`EntriesUpdated`), the cover pass
  repaints once per cover (`LoadLogos`) and the statistics prefetch announces every level
  (`BadgeUpdated`); each used to re-filter, re-sort and rebind every cell, which is O(n^2) while a
  folder loads. `Refresh` only records and schedules, and the scheduler item is the dirty flag over the
  host's live list. The query is debounced (`SearchDebounceMs`), and emptying the field is not. Titles
  and progress are resolved once per rebuild into the row, never inside the comparator.
- **The sort menu drops from the BOTTOM-LEFT of its button** (opened by a click, not by a hold, so it
  must read as the control answering), and marks the current order by DISABLING it: `ContextMenuItem`
  carries no checked state and a glyph for one is what the marks stopped doing. The button says which
  order is live (a picture alone would leave "sorted by what" answerable only by opening the menu);
  the direction button flips its arrow while reversed and greys out for Best match.
- **The bar says how much is hidden**: the count of narrowing Filters-window groups rides on the
  Filters button, "shown of total" follows the sources, Reset appears only while something is on, and
  the empty line says nothing-on-disk vs nothing-let-through.
- **Source chips**: one per source that exists, none for a single one in the editor's bars (the
  `SearchFilterBar` rule), yet the browser SHOWS the row for one source because the chip also answers
  "where do these levels come from" and a build that ships levels has two sources whether or not both
  are on. Every source starts ON; what was muted is kept across screens (the filter outlives the view),
  pruned to the sources this build has and dropped entirely if that would leave nothing listed.
  - **Built from the sources that exist, not from an enum** - which of them a build has is its
    `BuildSpec`'s decision (`Core`'s `ILevelSource`), so a closed set would have to name every store
    this game ever ships to.
  - **The last live chip refuses to switch off**, since a browser showing nothing reads as broken
    rather than as filtered.
  - **Every chip starts ON** rather than the player's own source alone (the old default, on the
    grounds that opening on everything mixes the levels somebody made with the ones the game shipped):
    a level that is present and not listed reads as a level that is GONE, and the chip explaining why
    is the one thing somebody hunting a missing level does not think to press. Narrowing is the press -
    the direction that fails safely.

## Filters window

Everything else a list narrows by is in the Filters window (`ViewsUnmanaged/LevelFiltersView`,
root-registered beside `LevelDeleteView` so both hosts reach it; `SHARED_UI.md`, "App-wide modals"):
AI declaration, length bounds, progress, played recently, age cap, protected, newer, and tags. **The
whole state is a `LevelFilter`** - query, sort, direction and muted sources included - held per host
by the Root singleton `LevelBrowserStates`, so it survives a trip to the game and back.

- **Session-only, never persisted** (see "Hosts and state").
- **The predicate is `LevelFilterMath.Matches`, pure** (`Tests/LevelFilterMathTests`), over
  `LevelFacts` read once per level per rebuild. A level whose metadata was NOT read (`NewerFile`) skips
  every metadata group - its placeholder carries no tags, rating or length, and dropping it would hide
  a folder the player can see on disk.
- **Length compares the FLOORED seconds**, the number the card prints, and the two bounds are absolute,
  never buckets. `LevelFilterMath.MaxDurationSeconds` is the one bound the card and the filter share.
- **AI is three states, never two**: `AiGeneration.NotSpecified` is its own chip, and a level counts as
  AI when `ContainsAiContent()` says so, resources included.
- **The last AI or progress chip still on refuses to switch off**, like the last source chip: every
  level is in exactly one of each, so an empty set shows nothing and reads as broken.
- **Tags cycle off, require, exclude** (`SearchFilterBar`'s order), compared case-insensitively. An
  untagged level is never excluded and never satisfies a requirement. A tag gone from the list keeps
  its chip while it has a state, since that chip is the only way to clear it.
- **Progress and Played recently need a progress source**, so the editor's window hides them and the
  predicate ignores them there.
- **Live apply**: the window edits the filter in place and the list behind the backdrop is the
  preview; Done carries the count. The bar shows the active count on the Filters button, "shown of
  total", and Reset while anything is on.
- **`LevelFilterMath` is one predicate with no UI**, so every rule combinable in the Filters window is
  pinned by `Tests/LevelFilterMathTests` rather than by clicking. A level whose metadata was NOT read
  skips every metadata group: its placeholder carries an id and nothing else, so "no tags", "unrated"
  and "unknown length" would be claims nobody made, and dropping it would make a folder visible on disk
  vanish. Only the source and the newer-version switch, which are facts about it, apply. Length is
  compared as the card shows it, floored to whole seconds, or a bound of 1:59 would hide a level whose
  card says it is inside the range.
