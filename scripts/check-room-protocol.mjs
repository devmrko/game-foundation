// Real WebSocket API clients, not browser/UI automation. No external services.
import assert from 'node:assert/strict';
function client() {
  const socket = new WebSocket('ws://127.0.0.1:8878/rooms');
  const messages = [];
  socket.addEventListener('message', event => messages.push(JSON.parse(event.data)));
  return {
    socket,
    send: value => socket.send(JSON.stringify(value)),
    async wait(predicate) {
      const end = Date.now() + 6000;
      while (Date.now() < end) {
        const index = messages.findIndex(predicate);
        if (index !== -1) return messages.splice(index, 1)[0];
        await new Promise(resolve => setTimeout(resolve, 10));
      }
      throw new Error('Protocol response timeout');
    },
    async open() {
      if (socket.readyState === WebSocket.OPEN) return;
      await new Promise((resolve, reject) => {
        const timer = setTimeout(() => reject(new Error('WebSocket connection timeout')), 6000);
        socket.addEventListener(
          'open',
          () => {
            clearTimeout(timer);
            resolve();
          },
          { once: true },
        );
        socket.addEventListener(
          'error',
          () => {
            clearTimeout(timer);
            reject(new Error('WebSocket connection failed'));
          },
          { once: true },
        );
      });
    },
  };
}
const a = client(),
  b = client(),
  c = client();
try {
  await Promise.all([a.open(), b.open(), c.open()]);
  a.send({ type: 'create' });
  const host = await a.wait(value => value.type === 'welcome');
  b.send({ type: 'join', code: host.code });
  assert.equal((await b.wait(value => value.type === 'welcome')).seat, 'white');
  a.send({ type: 'ready' });
  b.send({ type: 'ready' });
  await a.wait(value => value.type === 'state' && value.phase === 'playing');
  b.send({ type: 'leave' });
  await b.wait(value => value.type === 'left');
  const left = await a.wait(value => value.type === 'state' && value.phase === 'abandoned');
  assert.equal(left.players.white, undefined);
  b.socket.close();
  c.send({ type: 'join', code: host.code });
  assert.equal((await c.wait(value => value.type === 'welcome')).seat, 'white');
  a.send({ type: 'leave' });
  c.send({ type: 'leave' });
  await Promise.all([a.wait(value => value.type === 'left'), c.wait(value => value.type === 'left')]);
  console.log('Real WebSocket: ready → play → leave acknowledgement → seat release → same-room rejoin passed.');
} finally {
  a.socket.close();
  b.socket.close();
  c.socket.close();
}
