import assert from 'node:assert/strict';
import { readFileSync } from 'node:fs';
import { test } from 'node:test';
import { JSDOM } from 'jsdom';

const script = readFileSync(
    new URL('../../Jellyfin.Plugin.DubbingActors/Web/voiceSection.js', import.meta.url), 'utf8');

// Same ids and classes as the item page of jellyfin-web 12.4.
const card = (name, role) => `
    <div class="card overflowPortraitCard personCard" data-type="Person">
        <div class="cardText cardTextCentered cardText-first"><bdi>${name}</bdi></div>
        <div class="cardText cardTextCentered cardText-secondary"><span title="as ${role}">as ${role}</span></div>
    </div>`;
const page = (cards = '') => `
    <div id="itemDetailPage">
        <div id="guestCastCollapsible">
            <h2 id="guestCastHeader">Guest Stars</h2>
            <div id="guestCastContent">${cards}</div>
        </div>
    </div>`;

const neo = card('Jean-Pierre Michaël', 'Neo (voix de Keanu Reeves)');
const woody = card('Jean-Philippe Puymartin', 'Woody (voix française)');
const jesse = card('Alexandre Gillet', "Jesse (voix d'Aaron Paul)");
const guest = card('Some Guest', 'Themself (voice)');

function open(html) {
    const { window } = new JSDOM(`<style>.cardText { white-space: nowrap; }</style><body>${html}</body>`, { runScripts: 'outside-only' });
    window.eval(script);
    return window.document;
}

const settle = () => new Promise(resolve => setTimeout(resolve, 20));
const title = document => document.querySelector('#guestCastHeader').textContent;
const show = (document, cards) => { document.querySelector('#guestCastContent').innerHTML = cards; };

test('titles the row when every card is a French voice', () => {
    assert.equal(title(open(page(neo + woody + jesse))), 'Voix françaises');
});

test('keeps the title when a real guest star is present', () => {
    assert.equal(title(open(page(neo + guest))), 'Guest Stars');
});

test('keeps the title of an empty row', () => {
    assert.equal(title(open(page())), 'Guest Stars');
});

test('titles the row when the cards arrive later', async () => {
    const document = open(page());
    show(document, neo);
    await settle();
    assert.equal(title(document), 'Voix françaises');
});

test('restores the title when the page is reused for real guest stars', async () => {
    const document = open(page(neo));
    show(document, guest);
    await settle();
    assert.equal(title(document), 'Guest Stars');
});

test('titles a page opened after the script loaded', async () => {
    const document = open('');
    document.body.innerHTML = page(woody);
    await settle();
    assert.equal(title(document), 'Voix françaises');
});

test('handles each cached item page on its own', () => {
    const document = open(page(guest) + page(neo));
    const titles = [...document.querySelectorAll('#guestCastHeader')].map(h => h.textContent);
    assert.deepEqual(titles, ['Guest Stars', 'Voix françaises']);
});

test('lets long roles wrap, in the voices row only', () => {
    const wraps = html => {
        const document = open(html);
        const role = document.querySelector('.cardText-secondary');
        return document.defaultView.getComputedStyle(role).whiteSpace === 'normal';
    };

    assert.equal(wraps(page(neo)), true);
    assert.equal(wraps(page(guest)), false);
});

test('sizes the cards like the cast row, with SleekFin only', () => {
    const width = (root, html) => {
        const document = open(html);
        document.documentElement.className = root;
        return document.defaultView.getComputedStyle(document.querySelector('.card')).width;
    };

    assert.equal(width('sleekfin-details-mounted', page(neo)), '164px');
    assert.notEqual(width('', page(neo)), '164px');
    assert.equal(width('sleekfin-details-mounted', page(neo + guest)), '164px');
    assert.notEqual(width('sleekfin-details-mounted', page(guest)), '164px');
});
