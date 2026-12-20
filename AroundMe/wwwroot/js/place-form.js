(() => {
    const input = document.querySelector('#Photo');
    const photo = document.querySelector('#photo-preview');
    const clear = document.querySelector('#clear-selection');
    const remove = document.querySelector('#RemovePhoto');
    const description = document.querySelector('#Description');
    const count = document.querySelector('#description-count');
    const original = photo.getAttribute('src');
    let preview;
    function update() {
        if (preview) URL.revokeObjectURL(preview);
        preview = null;
        input.setCustomValidity('');
        const file = input.files[0];
        clear.hidden = !file;
        if (file) {
            if (remove) remove.checked = false;
            if (file.size > 5 * 1024 * 1024 || !/\.(jpe?g|png|webp)$/i.test(file.name)) {
                input.setCustomValidity('Choose a JPG, PNG or WebP file up to 5 MB.');
                input.reportValidity();
            } else {
                preview = URL.createObjectURL(file);
            }
        }
        const source = preview || original;
        photo.hidden = !source || !!remove?.checked;
        if (source) photo.src = source;
        else photo.removeAttribute('src');
    }
    input.addEventListener('change', update);
    clear.addEventListener('click', () => { input.value = ''; update(); input.focus(); });
    remove?.addEventListener('change', () => { if (remove.checked) input.value = ''; update(); });
    function measure() { count.textContent = description.value.length + ' / ' + description.maxLength; }
    description.addEventListener('input', measure);
    update();
    measure();
})();
