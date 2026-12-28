"""HTTP front desk for the drawing tools: other computers send a request, wait and download the files.

    python tools/draw_server/server.py [--port 8320]

Listens on this computer only; Tailscale forwards the port to the owner's other devices (README.md).
Every request needs a bearer token. One job runs at a time because there is one graphics card.
"""

import argparse
import datetime
import hmac
import json
import os
import re
import secrets
import subprocess
import sys
import threading
import urllib.parse
import urllib.request
from http.server import BaseHTTPRequestHandler, ThreadingHTTPServer

import kinds

sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "character"))
from comfy import comfy_root  # noqa: E402

ROOT = os.path.dirname(kinds.TOOLS)
JOB_ID = re.compile(r"^[0-9]{8}-[0-9]{6}-[0-9a-f]{8}$")
FILE_NAME = re.compile(r"^[A-Za-z0-9][A-Za-z0-9._-]{0,119}$")
TOKEN_LINE = re.compile(r"^([a-z0-9][a-z0-9-]{0,39})=([A-Za-z0-9_-]{32,})$")
TYPES = {".png": "image/png", ".glb": "model/gltf-binary", ".json": "application/json; charset=utf-8"}
MAX_JSON, MAX_UPLOAD, MAX_WAITING = 256 * 1024, 64 * 1024 * 1024, 20


def now():
    return datetime.datetime.now().astimezone().isoformat(timespec="seconds")


def new_id():
    return datetime.datetime.now().strftime("%Y%m%d-%H%M%S-") + secrets.token_hex(4)


def load_tokens(path):
    """label=token lines. A first run writes one token so the server never starts without a key."""
    if not os.path.exists(path):
        os.makedirs(os.path.dirname(path), exist_ok=True)
        with open(path, "w", encoding="ascii") as handle:
            handle.write("default=%s\n" % secrets.token_urlsafe(32))
        print("비밀 키를 만들었습니다: " + path, flush=True)
    tokens = {}
    with open(path, encoding="ascii") as handle:
        for line in filter(None, (l.strip() for l in handle)):
            match = TOKEN_LINE.match(line)
            if not match:
                raise SystemExit("키 파일에는 이름=32자 이상의 키를 한 줄씩 적습니다: " + path)
            tokens[match.group(2)] = match.group(1)
    if not tokens:
        raise SystemExit("키 파일이 비어 있습니다: " + path)
    return tokens


class Desk:
    """Jobs on disk plus one worker. States: QUEUED, RUNNING, DONE, FAILED."""

    def __init__(self, data, settings):
        self.jobs_dir, self.uploads_dir = os.path.join(data, "jobs"), os.path.join(data, "uploads")
        for folder in (self.jobs_dir, self.uploads_dir):
            os.makedirs(folder, exist_ok=True)
        self.settings = settings
        self.changed = threading.Condition()
        self.waiting, self.running = [], None
        for job_id in sorted(filter(JOB_ID.match, os.listdir(self.jobs_dir))):
            job = self.read(job_id)
            if job and job["status"] == "QUEUED":
                self.waiting.append(job_id)
            elif job and job["status"] == "RUNNING":
                self.write(dict(job, status="FAILED", finished=now(), error="작업 중에 서버가 꺼졌습니다. 다시 요청합니다."))

    def folder(self, job_id):
        return os.path.join(self.jobs_dir, job_id)

    def read(self, job_id):
        try:
            # Windows refuses to replace a file while someone reads it, so reading and writing take turns.
            with self.changed, open(os.path.join(self.folder(job_id), "job.json"), encoding="utf-8") as handle:
                return json.load(handle)
        except (OSError, ValueError):
            return None

    def write(self, job):
        path = os.path.join(self.folder(job["id"]), "job.json")
        with self.changed:
            with open(path + ".new", "w", encoding="utf-8") as handle:
                json.dump(job, handle, ensure_ascii=False, indent=1)
            os.replace(path + ".new", path)

    def files(self, job_id):
        out = os.path.join(self.folder(job_id), "out")
        return sorted(n for n in os.listdir(out) if FILE_NAME.match(n) and os.path.isfile(os.path.join(out, n))) \
            if os.path.isdir(out) else []

    def job_file(self, job_id, name):
        return os.path.join(self.folder(job_id), "out", name) if JOB_ID.match(job_id) and name in self.files(job_id) else None

    def find_file(self, ref):
        """Path of "upload:ID" or "job:ID/name"; None when it does not exist."""
        source, _, rest = ref.partition(":")
        if source == "job":
            return self.job_file(*rest.split("/", 1)) if rest.count("/") == 1 else None
        if source == "upload" and JOB_ID.match(rest):
            for suffix in (".png", ".glb"):
                path = os.path.join(self.uploads_dir, rest + suffix)
                if os.path.exists(path):
                    return path
        return None

    def steps(self, job_id, request):
        kind = request.get("kind", "image")
        kinds.need(isinstance(kind, str) and kind in kinds.KINDS, "kind는 %s 중 하나여야 합니다." % ", ".join(kinds.KINDS))
        job = kinds.Job(self.folder(job_id), self.settings, self.find_file)
        for folder in (job.inputs, job.out, job.work):
            os.makedirs(folder, exist_ok=True)
        return kinds.KINDS[kind](job, request)

    def submit(self, request, who):
        kinds.need(isinstance(request, dict), "요청은 JSON 객체여야 합니다.")
        with self.changed:
            kinds.need(len(self.waiting) < MAX_WAITING, "대기 중인 작업이 많습니다. 나중에 다시 요청합니다.")
        job_id = new_id()
        os.makedirs(self.folder(job_id))
        try:
            total = len(self.steps(job_id, request))
        except Exception as error:
            self.write({"id": job_id, "status": "FAILED", "kind": str(request.get("kind", "image"))[:40], "by": who, "created": now(),
                        "finished": now(), "error": str(error), "request": None})
            raise
        self.write({"id": job_id, "status": "QUEUED", "kind": request.get("kind", "image"), "by": who, "created": now(),
                    "steps": total, "request": request})
        with self.changed:
            self.waiting.append(job_id)
            self.changed.notify()
        return self.view(job_id)

    def view(self, job_id):
        job = self.read(job_id)
        if not job:
            return None
        shown = {k: v for k, v in job.items() if k != "request"}
        with self.changed:
            if job_id in self.waiting:
                shown["ahead"] = self.waiting.index(job_id) + (1 if self.running else 0)
        if job["status"] in ("DONE", "FAILED"):
            shown["files"] = [{"name": n, "bytes": os.path.getsize(self.job_file(job_id, n)),
                               "url": "/v1/jobs/%s/files/%s" % (job_id, n)} for n in self.files(job_id)]
        return shown

    def recent(self, count=20):
        names = sorted(filter(JOB_ID.match, os.listdir(self.jobs_dir)), reverse=True)[:count]
        return [{k: j.get(k) for k in ("id", "kind", "status", "by", "created")} for j in map(self.read, names) if j]

    def work_forever(self):
        while True:
            with self.changed:
                while not self.waiting:
                    self.changed.wait()
                job_id = self.waiting.pop(0)
                self.running = job_id
            try:
                self.run(job_id)
            except Exception as error:  # one broken job must not stop the ones behind it
                print("작업 오류 %s: %r" % (job_id, error), file=sys.stderr, flush=True)
            finally:
                with self.changed:
                    self.running = None

    def run(self, job_id):
        job = dict(self.read(job_id), status="RUNNING", started=now())
        log_path = os.path.join(self.folder(job_id), "log.txt")
        env = dict(os.environ, PYTHONIOENCODING="utf-8", PYTHONUTF8="1")
        try:
            for number, (label, command, seconds) in enumerate(self.steps(job_id, job["request"]), 1):
                job.update(step=number, doing=label)
                self.write(job)
                command = command() if callable(command) else command
                with open(log_path, "ab") as log:
                    start = log.tell()
                    code = subprocess.run(command, cwd=ROOT, env=env, stdin=subprocess.DEVNULL, stdout=log,
                                          stderr=subprocess.STDOUT, timeout=seconds).returncode
                with open(log_path, "rb") as log:
                    log.seek(start)
                    said = log.read().decode("utf-8", "replace").strip().splitlines()
                notes = [l for l in said if l.startswith("점검")]
                # model.py also returns 1 when it finished but its own check found something: keep the result, say so.
                made = os.path.basename(command[1]) == "model.py" and any(l.startswith("완성:") for l in said)
                if code and not made:
                    raise RuntimeError("%s 실패: %s" % (label, " / ".join(said[-3:])[-600:]))
                job["notes"] = job.get("notes", []) + notes
            job.update(status="DONE")
        except subprocess.TimeoutExpired:
            job.update(status="FAILED", error="제한 시간을 넘겼습니다.")
        except Exception as error:
            job.update(status="FAILED", error=str(error))
        job.pop("doing", None)
        job["finished"] = now()
        self.write(job)
        print("%s %s %s" % (job_id, job["kind"], job["status"]), flush=True)


class Handler(BaseHTTPRequestHandler):
    protocol_version = "HTTP/1.1"
    timeout = 60
    desk = tokens = None

    def reply(self, code, value, headers=()):
        body = json.dumps(value, ensure_ascii=False).encode("utf-8")
        self.send_response(code)
        self.send_header("Content-Type", "application/json; charset=utf-8")
        self.send_header("Content-Length", str(len(body)))
        for name, text in headers:
            self.send_header(name, text)
        if code >= 400:  # an unread request body must not be taken for the next request
            self.send_header("Connection", "close")
            self.close_connection = True
        self.end_headers()
        self.wfile.write(body)

    def who(self):
        given = self.headers.get("Authorization", "")
        given = given[7:].strip() if given.lower().startswith("bearer ") else ""
        found = None
        for token, label in self.tokens.items():
            if hmac.compare_digest(given.encode("utf-8"), token.encode("ascii")):
                found = label
        return found

    def body(self, limit):
        length = self.headers.get("Content-Length", "")
        kinds.need(length.isdigit(), "Content-Length가 필요합니다.")
        kinds.need(int(length) <= limit, "보낸 내용이 너무 큽니다(최대 %dKB)." % (limit // 1024))
        return self.rfile.read(int(length))

    def handle_safely(self, action):
        who = self.who()
        if not who:
            return self.reply(401, {"error": "비밀 키가 필요합니다. Authorization: Bearer <키>"}, [("WWW-Authenticate", "Bearer")])
        path = [urllib.parse.unquote(p) for p in urllib.parse.urlsplit(self.path).path.strip("/").split("/")]
        try:
            action(path, who)
        except kinds.BadRequest as error:
            self.reply(400, {"error": str(error)})
        except (ConnectionError, TimeoutError):
            self.close_connection = True
        except Exception as error:
            print("오류: %r" % error, file=sys.stderr, flush=True)
            self.reply(500, {"error": "서버 오류입니다. 서버 창의 기록을 확인합니다."})

    def do_GET(self):
        self.handle_safely(self.get)

    def do_POST(self):
        self.handle_safely(self.post)

    def get(self, path, who):
        if path == ["v1", "health"]:
            try:
                urllib.request.urlopen(self.desk.settings["comfy"] + "/system_stats", timeout=5).close()
                ready = True
            except OSError:
                ready = False
            return self.reply(200, {"comfyui": ready, "running": self.desk.running, "waiting": len(self.desk.waiting),
                                    "kinds": {n: f.__doc__ for n, f in kinds.KINDS.items()}})
        if path == ["v1", "jobs"]:
            return self.reply(200, {"jobs": self.desk.recent()})
        if len(path) == 3 and path[:2] == ["v1", "jobs"] and JOB_ID.match(path[2]):
            job = self.desk.view(path[2])
            return self.reply(200, job) if job else self.reply(404, {"error": "없는 작업입니다."})
        if len(path) == 5 and path[:2] == ["v1", "jobs"] and path[3] == "files":
            found = self.desk.job_file(path[2], path[4])
            if found:
                return self.send_file(found)
        self.reply(404, {"error": "없는 주소입니다."})

    def send_file(self, path):
        with open(path, "rb") as handle:
            size = os.fstat(handle.fileno()).st_size
            self.send_response(200)
            self.send_header("Content-Type", TYPES.get(os.path.splitext(path)[1], "application/octet-stream"))
            self.send_header("Content-Length", str(size))
            self.send_header("X-Content-Type-Options", "nosniff")
            self.end_headers()
            while size > 0:
                chunk = handle.read(min(size, 1 << 20))
                if not chunk:
                    self.close_connection = True
                    break
                self.wfile.write(chunk)
                size -= len(chunk)

    def post(self, path, who):
        if path == ["v1", "jobs"]:
            try:
                request = json.loads(self.body(MAX_JSON).decode("utf-8"))
            except ValueError:
                raise kinds.BadRequest("JSON을 읽을 수 없습니다.")
            return self.reply(202, self.desk.submit(request, who))
        if path == ["v1", "uploads"]:
            data = self.body(MAX_UPLOAD)
            suffix = ".png" if data[:8] == b"\x89PNG\r\n\x1a\n" else ".glb" if data[:4] == b"glTF" else None
            kinds.need(suffix, "PNG나 GLB 파일만 올릴 수 있습니다.")
            upload = new_id()
            with open(os.path.join(self.desk.uploads_dir, upload + suffix), "wb") as handle:
                handle.write(data)
            return self.reply(201, {"file": "upload:" + upload, "bytes": len(data)})
        self.reply(404, {"error": "없는 주소입니다."})

    def log_message(self, text, *args):
        print("%s %s" % (self.log_date_time_string(), text % args), flush=True)


def make_server(port, data, settings, tokens):
    desk = Desk(data, settings)
    handler = type("BoundHandler", (Handler,), {"desk": desk, "tokens": tokens})
    server = ThreadingHTTPServer(("127.0.0.1", port), handler)
    server.daemon_threads = True
    threading.Thread(target=desk.work_forever, daemon=True).start()
    return server


def main():
    home = os.path.expanduser("~")
    parser = argparse.ArgumentParser(description="그림 요청 서버")
    parser.add_argument("--port", type=int, default=8320)
    parser.add_argument("--data", default=os.path.join(ROOT, "build", "draw-server"))
    parser.add_argument("--tokens", default=os.path.join(home, ".game-draw", "tokens.txt"))
    parser.add_argument("--clips", default=os.path.join(home, "Downloads"), help="Idle, Walking, Running.fbx가 있는 폴더")
    parser.add_argument("--comfy", default="http://127.0.0.1:8188")
    parser.add_argument("--comfy-root", default=comfy_root())
    args = parser.parse_args()
    settings = {"python": sys.executable, "comfy": args.comfy.rstrip("/"), "comfy_root": args.comfy_root, "clips": args.clips}
    server = make_server(args.port, args.data, settings, load_tokens(args.tokens))
    print("그림 요청 서버: http://127.0.0.1:%d (이 PC 전용)" % args.port, flush=True)
    server.serve_forever()


if __name__ == "__main__":
    for stream in (sys.stdout, sys.stderr):
        if hasattr(stream, "reconfigure"):
            stream.reconfigure(encoding="utf-8")
    main()
