"""Check delivered game/edge Nginx configurations with real generated includes."""
import http.client
import json
from pathlib import Path
import shutil
import subprocess
import sys
import tempfile

ROOT = Path(__file__).resolve().parents[1]


def main():
    nginx = shutil.which("nginx")
    if not nginx:
        raise SystemExit("nginx is required")
    with tempfile.TemporaryDirectory(prefix="gf-maintenance-config-") as temporary:
        base = Path(temporary)
        maintenance = base / "maintenance"
        tool = ROOT / "addons/game_foundation/maintenance"
        subprocess.run([sys.executable, str(tool / "maintenance.pyz"), "export", str(maintenance),
                        "--upstream", "http://127.0.0.1:8891", "--lock", str(tool / "maintenance.lock.json")], check=True)
        sys.path.insert(0, str(tool / "maintenance.pyz"))
        from maintenance_probe import free_port, stop, wait_port
        public = base / "web"
        public.mkdir()
        (public / "index.html").write_text("game entry")
        for name in ["nginx.conf", "edge-http.conf", "edge-https.conf"]:
            text = (ROOT / "deploy/oke" / name).read_text()
            text = text.replace("/opt/maintenance", str(maintenance)).replace("/opt/game-web", str(public))
            # Certificate provisioning is separate; use a temporary local cert for syntax validation.
            if name == "edge-https.conf":
                subprocess.run(["openssl", "req", "-x509", "-newkey", "rsa:2048", "-nodes",
                                "-keyout", str(base / "key.pem"), "-out", str(base / "cert.pem"),
                                "-days", "1", "-subj", "/CN=localhost"], check=True, capture_output=True)
                text = text.replace("/etc/letsencrypt/live/casualaigame.online/fullchain.pem", str(base / "cert.pem"))
                text = text.replace("/etc/letsencrypt/live/casualaigame.online/privkey.pem", str(base / "key.pem"))
            if name != "nginx.conf":
                temp_paths = "\n".join(f'{kind}_temp_path "{base / kind}";'
                                       for kind in ["client_body", "proxy", "fastcgi", "uwsgi", "scgi"])
                text = "events {}\nhttp {\naccess_log off;\n" + temp_paths + "\n" + text + "\n}\n"
            else:
                # Homebrew and Linux package locations differ; no MIME dependency for this check.
                text = text.replace("include /etc/nginx/mime.types;", "types { text/html html; }")
                text = text.replace("/tmp/nginx.pid", str(base / "nginx.pid"))
                for directory in ["client_temp", "proxy_temp", "fastcgi_temp", "uwsgi_temp", "scgi_temp"]:
                    text = text.replace("/tmp/" + directory, str(base / directory))
                port = free_port()
                text = text.replace("listen 8080;", f"listen 127.0.0.1:{port};")
                text = text.replace("http://127.0.0.1:8891", f"http://127.0.0.1:{free_port()}")
            config = base / name
            config.write_text(text)
            subprocess.run([nginx, "-p", str(base) + "/", "-e", "stderr", "-t", "-c", str(config)], check=True)
            if name == "nginx.conf":
                process = subprocess.Popen([nginx, "-p", str(base) + "/", "-e", "stderr", "-c", str(config),
                                            "-g", "daemon off;"], stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL)
                def get(path):
                    connection = http.client.HTTPConnection("127.0.0.1", port, timeout=5)
                    try:
                        connection.request("GET", path, headers={"Accept": "text/html"})
                        response = connection.getresponse()
                        return response.status, response.getheader("Content-Type"), response.read()
                    finally:
                        connection.close()
                try:
                    wait_port(port)
                    assert get("/")[2] == b"game entry"
                    status, content_type, body = get("/race-rooms")
                    assert status == 503 and content_type.split(";")[0] == "application/problem+json", (status, content_type, body)
                    assert json.loads(body)["code"] == "SERVICE_UNAVAILABLE"
                    (maintenance / "maintenance.flag").touch()
                    assert get("/")[0] == 503
                    assert "잠시 이용할 수 없습니다" in get("/")[2].decode()
                    assert get("/index.html")[0] == 503
                    assert get("/readyz")[0] == 503
                    (maintenance / "maintenance.flag").unlink()
                    assert get("/")[0] == 200
                finally:
                    stop(process)
        print("PASS container, HTTP edge and TLS edge maintenance configuration syntax")


if __name__ == "__main__":
    main()
