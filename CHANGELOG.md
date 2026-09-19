# Changelog

## [Unreleased]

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
