"""python -m unittest test_server  (from this folder; the drawing tools are replaced by small stand-ins)"""

import io
import json
import os
import sys
import tempfile
import threading
import time
import unittest
import urllib.error
import urllib.request

import kinds
import server

TOKEN = "t" * 40
PNG = b"\x89PNG\r\n\x1a\n" + b"0" * 20
STYLE = {"kind": "scenery", "style": "storybook", "items": [{"id": "rock", "kind": "prop", "look": "a rock"}]}


def fake(job, request):
    """Stand-in kind: writes one file, or fails when asked."""
    code = "import sys,os;open(os.path.join(sys.argv[1],'a.png'),'wb').write(b'x');print('done');sys.exit(%d)" % request.get("exit", 0)
    return [("가짜", [sys.executable, "-c", code, job.out], 30)]


class ServerTest(unittest.TestCase):
    def setUp(self):
        self.temp = tempfile.TemporaryDirectory()
        kinds.KINDS["fake"] = fake
        settings = {"python": sys.executable, "comfy": "http://127.0.0.1:9", "comfy_root": "none", "clips": self.temp.name}
        self.server = server.make_server(0, self.temp.name, settings, {TOKEN: "test"})
        self.desk = self.server.RequestHandlerClass.desk
        threading.Thread(target=self.server.serve_forever, daemon=True).start()
        self.base = "http://127.0.0.1:%d" % self.server.server_port

    def tearDown(self):
        self.server.shutdown()
        self.server.server_close()
        del kinds.KINDS["fake"]
        self.temp.cleanup()

    def call(self, path, data=None, token=TOKEN):
        data = json.dumps(data).encode() if isinstance(data, dict) else data
        request = urllib.request.Request(self.base + path, data=data, headers={"Authorization": "Bearer " + token})
        try:
            with urllib.request.urlopen(request, timeout=10) as response:
                return response.status, response.read()
        except urllib.error.HTTPError as error:
            return error.code, error.read()

    def finish(self, request):
        code, body = self.call("/v1/jobs", request)
        self.assertEqual(code, 202, body)
        for _ in range(100):
            job = json.loads(self.call("/v1/jobs/" + json.loads(body)["id"])[1])
            if job["status"] in ("DONE", "FAILED"):
                return job
            time.sleep(0.1)
        self.fail("not finished")

    def test_key_is_required_everywhere(self):
        for path, data in (("/v1/health", None), ("/v1/jobs", None), ("/v1/jobs", STYLE), ("/v1/uploads", PNG), ("/", None)):
            self.assertEqual(self.call(path, data, "wrong")[0], 401)
            self.assertEqual(self.call(path, data, "")[0], 401)

    def test_job_runs_and_file_downloads(self):
        job = self.finish({"kind": "fake"})
        self.assertEqual((job["status"], job["by"]), ("DONE", "test"))
        self.assertEqual(self.call(job["files"][0]["url"]), (200, b"x"))

    def test_failed_tool_is_reported(self):
        job = self.finish({"kind": "fake", "exit": 3})
        self.assertEqual(job["status"], "FAILED")
        self.assertIn("가짜 실패", job["error"])

    def test_only_result_files_are_served(self):
        job = self.finish({"kind": "fake"})
        for name in ("../job.json", "..%2Fjob.json", "..%5Cjob.json", "job.json", "log.txt", "C:%5CWindows%5Cwin.ini"):
            self.assertEqual(self.call("/v1/jobs/%s/files/%s" % (job["id"], name))[0], 404, name)
        self.assertEqual(self.call("/v1/jobs/..%2F..")[0], 404)
        for ref in ("job:%s/../job.json" % job["id"], "upload:../jobs", "job:x", "C:/a.png", ""):
            self.assertIsNone(self.desk.find_file(ref), ref)

    def test_bad_requests_are_refused_before_running(self):
        item = STYLE["items"][0]
        bad = [{}, {"kind": "nope"}, {"kind": ["scenery"]}, dict(STYLE, extra=1), dict(STYLE, items=[dict(item, id="../x")]),
               dict(STYLE, items=[item, item]), dict(STYLE, items=[dict(item, w=9999)]), dict(STYLE, items=[dict(item, size=True)]),
               {"kind": "model", "image": "job:1/x.png"}, {"kind": "character", "definition": {"id": "a"}}]
        for request in bad:
            self.assertEqual(self.call("/v1/jobs", request)[0], 400, request)
        self.assertEqual(self.call("/v1/jobs", b"not json")[0], 400)

    def test_default_kind_is_the_plain_picture(self):
        with tempfile.TemporaryDirectory() as folder:
            steps = self.desk.steps(folder, {"prompt": "a red apple", "seed": 7})
            self.assertEqual(os.path.basename(steps[0][1][1]), "picture.py")
            spec = kinds.character.load(steps[0][1][2])
        self.assertEqual((spec["prompt"], spec["seed"], spec["w"], spec["h"], spec["count"]), ("a red apple", 7, 1024, 1024, 1))
        for bad in ({"prompt": ""}, {"prompt": "x", "w": 1000}, {"prompt": "x", "count": 9}, {"prompt": "x", "cutout": 1}, {"prompt": "x", "size": 5},
                    {"prompt": "x", "backdrop": "red"}, {"prompt": "x", "name": "../a"}):
            self.assertEqual(self.call("/v1/jobs", bad)[0], 400, bad)

    def test_cutout_and_smaller_copy_leave_the_original_alone(self):
        from PIL import Image, ImageDraw
        import picture
        path = os.path.join(self.temp.name, "a-1.png")
        big = Image.new("RGB", (800, 400), (211, 211, 211))
        ImageDraw.Draw(big).ellipse((240, 40, 559, 359), fill=(200, 30, 30))
        image = big.resize((200, 100), Image.BOX)
        image.save(path)
        with open(path, "rb") as handle:
            before = handle.read()
        self.assertEqual(picture.extras(path, True, 40), [])
        with open(path, "rb") as handle:
            self.assertEqual(handle.read(), before)
        with Image.open(path[:-4] + "-cutout.png") as cut, Image.open(path[:-4] + "-40.png") as small:
            cut, small = cut.copy(), small.copy()
        self.assertEqual((cut.size, cut.mode, cut.getpixel((0, 0))[3], small.size), ((80, 80), "RGBA", 0, (40, 40)))
        pale = [c for _, c in cut.getcolors(99999) if c[3] > 60 and c[1] > 60]
        self.assertEqual(pale, [], "backdrop colour left on the edge")
        Image.effect_noise((64, 64), 90).convert("RGB").save(path)
        self.assertTrue(picture.extras(path, True, None))

    def upload(self, image):
        data = io.BytesIO()
        image.save(data, "PNG")
        return json.loads(self.call("/v1/uploads", data.getvalue())[1])["file"]

    def test_edit_request_is_checked(self):
        from PIL import Image
        picture, mask = self.upload(Image.new("RGB", (200, 100))), self.upload(Image.new("L", (100, 100)))
        good = {"kind": "edit", "image": picture, "prompt": "a red hat"}
        with tempfile.TemporaryDirectory() as folder:
            for request, strength in ((good, .5), (dict(good, region=[[0, 0, 200, 100]]), .55), (dict(good, strength=.3), .3)):
                spec = kinds.character.load(self.desk.steps(folder, request)[0][1][2])
                self.assertEqual(spec["strength"], strength)
        for more in ({"image": self.upload(Image.new("RGB", (8, 8)))}, {"image": None}, {"prompt": ""}, {"strength": 0}, {"strength": True},
                     {"strength": float("nan")}, {"region": []}, {"region": [[0, 0, 201, 10]]}, {"region": [[-1, 0, 20, 20]]},
                     {"region": [[0, 0, 20]]}, {"region": [[0, 0, 20.5, 20]]}, {"mask": mask}, {"region": [[0, 0, 20, 20]], "mask": picture}, {"w": 64}):
            self.assertEqual(self.call("/v1/jobs", dict(good, **more))[0], 400, more)
        broken = json.loads(self.call("/v1/uploads", PNG)[1])["file"]
        self.assertEqual(self.call("/v1/jobs", dict(good, image=broken))[0], 400)

    def test_partial_edit_changes_nothing_outside_the_mark(self):
        import numpy as np
        import redraw
        from PIL import Image
        from unittest import mock
        old = Image.effect_noise((301, 199), 90).convert("RGB")
        new = io.BytesIO()
        Image.new("RGB", (64, 64), (255, 0, 0)).save(new, "PNG")
        with mock.patch.object(redraw.comfy3d.Comfy, "upload", return_value="x.png"), \
                mock.patch.object(redraw.comfy.ComfyClient, "run", return_value=new.getvalue()):
            for box in ([100, 50, 60, 40], [0, 0, 8, 8], [241, 159, 60, 40]):
                mask = redraw.marked(old.size, [box])
                out = redraw.redraw("http://127.0.0.1:9", old, "x", 1, .5, mask)
                inside, a, b = np.array(mask) > 0, np.array(old), np.array(out)
                self.assertEqual(inside.sum(), box[2] * box[3])
                self.assertTrue((a[~inside] == b[~inside]).all())
                self.assertEqual(tuple(b[box[1] + box[3] // 2, box[0] + box[2] // 2]), (255, 0, 0))
            self.assertEqual(redraw.redraw("http://127.0.0.1:9", old, "x", 1, .5).size, old.size)
        for size in ((301, 199), (4096, 64), (100, 100)):
            for close in (True, False):
                fit = redraw.fitted(size, close)
                self.assertTrue(all(side % 16 == 0 and 16 <= side <= 2048 for side in fit), fit)

    def test_unconfirmed_look_is_refused(self):
        definition = kinds.character.load(os.path.join(kinds.CHARACTER, "examples", "stretch-mid.json"))
        code, body = self.call("/v1/jobs", {"kind": "character", "definition": dict(definition, confirmed=False)})
        self.assertEqual(code, 400)
        self.assertIn("confirmed", json.loads(body)["error"])

    def test_upload_accepts_png_and_glb_only(self):
        code, body = self.call("/v1/uploads", PNG)
        self.assertEqual(code, 201)
        self.assertTrue(self.desk.find_file(json.loads(body)["file"]).endswith(".png"))
        self.assertEqual(self.call("/v1/uploads", b"MZ program")[0], 400)

    def test_restart_keeps_waiting_jobs_and_fails_the_interrupted_one(self):
        with tempfile.TemporaryDirectory() as data:
            desk = server.Desk(data, self.desk.settings)
            ids = [desk.submit({"kind": "fake"}, "test")["id"] for _ in range(2)]
            desk.write(dict(desk.read(ids[0]), status="RUNNING"))
            again = server.Desk(data, self.desk.settings)
            self.assertEqual(again.read(ids[0])["status"], "FAILED")
            self.assertEqual(again.waiting, [ids[1]])


if __name__ == "__main__":
    unittest.main()
