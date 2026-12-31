// Usage: node cdp-play.mjs <url> <outDir> <steps.json> [width height]  (CHROME env = chrome path)
// Plays a WebGL page in headless Chrome with real mouse and key events; the game needs no capture code.
// steps: [["wait",ms],["shot","name"],["click",x,y],["down","ArrowUp"],["up","ArrowUp"],["tap","KeyZ"],["film","name",count,everyMs],["perf","name",ms]]
// Touch: TOUCH=1, then ["touch",x,y,holdMs] and ["swipe",x1,y1,x2,y2,ms], ["chord",x,y,dx,x2,y2] (hold a stick, tap a button with a second finger); ["wheel",x,y,deltaY].
// Phone-like runs: DPR=2.625 CPU=4 (CPU slowdown). "perf" writes frame times and how often the game camera really moved.
import fs from 'node:fs';
import path from 'node:path';
import { attach, freePort, launch, sleep } from '../../../../tools/web/cdp.mjs';
import { FINISH, START, probe, summary } from './perf-probe.mjs';

const [url, out, stepsFile, w = '540', h = '900'] = process.argv.slice(2);
const steps = JSON.parse(fs.readFileSync(stepsFile, 'utf8'));
fs.mkdirSync(out, { recursive: true });
const inOut = name => path.join(out, name);

const port = await freePort();
const chrome = await launch(port, { args: ['--mute-audio'] });
const tab = await attach(port);

const STEPS = {
  wait: sleep,
  shot: name => tab.shot(inOut(name + '.png')),
  async click(x, y) {
    const button = { button: 'left', clickCount: 1 };
    await tab.mouse('mouseMoved', x, y);
    await sleep(120);
    await tab.mouse('mousePressed', x, y, { ...button, buttons: 1 });
    await sleep(90);
    await tab.mouse('mouseReleased', x, y, { ...button, buttons: 0 });
    await sleep(90);
  },
  async touch(x, y, hold = 90) {
    await tab.touch('touchStart', [{ x, y }]);
    await sleep(hold);
    await tab.touch('touchEnd');
  },
  swipe: (x, y, toX, toY, ms) => tab.drag(x, y, toX, toY, ms),
  /** The first finger holds a stick while the second taps a button. */
  async chord(x, y, dx, x2, y2) {
    const stick = { x: x + dx, y, id: 1 };
    await tab.touch('touchStart', [{ x, y, id: 1 }]);
    await sleep(60);
    await tab.touch('touchMove', [stick]);
    await sleep(120);
    await tab.touch('touchStart', [stick, { x: x2, y: y2, id: 2 }]);
    await sleep(90);
    await tab.touch('touchEnd', [stick]);
    await sleep(200);
    await tab.touch('touchEnd');
  },
  wheel: (x, y, deltaY) => tab.mouse('mouseWheel', x, y, { deltaX: 0, deltaY }),
  down: code => tab.key('keyDown', code),
  up: code => tab.key('keyUp', code),
  tap: code => tab.press(code, 90),
  async perf(name, ms) {
    await tab.evaluate(START);
    await sleep(ms);
    const measured = await tab.evaluate(FINISH);
    fs.writeFileSync(inOut(name + '.perf.json'), JSON.stringify(measured));
    console.log(name, JSON.stringify({ canvas: measured.canvas, ...summary(measured.frames) }));
  },
  async film(name, count, every) {
    const started = Date.now();
    for (let i = 0; i < count; i++) {
      await tab.shot(inOut(`${name}-${String(i).padStart(3, '0')}.jpg`));
      await sleep(Math.max(0, started + (i + 1) * every - Date.now()));
    }
  },
};

await tab.screen(+w, +h, { phone: !!process.env.TOUCH, dpr: Number(process.env.DPR || 1), mobile: false });
await tab.slow(Number(process.env.CPU || 1));
if (steps.some(([name]) => name === 'perf')) await tab.before(probe);
await tab.go(url);
for (const [name, ...values] of steps) await STEPS[name]?.(...values);

fs.writeFileSync(inOut('console.log'), tab.log.map(l => `[${l.kind}] ${l.text}`).join('\n'));
const errors = tab.log.filter(l => /error|exception/i.test(`${l.kind} ${l.text}`)).length;
console.log(`done, console lines ${tab.log.length}, errors ${errors}`);
tab.disconnect();
await chrome.close();
process.exit(0);
