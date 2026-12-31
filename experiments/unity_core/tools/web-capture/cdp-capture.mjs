// Usage: node cdp-capture.mjs <url> <outDir> [width height dpr mobile(1)]  (CHROME env = chrome path, CPU env = slow-down, e.g. 4)
// Drives a Unity WebGL page that uses GameFoundation.Unity.CaptureProbe: screenshots on "[<Tag>Capture] shot <name>",
// real touch/mouse drag on "[<Tag>Capture] drag back|front", stops on "[<Tag>Capture] finished".
import { spawn } from 'node:child_process';
import fs from 'node:fs';
import path from 'node:path';
const [url, out, w = '1280', h = '720', dpr = '1', mobile = '0'] = process.argv.slice(2);
fs.mkdirSync(out, { recursive: true });
const port = 9333 + Math.floor(Math.random() * 500);
const profile = fs.mkdtempSync(path.join(out, 'profile-'));
const chromePath = process.env.CHROME || 'C:/Program Files/Google/Chrome/Application/chrome.exe';
const chrome = spawn(
  chromePath,
  [
    '--headless=new',
    `--remote-debugging-port=${port}`,
    `--user-data-dir=${profile}`,
    `--window-size=${w},${h}`,
    '--enable-gpu',
    '--ignore-gpu-blocklist',
    '--use-angle=d3d11',
    '--autoplay-policy=no-user-gesture-required',
    'about:blank',
  ],
  { stdio: 'ignore' },
);
const sleep = ms => new Promise(r => setTimeout(r, ms));
let list;
for (let i = 0; i < 50; i++) {
  try {
    list = await (await fetch(`http://127.0.0.1:${port}/json/list`)).json();
    if (list.length) break;
  } catch {}
  await sleep(200);
}
const page = list.find(t => t.type === 'page');
const ws = new WebSocket(page.webSocketDebuggerUrl);
await new Promise(r => (ws.onopen = r));
let id = 0;
const pending = new Map();
const send = (method, params = {}) =>
  new Promise(res => {
    const i = ++id;
    pending.set(i, res);
    ws.send(JSON.stringify({ id: i, method, params }));
  });
const log = fs.createWriteStream(path.join(out, 'console.log'));
let done = false,
  shots = 0,
  queue = Promise.resolve();
ws.onmessage = ev => {
  const m = JSON.parse(ev.data);
  if (m.id && pending.has(m.id)) {
    pending.get(m.id)(m.result || m);
    pending.delete(m.id);
    return;
  }
  if (m.method === 'Runtime.consoleAPICalled') {
    const text = m.params.args.map(a => a.value ?? a.description ?? '').join(' ');
    log.write(`[${m.params.type}] ${text}\n`);
    const s = /\[\w*Capture\] shot (\S+)/.exec(text);
    if (s)
      queue = queue.then(async () => {
        const r = await send('Page.captureScreenshot', { format: 'png' });
        fs.writeFileSync(path.join(out, `${s[1]}-${w}x${h}.png`), Buffer.from(r.data, 'base64'));
        shots++;
      });
    if (/\[\w*Capture\] finished/.test(text)) done = true;
    // Real drag on the canvas: touch on a phone emulation, mouse otherwise. "back" drags left, "front" drags right.
    const d = /\[\w*Capture\] drag (back|front)/.exec(text);
    if (d)
      queue = queue.then(async () => {
        const W = +w,
          H = +h,
          y = H * 0.45,
          x0 = W * 0.5,
          x1 = d[1] === 'back' ? W * 0.05 : W * 0.95;
        const pause = ms => new Promise(r => setTimeout(r, ms));
        if (mobile === '1') {
          await send('Input.dispatchTouchEvent', { type: 'touchStart', touchPoints: [{ x: x0, y }] });
          for (let i = 1; i <= 10; i++) {
            await send('Input.dispatchTouchEvent', { type: 'touchMove', touchPoints: [{ x: x0 + ((x1 - x0) * i) / 10, y }] });
            await pause(30);
          }
          await send('Input.dispatchTouchEvent', { type: 'touchEnd', touchPoints: [] });
        } else {
          await send('Input.dispatchMouseEvent', { type: 'mousePressed', x: x0, y, button: 'left', clickCount: 1 });
          for (let i = 1; i <= 10; i++) {
            await send('Input.dispatchMouseEvent', {
              type: 'mouseMoved',
              x: x0 + ((x1 - x0) * i) / 10,
              y,
              button: 'left',
              buttons: 1,
            });
            await pause(30);
          }
          await send('Input.dispatchMouseEvent', { type: 'mouseReleased', x: x1, y, button: 'left', clickCount: 1 });
        }
        log.write(`[drag] ${d[1]} done\n`);
      });
  }
  if (m.method === 'Runtime.exceptionThrown')
    log.write(`[exception] ${JSON.stringify(m.params.exceptionDetails).slice(0, 800)}\n`);
};
await send('Runtime.enable');
await send('Page.enable');
await send('Emulation.setDeviceMetricsOverride', { width: +w, height: +h, deviceScaleFactor: +dpr, mobile: mobile === '1' });
if (mobile === '1') {
  await send('Emulation.setTouchEmulationEnabled', { enabled: true, maxTouchPoints: 5 });
  await send('Emulation.setUserAgentOverride', {
    userAgent:
      'Mozilla/5.0 (Linux; Android 14; Pixel 8) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/131.0 Mobile Safari/537.36',
  });
}
if (+process.env.CPU > 1) await send('Emulation.setCPUThrottlingRate', { rate: +process.env.CPU });
await send('Page.navigate', { url });
const t0 = Date.now();
while (!done && Date.now() - t0 < 300000) await sleep(500);
await queue;
await sleep(500);
console.log(`done=${done} shots=${shots} seconds=${((Date.now() - t0) / 1000).toFixed(0)}`);
ws.close();
chrome.kill();
setTimeout(() => {
  try {
    fs.rmSync(profile, { recursive: true, force: true });
  } catch {}
  process.exit(0);
}, 1500);
