import test from 'node:test';
import assert from 'node:assert/strict';
import { cards, score, kind, best, random, shuffled, forming } from './cards.mjs';
import { exact, sampled, outs, share } from './odds.mjs';
test('all 2,598,960 five-card hands fall into the known counts', () => {
  const n = Array(9).fill(0),
    h = [0, 0, 0, 0, 0];
  for (h[0] = 0; h[0] < 52; h[0]++)
    for (h[1] = h[0] + 1; h[1] < 52; h[1]++)
      for (h[2] = h[1] + 1; h[2] < 52; h[2]++)
        for (h[3] = h[2] + 1; h[3] < 52; h[3]++) for (h[4] = h[3] + 1; h[4] < 52; h[4]++) n[kind(score(h))]++;
  assert.deepEqual(n, [1302540, 1098240, 123552, 54912, 10200, 5108, 3744, 624, 40]);
});
test('seven cards score as their best five', () => {
  const rng = random(5);
  for (let t = 0; t < 4000; t++) {
    const seven = shuffled(rng).slice(0, 7);
    let top = 0;
    for (let a = 0; a < 7; a++)
      for (let b = a + 1; b < 7; b++) top = Math.max(top, score(seven.filter((_, i) => i !== a && i !== b)));
    assert.equal(score(seven), top);
    assert.equal(score(best(seven).five), top);
  }
});
test('order of hands and splits', () => {
  const v = t => score(cards(t));
  assert.ok(v('As 2d 3h 4c 5s') < v('2d 3h 4c 5s 6d'));
  assert.ok(v('Ks Kd 4h 3c 2s') > v('Qs Qd Ah Kc Js'));
  assert.equal(v('As Kd Qh Jc 9s'), v('Ah Kc Qd Js 9d'));
  assert.equal(best(cards('2s 2d 2h 3c 3s 3d 4h')).label, '3 셋, 2 둘 풀하우스');
  assert.deepEqual(forming(cards('As Kd')).label, 'A 높은 카드');
});
test('known chances', () => {
  const o = exact(cards('Ah Kh'), cards('Qs Qd'), cards('Jh 4h 2c'));
  assert.ok(o.win + o.tie + o.lose > 0.999999);
  assert.equal(outs(cards('Ah 9d'), cards('8s 8h'), cards('Kd 7c 4s 2h')).wins.length, 6);
  const aces = sampled(cards('As Ah'), cards('Ks Kh'), [], random(1), 20000);
  assert.ok(Math.abs(aces.win - 0.82) < 0.015, String(aces.win));
  assert.ok(Math.abs(share(sampled(cards('As Ah'), null, [], random(2), 20000)) - 0.852) < 0.015);
});
