// Titles Jellyfin's guest row "Voix françaises" when it holds only French voices.
(() => {
    const TITLE = 'Voix françaises';
    // The suffix the plugin gives every role it adds.
    const VOICE_ROLE = /\(voix (de .+|d'.+|française)\)/;

    const ROW_CLASS = 'dubbingActorsVoices';

    // SleekFin styles only the cast row, by its id. These are its rules for that row, applied to ours.
    const SLEEKFIN = `html.sleekfin-details-mounted #guestCastCollapsible.${ROW_CLASS}`;

    const style = document.createElement('style');
    style.textContent = `
        /* Jellyfin cuts roles to one line, which would hide who is being voiced. */
        .${ROW_CLASS} .cardText-secondary { white-space: normal; }

        ${SLEEKFIN} > [is="emby-scroller"] { overflow-y: hidden; padding: 0 !important; }
        ${SLEEKFIN} > [is="emby-scroller"]:not(.scrollX) { overflow-x: hidden; }
        ${SLEEKFIN} > .emby-scrollbuttons { padding-right: 0 !important; }
        ${SLEEKFIN} #guestCastContent { display: flex; padding: 0 0 5px !important; }
        ${SLEEKFIN} .card { box-sizing: border-box; flex: 0 0 164px; padding-inline-end: 16px; width: 164px !important; }
        ${SLEEKFIN} .cardBox { margin: 0 !important; }
        ${SLEEKFIN} .cardPadder { padding-bottom: 133.333% !important; }
        html[data-sleekfin-cast-crew-shape="Circle"]${SLEEKFIN.slice(4)} .cardPadder { padding-bottom: 100% !important; }
        ${SLEEKFIN} .cardOverlayContainer { background: linear-gradient(180deg, transparent 55%, rgba(0, 0, 0, 0.64)); }
        ${SLEEKFIN} .cardText { font: 500 13px/18px var(--sleekfin-font-family); padding: 6px 0 0; text-align: start !important; }
        ${SLEEKFIN} .cardText-secondary { font-size: 12px; font-weight: 400; padding-top: 1px; }
        ${SLEEKFIN} .cardText a { color: inherit; text-decoration: none; }
        html.layout-tv${SLEEKFIN.slice(4)} > [is="emby-scroller"] { margin-block: 0; }
        @media (max-width: 767px) {
            ${SLEEKFIN} .card { flex-basis: 148px; width: 148px !important; }
        }
    `;
    document.head.append(style);

    function updateTitle(section) {
        const header = section.querySelector('#guestCastHeader');
        if (!header) {
            return;
        }

        header.dataset.originalTitle ??= header.textContent;

        const cards = [...section.querySelectorAll('.personCard')];
        const voices = cards.filter(card => VOICE_ROLE.test(card.textContent));
        section.classList.toggle(ROW_CLASS, voices.length > 0);
        const onlyVoices = voices.length > 0 && voices.length === cards.length;
        const title = onlyVoices ? TITLE : header.dataset.originalTitle;

        // Writing only on change keeps the observer from triggering itself forever.
        if (header.textContent !== title) {
            header.textContent = title;
        }
    }

    function updateAll() {
        // Jellyfin keeps several item pages in the document, so the id is not unique.
        document.querySelectorAll('#guestCastCollapsible').forEach(updateTitle);
    }

    new MutationObserver(updateAll).observe(document.body, { childList: true, subtree: true });
    updateAll();
})();
