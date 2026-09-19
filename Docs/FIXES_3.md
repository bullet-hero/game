# Fixes, round 3

**Status:** Easy done (2026-09-19). Medium done (2026-09-19) except the two items that moved to
Hard and the two viewport symptoms noted below; the plan is
`Docs/Plans/FIXES_3_MEDIUM_PLAN_COMPLETED.md`. Hard open.

The author's third pass over the in-game editor. Like `TODO-TRIAGE.md` this is a **queue, not a
plan** — it sorts the items by how a session should approach them, and an item becomes a plan in
`Docs/Plans/` only when someone takes it and it needs steps.

Three buckets, and the bucket decides the working mode:

| Bucket | Mode | Batching |
|---|---|---|
| [Easy](#easy--auto-mode-one-batch) | auto | all of them in one pass |
| [Medium](#medium--plan-mode-one-batch) | plan mode | one plan covering the whole bucket |
| [Hard](#hard--one-plan-each) | plan mode | **one plan per item**, never merged |

## Easy — auto mode, one batch

Localized, single-surface changes. No design decision left to make.

**Done.** Three of them took a decision the item did not carry, and each was the author's:
`T` went to the `pfb` tab and Tap Tempo ships UNBOUND (the Beat Grid window is where tapping is
actually done, and it keeps `Shift+T`); the generator form is coloured BY SECTION, Main on the link
blue and Additional on the warning amber; and the libraries are fetched when Level Settings opens
and no more often than that - the browser modals already fetch on their own Show, and a poll beside
them would race their own Fetch into duplicate rows.

- [x] Clicking the edge in the local timeline creates the keyframe on frame 59 instead of 60 —
      the object is 60 frames long, so the last cell is 60. Off-by-one against the frame origin.
- [x] Bind `Q W E R T` to the timeline tabs, in order: `lvl`, `lcl`, `aud`, `evt`, `pfb`.
- [x] Add a `none` tool on key `0` — behaves like `1` (selection) but draws no selection outline on
      the object. Sits last in the tool strip; needs its own icon.
- [x] Default colour for a new marker is red — change it in the SDK too.
- [x] Prefab Mode has no preview, so the local timeline's playhead arrow is useless there — hide it
      for the duration of that mode.
- [x] Frame hierarchy, the collapse button: the arrow's pivot is on the side rather than in the
      centre, so it shifts sideways when pressed.
- [x] Logo field tooltip: state the recommendation (~512 × 512 px, PNG) and highlight the numbers
      and the extension. Not word for word — carry the sense.
- [x] Parent picker modal: the `In Frame` filter is on by default, always.
- [x] Generator parameters under the `Main` and `Metadata` tabs read as one undifferentiated block.
      Add colour separation — mainly on the label above each field; there is a lot of room here,
      simply make it colourful enough to parse.
- [x] Refresh the resource libraries when the Level Settings window opens, and while it is active.
      Everything else already refreshes correctly.
- [x] Creating a prefab out of a multi-selection distributes the objects starting from layer 0.
      Layer 0 must never be occupied — iterate from layer 1. It is confusing the first time.
- [x] Autobackup must also save the level itself (as `Ctrl+S` does), and the two emit **one**
      console message, not a separate "backed up" and "saved".
- [x] Bot debug data keeps drawing after the player has been explicitly turned off.

## Medium — plan mode, one batch

Cross-surface behaviour: per-timeline state, prefab mode, viewport interaction. One plan for the
whole bucket is enough; they share the same few files.

**Done.** Four items took a decision the item did not carry, and each was the author's: a lane
hidden by a fold counts as FREE when a create picks a layer (so the object lands where it was
clicked, overlapping hidden content being what the fold already trades away); the tool is stored
PER TAB with a setting deciding whether a switch resets it to Selection, default on; the editor's
own playback fader covers the level's music and tracks and nothing else; and deleting a resource
asks only when something still points at it, a resource nothing references going straight
through.

**Two viewport symptoms are marked done on their cause rather than on the symptom**, and want a
re-check: the local timeline's zoom was destroyed by `ReclampScale` re-clamping the CURRENT scale
while `ClearBoundTracks` collapsed the content to one frame, which is now re-clamped from the
author's own REQUEST; and "scrubbing in the local timeline throws the global one back to the
start" has no mechanism in the viewport code at all (nothing shares scroll or zoom state) but is
exactly what the authored-span loop range did to the PLAYHEAD - the same defect as the autoplay
item below. If either still happens, it is a different bug and needs its own pass.

- [x] Creating an item in the timeline must take the **current collapsed state** into account when
      computing its layer.
- [x] Scaling inside the local timeline resets on its own sometimes. If it cannot be prevented, route
      it through an explicit "reset view" instead.
- [x] After leaving a prefab, children are still drawn — even in the "partial" mode.
  - [x] The partial-collapse modal is not wired up: it is empty and its close button does nothing.
- [x] Dragging an item in the timeline: holding it near the edge for a moment scrolls the viewport
      that way (the usual editor affordance).
  - [x] Same during rect selection, but with no delay at all.
- [x] Leaving rect mode for selection mode must keep the multi-selection.
- [x] Deleting **any** resource that still has references must warn first (confirmation modal).
- [x] Reset currently resets the viewport position of the other timelines too — each reset is
      per-timeline.
- [x] Scrubbing in the local timeline sometimes throws the global one back to the start. Each
      timeline's viewport is its own; their positions are allowed to differ.
- [x] Editing tools are per-timeline as well, and reset to selection when the timeline changes —
      behind a setting, default `true` (i.e. do reset).
- [x] Add editor playback as its own volume slider (defaulting to the same value as the game).
- [x] Store the default collapse mode in the settings (expanded / partially collapsed / collapsed),
      applied on entering the editor. Separate settings for the timeline and for the hierarchy.
- [x] Local timeline, a prefab's child: after growing the prefab parent's frame range and then
      editing the child, autoplay (the local timeline loops) took the edges **without** the override
      made on the parent, so the last 60 frames could not be played back — it snapped to the start at
      frame 300. Paused scrubbing behaves correctly, and so does the level timeline.
  - [x] The inverse case, outside a prefab: shrinking the parent to 60 leaves the child playing as
        90. The bug is wider than it first looked.
- [x] Copying and pasting an object whose parent is the camera must re-parent it to the camera. The
      rule may be worth extending to ordinary objects — proposals wanted before that part is done.
- [x] Overlapping objects in the world iterate on repeated clicks at one point. Do the same in every
      timeline, for objects and for keyframes.
- [x] The prefab source picker modal should be a **list**: these have no icons and cannot have any.
      Show the object count (root included), the name and whatever else is actually useful; drop the
      current useless fields.

## Hard — one plan each

Every item here gets its **own** plan in `Docs/Plans/`. Do not merge them; several touch the level
model, which cannot be migrated after release (rule 11 buys the freedom to break it *now*).

- [x] **Where the player lives**: settled on `0 … 1` (2026-09-19). The default layer an object is
      created on is now BEHIND the avatar, which is the side the one thing that must stay readable
      belongs on, and it matches Afterbeat, whose whole Default band is behind its own player.
      `ValueRules.LastLayerBehindPlayer`/`FirstLayerAbovePlayer` are the two edges and the Afterbeat
      crossing reads them too. The timeline's default visible range **stays** `0 … 10`: that widening
      was a consequence of the other answer, and under this one the player line is already inside the
      default window while real content still expands the lanes downwards on its own.
- [ ] **A prefab inside a prefab** cannot be edited. The reason it was forbidden is no longer
      remembered; make it possible again.
- [ ] **Dragging a parent must carry its children.** Children of a prefab are already bound to the
      prefab and behave exactly as wanted — ordinary objects must do the same. Dragging changes the
      parent's frame span; the children's spans are local, so they must not change but must update
      automatically. This is a bug, and it needs its own plan.
- [ ] **The inheritance limit is 16** and the core throws past it. The editor must refuse to build
      such a hierarchy — block the operation when its result would exceed 16 parents. New feature,
      and this is its first use.
- [ ] **Name every colour in the theme resource.** Displaying colours without names is too hard to
      work with.
- [ ] **Random resolves per number, not per value.** Specifying a random currently rolls each
      component separately; it must be possible to roll **one** number for the whole value. Best
      option: a new type that everything else derives from, leaving the numeric enum stable.
      Preferably available for every key type — produce the full list before starting, and do not
      forget the whole UI surface it needs.
- [ ] **Multiselect does not work in Prefab Mode at all**, and rect selection (the level
      timeline's Marquee) is missing there because of it. Fix the selection first: the Prefab
      timeline highlights exactly one object today, which is a recorded decision, so reversing
      it reaches `SelectionService`, the inspector and the Local timeline at once. Moved out of
      Medium on 2026-09-19.
- [ ] **Entering the game and returning to the editor produces bugs.** The camera and the
      selection disappear (services look broken) and the player is not rendered. The cause is
      unknown — the round trip deliberately keeps the level in memory and swaps scopes, so this
      needs empirical diagnosis of the scope lifecycle before anything is changed. Moved out of
      Medium on 2026-09-19.
- [ ] **Final analysis of the level model**: what else is worth fixing for version 1. There is no
      release yet, so anything may still be changed. Some items are meant for a model update and some
      would break the game at the first sign of trouble — the game can always be updated, the level
      model cannot.
- [ ] **Level `3a3c260c-5d3f-41ff-a660-80c54cf9feda`** was built by hand and must not be lost. After
      the model changes land, fix its JSON by hand. Bumping `mg` is forbidden — this is not a release.
