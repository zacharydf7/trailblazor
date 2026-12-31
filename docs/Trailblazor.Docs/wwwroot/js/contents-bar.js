// A narrow screen's contents open over the page, so they close as a menu does: on a press outside them, on Escape and
// when focus leaves, which following one of their links does too. The layout imports this on every page.
const openBar = () => document.querySelector('.docs-article__folded[open]');

addEventListener('click', event => closeUnless(bar => bar.contains(event.target)));

// Safari doesn't focus a link that's pressed, but the page's main element around the bar.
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

// The bar opens at the link to the section in view; scrollIntoView would move the page under the bar too. A toggle
// doesn't bubble, so it's caught on its way down.
addEventListener('toggle', event => {
    const panel = event.target === openBar() ? event.target.querySelector('.docs-article__panel') : null;
    const current = panel?.querySelector('[aria-current]');
    if (current) {
        panel.scrollTop = current.offsetTop - panel.clientHeight / 2;
    }
}, { capture: true });
