// Usage: node cdp-capture.mjs <url> <outDir> [width height dpr mobile(1)]  (CHROME env = chrome path, CPU env = slow-down, e.g. 4)
// Drives a Unity WebGL page that uses GameFoundation.Unity.CaptureProbe: screenshots on "[<Tag>Capture] shot <name>",
// real touch/mouse drag on "[<Tag>Capture] drag back|front", stops on "[<Tag>Capture] finished".
import fs from 'node:fs';
import path from 'node:path';
import { attach, freePort, launch, sleep } from '../../../../tools/web/cdp.mjs';

const LONGEST = 300000;
const [url, out, w = '1280', h = '720', dpr = '1', mobile = '0'] = process.argv.slice(2);
const width = +w;
const height = +h;
fs.mkdirSync(out, { recursive: true });
const log = fs.createWriteStream(path.join(out, 'console.log'));

const port = await freePort();
const chrome = await launch(port, { args: [`--window-size=${w},${h}`, '--autoplay-policy=no-user-gesture-required'] });
const tab = await attach(port);
let done = false;
let shots = 0;
let queue = Promise.resolve(); // pictures and drags one after another, in the order the game asked for them

async function shoot(name) {
  await tab.shot(path.join(out, `${name}-${w}x${h}.png`));
  shots++;
}
/** "back" drags left, "front" drags right. */
async function drag(way) {
  const y = height * 0.45;
  await tab.drag(width * 0.5, y, width * (way === 'back' ? 0.05 : 0.95), y, 300);
  log.write(`[drag] ${way} done\n`);
}
tab.listen((method, params) => {
  if (method === 'Runtime.exceptionThrown') {
    log.write(`[exception] ${JSON.stringify(params.exceptionDetails).slice(0, 800)}\n`);
  }
  if (method !== 'Runtime.consoleAPICalled') return;
  const { text } = tab.log.at(-1);
  log.write(`[${params.type}] ${text}\n`);
  const [, order, word] = /\[\w*Capture\] (shot|drag|finished)\s?(\S*)/.exec(text) ?? [];
  if (order === 'shot') queue = queue.then(() => shoot(word));
  if (order === 'drag' && /^(back|front)/.test(word)) queue = queue.then(() => drag(word));
  if (order === 'finished') done = true;
});

const phone = mobile === '1';
await tab.screen(width, height, { phone, dpr: +dpr, agent: phone });
await tab.slow(+process.env.CPU);
await tab.go(url);
const started = Date.now();
while (!done && Date.now() - started < LONGEST) await sleep(500);
await queue;
await sleep(500);
console.log(`done=${done} shots=${shots} seconds=${((Date.now() - started) / 1000).toFixed(0)}`);
tab.disconnect();
await chrome.close();
process.exit(0);
