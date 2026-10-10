# Level browser

One browser, `Services.Shared/Levels/LevelBrowserView`, hosted by the menu's `LevelsView` and the
editor's `EditorLevelsView` over one `LevelBrowser.uxml`. What each host keeps, the filter model, the
ordering and the pooled-cell rules are in `Assets/Code/Services/Shared/Levels/CLAUDE.md`; this file
holds the reasons behind the smaller decisions the code carries as one-line pointers.

## Hosts and state

- **`LevelBrowserStates` is a Root singleton** because the browsers are not: each lives in a screen
  scope torn down on every trip to the game, and a filter held by the view went with it. One state per
  host, since the two lists answer different questions (what to play, what to edit) and the editor's
  has no progress to filter by. `LevelFilter` is session state and never written to disk: a restart
  starts clean (a remembered filter hides levels from somebody who forgot asking), and keeping it out
  of `UserSettings` leaves the settings model and its generation untouched.
- **The progress source is optional and its absence is the feature.** Only the menu hands one over;
  with none, no badge is drawn and no statistics file is opened, which is what "the editor lists
  levels without loading anything about them" means in practice.
- **The delete policy is the host's answer** (the menu asks only whether the level is writable; the
  editor also refuses the open level). Absent means nothing is deletable.
- **`LevelWritability` decides opening for editing and deleting** from the browser (one rule, not two
  copies). The FOLDER is checked first, since it cannot be absent, and `ILevelSource.IsWritable` then
  covers a workshop folder with no extra branch (it depends on the level being attributed to a source,
  which is scan state). A folder with no resolvable source is treated as writable: the only thing
  downstream does with a "no" is refuse, and refusing the player's own level because a scan had not
  attributed it yet is worse; the destructive caller additionally requires the folder.
- **`LevelCacheOrphans` refuses on an empty known set.** Statistics and backups live outside the level
  folder so progress survives zipping, sharing and deleting; they outlive the level too. The known set
  comes from a scan of every source, which comes back empty for reasons unrelated to owning no levels (a
  folder not yet created, a permission failure, a cancelled walk, a source that threw); treating that as
  "every file is an orphan" would delete the device's whole history from a button promising a cleanup.
- **`LevelCardMenuItems` is a static returning values** for the reason `ShapeMeshGraph` is: UI Toolkit
  dispatches events only for a control on a live panel, and what it decides is which row deletes
  files. Both browsers pass different `canDelete` answers and actions but may not offer a different
  SET of rows or name them differently. A level that may not be deleted KEEPS the row, greyed: a menu
  that silently shrinks reads as broken, while a greyed row is information.
- **The pooled cells register their gestures once**, in `EnsureCells` (a cell is rebound per keystroke,
  so per-bind registration piles up for the session). Hold and right click open the same menu: a hold
  works on every pointer and a right click is the fast way on a desktop.
- **The click handler tests `button > 0`, not "not left".** `UINavigationService` builds the pad's
  submit `ClickEvent` and an event built rather than dispatched from a device carries `button = -1`
  (the setter is `internal`); rejecting "not left" turned away the pad, which could focus a card and
  never open it.
- **The context menu belongs to the panel** and outlives the screen that opened it, so every host
  calls `CloseMenu()` when it hides, or a menu of level actions stays over whatever comes next. The
  Filters window is the panel's too.
- **The layout classes go on the element carrying `.browser`**: `<ui:Instance>` makes what a host
  resolves by name a `TemplateContainer`, and writing `browser--grid` on it left the inner
  `browser--list` in place, both matched the content-container rule at one specificity and the later
  rule won.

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

## Rows and cells

- **Three marks, each a picture.** The cell is 180px wide in grid layout, none needs translating, and a
  glyph (the padlock emoji, the check mark) is drawn by whatever font the platform resolves, at a
  different weight per device and in colour on some. The classes are named in the view and drawn in
  `LevelBrowserStyle.uss`; `SearchCell` takes a class and never learns the iconography.
- **A bot clear is a third answer.** The game's promise is that a bot cannot cheat (it produces the
  same `AvatarInput` a player does), so a bot clear is a real clear and the card says the level was
  finished, without claiming the player finished it (`LevelProgressBadge.ClearedUnassisted` carries
  what is read and the one case it can get wrong).
- **Every source has a ground of its own in both hosts**; the source id completes the class and a source
  with no rule in `LevelBrowserStyle.uss` keeps the plain plate.
- **Length and rating share the type slot**, in that order: one short token each, and a 180px grid cell
  has room for one line. Either may be absent (unrated, or metadata predating the duration field) and
  the separator goes with it. Progress takes the action slot, which this browser never used otherwise:
  the lock owns the badge icon, the source name owns the tag. A level nobody played draws nothing at
  all (a row of zeroes reads as played badly), and a confirmed level draws nothing in the badge slot
  (a mark on the ordinary case is noise).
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
- **Two refresh events differ in cost**: `RefreshRequested` redraws levels already in hand, while the
  other sends the host back to its sources (a folder walk and a metadata read per level). Folding them
  together would rescan the disk while somebody types.
- **One rebuild per frame**: a scan publishes levels one at a time, the cover pass repaints once per
  cover and the statistics prefetch announces every level; `Refresh` only records and schedules, and
  the scheduler item is the dirty flag over the host's live list.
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
- **`LevelFilterMath` is one predicate with no UI**, so every rule combinable in the Filters window is
  pinned by `Tests/LevelFilterMathTests` rather than by clicking. A level whose metadata was NOT read
  skips every metadata group: its placeholder carries an id and nothing else, so "no tags", "unrated"
  and "unknown length" would be claims nobody made, and dropping it would make a folder visible on disk
  vanish. Only the source and the newer-version switch, which are facts about it, apply. Length is
  compared as the card shows it, floored to whole seconds, or a bound of 1:59 would hide a level whose
  card says it is inside the range.
