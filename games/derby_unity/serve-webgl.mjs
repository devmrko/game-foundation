import http from "node:http";
import net from "node:net";
import fs from "node:fs";
import path from "node:path";
import { fileURLToPath } from "node:url";

const rootDir = path.resolve(path.dirname(fileURLToPath(import.meta.url)), "Builds", "WebGL");
const port = Number(process.env.PORT || 8090);

const mimeTypes = {
  ".html": "text/html; charset=utf-8",
  ".js": "application/javascript; charset=utf-8",
  ".wasm": "application/wasm",
  ".data": "application/octet-stream",
  ".css": "text/css; charset=utf-8",
  ".png": "image/png",
  ".ico": "image/x-icon",
  ".json": "application/json; charset=utf-8",
  ".ttf": "font/ttf"
};

function getHeaders(filePath) {
  const headers = { "Cache-Control": "no-cache", "X-Content-Type-Options": "nosniff" };
  let target = filePath;
  if (target.endsWith(".gz")) {
    headers["Content-Encoding"] = "gzip";
    target = target.slice(0, -3);
  } else if (target.endsWith(".br")) {
    headers["Content-Encoding"] = "br";
    target = target.slice(0, -3);
  }
  const ext = path.extname(target).toLowerCase();
  headers["Content-Type"] = mimeTypes[ext] || "application/octet-stream";
  return headers;
}

const server = http.createServer((req, res) => {
  const urlPath = decodeURIComponent((req.url || "/").split("?")[0]);
  const rel = urlPath === "/" ? "index.html" : urlPath.replace(/^\/+/, "");
  const fullPath = path.resolve(rootDir, rel);

  if (!fullPath.startsWith(rootDir)) {
    res.writeHead(403, { "Content-Type": "text/plain" });
    res.end("Forbidden");
    return;
  }

  fs.stat(fullPath, (err, stat) => {
    if (err || !stat.isFile()) {
      res.writeHead(404, { "Content-Type": "text/plain" });
      res.end("Not Found");
      return;
    }
    res.writeHead(200, getHeaders(fullPath));
    fs.createReadStream(fullPath).pipe(res);
  });
});

// Friend rooms: pass WebSocket upgrades for /derby-rooms to the local room server (ROOMS_PORT, default 5190),
// the way nginx does on the public site.
const roomsPort = Number(process.env.ROOMS_PORT || 5190);
server.on("upgrade", (req, socket, head) => {
  if (!(req.url || "").startsWith("/derby-rooms")) { socket.destroy(); return; }
  const upstream = net.connect(roomsPort, "127.0.0.1", () => {
    let raw = `${req.method} ${req.url} HTTP/1.1\r\n`;
    for (let i = 0; i < req.rawHeaders.length; i += 2) raw += `${req.rawHeaders[i]}: ${req.rawHeaders[i + 1]}\r\n`;
    upstream.write(raw + "\r\n");
    if (head && head.length) upstream.write(head);
    socket.pipe(upstream).pipe(socket);
  });
  upstream.on("error", () => socket.destroy());
  socket.on("error", () => upstream.destroy());
});

server.listen(port, "127.0.0.1", () => {
  console.log(`Serving WebGL build at http://127.0.0.1:${port}/ (root: ${rootDir})`);
});
