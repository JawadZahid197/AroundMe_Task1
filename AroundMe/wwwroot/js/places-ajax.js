const categories = document.querySelector('.categories');
const results = document.getElementById('place-results');
let pending;
let liveRequest;
let refreshNeeded = false;

// Preserve the selected category and replace only the changing sections.
async function refreshDirectory() {
    if (results.hasAttribute('aria-busy')) {
        refreshNeeded = true;
        return;
    }
    liveRequest?.abort();
    liveRequest = new AbortController();
    try {
        const response = await fetch(location.href, {signal:liveRequest.signal, cache:'no-store'});
        if (!response.ok) throw Error();
        const page = new DOMParser().parseFromString(await response.text(), 'text/html');
        for (const selector of ['.directory-heading span', '#place-results', '.collections']) {
            const incoming = page.querySelector(selector);
            if (incoming) document.querySelector(selector).replaceChildren(...incoming.childNodes);
        }
    } catch (error) {
        if (error.name !== 'AbortError') console.warn('Could not refresh the directory.');
    }
}
document.addEventListener('places-changed', refreshDirectory);
window.addEventListener('pageshow', event => { if (event.persisted) refreshDirectory(); });

categories.addEventListener('click', async event => {
    const link = event.target.closest('a');
    if (!link || event.ctrlKey || event.metaKey || event.shiftKey || event.altKey) return;
    event.preventDefault();
    liveRequest?.abort();
    pending?.abort();
    pending = new AbortController();
    const url = new URL(link.href);
    results.setAttribute('aria-busy','true');
    try {
        const response = await fetch(categories.dataset.endpoint + url.search, {signal:pending.signal});
        if (!response.ok) throw Error();
        results.innerHTML = await response.text();
        for (const item of categories.querySelectorAll('a'))
            item.setAttribute('aria-current',item === link ? 'page' : 'false');
        history.replaceState(null,'',url);
        results.removeAttribute('aria-busy');
        if (refreshNeeded) {
            refreshNeeded = false;
            refreshDirectory();
        }
    } catch (error) {
        if (error.name !== 'AbortError') location.assign(url);
    }
});
