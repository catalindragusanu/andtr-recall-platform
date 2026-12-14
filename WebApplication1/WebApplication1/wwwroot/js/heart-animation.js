(() => {
    'use strict';

    // Live heart animation for the _LiveHeartRate panel. It does not talk to the watch itself: it watches the BPM and
    // state that heart-live.js writes into the panel and turns them into (1) a lub-dub on every beat, timed to the
    // measured rate, with ripple rings and (2) a sweeping ECG trace drawing one P-QRS-T complex per beat.
    // A clearly labelled simulated preview lets the animation be shown without a watch. CSP-safe: canvas + CSSOM only.
    const stage = document.querySelector('[data-heart="stage"]');
    const canvas = document.querySelector('[data-heart="ecg"]');
    if (!stage || !canvas || !canvas.getContext) return;

    const bpmEl = stage.querySelector('[data-heart="bpm"]');
    const heart = stage.querySelector('.heart-icon');
    const statusEl = document.querySelector('[data-heart="status"]');
    const simButton = document.querySelector('[data-heart="simulate"]');
    const reducedMotion = matchMedia('(prefers-reduced-motion: reduce)');
    const ctx = canvas.getContext('2d');
    if (!ctx) return;

    const SWEEP_PX_PER_S = 110;   // horizontal speed of the trace, like 25 mm/s paper
    const GAP_PX = 14;            // erased gap ahead of the sweep head
    let width = 0, height = 0, dpr = 1, x = 0, lastY = null, last = 0;
    let bpm = 0, live = false, nextBeat = 0, beatStart = -Infinity, rr = 1000;
    let colors = {};
    let sim = null;
    let frameId = 0;

    function readColors() {
        const css = getComputedStyle(stage);
        colors = {
            line: css.getPropertyValue('--c1-line').trim() || '#ff4d6d',
            grid: css.getPropertyValue('--grid-line').trim() || 'rgba(127,127,127,.15)',
            flat: css.getPropertyValue('--faint').trim() || '#8392aa',
        };
    }

    function resize() {
        dpr = Math.min(2, window.devicePixelRatio || 1);
        const rect = canvas.getBoundingClientRect();
        width = Math.max(1, Math.round(rect.width));
        height = Math.max(1, Math.round(rect.height));
        canvas.width = width * dpr;
        canvas.height = height * dpr;
        ctx.setTransform(dpr, 0, 0, dpr, 0, 0);
        ctx.clearRect(0, 0, width, height);
        x = 0; lastY = null;
        readColors();
        if (reducedMotion.matches) drawStatic();
    }

    const gauss = (t, mu, sigma) => Math.exp(-((t - mu) ** 2) / (2 * sigma * sigma));

    /** ECG amplitude (-0.3..1) for a time in ms since the start of the current beat. Shapes are in absolute ms. */
    function ecg(ms) {
        if (ms < 0 || !live) return 0;
        const t = Math.min(1, rr / 800); // compress the T wave at high rates so it doesn't run into the next beat
        return 0.12 * gauss(ms, 70, 22)          // P
            - 0.12 * gauss(ms, 150, 7)           // Q
            + 1.00 * gauss(ms, 170, 8)           // R
            - 0.28 * gauss(ms, 192, 9)           // S
            + 0.26 * gauss(ms, 170 + 210 * t, 40 * t + 8); // T
    }

    function yFor(value) {
        const mid = height * 0.62;
        return mid - value * height * 0.5 + (live ? 0 : (Math.random() - .5) * 0.8);
    }

    function beat(now) {
        beatStart = now;
        // Tell other views (the 3D heart in heart-3d.js) that a beat happened and how long the squeeze should last.
        stage.dispatchEvent(new CustomEvent('heartbeat', { detail: { duration: Math.min(0.62, rr / 1000 * 0.8) } }));
        if (reducedMotion.matches) return;
        heart.classList.remove('is-beating');
        void heart.getBoundingClientRect();
        heart.style.setProperty('--lubdub', `${Math.min(0.62, rr / 1000 * 0.8).toFixed(3)}s`);
        heart.classList.add('is-beating');
        const ring = document.createElement('span');
        ring.className = 'heart-ripple';
        ring.setAttribute('aria-hidden', 'true');
        ring.addEventListener('animationend', () => ring.remove());
        stage.append(ring);
    }

    function frame(now) {
        frameId = 0;
        if (reducedMotion.matches) return;
        const dt = Math.min(100, now - (last || now));
        last = now;
        if (live && bpm > 0 && now >= nextBeat) {
            rr = 60000 / bpm;
            nextBeat = Math.max(now, nextBeat) + rr;
            beat(now);
        }
        const advance = dt / 1000 * SWEEP_PX_PER_S;
        const steps = Math.max(1, Math.round(advance));
        ctx.lineWidth = 2;
        ctx.lineJoin = ctx.lineCap = 'round';
        ctx.strokeStyle = live ? colors.line : colors.flat;
        ctx.shadowColor = live ? colors.line : 'transparent';
        ctx.shadowBlur = live ? 6 : 0;
        for (let i = 1; i <= steps; i++) {
            const t = now - dt + dt * i / steps;
            const nx = x + advance / steps;
            const ny = yFor(ecg(t - beatStart));
            if (nx >= width) { x = 0; lastY = null; continue; }
            ctx.clearRect(nx, 0, GAP_PX, height);
            if (lastY !== null) {
                ctx.beginPath();
                ctx.moveTo(x, lastY);
                ctx.lineTo(nx, ny);
                ctx.stroke();
            }
            x = nx; lastY = ny;
        }
        frameId = requestAnimationFrame(frame);
    }

    /** Reduced motion: one still complex, no sweep. */
    function drawStatic() {
        ctx.clearRect(0, 0, width, height);
        ctx.lineWidth = 2;
        ctx.strokeStyle = colors.line;
        ctx.beginPath();
        const span = 900;
        for (let px = 0; px <= width; px++) {
            const ms = (px / width) * span * 2 % span;
            const y = height * 0.62 - (0.12 * gauss(ms, 70, 22) - 0.12 * gauss(ms, 150, 7) + gauss(ms, 170, 8) - 0.28 * gauss(ms, 192, 9) + 0.26 * gauss(ms, 380, 48)) * height * 0.5;
            px === 0 ? ctx.moveTo(px, y) : ctx.lineTo(px, y);
        }
        ctx.stroke();
    }

    /** Pick up BPM and state written by heart-live.js (or by the simulated preview). */
    function sync() {
        const value = parseInt(bpmEl.textContent, 10);
        const wasLive = live;
        bpm = Number.isFinite(value) ? value : 0;
        live = stage.dataset.state === 'live' && bpm > 0;
        if (live && !wasLive) nextBeat = performance.now();
        stage.classList.toggle('is-animated', live && !reducedMotion.matches);
    }
    new MutationObserver(sync).observe(stage, { subtree: true, childList: true, characterData: true, attributes: true, attributeFilter: ['data-state'] });

    // ---- Simulated preview (no watch needed). Never mixed with real readings: it stops as soon as Connect is pressed.
    function stopSim(message) {
        if (!sim) return;
        clearInterval(sim.timer);
        sim = null;
        simButton.textContent = 'Preview (simulated)';
        simButton.setAttribute('aria-pressed', 'false');
        stage.classList.remove('is-simulated');
        if (message !== undefined) {
            stage.dataset.state = '';
            bpmEl.textContent = '--';
            statusEl.textContent = message;
        }
    }
    function startSim() {
        let value = 72, phase = 0;
        const step = () => {
            phase += 1;
            // Gentle drift with an occasional "exercise" rise, staying in a believable 60–130 range.
            const target = 72 + 30 * Math.max(0, Math.sin(phase / 18)) + 4 * Math.sin(phase / 3);
            value += (target - value) * 0.25 + (Math.random() - .5) * 2;
            value = Math.max(58, Math.min(132, value));
            bpmEl.textContent = String(Math.round(value));
            stage.dataset.state = 'live';
        };
        sim = { timer: setInterval(step, 1000) };
        step();
        statusEl.textContent = 'Simulated preview: not real watch data.';
        simButton.textContent = 'Stop preview';
        simButton.setAttribute('aria-pressed', 'true');
        stage.classList.add('is-simulated');
    }
    simButton?.addEventListener('click', () => (sim ? stopSim('Not connected.') : startSim()));
    document.querySelectorAll('[data-heart="connect"], [data-heart="connect-any"]').forEach(b =>
        b.addEventListener('click', () => stopSim('Choose your broadcasting watch…'), { capture: true }));

    function updateMotion() {
        if (frameId) cancelAnimationFrame(frameId);
        frameId = 0;
        last = 0;
        resize();
        sync();
        if (!reducedMotion.matches) frameId = requestAnimationFrame(frame);
    }

    reducedMotion.addEventListener('change', updateMotion);
    new ResizeObserver(resize).observe(canvas);
    matchMedia('(prefers-color-scheme: dark)').addEventListener('change', readColors);
    new MutationObserver(readColors).observe(document.documentElement, { attributes: true, attributeFilter: ['data-bs-theme'] });
    updateMotion();
})();
