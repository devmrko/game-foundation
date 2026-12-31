// Cards and hand ranking. A card is 0..51: rank = card>>2 (0 is a two, 12 an ace), suit = card&3.
export const RANKS = '23456789TJQKA',
  SUITS = 'shdc';
export const NAMES = [
  '높은 카드',
  '원페어',
  '투페어',
  '트리플',
  '스트레이트',
  '플러시',
  '풀하우스',
  '포카드',
  '스트레이트 플러시',
];
export const SUIT_NAMES = ['스페이드', '하트', '다이아', '클로버'];
export const card = text => RANKS.indexOf(text[0]) * 4 + SUITS.indexOf(text[1]);
export const cards = text => text.trim().split(/\s+/).filter(Boolean).map(card);
export const text = c => RANKS[c >> 2] + SUITS[c & 3];
/** Adds the Korean particle that fits how the word is read: josa('15','을','를') is '15를', josa('트리플','이라','라') is '트리플이라'. */
export function josa(word, closed, open) {
  const w = String(word),
    c = w.at(-1),
    n = c.charCodeAt(0);
  return w + ((n >= 0xac00 && n <= 0xd7a3 ? (n - 0xac00) % 28 > 0 : '013678'.includes(c)) ? closed : open);
}
export const rankName = r => (r === 8 ? '10' : RANKS[r]);
export const cardName = c => SUIT_NAMES[c & 3] + ' ' + rankName(c >> 2);
/** Small repeatable random source, so a hand can be replayed in a test. */
export function random(seed) {
  let a = seed >>> 0;
  return () => {
    a = (a + 0x6d2b79f5) | 0;
    let t = Math.imul(a ^ (a >>> 15), 1 | a);
    t = (t + Math.imul(t ^ (t >>> 7), 61 | t)) ^ t;
    return ((t ^ (t >>> 14)) >>> 0) / 4294967296;
  };
}
export function shuffled(rng, without = []) {
  const deck = [];
  for (let c = 0; c < 52; c++) if (!without.includes(c)) deck.push(c);
  for (let i = deck.length - 1; i > 0; i--) {
    const j = Math.floor(rng() * (i + 1));
    [deck[i], deck[j]] = [deck[j], deck[i]];
  }
  return deck;
}

function straight(mask) {
  for (let high = 12; high >= 4; high--) if (((mask >> (high - 4)) & 31) === 31) return high;
  return (mask & 0x100f) === 0x100f ? 3 : -1;
}
const count = new Uint8Array(13),
  suitMask = new Int32Array(4),
  suitCount = new Uint8Array(4);
/** One number for the best five of 5 to 7 cards; the larger number wins and equal numbers split. */
export function score(list) {
  count.fill(0);
  suitMask.fill(0);
  suitCount.fill(0);
  let mask = 0;
  for (let i = 0; i < list.length; i++) {
    const c = list[i],
      r = c >> 2,
      s = c & 3;
    count[r]++;
    suitMask[s] |= 1 << r;
    suitCount[s]++;
    mask |= 1 << r;
  }
  let flush = -1;
  for (let s = 0; s < 4; s++) if (suitCount[s] > 4) flush = s;
  if (flush >= 0) {
    const high = straight(suitMask[flush]);
    if (high >= 0) return pack(8, high);
  }
  let four = -1,
    three = -1,
    pair = -1,
    second = -1;
  for (let r = 12; r >= 0; r--) {
    const n = count[r];
    if (n === 4) {
      if (four < 0) four = r;
    } else if (n === 3) {
      if (three < 0) three = r;
      else if (pair < 0) pair = r;
    } else if (n === 2) {
      if (pair < 0) pair = r;
      else if (second < 0) second = r;
    }
  }
  if (four >= 0) return pack(7, four, top(mask & ~(1 << four), 1));
  if (three >= 0 && pair >= 0) return pack(6, three, pair);
  if (flush >= 0) return pack(5, ...top(suitMask[flush], 5));
  const run = straight(mask);
  if (run >= 0) return pack(4, run);
  if (three >= 0) return pack(3, three, ...top(mask & ~(1 << three), 2));
  if (second >= 0) return pack(2, pair, second, ...top(mask & ~(1 << pair) & ~(1 << second), 1));
  if (pair >= 0) return pack(1, pair, ...top(mask & ~(1 << pair), 3));
  return pack(0, ...top(mask, 5));
}
function top(mask, n) {
  const out = [];
  for (let r = 12; r >= 0 && out.length < n; r--) if ((mask >> r) & 1) out.push(r);
  return out;
}
function pack(kind, ...parts) {
  let value = kind;
  for (let i = 0; i < 5; i++) value = value * 16 + Number(parts[i] ?? 0);
  return value;
}
export const kind = value => Math.floor(value / 16 ** 5);
/** The five cards that count, the hand's name and how it reads. */
export function best(list) {
  const value = score(list);
  if (list.length < 5) return null;
  let five = null;
  const pick = (from, chosen) => {
    if (five) return;
    if (chosen.length === 5) {
      if (score(chosen) === value) five = [...chosen];
      return;
    }
    for (let i = from; i < list.length; i++) pick(i + 1, [...chosen, list[i]]);
  };
  pick(0, []);
  return { value, kind: kind(value), name: NAMES[kind(value)], five, label: label(value) };
}
export function label(value) {
  const k = kind(value),
    a = Math.floor(value / 16 ** 4) % 16,
    b = Math.floor(value / 16 ** 3) % 16,
    A = rankName(a),
    B = rankName(b);
  return k === 0
    ? `${A} 높은 카드`
    : k === 1
      ? `${A} 원페어`
      : k === 2
        ? `${josa(A, '과', '와')} ${B} 투페어`
        : k === 3
          ? `${A} 트리플`
          : k === 4
            ? `${A}까지 스트레이트`
            : k === 5
              ? `${A} 플러시`
              : k === 6
                ? `${A} 셋, ${B} 둘 풀하우스`
                : k === 7
                  ? `${A} 포카드`
                  : `${A} 스트레이트 플러시`;
}
/** Which cards of an unfinished hand (2 to 7 cards) already form something. */
export function forming(list) {
  if (list.length >= 5) {
    const b = best(list);
    return {
      label: b.label,
      kind: b.kind,
      cards:
        b.kind === 0
          ? b.five
              .slice(0)
              .sort((x, y) => y - x)
              .slice(0, 1)
          : b.kind < 4 || b.kind === 7
            ? b.five.filter(c => b.five.filter(d => d >> 2 === c >> 2).length > 1)
            : b.five,
    };
  }
  const pairs = list.filter(c => list.filter(d => d >> 2 === c >> 2).length > 1);
  const high = Math.max(...list.map(c => c >> 2));
  return pairs.length
    ? { label: `${rankName(pairs[0] >> 2)} 원페어`, kind: 1, cards: pairs }
    : { label: `${rankName(high)} 높은 카드`, kind: 0, cards: [list.find(c => c >> 2 === high)] };
}
