import test from 'node:test';
import assert from 'node:assert/strict';
import { RoomClient } from './room-client.mjs';
function setup(kept) {
  let time = 1e6;
  const timers = [],
    sockets = [],
    seen = [],
    box = { v: kept },
    store = {
      getItem: () => box.v ?? null,
      setItem: (_, v) => {
        box.v = v;
      },
    };
  const c = new RoomClient({
    store,
    key: 'k',
    now: () => time,
    later: (ms, fn) => timers.push({ at: time + ms, fn }),
    open: () => {
      const s = {
        readyState: 1,
        sent: [],
        send(x) {
          this.sent.push(JSON.parse(x));
        },
        close() {
          this.readyState = 3;
        },
      };
      sockets.push(s);
      return s;
    },
    on: Object.fromEntries(['joined', 'state', 'error', 'lost', 'ended'].map(k => [k, v => seen.push([k, v])])),
  });
  const pass = ms => {
    const end = time + ms;
    for (;;) {
      timers.sort((a, b) => a.at - b.at);
      if (!timers.length || timers[0].at > end) break;
      const t = timers.shift();
      time = t.at;
      t.fn();
    }
    time = end;
  };
  return { c, sockets, seen, box, pass, say: (s, m) => s.onmessage({ data: JSON.stringify(m) }) };
}
test('creates, keeps the seat over a dropped line with the same secret, and forgets the room after leaving', () => {
  const { c, sockets, seen, box, pass, say } = setup();
  c.create('민수');
  sockets[0].onopen();
  const name = sockets[0].sent[0].name;
  assert.match(name, /^[0-9a-f]{16}\|민수$/);
  say(sockets[0], { type: 'welcome', code: '1234' });
  say(sockets[0], { type: 'state', n: 1 });
  assert.deepEqual(seen, [
    ['joined', '1234'],
    ['state', { type: 'state', n: 1 }],
  ]);
  sockets[0].onclose();
  assert.equal(seen.at(-1)[0], 'lost');
  c.send({ type: 'x' });
  assert.ok(!sockets[0].sent.some(m => m.type === 'x'));
  pass(2000);
  sockets[1].onopen();
  assert.deepEqual(sockets[1].sent[0], { type: 'join', code: '1234', name });
  say(sockets[1], { type: 'welcome', code: '1234' });
  const again = setup(box.v);
  assert.ok(again.c.waiting);
  again.c.resume();
  again.sockets[0].onopen();
  assert.equal(again.sockets[0].sent[0].name, name);
  c.leave({ type: 'quit' });
  assert.deepEqual(sockets[1].sent.slice(-2), [{ type: 'quit' }, { type: 'leave' }]);
  assert.equal(c.waiting, false);
  assert.equal(setup(box.v).c.waiting, false);
  const n = sockets.length;
  pass(60000);
  assert.equal(sockets.length, n);
});
test('a silent line is dropped and opened again; the old line is ignored', () => {
  const { c, sockets, seen, pass, say } = setup();
  c.join(' 12ab ', 'a');
  sockets[0].onopen();
  assert.equal(sockets[0].sent[0].code, '12AB');
  say(sockets[0], { type: 'welcome', code: '12AB' });
  pass(9100);
  assert.ok(seen.some(x => x[0] === 'lost'));
  assert.equal(sockets.length, 2);
  say(sockets[0], { type: 'state', old: 1 });
  assert.ok(!seen.some(x => x[0] === 'state'));
});
test('answers the room now and then, so the room notices a dead line', () => {
  const { c, sockets, pass, say } = setup();
  c.create('a');
  sockets[0].onopen();
  say(sockets[0], { type: 'welcome', code: '1' });
  for (let i = 0; i < 20; i++) {
    pass(1000);
    say(sockets[0], { type: 'state' });
  }
  const n = sockets[0].sent.filter(m => m.type === 'ping').length;
  assert.ok(n >= 3 && n <= 5, String(n));
});
test('a wrong code is an error, a room that is gone after a drop ends, an unreachable server is reported once', () => {
  let s = setup();
  s.c.join('1', 'a');
  s.sockets[0].onopen();
  s.say(s.sockets[0], { type: 'error', message: '없음' });
  assert.deepEqual(s.seen, [['error', '없음']]);
  assert.equal(s.c.waiting, false);
  s = setup();
  s.c.join('1', 'a');
  s.say(s.sockets[0], { type: 'welcome', code: '1' });
  s.say(s.sockets[0], { type: 'error', message: '차례' });
  assert.ok(s.c.inRoom);
  s.sockets[0].onclose();
  s.pass(2000);
  s.say(s.sockets[1], { type: 'error', message: '없음' });
  assert.deepEqual(s.seen.at(-1), ['ended', '없음']);
  assert.ok(!s.c.inRoom);
  s = setup();
  s.c.create('a');
  s.sockets[0].onclose();
  s.pass(60000);
  assert.equal(s.seen.length, 1);
  assert.equal(s.sockets.length, 1);
});
