(() => {
    'use strict';

    // Anatomical 3D beating heart for the _LiveHeartRate panel, rendered with plain WebGL (no library, CSP-safe).
    // The heart is a signed-distance model built from smooth-blended primitives: ventricles tapering to a tilted
    // apex, right-ventricle bulge, both atria with auricles, aorta with its arch and three branches, pulmonary trunk
    // and its two branches, superior and inferior vena cava. Coronary arteries, cardiac veins and groove fat are painted
    // on the surface. Medical-illustration colours: red muscle and arteries, blue veins and pulmonary trunk.
    // Each 'heartbeat' event from heart-animation.js drives a real cycle: atria contract, then the ventricles,
    // then the arteries swell with the pulse. Falls back to the SVG heart without WebGL.
    const stage = document.querySelector('[data-heart="stage"]');
    const canvas = document.querySelector('[data-heart="heart3d"]');
    if (!stage || !canvas) return;
    const gl = canvas.getContext('webgl', { premultipliedAlpha: true, antialias: true, alpha: true });
    if (!gl) return; // the SVG heart stays visible

    const reducedMotion = matchMedia('(prefers-reduced-motion: reduce)');

    const vertexSource = `
        attribute vec2 a_pos;
        varying vec2 v_uv;
        void main() { v_uv = a_pos; gl_Position = vec4(a_pos, 0.0, 1.0); }`;

    const fragmentSource = `
        precision highp float;
        varying vec2 v_uv;
        uniform float u_time;
        uniform float u_vent;    // ventricular contraction 0..1
        uniform float u_atria;   // atrial contraction 0..1
        uniform float u_pulse;   // arterial swell 0..1
        uniform float u_live;    // 0 idle .. 1 live (eased)
        uniform float u_aspect;

        // ---------- distance primitives ----------
        float sdEllipsoid(vec3 p, vec3 r) {
            float k0 = length(p / r);
            float k1 = length(p / (r * r));
            return k0 * (k0 - 1.0) / k1;
        }
        // Capsule whose radius blends from ra (at a) to rb (at b).
        float sdVessel(vec3 p, vec3 a, vec3 b, float ra, float rb) {
            vec3 pa = p - a, ba = b - a;
            float h = clamp(dot(pa, ba) / dot(ba, ba), 0.0, 1.0);
            return length(pa - ba * h) - mix(ra, rb, h);
        }
        float smin(float a, float b, float k) {
            float h = clamp(0.5 + 0.5 * (b - a) / k, 0.0, 1.0);
            return mix(b, a, h) - k * h * (1.0 - h);
        }
        mat2 rot(float a) { float c = cos(a), s = sin(a); return mat2(c, -s, s, c); }

        // Ventricle space: long axis along y, apex down and towards the heart's left (viewer's right).
        vec3 ventricleSpace(vec3 p) {
            vec3 q = p - vec3(0.02, -0.12, 0.0);
            q.xy = rot(-0.48) * q.xy;
            return q;
        }

        // Material ids: 0 muscle, 1 artery (aorta), 2 vein/pulmonary (blue), 3 atrium muscle
        vec2 opU(vec2 a, vec2 b, float k) {
            float d = smin(a.x, b.x, k);
            return vec2(d, a.x < b.x ? a.y : b.y);
        }

        vec2 map(vec3 p) {
            float vs = 1.0 - 0.075 * u_vent;      // ventricles squeeze
            float atr = 1.0 - 0.10 * u_atria;      // atria squeeze
            float ps = 1.0 + 0.10 * u_pulse;      // arteries swell

            // Ventricles: tapered ellipsoid (narrows towards the apex) + right-ventricle bulge at the front.
            vec3 q = ventricleSpace(p);
            float taper = 0.62 + 0.38 * smoothstep(-0.95, 0.35, q.y);
            float lv = sdEllipsoid(q, vec3(0.60 * taper, 0.86, 0.52 * taper) * vs);
            float rv = sdEllipsoid(q - vec3(-0.22, 0.06, 0.20), vec3(0.50, 0.62, 0.40) * vs);
            vec2 res = vec2(smin(lv, rv, 0.16), 0.0);

            // Atria with their auricles (ear-like flaps).
            float ra = sdEllipsoid(p - vec3(-0.44, 0.52, 0.02), vec3(0.34, 0.30, 0.32) * atr);
            float la = sdEllipsoid(p - vec3(0.30, 0.50, -0.20), vec3(0.34, 0.26, 0.30) * atr);
            float raur = sdEllipsoid(p - vec3(-0.22, 0.62, 0.30), vec3(0.20, 0.10, 0.14) * atr);
            float laur = sdEllipsoid(p - vec3(0.50, 0.58, 0.16), vec3(0.18, 0.09, 0.13) * atr);
            float atria = smin(smin(ra, la, 0.12), smin(raur, laur, 0.06), 0.1);
            res = opU(res, vec2(atria, 3.0), 0.14);

            // Aorta: rises from the centre, arches back and to the left, then descends; three branches on top.
            float ar = 0.16 * ps;
            float aorta = sdVessel(p, vec3(0.02, 0.35, 0.10), vec3(0.06, 1.02, 0.04), ar, ar);
            aorta = smin(aorta, sdVessel(p, vec3(0.06, 1.02, 0.04), vec3(0.22, 1.26, -0.04), ar, ar * 0.96), 0.05);
            aorta = smin(aorta, sdVessel(p, vec3(0.22, 1.26, -0.04), vec3(0.46, 1.22, -0.16), ar * 0.96, ar * 0.9), 0.05);
            aorta = smin(aorta, sdVessel(p, vec3(0.46, 1.22, -0.16), vec3(0.56, 0.90, -0.28), ar * 0.9, ar * 0.85), 0.05);
            aorta = smin(aorta, sdVessel(p, vec3(0.56, 0.90, -0.28), vec3(0.56, 0.30, -0.36), ar * 0.85, ar * 0.8), 0.05);
            float br = 0.055 * ps;
            aorta = smin(aorta, sdVessel(p, vec3(0.14, 1.28, -0.02), vec3(0.08, 1.62, -0.02), br * 1.2, br), 0.04);
            aorta = smin(aorta, sdVessel(p, vec3(0.27, 1.34, -0.07), vec3(0.28, 1.66, -0.08), br, br * 0.9), 0.04);
            aorta = smin(aorta, sdVessel(p, vec3(0.40, 1.31, -0.12), vec3(0.50, 1.62, -0.14), br, br * 0.9), 0.04);
            res = opU(res, vec2(aorta, 1.0), 0.08);

            // Pulmonary trunk from the right ventricle, splitting left and right (blue: deoxygenated blood).
            float pr = 0.14 * ps;
            float pulm = sdVessel(p, vec3(0.10, 0.30, 0.30), vec3(0.26, 0.86, 0.22), pr, pr * 0.95);
            pulm = smin(pulm, sdVessel(p, vec3(0.26, 0.86, 0.22), vec3(0.72, 0.96, 0.02), pr * 0.7, pr * 0.55), 0.05);
            pulm = smin(pulm, sdVessel(p, vec3(0.26, 0.86, 0.22), vec3(-0.18, 0.94, -0.06), pr * 0.65, pr * 0.5), 0.05);
            // Superior and inferior vena cava into the right atrium.
            float svc = sdVessel(p, vec3(-0.48, 0.62, 0.0), vec3(-0.48, 1.34, -0.04), 0.12, 0.11);
            float ivc = sdVessel(p, vec3(-0.48, 0.36, -0.10), vec3(-0.52, -0.12, -0.24), 0.12, 0.11);
            float veins = min(svc, ivc);
            res = opU(res, vec2(min(pulm, veins), 2.0), 0.07);
            return res;
        }

        vec3 normalAt(vec3 p) {
            const vec2 k = vec2(1.0, -1.0);
            float e = 0.0015;
            return normalize(k.xyy * map(p + k.xyy * e).x + k.yyx * map(p + k.yyx * e).x +
                             k.yxy * map(p + k.yxy * e).x + k.xxx * map(p + k.xxx * e).x);
        }

        float ambientOcclusion(vec3 p, vec3 n) {
            float occ = 0.0, w = 1.0;
            for (int i = 1; i <= 4; i++) {
                float h = 0.04 * float(i);
                occ += (h - map(p + n * h).x) * w;
                w *= 0.7;
            }
            return clamp(1.0 - 3.0 * occ, 0.0, 1.0);
        }

        // Painted surface detail on the muscle: coronary arteries, cardiac veins, groove fat.
        vec3 muscleColour(vec3 p, vec3 base) {
            vec3 q = ventricleSpace(p);
            vec3 col = base;
            // Fine muscle grain.
            col *= 0.93 + 0.07 * sin(q.y * 38.0 + sin(q.x * 21.0) * 2.0) * sin(q.x * 17.0 + q.z * 13.0);
            // Atrioventricular groove: yellowish fat with the circumflex artery running in it.
            // The groove dips towards the front and wanders a little, so it reads as tissue, not a belt.
            float avDist = abs(p.y - 0.30 - 0.08 * p.x + 0.06 * p.z + 0.025 * sin(p.x * 7.0 + p.z * 5.0));
            float fat = smoothstep(0.07, 0.015, avDist) * (0.75 + 0.25 * sin(p.x * 23.0 + p.z * 17.0));
            col = mix(col, vec3(0.80, 0.60, 0.32), fat * 0.4);
            vec3 artery = vec3(0.86, 0.10, 0.12);
            vec3 vein = vec3(0.24, 0.24, 0.62);
            col = mix(col, artery, smoothstep(0.016, 0.007, avDist) * 0.8);
            // Anterior interventricular groove (front face): LAD artery with a vein beside it.
            float front = smoothstep(0.0, 0.2, q.z);
            float lad = abs(q.x - (-0.02 + 0.10 * q.y + 0.05 * sin(q.y * 6.0)));
            float ladMask = front * step(q.y, 0.42) * step(-0.82, q.y);
            col = mix(col, vec3(0.86, 0.66, 0.36), smoothstep(0.08, 0.02, lad) * ladMask * 0.35);
            col = mix(col, artery, smoothstep(0.022, 0.012, lad) * ladMask);
            col = mix(col, vein, smoothstep(0.016, 0.008, abs(lad - 0.045)) * ladMask * 0.9);
            // Diagonal branches off the LAD.
            for (int i = 0; i < 3; i++) {
                float y0 = 0.15 - 0.32 * float(i);
                float d = abs((q.y - y0) - 0.55 * (q.x - 0.02));
                float m = front * smoothstep(0.0, 0.05, q.x - 0.02) * smoothstep(0.42, 0.2, q.x);
                col = mix(col, artery, smoothstep(0.014, 0.006, d) * m * 0.85);
            }
            return col;
        }

        void main() {
            vec2 uv = v_uv * vec2(u_aspect, 1.0);
            // Slow sway around the vertical axis with a gentle tilt.
            float yaw = 0.85 * sin(u_time * 0.32);
            float pitch = 0.10 + 0.06 * sin(u_time * 0.5);
            vec3 target = vec3(0.04, 0.36, 0.0);
            vec3 ro = target + vec3(sin(yaw) * cos(pitch), sin(pitch), cos(yaw) * cos(pitch)) * 4.4;
            vec3 fw = normalize(target - ro);
            vec3 rt = normalize(cross(fw, vec3(0.0, 1.0, 0.0)));
            vec3 up = cross(rt, fw);
            vec3 rd = normalize(fw * 2.0 + (rt * uv.x + up * uv.y) * 0.66);

            float t = 2.4, closest = 10.0;
            vec2 h = vec2(1.0, 0.0);
            bool hit = false;
            for (int i = 0; i < 110; i++) {
                h = map(ro + rd * t);
                closest = min(closest, h.x);
                if (h.x < 0.0015 * t) { hit = true; break; }
                t += h.x * 0.9;
                if (t > 6.6) break;
            }

            vec3 glowCol = vec3(1.0, 0.12, 0.25);
            if (!hit) {
                float a = exp(-closest * 7.0) * (0.10 + 0.35 * u_live) * (0.6 + 0.6 * u_vent);
                a *= smoothstep(0.98, 0.5, length(v_uv));
                gl_FragColor = vec4(glowCol * a, a);
                return;
            }

            vec3 p = ro + rd * t;
            vec3 n = normalAt(p);
            vec3 v = -rd;
            float m = h.y;

            // Base colours per tissue; red in every state, brighter when live.
            float vivid = 0.75 + 0.25 * u_live;
            vec3 col;
            if (m < 0.5) col = muscleColour(p, vec3(0.62, 0.07, 0.10) * vivid);
            else if (m < 1.5) col = vec3(0.80, 0.12, 0.13) * vivid;          // aorta
            else if (m < 2.5) col = vec3(0.26, 0.30, 0.70);                    // pulmonary trunk, venae cavae
            else col = muscleColour(p, vec3(0.70, 0.12, 0.16) * vivid);       // atria (slightly lighter)

            vec3 keyDir = normalize(vec3(-0.5, 0.75, 0.6));
            vec3 fillDir = normalize(vec3(0.7, -0.1, 0.5));
            vec3 backDir = normalize(vec3(0.2, 0.3, -0.9));
            float ao = ambientOcclusion(p, n);
            float diff = max(dot(n, keyDir), 0.0);
            float wrap = max((dot(n, keyDir) + 0.5) / 1.5, 0.0);           // soft, fleshy falloff
            float fill = max(dot(n, fillDir), 0.0) * 0.3;
            float back = pow(max(dot(n, backDir), 0.0), 2.0) * 0.25;       // red rim from behind
            vec3 hv = normalize(keyDir + v);
            float spec = pow(max(dot(n, hv), 0.0), 70.0) * 0.75;           // wet highlight
            float fres = pow(1.0 - max(dot(n, v), 0.0), 3.0);

            vec3 lit = col * (0.22 + 0.62 * wrap + 0.30 * diff + fill) * ao;
            lit += col * vec3(1.0, 0.3, 0.3) * back;
            lit += vec3(1.0, 0.92, 0.92) * spec * ao;
            lit += vec3(1.0, 0.3, 0.38) * fres * (0.18 + 0.35 * u_live);
            lit = pow(lit, vec3(0.9));
            gl_FragColor = vec4(lit, 1.0);
        }`;

    function compile(type, source) {
        const shader = gl.createShader(type);
        gl.shaderSource(shader, source);
        gl.compileShader(shader);
        if (!gl.getShaderParameter(shader, gl.COMPILE_STATUS)) throw new Error(gl.getShaderInfoLog(shader) || 'shader error');
        return shader;
    }

    let program;
    try {
        program = gl.createProgram();
        gl.attachShader(program, compile(gl.VERTEX_SHADER, vertexSource));
        gl.attachShader(program, compile(gl.FRAGMENT_SHADER, fragmentSource));
        gl.linkProgram(program);
        if (!gl.getProgramParameter(program, gl.LINK_STATUS)) throw new Error(gl.getProgramInfoLog(program) || 'link error');
    } catch (error) {
        console.warn('3D heart unavailable, using the flat heart.', error);
        return; // keep the SVG heart
    }
    gl.useProgram(program);
    const buffer = gl.createBuffer();
    gl.bindBuffer(gl.ARRAY_BUFFER, buffer);
    gl.bufferData(gl.ARRAY_BUFFER, new Float32Array([-1, -1, 1, -1, -1, 1, -1, 1, 1, -1, 1, 1]), gl.STATIC_DRAW);
    const aPos = gl.getAttribLocation(program, 'a_pos');
    gl.enableVertexAttribArray(aPos);
    gl.vertexAttribPointer(aPos, 2, gl.FLOAT, false, 0, 0);
    const u = name => gl.getUniformLocation(program, name);
    const uTime = u('u_time'), uVent = u('u_vent'), uAtria = u('u_atria'), uPulse = u('u_pulse'), uLive = u('u_live'), uAspect = u('u_aspect');
    gl.clearColor(0, 0, 0, 0);

    stage.classList.add('has-heart-3d'); // CSS hides the SVG heart

    function resize() {
        const dpr = Math.min(2, window.devicePixelRatio || 1);
        const rect = canvas.getBoundingClientRect();
        canvas.width = Math.max(1, Math.round(rect.width * dpr));
        canvas.height = Math.max(1, Math.round(rect.height * dpr));
        gl.viewport(0, 0, canvas.width, canvas.height);
        gl.uniform1f(uAspect, canvas.width / canvas.height);
        if (reducedMotion.matches) draw(performance.now());
    }

    // One cardiac cycle per 'heartbeat' event, scaled to the beat duration:
    // atria contract first, then the ventricles, then the arteries swell with the ejected blood.
    let beatAt = -1e9, beatDuration = 0.6, live = 0;
    let frameId = 0, contextLost = false;
    stage.addEventListener('heartbeat', e => { beatAt = performance.now(); beatDuration = e.detail?.duration || 0.6; });

    function cycle(now) {
        const x = (now - beatAt) / 1000 / beatDuration;
        const g = (mu, s) => (x < -0.2 || x > 2) ? 0 : Math.exp(-(((x - mu) / s) ** 2));
        return { atria: g(0.06, 0.07), vent: g(0.26, 0.12), pulse: g(0.36, 0.12) };
    }

    function draw(now) {
        if (contextLost) return;
        const isLive = stage.dataset.state === 'live';
        live += ((isLive ? 1 : 0) - live) * 0.06;
        const c = isLive && !reducedMotion.matches ? cycle(now) : { atria: 0, vent: 0, pulse: 0 };
        gl.clear(gl.COLOR_BUFFER_BIT);
        gl.uniform1f(uTime, reducedMotion.matches ? 1.2 : now / 1000);
        gl.uniform1f(uVent, c.vent);
        gl.uniform1f(uAtria, c.atria);
        gl.uniform1f(uPulse, c.pulse);
        gl.uniform1f(uLive, reducedMotion.matches ? (isLive ? 1 : 0) : live);
        gl.drawArrays(gl.TRIANGLES, 0, 6);
    }

    let visible = true;
    new IntersectionObserver(entries => { visible = entries[0].isIntersecting; }).observe(canvas);
    function loop(now) {
        frameId = 0;
        if (contextLost || reducedMotion.matches) return;
        if (visible && !document.hidden) draw(now);
        frameId = requestAnimationFrame(loop);
    }

    new ResizeObserver(resize).observe(canvas);
    function updateMotion() {
        cancelAnimationFrame(frameId);
        frameId = 0;
        if (contextLost) return;
        resize();
        if (!reducedMotion.matches) frameId = requestAnimationFrame(loop);
    }

    reducedMotion.addEventListener('change', updateMotion);
    new MutationObserver(() => { if (reducedMotion.matches) draw(performance.now()); })
        .observe(stage, { attributes: true, attributeFilter: ['data-state'] });
    canvas.addEventListener('webglcontextlost', () => {
        contextLost = true;
        updateMotion();
        stage.classList.remove('has-heart-3d');
    });
    updateMotion();
})();
