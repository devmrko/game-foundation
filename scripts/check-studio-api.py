"""Explicit local API smoke test; imports existing/test images, never calls paid generation."""
import base64
import json
from pathlib import Path
import urllib.request
import urllib.error
import zipfile
from io import BytesIO

ROOT = Path(__file__).resolve().parents[1]
BASE = "http://127.0.0.1:8880/api/"


def request(path, body=None, method=None):
    data = json.dumps(body, ensure_ascii=False).encode() if body is not None else None
    call = urllib.request.Request(BASE + path, data=data, method=method, headers={"Content-Type": "application/json", "X-Studio-Request": "1"})
    with urllib.request.urlopen(call, timeout=60) as response:
        return json.load(response)


def main():
    project = request("projects", {"name": "QA · 소재 적용과 독립 실행", "genre": "story2d"})
    project_id = project["id"]
    imported = {}
    for role, kind, fixture in [("player", "character2d", "fixture-character.png"), ("field", "world2d", "fixture-background.png")]:
        data = (ROOT / "build/studio" / fixture).read_bytes()
        asset = request(f"projects/{project_id}/import", {"kind": kind, "name": "QA " + role, "data": base64.b64encode(data).decode(), "source": "기존 애드온 프레임 / 기술 검사용 배경. AI 생성 호출 아님"})
        imported[role] = asset
        project = request(f"projects/{project_id}/apply", {"role": role, "assetId": asset["id"], "revision": project["revision"]})
    try:
        request(f"projects/{project_id}/apply", {"role": "player", "assetId": imported["player"]["id"], "revision": 0})
        raise AssertionError("stale manifest write accepted")
    except urllib.error.HTTPError as failure:
        assert failure.code == 409
    manifest = request("runtime/" + project_id)
    assert len(manifest["images"]) == 2
    local_images = {}
    for role, path in manifest["images"].items():
        with urllib.request.urlopen("http://127.0.0.1:8880" + path) as response:
            data = response.read()
        local_path = f"assets/{imported[role]['id']}.png"
        target = ROOT / "build/studio" / local_path
        target.parent.mkdir(exist_ok=True)
        target.write_bytes(data)
        local_images[role] = local_path
    manifest["images"] = local_images
    (ROOT / "build/studio/runtime-fixture.json").write_text(json.dumps(manifest, ensure_ascii=False))
    exported = request(f"projects/{project_id}/export", {})
    with urllib.request.urlopen("http://127.0.0.1:8880" + exported["url"], timeout=60) as response:
        archive = response.read()
    directory = ROOT / "build/studio/export-consumer"
    directory.mkdir(exist_ok=True)
    with zipfile.ZipFile(BytesIO(archive)) as bundle:
        names = bundle.namelist()
        assert "main.gd" in names and "content/studio.json" in names
        assert "addons/game_foundation/creation/studio_runtime.gd" in names
        assert "content/asset-provenance.json" in names
        assert not any(".env" in name or "server/" in name for name in names)
        bundle.extractall(directory)
        saved = json.loads(bundle.read("content/studio.json"))
        for role, asset in imported.items():
            assert saved["images"][role] == f"assets/{asset['id']}.png"
    (ROOT / "build/studio/api-smoke-result.json").write_text(json.dumps({"projectId": project_id, "consumer": str(directory), "result": "passed", "generation": "not called"}))
    print("Studio API: import → revision-safe apply → runtime bytes → standalone export passed. No paid generation called.")


if __name__ == "__main__":
    main()
