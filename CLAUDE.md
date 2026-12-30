# Dubbing Actors

Jellyfin 12 plugin (.NET 10) that shows French dubbing actors in their own "Voix françaises" section.
Before changing behaviour, read the [design](docs/superpowers/specs/2026-12-29-french-voices-design.md): it holds the glossary, the rules, and the non-goals. Update it when a rule changes.

## Commands

```bash
dotnet test
```

```bash
dotnet test --filter "FullyQualifiedName~WikitextParserTests"
```

```bash
cd tests/web && npm ci && npm test
```

If `dotnet` is missing on Ubuntu 24.04: `apt-get update && apt-get install -y dotnet-sdk-10.0`.
Warnings are errors, and the plugin project enables all analyzers, so a build also lints.

## Layout

In `Jellyfin.Plugin.DubbingActors/`:

- `Voices/`: finds voices (Wikidata, then French Wikipedia) and turns them into Jellyfin people.
- `Sync/`: decides when to act, and writes only what changed.
- `Web/`: the section script, its injection into the served page, and the settings page. The `.js` and `.html` are embedded resources.
- `Api/`: serves the section script (public), and the settings page endpoints (admin only).

C# tests are in `tests/Jellyfin.Plugin.DubbingActors.Tests/`, and use `FakeWeb` and `FakeClock` rather than the network or real waits. Tests of `voiceSection.js` are in `tests/web/`.

## Rules that are easy to break

- The plugin recognises its own credits by type `GuestStar` plus the role suffix (`(voix de …)`, `(voix d'…)`, `(voix française)`). Changing the wording orphans voices already in users' libraries.
- A failed lookup changes nothing and is never cached. Syncing twice gives the same result.
- Wikipedia requests go one at a time, honour `Retry-After`, and send a generic User-Agent.
- Never edit Jellyfin's files on disk; the script is injected as the page is served.
- Never change the plugin GUID. It must match in `Plugin.cs`, `configPage.html`, `build.yaml` and `manifest.json`.

## Language

Text users see (settings page, scheduled task, README, catalogue texts, changelog) is in French. Code, comments, logs, commits and design docs are in English.

## Commits

[Conventional Commits](https://www.conventionalcommits.org/en/v1.0.0/), one branch per feature or fix, targeting `master`.

## Release

1. Set the same four-part version in `build.yaml` (`version`) and `Directory.Build.props` (three fields), and rewrite `changelog` in `build.yaml`, in French. Commit as `chore: prepare release X.Y.Z.0`.
2. Merge to `master` **before** publishing the GitHub release. 1.1.2.0 was published first and shipped the old package.
3. Publish a release tagged `X.Y.Z.0`, without a `v`. The publish workflow builds the zip and commits `manifest.json` to `master`; do not add the version there by hand. It stops when the tag is not the version in `build.yaml`.

Never move or reuse a published tag: the catalogue stores each zip's checksum. Use a new version number.
