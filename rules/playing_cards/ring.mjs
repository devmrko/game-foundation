import { best, shuffled } from './cards.mjs';
/** One hand of no-limit hold'em for two or more seats. No screen, no timing, no advice, so a server can run it too.
 Seats with no chips are out. Seats act in order of their number. */
export class Ring {
  constructor(rng, { chips, dealer = 0, small = 1, big = 2, deck = null }) {
    const n = chips.length;
    this.n = n;
    this.chips = [...chips];
    this.dealer = dealer;
    this.small = small;
    this.big = big;
    this.deck = deck ? [...deck] : shuffled(rng);
    this.out = chips.map(c => c <= 0);
    this.folded = [...this.out];
    this.bets = Array(n).fill(0);
    this.paid = Array(n).fill(0);
    this.seen = Array(n).fill(-1); // the bet each seat last answered, -1 before it acts
    this.board = [];
    this.street = 0;
    this.pot = 0;
    this.log = [];
    this.over = null;
    this.hands = Array(n).fill(null);
    this.lastRaise = big;
    this.high = big;
    this.raises = []; // of this street: what each raised to, and the smallest raise before it
    if (this.out[dealer] || this.live().length < 2) throw new Error('a hand needs a dealer and an opponent with chips');
    let next = 0;
    this.hole = chips.map((_, s) => (this.out[s] ? [] : [this.deck[next++], this.deck[next++]]));
    this.next = next;
    // With two players the dealer pays the small blind and acts first before the shared cards.
    this.smallSeat = this.live().length === 2 ? dealer : this.after(dealer);
    this.bigSeat = this.after(this.smallSeat);
    this.put(this.smallSeat, small);
    this.put(this.bigSeat, big);
    this.pass(this.bigSeat);
  }
  live() {
    return [...Array(this.n).keys()].filter(s => !this.folded[s]);
  }
  after(seat, ok = s => !this.folded[s]) {
    for (let i = 1; i <= this.n; i++) {
      const s = (seat + i) % this.n;
      if (ok(s)) return s;
    }
    return -1;
  }
  put(seat, amount) {
    const n = Math.min(amount, this.chips[seat]);
    this.chips[seat] -= n;
    this.bets[seat] += n;
    this.paid[seat] += n;
    this.pot += n;
    return n;
  }
  /** The most any other seat still in could have in front of it on this street. */
  rival(seat) {
    return Math.max(
      0,
      ...this.live()
        .filter(s => s !== seat)
        .map(s => this.bets[s] + this.chips[s]),
    );
  }
  toCall(seat = this.turn) {
    return Math.min(Math.max(0, Math.min(this.high, this.rival(seat)) - this.bets[seat]), this.chips[seat]);
  }
  /** The totals this seat may raise its street bet to: [smallest, largest], or null. */
  raiseRange(seat = this.turn) {
    if (this.over) return null;
    const most = Math.min(this.bets[seat] + this.chips[seat], this.rival(seat));
    // A raise smaller than the last one does not let seats that already answered raise again.
    if (most <= this.high || (this.seen[seat] >= 0 && this.high - this.seen[seat] < this.lastRaise)) return null;
    return [Math.min(most, this.high + this.lastRaise), most];
  }
  needs(seat) {
    return (
      !this.folded[seat] &&
      this.chips[seat] > 0 &&
      (this.toCall(seat) > 0 || (this.seen[seat] < 0 && this.live().some(s => s !== seat && this.chips[s] > 0)))
    );
  }
  /** action: fold | call (also a check) | raise with `to`, the seat's whole bet on this street. */
  act(action, to = 0) {
    if (this.over) return '이미 끝난 판입니다.';
    const seat = this.turn,
      call = this.toCall();
    if (action === 'fold') {
      if (!call) return '낼 칩이 없으면 접지 않아도 됩니다.';
      this.log.push({ seat, street: this.street, action: 'fold', amount: 0 });
      this.folded[seat] = true;
    } else if (action === 'call') {
      this.put(seat, call);
      this.log.push({ seat, street: this.street, action: call ? 'call' : 'check', amount: call, all: this.chips[seat] === 0 });
    } else if (action === 'raise') {
      const range = this.raiseRange();
      if (!range) return '더 올릴 수 없습니다.';
      if (!Number.isInteger(to) || to < range[0] || to > range[1])
        return `올릴 수 있는 수는 ${range[0]}부터 ${range[1]}까지입니다.`;
      const bet = this.high > 0,
        amount = this.put(seat, to - this.bets[seat]);
      this.raises.push({ to, before: this.lastRaise });
      this.lastRaise = Math.max(this.lastRaise, to - this.high);
      this.high = to;
      this.log.push({ seat, street: this.street, action: bet ? 'raise' : 'bet', amount, to, all: this.chips[seat] === 0 });
    } else return '알 수 없는 행동입니다.';
    this.seen[seat] = this.high;
    this.pass(seat);
    return '';
  }
  /** Someone goes away for good, also out of turn or all in: the hand is folded. What nobody has matched goes back first. */
  leave(seat) {
    if (this.over || this.folded[seat]) return;
    this.folded[seat] = true;
    const rest = this.live(),
      top = Math.max(...rest.map(s => this.bets[s])),
      extra = this.bets[seat] - top;
    if (extra > 0) {
      this.chips[seat] += extra;
      this.bets[seat] -= extra;
      this.paid[seat] -= extra;
      this.pot -= extra;
      this.high = top;
      while (this.raises.at(-1)?.to > top) this.lastRaise = this.raises.pop().before;
    }
    this.log.push({ seat, street: this.street, action: 'fold', amount: 0 });
    if (this.turn === seat || rest.length === 1) this.pass(seat);
    else if (!this.needs(this.turn)) this.pass(this.turn);
  }
  pass(seat) {
    if (this.live().length === 1) {
      this.back();
      this.finish('fold');
      return;
    }
    const next = this.after(seat, s => this.needs(s));
    if (next >= 0) {
      this.turn = next;
      return;
    }
    this.back();
    const open = () => this.live().filter(s => this.chips[s] > 0).length > 1;
    do {
      if (this.street === 3) {
        for (const s of this.live()) this.hands[s] = best([...this.hole[s], ...this.board]);
        this.finish('showdown');
        return;
      }
      this.street++;
      this.bets.fill(0);
      this.seen.fill(-1);
      this.high = 0;
      this.lastRaise = this.big;
      this.raises = [];
      for (let i = this.street === 1 ? 3 : 1; i; i--) this.board.push(this.deck[this.next++]);
    } while (!open());
    this.turn = this.after(this.dealer, s => this.needs(s));
  }
  /** Chips nobody matched go back to the one who bet them. */
  back() {
    const order = [...this.bets].sort((a, b) => b - a),
      extra = order[0] - order[1];
    if (extra > 0) {
      const s = this.bets.indexOf(order[0]);
      this.chips[s] += extra;
      this.bets[s] -= extra;
      this.paid[s] -= extra;
      this.pot -= extra;
    }
  }
  /** Splits what everyone paid into the main pot and side pots: a seat can win from each other seat only as much as it paid itself. */
  pots() {
    const live = this.live(),
      levels = [...new Set(live.map(s => this.paid[s]))].sort((a, b) => a - b),
      out = [];
    let low = 0;
    // Chips above the last level belong to seats that left after paying more than anyone still in.
    for (const level of levels) {
      const cap = level === levels.at(-1) ? Infinity : level,
        amount = this.paid.reduce((sum, p) => sum + Math.max(0, Math.min(p, cap) - low), 0);
      if (amount) out.push({ amount, seats: live.filter(s => this.paid[s] >= level) });
      low = level;
    }
    return out;
  }
  finish(why) {
    const pots = this.pots(),
      won = Array(this.n).fill(0),
      total = this.pot;
    for (const pot of pots) {
      const top = why === 'fold' ? 0 : Math.max(...pot.seats.map(s => this.hands[s].value));
      pot.winners = why === 'fold' ? [...pot.seats] : pot.seats.filter(s => this.hands[s].value === top);
      const each = Math.floor(pot.amount / pot.winners.length);
      let odd = pot.amount - each * pot.winners.length;
      for (let i = 1; i <= this.n; i++) {
        const s = (this.dealer + i) % this.n;
        if (pot.winners.includes(s)) {
          won[s] += each + (odd-- > 0 ? 1 : 0);
        }
      } // odd chips go to the first winners after the dealer
    }
    for (let s = 0; s < this.n; s++) this.chips[s] += won[s];
    this.over = { why, pots, won, paid: [...this.paid], pot: total };
    this.pot = 0;
    this.bets.fill(0);
    this.turn = -1;
  }
}
