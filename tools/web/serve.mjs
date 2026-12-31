// Shows a built web game on this computer the way the public site does.
//   node serve.mjs <built folder> [port] [rooms-path=room server port ...]
// Write the rooms path without a leading slash: Git Bash on Windows turns /my-rooms into a file path.
// WebSocket lines under a rooms path go to the local room server, so a friend game can be tried before it is published.
// DROP=<file name>:<times> cuts the first answers for that file short, to see whether the page recovers.
import http from 'node:http';
import net from 'node:net';
import fs from 'node:fs';
import path from 'node:path';

const [folder, port = process.env.PORT || '8088', ...routes] = process.argv.slice(2);
if (!folder || !fs.existsSync(folder)) {
  console.error('usage: node serve.mjs <built folder> [port] [rooms-path=port ...]');
  process.exit(1);
}
const root = path.resolve(folder),
  rooms = routes.map(r => r.split('='));
const wrong = routes.find(r => !/^[\w-]+(\/[\w-]+)*=\d+$/.test(r));
if (wrong) {
  console.error(`write it as my-rooms=5190, not ${wrong}`);
  process.exit(1);
}
const [dropFile, dropTimes] = (process.env.DROP || ':0').split(':');
let drops = +dropTimes;
const TYPES = {
  '.html': 'text/html; charset=utf-8',
  '.js': 'application/javascript; charset=utf-8',
  '.mjs': 'application/javascript; charset=utf-8',
  '.css': 'text/css; charset=utf-8',
  '.json': 'application/json; charset=utf-8',
  '.txt': 'text/plain; charset=utf-8',
  '.wasm': 'application/wasm',
  '.png': 'image/png',
  '.jpg': 'image/jpeg',
  '.svg': 'image/svg+xml',
  '.ico': 'image/x-icon',
  '.ttf': 'font/ttf',
  '.ogg': 'audio/ogg',
  '.mp3': 'audio/mpeg',
};
const PACKED = { '.gz': 'gzip', '.br': 'br' }; // a page that asks for name.gz itself (Unity) gets it marked as compressed

const server = http.createServer((ask, answer) => {
  let name;
  try {
    name = decodeURIComponent(ask.url.split('?')[0]);
  } catch {
    answer.writeHead(400);
    return answer.end();
  }
  const file = path.join(root, name.endsWith('/') ? name + 'index.html' : name);
  if (!file.startsWith(root + path.sep) || !fs.existsSync(file) || !fs.statSync(file).isFile()) {
    answer.writeHead(404);
    return answer.end('Not Found');
  }
  const packed = PACKED[path.extname(file)],
    kind = path.extname(packed ? file.slice(0, -3) : file).toLowerCase();
  const size = fs.statSync(file).size;
  answer.writeHead(200, {
    'Content-Type': TYPES[kind] || 'application/octet-stream',
    'Content-Length': size,
    'Cache-Control': 'no-cache',
    'X-Content-Type-Options': 'nosniff',
    ...(packed && { 'Content-Encoding': packed }),
  });
  if (dropFile && path.basename(file) === dropFile && drops-- > 0) {
    answer.write(fs.readFileSync(file).subarray(0, size >> 1), () => ask.socket.destroy());
    return;
  }
  fs.createReadStream(file).pipe(answer);
});
server.on('upgrade', (ask, line, head) => {
  const room = rooms.find(([prefix]) => ask.url.startsWith(`/${prefix}`));
  if (!room) return line.destroy();
  const up = net.connect(+room[1], '127.0.0.1', () => {
    let raw = `${ask.method} ${ask.url} HTTP/1.1\r\n`;
    for (let i = 0; i < ask.rawHeaders.length; i += 2) raw += `${ask.rawHeaders[i]}: ${ask.rawHeaders[i + 1]}\r\n`;
    up.write(raw + '\r\n');
    up.write(head);
    line.pipe(up).pipe(line);
  });
  up.on('error', () => line.destroy());
  line.on('error', () => up.destroy());
});
server.listen(+port, '127.0.0.1', () => console.log(`http://127.0.0.1:${port}/  (${root})`));
