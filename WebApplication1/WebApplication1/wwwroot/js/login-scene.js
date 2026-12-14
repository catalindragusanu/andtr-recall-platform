(() => {
    'use strict';

    const button = document.querySelector('.login-motion');
    if (!button || !CSS.supports('transform-style', 'preserve-3d')) return;
    const scene = document.querySelector('.login-scene');
    const reducedMotion = matchMedia('(prefers-reduced-motion: reduce)');
    let paused = false;

    function update() {
        scene.classList.toggle('login-scene-animated', !reducedMotion.matches);
        scene.classList.toggle('login-scene-paused', paused || document.hidden);
        button.hidden = reducedMotion.matches;
        button.textContent = paused ? 'Resume background' : 'Pause background';
    }

    button.addEventListener('click', () => {
        paused = !paused;
        update();
    });
    reducedMotion.addEventListener('change', update);
    document.addEventListener('visibilitychange', update);
    update();

    // Gentle pointer tilt (max ~6deg) on devices with a fine pointer; off when paused or with reduced motion.
    const finePointer = matchMedia('(pointer: fine)');
    let frame = 0;
    window.addEventListener('pointermove', event => {
        if (!finePointer.matches || reducedMotion.matches || paused || frame) return;
        frame = requestAnimationFrame(() => {
            frame = 0;
            const x = event.clientX / innerWidth - .5, y = event.clientY / innerHeight - .5;
            scene.style.setProperty('--tilt-x', `${(x * 12).toFixed(2)}deg`);
            scene.style.setProperty('--tilt-y', `${(-y * 8).toFixed(2)}deg`);
        });
    }, { passive: true });
    button.addEventListener('click', () => {
        if (paused) { scene.style.removeProperty('--tilt-x'); scene.style.removeProperty('--tilt-y'); }
    });
})();
