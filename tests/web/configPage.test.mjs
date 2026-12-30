import assert from 'node:assert/strict';
import { readFileSync } from 'node:fs';
import { test } from 'node:test';
import { JSDOM } from 'jsdom';

const html = readFileSync(
    new URL('../../Jellyfin.Plugin.DubbingActors/Web/configPage.html', import.meta.url), 'utf8');

const media = (Id, Name, Year, Kind, State, Voices = 0, SearchedAt = null, Article = null) =>
    ({ Id, Name, Year, Kind, State, Voices, SearchedAt, Article });
const matrix = media('m', 'Matrix', 1999, 'Movie', 'Found', 29, '2026-12-28T10:00:00Z', 'Matrix_(film)');
const elite = media('e', 'Élite', 2018, 'Series', 'NotFound', 0, '2026-12-29T10:00:00Z', 'Élite_(série)');
const zodiac = media('z', 'Zodiac', 2007, 'Movie', 'Failed', 0, '2026-12-27T10:00:00Z');
const breaking = media('b', 'Breaking Bad', 2008, 'Series', 'Waiting');
const library = [matrix, elite, zodiac, breaking];

const settle = () => new Promise(resolve => setTimeout(resolve, 20));

async function open(t, list = library) {
    const server = { list, posted: [], alerts: [], fails: false };
    const { window } = new JSDOM(`<body>${html}</body>`, {
        runScripts: 'dangerously',
        beforeParse(window) {
            window.Dashboard = { showLoadingMsg() {}, hideLoadingMsg() {}, alert: message => server.alerts.push(message) };
            window.ApiClient = {
                serverId: () => 'server',
                getUrl: path => '/' + path,
                getJSON: async () => structuredClone(server.list),
                getPluginConfiguration: async () => ({ ShowSection: true }),
                ajax: async request => {
                    if (server.fails) {
                        throw new Error('offline');
                    }
                    server.posted.push(request.type + ' ' + request.url);
                }
            };
        }
    });
    window.console.error = () => {};
    t.after(() => window.close());
    const { document } = window;
    const refresh = async () => {
        document.querySelector('#DubbingActorsConfigPage').dispatchEvent(new window.Event('pageshow'));
        await settle();
    };
    await refresh();

    const change = (selector, value, type) => {
        const field = document.querySelector(selector);
        field.value = value;
        field.dispatchEvent(new window.Event(type, { bubbles: true }));
    };
    return {
        server,
        document,
        refresh,
        titles: () => [...document.querySelectorAll('#MediaTable tbody a[href^="#/details"]')].map(link => link.textContent.replace(/ \(.*/, '')),
        lines: () => [...document.querySelectorAll('#MediaTable tbody tr')].map(row => row.cells[0].textContent.trim()),
        row: title => [...document.querySelectorAll('#MediaTable tbody tr')].find(row => row.textContent.includes(title)),
        header: title => [...document.querySelectorAll('#MediaTable thead th')].find(cell => cell.textContent.includes(title)),
        sort(title) { this.header(title).querySelector('button').click(); },
        filter: text => change('#MediaFilter', text, 'input'),
        group: by => change('#MediaGroup', by, 'change')
    };
}

test('links to the Wikipedia article that was read', async t => {
    const page = await open(t, [matrix, media('a', 'AC/DC', null, 'Movie', 'NotFound', 0, null, 'AC/DC_?')]);
    const link = title => page.row(title).querySelector('a[href^="https:"]');

    assert.equal(link('Matrix').textContent, 'Matrix (film)');
    assert.equal(link('Matrix').getAttribute('href'), 'https://fr.wikipedia.org/wiki/Matrix_(film)');
    assert.equal(link('AC/DC').getAttribute('href'), 'https://fr.wikipedia.org/wiki/AC%2FDC_%3F');
    assert.equal(link('Matrix').target, '_blank');
});

test('has no article link when none is known', async t => {
    const page = await open(t);
    assert.equal(page.row('Zodiac').querySelector('a[href^="https:"]'), null);
});

test('searches one media again and shows its new state', async t => {
    const page = await open(t);
    const button = page.row('Matrix').querySelector('button');
    assert.match(button.textContent, /Rechercher à nouveau/);

    page.server.list = [{ ...matrix, State: 'Waiting' }];
    button.click();
    await settle();

    assert.deepEqual(page.server.posted, ['POST /DubbingActors/Media/m/Search']);
    assert.match(page.row('Matrix').textContent, /En attente/);
});

test('cannot search again what is waiting or being searched', async t => {
    const page = await open(t, [breaking, { ...matrix, State: 'Searching' }, zodiac]);
    const disabled = title => page.row(title).querySelector('button').disabled;
    assert.deepEqual([disabled('Breaking Bad'), disabled('Matrix'), disabled('Zodiac')], [true, true, false]);
});

test('tells when the search could not be requested', async t => {
    const page = await open(t);
    page.server.fails = true;
    page.row('Matrix').querySelector('button').click();
    await settle();
    assert.equal(page.server.alerts.length, 1);
    assert.equal(page.row('Matrix').querySelector('button').disabled, false);
});

test('lists what is going on first', async t => {
    const page = await open(t);
    assert.deepEqual(page.titles(), ['Breaking Bad', 'Zodiac', 'Matrix', 'Élite']);
    assert.equal(page.header('État').getAttribute('aria-sort'), 'ascending');
});

test('sorts by a column, then the other way round', async t => {
    const page = await open(t);

    page.sort('Titre');
    assert.deepEqual(page.titles(), ['Breaking Bad', 'Élite', 'Matrix', 'Zodiac']);
    assert.equal(page.header('Titre').getAttribute('aria-sort'), 'ascending');
    assert.equal(page.header('État').hasAttribute('aria-sort'), false);

    page.sort('Titre');
    assert.deepEqual(page.titles(), ['Zodiac', 'Matrix', 'Élite', 'Breaking Bad']);
    assert.equal(page.header('Titre').getAttribute('aria-sort'), 'descending');
});

test('sorts by type', async t => {
    const page = await open(t);
    page.sort('Type');
    assert.deepEqual(page.titles(), ['Matrix', 'Zodiac', 'Élite', 'Breaking Bad']); // Latest search first within a type.
});

test('keeps empty values last in both directions', async t => {
    const page = await open(t);
    page.sort('Dernière recherche');
    assert.deepEqual(page.titles(), ['Zodiac', 'Matrix', 'Élite', 'Breaking Bad']);
    page.sort('Dernière recherche');
    assert.deepEqual(page.titles(), ['Élite', 'Matrix', 'Zodiac', 'Breaking Bad']);
    page.sort('Article');
    assert.deepEqual(page.titles().slice(0, 2), ['Élite', 'Matrix']);
});

test('groups by state or type, with the size of each group', async t => {
    const page = await open(t);

    page.group('Kind');
    page.sort('Titre');
    assert.deepEqual(page.lines(), ['Films (2)', 'Matrix (1999)', 'Zodiac (2007)', 'Séries (2)', 'Breaking Bad (2008)', 'Élite (2018)']);

    page.group('State');
    assert.deepEqual(page.lines().filter(line => /\(\d\)$/.test(line)), ['En attente (1)', 'En échec (1)', 'Avec voix (1)', 'Sans voix (1)']);

    page.group('');
    assert.deepEqual(page.titles(), page.lines().map(line => line.replace(/ \(.*/, '')));
});

test('folds a group, and keeps it folded when the list is refreshed', async t => {
    const page = await open(t);
    page.group('Kind');
    const films = () => page.row('Films').querySelector('button');
    assert.equal(films().getAttribute('aria-expanded'), 'true');

    films().click();
    await page.refresh();
    assert.equal(films().getAttribute('aria-expanded'), 'false');
    assert.deepEqual(page.titles(), ['Breaking Bad', 'Élite']);

    films().click();
    assert.equal(page.titles().length, 4);
});

test('filters by title, whatever the case and accents', async t => {
    const page = await open(t);
    page.filter('eLIté');
    assert.deepEqual(page.titles(), ['Élite']);

    await page.refresh();
    assert.deepEqual(page.titles(), ['Élite']);

    page.filter('nothing');
    assert.deepEqual(page.lines(), ['Aucun titre ne correspond.']);
    assert.match(page.document.querySelector('#MediaSummary').textContent, /1 en attente · 1 en échec · 1 avec voix · 1 sans voix/);
});

test('keeps the keyboard focus when the list is refreshed', async t => {
    const page = await open(t);
    page.row('Zodiac').querySelector('button').focus();
    page.server.list = [zodiac, matrix];
    await page.refresh();
    assert.equal(page.document.activeElement, page.row('Zodiac').querySelector('button'));
});

test('ignores an old answer that arrives after a newer one', async t => {
    const page = await open(t);
    const answers = [];
    page.document.defaultView.ApiClient.getJSON = () => new Promise(resolve => answers.push(resolve));
    await page.refresh();
    await page.refresh();

    answers[1]([zodiac]);
    answers[0]([matrix]);
    await settle();

    assert.deepEqual(page.titles(), ['Zodiac']);
});

test('hides the table when there is nothing to list', async t => {
    const page = await open(t, []);
    assert.equal(page.document.querySelector('#MediaList').hidden, true);
    assert.match(page.document.querySelector('#MediaSummary').textContent, /Aucune recherche/);
});
