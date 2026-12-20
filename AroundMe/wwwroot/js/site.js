// Please see documentation at https://learn.microsoft.com/aspnet/core/client-side/bundling-and-minification
// for details on configuring this project to bundle and minify static web assets.

// Write your JavaScript code.

(() => {
 const photos = {"hero": "https://images.unsplash.com/photo-1501339847302-ac426a4a7cbb?w=1200&q=85", "cafe": "https://images.unsplash.com/photo-1442512595331-e89e73853f31?w=1200&q=85", "restaurant": "https://images.unsplash.com/photo-1517248135467-4c7edcad34c4?w=1200&q=85", "park": "https://images.unsplash.com/photo-1500530855697-b586d89ba3ee?w=1200&q=85", "study": "https://images.unsplash.com/photo-1497366754035-f200968a6e72?w=1200&q=85", "shopping": "https://images.unsplash.com/photo-1441986300917-64674bd600d8?w=1200&q=85", "auth": "https://images.unsplash.com/photo-1554118811-1e0d58224f24?w=1200&q=85"};
 function repair(img) {
   if (!img.dataset.photo) return; if (img.dataset.retried === '2') return; if (img.dataset.retried === '1') { img.dataset.retried = '2'; img.src = new URL('../images/' + img.dataset.photo + '.svg', document.querySelector('script[src*=site.js]').src).href; return; }
   img.dataset.retried = '1';
   img.src = photos[img.dataset.photo] || photos.hero;
   if (img.closest('.place-img') && !img.closest('.place-img').querySelector('.photo-note')) {
     const note = document.createElement('small'); note.className = 'photo-note'; note.textContent = 'Illustrative photo'; img.closest('.place-img').append(note);
   }
 }
 document.addEventListener('error', e => { if(e.target instanceof HTMLImageElement) repair(e.target); }, true);
 document.querySelectorAll('img[data-photo]').forEach(img => { if(img.complete && !img.naturalWidth) repair(img); });
})();
