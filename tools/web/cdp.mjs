// Drives a headless Chrome from Node: the part every browser tool and game test here shares.
//   import { launch, attach, sleep } from '<foundation>/tools/web/cdp.mjs';
//   const chrome = await launch(9701);              // or attach to one started by `node browser.mjs open 9701`
//   const tab = await attach(9701);
//   await tab.screen(390, 844, { phone: true }); await tab.go('http://127.0.0.1:8088/');
//   await tab.until('!!window.myGame'); await tab.tap(195, 400); await tab.shot('after.png');
//   chrome.close();
// CHROME is the path of the browser when it is not in the usual place.
import { spawn } from 'node:child_process';
import fs from 'node:fs';
import net from 'node:net';
import os from 'node:os';
import path from 'node:path';

export const sleep = ms => new Promise(done => setTimeout(done, ms));

const CHROME = {
  win32: 'C:/Program Files/Google/Chrome/Application/chrome.exe',
  darwin: '/Applications/Google Chrome.app/Contents/MacOS/Google Chrome',
};
const PHONE = 'Mozilla/5.0 (Linux; Android 14; Pixel 8) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/131.0 Mobile Safari/537.36';
const KEYS = { Enter: 13, Escape: 27, Space: 32, ArrowLeft: 37, ArrowUp: 38, ArrowRight: 39, ArrowDown: 40 };

/** The folder of the browser on this port. It is deleted when the browser is closed. */
export const profileOf = port => path.join(os.tmpdir(), `gf-browser-${port}`);
export function removeProfile(port) {
  try {
    fs.rmSync(profileOf(port), { recursive: true, force: true, maxRetries: 10, retryDelay: 300 });
  } catch (e) {
    console.error(`left behind: ${e.message}`); // Windows can hold a file a little longer; that is no reason to fail a test
  }
}

/** A port that can be opened, so that several runs at the same time do not meet. Windows also reserves ports nobody uses. */
export async function freePort() {
  for (;;) {
    const port = 9300 + Math.floor(Math.random() * 1500);
    if (await opens(port)) return port;
  }
}
const opens = port =>
  new Promise(done => {
    const server = net.createServer();
    server.once('error', () => done(false));
    server.listen(port, '127.0.0.1', () => server.close(() => done(true)));
  });
const answers = port =>
  fetch(`http://127.0.0.1:${port}/json/version`).then(
    () => true,
    () => false,
  );

/** Starts a browser with a new profile. `stay` keeps it running after this program ends. */
export async function launch(port, { stay = false, args = [] } = {}) {
  if (await answers(port)) throw new Error(`port ${port} is in use`);
  const graphics = process.platform === 'win32' ? ['--use-angle=d3d11'] : [];
  const child = spawn(
    process.env.CHROME || CHROME[process.platform] || 'google-chrome',
    [
      '--headless=new',
      `--remote-debugging-port=${port}`,
      `--user-data-dir=${profileOf(port)}`,
      '--enable-gpu',
      '--ignore-gpu-blocklist',
      ...graphics,
      '--no-first-run',
      ...args,
      'about:blank',
    ],
    { stdio: 'ignore', detached: stay },
  );
  let problem = null;
  child.on('error', e => (problem = new Error(`${e.message}; set CHROME`)));
  if (stay) child.unref();
  const close = async () => {
    const ended = new Promise(done => child.once('exit', done));
    if (child.exitCode === null && child.kill()) await Promise.race([ended, sleep(5000)]);
    removeProfile(port);
  };
  try {
    await findPage(port, 60, () => problem);
  } catch (e) {
    await close();
    throw e;
  }
  return { port, close };
}

async function findPage(port, tries, problem = () => null) {
  for (let i = 0; i < tries; i++) {
    try {
      const page = (await (await fetch(`http://127.0.0.1:${port}/json/list`)).json()).find(t => t.type === 'page');
      if (page) return page;
    } catch {}
    if (problem()) throw problem();
    await sleep(200);
  }
  throw new Error(`no browser on port ${port}`);
}

/** Connects to the first page of the browser on this port. */
export async function attach(port) {
  const socket = new WebSocket((await findPage(port, 50)).webSocketDebuggerUrl);
  await new Promise((done, fail) => {
    socket.onopen = done;
    socket.onerror = () => fail(new Error(`cannot connect to the browser on port ${port}`));
  });
  const tab = new Tab(socket);
  for (const part of ['Runtime.enable', 'Page.enable', 'Network.enable']) await tab.send(part);
  tab.log.length = 0; // enabling repeats what an earlier connection already reported
  return tab;
}

const describe = details => details.exception?.description ?? details.text;

export class Tab {
  constructor(socket) {
    this.socket = socket;
    this.phone = false;
    /** Every console line, exception and failed download as { kind, text }. */
    this.log = [];
    this.listeners = [];
    this.asked = new Map();
    this.waiting = new Map();
    this.last = 0;
    socket.onmessage = e => this.receive(JSON.parse(e.data));
  }

  receive({ id, method, params, result, error }) {
    if (id) {
      this.waiting.get(id)?.(result ?? error);
      this.waiting.delete(id);
      return;
    }
    if (method === 'Runtime.consoleAPICalled') {
      this.note(params.type, params.args.map(a => a.value ?? a.description ?? '').join(' '));
    } else if (method === 'Runtime.exceptionThrown') {
      this.note('exception', describe(params.exceptionDetails));
    } else if (method === 'Network.requestWillBeSent') {
      this.asked.set(params.requestId, params.request.url);
    } else if (method === 'Network.responseReceived' && params.response.status >= 400) {
      this.note('http', `${params.response.status} ${params.response.url}`);
    } else if (method === 'Network.loadingFailed' && !params.canceled) {
      this.note('failed', `${params.errorText} ${this.asked.get(params.requestId) ?? ''}`);
    }
    for (const listener of this.listeners) listener(method, params);
  }

  note(kind, text) {
    this.log.push({ kind, text });
  }
  /** What went wrong on the page so far. */
  get errors() {
    return this.log.filter(l => ['error', 'exception', 'http', 'failed'].includes(l.kind)).map(l => `${l.kind} ${l.text}`);
  }
  /** fn(method, params) for every browser event, for example to read WebSocket messages. */
  listen(fn) {
    this.listeners.push(fn);
  }
  send(method, params = {}) {
    return new Promise(done => {
      this.waiting.set(++this.last, done);
      this.socket.send(JSON.stringify({ id: this.last, method, params }));
    });
  }
  /** The value of an expression on the page, waiting for a promise. Throws what the page throws. */
  async evaluate(expression) {
    const answer = await this.send('Runtime.evaluate', { expression, returnByValue: true, awaitPromise: true });
    if (answer.exceptionDetails) throw new Error(describe(answer.exceptionDetails));
    return answer.result?.value;
  }
  /** Waits until the expression is true. False when that took too long. */
  async until(expression, ms = 20000) {
    for (const end = Date.now() + ms; Date.now() < end; await sleep(100)) {
      if (await this.evaluate(expression).catch(() => false)) return true;
    }
    return false;
  }

  /** `phone` sends touches instead of the mouse. Set `agent` for pages that look at the browser's name. */
  async screen(width, height, { phone = false, dpr = phone ? 2 : 1, mobile = phone, agent = false } = {}) {
    this.phone = phone;
    this.width = width;
    this.height = height;
    await this.send('Emulation.setDeviceMetricsOverride', { width, height, deviceScaleFactor: dpr, mobile });
    await this.send('Emulation.setTouchEmulationEnabled', { enabled: phone, maxTouchPoints: 5 });
    if (agent) await this.send('Emulation.setUserAgentOverride', { userAgent: PHONE });
  }
  /** Runs the page this many times slower, like a weaker phone. */
  async slow(times) {
    if (times > 1) await this.send('Emulation.setCPUThrottlingRate', { rate: times });
  }
  /** Runs before every page from now on. */
  before(source) {
    return this.send('Page.addScriptToEvaluateOnNewDocument', { source });
  }
  go(url) {
    return this.send('Page.navigate', { url });
  }

  /** Fingers on the screen: touch('touchStart'|'touchMove'|'touchEnd', [{x, y, id}]). */
  touch(type, points = []) {
    return this.send('Input.dispatchTouchEvent', { type, touchPoints: points });
  }
  mouse(type, x, y, more = {}) {
    return this.send('Input.dispatchMouseEvent', { type, x, y, ...more });
  }
  /** One finger or the mouse button: 'down', 'move' or 'up'. */
  point(kind, x, y) {
    if (this.phone) {
      return this.touch({ down: 'touchStart', move: 'touchMove', up: 'touchEnd' }[kind], kind === 'up' ? [] : [{ x, y }]);
    }
    const type = { down: 'mousePressed', move: 'mouseMoved', up: 'mouseReleased' }[kind];
    return this.mouse(type, x, y, { button: 'left', buttons: kind === 'up' ? 0 : 1, clickCount: 1 });
  }
  async tap(x, y, hold = 60) {
    if (!this.phone) await this.mouse('mouseMoved', x, y);
    await this.point('down', x, y);
    await sleep(hold);
    await this.point('up', x, y);
  }
  async drag(x, y, toX, toY, ms = 240) {
    const steps = 12;
    await this.point('down', x, y);
    for (let i = 1; i <= steps; i++) {
      await sleep(ms / steps);
      await this.point('move', x + ((toX - x) * i) / steps, y + ((toY - y) * i) / steps);
    }
    await this.point('up', toX, toY);
  }
  type(text) {
    return this.send('Input.insertText', { text });
  }
  /** key('keyDown' | 'keyUp', 'KeyA' | 'Enter' | ...) */
  key(type, code) {
    const letter = code.startsWith('Key');
    const key = letter ? code.slice(3).toLowerCase() : code === 'Space' ? ' ' : code;
    const number = letter ? code.charCodeAt(3) : KEYS[code];
    return this.send('Input.dispatchKeyEvent', {
      type,
      code,
      key,
      windowsVirtualKeyCode: number,
      nativeVirtualKeyCode: number,
    });
  }
  async press(code, hold = 40) {
    await this.key('keyDown', code);
    await sleep(hold);
    await this.key('keyUp', code);
  }

  /** Saves a picture; the name's ending picks PNG or JPEG. */
  async shot(file) {
    const options = file.endsWith('.jpg') ? { format: 'jpeg', quality: 88 } : { format: 'png' };
    fs.writeFileSync(file, Buffer.from((await this.send('Page.captureScreenshot', options)).data, 'base64'));
  }
  disconnect() {
    this.socket.close();
  }
}
