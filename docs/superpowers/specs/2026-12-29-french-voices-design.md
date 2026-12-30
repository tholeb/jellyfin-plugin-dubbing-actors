# French voices design

## Intent

On a film dubbed into French, show who voices whom, as people you can click, in their own
"Voix françaises" section. Approved in conversation on 2026-12-29.

## Glossary

- **Voice**: one French dubbing credit: a voice actor, a character, and optionally the original actor.
- **VF / VQ**: the dub made in France / in Quebec. Only VF is used.
- **Dubbed item**: a film or series that is not originally French and has a French audio track.

## What was wrong (measured)

- 28 well-known films checked. Of the 26 not originally French, the old parser found voices for the
  6 animated ones and for none of the 20 live-action ones. Those use inline credits, not a
  "Voix françaises" section.
- Neither the original language nor the audio tracks were checked.
- `ItemUpdated` fires before Jellyfin writes an item's people, so added voices could be overwritten.
- The 0.0.0.1 zip holds a net10.0 DLL but is advertised for 10.11 (net9.0). The manifest GUID
  differs from `Plugin.Id`.
- Failed parses were cached forever, films and series shared one cache key space, and any signed-in
  user could read and delete the cache.

## Behaviour

1. **Which items.** Movies and series with a TMDb ID and a French audio track (`fr`, `fra`, `fre`);
   for a series, any episode counts. Skip when `OriginalLanguage` is French. When it is unknown,
   continue: French films have no VF credits on Wikipedia, so they yield nothing.
2. **Where voices come from.** Wikidata maps the TMDb ID (P4947 film, P4983 series) to the French
   Wikipedia article. Its wikitext is read in these layouts, all seen on real pages:
   - `* [[Keanu Reeves]] {{Doublage|VF=Jean-Pierre Michaël|VQ=}} : [[Neo (Matrix)|Neo]]`
   - `* [[Elijah Wood]] <small>(VF : [[Alexandre Gillet]])</small> : [[Frodon Sacquet]]`
   - the same with `{{VF}}` for `VF`, or `; VQ : ...` after it
   - `V.F. :` or `V. F. :` for `VF :`, and other versions first: `(VA : ... ; VF : ...)`
   - `* [[Richard Darbois]] : Buzz l'Éclair` under a "Voix françaises" heading, or under "Version
     française" or "Deuxième doublage français" inside a cast section
   - `:{{doublage japonais|original|French}}` under a `;Character` line
   - a table with a character column and a French column. Merged cells count for every row and column
     they cover, and several French columns are several dubs. Without a French heading it is ignored.
   An anime series without an article uses the article of the work it adapts (P144), often the manga.
   A film without a French article is looked up in the articles of the French and Belgian voice actors
   that mention its English article, under their "Doublage" heading. They name the film as
   `{{Lien|trad=English article|fr=French title}}`, which identifies it: a title alone never does.
   Both `* 2026 : ''film'' : character ([[actor]])` and `* [[Actor]] dans :` above
   `** ''film'' (2026) : character` are read; a role written `?` is left out. The settings page then links to that search.
   `VF et VQ : elle-même` means the actor dubs themself: credit the original actor.
3. **How they are stored.** As `GuestStar` people, role `Neo (voix de Keanu Reeves)` (`voix d'` before a vowel), or
   `Woody (voix française)` when there is no original actor. That type plus that suffix identifies
   the plugin's own credits, so no separate ownership record exists.
4. **Sync.** New people = existing people without the plugin's credits + current voices. Same input
   gives the same list, so repeats do nothing. An item that stops being dubbed loses its voices. A
   failed lookup changes nothing.
5. **When.** `ItemUpdated` queues the item; one worker waits for the refresh to settle, then syncs.
   A daily scheduled task covers the whole library.
6. **Section.** Middleware adds one script tag to `/web/index.html` as it is served. No Jellyfin file
   changes. The script titles the guest row "Voix françaises" when every card in it is a voice.
7. **Network.** One request at a time, `Retry-After` honoured, generic User-Agent. Results are cached
   30 days, empty ones 7 days or until the plugin is updated, failures never.
8. **Settings.** On/off for the section, cache clearing, and the media list: sorted, grouped and
   filtered in the browser, with a link to the article that was read. Admin only. No CDN scripts.
9. **Searching again.** Marks one remembered answer as outdated and queues the item. The old answer
   is kept until the new one arrives, so a failed search loses nothing. Voices remembered without
   their article (version 1.1) count as outdated.

## Approaches for the section

- **Built-in row as is:** nothing to break, but the title stays "Guest Stars".
- **Custom section (chosen by the user):** correct title; web client only, and may need updating
  with Jellyfin. If it breaks, or on other apps, voices still show in the built-in row.
- **Editing index.html on disk:** rejected; lost on every upgrade and needs write access.

## Limits

- Jellyfin 12 only: 10.11 has no `OriginalLanguage`.
- If a film has both real guest stars and voices, the row keeps its original title.
- A cast put together from the articles of voice actors lists only those who have one that credits the film.
- Voice actors have no photo unless Jellyfin already knows them.

## Non-goals

Other languages, the Quebec dub, per-episode voices.
