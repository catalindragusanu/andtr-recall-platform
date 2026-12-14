(() => {
    'use strict';

    // Live heart rate from a watch over Web Bluetooth (standard Heart Rate service 0x180D, measurement 0x2A37).
    // Phase 0 test: readings live only in this tab. Styling via CSSOM (CSP-safe).
    const root = document.querySelector('[data-heart="stage"]');
    if (!root) return;
    const el = name => document.querySelector(`[data-heart="${name}"]`);
    const WINDOW_MS = 120000;
    const readings = [];
    let device = null, characteristic = null, userDisconnected = false, retries = 0;
    let lastAnnounce = 0, staleTimer = null, reconnectTimer = null, connecting = false;

    function status(text, state) {
        if (el('status').textContent !== text) el('status').textContent = text;
        root.dataset.state = state || '';
    }

    if (!window.isSecureContext || !navigator.bluetooth) {
        status(window.isSecureContext
            ? 'This browser cannot use Bluetooth. Open this page in Chrome or Edge on the laptop.'
            : 'Bluetooth requires a secure page. Open ANDtr at localhost or over HTTPS.', 'error');
        el('connect').disabled = el('connect-any').disabled = true;
        return;
    }

    /** Parses a Heart Rate Measurement value (Bluetooth GATT spec): flags byte, then uint8 or uint16 bpm. */
    function parse(view) {
        if (!view || view.byteLength < 2) return null;
        const flags = view.getUint8(0);
        if ((flags & 1) && view.byteLength < 3) return null;
        const bpm = flags & 0x1 ? view.getUint16(1, true) : view.getUint8(1);
        const contactSupported = (flags & 0x4) !== 0;
        return { bpm, contact: contactSupported ? (flags & 0x2) !== 0 : null };
    }

    function render(reading) {
        if (!reading) return;
        if (reading.contact === false || reading.bpm === 0) {
            clearReading();
            status('Waiting for a valid reading. Check that the watch is snug on your wrist.', 'no-contact');
            return;
        }
        const now = Date.now();
        readings.push({ t: now, bpm: reading.bpm });
        while (readings.length && readings[0].t < now - WINDOW_MS) readings.shift();

        el('bpm').textContent = String(reading.bpm);
        // The heart beats at the measured rate.
        root.style.setProperty('--beat', `${(60 / reading.bpm).toFixed(3)}s`);
        status(`Live from ${device?.name || 'your watch'}.`, 'live');
        el('last').textContent = `Last reading at ${new Date(now).toLocaleTimeString()}.`;
        clearTimeout(staleTimer);
        staleTimer = setTimeout(() => {
            clearReading();
            status('Waiting for new readings. Check that the broadcast is still active.', 'connecting');
        }, 12000);

        const values = readings.map(r => r.bpm);
        session.min = Math.min(session.min, reading.bpm);
        session.max = Math.max(session.max, reading.bpm);
        session.sum += reading.bpm; session.n += 1;
        el('min').textContent = String(session.min);
        el('max').textContent = String(session.max);
        el('avg').textContent = String(Math.round(session.sum / session.n));
        el('count').textContent = String(session.n);

        const lo = Math.min(...values) - 5, hi = Math.max(...values) + 5;
        el('line').setAttribute('points', readings.map(r =>
            `${(300 - (now - r.t) / WINDOW_MS * 300).toFixed(1)},${(100 - (r.bpm - lo) / Math.max(1, hi - lo) * 100).toFixed(1)}`).join(' '));

        if (now - lastAnnounce > 60000) { el('announce').textContent = `Heart rate ${reading.bpm} beats per minute.`; lastAnnounce = now; }
    }

    const session = { min: Infinity, max: -Infinity, sum: 0, n: 0 };

    function clearReading() {
        clearTimeout(staleTimer);
        el('bpm').textContent = '–';
    }

    function onMeasurement(event) { render(parse(event.target.value)); }

    function setBusy(busy) {
        el('connect').disabled = el('connect-any').disabled = busy;
        const preview = el('simulate');
        if (preview) preview.disabled = busy;
    }

    function clearConnection() {
        clearTimeout(reconnectTimer);
        clearReading();
        characteristic?.removeEventListener('characteristicvaluechanged', onMeasurement);
        characteristic = null;
        if (device) {
            device.removeEventListener('gattserverdisconnected', onDisconnected);
            if (device.gatt.connected) device.gatt.disconnect();
            device = null;
        }
        el('disconnect').hidden = true;
        setBusy(false);
    }

    async function subscribeToDevice(selected, signal) {
        status(`Connecting to ${selected.name || 'the watch'}…`, 'connecting');
        const server = await selected.gatt.connect();
        if (device !== selected) { server.disconnect(); return; }
        if (signal.aborted) return;
        const service = await server.getPrimaryService('heart_rate');
        const measurement = await service.getCharacteristic('heart_rate_measurement');
        if (device !== selected || signal.aborted) return;
        characteristic?.removeEventListener('characteristicvaluechanged', onMeasurement);
        characteristic = measurement;
        status(`Connected to ${selected.name || 'your watch'}. Waiting for the first reading…`, 'connecting');
        characteristic.addEventListener('characteristicvaluechanged', onMeasurement);
        await characteristic.startNotifications();
        if (device !== selected || signal.aborted) return;
        retries = 0;
        el('device').textContent = `Device: ${selected.name || 'unnamed'}.`;
        el('announce').textContent = 'Watch connected.';
        el('disconnect').hidden = false;
    }

    async function subscribe() {
        const selected = device;
        const attempt = new AbortController();
        let timer;
        try {
            await Promise.race([
                subscribeToDevice(selected, attempt.signal),
                new Promise((_, reject) => {
                    timer = setTimeout(() => {
                        attempt.abort();
                        reject(new Error('The Bluetooth connection timed out. Keep the broadcast screen open and try again.'));
                    }, 15000);
                })
            ]);
        } finally {
            clearTimeout(timer);
        }
    }

    async function connect(acceptAll) {
        if (connecting || device) return;
        connecting = true;
        setBusy(true);
        status('Choose your broadcasting watch…', 'connecting');
        userDisconnected = false;
        try {
            device = await navigator.bluetooth.requestDevice(acceptAll
                ? { acceptAllDevices: true, optionalServices: ['heart_rate'] }
                : { filters: [{ namePrefix: 'HUAWEI WATCH HR' }, { services: ['heart_rate'] }], optionalServices: ['heart_rate'] });
            device.addEventListener('gattserverdisconnected', onDisconnected);
            await subscribe();
        } catch (error) {
            if (error.name === 'NotFoundError' && !device) status('No watch chosen. Check that heart rate broadcast is on, then try again.', 'error');
            else if (error.name === 'NotFoundError') status(`${device.name || 'This device'} does not offer a heart-rate service. Is heart rate broadcast on?`, 'error');
            else status(`Could not connect: ${error.message}`, 'error');
            clearConnection();
        } finally {
            connecting = false;
        }
    }

    async function onDisconnected() {
        clearReading();
        if (userDisconnected || !device) { status('Disconnected.', ''); return; }
        if (retries >= 5) {
            clearConnection();
            status('Connection lost. Press Connect watch to try again.', 'error');
            return;
        }
        retries += 1;
        status(`Connection lost, reconnecting (attempt ${retries} of 5)…`, 'connecting');
        clearTimeout(reconnectTimer);
        reconnectTimer = setTimeout(async () => {
            if (!device || userDisconnected) return;
            try { await subscribe(); } catch { if (!userDisconnected) onDisconnected(); }
        }, 1000 * retries);
    }

    el('connect').addEventListener('click', () => connect(false));
    el('connect-any').addEventListener('click', () => connect(true));
    el('disconnect').addEventListener('click', () => {
        userDisconnected = true;
        clearConnection();
        status('Disconnected.', '');
    });
})();
