import { score, kind, shuffled, NAMES, rankName, SUIT_NAMES } from './cards.mjs';
const unseen = (...groups) => {
  const used = new Set(groups.flat()),
    out = [];
  for (let c = 0; c < 52; c++) if (!used.has(c)) out.push(c);
  return out;
};
/** Exact chances when both hands are open and at least three shared cards are out. */
export function exact(mine, theirs, board) {
  const rest = unseen(mine, theirs, board),
    need = 5 - board.length;
  let win = 0,
    tie = 0,
    total = 0;
  const see = full => {
    const a = score([...mine, ...full]),
      b = score([...theirs, ...full]);
    total++;
    if (a > b) win++;
    else if (a === b) tie++;
  };
  if (need === 0) see(board);
  else if (need === 1) for (const c of rest) see([...board, c]);
  else if (need === 2)
    for (let i = 0; i < rest.length; i++) for (let j = i + 1; j < rest.length; j++) see([...board, rest[i], rest[j]]);
  else throw new Error('exact() needs three shared cards');
  return { win: win / total, tie: tie / total, lose: 1 - (win + tie) / total, exact: true };
}
/** Estimate by dealing many times. Without `theirs` the other hand is any two cards. */
export function sampled(mine, theirs, board, rng, times = 3000) {
  let win = 0,
    tie = 0;
  const rest = unseen(mine, theirs || [], board),
    need = 5 - board.length,
    take = need + (theirs ? 0 : 2);
  for (let n = 0; n < times; n++) {
    for (let i = 0; i < take; i++) {
      const j = i + Math.floor(rng() * (rest.length - i));
      const t = rest[i];
      rest[i] = rest[j];
      rest[j] = t;
    }
    const full = [...board, ...rest.slice(0, need)],
      other = theirs || [rest[need], rest[need + 1]],
      a = score([...mine, ...full]),
      b = score([...other, ...full]);
    if (a > b) win++;
    else if (a === b) tie++;
  }
  return { win: win / times, tie: tie / times, lose: 1 - (win + tie) / times, exact: false };
}
export const chance = (mine, theirs, board, rng, times) =>
  theirs && board.length >= 3 ? exact(mine, theirs, board) : sampled(mine, theirs, board, rng, times);
/** A split gives back half, so it counts as half a win. */
export const share = o => o.win + o.tie / 2;
export const price = (toCall, pot) => toCall / (pot + toCall);
/** Every last card that makes `mine` win, with what it makes. Needs exactly four shared cards. */
export function outs(mine, theirs, board) {
  const wins = [],
    ties = [];
  for (const c of unseen(mine, theirs, board)) {
    const a = score([...mine, ...board, c]),
      b = score([...theirs, ...board, c]);
    if (a > b) wins.push({ card: c, kind: kind(a) });
    else if (a === b) ties.push(c);
  }
  return { wins, ties, unseen: 44 };
}
/** "하트 9장 → 플러시": the winning cards grouped the way a person counts them. */
export function explain(wins, most = 99) {
  const groups = new Map();
  for (const w of wins) {
    const byRank = w.kind !== 5 && w.kind !== 8,
      key = w.kind + (byRank ? 'r' + (w.card >> 2) : 's' + (w.card & 3));
    if (!groups.has(key))
      groups.set(key, { kind: w.kind, rank: byRank ? w.card >> 2 : -1, suit: byRank ? -1 : w.card & 3, n: 0 });
    groups.get(key).n++;
  }
  const list = [...groups.values()].sort((a, b) => b.n - a.n || b.kind - a.kind),
    rest = list.slice(most).reduce((n, g) => n + g.n, 0);
  return [
    ...list.slice(0, most).map(g => `${g.rank >= 0 ? rankName(g.rank) : SUIT_NAMES[g.suit]} ${g.n}장 → ${NAMES[g.kind]}`),
    ...(rest ? [`그 밖에 ${rest}장`] : []),
  ];
}
export { unseen, shuffled };
