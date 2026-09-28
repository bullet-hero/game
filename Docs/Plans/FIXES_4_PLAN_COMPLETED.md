# Fixes, round 4

**Status:** DONE (2026-09-20). Every item in all three buckets is closed. The Hard bucket produced
four plans of its own, each completed and kept: `PASTE_LAYER_SEARCH_PLAN_COMPLETED.md`,
`AUTOSAVE_SPIKE_PLAN_COMPLETED.md`, `TIMELINE_ELEMENT_COST_PLAN_COMPLETED.md` and
`FEATURED_RESOURCE_CREDIT_PLAN_COMPLETED.md`. Two of them carry **verification outstanding** inside
themselves - the timeline cost plan has never had its frame times re-measured, and the resource
credit plan's by-hand list is undone; both need Play mode. The theme grid and the prefab root were
closed without a plan file, the reason recorded on the item.

The author's fourth pass over the in-game editor, written the same way as
`Docs/Plans/FIXES_3_PLAN_COMPLETED.md`. Like `TODO-TRIAGE.md` this is a **queue, not a plan** - it
sorts the items by how a session should approach them, and an item becomes a plan in `Docs/Plans/`
only when someone takes it and it needs steps.

Three buckets, and the bucket decides the working mode:

| Bucket | Mode | Batching |
|---|---|---|
| [Easy](#easy--auto-mode-one-batch) | auto | all of them in one pass |
| [Medium](#medium--plan-mode-one-batch) | plan mode | one plan covering the whole bucket |
| [Hard](#hard--one-plan-each) | plan mode | **one plan per item**, never merged |

## Easy - auto mode, one batch

Localized, single-surface changes. No design decision left to make.

- [x] Menu objects (the arena the player dodges in) must draw **above** the avatar - it sits between
      layers 0 and 1 now, so the background arena's own layers have to move above that band.
- [x] Autosave must not play the save sound. A periodic sound every few minutes is noise, and the
      manual `Ctrl+S` keeps it.
- [x] Russian localization, object creation: drop the word "объект" from "добавить пустой объект" -
      just "пустой". Tautology beside the menu it already sits in, and it reads badly.
- [x] Text field caret (everywhere in the game) is black and must be white - the style never reached
      the caret itself.
- [x] Invert the scroll direction in every horizontal timeline: wheel up scrolls **forward**, wheel
      down back. Everything else about it works.
- [x] Lower the `Layer` field's dragger sensitivity by a factor of 3-4.
- [x] The saving spinner's pivot is wrong, so the circle wobbles instead of spinning in place.
- [x] Camera shake: the styles never applied to its sliders.
- [x] Camera shake: the overall intensity number must default to `0`.
- [x] Camera shake: a new key must be created as `Constant`, not `Linear`.

## Medium - plan mode, one batch

Cross-surface behaviour: timeline interaction, drag rendering, modal wiring, startup state. One plan
for the whole bucket is enough; they share the same few surfaces.

- [x] Flattening a prefab is recursive today (it flattens nested prefabs too) and must flatten only
      the **top** level. The confirmation modal gets a `Recursive` checkbox with a `?` hint
      explaining it, **always `false` when the modal opens**: `true` is the current behaviour,
      `false` the new non-recursive one.
      *Non-recursive needed more than dropping the recursion: a nested copy's `ObjectIds` names ids
      in the outer TEMPLATE's scope, so it is rebased through the outer table into host ids and stays
      a genuine placement. One that cannot be named is flattened with its chain instead.*
- [x] `Del` on the keyboard sometimes fails to delete a prefab, while the UI button in the same state
      works. The shortcut path and the button path disagree about something.
      *`DeleteSelectionService` passed one buffer as both roots and output, and `DeleteSubtrees`
      cleared it first - Del deleted no OBJECTS at all (keyframes, audio and beat still worked).*
- [x] Clicking exactly on the playhead line in a timeline creates the keyframe somewhere to the
      **left** - and it happens off the line as well. The click-to-frame mapping is off by a fixed
      amount.
      *Half a cell: drawing puts frame F in `[F, F+1)`, the click rounded, so its pre-image was
      `[F-0.5, F+0.5)`. One shared `TimelineItemGeometry.ToFrameCell` (floor) now.*
- [x] Dragging objects makes them blink: they snap back to the original position for a frame and
      then follow again. Needs investigation before a fix.
      *`Draw` rewrites every element's transform from the model and nothing put the gesture preview
      back; a viewport drag executes an operation at pointer-down, which rebuilds every timeline.*
  - [x] The same happens to keyframes - they travel back and forth as if something re-emits the row
        mid-drag. Looks like one UI-refresh defect behind both.
- [x] Dragging objects far enough **up** stops them rendering while the mouse still holds them.
      Functionally the drag is correct, so this is almost certainly element virtualization / culling
      against the viewport.
      *It was: the viewport query answers from the item's MODEL lane, which a drag does not move.*
- [x] Vertical timeline: draw a line between layers 0 and 1, in the avatar's blue, separating
      background from foreground. Level timeline and Prefab timeline only.
  - [x] Colour that same boundary line correctly in the ordinary (horizontal) timeline too.
  - [x] Debatable, decide before doing: shift the default visible layers from `0 … 10` to `1 … 10`.
        **Decided: keep `0 … 10`.** The boundary line makes the split visible, so moving the range
        would only hide a valid lane.
- [x] Changing the timeline zoom renders one frame at the new scale and the next frame throws the
      viewport back to its old position. Visual only, still worth fixing.
      *The deferred replay was a scroller value computed against a `StartReservePx` the zoom itself
      moves; the ANCHOR is deferred now and converted at the moment of the write.*
- [x] In the input panel it is not only the buttons that swallow a click on empty space: there are
      stretched, invisible visual elements (mostly on the left) blocking input. Remove them properly
      rather than by hit-testing around them.
      *`picking-mode="Ignore"` on all 31 layout containers inside `input-panel` - it is not inherited.*
- [x] On level load, the default collapse mode inside the timeline and the hierarchy is *partial* -
      check that it actually applies and refreshes correctly at startup.
      *It was not partial anywhere: the defaults were `Collapsed`/`Expanded`. Both are `Partial` now;
      the apply path itself was already correct. An existing `settings.json` keeps its old values.*
- [x] Camera shake: add a checkbox to the shake UI synced with the overall intensity slider - `0` is
      `false`, anything else `true`; ticking it restores `1` or the last non-zero value.
- [x] Camera shake: eases appear not to be applied to shake values at all.
      *`ShakeState.lerp` never interpolated `intensity` - it took the start key's value, so a fade
      authored 1 → 0 never faded whatever the ease said.*

## Hard - one plan each

Every item here gets its **own** plan in `Docs/Plans/`. Do not merge them.

- [x] **Paste picks a layer without looking inside a collapsed subtree.** It now accounts for folded
      objects, but only finds the topmost object at the level it looks at and pastes above it - it
      has to search *inside* for a free lane, and preferably check the frames there too. This is an
      algorithm change: it must stay efficient and must not throw the pasted object straight out to
      layer 100. - `PASTE_LAYER_SEARCH_PLAN.md`.
- [x] **Credit the authors of external resources, not only of levels.** Competitors state the music's
      author explicitly. This is a UI question rather than an editor one - concretely the level
      preview: where the resource authors go and how they read beside the level's own author.
      Done: `Docs/Plans/FEATURED_RESOURCE_CREDIT_PLAN_COMPLETED.md` (the music line; the browser
      card and an in-run splash stay separate items).
      *The design question was never "where", it was "which resource": `metadata.json` cannot know
      which track is the music, so the RECORD says it about itself (`ResourceMeta.ResourceFeatured`,
      generic rather than audio-only). A level holding exactly one audio record gets the line without
      the flag, which is what makes every level authored before it benefit.*
- [x] **Theme editor: the 8 × 8 grid is broken.** The 40 → 56 cell bump (`44963b48`) resized the
      ThemeRef picker grid correctly (496px, `flex-shrink: 0`, no fixed height) and left the theme
      editor grid at an exact 480 × 480 - 8 × 60 with zero slack and the default `flex-shrink: 1`, so
      the eighth cell wrapped. The editor grid now mirrors the picker’s line; no plan file needed.
- [x] **Autosave spikes and briefly freezes the frame**, badly on levels over ~0.5 MB, although it
      already runs off the main thread. Find what is still synchronous and push it further into the
      background.
      Done: `Docs/Plans/AUTOSAVE_SPIKE_PLAN_COMPLETED.md`.
- [x] **The prefab root cannot be selected.** Its keys cannot be edited, and the Prefab timeline has
      the same problem: clicking it does not select the object there, although its inspector works.
      *One guard, and everything downstream was already root-aware. `ObjectId.PrefabRoot` is `-3`, so
      `IsValid()` - "an id the level can mint" - answers false for it, and `SelectionService.Select`
      dropped every attempt on the floor: the root row, the inspector's "select the root" button,
      arrow navigation and `OpenAndHighlight`'s own post-enter selection. No plan file needed.*
- [x] **Timeline rendering cost with ~1000 objects.** Unfolding everything cost a 1-2 s hitch and
      then 40-45 ms frames; folding back left 9 ms frames where the editor had been holding a steady
      4 ms (vsync). Two separate tasks: optimize the direct rendering of timeline elements (most of
      them overlap each other, and display precision must not degrade), and find out why the created
      elements keep costing ~5 ms per frame after they return to the pool. -
      `TIMELINE_ELEMENT_COST_PLAN_COMPLETED.md`.
      *The second half was already measured elsewhere: `display: none` leaves an element in the
      panel, and UI Toolkit's `UpdatePanels` walk visits it every frame. The pool never dropped one,
      and a hidden tab never gave one up. Both now do. The first half is per-lane occlusion, which
      needed the clips' z-order specified before anything could be culled.
      **The frame-time re-measurement is outstanding** - it needs Play mode.*
