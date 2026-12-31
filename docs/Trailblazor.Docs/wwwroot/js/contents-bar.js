// A narrow screen's contents open over the page, so they close as a menu does: on a press outside them, on Escape and
// when focus leaves, as it does when one of their links is followed. The layout imports this on every page.
const openBar = () => document.querySelector('.docs-article__folded[open]');

// Not click, which Safari on a phone doesn't send for a tap on plain text. A scroll sends no pointerup, and a drag that
// starts in the bar, such as over some of its text, may end outside it.
let pressed = null;
addEventListener('pointerdown', event => {
    pressed = event.target;
});
addEventListener('pointerup', event => closeUnless(bar => bar.contains(event.target) || bar.contains(pressed)));

// When a link is pressed, Safari focuses the page's main element around the bar, not the link.
addEventListener('focusin', event =>
    closeUnless(bar => bar.contains(event.target) || event.target.contains(bar)));

function closeUnless(inside) {
    const bar = openBar();
    if (bar && !inside(bar)) {
        bar.open = false;
    }
}

addEventListener('keydown', event => {
    const bar = event.key === 'Escape' ? openBar() : null;
    if (bar) {
        bar.open = false;
        bar.querySelector('summary').focus({ preventScroll: true });
    }
});

// The bar opens at the link to the section in view. The table of contents scrolls its list to that link only as the
// section changes, which it can't do while the bar is closed, and scrollIntoView would move the page under the bar too.
// A toggle doesn't bubble, so it's caught on its way down.
addEventListener('toggle', event => {
    const panel = event.target === openBar() ? event.target.querySelector('.docs-article__panel') : null;
    const current = panel?.querySelector('[aria-current]');
    if (current) {
        panel.scrollTop = current.offsetTop - panel.clientHeight / 2;
    }
}, { capture: true });
