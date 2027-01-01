/** A friend room as one person sees it: keeps the last state of table-room.mjs, turns presses into messages and says what the
 room itself has to say (waiting, leaving, a dropped line). A game extends it with the table: it decides nothing about the game.
 `ui`: send(message), changed(), invite() → what to say about it, leave().
 A game gives: playButtons(), playGuide(), choose(id) and lobbyNote(). */
const button = (id, label, tone = 'plain') => ({ id, label, tone });

export class RoomView {
  constructor(ui, now = () => Date.now()) {
    Object.assign(this, { ui, now });
    this.s = null;
    this.raw = '';
    this.note = ''; // an answer from the room or about the invitation
    this.news = ''; // somebody left during this hand
    this.leaving = false; // asked whether to leave
    this.lost = false; // the line is down
    this.sent = ''; // the moment already answered
  }

  // ---- the line ----------------------------------------------------------------
  receive(s) {
    this.got = this.now();
    const { left, ...rest } = s,
      raw = JSON.stringify(rest),
      was = this.s,
      back = this.lost;
    // Somebody came in after the game: the table shows who is here now, not the seats of that game.
    if (s.phase === 'end' && s.people.some(p => !s.seats.some(q => q.name === p.name && !q.gone))) s = { ...s, phase: 'lobby' };
    this.news = this.whoLeft(was, s);
    this.s = s;
    this.lost = false;
    if (raw === this.raw && !back) return;
    this.raw = raw;
    if (!was || was.at !== s.at || was.phase !== s.phase) {
      this.note = '';
      this.sent = '';
      if (was && was.phase !== s.phase) this.leaving = false;
    }
    this.arrived(was, s);
    this.ui.changed();
  }
  /** A new state, before it is shown. */
  arrived() {}
  whoLeft(was, s) {
    if (!was?.seats || !s.seats || was.hand !== s.hand) return '';
    const gone = s.seats.filter((q, i) => q.gone && !was.seats[i]?.gone);
    return gone.length ? `${gone.map(q => q.name + ' 님').join(', ')}이 나갔습니다.` : this.news;
  }
  error(words) {
    this.note = words;
    this.sent = '';
    this.ui.changed();
  }
  /** What was sent last may have been lost with the line, so it can be chosen again; the room takes only one answer per turn. */
  drop() {
    if (this.lost) return;
    this.lost = true;
    this.sent = '';
    this.ui.changed();
  }
  /** Seconds left for this turn. */
  left() {
    return this.s?.left === undefined ? 0 : Math.max(0, this.s.left - (this.now() - this.got) / 1000);
  }

  // ---- who ---------------------------------------------------------------------
  /** Seats clockwise from mine, so everyone sees themselves in the same place. */
  order() {
    const { seats, you } = this.s;
    return seats.map((_, i) => (you + i) % seats.length);
  }
  name(i) {
    return i === this.s.you ? '나' : this.s.seats[i].name + ' 님';
  }
  get me() {
    return this.s.seats[this.s.you];
  }
  get mine() {
    return this.s.phase === 'play' && this.s.turn === this.s.you;
  }
  /** My turn, and not answered yet. */
  get asked() {
    return this.mine && this.sent !== this.s.at;
  }
  get present() {
    return this.s.people.filter(p => p.on).length;
  }

  // ---- input --------------------------------------------------------------------
  /** The button that leaves the table. In the middle of a game it asks first. */
  goHome() {
    if (this.s?.phase === 'play' && this.me.plays) this.leaving = true;
    else this.ui.leave();
  }
  press(id) {
    if (!this.buttons().some(b => b.id === id && !b.off)) return;
    if (id === 'leave') this.ui.leave();
    else if (id === 'stay') this.leaving = false;
    else if (id === 'invite') this.note = this.ui.invite();
    else if (id === 'start' || id === 'here') this.ui.send({ type: id });
    else if (id === 'next') this.ui.send({ type: 'next', at: this.s.at });
    else this.choose(id);
  }
  /** The answer to this turn. The buttons go until the room has replied. */
  act(fields) {
    this.note = '';
    this.sent = this.s.at;
    this.ui.send({ type: 'act', at: this.s.at, ...fields });
  }
  buttons() {
    const { s } = this;
    if (this.leaving) return [button('leave', '나가기'), button('stay', '계속하기', 'main')];
    if (!s || this.lost) return [];
    if (s.phase !== 'play') return this.waitingButtons();
    return this.me.away && this.me.plays ? [button('here', '계속하기', 'main')] : this.playButtons();
  }
  waitingButtons() {
    const { s } = this,
      enough = this.present > 1,
      start = { ...button('start', s.phase === 'end' ? '다시 하기' : '시작', enough ? 'main' : 'plain'), off: !enough };
    return [
      button('invite', '초대 주소 복사', enough ? 'plain' : 'main'),
      ...(s.host ? [start] : []),
    ];
  }

  // ---- words ----------------------------------------------------------------------
  guide() {
    if (this.leaving)
      return { tag: '방에서 나갈까요', text: '나가면 이번 게임의 내 칩은 없어지고, 게임이 끝날 때까지 다시 들어올 수 없습니다.' };
    if (this.lost) return { tag: '연결이 끊겼습니다', text: '다시 연결하고 있습니다. 내 자리는 2분 동안 남아 있습니다.' };
    return this.s.phase === 'lobby' ? this.lobbyGuide() : this.withNews(this.playGuide());
  }
  withNews(guide) {
    const before = words => words && `${this.news}\n${words}`;
    if (!this.news || this.s.phase !== 'play') return guide;
    return { ...guide, text: before(guide.text), ...(guide.short && { short: before(guide.short) }) };
  }
  lobbyGuide() {
    const { code, people, most, host } = this.s,
      call = this.note || (host ? `친구에게 방 코드를 알려 주세요. ${most}명까지 합니다.` : '');
    return { tag: `방 코드 ${code} · ${people.length}/${most}명`, text: [call, this.waitingFor(), this.lobbyNote()].filter(Boolean).join('\n') };
  }
  lobbyNote() {
    return '';
  }
  waitingFor() {
    const { host, hostName, phase } = this.s;
    if (this.present < 2) return '친구가 들어오면 시작할 수 있습니다.';
    if (!host) return `${hostName} 님이 시작할 때까지 기다리면 됩니다.`;
    return phase === 'end' ? '다시 하기를 누르면 새 게임을 합니다.' : `${this.present}명이 모였습니다. 다 모이면 시작하세요.`;
  }
  /** Those whose "next" everyone is waiting for. */
  waitingForNames() {
    const slow = this.s.seats.filter((q, i) => i !== this.s.you && q.plays && q.on && !q.away && !q.ready);
    return slow.length ? `${slow.map(q => q.name + ' 님').join(', ')}을 기다립니다.` : '잠시 뒤 이어서 합니다.';
  }
}
