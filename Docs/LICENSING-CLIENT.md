# Client licensing — where "all rights reserved" leads

The client is closed (`LICENSE`, at the repository root) and the SDK is MIT
(`Assets/Plugins/BulletHeroSDK/LICENSE`). This document is the other half of that decision: the
client is meant to end up **as open as it can be while still shipping on every storefront**, and
almost everything that makes that possible has to be true *before* the day it happens rather than
on it.

`LICENSING-STRATEGY.md` is about levels and the services that host them — what a player uploads.
This one is about the game's own source. The two meet in exactly one place, section 5.

## 1. Why closed first, when the destination is open

**A license can always be widened and never narrowed.** Every copy already handed out under a
permissive license stays permissive forever, so opening early is a decision that cannot be revisited
once anything is built on it — while opening late costs nothing but the time it was closed.

The thing being protected in the meantime is not the code. It is:

- **The ability to relicense at all**, which lasts exactly as long as one party holds rights to
  every line. `LICENSE` section 3 is what keeps it — the grant is asked for at submission, because
  a contribution that cannot be relicensed has to be *found and rewritten* later, and by then it is
  ten commits deep in a file nobody remembers touching.
- **The store slots**, which are the one thing an open license genuinely can put at risk — not by
  giving the code away, but by making a rebranded clone cheap to submit while the real one is still
  in review. That risk is at its highest before the first release and lowest once the official build
  is the one with the reviews, the trademark and the server behind it.
- **The freedom to be wrong about the architecture in public.** A closed repository can delete a
  subsystem; an open one with forks depending on it argues about it first.

None of those are permanent conditions, which is why this is a schedule rather than a policy.

## 2. The destination has exactly one shape

"Maximally open" and "present in every store" are not independent choices. Together they leave one
answer, and it is worth writing down why the other answers are excluded rather than merely not
chosen.

- **Permissive, not copyleft.** GPL/AGPL/LGPL cannot ship through the App Store — the collision
  between GPLv3's terms and Apple's is the one that removed VLC from it, and `LICENSING-STRATEGY.md`
  §1 already treats GPL-family code as disqualified for anything inside an iOS build. A sole
  copyright holder can dual-license out of that (copyleft in the repository, proprietary in the
  store build), but the escape hatch closes the moment an outside contribution arrives without the
  grant in `LICENSE` §3, and it forecloses consoles besides — their SDKs are under NDA and cannot be
  linked with copyleft code by anyone, dual-licensing or not.
- **Apache-2.0 over MIT.** Two clauses MIT does not have and this project needs: an explicit patent
  grant, and an explicit statement that the license grants **no trademark rights**. The second is
  what keeps "Bullet Hero" the name of the official build after the source is open — the code being
  free to fork and the name being free to use are separate questions, and MIT answers the second by
  saying nothing.
- **MPL-2.0 is the half-measure that gets rejected**: it survives Apple and it survives console
  SDKs, but its file-level copyleft protects almost nothing here — a commercial fork keeps every
  file untouched and adds its own — while still being the kind of license a contributor has to read
  twice. If the protection is not worth having, take the license nobody has to read.
- **A non-commercial source-available license** (PolyForm Noncommercial, BUSL-1.1) is the right
  answer for a project that stays half-open permanently, and the wrong one here: it is a third state
  to migrate *through*, and "noncommercial" is a boundary that has to be adjudicated (an
  ad-supported mirror? a paid server? a YouTube channel?) every time someone asks.

**So: Apache-2.0 for the client's own code, on a date decided by section 4.** The SDK stays MIT and
does not move — it is deliberately the more permissive of the two, because it is a *format* library
meant to be embedded by anything at all, including commercial tools, while the client is the
product.

## 3. What is not opened, ever

Opening the code is not opening the project. Four things stay reserved, and each is reserved for a
reason that survives the relicensing:

- **The trademark.** The name, the logo, the store listings. Apache-2.0's §6 says explicitly that it
  grants none of it, which is why it is the license being taken. A fork is free to exist and is not
  free to be called this.
- **The assets.** Art, audio, icons, fonts, UI designs. Part of them originates with third parties
  (Icons8, the Figma UI concepts — credited in no file yet; the credits that do exist are
  `Assets/Art/Fonts/CREDITS.md`, `Assets/Art/Audio/Presets/CREDITS.md` and the per-asset entries
  in `Assets/Settings/Licensing/`), which means they are not the copyright
  holder's to relicense at all, no matter what is decided about the code. They get their own file
  (`LICENSE-ASSETS`) stating that, and the code license carves them out.
- **The operational half.** Signing keys, the Android keystore, the Steam publisher API key
  (`LICENSING-STRATEGY.md` §9 needs one for post-moderation), server credentials, the official
  server's own configuration. None of it belongs in the repository *today* either — see section 4.
- **The official builds and the official server.** Being the party that signs and submits is what a
  store slot actually requires; source exclusivity was never what held it. osu! (MIT client, ppy's
  own branding, assets under separate terms) and Mindustry (copyleft code, proprietary assets) are
  both shipping proof that the arrangement holds.

## 4. What has to be true on the day, and when each item becomes expensive

Ordered by how badly it degrades if it is left until then. The first is the only one that can become
genuinely unrepairable.

| # | Item | Cost if deferred |
|---|---|---|
| 1 | **Provenance of every line** — `LICENSE` §3 covers PRs; a snippet pasted from a blog, a Stack Overflow answer or another project does not answer to it | unrepairable without rewriting the code in question; grows monotonically |
| 2 | **No secret ever committed** — keystores, publisher keys, server config, `.env` | history rewriting after the fact, on a repository other people have already cloned |
| 3 | **No GPL-family dependency, anywhere** | free today, because the App Store rule already forbids it (`LICENSING-STRATEGY.md` §1, §10 Stage 4) |
| 4 | **`THIRD-PARTY-NOTICES.md`** — URPGlitch, SimpleUITK, StandaloneFileBrowser, BouncyCastle, SharpZipLib, Newtonsoft.Json, plus the asset origins | free-ish; needed for the store releases anyway, so it is not extra work |
| 5 | **One `Docs/CREDITS.md` reachable by a player** — it does not exist yet: the credits live in `Assets/Art/Fonts/CREDITS.md`, `Assets/Art/Audio/Presets/CREDITS.md` and `Assets/Settings/Licensing/`, none of them reachable from the client — already an open item in `LICENSING-STRATEGY.md` §10 | free; it is a build requirement independently |
| 6 | **`LICENSE-ASSETS` + `TRADEMARK.md`** | cheap, but has to exist *before* the code license changes, or the first day of Apache-2.0 is a day with no stated asset terms |
| 7 | **`CONTRIBUTING.md`** stating §3 in prose, plus a DCO sign-off in CI | cheap; only matters once outside PRs arrive, which is the same moment item 1 starts costing |
| 8 | **`Assets/Plugins/UnityIntervalTree` has no `LICENSE` file** — the other two submodules have one, this one has only a README | cheap, and it is a submodule of the same author, so it is a one-file commit upstream |

Items 1 and 2 are maintained **continuously, from today**. The rest are done in the run-up.

**When**: no date — a precondition. The natural trigger is after the store submissions in
`LICENSING-STRATEGY.md` §10 Stages 3 and 4, i.e. once the official builds exist on Play and the App
Store and the official server (Stage 2) is the thing the client talks to. Before that, opening buys
a fork risk with no offsetting community, since there is nothing yet to contribute to.

## 5. What opening does *not* change

The one place this document meets `LICENSING-STRATEGY.md`, and the answer is counter-intuitive
enough to be worth stating: **a permissive code license does not loosen anything about levels.**

Level content is CC BY-NC, and the NonCommercial clause is satisfied for the official platform
because that platform is non-commercial (§1 there). A commercial fork of an Apache-2.0 client
inherits the *code* and inherits nothing about the content — it still cannot host CC BY-NC levels
commercially, because that permission was never the client's to pass on. It comes from each level's
own author, directly to each recipient, under CC 4.0.

So the two licenses do not have to agree with each other, and the asymmetry that looks odd — MIT
SDK, closed client, NC levels, Apache client later — is four answers to four genuinely different
questions.

## 6. Status

- **Now**: `LICENSE` at the repository root, proprietary, contributions relicensable. `README.md`
  states it. `Assets/Plugins/BulletHeroSDK/LICENSE` unchanged (MIT).
- **Continuously**: items 1 and 2 of the table above.
- **Before opening**: items 3–8.
- **Then**: replace `LICENSE` with Apache-2.0, add the `NOTICE` file it expects, and update this
  document's section 6 rather than deleting the rest of it — the reasoning is what stops the
  question being reopened every year.
