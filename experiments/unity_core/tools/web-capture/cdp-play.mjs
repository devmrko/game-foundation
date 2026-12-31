// Usage: node cdp-play.mjs <url> <outDir> <steps.json> [width height]  (CHROME env = chrome path)
// Plays a WebGL page in headless Chrome with real mouse and key events; the game needs no capture code.
// steps: [["wait",ms],["shot","name"],["click",x,y],["down","ArrowUp"],["up","ArrowUp"],["tap","KeyZ"],["film","name",count,everyMs],["perf","name",ms]]
// Touch: TOUCH=1, then ["touch",x,y,holdMs] and ["swipe",x1,y1,x2,y2,ms], ["chord",x,y,dx,x2,y2] (hold a stick, tap a button with a second finger); ["wheel",x,y,deltaY].
// Phone-like runs: DPR=2.625 CPU=4 (CPU slowdown). "perf" writes frame times and how often the game camera really moved.
import { spawn } from 'node:child_process';
import fs from 'node:fs';
import path from 'node:path';
const [url, out, stepsFile, w = '540', h = '900'] = process.argv.slice(2);
const steps = JSON.parse(fs.readFileSync(stepsFile, 'utf8'));
fs.mkdirSync(out, { recursive: true });
const dpr = Number(process.env.DPR || 1),
  cpu = Number(process.env.CPU || 1);
// Reads the camera height from the view-projection uniform of an orthographic Unity camera; the UI camera is skipped by its scale.
const probe = `(() => {
  const P = window.__perf = { on: false, frames: [], cam: null, draws: 0 };
  for (const C of [window.WebGL2RenderingContext, window.WebGLRenderingContext]) { if (!C) continue; const p = C.prototype;
    const u = p.uniform4fv; p.uniform4fv = function (l, d, o, n) { if (P.on) { o = o || 0; n = n || d.length - o; const s = Math.abs(d[o + 5]); const c = this.canvas; if (n >= 16 && s > 0.08 && s < 0.3 && d[o + 15] === 1 && Math.abs(Math.abs(d[o]) * c.width / (s * c.height) - 1) < 0.01) P.cam = [d[o + 12] / d[o], -d[o + 13] / d[o + 5]]; } return u.apply(this, arguments); };
    for (const k of ['drawElements', 'drawArrays', 'drawElementsInstanced']) { const f = p[k]; if (f) p[k] = function () { P.draws++; return f.apply(this, arguments); }; } }
  const tick = t => { if (P.on) { P.frames.push([t, P.cam, P.draws]); P.draws = 0; } requestAnimationFrame(tick); }; requestAnimationFrame(tick);
})()`;
const summary = frames => {
  const gaps = frames
      .slice(1)
      .map((f, i) => f[0] - frames[i][0])
      .sort((a, b) => a - b),
    at = q => +gaps[Math.min(gaps.length - 1, Math.floor(gaps.length * q))].toFixed(1);
  const ys = frames.filter(f => f[1]).map(f => f[1][1]),
    steps = ys.slice(1).map((y, i) => Math.abs(y - ys[i])),
    mean = steps.reduce((a, b) => a + b, 0) / (steps.length || 1);
  return {
    frames: frames.length,
    fps: +((1000 * gaps.length) / gaps.reduce((a, b) => a + b, 0)).toFixed(1),
    p50: at(0.5),
    p95: at(0.95),
    p99: at(0.99),
    max: at(1),
    over34ms: gaps.filter(g => g > 34).length,
    drawCalls: Math.round(frames.reduce((a, f) => a + f[2], 0) / frames.length),
    cameraStillPercent: Math.round((100 * steps.filter(s => s < mean * 0.1).length) / (steps.length || 1)),
    biggestStepVsMean: +(Math.max(0, ...steps) / (mean || 1)).toFixed(1),
  };
};
const port = 9900 + Math.floor(Math.random() * 500);
const profile = fs.mkdtempSync(path.resolve(out, 'profile-'));
const chrome = spawn(
  process.env.CHROME || 'C:/Program Files/Google/Chrome/Application/chrome.exe',
  [
    '--headless=new',
    `--remote-debugging-port=${port}`,
    `--user-data-dir=${profile}`,
    '--enable-gpu',
    '--ignore-gpu-blocklist',
    '--use-angle=d3d11',
    '--mute-audio',
    'about:blank',
  ],
  { stdio: 'ignore' },
);
const sleep = ms => new Promise(r => setTimeout(r, ms));
let page;
for (let i = 0; i < 50 && !page; i++) {
  try {
    page = (await (await fetch(`http://127.0.0.1:${port}/json/list`)).json()).find(t => t.type === 'page');
  } catch {}
  if (!page) await sleep(200);
}
if (!page) {
  chrome.kill();
  throw new Error('Chrome did not open a page; check the CHROME path');
}
const ws = new WebSocket(page.webSocketDebuggerUrl);
await new Promise(r => (ws.onopen = r));
let id = 0;
const pending = new Map();
const log = [];
const send = (method, params = {}) =>
  new Promise(res => {
    const i = ++id;
    pending.set(i, res);
    ws.send(JSON.stringify({ id: i, method, params }));
  });
ws.onmessage = ev => {
  const m = JSON.parse(ev.data);
  if (m.id && pending.has(m.id)) {
    pending.get(m.id)(m.result || m);
    pending.delete(m.id);
  }
  if (m.method === 'Runtime.consoleAPICalled')
    log.push(`[${m.params.type}] ${m.params.args.map(a => a.value ?? a.description ?? '').join(' ')}`);
  if (m.method === 'Runtime.exceptionThrown') log.push(`[exception] ${JSON.stringify(m.params.exceptionDetails).slice(0, 800)}`);
};
const key = (type, code) => {
  const name = code.startsWith('Key') ? code.slice(3).toLowerCase() : code;
  const vk = code.startsWith('Key')
    ? code.charCodeAt(3)
    : { ArrowLeft: 37, ArrowUp: 38, ArrowRight: 39, ArrowDown: 40, Enter: 13, Escape: 27 }[code];
  return send('Input.dispatchKeyEvent', { type, code, key: name, windowsVirtualKeyCode: vk, nativeVirtualKeyCode: vk });
};
const shot = async (name, jpeg) => {
  const r = await send('Page.captureScreenshot', jpeg ? { format: 'jpeg', quality: 88 } : { format: 'png' });
  fs.writeFileSync(path.join(out, name + (jpeg ? '.jpg' : '.png')), Buffer.from(r.data, 'base64'));
};
await send('Runtime.enable');
await send('Page.enable');
await send('Emulation.setDeviceMetricsOverride', { width: +w, height: +h, deviceScaleFactor: dpr, mobile: false });
const touch = (type, x, y) => send('Input.dispatchTouchEvent', { type, touchPoints: type === 'touchEnd' ? [] : [{ x, y }] });
if (process.env.TOUCH) await send('Emulation.setTouchEmulationEnabled', { enabled: true, maxTouchPoints: 5 });
if (cpu > 1) await send('Emulation.setCPUThrottlingRate', { rate: cpu });
if (steps.some(s => s[0] === 'perf')) await send('Page.addScriptToEvaluateOnNewDocument', { source: probe });
await send('Page.navigate', { url });
for (const [act, a, b, c, d, ms] of steps) {
  if (act === 'wait') await sleep(a);
  else if (act === 'shot') await shot(a);
  else if (act === 'click') {
    await send('Input.dispatchMouseEvent', { type: 'mouseMoved', x: a, y: b });
    await sleep(120);
    for (const type of ['mousePressed', 'mouseReleased']) {
      await send('Input.dispatchMouseEvent', {
        type,
        x: a,
        y: b,
        button: 'left',
        buttons: type === 'mousePressed' ? 1 : 0,
        clickCount: 1,
      });
      await sleep(90);
    }
  } else if (act === 'touch') {
    await touch('touchStart', a, b);
    await sleep(c || 90);
    await touch('touchEnd');
  } else if (act === 'swipe') {
    await touch('touchStart', a, b);
    for (let i = 1; i <= 12; i++) {
      await sleep((ms || 240) / 12);
      await touch('touchMove', a + ((c - a) * i) / 12, b + ((d - b) * i) / 12);
    }
    await touch('touchEnd');
  } else if (act === 'chord') {
    const fingers = (type, pts) => send('Input.dispatchTouchEvent', { type, touchPoints: pts }),
      moved = { x: a + c, y: b, id: 1 };
    await fingers('touchStart', [{ x: a, y: b, id: 1 }]);
    await sleep(60);
    await fingers('touchMove', [moved]);
    await sleep(120);
    await fingers('touchStart', [moved, { x: d, y: ms, id: 2 }]);
    await sleep(90);
    await fingers('touchEnd', [moved]);
    await sleep(200);
    await fingers('touchEnd', []);
  } else if (act === 'wheel') await send('Input.dispatchMouseEvent', { type: 'mouseWheel', x: a, y: b, deltaX: 0, deltaY: c });
  else if (act === 'down') await key('keyDown', a);
  else if (act === 'up') await key('keyUp', a);
  else if (act === 'tap') {
    await key('keyDown', a);
    await sleep(90);
    await key('keyUp', a);
  } else if (act === 'perf') {
    await send('Runtime.evaluate', { expression: '__perf.frames=[];__perf.cam=null;__perf.draws=0;__perf.on=true' });
    await sleep(b);
    const r = await send('Runtime.evaluate', {
      expression:
        '__perf.on=false;var c=document.querySelector("canvas");JSON.stringify({canvas:[c.width,c.height],heapMB:Math.round((performance.memory||{}).usedJSHeapSize/1048576),frames:__perf.frames})',
      returnByValue: true,
    });
    const got = JSON.parse(r.result.value);
    fs.writeFileSync(path.join(out, a + '.perf.json'), JSON.stringify(got));
    console.log(a, JSON.stringify({ canvas: got.canvas, ...summary(got.frames) }));
  } else if (act === 'film') {
    const t0 = Date.now();
    for (let i = 0; i < b; i++) {
      await shot(`${a}-${String(i).padStart(3, '0')}`, true);
      await sleep(Math.max(0, t0 + (i + 1) * c - Date.now()));
    }
  }
}
fs.writeFileSync(path.join(out, 'console.log'), log.join('\n'));
console.log(`done, console lines ${log.length}, errors ${log.filter(l => /error|exception/i.test(l)).length}`);
ws.close();
chrome.kill();
setTimeout(() => {
  try {
    fs.rmSync(profile, { recursive: true, force: true });
  } catch {}
  process.exit(0);
}, 1500);
