// A headless Chrome that stays open between commands, so a game can be played a few taps at a time while looking at the pictures.
//   node browser.mjs open <port>
//   node browser.mjs <port> <width>x<height>[:phone] <step> ...
//   node browser.mjs <port> close
// Steps: go:<address>  wait:<ms>  size:<w>x<h>  click:<x>,<y>  drag:<x>,<y>,<x>,<y>  type:<text>  key:<Enter|Escape|KeyA|...>
//        until:<expression>   waits up to 20 s for it to be true     eval:<expression>   prints its value     shot:<file.png>
// "phone" sends touches instead of the mouse and doubles the pixels. The last line counts console errors and failed downloads;
// LOG=1 prints the whole console of this run. CHROME is the path of the browser. For a fixed list of steps use cdp-play.mjs.
import { attach, launch, removeProfile, sleep } from './cdp.mjs';

const USAGE = 'usage: node browser.mjs open <port> | <port> <w>x<h>[:phone] <step>... | <port> close';
const args = process.argv.slice(2);
const opening = args[0] === 'open';
const port = Number(opening ? args[1] : args[0]);
const stop = (message, code = 1) => {
  console.error(message);
  process.exit(code);
};
if (!port || args.length < 2) stop(USAGE);

if (opening) {
  await launch(port, { stay: true, args: ['--mute-audio'] }).catch(e => stop(e.message));
  console.log(`open on ${port}`);
  process.exit(0);
}

const tab = await attach(port).catch(e => stop(e.message));
if (args[1] === 'close') {
  tab.send('Browser.close');
  await sleep(1500);
  removeProfile(port);
  console.log('closed');
  process.exit(0);
}

const phone = args[1].endsWith(':phone');
const numbers = text => text.split(',').map(Number);
const resize = text => tab.screen(...text.split(':')[0].split('x').map(Number), { phone });
let failed = 0;
const STEPS = {
  go: address => tab.go(address),
  wait: ms => sleep(+ms),
  size: resize,
  async click(at) {
    await tab.tap(...numbers(at));
    await sleep(350);
  },
  async drag(way) {
    await tab.drag(...numbers(way));
    await sleep(400);
  },
  type: text => tab.type(text),
  key: code => tab.press(code),
  async until(expression) {
    if (await tab.until(expression)) return;
    failed++;
    console.log(`never true: ${expression}`);
  },
  async eval(expression) {
    const value = await tab.evaluate(expression).catch(e => {
      failed++;
      return `ERROR ${e.message}`;
    });
    console.log(JSON.stringify(value));
  },
  shot: file => tab.shot(file),
};

await resize(args[1]);
for (const step of args.slice(2)) {
  const at = step.indexOf(':');
  const name = at < 0 ? step : step.slice(0, at);
  if (!Object.hasOwn(STEPS, name)) stop(`unknown step: ${step}`);
  await STEPS[name](step.slice(at + 1));
}
if (process.env.LOG) console.log(tab.log.map(l => `${l.kind} ${l.text}`).join('\n'));
const errors = tab.errors;
console.log(`console ${tab.log.length}, errors ${errors.length}`);
if (errors.length) console.log(errors.slice(0, 6).join('\n').slice(0, 1500));
process.exit(errors.length || failed ? 2 : 0);
