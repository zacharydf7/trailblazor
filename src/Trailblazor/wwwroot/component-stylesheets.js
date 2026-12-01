// A heavy component, such as the data grid, links a stylesheet of its own; on an interactive page only one component
// links each file. A newly added link applies only after it loads, so once each link loads the page keeps a copy of it
// in its head. The sheet then stays applied while the link passes from a component that goes away to the next one, or
// to a dock panel's own window.
const keep = link => {
    const kept = [...document.head.querySelectorAll('link[data-tb-stylesheet]')]
        .some(each => /** @type {HTMLLinkElement} */ (each).href === link.href);
    if (!kept) {
        document.head.appendChild(link.cloneNode());
    }
};

// Links that loaded before this script ran, as a prerendered page's do.
export const keepStylesheets = () => {
    for (const link of /** @type {NodeListOf<HTMLLinkElement>} */ (
        document.querySelectorAll('body link[data-tb-stylesheet]'))) {
        if (link.sheet) {
            keep(link);
        }
    }
};

keepStylesheets();
document.addEventListener('load', event => {
    const link = /** @type {HTMLLinkElement} */ (event.target);
    if (link.localName === 'link' && link.hasAttribute('data-tb-stylesheet') && !document.head.contains(link)) {
        keep(link);
    }
}, true);
