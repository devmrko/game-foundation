import test from 'node:test';
import assert from 'node:assert/strict';
import { LIMITS, TableRoom, cleanName } from './table-room.mjs';
import { RoomView } from './room-view.mjs';

/** The smallest card game: everyone draws a number, says one word in turn, and the highest takes a chip from the others. */
class HighCard extends TableRoom {
  constructor(now = 0) {
    super({ code: '1234', now, rng: () => 0 }, { faces: ['a', 'b', 'c', 'd'] });
  }
  begin() {
    this.chips = this.seats.map(() => 2);
  }
  dealHand() {
    const waiting = this.seats.flatMap((_, s) => (this.plays(s) ? [s] : []));
    this.t = { chips: [...this.chips], waiting, hands: this.seats.map((_, s) => s), log: [] };
  }
  get turn() {
    return this.t?.waiting[0] ?? -1;
  }
  speak(word) {
    const { t } = this;
    t.log.push({ seat: t.waiting.shift(), word });
    if (t.waiting.length) return;
    const best = Math.max(...this.seats.flatMap((_, s) => (this.plays(s) ? [s] : [])));
    t.chips = this.chips.map((c, s) => (s === best ? c + this.chips.filter((x, o) => o !== s && x).length : Math.max(0, c - 1)));
  }
  answer({ word }) {
    if (word !== 'hello') return 'only hello';
    this.speak(word);
    return '';
  }
  pass() {
    this.speak('...');
  }
  giveUp(seat) {
    this.t.waiting = this.t.waiting.filter(s => s !== seat);
  }
  rest() {
    return 5;
  }
  look(seat) {
    return { seats: this.t.hands.map((hand, s) => ({ chips: this.t.chips[s], hand: s === seat ? hand : null })) };
  }
}
class Page extends RoomView {
  playButtons() {
    if (this.s.turn < 0) return this.me.plays && !this.me.ready ? [{ id: 'next' }] : [];
    return this.asked ? [{ id: 'hello' }] : [];
  }
  playGuide() {
    return { tag: 'play', text: this.note || 'playing' };
  }
  choose(word) {
    this.act({ word });
  }
}
const key = (i, name) => `${String(i).padStart(16, 'a')}|${name}`;
function table(names) {
  const room = new HighCard(),
    keys = names.map((name, i) => key(i, name));
  for (const k of keys) assert.equal(room.join(k, 0), '');
  const hello = now => room.command(keys[room.turn], 'act', { word: 'hello', at: room.at() }, now);
  return { room, keys, hello };
}

test('a game runs from the first hand to the last chip, and hides what the others hold', () => {
  const { room, keys, hello } = table(['민수', '지영', 'Tom']);
  assert.match(room.command(keys[1], 'start', {}, 0), /시작할 수/);
  assert.equal(room.command(keys[0], 'start', {}, 0), '');
  assert.match(room.join(key(9, '하나'), 0), /게임을 하고/);
  let now = 0;
  while (room.phase === 'play') {
    if (room.turn < 0) room.tick((now += 6));
    else assert.equal(hello(++now), '');
  }
  assert.deepEqual([room.end, room.count], [{ winner: 2, why: 'won' }, 2]);
  const s = room.state(keys[0], now);
  assert.deepEqual(s.seats.map(q => q.hand), [0, null, null]);
  assert.deepEqual(s.lost, [0, 1]);
  assert.ok(!JSON.stringify(s).includes('aaaa'), 'a secret leaked');
});
test('a late tap and a wrong answer change nothing', () => {
  const { room, keys, hello } = table(['민수', '지영']);
  room.command(keys[0], 'start', {}, 0);
  const at = room.at();
  assert.equal(room.command(keys[0], 'act', { word: 'bye', at }, 1), 'only hello');
  assert.match(room.command(keys[1], 'act', { word: 'hello', at }, 1), /지나/);
  hello(1);
  assert.match(room.command(keys[1], 'act', { word: 'hello', at }, 1), /바뀌/);
  assert.match(room.command(keys[1], 'dance', {}, 1), /알 수 없는/);
});
test('time runs out, the seat is skipped quickly and gets its full time back', () => {
  const { room, keys, hello } = table(['민수', '지영']);
  room.command(keys[0], 'start', {}, 0);
  room.tick(LIMITS.turn);
  assert.ok(room.t.log[0].auto && room.seats[0].away);
  hello(LIMITS.turn);
  room.tick(LIMITS.turn + 6);
  assert.equal(room.until, LIMITS.turn + 6 + LIMITS.away);
  room.command(keys[0], 'here', {}, LIMITS.turn + 7);
  assert.equal(room.until, LIMITS.turn * 2 + 7);
});
test('a dropped line keeps the seat for two minutes; a stranger with the same name does not get it', () => {
  const { room, keys } = table(['민수', '지영', 'Tom']);
  room.command(keys[0], 'start', {}, 0);
  room.leave(keys[1], 0);
  assert.notEqual(room.join(key(7, '지영'), 1), '');
  assert.equal(room.join(keys[1], 2), '');
  assert.equal(room.state(keys[1], 2).you, 1);
  room.leave(keys[1], 3);
  for (let now = 4; now <= LIMITS.dropped + 4; now++) room.tick(now);
  assert.ok(room.seats[1].gone);
  assert.equal(room.people.length, 2);
});
test('nobody connected: the game waits and the room goes later', () => {
  const { room, keys } = table(['민수', '지영']);
  room.command(keys[0], 'start', {}, 0);
  for (const k of keys) room.leave(k, 0);
  for (let now = 1; now < 200; now++) room.tick(now);
  assert.equal(room.at(), '1.0');
  assert.deepEqual([room.idle(200), room.idle(LIMITS.idle + 1)], [false, true]);
});
test('the last one who stays wins; an old line that closes later does not count against a new one', () => {
  const { room, keys } = table(['민수', '지영']);
  room.command(keys[0], 'start', {}, 0);
  room.command(keys[1], 'quit', {}, 1);
  assert.deepEqual(room.end, { winner: 0, why: 'left' });
  assert.equal(room.state(keys[1], 1).phase, 'gone');
  assert.equal(room.join(keys[1], 2), '');
  room.leave(keys[1], 3);
  assert.equal(room.find(keys[1]).lines, 1);
});
test('names are cleaned, fit the small seats and are never double', () => {
  assert.equal(cleanName('  <b>민수</b>😀 '), 'b민수b');
  assert.equal(cleanName('가나다라마바사'), '가나다라');
  const { room } = table(['민수', '민수', '가나다라', '가나다라']);
  assert.deepEqual(room.people.map(p => p.name), ['민수', '민수2', '가나다라', '가나다2']);
  assert.match(room.join(key(5, '다섯'), 0), /꽉/);
});
test('a page asks before it leaves, forgets an answer lost with the line and is drawn again when the line is back', () => {
  const { room, keys } = table(['민수', '지영']),
    sent = [];
  let drawn = 0,
    left = 0;
  const page = new Page({ send: m => sent.push(m), changed: () => drawn++, invite: () => 'copied', leave: () => left++ }, () => 0),
    push = () => page.receive(structuredClone(room.state(keys[0], 0)));
  push();
  page.press('invite');
  assert.match(page.guide().text, /^copied/);
  room.command(keys[0], 'start', {}, 0);
  push();
  page.goHome();
  assert.deepEqual([left, page.buttons().map(b => b.id)], [0, ['leave', 'stay']]);
  page.press('stay');
  page.press('hello');
  assert.deepEqual([sent, page.buttons()], [[{ type: 'act', at: '1.0', word: 'hello' }], []]);
  page.drop();
  const before = drawn;
  push();
  assert.deepEqual([drawn, page.buttons().length], [before + 1, 1]);
});
