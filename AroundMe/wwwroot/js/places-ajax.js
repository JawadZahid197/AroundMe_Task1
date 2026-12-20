const categories = document.querySelector('.categories');
const results = document.getElementById('place-results');
let pending;
categories.addEventListener('click', async event => {
    const link = event.target.closest('a');
    if (!link || event.ctrlKey || event.metaKey || event.shiftKey || event.altKey) return;
    event.preventDefault();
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
    } catch (error) {
        if (error.name !== 'AbortError') location.assign(url);
    }
});
