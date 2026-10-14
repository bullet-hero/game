# Setting the achievements up in Steamworks and Play Console

The procedure for the two consoles the game mirrors achievements into. The code side is done and
waits on these; why it is shaped as it is lives in `Docs/Architecture/ACHIEVEMENTS.md`. Both consoles
need the store kit first:

1. In Unity, `Tools/Achievements/Export Store Kit`, and pick a folder OUTSIDE `Assets/`.
2. It then asks for Steamworks' exported English localization (Steamworks step 3 below). Cancel it on
   the first run, before the achievements exist on Steam; run the export again once they do.
3. It writes `steam/` (icons, and with the English file one `loc_<language>.vdf` per language), `play/`
   (the Play import files and icons) and `catalog.json` (every entry, its texts in every language).

The values below come from the project: Steam app `4546060` (`BuildSpec.SteamAppId`), Android package
`com.vertoker.BulletHero` (Player Settings).

## Steamworks

Steam keys an achievement by its API name, and the game's `AchievementDefinition.Id` IS that name. Steam
limits a game to 100 achievements until it reaches the Profile Features threshold; the catalog is far
below it.

1. **Open the configuration.** partner.steamgames.com -> the app -> Stats & Achievements ->
   Achievements (`https://partner.steamgames.com/apps/achievements/4546060`).
2. **Create one achievement per catalog entry** (`catalog.json`, in its order for convenience - the order
   does not matter).
   - **API Name** - the `id` (`tutorial_done`, `first_clear`, ...). Never changed afterwards.
   - **Display name** and **Description** - the `name.en` / `description.en` of `catalog.json`.
   - **Set by** - Client. **Progress stat** - none (the game sends unlocks only).
   - **Hidden** - on for the four `"hidden": true` entries (`so_close`, `zen_clear`, `obsessed`,
     `perfectionist`).
   - **Achieved icon** - `steam/<id>.png`; **Unachieved icon** - `steam/<id>_locked.png` (both 256x256,
     RGB with no alpha channel - Steam takes none).
3. **Translations.** Steamworks numbers the tokens itself (`NEW_ACHIEVEMENT_<stat>_<bit>`, with gaps), so
   they are taken from its own file, never guessed:
   - enable the languages the game ships, in the app's supported languages: English, Russian, German,
     French, Spanish - Spain, Spanish - Latin America, Portuguese - Brazil, Japanese, Korean,
     Simplified Chinese, Traditional Chinese;
   - download Steamworks' English localization file for the achievements (`<appid>_loc_english.vdf`);
   - run `Export Store Kit` again and give it that file: it matches each token by English name and writes
     `steam/loc_<language>.vdf` for all eleven, `loc_english.vdf` identical to Steam's own;
   - upload each file. The export logs any catalog entry it found no token for.
4. **Publish.** Achievement changes reach players only after Publish -> Prepare for Publishing ->
   Publish to Steam (confirm with the typed word Steam asks for).
5. **Check.** Run a Steam build through the Steam client. The log must not carry
   `achievement(s) not created on the platform stay local`. Already-earned achievements are pushed at
   the first launch, and Steam's overlay shows each. To retest one, open `steam://open/console` and run
   `achievement_clear 4546060 <id>` (or `reset_all_stats 4546060` for all), then relaunch: the game
   drops its local unlock and, as the statistics still justify it, unlocks it again.

## Google Play Console

Play keys an achievement by an id it generates (`CgkI...`); the game carries it as
`AchievementDefinition.GooglePlayId`. Play Games is linked into the Android build only once
`Assets/Plugins/Android/GooglePlay.androidlib/res/values/games-ids.xml` carries the project id - an empty
id keeps it out entirely.

1. **Create the Play Games Services project.** Play Console -> the game -> Grow users -> Play Games
   Services -> Setup and management -> Configuration. Pick "Create new Play Game Services project",
   which needs a Google Cloud project you own: reuse the game's if one exists (Firebase, Play Integrity),
   else "Create new cloud project" (it opens Google Cloud; create it there, come back, "Refresh cloud
   projects", select it). A cloud project links to one Play Games project only. Then Use. In
   Properties -> Edit Properties set the display name (all testing needs) and, before publishing, the
   description, category and graphics, matching the store listing.
2. **OAuth consent screen.** In Credentials, Configure: it opens Google Cloud. The scopes must include
   `games`, `games_lite` and `drive.appdata` (none needs verification). Publish the consent screen, or at
   least open it to testers.
3. **Credentials.** Credentials -> Add credential -> Android. Name = the game's name. Create OAuth
   client: in Google Cloud choose Android, package `com.vertoker.BulletHero`, and the SHA-1 of the **app
   signing key** from Play Console -> Test and release -> App integrity -> App signing. Back in Play
   Console pick the new client id and Save. Add a second credential with the **upload key** SHA-1
   (`keytool -list -v -keystore <the project's keystore>`) so a build signed locally can also sign in.
4. **Languages.** Add the Play Games project's OWN translations before importing: Configuration -> Edit
   properties -> translations (ru-RU, de-DE, es-ES, es-419, fr-FR, ja-JP, ko-KR, pt-BR, zh-CN, zh-TW),
   each with the game's name and description. The store listing's translations are a separate list
   and do not count: without these the import fails every row with "Locale not supported". The
   default locale is English (en-US), which the import cannot name.
5. **Import the achievements.** Zip the FILES of `play/` (no folder inside the zip, no header rows - the
   kit writes none). Achievements -> Import achievements -> Upload the zip -> Save as draft. Expect 39
   entries, four of them Hidden, 1000 points in total. Hidden/revealed and the type are fixed once
   published, and a published achievement can never be deleted.
6. **Testers.** Setup and management -> Testers: add your Google account (or a whole release track).
   An unpublished project answers nobody else - not even its developer - with OAuth or 404 errors.
7. **Ids into the project.**
   - The project id is shown under the game's name on the Configuration page: write it into
     `games-ids.xml` (`<string name="game_services_project_id" translatable="false">1234567890</string>`).
   - The achievement ids: on the Achievements page, Get resources. Match each entry by its English name
     to the catalog and add it to its definition in `AchievementCatalog.cs`:
     `new AchievementDefinition("tutorial_done", FirstSteps, TutorialCompletions, 1, 10, googlePlayId: "CgkI...")`.
8. **Check.** Build `ANDROID_GOOGLEPLAY` and install it through the internal testing track (Play signs
   it). Sign in to Play Games: earned achievements are pushed at the first launch, each with Play Games'
   banner, and the Play Games profile lists them.
9. **Publish** the Play Games Services changes (Review and publish) at least two hours before the build
   goes live; until then players without tester access cannot sign in.
