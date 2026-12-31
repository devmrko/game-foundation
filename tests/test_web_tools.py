"""The web helpers, run for real: serve a folder, compare it, swap it, and prepare an exported page."""

import gzip
import os
from pathlib import Path
import shutil
import socket
import subprocess
import sys
import tarfile
import tempfile
import unittest
import urllib.error
import urllib.request

ROOT = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(ROOT / "scripts"))
import godot_web  # noqa: E402


class WebToolsTest(unittest.TestCase):
    def setUp(self):
        self.folder = Path(tempfile.mkdtemp())
        self.addCleanup(shutil.rmtree, self.folder, ignore_errors=True)
        self.site = self.folder / "site"
        (self.site / "sub").mkdir(parents=True)
        (self.site / "index.html").write_text("<p>game</p>", encoding="utf-8")
        (self.site / "sub/big.mjs").write_text("x" * 50000, encoding="utf-8")
        (self.site / "app.wasm.gz").write_bytes(b"packed")
        (self.folder / "secret.txt").write_text("no", encoding="utf-8")

    def serve(self, *routes, **env):
        with socket.socket() as probe:
            probe.bind(("127.0.0.1", 0))
            port = probe.getsockname()[1]
        server = subprocess.Popen(["node", str(ROOT / "tools/web/serve.mjs"), str(self.site), str(port), *routes], stdout=subprocess.PIPE, env={**os.environ, **env})
        self.addCleanup(server.wait)
        self.addCleanup(server.stdout.close)
        self.addCleanup(server.terminate)
        server.stdout.readline()
        return f"http://127.0.0.1:{port}/"

    def compare(self, address):
        return subprocess.run([sys.executable, str(ROOT / "tools/web/compare_site.py"), str(self.site), address], capture_output=True, text=True)

    def test_serves_only_the_folder_with_the_right_types(self):
        address = self.serve()
        with urllib.request.urlopen(address) as page:
            self.assertEqual((page.read(), page.headers["Content-Type"]), (b"<p>game</p>", "text/html; charset=utf-8"))
        with urllib.request.urlopen(address + "app.wasm.gz") as packed:
            self.assertEqual((packed.headers["Content-Type"], packed.headers["Content-Encoding"]), ("application/wasm", "gzip"))
        for name in ("..%2Fsecret.txt", "missing", "sub", "%E0%A4%A"):
            with self.subTest(name), self.assertRaises(urllib.error.HTTPError) as error:
                urllib.request.urlopen(address + name)
            error.exception.close()

    def test_websocket_goes_to_the_room_server(self):
        with socket.socket() as rooms:
            rooms.bind(("127.0.0.1", 0))
            rooms.listen()
            rooms.settimeout(10)
            address = self.serve(f"my-rooms={rooms.getsockname()[1]}")
            port = int(address.rsplit(":", 1)[1].strip("/"))
            with socket.create_connection(("127.0.0.1", port), 10) as page:
                page.sendall(b"GET /my-rooms?a=1 HTTP/1.1\r\nHost: x\r\nConnection: Upgrade\r\nUpgrade: websocket\r\n\r\nhi")
                line, _ = rooms.accept()
                with line:
                    line.settimeout(10)
                    got = b""
                    while not got.endswith(b"hi"):
                        got += line.recv(4096)
                    self.assertTrue(got.startswith(b"GET /my-rooms?a=1 HTTP/1.1\r\nHost: x\r\n"), got)
                    line.sendall(b"back")
                    self.assertEqual(page.recv(4), b"back")
        wrong = subprocess.run(["node", str(ROOT / "tools/web/serve.mjs"), str(self.site), "1", "C:/Git/my-rooms=1"], capture_output=True, text=True)
        self.assertEqual(wrong.returncode, 1)

    def test_compare_finds_a_changed_file_and_a_cut_download(self):
        address = self.serve(DROP="big.mjs:1")
        cut = self.compare(address)
        self.assertEqual((cut.returncode, cut.stdout.splitlines()[:1]), (1, ["3 files, 1 bad"]), cut.stderr)
        self.assertIn("big.mjs", cut.stdout)
        again = self.compare(address)
        self.assertEqual(again.returncode, 0, again.stdout)
        copy = self.folder / "built"
        shutil.copytree(self.site, copy)
        (self.site / "index.html").write_text("old", encoding="utf-8")
        self.site, served = copy, self.site
        result = self.compare(address)
        self.site = served
        self.assertEqual(result.returncode, 1)
        self.assertIn("different: index.html", result.stdout)

    def test_swap_keeps_the_old_folder_and_refuses_a_broken_build(self):
        if os.name == "nt":
            self.skipTest("runs on the web server; on Windows see tools/web/README.md")
        script, target = str(ROOT / "tools/web/swap-folder.sh"), self.folder / "www/game"

        def swap(text, *needed):
            page, archive = self.folder / "index.html", self.folder / "build.tar.gz"
            page.write_text(text, encoding="utf-8")
            with tarfile.open(archive, "w:gz") as pack:
                pack.add(page, "index.html")
            return subprocess.run(["sh", script, str(archive), str(target), *needed], capture_output=True, text=True).returncode

        self.assertEqual(swap("one"), 0)
        self.assertEqual(swap("two"), 0)
        self.assertNotEqual(swap("three", "engine.wasm"), 0)
        self.assertNotEqual(swap(""), 0)
        self.assertEqual((target / "index.html").read_text(), "two")
        self.assertEqual([(p / "index.html").read_text() for p in target.parent.glob("game.old-*")], ["one"])
        self.assertFalse((target.parent / "game.new").exists())

    def commands(self, **answers):
        """Stand-ins for the server's own commands: each writes its call down and ends with the given code."""
        tools, calls = self.folder / "bin", self.folder / "calls.txt"
        tools.mkdir(exist_ok=True)
        for name in ("systemctl", "nginx", "curl", "restorecon", "sleep"):
            text = f'#!/bin/sh\necho "{name} $*" >> "{calls.as_posix()}"\nexit {answers.get(name, 0)}\n'
            (tools / name).write_bytes(text.encode())
            (tools / name).chmod(0o755)
        return {**os.environ, "PATH": str(tools) + os.pathsep + os.environ["PATH"], "ROOT": self.folder.as_posix(), "TRIES": "3"}, calls

    def shell(self, script, *args, env):
        # On Windows plain "sh" can be another system's; the one of Git is asked for by its full path.
        return subprocess.run([shutil.which("sh"), (ROOT / "tools/web" / script).as_posix(), *map(str, args)], capture_output=True, text=True, encoding="utf-8", env=env)

    @unittest.skipUnless(shutil.which("sh"), "needs a shell; on Windows run from Git Bash")
    def test_room_server_is_installed_and_the_old_one_kept(self):
        (self.folder / "etc/systemd/system").mkdir(parents=True)
        packed, unit = self.folder / "my-rooms.gz", self.folder / "my-rooms.service"
        unit.write_text("[Service]", encoding="utf-8")
        home = self.folder / "opt/my-rooms"

        def install(program, **answers):
            packed.write_bytes(program)
            env, calls = self.commands(**answers)
            return self.shell("install-rooms.sh", packed.as_posix(), unit.as_posix(), "http://127.0.0.1:1/x/health", env=env), calls

        first = install(gzip.compress(b"zero"), curl=7)[0]
        self.assertEqual((first.returncode, "go back" in first.stdout), (1, False))  # nothing to go back to yet
        (home / "my-rooms").unlink()
        self.assertEqual(install(gzip.compress(b"one"))[0].returncode, 0)
        result, calls = install(gzip.compress(b"two"))
        self.assertEqual(result.returncode, 0, result.stdout + result.stderr)
        self.assertEqual([(home / name).read_bytes() for name in ("my-rooms", "my-rooms.old")], [b"two", b"one"])
        self.assertIn("systemctl restart my-rooms", calls.read_text())
        self.assertTrue((self.folder / "etc/systemd/system/my-rooms.service").exists())
        # A broken upload leaves the running program alone; a server that does not answer is reported.
        self.assertNotEqual(install(b"not packed")[0].returncode, 0)
        self.assertEqual((home / "my-rooms").read_bytes(), b"two")
        silent = install(gzip.compress(b"three"), curl=7)[0]
        self.assertEqual(silent.returncode, 1)
        self.assertIn("journalctl -u my-rooms", silent.stdout)
        self.assertIn("go back: sudo systemctl stop my-rooms;", silent.stdout)

    @unittest.skipUnless(shutil.which("sh"), "needs a shell; on Windows run from Git Bash")
    def test_refused_routes_are_put_back(self):
        new, live = self.folder / "new.conf", self.folder / "live.conf"
        live.write_text("old", encoding="utf-8")
        new.write_text("good", encoding="utf-8")
        env, calls = self.commands()
        self.assertEqual(self.shell("swap-routes.sh", new.as_posix(), live.as_posix(), env=env).returncode, 0)
        self.assertEqual(live.read_text(), "good")
        self.assertIn("systemctl reload nginx", calls.read_text())
        calls.unlink()
        new.write_text("bad", encoding="utf-8")
        env, calls = self.commands(nginx=1)
        self.assertEqual(self.shell("swap-routes.sh", new.as_posix(), live.as_posix(), env=env).returncode, 1)
        self.assertEqual(live.read_text(), "good")
        self.assertNotIn("reload", calls.read_text())

    def test_exported_page_gets_the_rules_before_the_engine(self):
        page = '<html lang="en"><meta name="viewport" content="width=device-width, user-scalable=no"><script src="index.js"></script></html>'
        made = godot_web.page_html(page, "myBridge", "<!-- map -->\n")
        self.assertIn('<html lang="ko">', made)
        self.assertNotIn("user-scalable", made)
        self.assertLess(made.index("<!-- map -->"), made.index("window.myBridge"))
        self.assertLess(made.index("window.myBridge"), made.index('src="index.js"'))
        self.assertEqual(godot_web.page_html(page).count("<script"), 1)
        with self.assertRaises(RuntimeError):
            godot_web.page_html("<html></html>", "myBridge")

    def test_font_keeps_names_that_players_type(self):
        self.assertEqual(len(godot_web.TYPED), 2350 + 51)
        self.assertNotIn("뷁", godot_web.TYPED)
        self.assertIn("늘", godot_web.shown_characters([], typed=True))
        self.assertNotIn("늘", godot_web.shown_characters([]))

    def test_font_keeps_every_shown_character(self):
        (self.folder / "a.gd").write_text('var a := "킹"', encoding="utf-8")
        (self.folder / "note.md").write_text("뷁", encoding="utf-8")
        kept = godot_web.shown_characters([self.folder])
        for letter in ("킹", "A", "…", "\u2060"):
            self.assertIn(letter, kept)
        self.assertNotIn("뷁", kept)
        self.assertNotIn("\n", kept)


if __name__ == "__main__":
    unittest.main()
