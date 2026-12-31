import test from 'node:test';
import assert from 'node:assert/strict';
import { Ring } from './ring.mjs';
import { random, shuffled, cards, score } from './cards.mjs';
const deck = (holes, board) => {
  const top = [...holes.map(cards).flat(), ...cards(board)];
  return [...top, ...shuffled(random(1), top)];
};
const play = (t, ...moves) => {
  for (const m of moves) {
    const [a, to] = String(m).split(':'),
      e = t.act({ f: 'fold', c: 'call', r: 'raise' }[a], +to);
    assert.equal(e, '', `${m} by ${t.turn}: ${e}`);
  }
};
test("blinds, order of play and the big blind's last word", () => {
  const t = new Ring(random(1), { chips: [100, 100, 100, 100], dealer: 0 });
  assert.deepEqual(t.bets, [0, 1, 2, 0]);
  assert.equal(t.turn, 3);
  play(t, 'c', 'c', 'c');
  assert.equal(t.turn, 2);
  assert.equal(t.toCall(), 0);
  assert.deepEqual(t.raiseRange(), [4, 100]);
  play(t, 'c');
  assert.equal(t.board.length, 3);
  assert.equal(t.turn, 1);
  const two = new Ring(random(1), { chips: [100, 0, 100, 0], dealer: 2 });
  assert.deepEqual(two.bets, [2, 0, 1, 0]);
  assert.equal(two.turn, 2);
  play(two, 'c', 'c');
  assert.equal(two.turn, 0);
});
test('a player who is all in wins only what it paid from each other player', () => {
  // seat 0: 100, seat 1: 20 with the best hand, seat 2: 60 second best, seat 3: folds after paying 2
  const t = new Ring(random(1), {
    chips: [100, 20, 60, 100],
    dealer: 3,
    deck: deck(['2c 7d', 'As Ad', 'Ks Kd', '3c 8d'], 'Ah Kh 9s 5c 4d'),
  });
  assert.deepEqual(t.bets, [1, 2, 0, 0]);
  play(t, 'c', 'c', 'r:60', 'c', 'c', 'f');
  assert.equal(t.over.why, 'showdown');
  assert.deepEqual(
    t.over.pots.map(p => [p.amount, p.seats, p.winners]),
    [
      [62, [0, 1, 2], [1]],
      [80, [0, 2], [2]],
    ],
  );
  assert.deepEqual(t.chips, [40, 62, 80, 98]);
});
test('chips nobody matched come back, ties split, the odd chip goes to the first seat after the dealer', () => {
  const t = new Ring(random(1), {
    chips: [100, 30, 30, 0],
    dealer: 0,
    deck: deck(['2c 7d', 'As Kd', 'Ah Kc'], 'Qh Js Td 5c 4d'),
  });
  play(t, 'r:30', 'c', 'c');
  assert.deepEqual(t.chips, [70, 45, 45, 0]);
  const o = new Ring(random(1), {
    chips: [100, 100, 100],
    dealer: 0,
    small: 1,
    big: 2,
    deck: deck(['As Kd', '2c 7d', 'Ah Kc'], 'Qh Js Td 5c 4d'),
  });
  play(o, 'c', 'f', 'c', 'c', 'c', 'c', 'c', 'c', 'c');
  assert.equal(o.over.pot, 5);
  assert.deepEqual(o.chips, [100, 99, 101]);
  const f = new Ring(random(1), { chips: [100, 100, 100], dealer: 0 });
  play(f, 'r:50', 'f', 'f');
  assert.deepEqual(f.chips, [103, 99, 98]);
  assert.equal(f.over.pot, 5);
});
test('a short all-in raise does not reopen the betting, a full one does', () => {
  const t = new Ring(random(1), { chips: [100, 100, 14, 100], dealer: 3 });
  assert.deepEqual(t.bets, [1, 2, 0, 0]);
  play(t, 'c', 'r:10', 'c', 'c');
  const u = new Ring(random(1), { chips: [100, 14, 100, 100], dealer: 3 });
  assert.equal(u.turn, 2);
  play(u, 'r:10', 'c', 'c', 'r:14');
  assert.equal(u.turn, 2);
  assert.equal(u.toCall(), 4);
  assert.equal(u.raiseRange(), null);
  const v = new Ring(random(1), { chips: [100, 40, 100, 100], dealer: 3 });
  play(v, 'r:10', 'c', 'c', 'r:40');
  assert.deepEqual(v.raiseRange(), [70, 100]);
});
test('a big blind that cannot pay in full: the others still owe the full blind', () => {
  const t = new Ring(random(1), { chips: [100, 100, 1, 100], dealer: 0, small: 5, big: 10 });
  assert.deepEqual(t.bets, [0, 5, 1, 0]);
  assert.equal(t.toCall(), 10);
  assert.deepEqual(t.raiseRange(), [20, 100]);
});
test('random hands of two to six seats: chips never change in number, winners hold the best hand, every hand ends', () => {
  for (let seed = 1; seed <= 6000; seed++) {
    const rng = random(seed),
      n = 2 + (seed % 5),
      chips = Array.from({ length: n }, () => (rng() < 0.15 ? 0 : 1 + Math.floor(rng() ** 2 * 120)));
    chips[0] ||= 9;
    chips[1] ||= 5;
    const sum = chips.reduce((a, b) => a + b),
      big = [2, 4, 10, 20][seed % 4],
      t = new Ring(rng, { chips, dealer: seed % 2, small: big / 2, big });
    let i = 0;
    for (; !t.over && i < 200; i++) {
      const call = t.toCall(),
        r = t.raiseRange(),
        x = rng();
      assert.ok(!t.folded[t.turn] && t.chips[t.turn] > 0);
      assert.equal(t.chips.reduce((a, b) => a + b) + t.pot, sum);
      assert.equal(t.act(r && x < 0.3 ? 'raise' : call && x < 0.45 ? 'fold' : 'call', r ? (rng() < 0.3 ? r[1] : r[0]) : 0), '');
    }
    assert.ok(t.over, `seed ${seed}`);
    assert.equal(
      t.chips.reduce((a, b) => a + b),
      sum,
    );
    assert.equal(
      t.over.pots.reduce((a, p) => a + p.amount, 0),
      t.over.pot,
    );
    assert.equal(
      t.over.won.reduce((a, b) => a + b),
      t.over.pot,
    );
    for (const s of t.live()) {
      let most = 0;
      for (let k = 0; k < n; k++) most += Math.min(t.over.paid[k], t.over.paid[s]);
      assert.ok(t.over.won[s] <= most, 'won more than it could');
    }
    if (t.over.why === 'showdown') {
      assert.equal(t.board.length, 5);
      for (const p of t.over.pots) {
        const v = p.seats.map(s => score([...t.hole[s], ...t.board]));
        assert.deepEqual(
          p.winners,
          p.seats.filter((_, k) => v[k] === Math.max(...v)),
        );
      }
    }
  }
});
test('seats may leave at any moment: no chip is lost, the one who left wins nothing and the hand still ends', () => {
  let left = 0;
  for (let seed = 1; seed <= 4000; seed++) {
    const rng = random(seed),
      n = 2 + (seed % 4),
      chips = Array.from({ length: n }, () => 5 + Math.floor(rng() * 200)),
      total = chips.reduce((a, b) => a + b),
      t = new Ring(rng, { chips, dealer: seed % n }),
      gone = new Set();
    for (let i = 0; !t.over; i++) {
      assert.ok(i < 400);
      assert.ok(t.needs(t.turn), 'asked without a question');
      if (rng() < 0.15) {
        const s = Math.floor(rng() * n);
        if (!t.folded[s]) {
          t.leave(s);
          gone.add(s);
          left++;
          assert.equal(t.chips.reduce((a, b) => a + b) + t.pot, total);
          continue;
        }
      }
      const r = t.raiseRange(),
        d = rng();
      assert.equal(t.act(r && d < 0.4 ? 'raise' : t.toCall() && d > 0.85 ? 'fold' : 'call', r ? r[rng() < 0.3 ? 1 : 0] : 0), '');
      assert.equal(t.chips.reduce((a, b) => a + b) + t.pot, total);
    }
    assert.equal(
      t.chips.reduce((a, b) => a + b),
      total,
    );
    for (const s of gone) assert.equal(t.over.won[s], 0);
  }
  assert.ok(left > 2000);
});
test('a raise taken back by leaving no longer counts: the others may raise as before it', () => {
  const t = new Ring(random(3), { chips: [100, 100, 100, 100], dealer: 0, small: 1, big: 2 });
  const first = t.turn;
  assert.equal(t.act('call'), '');
  assert.equal(t.act('raise', 6), '');
  assert.equal(t.act('raise', 50), '');
  const loud = t.log.at(-1).seat;
  assert.notEqual(t.turn, loud);
  t.leave(loud);
  assert.equal(t.high, 6);
  assert.equal(t.chips[loud] + t.paid[loud], 100);
  assert.deepEqual(t.raiseRange(), [10, 100]);
  assert.equal(t.act('call'), '');
  assert.equal(t.turn, first);
  assert.equal(t.toCall(), 4);
  assert.deepEqual(t.raiseRange(), [10, 100]);
});
