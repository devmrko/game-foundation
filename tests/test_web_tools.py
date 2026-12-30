"""The web helpers, run for real: serve a folder, compare it, swap it, and prepare an exported page."""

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
