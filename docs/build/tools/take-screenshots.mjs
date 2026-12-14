// Re-takes the screenshots used by src/14-Illustrated-Feature-Guide.md, from a running copy of the app.
//
// Usage (from docs/build/tools):
//   1. Start the app with the demo data:  dotnet run --project ../../../WebApplication1/WebApplication1
//   2. node take-screenshots.mjs [baseUrl] [outDir]
//      baseUrl defaults to http://localhost:5131, outDir to ../screenshots.
//   3. node make-docx.js 14   (rebuilds the Word version of the guide)
//
// Needs Node 18+ and Google Chrome (or set CHROME to the browser's path). The demo password is read from
// WebApplication1/appsettings.Development.json (Seed:DemoPassword), or from the ANDTR_DEMO_PASSWORD variable.
// The tour only reads: it opens forms and confirmation pages but never submits them, so the database is unchanged.
// It expects the seeded demo data; the IDs below (review 1012, project 1010, HeartSense 1046, notice 383) are
// the ones from that data. Change them in TOUR if your database differs.
import { spawn } from 'node:child_process';
import { writeFileSync, mkdirSync, readFileSync, existsSync, mkdtempSync, rmSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { join, resolve, dirname } from 'node:path';
import { fileURLToPath, pathToFileURL } from 'node:url';

const here = dirname(fileURLToPath(import.meta.url));
const base = (process.argv[2] || 'http://localhost:5131').replace(/\/$/, '');
const out = resolve(process.argv[3] || join(here, '..', 'screenshots'));
mkdirSync(out, { recursive: true });

const TOUR = { project: 1010, review: 1012, notice: 383, heartProject: 1046, employee: 'employee1@andtr.test', customer: 'alice@acme.test' };

function demoPassword() {
  if (process.env.ANDTR_DEMO_PASSWORD) return process.env.ANDTR_DEMO_PASSWORD;
  const settings = join(here, '..', '..', '..', 'WebApplication1', 'WebApplication1', 'appsettings.Development.json');
  const password = JSON.parse(readFileSync(settings, 'utf8')).Seed?.DemoPassword;
  if (!password) throw new Error('Set ANDTR_DEMO_PASSWORD or Seed:DemoPassword in appsettings.Development.json');
  return password;
}
const password = demoPassword();

const chromePath = process.env.CHROME || [
  'C:/Program Files/Google/Chrome/Application/chrome.exe',
  'C:/Program Files (x86)/Google/Chrome/Application/chrome.exe',
  '/Applications/Google Chrome.app/Contents/MacOS/Google Chrome',
  '/usr/bin/google-chrome',
].find(existsSync);
if (!chromePath) throw new Error('Chrome not found: set CHROME to its path');

const work = mkdtempSync(join(tmpdir(), 'andtr-shots-'));
const port = 9700 + Math.floor(Math.random() * 200);
// SwiftShader gives WebGL (the 3D login scene and heart) without a GPU.
const chrome = spawn(chromePath, ['--headless=new', `--remote-debugging-port=${port}`, '--use-angle=swiftshader',
  '--enable-unsafe-swiftshader', '--no-first-run', `--user-data-dir=${join(work, 'profile')}`, '--window-size=1440,1000',
  'about:blank'], { stdio: 'ignore' });

const sleep = ms => new Promise(r => setTimeout(r, ms));
let ws;
for (let i = 0; i < 60 && !ws; i++) {
  try {
    const page = (await (await fetch(`http://127.0.0.1:${port}/json`)).json()).find(t => t.type === 'page');
    if (page) ws = new WebSocket(page.webSocketDebuggerUrl);
  } catch { }
  if (!ws) await sleep(250);
}
if (!ws) throw new Error('Could not connect to Chrome');
await new Promise(r => ws.addEventListener('open', r));

let id = 0;
const pending = new Map(), waiters = [], consoleErrors = [];
ws.addEventListener('message', e => {
  const m = JSON.parse(e.data);
  if (m.id && pending.has(m.id)) { pending.get(m.id)(m); pending.delete(m.id); }
  if (m.method) waiters.filter(w => w.method === m.method).forEach(w => { w.resolve(m); waiters.splice(waiters.indexOf(w), 1); });
  if (m.method === 'Runtime.exceptionThrown') consoleErrors.push(m.params.exceptionDetails.text);
  if (m.method === 'Log.entryAdded' && m.params.entry.level === 'error') consoleErrors.push(`${m.params.entry.text} @ ${m.params.entry.url ?? ''}`);
});
const send = (method, params = {}) => new Promise(r => { const i = ++id; pending.set(i, r); ws.send(JSON.stringify({ id: i, method, params })); });
const once = method => new Promise(resolve => waiters.push({ method, resolve }));
await send('Page.enable'); await send('Runtime.enable'); await send('Log.enable'); await send('Network.enable');

const evalJs = async expr => (await send('Runtime.evaluate', { expression: expr, awaitPromise: true, returnByValue: true })).result?.result?.value;
async function navigate(url, settle = 1400) { const loaded = once('Page.loadEventFired'); await send('Page.navigate', { url }); await loaded; await sleep(settle); }
const go = (path, settle) => navigate(base + path, settle);
const desktop = { width: 1440, height: 1000, full: false };
const phone = { width: 390, height: 844, full: false };
async function viewport({ width, height }) { await send('Emulation.setDeviceMetricsOverride', { width, height, deviceScaleFactor: 1, mobile: width < 700 }); }
async function shot(name, { width = 1440, height = 1000, full = false } = desktop) {
  await viewport({ width, height });
  await sleep(400);
  const r = await send('Page.captureScreenshot', { format: 'png', captureBeyondViewport: full });
  writeFileSync(join(out, `${name}.png`), Buffer.from(r.result.data, 'base64'));
  console.log('shot', name);
}
const fullPage = { full: true };
// Captures one element (with a small margin), for close-ups such as the comment thread.
async function shotOf(name, selector, margin = 16) {
  await viewport(desktop);
  await evalJs(`document.querySelector('${selector}').scrollIntoView({ block: 'start' })`); await sleep(400);
  const r = await evalJs(`(() => { const b = document.querySelector('${selector}').getBoundingClientRect(); return { x: b.left + scrollX, y: b.top + scrollY, w: b.width, h: b.height }; })()`);
  const clip = { x: Math.max(0, r.x - margin), y: Math.max(0, r.y - margin), width: r.w + 2 * margin, height: r.h + 2 * margin, scale: 1 };
  const res = await send('Page.captureScreenshot', { format: 'png', clip, captureBeyondViewport: true });
  writeFileSync(join(out, `${name}.png`), Buffer.from(res.result.data, 'base64'));
  console.log('shot', name);
}
async function theme(t) { await evalJs(`localStorage.setItem('andtr-theme','${t}');document.documentElement.setAttribute('data-bs-theme','${t}')`); await sleep(300); }
async function login(email) {
  await go('/Account/Login');
  await evalJs(`(() => { document.querySelector('#Email').value = ${JSON.stringify(email)}; document.querySelector('#Password').value = ${JSON.stringify(password)}; document.querySelector('form[action*=Login]').submit(); })()`);
  await once('Page.loadEventFired'); await sleep(800);
  if (await evalJs(`location.pathname.startsWith('/Account/Login')`)) throw new Error(`Login failed for ${email}`);
}
async function logout() { await evalJs(`document.querySelector('form[action*=Logout]')?.submit()`); await sleep(1200); await evalJs('localStorage.clear()'); }
// Downloads a PDF with the browser's session cookie, to show it in Chrome's PDF viewer afterwards.
async function pdf(path, name) {
  const cookies = (await send('Network.getAllCookies')).result.cookies.map(c => `${c.name}=${c.value}`).join('; ');
  const res = await fetch(base + path, { headers: { Cookie: cookies } });
  if (!res.ok) throw new Error(`${path} returned ${res.status}`);
  const file = join(work, `${name}.pdf`);
  writeFileSync(file, Buffer.from(await res.arrayBuffer()));
  return file;
}
const center = sel => evalJs(`document.querySelector('${sel}')?.scrollIntoView({ block: 'center' })`);

try {
  // Public pages
  await go('/Account/Login', 2500); await shot('01-login');
  await theme('light'); await sleep(800); await shot('02-login-light'); await theme('dark');
  await go('/Account/Register'); await shot('03-register');
  await go('/Home/Privacy'); await shot('04-privacy');

  // Employee
  await login(TOUR.employee);
  await go('/Projects'); await shot('10-projects-dashboard');
  await go('/Projects?status=done'); await shot('12-projects-filter-done');
  await go('/Projects');
  await evalJs(`[...document.querySelectorAll('[data-project-overview]')].find(a => a.getAttribute('data-project-overview').endsWith('/${TOUR.project}'))?.click()`);
  await sleep(3000); await shot('13-project-live-overview');
  await evalJs(`document.querySelector('dialog[open] button')?.click()`); await sleep(400);
  await evalJs(`document.dispatchEvent(new KeyboardEvent('keydown', { key: 'k', ctrlKey: true, bubbles: true }))`); await sleep(300);
  await evalJs(`(() => { const i = document.querySelector('dialog[open] input'); i.value = 'pump'; i.dispatchEvent(new Event('input', { bubbles: true })); })()`);
  await sleep(1500); await shot('14-command-palette');
  await evalJs(`document.querySelector('dialog[open]')?.close()`);
  await go(`/Projects/Details/${TOUR.project}`); await shot('16-project-details-full', fullPage);
  await go('/Notices'); await shot('20-notice-search');
  await go('/Notices?Q=pump&RecallClass=2&From=2012-01-01&To=2020-12-31&Sort=class_asc'); await shot('21-notice-search-filtered');
  await go(`/Notices/Details/${TOUR.notice}`); await shot('23-notice-details-full', fullPage);
  await go(`/Notices?reviewId=${TOUR.review}`); await shot('24-notice-search-add-to-review');
  await go(`/Reviews/Details/${TOUR.review}`); await shot('30-review-editor');
  await shot('31-review-editor-full', fullPage);
  await shotOf('35-review-comments', '#comments');
  await go(`/Reviews/ConfirmRemove?reviewId=${TOUR.review}&noticeId=${TOUR.notice}`); await shot('32-review-confirm-remove');
  await go(`/Reviews/Share/${TOUR.review}`); await shot('33-review-share');
  const employeePdf = await pdf(`/Reviews/Pdf/${TOUR.review}`, 'review');
  await go('/Staff/Approvals'); await shot('40-approvals');
  await go('/Staff/CreateCustomer'); await shot('41-create-customer');

  // HeartSense live heart monitor (the WebGL shader needs a few seconds to compile in software)
  await go(`/Projects/Details/${TOUR.heartProject}`, 5000); await center('.heart-live'); await sleep(800);
  await shot('50-heart-monitor-idle');
  await evalJs(`document.querySelector('[data-heart=simulate]').click()`); await sleep(5000); await shot('51-heart-monitor-live');
  await theme('light'); await sleep(1500); await shot('52-heart-monitor-light'); await theme('dark');
  await viewport(phone);
  await go(`/Projects/Details/${TOUR.heartProject}`, 5000); await center('.heart-live');
  await evalJs(`document.querySelector('[data-heart=simulate]').click()`); await sleep(6000); await shot('53-heart-monitor-mobile', phone);
  await go('/Projects'); await shot('54-projects-mobile', phone);
  await viewport(desktop);
  await theme('light'); await go('/Projects'); await shot('55-projects-light'); await theme('dark');
  await go('/Home/Status?code=404'); await shot('60-not-found');
  await logout();

  // Customer
  await login(TOUR.customer);
  await go('/Customer'); await shot('70-customer-projects');
  await go(`/Customer/Project/${TOUR.project}`); await shot('71-customer-project');
  await go(`/Customer/Review/${TOUR.review}`); await shot('72-customer-review');
  const customerPdf = await pdf(`/Customer/Pdf/${TOUR.review}`, 'customer-review');
  await go('/Projects'); await shot('74-customer-access-denied');
  await logout();

  // PDFs in Chrome's viewer
  await navigate(pathToFileURL(employeePdf).href, 3500); await shot('34-review-pdf', { width: 1100, height: 1400 });
  await navigate(pathToFileURL(customerPdf).href, 3500); await shot('75-customer-review-pdf', { width: 1100, height: 1400 });

  // The 404 page is expected to log its own status code; anything else is worth a look.
  const unexpected = consoleErrors.filter(e => !e.includes('/Home/Status?code=404'));
  console.log(unexpected.length ? `Console errors:\n${unexpected.join('\n')}` : 'No unexpected console errors.');
} finally {
  ws.close();
  chrome.kill();
  await sleep(500);
  try { rmSync(work, { recursive: true, force: true }); } catch { }
}
