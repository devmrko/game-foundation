/** The browser side of a named room (GameFoundation.Rooms): create or join by code, then follow the room's states.
 It comes back by itself when the line drops or the page is reloaded. No page elements and no game rules.
   const room=new RoomClient({path:'my-rooms',store:localStorage,key:'my-game-room',on:{joined,state,error,lost,ended}});
   room.create('민수');  room.join('1234','민수');  room.resume();  room.send({type:'act'});  room.leave();
 The name sent to the server is "<secret>|<name>": the secret, kept in this browser, is what gives a seat back to its owner. */
const QUIET = 6000,
  ALIVE = 5000,
  AGAIN = 2000,
  GIVE_UP = 10 * 60 * 1000;
export class RoomClient {
  constructor({
    path,
    store = null,
    key = 'room',
    on = {},
    open = null,
    now = () => Date.now(),
    later = (ms, fn) => setTimeout(fn, ms),
  }) {
    Object.assign(this, { store, key, on, now, later });
    this.open = open || (() => new WebSocket(`${location.protocol === 'https:' ? 'wss' : 'ws'}://${location.host}/${path}`));
    this.socket = null;
    this.inRoom = false;
    this.turn = 0;
    let kept = {};
    try {
      kept = JSON.parse(store?.getItem(key) || '{}') || {};
    } catch {}
    this.secret = /^[0-9a-f]{16}$/.test(kept.secret)
      ? kept.secret
      : [...crypto.getRandomValues(new Uint8Array(8))].map(b => b.toString(16).padStart(2, '0')).join('');
    this.name = typeof kept.name === 'string' ? kept.name : '';
    this.code = typeof kept.code === 'string' ? kept.code : '';
    this.at = +kept.at || 0;
  }
  /** A room this browser was in a short while ago. */
  get waiting() {
    return !!this.code && !this.inRoom && this.now() - this.at < GIVE_UP;
  }
  keep() {
    this.at = this.now();
    try {
      this.store?.setItem(this.key, JSON.stringify({ secret: this.secret, name: this.name, code: this.code, at: this.at }));
    } catch {}
  }
  create(name) {
    this.name = name;
    this.code = '';
    this.begin({ type: 'create' });
  }
  join(code, name) {
    this.name = name;
    this.begin({ type: 'join', code: String(code).trim().toUpperCase() });
  }
  resume() {
    this.begin({ type: 'join', code: this.code });
  }
  send(message) {
    if (this.socket?.readyState === 1 && this.inRoom && !this.lost) this.socket.send(JSON.stringify(message));
  }
  /** `last` is a message the game wants to send before going, such as giving up the seat. */
  leave(last = null) {
    if (last) this.send(last);
    this.send({ type: 'leave' });
    this.stop();
    this.code = '';
    this.keep();
  }
  stop() {
    this.turn++;
    this.inRoom = false;
    this.lost = false;
    const s = this.socket;
    this.socket = null;
    try {
      s?.close();
    } catch {}
  }
  begin(first) {
    this.stop();
    this.connect(first);
  }
  connect(first) {
    const turn = ++this.turn,
      socket = this.open(),
      old = this.socket;
    this.socket = socket;
    this.heard = this.now();
    try {
      old?.close();
    } catch {}
    const mine = () => turn === this.turn;
    socket.onopen = () => {
      if (mine()) socket.send(JSON.stringify({ ...first, name: `${this.secret}|${this.name}` }));
    };
    socket.onmessage = e => {
      if (!mine()) return;
      this.heard = this.now();
      let m;
      // Tells the room that this end is alive too. Not a timer: browsers slow those down in pages behind others.
      if (this.inRoom && this.heard - (this.told || 0) >= ALIVE) {
        this.told = this.heard;
        socket.send('{"type":"ping"}');
      }
      try {
        m = JSON.parse(e.data);
      } catch {
        return;
      }
      if (m.type === 'welcome') {
        this.code = m.code;
        this.inRoom = true;
        this.lost = false;
        this.keep();
        this.on.joined?.(m.code);
      } else if (m.type === 'state') {
        if (this.now() - this.at > 20000) this.keep();
        this.on.state?.(m);
      } else if (m.type === 'error') {
        if (this.inRoom && !this.lost) this.on.error?.(m.message);
        else this.fail(m.message);
      }
    };
    socket.onclose = () => {
      if (mine()) this.drop();
    };
    this.watch(turn);
  }
  /** The room sends something every second. Silence means a dead line even when the browser has not noticed. */
  watch(turn) {
    this.later(1000, () => {
      if (turn !== this.turn) return;
      if (this.now() - this.heard > QUIET) this.drop();
      else this.watch(turn);
    });
  }
  drop() {
    if (!this.inRoom) {
      this.stop();
      this.on.error?.('서버에 연결하지 못했습니다. 잠시 뒤 다시 시도해 주세요.');
      return;
    }
    const turn = ++this.turn;
    this.lostAt = this.lost ? this.lostAt : this.now();
    this.lost = true;
    this.on.lost?.();
    if (this.now() - this.lostAt > GIVE_UP) {
      this.fail('연결이 오래 끊겨 방에서 나왔습니다.');
      return;
    }
    this.later(AGAIN, () => {
      if (turn === this.turn) this.connect({ type: 'join', code: this.code });
    });
  }
  /** The room does not take this person (any more). */
  fail(message) {
    const was = this.inRoom;
    this.stop();
    this.code = '';
    this.keep();
    was ? this.on.ended?.(message) : this.on.error?.(message);
  }
}
