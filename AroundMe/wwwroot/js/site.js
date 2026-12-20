document.addEventListener('error', event => {
    const image = event.target;
    if (!(image instanceof HTMLImageElement) || !image.dataset.photo) return;
    image.src = '/images/' + image.dataset.photo + '.jpg';
    delete image.dataset.photo;
}, true);
