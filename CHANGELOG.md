# Changelog

## [Unreleased]

- `Q W E R T` switch the bottom panel's five timelines, left to right: level, local, audio, events,
  prefab. A press opens the panel it names rather than declining on a shut one, which is the whole
  difference from the tool keys beside it
- Tap Tempo ships with no key. It had `T`, which the tabs took; tapping is done in the Beat Grid
  window, still on `Shift+T`, and the binding is one row in Settings > Keybindings for anyone who
  wants it back
- `0` is an eighth gizmo rung that draws nothing at all - the selection stays selected, and neither
  the handles nor the marching-ants border are on top of it. `1` keeps the border
- An autosave saves the LEVEL as well as writing its copy to `backups/`, and says so in one console
  line instead of two. It was a copy alone, so an editor left running all evening had every edit in
  `backups/` and none of them in the file the level browser lists
- Clicking the last cell of the local timeline makes a keyframe on frame 60 of a 60-frame object,
  not on 59
- Packing a selection into a prefab puts its lowest root on layer 1, not on layer 0, which is
  `Prefab.Root`'s own. Every effective layer is unchanged - the placement takes the step the content
  gave up
- The parent picker opens with `In Frame` already on, outside Prefab Mode where nothing is simulated
  to be in a frame
- A generator's parameters are coloured by section: Main on the link blue, Additional on the warning
  amber, captions included, so a group is readable from any row rather than only from the one under
  its header
- The bot's debug overlay goes away with the preview player. A driver outlives the avatar it drove,
  so it went on drawing the last decision anything acted on

## gv 0.11.2 - 2026-09-18

sv 0.11.2 · mg 1

- The fold button is a mode now, not a bool: one button per surface cycling
  `Expanded -> Partial -> Collapsed`, where "partial" is a mask of object kinds that open by
  themselves. Holding the button edits that mask, which also lives in Settings > Game Editor >
  Interface
- The frame hierarchy and the object timelines ride on one expansion state or on two, by
  `SyncTimelineExpansion`. Their initial rungs disagree on purpose - a timeline opens expanded,
  because folding there removes rows instead of merely closing them
- Audio is decoded whole in an editor session on every platform, phones included, and kept
  compressed in a game on mobile only. An editor reads its audio, and a compressed clip draws no
  waveform and seeks to the nearest packet instead of where it was asked to
- The reflex bot's `SamplingMarginRadii` is 1, down from 12. At 12 the cap was above every
  half-diagonal a corpus camera produces, so the bot rasterized itself at up to 13x its real size and
  a screen of small objects painted the field solid red
- `.nav-visible` goes on the active layer instead of the panel root, where a class flip re-matched
  every selector against the whole subtree - 119 ms on the editor screen each time WASD moved the
  preview avatar
