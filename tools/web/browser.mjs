// A headless Chrome that stays open between commands, so a game can be played a few taps at a time while looking at the pictures.
//   node browser.mjs open <port>
//   node browser.mjs <port> <width>x<height>[:phone] <step> ...
//   node browser.mjs <port> close
// Steps: go:<address>  wait:<ms>  size:<w>x<h>  click:<x>,<y>  drag:<x>,<y>,<x>,<y>  type:<text>  key:<Enter|Escape|KeyA|...>
//        until:<expression>   waits up to 20 s for it to be true     eval:<expression>   prints its value     shot:<file.png>
// "phone" sends touches instead of the mouse and doubles the pixels. The last line counts console errors and failed downloads;
// LOG=1 prints the whole console of this run. CHROME is the path of the browser. For a fixed list of steps use cdp-play.mjs.
import { spawn } from 'node:child_process';
import fs from 'node:fs';
import os from 'node:os';
import path from 'node:path';

const args = process.argv.slice(2),
  sleep = ms => new Promise(r => setTimeout(r, ms));
const port = +(args[0] === 'open' ? args[1] : args[0]);
if (!port || args.length < 2) {
  console.error('usage: node browser.mjs open <port> | <port> <w>x<h>[:phone] <step>... | <port> close');
  process.exit(1);
}
const profile = path.join(os.tmpdir(), `gf-browser-${port}`);
const page = async tries => {
  for (let i = 0; i < tries; i++) {
    try {
      const p = (await (await fetch(`http://127.0.0.1:${port}/json/list`)).json()).find(t => t.type === 'page');
      if (p) return p;
    } catch {}
    await sleep(200);
  }
  console.error(`no browser on port ${port}`);
  process.exit(1);
};
if (args[0] === 'open') {
  if (
    await fetch(`http://127.0.0.1:${port}/json/version`).then(
      () => true,
      () => false,
    )
  ) {
    console.error(`port ${port} is in use`);
    process.exit(1);
  }
  const chrome =
    process.env.CHROME ||
    {
      win32: 'C:/Program Files/Google/Chrome/Application/chrome.exe',
      darwin: '/Applications/Google Chrome.app/Contents/MacOS/Google Chrome',
    }[process.platform] ||
    'google-chrome';
  const graphics = process.platform === 'win32' ? ['--use-angle=d3d11'] : [];
  const child = spawn(
    chrome,
    [
      '--headless=new',
      `--remote-debugging-port=${port}`,
      `--user-data-dir=${profile}`,
      '--enable-gpu',
      '--ignore-gpu-blocklist',
      ...graphics,
      '--mute-audio',
      '--no-first-run',
      'about:blank',
    ],
    { stdio: 'ignore', detached: true },
  );
  child.on('error', e => {
    console.error(`${e.message}; set CHROME`);
    process.exit(1);
  });
  child.unref();
  await page(60);
  console.log(`open on ${port}`);
  process.exit(0);
}
const ws = new WebSocket((await page(10)).webSocketDebuggerUrl);
await new Promise(r => (ws.onopen = r));
let id = 0,
  failed = 0;
const waiting = new Map(),
  asked = new Map(),
  log = [];
ws.onmessage = e => {
  const m = JSON.parse(e.data),
    p = m.params;
  if (m.id) {
    waiting.get(m.id)?.(m.result ?? m.error);
    waiting.delete(m.id);
  } else if (m.method === 'Runtime.consoleAPICalled')
    log.push(`${p.type} ${p.args.map(a => a.value ?? a.description).join(' ')}`);
  else if (m.method === 'Runtime.exceptionThrown')
    log.push(`exception ${p.exceptionDetails.exception?.description ?? p.exceptionDetails.text}`);
  else if (m.method === 'Network.responseReceived' && p.response.status >= 400)
    log.push(`http ${p.response.status} ${p.response.url}`);
  else if (m.method === 'Network.requestWillBeSent') asked.set(p.requestId, p.request.url);
  else if (m.method === 'Network.loadingFailed' && !p.canceled) log.push(`failed ${p.errorText} ${asked.get(p.requestId) ?? ''}`);
};
const send = (method, params = {}) =>
  new Promise(r => {
    waiting.set(++id, r);
    ws.send(JSON.stringify({ id, method, params }));
  });
if (args[1] === 'close') {
  send('Browser.close');
  await sleep(1500);
  fs.rmSync(profile, { recursive: true, force: true, maxRetries: 10, retryDelay: 300 });
  console.log('closed');
  process.exit(0);
}
const phone = args[1].endsWith(':phone');
const resize = text => {
  const [width, height] = text.split(':')[0].split('x').map(Number);
  return send('Emulation.setDeviceMetricsOverride', { width, height, deviceScaleFactor: phone ? 2 : 1, mobile: phone });
};
const evaluate = async expression => {
  const r = await send('Runtime.evaluate', { expression, returnByValue: true, awaitPromise: true });
  if (r.exceptionDetails) {
    failed++;
    return `ERROR ${r.exceptionDetails.exception?.description ?? r.exceptionDetails.text}`;
  }
  return r.result?.value;
};
const point = (kind, x, y) =>
  phone
    ? send('Input.dispatchTouchEvent', {
        type: { down: 'touchStart', move: 'touchMove', up: 'touchEnd' }[kind],
        touchPoints: kind === 'up' ? [] : [{ x, y }],
      })
    : send('Input.dispatchMouseEvent', {
        type: { down: 'mousePressed', move: 'mouseMoved', up: 'mouseReleased' }[kind],
        x,
        y,
        button: 'left',
        buttons: kind === 'up' ? 0 : 1,
        clickCount: 1,
      });
const DO = {
  go: v => send('Page.navigate', { url: v }),
  wait: v => sleep(+v),
  size: resize,
  async click(v) {
    const [x, y] = v.split(',').map(Number);
    if (!phone) await send('Input.dispatchMouseEvent', { type: 'mouseMoved', x, y });
    await point('down', x, y);
    await sleep(60);
    await point('up', x, y);
    await sleep(350);
  },
  async drag(v) {
    const [x, y, X, Y] = v.split(',').map(Number);
    await point('down', x, y);
    for (let i = 1; i <= 12; i++) {
      await point('move', x + ((X - x) * i) / 12, y + ((Y - y) * i) / 12);
      await sleep(20);
    }
    await point('up', X, Y);
    await sleep(400);
  },
  type: v => send('Input.insertText', { text: v }),
  async key(v) {
    const code = v,
      key = v.startsWith('Key') ? v.slice(3).toLowerCase() : v,
      windowsVirtualKeyCode = v.startsWith('Key')
        ? v.charCodeAt(3)
        : { Enter: 13, Escape: 27, Space: 32, ArrowLeft: 37, ArrowUp: 38, ArrowRight: 39, ArrowDown: 40 }[v];
    for (const type of ['keyDown', 'keyUp']) {
      await send('Input.dispatchKeyEvent', { type, code, key: v === 'Space' ? ' ' : key, windowsVirtualKeyCode });
      await sleep(40);
    }
  },
  async until(v) {
    for (const end = Date.now() + 20000; Date.now() < end;) {
      const r = await send('Runtime.evaluate', { expression: v, returnByValue: true });
      if (r.result?.value) return;
      await sleep(150);
    }
    failed++;
    console.log(`never true: ${v}`);
  },
  async eval(v) {
    console.log(JSON.stringify(await evaluate(v)));
  },
  async shot(v) {
    fs.writeFileSync(v, Buffer.from((await send('Page.captureScreenshot', { format: 'png' })).data, 'base64'));
  },
};
for (const name of ['Runtime.enable', 'Page.enable', 'Network.enable']) await send(name);
log.length = 0; // Runtime.enable repeats what earlier runs already reported
await resize(args[1]);
await send('Emulation.setTouchEmulationEnabled', { enabled: phone, maxTouchPoints: 5 });
for (const step of args.slice(2)) {
  const at = step.indexOf(':'),
    name = at < 0 ? step : step.slice(0, at);
  if (!Object.hasOwn(DO, name)) {
    console.error(`unknown step: ${step}`);
    process.exit(1);
  }
  await DO[name](step.slice(at + 1));
}
const bad = log.filter(l => /^(error|exception|http|failed) /.test(l));
if (process.env.LOG) console.log(log.join('\n'));
console.log(`console ${log.length}, errors ${bad.length}${bad.length ? '\n' + bad.slice(0, 6).join('\n').slice(0, 1500) : ''}`);
process.exit(bad.length || failed ? 2 : 0);
