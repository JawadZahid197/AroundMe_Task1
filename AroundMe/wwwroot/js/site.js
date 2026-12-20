document.addEventListener('error', event => {
    const image = event.target;
    if (!(image instanceof HTMLImageElement) || !image.dataset.photo) return;
    image.src = '/images/' + image.dataset.photo + '.jpg';
    delete image.dataset.photo;
}, true);

document.querySelector('#copy-place')?.addEventListener('click', async () => {
    const status = document.querySelector('#copy-status');
    const field = document.querySelector('#place-url');
    const url = location.origin + location.pathname + location.search;
    try {
        await navigator.clipboard.writeText(url);
        field.hidden = true;
        status.textContent = 'Link copied';
    } catch {
        field.value = url;
        field.hidden = false;
        field.select();
        status.textContent = 'Copy the selected link below.';
    }
});
