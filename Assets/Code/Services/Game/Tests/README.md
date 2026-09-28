# Bot corpus

Levels the autoplay bot is expected to clear **without being touched once**, driven by
`BotCorpusTests`. One folder per level; the folder name is the test case name.

The tests are in git. **The levels are not** - a case is a whole level (a song, images, a document),
and a suite that grows by one every time the bot loses would put tens of megabytes of binary content
into a repository that holds none. Same call the Afterbeat corpus makes.

## Where the levels go

```
<project>/TestLevels/BotCorpus/<name>/
```

- beside `Assets/`, not inside it, and git-ignored. Set `BH_BOT_CORPUS` to point somewhere else
entirely (a shared drive, a folder beside the game's saves).

With no corpus the fixture yields one sentinel case, passes, and prints where it looked. Absent is
never red.

## Adding a level

1. Copy the level's folder out of the save folder - **Open Level Folder** in the editor, or
   `%USERPROFILE%/AppData/LocalLow/vertoker/Bullet Hero/levels/<id>/`.
2. Drop it in. Rename the folder to something readable (`volcano`, `weathergirl`) - the name is what
   the case is called, and nothing reads it as an id.
3. Keep every file the level references. They are copied along with it and resolved exactly as the
   game resolves them.

Unity does not watch this folder, so a new case appears as soon as the Test Runner re-enumerates.

## Why the level is copied before it runs

A level's own files are addressed by the **name of the folder it sits in**
(`ResourceUtils.CreateContext` keeps `levelDirectory.Name`, `ResourceManager` resolves `LevelPath`
against `<persistentDataPath>/levels/<that name>/`), so a level played in place would find its
`level.json` and silently lose its music and images. Each case is copied to
`<persistentDataPath>/levels/__bot_<name>` for one run and deleted afterwards. A crashed run leaves
that folder behind - safe to delete by hand.

## When a case goes red

The failure names the frame, what hit the bot, where it was going and what it believed its clearance
was. The line to read first:

- **clearance below zero** - the bot *saw* the hit coming and had nowhere to go. A tuning or level
  question: horizon, influence radius, reach.
- **clearance above zero** - the bot believed it was safe and was wrong. A clearance-field question:
  the rasterizer, the distance metric, the collapse.

`Docs/Bots/REFLEX_BOT.md` is what each verdict means and what has already been ruled out.

## Running

PlayMode and `5_extreme`, so out of every routine run:

```
run_tests(mode: "PlayMode", assembly_names: ["Services.Game.Tests"])
```

The run is fixed-step (`Time.captureDeltaTime`), so it goes as fast as the machine allows - but a
level takes as many ticks as it has frames, and two minutes is 7200 of them.
