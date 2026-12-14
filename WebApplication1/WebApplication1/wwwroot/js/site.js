// Page behaviour lives here, not in inline handlers, so the Content-Security-Policy can forbid inline script.
(function () {
    'use strict';

    var reduceMotion = window.matchMedia && window.matchMedia('(prefers-reduced-motion: reduce)').matches;

    // <button data-confirm="Question?"> asks before its form is submitted.
    document.addEventListener('click', function (e) {
        var btn = e.target.closest('[data-confirm]');
        if (btn && !window.confirm(btn.getAttribute('data-confirm'))) {
            e.preventDefault();
        }
    });

    // <button data-action="back"> goes to the previous page.
    document.addEventListener('click', function (e) {
        if (e.target.closest('[data-action="back"]')) {
            e.preventDefault();
            history.back();
        }
    });

    // ---------- theme toggle ----------
    function currentTheme() { return document.documentElement.getAttribute('data-bs-theme') === 'light' ? 'light' : 'dark'; }
    function labelThemeButtons() {
        var next = currentTheme() === 'dark' ? 'light' : 'dark';
        document.querySelectorAll('[data-action="theme"]').forEach(function (b) {
            b.setAttribute('aria-label', 'Switch to ' + next + ' theme');
            b.setAttribute('title', 'Switch to ' + next + ' theme');
        });
    }
    document.addEventListener('click', function (e) {
        if (!e.target.closest('[data-action="theme"]')) return;
        var next = currentTheme() === 'dark' ? 'light' : 'dark';
        document.documentElement.setAttribute('data-bs-theme', next);
        try { localStorage.setItem('andtr-theme', next); } catch (err) { /* ignore */ }
        labelThemeButtons();
    });
    labelThemeButtons();

    // ---------- toasts: success messages fade out on their own, errors stay until closed ----------
    document.querySelectorAll('.toast-note[data-autohide]').forEach(function (t) {
        setTimeout(function () {
            t.classList.add('hiding');
            setTimeout(function () { t.remove(); }, reduceMotion ? 0 : 260);
        }, 6000);
    });

    // ---------- count-up figures: the server renders the final number, we only animate towards it ----------
    if (!reduceMotion) {
        document.querySelectorAll('[data-count]').forEach(function (el) {
            var target = parseInt(el.getAttribute('data-count'), 10);
            if (!(target > 0)) return;
            var start = null, dur = 900, fmt = new Intl.NumberFormat();
            el.textContent = '0';
            function step(ts) {
                if (start === null) start = ts;
                var p = Math.min(1, (ts - start) / dur), eased = 1 - Math.pow(1 - p, 3);
                el.textContent = fmt.format(Math.round(target * eased));
                if (p < 1) requestAnimationFrame(step);
            }
            requestAnimationFrame(step);
        });
    }

    // ---------- command palette (Ctrl/Cmd + K) ----------
    var dlg = document.getElementById('palette');
    if (!dlg || typeof dlg.showModal !== 'function') return;
    var input = dlg.querySelector('input');
    var list = dlg.querySelector('.palette-list');
    var endpoint = dlg.getAttribute('data-endpoint');
    var tpl = dlg.querySelector('template[data-actions]');
    var actions = Array.prototype.map.call(tpl ? tpl.content.querySelectorAll('[data-url]') : [], function (a) {
        return { title: a.getAttribute('data-title'), sub: a.getAttribute('data-sub') || '', url: a.getAttribute('data-url'), icon: a.getAttribute('data-icon') || 'arrow-right' };
    });
    var iconBase = dlg.getAttribute('data-icons');
    var items = [], active = -1, timer = null, seq = 0;

    function icon(name) {
        var ns = 'http://www.w3.org/2000/svg';
        var svg = document.createElementNS(ns, 'svg'); svg.setAttribute('class', 'icon'); svg.setAttribute('aria-hidden', 'true');
        var use = document.createElementNS(ns, 'use'); use.setAttribute('href', iconBase + '#' + name); svg.appendChild(use);
        return svg;
    }
    function setActive(i) {
        items.forEach(function (li, n) { li.setAttribute('aria-selected', n === i ? 'true' : 'false'); });
        active = i;
        if (i >= 0 && items[i]) { input.setAttribute('aria-activedescendant', items[i].id); items[i].scrollIntoView({ block: 'nearest' }); }
        else input.removeAttribute('aria-activedescendant');
    }
    function render(groups) {
        list.textContent = ''; items = [];
        groups.forEach(function (g) {
            if (!g.items.length) return;
            var h = document.createElement('li'); h.className = 'palette-group'; h.setAttribute('role', 'presentation'); h.textContent = g.label; list.appendChild(h);
            g.items.forEach(function (it) {
                var li = document.createElement('li');
                li.className = 'palette-item'; li.id = 'pi-' + items.length; li.setAttribute('role', 'option'); li.dataset.url = it.url;
                li.appendChild(icon(it.icon || g.icon || 'arrow-right'));
                var text = document.createElement('div');
                var t = document.createElement('div'); t.className = 'p-title'; t.textContent = it.title; text.appendChild(t);
                if (it.sub) { var s = document.createElement('div'); s.className = 'p-sub'; s.textContent = it.sub; text.appendChild(s); }
                li.appendChild(text);
                li.addEventListener('mousemove', function () { setActive(items.indexOf(li)); });
                li.addEventListener('click', function () { go(li.dataset.url); });
                list.appendChild(li); items.push(li);
            });
        });
        if (!items.length) {
            var empty = document.createElement('li'); empty.className = 'palette-empty'; empty.setAttribute('role', 'presentation');
            empty.textContent = 'Nothing matches “' + input.value.trim() + '”.'; list.appendChild(empty);
        }
        input.setAttribute('aria-expanded', items.length ? 'true' : 'false');
        setActive(items.length ? 0 : -1);
    }
    function localActions(q) {
        q = q.toLowerCase();
        return actions.filter(function (a) { return !q || (a.title + ' ' + a.sub).toLowerCase().indexOf(q) >= 0; });
    }
    function search() {
        var q = input.value.trim(), mine = ++seq;
        var groups = [{ label: 'Actions', items: localActions(q) }];
        if (q.length < 2) { render(groups); return; }
        fetch(endpoint + '?q=' + encodeURIComponent(q), { headers: { 'Accept': 'application/json' }, credentials: 'same-origin' })
            .then(function (r) { return r.ok ? r.json() : { groups: [] }; })
            .then(function (data) { if (mine === seq) render(groups.concat(data.groups || [])); })
            .catch(function () { if (mine === seq) render(groups); });
    }
    function go(url) { if (url && url.charAt(0) === '/' && url.charAt(1) !== '/') window.location.assign(url); }
    function open() {
        if (dlg.open) return;
        dlg.showModal(); input.value = ''; search(); input.focus();
    }

    document.addEventListener('keydown', function (e) {
        if ((e.ctrlKey || e.metaKey) && (e.key === 'k' || e.key === 'K')) { e.preventDefault(); open(); }
    });
    document.addEventListener('click', function (e) { if (e.target.closest('[data-action="palette"]')) { e.preventDefault(); open(); } });
    dlg.addEventListener('click', function (e) { if (e.target === dlg) dlg.close(); }); // click on the backdrop
    input.addEventListener('input', function () { clearTimeout(timer); timer = setTimeout(search, 140); });
    input.addEventListener('keydown', function (e) {
        if (e.key === 'ArrowDown') { e.preventDefault(); if (items.length) setActive((active + 1) % items.length); }
        else if (e.key === 'ArrowUp') { e.preventDefault(); if (items.length) setActive((active - 1 + items.length) % items.length); }
        else if (e.key === 'Enter') { e.preventDefault(); if (items[active]) go(items[active].dataset.url); }
    });
})();
