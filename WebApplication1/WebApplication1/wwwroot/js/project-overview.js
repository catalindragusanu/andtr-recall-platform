(() => {
    'use strict';

    // Live project overview pop-up. Polls /ProjectOverview/Index/{id} every 10 s while open and the tab is visible,
    // sending If-None-Match so an unchanged project costs a body-less 304. Charts animate between values;
    // with reduced motion they update instantly. All styling goes through CSSOM (CSP-safe, no inline style attributes).
    const dialog = document.getElementById('project-overview');
    if (!dialog || typeof dialog.showModal !== 'function') return;

    const POLL_MS = 10000;
    const field = name => dialog.querySelector(`[data-overview="${name}"]`);
    const title = document.getElementById('overview-title');
    const reducedMotion = matchMedia('(prefers-reduced-motion: reduce)');
    const dateFormat = new Intl.DateTimeFormat(undefined, { dateStyle: 'medium', timeStyle: 'medium' });
    const timeFormat = new Intl.DateTimeFormat(undefined, { timeStyle: 'medium' });
    const bars = new Map();
    const figures = new Map();
    let current;

    function node(tag, text, className) {
        const element = document.createElement(tag);
        if (text) element.textContent = text;
        if (className) element.className = className;
        return element;
    }

    const plural = (n, one, many) => `${n} ${n === 1 ? one : many}`;
    const duration = ms => reducedMotion.matches ? 0 : ms;

    /** Horizontal bars. scale 'total' = share of the sum (their original behaviour); 'max' = relative to the largest row. */
    function chart(name, rows, scale = 'total') {
        const host = field(name);
        const denominator = scale === 'max' ? Math.max(0, ...rows.map(r => r.count)) : rows.reduce((sum, row) => sum + row.count, 0);
        rows.forEach(({ label, count }, index) => {
            const key = `${name}-${index}`;
            let entry = bars.get(key);
            if (!entry) {
                const text = node('span');
                const value = node('strong');
                const heading = node('div', null, 'overview-bar-label');
                heading.append(text, value);
                const track = node('div', null, 'overview-bar-track');
                track.setAttribute('aria-hidden', 'true');
                const fill = node('div', null, `overview-bar-fill overview-bar-${key}`);
                track.append(fill);
                host.append(heading, track);
                entry = { text, value, fill, heading, track, ratio: 0 };
                bars.set(key, entry);
            }
            entry.text.textContent = label;
            entry.value.textContent = String(count);
            const ratio = denominator ? count / denominator : 0;
            if (ratio !== entry.ratio) {
                const before = getComputedStyle(entry.fill).transform;
                entry.animation?.cancel();
                entry.animation = entry.fill.animate(
                    [{ transform: before }, { transform: `scaleX(${ratio})` }],
                    { duration: duration(650), delay: reducedMotion.matches ? 0 : index * 70, fill: 'forwards', easing: 'cubic-bezier(.2,.8,.2,1)' });
                entry.ratio = ratio;
            }
        });
        // Fewer rows than last time (e.g. a company dropped out of the top five): remove the extras.
        for (let index = rows.length; bars.has(`${name}-${index}`); index++) {
            const entry = bars.get(`${name}-${index}`);
            entry.heading.remove();
            entry.track.remove();
            bars.delete(`${name}-${index}`);
        }
        if (!rows.length && !host.querySelector('.text-muted')) host.append(node('p', 'Nothing to show yet.', 'text-muted small mb-0'));
        if (rows.length) host.querySelector(':scope > p.text-muted')?.remove();
    }

    /** Count-up for the key figures; flashes a figure whose value changed after the first load. */
    function figure(name, value, flash) {
        const element = dialog.querySelector(`[data-figure="${name}"]`);
        const from = figures.get(name) ?? 0;
        figures.set(name, value);
        if (from === value) { element.textContent = String(value); return; }
        if (flash) {
            const box = element.parentElement;
            box.classList.remove('is-changed');
            void box.offsetWidth;
            box.classList.add('is-changed');
        }
        const ms = duration(700);
        if (!ms) { element.textContent = String(value); return; }
        const start = performance.now();
        const step = now => {
            const t = Math.min(1, (now - start) / ms);
            element.textContent = String(Math.round(from + (value - from) * (1 - Math.pow(1 - t, 3))));
            if (t < 1 && dialog.open) requestAnimationFrame(step);
        };
        requestAnimationFrame(step);
    }

    function gauge(risk) {
        const value = field('gauge');
        value.style.strokeDasharray = `${risk.percent} 100`;
        value.setAttribute('class', `value risk-${risk.level.toLowerCase()}`);
        const level = field('level');
        level.textContent = risk.level === 'None' ? 'No notices yet' : risk.level;
        level.className = `overview-level risk-${risk.level.toLowerCase()}`;
        field('explanation').textContent = risk.explanation;
    }

    function donut(classes) {
        const total = classes.reduce((sum, c) => sum + c.count, 0);
        let offset = 0;
        classes.forEach((c, index) => {
            const pct = total ? c.count / total * 100 : 0;
            const seg = dialog.querySelector(`[data-donut="${index}"]`);
            // A hair of gap between segments, so neighbours stay distinguishable.
            const length = pct > 1.2 ? pct - 1.2 : pct;
            seg.style.strokeDasharray = `${length} ${100 - length}`;
            seg.style.strokeDashoffset = String(-offset);
            offset += pct;
        });
        field('donut-total').textContent = String(total);
        field('classes').replaceChildren(...classes.map((c, index) => {
            const row = node('div', null, 'overview-legend-row');
            row.append(node('span', null, `overview-swatch seg-${index}`), node('span', c.label), node('strong', String(c.count)));
            return row;
        }));
    }

    function years(list) {
        const host = field('years');
        const max = Math.max(1, ...list.map(y => y.count));
        const existing = new Map([...host.children].map(column => [column.dataset.year, column]));
        const columns = list.map((y, index) => {
            let column = existing.get(String(y.year));
            if (!column) {
                column = node('div', null, 'overview-year');
                column.dataset.year = String(y.year);
                const bar = node('span', null, 'overview-year-bar');
                bar.style.transitionDelay = reducedMotion.matches ? '0s' : `${index * 45}ms`;
                column.append(node('b', null, 'overview-year-count'), bar, node('small', String(y.year)));
            }
            column.querySelector('.overview-year-count').textContent = String(y.count);
            column.dataset.height = String(Math.max(4, Math.round(y.count / max * 100)));
            column.title = plural(y.count, 'notice', 'notices') + ` classified in ${y.year}`;
            return column;
        });
        host.replaceChildren(...columns);
        host.classList.toggle('is-dense', list.length > 8);
        // Next frame so new bars start at 0 and grow (CSS transition on height).
        requestAnimationFrame(() => columns.forEach(c => { c.querySelector('.overview-year-bar').style.height = `${c.dataset.height}%`; }));
        if (!list.length) host.append(node('p', 'No dated notices yet.', 'text-muted small mb-0'));
        field('years-text').textContent = list.length
            ? list.map(y => `${y.year}: ${y.count}`).join(', ')
            : 'No dated notices yet.';
    }

    function activity(items, session) {
        const keyOf = item => `${item.label}|${item.review}|${item.at}`;
        const seen = session.seen;
        field('activity').replaceChildren(...(items.length ? items.map(item => {
            const line = node('li', null, `overview-feed-item kind-${item.kind || 'other'}`);
            line.append(node('strong', item.label), node('span', item.review),
                node('time', dateFormat.format(new Date(item.at)), 'text-muted small'));
            line.lastChild.dateTime = item.at;
            if (seen && !seen.has(keyOf(item))) line.classList.add('is-new');
            return line;
        }) : [node('li', 'No activity yet.', 'text-muted')]));
        const fresh = seen ? items.filter(item => !seen.has(keyOf(item))).length : 0;
        session.seen = new Set(items.map(keyOf));
        return fresh;
    }

    function render(data, session) {
        const first = !session.rendered;
        title.textContent = data.name;
        const description = field('description');
        description.textContent = data.description || '';
        description.hidden = !data.description;

        gauge(data.risk);
        const classI = data.classes.find(c => c.label === 'Class I')?.count ?? 0;
        figure('reviews', data.reviews.length, !first);
        figure('notices', data.notices, !first);
        figure('classI', classI, !first);
        figure('shared', data.shared, !first);
        figure('comments', data.comments, !first);

        chart('progress', [{ label: 'In progress', count: data.inProgress }, { label: 'Done', count: data.done }]);
        field('shared').textContent = `${data.shared} shared ${data.shared === 1 ? 'review' : 'reviews'}`;
        donut(data.classes);
        years(data.years);
        chart('firms', data.firms.map(f => ({ label: f.name, count: f.count })), 'max');
        const fresh = activity(data.activity, session);

        const reviews = field('reviews');
        const focusedUrl = reviews.contains(document.activeElement) ? document.activeElement.getAttribute('href') : null;
        reviews.replaceChildren(...(data.reviews.length ? data.reviews.map(review => {
            const line = node('li');
            const link = node('a', review.name);
            link.href = review.url;
            line.append(link, node('span', `${review.status} · ${plural(review.notices, 'notice', 'notices')}`, 'text-muted small'));
            return line;
        }) : [node('li', 'No reviews to show.', 'text-muted')]));
        if (focusedUrl) {
            const link = [...reviews.querySelectorAll('a')].find(a => a.getAttribute('href') === focusedUrl);
            (link || dialog.querySelector('button')).focus({ preventScroll: true });
        }
        field('content').hidden = false;
        session.changedAt = new Date();
        session.rendered = true;
        if (!first) field('announce').textContent = fresh
            ? `Project data updated: ${plural(fresh, 'new activity item', 'new activity items')}.`
            : 'Project data updated.';
    }

    /** "Live · data from 11:48:21 · checked 3 s ago", refreshed every second while open. */
    function tick() {
        const session = current;
        if (!session || !dialog.open || !session.changedAt) return;
        const ago = Math.max(0, Math.round((Date.now() - session.checkedAt) / 1000));
        const live = document.hidden ? 'Paused' : session.failed ? 'Refresh failed' : 'Live';
        field('updated').textContent = `${live} · data from ${timeFormat.format(session.changedAt)} · checked ${ago < 2 ? 'just now' : `${ago} s ago`}`;
        dialog.classList.toggle('is-stale', ago > POLL_MS / 1000 * 3);
    }

    async function refresh(session) {
        if (current !== session || !dialog.open || session.request || session.unavailable) return;
        clearTimeout(session.timer);
        if (document.hidden) return; // resumes on visibilitychange
        const request = new AbortController();
        session.request = request;
        const timeout = setTimeout(() => request.abort(), 12000);
        const retry = field('retry');
        if (document.activeElement === retry) dialog.querySelector('button').focus();
        retry.hidden = true;
        try {
            const headers = { Accept: 'application/json' };
            if (session.etag) headers['If-None-Match'] = session.etag;
            const response = await fetch(session.url, { signal: request.signal, cache: 'no-store', headers });
            if (response.redirected || [401, 403, 404].includes(response.status)) {
                if (current === session && dialog.open) {
                    session.unavailable = true;
                    session.changedAt = null;
                    clearContent();
                    field('status').textContent = 'This project overview is no longer available.';
                }
                return;
            }
            if (current !== session || !dialog.open) return;
            if (response.status !== 304) {
                if (!response.ok) throw new Error('Update failed');
                const data = await response.json();
                if (current !== session || !dialog.open) return;
                session.etag = response.headers.get('ETag');
                render(data, session);
            }
            session.checkedAt = Date.now();
            session.failed = false;
            field('status').textContent = '';
            dialog.classList.add('is-live');
            tick();
            session.timer = setTimeout(() => refresh(session), POLL_MS);
        } catch {
            if (current !== session || !dialog.open) return;
            session.failed = true;
            dialog.classList.remove('is-live');
            field('status').textContent = 'Could not refresh this overview.';
            field('retry').hidden = false;
            tick();
            session.timer = setTimeout(() => refresh(session), POLL_MS * 3);
        } finally {
            clearTimeout(timeout);
            session.request = null;
        }
    }

    function clearContent() {
        title.textContent = 'Project overview';
        field('updated').textContent = '';
        field('content').hidden = true;
        field('announce').textContent = '';
        dialog.classList.remove('is-live', 'is-stale');
        ['progress', 'classes', 'activity', 'reviews', 'shared', 'description', 'years', 'firms'].forEach(name => field(name).replaceChildren());
        field('gauge').style.strokeDasharray = '0 100';
        dialog.querySelectorAll('[data-donut]').forEach(seg => { seg.style.strokeDasharray = '0 100'; seg.style.strokeDashoffset = '0'; });
        dialog.querySelectorAll('[data-figure]').forEach(f => { f.textContent = '0'; f.parentElement.classList.remove('is-changed'); });
        bars.clear();
        figures.clear();
    }

    document.querySelectorAll('[data-project-overview]').forEach(trigger => {
        trigger.setAttribute('aria-haspopup', 'dialog');
        trigger.addEventListener('click', event => {
            if (event.ctrlKey || event.metaKey || event.shiftKey || event.altKey || dialog.open) return;
            event.preventDefault();
            current = { url: trigger.dataset.projectOverview, trigger, checkedAt: Date.now() };
            clearContent();
            field('status').textContent = 'Loading project data…';
            dialog.showModal();
            current.clock = setInterval(tick, 1000);
            refresh(current);
        });
    });
    field('retry').addEventListener('click', () => {
        if (current) refresh(current);
    });
    document.addEventListener('visibilitychange', () => {
        tick();
        if (!document.hidden && current && dialog.open) refresh(current);
    });
    dialog.addEventListener('close', () => {
        const session = current;
        current = null;
        clearTimeout(session?.timer);
        clearInterval(session?.clock);
        session?.request?.abort();
        clearContent();
        session?.trigger.focus();
    });
})();
