// Each page's index.html carries a description, canonical link, Markdown link and Open Graph tags for that page alone,
// so the app drops them when it goes to another page.
export function dropPageTags() {
    document.head.querySelectorAll('meta[name="description"], meta[property^="og:"], link[rel="canonical"], '
        + 'link[rel="alternate"][type="text/markdown"]').forEach(tag => tag.remove());
}
