// Runs in <head> before the page paints, so a saved theme never flashes the default one.
(function () {
    try {
        var t = localStorage.getItem('andtr-theme');
        if (t === 'light' || t === 'dark') document.documentElement.setAttribute('data-bs-theme', t);
    } catch (e) { /* storage blocked: keep the server default */ }
})();
