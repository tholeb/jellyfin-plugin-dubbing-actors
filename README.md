# Dubbing Actors

A Jellyfin plugin that lists the French voice actors of films and series dubbed into French, in their own "Voix françaises" section.

![The Matrix in Jellyfin: the cast row, then a "Voix françaises" row naming each French voice actor](docs/images/voix-francaises.png)

*Test server without artwork access, so nobody has a photo here.*

## What it does

- Adds voices only to films and series that are **not originally French** and have a **French audio track**.
- Reads the credits from French Wikipedia, for live-action films as well as animation. Only the dub made in France is used, not the Quebec one.
- Shows who voices whom: *Jean-Pierre Michaël, Neo (voix de Keanu Reeves)*, in the same order as the cast.
- Runs after Jellyfin adds or refreshes an item, and once a day for the whole library.
- Matches the cast cards of the [SleekFin](https://github.com/varunaditya-plus/SleekFin) theme when it is installed.
- Lists in its settings what was searched, what is being searched and what is waiting:

![The settings page during a run: one series searching, four items waiting](docs/images/settings.png)

## Install

Jellyfin **12** is required.

1. In the dashboard, open the plugin repositories and add
   `https://raw.githubusercontent.com/tholeb/jellyfin-plugin-dubbing-actors/master/manifest.json`
2. Install **Dubbing Actors** from the catalogue and restart Jellyfin.
3. To fill in your existing library now, run the **Find French voices** scheduled task.

Coming from 0.0.0.1? Uninstall it first: it was published under another plugin ID. Voices it added stay in the cast row until you refresh the film's metadata with "Replace all metadata".

## Good to know

- **Other apps.** The section title is only for the web client. Elsewhere, voices are ordinary guest stars.
- **Jellyfin's files are not changed.** The plugin adds one script to the web page as it is served. If a Jellyfin update breaks it, voices go back under "Guest Stars". You can also turn the title off in the plugin's settings.
- **Real guest stars.** If an item has both guest stars and voices, the row keeps Jellyfin's title.
- **Photos.** A voice actor has one only if Jellyfin already knows them.
- **First run.** Wikipedia limits how fast it can be asked, so a large library takes a while. The log says when the plugin is waiting.
- **Missing or wrong voices** usually mean the Wikipedia article lacks them. Fix the article, then use "Forget saved credits" in the settings and run the task again.

## Develop

You need the .NET 10 SDK, and Node 22 or later for the web tests.

```bash
dotnet test
```

```bash
cd tests/web && npm ci && npm test
```

| Folder | Role |
|---|---|
| `Voices/` | Finds voices and turns them into Jellyfin people |
| `Sync/` | Decides when, and writes only what changed |
| `Web/` | The section script, how it reaches the page, and the settings page |

The [design](docs/superpowers/specs/2026-12-29-french-voices-design.md) explains the choices and the vocabulary.

## Licence

[GPL-3.0](LICENSE)
