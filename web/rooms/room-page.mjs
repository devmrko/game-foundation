import { RoomClient } from './room-client.mjs';
import { cleanName } from './table-room.mjs';
/** Friend rooms in the page: the form for a name and a room code (real page inputs, so phones show their own keyboard),
 the invitation link, and the way back into a room after a reload.
   new RoomPage({ game, path: 'my-rooms', key: 'my-game-room', view: ui => new MyRoomView(ui) })
 `game`: changed(), enterFriends(view), leaveFriends(). `view` makes what room-view.mjs describes. */
const STYLE = `
#friend-room{border:2px solid #3c7a66;border-radius:14px;background:#0d3d31;color:#eef5f1;font:16px/1.5 system-ui,sans-serif;width:min(340px,calc(100vw - 32px));box-sizing:border-box;padding:18px;max-height:calc(100dvh - 24px);overflow:auto}
#friend-room::backdrop{background:#0009}
#friend-room h2{margin:0 0 12px;font-size:20px}
#friend-room label{display:block;margin:0 0 4px;font-size:14px;color:#a9c6ba}
#friend-room input{width:100%;box-sizing:border-box;font:inherit;font-size:18px;padding:10px 12px;border-radius:9px;border:2px solid #c9c2b0;background:#fff;color:#20180a}
#friend-room button{font:inherit;font-weight:600;min-height:48px;border-radius:9px;border:2px solid #c9c2b0;background:#f7f3e6;color:#20180a;width:100%;cursor:pointer}
#friend-room button.main{background:#f2b632;border-color:#ffe09a}
#friend-room button.quiet{background:none;color:#eef5f1;border-color:#3c7a66}
#friend-room button:disabled{opacity:.5}
#friend-room .row{display:flex;gap:8px;margin:0 0 14px}
#friend-room .row button{width:auto;flex:0 0 96px}
#friend-room form{margin:14px 0}
#friend-room [role=alert]{min-height:24px;color:#ffd98a;margin:8px 0}
@media(max-height:460px){
#friend-room{width:min(520px,calc(100vw - 32px));padding:10px 16px}
#friend-room h2{margin:0 0 4px;font-size:17px}
#friend-room input{padding:5px 10px}
#friend-room button{min-height:40px}
#friend-room form{margin:6px 0}
#friend-room .row{margin:0}
#friend-room [role=alert]{margin:3px 0}
}`;
const FORM = `<h2>친구 방</h2>
<label for="fr-name">내 이름 (한글 4글자까지)</label><input id="fr-name" maxlength="12" autocomplete="nickname">
<form id="fr-join"><label for="fr-code">방 코드가 있으면</label><div class="row">
<input id="fr-code" inputmode="numeric" pattern="[0-9]*" maxlength="4" autocomplete="off" placeholder="숫자 4개"><button id="fr-go">들어가기</button></div></form>
<button id="fr-new" type="button">새 방 만들기</button><div role="alert" id="fr-say"></div><button id="fr-close" type="button" class="quiet">닫기</button>`;
const STALE = 3000;
const digits = text => text.replace(/\D/g, '').slice(0, 4);

export class RoomPage {
  constructor({ game, path, key, view }) {
    Object.assign(this, { game, makeView: view });
    this.friends = null;
    let store = null;
    try {
      store = localStorage;
    } catch {}
    this.room = new RoomClient({
      path,
      store,
      key,
      on: {
        joined: () => this.busy('들어가고 있습니다.'),
        state: s => this.receive(s),
        error: words => (this.friends && this.room.inRoom ? this.friends.error(words) : this.open('', words)),
        lost: () => this.friends?.drop(),
        ended: words => {
          this.goHome();
          this.open('', words);
        },
      },
    });
    // A page that comes back to the front finds out at once whether its line is still alive.
    document.addEventListener('visibilitychange', () => {
      const r = this.room;
      if (!document.hidden && r.inRoom && !r.lost && r.now() - r.heard > STALE) r.drop();
    });
    // A page that goes away may be kept asleep by the browser with its line open; the friends should see at once that it is gone.
    window.addEventListener('pagehide', () => this.room.socket?.close());
    this.followLink();
  }
  followLink() {
    const code = digits(new URLSearchParams(location.search).get('room') || '');
    if (!code) return;
    if (code === this.room.code && this.room.waiting) this.room.resume();
    else this.open(code);
  }
  /** A room this browser was in a short while ago. */
  get waiting() {
    return this.room.waiting;
  }
  /** The button on the first screen: straight back into that room, otherwise the form. */
  press() {
    if (this.waiting) this.room.resume();
    else this.open();
  }

  // ---- in the room --------------------------------------------------------------
  receive(s) {
    if (s.phase === 'gone') return this.room.fail('다른 창에서 방을 나갔습니다.');
    if (this.friends) return this.friends.receive(s);
    this.friends = this.makeView({
      send: message => this.room.send(message),
      changed: () => this.game.changed(),
      invite: () => this.invite(),
      leave: () => this.leave(),
    });
    this.friends.receive(s);
    this.form?.close();
    this.game.enterFriends(this.friends);
    this.cleanAddress();
  }
  leave() {
    this.room.leave({ type: 'quit' });
    this.goHome();
  }
  goHome() {
    this.friends = null;
    this.game.leaveFriends();
  }
  cleanAddress() {
    const address = new URL(location.href);
    if (!address.searchParams.has('room')) return;
    address.searchParams.delete('room');
    history.replaceState(null, '', address);
  }
  invite() {
    const link = `${location.origin}${location.pathname}?room=${this.room.code}`,
      byHand = `이 주소를 친구에게 보내세요: ${link}`,
      { friends } = this;
    if (!navigator.clipboard) return byHand;
    navigator.clipboard.writeText(link).catch(() => friends.error(byHand));
    return '초대 주소를 복사했습니다. 친구에게 보내세요.';
  }

  // ---- the form -------------------------------------------------------------------
  build() {
    document.head.append(Object.assign(document.createElement('style'), { textContent: STYLE }));
    this.form = Object.assign(document.createElement('dialog'), { id: 'friend-room', innerHTML: FORM });
    document.body.append(this.form);
    this.$ = id => this.form.querySelector('#fr-' + id);
    this.$('name').value = this.room.name;
    this.$('code').addEventListener('input', () => {
      this.$('code').value = digits(this.$('code').value);
      this.paint();
    });
    this.$('new').onclick = () => this.create();
    this.$('join').onsubmit = e => {
      e.preventDefault();
      this.join();
    };
    this.$('close').onclick = () => this.form.close();
    this.form.addEventListener('close', () => {
      if (!this.friends) this.room.stop();
      document.querySelector('canvas')?.focus();
    });
    // The game listens to keys too; what is typed here is not for it.
    for (const kind of ['keydown', 'keyup', 'keypress']) this.form.addEventListener(kind, e => e.stopPropagation());
  }
  /** The name as the room will show it, or '' after asking for one. */
  typedName() {
    const name = cleanName(this.$('name').value);
    this.$('name').value = name;
    if (!name) this.ask('name', '이름을 한글, 영어, 숫자로 적어 주세요.');
    return name;
  }
  create() {
    const name = this.typedName();
    if (!name) return;
    this.busy('방을 만들고 있습니다.');
    this.room.create(name);
  }
  join() {
    const name = this.typedName(),
      code = this.$('code').value;
    if (!name) return;
    if (code.length !== 4) return this.ask('code', '친구가 알려 준 숫자 4개를 적어 주세요.');
    this.busy('방을 찾고 있습니다.');
    this.room.join(code, name);
  }
  open(code = '', words = '') {
    if (!this.form) this.build();
    if (code) this.$('code').value = code;
    this.enable(true);
    this.say(words);
    this.paint();
    if (!this.form.open) this.form.showModal();
  }
  /** The button to press next stands out. */
  paint() {
    const complete = this.$('code').value.length === 4;
    this.$('go').className = complete ? 'main' : '';
    this.$('new').className = complete ? '' : 'main';
  }
  ask(field, words) {
    this.say(words);
    this.$(field).focus();
  }
  say(words) {
    this.$('say').textContent = words;
  }
  busy(words) {
    if (!this.form) return;
    this.say(words);
    this.enable(false);
  }
  enable(on) {
    for (const id of ['new', 'go']) this.$(id).disabled = !on;
  }
}
