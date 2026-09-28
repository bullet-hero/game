# UI sound - design record

> **Status:** built and shipped; recorded 2026-09-11.

What the game says out loud when a player presses something, and why the editor says almost nothing.

## Where it started

Half the feature already existed and had existed for a while. `UserSettings.Audio.UI` was in the
SDK, the **UI** slider was on Settings → Audio and wrote `settings.json` across sessions, and
`AudioApplier`'s own header said the rest:

> UI IS NOT WIRED, and not by oversight: the game plays no interface sounds at all yet … The
> setting is kept because the moment one is added it is the knob for it; there is simply nothing for
> it to attenuate today.

So this was not "add sound", it was "write the half that was deliberately left out".

The material was already in the build, too. The two Kenney sets (`AudioResourceId` 1-100
`kenney_interface-sounds`, 101-121 `kenney_ui-audio`) ship as game audio presets reachable from
`GameResources.AudioPresets`, are CC0, and are already described in `Assets/Settings/Licensing`. An
interface sound therefore costs **zero additional bytes** and zero additional licensing work - which
is also the argument against shopping for "nicer" clips: anything else has to be packed.

## The four decisions

**1. One service for every non-level sound, not a second one for the interface.**
`EditorAudioService` was already a pool of `AudioSource`s for auditioning a level's audio resources -
the one thing in the project that owned an `AudioSource` outside a level - and it was registered
in `EditorScope`, so it died with the editor screen. It was promoted whole to `RootScope` as
`AppAudioService`: same pool over `GameResources.TrackPrefab`, same `ITickable` sweep, same
`Finished` observable (its three preview consumers depend on the exact contract - `Play` hands back
the live source and they drive Pause/Resume/Stop through it). A pool owned by a screen cannot make
the sound of leaving that screen.

**2. Classification by USS class, resolved once on the panel root.**
`HintRouter` already proved the shape: one registration on `ScreenPanel.Root` serves every screen,
every modal and every pooled row, because they are all descendants of it. `UiSoundRouter` copies it.
What a control sounds like is read from the class it already wears (`.btn1` → Click,
`.btn-icon--close` → Close, `.btn-dangerous1` → Drop, …), the same call the `--radius-*` scale
makes: a rule picks the rung its ROLE sits on. **An unrecognized element is silent**, which is what
makes the sound mean "you hit something pressable" rather than "you pressed".

The alternative was a subscription per view. There are over 190 view files in `Services.*`, 144 of
them in the editor, plus rows built at runtime.

**3. The editor sounds its OUTCOMES and never its actions.**
A player meets a menu button a few times a session; an author meets the editor's toolbar, inspector
rows, timeline clips and hierarchy rows for hours, and the same rate of feedback is fatigue rather
than information. So the editor says: it saved, it refused, it stepped back, it removed something,
it changed mode - and nothing else. No click, no hover, no open, no close.

Deliberately silent there: viewport clicks, gizmo drags, timeline drags and scrubbing, hierarchy
rows, field edits, the transport, and beat tapping. The first group is a stream of events rather
than an act; the last two would play over the music they exist to work against.

**4. No variation.** One clip per role, no random pick out of the five clicks the library ships, no
pitch jitter. The author's own words: it must not draw attention, it must accompany. A varied click
is a click somebody listens *to*.

## The second pass on the clips

The first selection was picked by reading names and file sizes, and it did not survive being heard.
What replaced it, and the two things that changed shape with it:

| Role | Was | Is | Gain |
|---|---|---|---|
| Click | `click1` | `click_002` | 1.0 |
| Hover | `rollover1` | **silent** | - |
| Back | `back_001` | `tick_002` | 0.85 |
| Switch | `switch1` | `click_004` | 1.0 |
| Select | `select_001` | unchanged | 0.9 |
| Open | `open_001` | `glass_005` | 0.6 |
| Close | `close_001` | `glass_006` | 0.6 |
| Confirm | `confirmation_001` | `glass_006` | 0.75 |
| Error | `error_001` | unchanged | 0.8 |
| Tick | `tick_001` | `glitch_004` | 0.5 |
| Drop | `drop_001` | unchanged | 0.9 |

**Hover is silent, and that is a role rather than a removal.** It is the most frequent event the
interface can possibly react to, and it was the first thing that became tiring. `AudioResourceId
.Null` says so in the catalog: a missing entry would read as an oversight, and deleting the role
would take the router's hover handling with it. `AppAudioService` asks before the throttle, so a
silent role never consumes a window it would only waste.

**A gain per role was needed the moment two roles shared a clip.** Close and Confirm are both
`glass_006` and are not the same event - confirming reports work that finished, closing reports a
window going away - so they differ by level. More generally the library was recorded by somebody
else for nobody in particular: a glass chime carries much further than a dry click at the same
nominal volume, and balancing that by editing the `.ogg` would fork the asset from the set it came
from and put the number where no reader would look for it. The gain MULTIPLIES into the channel, so
the player's own fader still decides how loud the interface is.

The catalog test moved with it: two roles may share a clip, but not a clip AND a gain - an
indistinguishable pair means the interface says the same thing about two different outcomes.

Import settings followed the roster: the eight clips that lost their roles went back to the
library's defaults, the six new ones took preload/mono/decompress-on-load, and the three that kept
their roles were already set. Nine clips are preloaded, one per audible role.

## Two things that were nearly built wrong

**The editor gate was almost duplicated.** It started as a `Silent` check inside `UiSoundRouter`,
which was fine until three other callers appeared - the shared modals announce themselves,
`BusyGateService` sounds its refusal, `DeleteSelectionService` sounds a removal - all reachable from
both the shell and the editor. A gate in the router would have been a rule with three holes in it.
`UiSoundPolicy` is asked inside `AppAudioService.PlayUi` instead, past which nothing can make an
interface sound, and the router carries no gate of its own.

**Error had no channel until `UserLogger` turned out to be one.** There is no single "something was
refused" observable in this project: `BusyGateService.Changed` reports the slot, not the refusal;
`ErrorReportService` is exceptions only. But every refusal already goes through
`UserLogger.WarnKey`/`ErrorKey` - a cancelled load, a rejected value, a paste that landed nothing -
and until now only two views inside the editor screen subscribed, so a warning raised anywhere else
was invisible *and* inaudible. Subscribing at `Warn` and above covers the menu and the editor with
one channel, and it is the one thing this feature does that the editor genuinely gains from.

## Hover went from silent to not listened for

The role shipped with `AudioResourceId.Null` so that removing it would not take the router's pointer
handling with it - which was the right call while the sound was the open question. Once it stayed
silent, the handling itself was the cost: every mouse move over the panel resolved a control, walked
up to four ancestors and compared the result against the last one, to reach a lookup that plays
nothing. `PointerMove`/`PointerLeave` are gone, `UiSoundClassifier.IsHoverable` with them (it had no
other caller), and hovering is now silent by construction rather than by a table cell. The `Hover`
entry stays in the catalog as the record of the decision.

## The game clicked at boot, and nobody had pressed anything

`UiSoundRouter` answered a real Toggle off `ChangeEvent<bool>`, because a Toggle's click lands on its
checkmark, which carries none of this project's control classes. The event says nothing about who
raised it: `SettingsView` builds on app start and `SettingsValues.Push()` writes every control from
`settings.json`, thirty-odd Toggles among them - each one an indistinguishable "change", so the shell
clicked once (the throttle ate the rest) with the player still watching the loading screen.

**The classifier answers the Toggle instead.** `toggle1` joins `btn-check1` on the Switch rung, and
the checkmark is two levels under the Toggle - inside `MaxAncestorDepth`, so the walk that already
turns a button's label into the button turns the checkmark into its Toggle. The `ChangeEvent<bool>`
callback is gone with the whole class of bug: a value written from code raises no press event, so it
now makes no sound by construction rather than by everyone remembering `SetValueWithoutNotify`.

A gamepad submit on a Toggle improved as a side effect: it used to make two sounds (the submit's
fallback Click and the change's Switch) and now makes one.

## The role alone could not say "outcome, never action"

The editor's play/pause button clicked on every press, in a screen documented as sounding only its
outcomes. Nothing about it was a bug in the router, the classifier or the policy taken separately:
the button wears `.btn-check1` like every other two-state control, the classifier resolves that to
`UiSound.Switch`, and `Switch` is on the editor's allowed list because `PrefabModeService` and
`GizmosModeService` say "it is in a different mode now" with exactly that role. One role, two
meanings - and the editor's whole toolbar is built out of `.btn-check1`, so the same hole covered
every tool button, not just the transport.

**A second axis rather than a longer list of roles.** `UiSoundOrigin` (`Outcome` = 0, `Control` = 1)
is passed into `AppAudioService.PlayUi` and asked by `UiSoundPolicy` before the role is: in the
editor a `Control` sound is refused whatever it is. `UiSoundRouter`'s five input callbacks pass
`Control`; its `OnLogged` and every direct caller (the shared modals, `BusyGateService`,
`DeleteSelectionService`, `EditorSoundService`) keep the default. The gate therefore stays in the
one place the section above put it - the router still carries no scale check of its own.

The alternatives, and why not: dropping `Switch` from the editor's list would have silenced the mode
changes that are the reason it is on it; giving the transport a class of its own would have said
"this one button is off the scale" about a rule that covers a whole toolbar; and a type test in the
classifier cannot see the difference either, since the mode buttons and the transport are the same
control wearing the same class.

## The refusal that used to say nothing

`BusyGateService.TryEnter` returning false was documented as "meant to be dropped silently: the
author pressed the same button twice, they did not ask for a second save". Right about not starting
a second write, wrong about saying nothing at all - no save and no answer is indistinguishable from
a button that does not work. It sounds `Error` now, and only on a BUSY refusal: a disposed gate is a
torn-down session and nobody is waiting on an answer.

Its `AppAudioService` parameter is optional because ten fixtures construct the gate directly and
none of them can build a pool of `AudioSource`s.

## Facts worth keeping

- **Volume is pulled at the moment of playing, never pushed.** Every other volume is pushed by
  `AudioApplier` because its destinations are stateful (`AudioListener.volume`,
  `LevelPlayer.GameVolume` are written once and stay written). A one-shot has no such state. Pulling
  also makes the sliders live: the push path is debounced behind the `settings.json` write, so
  dragging the UI slider would otherwise be silent about its own effect until the author let go.
- **Master is already applied.** `AudioListener.volume` attenuates everything audible, so a source's
  own volume is the CATEGORY alone; multiplying the master in again would square it.
- **The preset map is built from `GameResources.AudioPresets`, not from `RegistryManager.Audios`**,
  which holds the same pairs. That registry is filled by `PlayerService.InitGame`, which
  `RootEntryPoint` reaches after two awaits - a sound made during the boot would find it empty.
- **`UiSoundScale` is the third thing pushed by `RootChildService`**, after `ShortcutContext` and
  `OrientationContext`, sourced from a `protected virtual` on `RootChildLifetimeScope`. Two members
  rather than `OrientationContext`'s three: a running level's HUD is the shell's interface drawn
  over a level and answers exactly as the menu does.
- **Hover is resolved off `PointerMove`, not `PointerEnter`** - only a bubbling event reaches one
  root registration - and the retrigger guard is the resolved CONTROL, not the event target, since
  crossing a button's own label changes the target twice without leaving the button. Mouse only
  (`evt.pointerType`), the trick `HintRouter` already uses.
- **The throttle is a correctness guard.** Several presses land in one frame with nothing wrong
  happening, and the same short clip started eleven times inside 30 ms adds up in phase as one loud
  transient. Per role, so a click can never swallow the error that follows it.
- **Undo/redo is gated on `LevelEditor.IsLocked`.** A history-tree jump applies one operation per
  frame, so each of those frames raises `UndoApplied`; the walk sets that flag, which makes the
  whole jump silent and leaves only the author's own Ctrl+Z audible.
- **`preloadAudioData` was off on every clip.** With `loadInBackground` also off, the first sound of
  each role loaded synchronously - a hitch on the first click. The nine clips the catalog names are
  now preloaded, decompressed on load and forced to mono; the other 112 are untouched.

## What was removed

`Assets/Art/Audio/Presets/freesound/` - two `.wav` files whose GUIDs appeared nowhere in `Assets/`
or `ProjectSettings/`, credited in `CREDITS.md` and referenced by nothing. The 121-preset catalog
was left exactly as it is: ids are frozen by hand and pinned by `Core.Tests`' `GamePresetCatalog`.

`EditorAudioService.cs`, replaced by the promoted service above.

## What is not done

- **Only three shared modals announce themselves** (`DangerousActionView`, `ContextMenuView`, and
  Close via the `.btn-icon--close` class). There is no single hook for modal open/close: `View.Show`
  is the one entry point every modal passes through, but it is non-virtual, raises nothing, and 20
  of the root-registered views bypass `ViewManager` entirely. Adding an observable to the vendored
  `SimpleUITK.ViewManager` was considered and rejected - it would cover only the two managed views.
- **Sliders, scrolling, text entry and every editor drag surface stay silent by design**, not by
  omission.
- Nothing about the localization is outstanding any more. The two new keys were minted by importing
  `Strings.csv` into the string table, the table was re-exported over the CSV, and the CSV was
  pushed to the Google Sheet once the author re-ran `sheet_sync.py auth` - `diff` now reads `none`
  on all three lines. That push also carried up a batch of earlier table-only edits the sheet had
  never seen (`enum_*` shortenings, `settings_interface-stats_*`, `settings_other_made-by`,
  `editor_inspector-audio_enabled-*`, the `confirm-reset` rewordings); every one of them was checked
  as sheet-is-older before pushing.
