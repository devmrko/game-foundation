/** The part of a friend room that is the same for every card table: who is here, whose line dropped, who begins, the clock
 and the next hand. The room server runs it, so only the server knows the deck. A game extends TableRoom with its own rules.
 It has no clock of its own: times are seconds given by the server.
 A person is known by the key "<secret>|<name>". The secret stays between that browser and the server: with the name alone,
 anyone could take the seat of a friend whose line dropped and look at the cards.

 A game gives: `faces` and, when they differ, `limits` to the constructor, and these methods:
   begin()            sets `chips` for a new game
   dealHand()         puts a new hand in `t` for the seats with chips; `t.log` grows with every move
   get turn()         the seat to move, -1 when the hand is over
   answer(fields)     the move of the seat on turn; returns an error or ''
   pass()             the move the table makes for somebody who does not answer
   giveUp(seat)       that seat leaves the hand
   settled()          false when the hand goes on with new cards, such as after a tie; then also dealAgain()
   rest()             seconds to look at a finished hand
   look(seat)         what this seat may see of the hand; its `seats` are joined with the people's own fields
   order(p, type, fields)   other requests: an error or '', undefined when it does not know them */
export const LIMITS = { seats: 4, turn: 30, away: 2, dropped: 120, idle: 600, asleep: 8 };

/** The small seats on a phone hold four Korean letters or eight others. */
export function cleanName(name, room = 8) {
  let out = '';
  const plain = String(name ?? '')
    .replace(/[^가-힣ㄱ-ㅎㅏ-ㅣA-Za-z0-9 ]/g, '')
    .replace(/ +/g, ' ')
    .trim();
  for (const c of plain) {
    room -= c > 'z' ? 2 : 1;
    if (room < 0) break;
    out += c;
  }
  return out.trim();
}

export class TableRoom {
  constructor({ code, now, rng }, { faces, limits = {} }) {
    Object.assign(this, { code, rng, faces, limits: { ...LIMITS, ...limits } });
    this.version = 0; // grows with every change worth telling
    this.people = []; // in the room
    this.seats = []; // at the table in this game, also those who left
    this.chips = []; // by seat, before the hand that is being played
    this.phase = 'lobby'; // 'play', 'end'
    this.t = null;
    this.count = 0; // hands in this game
    this.serial = 0; // deals in this room
    this.until = 0; // when the turn or the rest ends
    this.last = now;
    this.empty = now;
    this.end = null;
    this.lost = []; // seats whose last chips went in this hand
    this.owed = {}; // lines of people who left, which are still to close
    this.asleep = 0;
  }

  // ---- people ---------------------------------------------------------------
  find(key) {
    return this.people.find(p => p.key === key);
  }
  host() {
    return this.people.find(p => p.lines) || this.people[0];
  }
  join(key, now) {
    const [secret, name] = String(key).split('|'),
      known = this.find(key);
    if (known) {
      known.lines++;
      known.dropped = 0;
      this.wake(known, now);
      this.version++;
      return '';
    }
    if (!/^[0-9a-f]{16,24}$/.test(secret)) return '페이지를 새로고침한 뒤 다시 들어와 주세요.';
    const wanted = cleanName(name);
    if (!wanted) return '이름을 한글, 영어, 숫자로 적어 주세요.';
    if (this.phase === 'play') return '게임을 하고 있는 방입니다. 이번 게임이 끝나면 들어올 수 있습니다.';
    if (this.people.length >= this.limits.seats) return `방이 꽉 찼습니다. ${this.limits.seats}명까지 할 수 있습니다.`;
    this.people.push({
      key,
      name: this.freeName(wanted),
      face: this.faces.find(f => !this.people.some(p => p.face === f)),
      lines: 1, // open windows
      away: false, // did not answer in time
      dropped: 0,
      gone: false,
      ready: false, // for the next hand
    });
    this.version++;
    return '';
  }
  freeName(wanted) {
    let name = wanted;
    for (let n = 2; this.people.some(p => p.name === name); n++) name = cleanName(wanted, 7) + n;
    return name;
  }
  /** Back at the table: a turn that is already running gets its full time again. */
  wake(p, now) {
    if (!p.away) return;
    p.away = false;
    if (this.phase === 'play' && this.seats[this.turn] === p) this.until = now + this.limits.turn;
  }
  /** A line closed. The same person may have another one open. A line from before that person quit says nothing about the new one. */
  leave(key, now) {
    if (this.owed[key]) {
      this.owed[key]--;
      return;
    }
    const p = this.find(key);
    if (!p || !p.lines) return;
    p.lines--;
    if (!p.lines) p.dropped = now;
    if (!this.people.some(x => x.lines)) this.empty = now;
    this.version++;
    this.goOnWhenReady(now);
  }
  quit(p, now) {
    this.people = this.people.filter(x => x !== p);
    p.gone = true;
    if (p.lines) this.owed[p.key] = (this.owed[p.key] || 0) + p.lines;
    p.lines = 0;
    this.version++;
    if (!this.people.some(x => x.lines)) this.empty = now;
    if (this.phase === 'play') this.quitHand(this.seats.indexOf(p), now);
  }
  quitHand(seat, now) {
    const over = this.turn < 0,
      moves = this.t.log.length,
      turn = this.turn;
    this.giveUp(seat);
    if (over) this.chips[seat] = 0;
    const left = this.seats.flatMap((_, s) => (this.plays(s) ? [s] : []));
    if (left.length < 2) this.finish(left.length ? left[0] : -1, 'left');
    else if (!over && (this.turn !== turn || this.t.log.length !== moves)) this.follow(now);
    else this.goOnWhenReady(now);
  }
  /** Still in this game. */
  plays(seat) {
    return !this.seats[seat].gone && this.chips[seat] > 0;
  }

  // ---- the game ---------------------------------------------------------------
  /** Everyone in the room plays, also someone whose line is down for a moment: skipped quickly until back. */
  start(now) {
    this.seats = [...this.people];
    for (const p of this.seats) p.away = !p.lines;
    this.asleep = 0;
    this.count = 0;
    this.end = null;
    this.t = null;
    this.begin();
    this.deal(now);
  }
  deal(now) {
    // Pages left open must not play on by themselves for ever.
    this.asleep = this.seats.every((p, s) => !this.plays(s) || p.away) ? this.asleep + 1 : 0;
    if (this.asleep > this.limits.asleep) return this.finish(-1, 'asleep');
    this.count++;
    this.phase = 'play';
    this.cards(now, () => this.dealHand());
  }
  cards(now, deal) {
    this.serial++;
    this.lost = [];
    for (const p of this.seats) p.ready = false;
    deal();
    this.follow(now);
  }
  /** Sets the clock for whoever is next, or settles the hand. */
  follow(now) {
    this.version++;
    if (this.turn >= 0) {
      const p = this.seats[this.turn];
      this.until = now + (p.away ? this.limits.away : this.limits.turn);
      return;
    }
    if (this.settled()) {
      const before = this.chips;
      this.chips = this.t.chips.map((c, s) => (this.seats[s].gone ? 0 : c));
      this.lost = this.chips.flatMap((c, s) => (!c && before[s] > 0 && !this.seats[s].gone ? [s] : []));
      const left = this.chips.flatMap((c, s) => (c ? [s] : []));
      if (left.length < 2) return this.finish(left.length ? left[0] : -1, 'won');
    }
    this.until = now + this.rest();
  }
  afterHand(now) {
    if (this.settled()) this.deal(now);
    else this.cards(now, () => this.dealAgain());
  }
  settled() {
    return true;
  }
  finish(winner, why) {
    this.phase = 'end';
    this.end = { winner, why };
    this.until = 0;
    this.version++;
  }
  skip(now) {
    this.seats[this.turn].away = true;
    this.pass();
    this.t.log.at(-1).auto = true;
    this.follow(now);
  }

  // ---- what people ask for ------------------------------------------------------
  command(key, type, fields, now) {
    const p = this.find(key);
    if (!p) return '방에 없는 사람입니다.';
    if (type === 'quit') {
      this.quit(p, now);
      return '';
    }
    if (type === 'start') return this.askStart(p, now);
    const other = this.order(p, type, fields);
    if (other !== undefined) return other;
    if (this.phase !== 'play') return '';
    if (type === 'here') {
      if (p.away) this.version++;
      this.wake(p, now);
      return '';
    }
    if (type === 'next') return this.askNext(p, fields, now);
    return type === 'act' ? this.askMove(p, fields, now) : '알 수 없는 요청입니다.';
  }
  order() {}
  askStart(p, now) {
    if (this.phase === 'play') return '';
    if (p !== this.host()) return `${this.host().name} 님이 시작할 수 있습니다.`;
    if (this.people.filter(x => x.lines).length < 2) return '두 명부터 시작할 수 있습니다.';
    this.start(now);
    return '';
  }
  askNext(p, fields, now) {
    if (this.turn >= 0 || fields.at !== this.at() || p.ready) return '';
    p.ready = true;
    this.version++;
    this.goOnWhenReady(now);
    return '';
  }
  /** The next hand begins early once everyone who is here has asked for it. */
  goOnWhenReady(now) {
    if (this.phase !== 'play' || this.turn >= 0) return;
    const here = this.seats.filter((p, s) => this.plays(s) && p.lines && !p.away);
    if (here.length && here.every(p => p.ready)) this.afterHand(now);
  }
  /** `at` names the moment the person was looking at: a late tap must not answer the next question. */
  askMove(p, fields, now) {
    if (this.turn < 0 || this.seats[this.turn] !== p) return '차례가 지나갔습니다.';
    if (fields.at !== this.at()) return '그 사이에 판이 바뀌었습니다. 다시 골라 주세요.';
    const error = this.answer(fields);
    if (error) return error;
    p.away = false;
    this.follow(now);
    return '';
  }
  at() {
    return `${this.serial}.${this.t ? this.t.log.length : 0}`;
  }
  tick(now) {
    const passed = Math.max(0, now - this.last);
    this.last = now;
    // Nobody is connected: the game waits as it is.
    if (!this.people.some(p => p.lines)) {
      this.until += passed;
      for (const p of this.people) p.dropped += passed;
      return;
    }
    for (const p of [...this.people]) if (!p.lines && now - p.dropped > this.limits.dropped) this.quit(p, now);
    if (this.phase !== 'play' || now < this.until) return;
    if (this.turn < 0) this.afterHand(now);
    else this.skip(now);
  }
  idle(now) {
    return !this.people.some(p => p.lines) && now - this.empty > (this.people.length ? this.limits.idle : 5);
  }

  // ---- what one person sees -------------------------------------------------------
  state(key, now) {
    const p = this.find(key),
      host = this.host(),
      seat = this.seats.indexOf(p);
    if (!p) return { type: 'state', code: this.code, phase: 'gone' };
    const base = {
      type: 'state',
      code: this.code,
      phase: seat >= 0 ? this.phase : 'lobby',
      host: p === host,
      hostName: host.name,
      most: this.limits.seats,
      people: this.people.map(x => ({ name: x.name, face: x.face, on: x.lines > 0, me: x === p })),
      ...this.settings(),
    };
    if (base.phase === 'lobby') return base;
    const { seats, ...hand } = this.look(seat);
    return {
      ...base,
      you: seat,
      hand: this.serial,
      count: this.count,
      at: this.at(),
      left: this.phase === 'play' ? Math.max(0, this.until - now) : 0,
      turn: this.end ? -1 : this.turn,
      ...hand,
      seats: this.seats.map(({ name, face, lines, away, gone, ready }, s) => ({
        name,
        face,
        on: lines > 0,
        away,
        gone,
        ready,
        plays: this.plays(s),
        ...seats[s],
      })),
      lost: this.lost,
      end: this.end,
    };
  }
  /** What the host has chosen for this room. */
  settings() {
    return {};
  }
}
