// Titles Jellyfin's guest row "Voix françaises" when it holds only French voices.
(() => {
    const TITLE = 'Voix françaises';
    // The suffix the plugin gives every role it adds.
    const VOICE_ROLE = /\(voix (de .+|d'.+|française)\)/;

    const ROW_CLASS = 'dubbingActorsVoices';

    // Jellyfin cuts roles to one line, which would hide who is being voiced.
    const style = document.createElement('style');
    style.textContent = `.${ROW_CLASS} .cardText-secondary { white-space: normal; }`;
    document.head.append(style);

    function updateTitle(section) {
        const header = section.querySelector('#guestCastHeader');
        if (!header) {
            return;
        }

        header.dataset.originalTitle ??= header.textContent;

        const cards = [...section.querySelectorAll('.personCard')];
        const onlyVoices = cards.length > 0 && cards.every(card => VOICE_ROLE.test(card.textContent));
        section.classList.toggle(ROW_CLASS, onlyVoices);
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
