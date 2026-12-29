# French Voices Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:executing-plans to implement this plan task-by-task.

**Goal:** Show the French dubbing cast of dubbed films and series in a "Voix françaises" section.

**Architecture:** Pure functions parse wikitext and compute the new people list; thin adapters talk to
Wikidata, Wikipedia and Jellyfin. A background worker and a scheduled task call the same sync. A
middleware adds the section script to the web page.

**Tech Stack:** .NET 10, Jellyfin.Controller/Model 12.4.0, xUnit, plain JavaScript, Node test runner, jsdom.

**Spec:** docs/superpowers/specs/2026-12-29-french-voices-design.md

## Global Constraints

- `net10.0` only, `targetAbi: 12.0.0.0`. GUID `370603f2-1a41-4560-a299-17d4726cd55b` everywhere.
- Role suffix: ` (voix de X)` or ` (voix française)`. Person type: `GuestStar`.
- No reflection, no static mutable state, no CDN, warnings are errors.

## Review Focus

- `VF=` empty, or a page with VQ only: no voice (Task 2).
- One VF naming two people (`A et B`, `A / B`): one voice each (Task 2).
- A real guest star already on the item survives a sync (Task 3).
- HTTP 429 or 5xx: people untouched, nothing cached (Task 4).
- Browser sends `If-None-Match` or `Accept-Encoding: br`: the page still gets the script (Task 6).

### Task 1: Section script

**Files:** Create `Jellyfin.Plugin.DubbingActors/Web/voiceSection.js`, `tests/web/voiceSection.test.mjs`, `tests/web/package.json`
**Produces:** a script that needs only `#guestCastCollapsible`, `#guestCastHeader`, `.personCard`.

- [x] Tests: all voices → "Voix françaises"; mixed → original title; voices then guests → title restored; cards added later → retitled.
- [x] Run `npm test` in `tests/web`; fails, implement, passes. Commit.

### Task 2: Wikitext parser

**Files:** Create `Voices/Voice.cs`, `Voices/WikitextParser.cs`; test project `Jellyfin.Plugin.DubbingActors.Tests`
**Produces:** `record Voice(string Actor, string Character, string? OriginalActor)`; `static IReadOnlyList<Voice> WikitextParser.Parse(string wikitext)`

- [ ] Tests, one per layout in the spec, e.g. Matrix line → `Voice("Jean-Pierre Michaël", "Neo", "Keanu Reeves")`; plus the first two Review Focus lines, `<ref>` removal, `VF_lien=non`, nested `**` bullets, `{{colonnes|` wrappers.
- [ ] Fail, implement, pass, commit.

### Task 3: People sync and dubbing rule

**Files:** Create `Voices/VoiceCredits.cs`, `Voices/DubbingRule.cs`
**Produces:** `static IReadOnlyList<PersonInfo> VoiceCredits.Merge(IReadOnlyList<PersonInfo> existing, IReadOnlyList<Voice> voices)`; `static bool DubbingRule.IsDubbed(string? originalLanguage, IEnumerable<string?> audioLanguages)`

- [ ] Tests: merge twice equals merge once; stale voices removed; real `GuestStar` kept; empty voices removes ours. `IsDubbed("en", ["fre"])` true; `("fr", ["fre"])` false; `("en", ["eng"])` false; `(null, ["fra"])` true.
- [ ] Fail, implement, pass, commit.

### Task 4: Lookup and cache

**Files:** Create `Voices/VoiceSource.cs`, `Voices/VoiceCache.cs`; delete `Services/`, `Models/`
**Produces:** `enum MediaKind { Movie, Series }`; `Task<IReadOnlyList<Voice>?> VoiceSource.FindAsync(MediaKind kind, int tmdbId, CancellationToken ct)`; null means the lookup failed.

- [ ] Tests with a fake `HttpMessageHandler`: success; no article → empty; 429 → waits `Retry-After`, then null if it persists, not cached; second call uses the cache; film 1 and series 1 are distinct; a corrupt cache file is treated as empty.
- [ ] Fail, implement, pass, commit.

### Task 5: Worker and scheduled task

**Files:** Create `Sync/VoiceSync.cs`, `Sync/VoiceSyncWorker.cs`, `Sync/VoiceSyncTask.cs`, `PluginServiceRegistrator.cs`; rewrite `Plugin.cs`; delete `Providers/`
**Produces:** `Task VoiceSync.SyncAsync(BaseItem item, CancellationToken ct)`

- [ ] Tests with a mocked `ILibraryManager`: dubbed film gets voices; failed lookup never calls `UpdatePeopleAsync`; unchanged people never calls it.
- [ ] Fail, implement, pass, commit.

### Task 6: Page injection, API, settings page

**Files:** Create `Web/SectionInjector.cs`; rewrite `Api/DubbingActorsController.cs`, `Configuration/PluginConfiguration.cs`, `Web/configPage.html`; delete `Web/configPage.js`, `Configuration/configPage.html`
**Consumes:** `voiceSection.js` (Task 1), served at `DubbingActors/section.js`

- [ ] Tests with `TestServer`: one script tag before `</body>`; still there with `If-None-Match` and `Accept-Encoding: br`; other paths untouched; disabled → page unchanged. Cache endpoints require an administrator.
- [ ] Fail, implement, pass, commit.

### Task 7: Release files and README

**Files:** `build.yaml`, `manifest.json`, `.github/workflows/*`, `README.md`, `docker-compose.yml`; delete `poc.py`

- [ ] Correct GUID, ABI and descriptions; drop the ABI expansion and the template changelog target; run the web tests in CI; write a real README. Commit.

### Task 8: Prove it on a real server

- [ ] Run Jellyfin 12.4 with small generated films: dubbed live-action, dubbed animated, original French, English audio only.
- [ ] Check people through the API, take screenshots, add them to the README. Check complexity, duplication and mutation results. Commit and push.
