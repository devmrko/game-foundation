"""Builds a Web-only Godot game with the shared SDK packaged from this repository. A game's build script is a few lines:

    sys.path.insert(0, str(FOUNDATION / "scripts"))
    import godot_web
    godot_web.build(root=ROOT, name="my_game", title="나의 게임", output=ROOT.parent / "build/my-game")

What it does: packs and installs the SDK with its hash, copies the game, keeps only the font characters the game can show,
exports, copies the web modules, writes a licence page, makes .gz copies for nginx gzip_static and lists every file's hash
in build-manifest.json. Needs Godot (GODOT_BIN) with its Web template in .tools/templates, and fontTools.

Expected layout: <root>/project.godot, main.gd, main.tscn, export_presets.cfg and games/<name>/ with THIRD_PARTY_NOTICES.md
and, for rules in JavaScript, web/*.mjs with a bridge.mjs that sets window.<bridge>.
"""
import argparse
import gzip
import hashlib
import importlib.util
import json
import os
import re
import shutil
import subprocess
import sys
from html import escape
from pathlib import Path

FOUNDATION = Path(__file__).resolve().parents[1]
# U+2060 between letters keeps a Korean word on one line, so the font has to keep it although it is not printable.
JOINER = "\u2060"
# The 2,350 syllables of the common Korean set (KS X 1001) and the single letters (ㅋㅋ), for names that players type.
TYPED = "".join(bytes((high, low)).decode("euc_kr") for high in range(0xB0, 0xC9) for low in range(0xA1, 0xFF)) + "".join(map(chr, range(0x3131, 0x3164)))
ALWAYS = {chr(code) for code in range(0x20, 0x17F)} | set(JOINER + "\u2013\u2014\u2018\u2019\u201c\u201d\u2026\u00b7")


def run(command, **kwargs):
    """Runs a command. Godot can return 0 after a script error, so its output is read too."""
    result = subprocess.run(list(map(str, command)), text=True, encoding="utf-8", errors="replace", capture_output=True, **kwargs)
    if result.returncode or re.search(r"SCRIPT ERROR:|^ERROR:", result.stdout + result.stderr, re.M):
        raise RuntimeError(" ".join(map(str, command)) + "\n" + (result.stdout + result.stderr)[-5000:])
    return result


def load(name, path):
    spec = importlib.util.spec_from_file_location(name, path)
    module = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(module)
    return module


def shown_characters(folders, typed=False):
    """Every character in the sources, and with typed the Korean syllables players may write, such as names in a friend room."""
    text = set(ALWAYS) | (set(TYPED) if typed else set())
    for folder in folders:
        for path in folder.rglob("*"):
            if path.suffix in (".gd", ".mjs", ".json"):
                text |= set(path.read_text(encoding="utf-8"))
    return "".join(sorted(c for c in text if c.isprintable() or c == JOINER))


def shrink_font(project, folders, typed=False):
    """The whole Korean font would be a third of the download."""
    font = project / "addons/game_foundation/fonts/NotoSansKR.ttf"
    characters, small = project / "font-characters.txt", project / "font-subset.ttf"
    characters.write_text(shown_characters(folders, typed), encoding="utf-8")
    for python in filter(None, (sys.executable, shutil.which("python"), shutil.which("python3"))):
        if not subprocess.run([python, "-c", "import fontTools"], capture_output=True).returncode:
            break
    else:
        raise RuntimeError("fontTools is needed to shrink the font: python -m pip install fonttools")
    run([python, "-m", "fontTools.subset", font, f"--text-file={characters}", f"--output-file={small}", "--layout-features=*"])
    small.replace(font)
    characters.unlink()


def license_page(folder, title, background):
    """A readable list of the licence files, reachable from the public page."""
    names = sorted(p.name for p in folder.iterdir() if p.name != "index.html")
    notice = re.sub(r"(https?://[^\s<]+)", r'<a href="\1">\1</a>', escape((folder / "NOTICE.md").read_text(encoding="utf-8")))
    links = "".join(f'<li><a href="{name}">{name}</a></li>' for name in names)
    (folder / "index.html").write_text(f"""<!DOCTYPE html>
<html lang="ko"><head><meta charset="utf-8"><meta name="viewport" content="width=device-width, initial-scale=1"><title>{escape(title)} 이용 조건</title>
<style>body{{max-width:760px;margin:0 auto;padding:24px 16px;background:{background};color:#e5edee;font:16px/1.6 system-ui,sans-serif;overflow-wrap:anywhere}}a{{color:#8fd0e6}}pre{{white-space:pre-wrap;font:inherit}}</style></head>
<body><p><a href="../">게임으로</a></p><pre>{notice}</pre><h2>원문 파일</h2><ul>{links}</ul></body></html>
""", encoding="utf-8")


def page_html(html, bridge=None, head=""):
    """Lets the player zoom, marks the page as Korean and starts the rules before the engine."""
    html = re.sub(r'(<meta name="viewport" content=")[^"]*(")', r"\1width=device-width, initial-scale=1, minimum-scale=1\2", html)
    html = html.replace('<html lang="en">', '<html lang="ko">')
    if bridge:
        head += ('<script type="module">/* one dropped file must not stop the game */'
                 f'for(let i=0;i<8&&!window.{bridge};i++){{try{{await import("./bridge.mjs"+(i?"?again="+i:""));}}'
                 'catch{await new Promise(r=>setTimeout(r,500*(i+1)));}}</script>\n')
    before = html
    html = html.replace('<script src="index.js">', head + '<script src="index.js">')
    if head and html == before:
        raise RuntimeError("the exported page has no index.js to put the scripts before")
    return html


def install_sdk(project, output):
    """The SDK as a locked archive, checked on every build. Returns what was used."""
    version = json.loads((FOUNDATION / "addons/game_foundation/manifest.json").read_text(encoding="utf-8"))["version"]
    archive = output / f"game-foundation-{version}.zip"
    checksum = load("packager", FOUNDATION / "scripts/package-addon.py").package_addon(archive)
    installer = load("sdk_install", FOUNDATION / "addons/game_foundation/install_dependency.py")
    installer.install_archive(project, archive, checksum, update=(project / "foundation.lock.json").exists(), required_version=version)
    return {"version": version, "sha256": checksum, "commit": run(["git", "-C", FOUNDATION, "rev-parse", "HEAD"]).stdout.strip()}


def build(root, name, title, output, background="#111e27", bridge=None, head="", modules=(), licenses=(), finish=None, typed=False):
    """bridge: the window name bridge.mjs sets; the page loads it again when the download breaks off.
    head: extra tags before the engine, such as an import map. modules: folders of this repository whose *.mjs replace the
    game's own file of the same name. licenses: licence files to publish, or (file, public name).
    typed: keep the common Korean syllables in the font, because players write names that others see.
    finish(project, web): anything else the game has to add, before the licence page and the hashes are written."""
    parser = argparse.ArgumentParser(description=f"Build {name} for the web")
    parser.add_argument("--output", type=Path, default=output)
    output = parser.parse_args().output.resolve()
    game, project, web = root / "games" / name, output / "project", output / "web"
    output.mkdir(parents=True, exist_ok=True)
    web.mkdir(exist_ok=True)
    reference = install_sdk(project, output)
    shutil.copytree(game, project / "games" / name, dirs_exist_ok=True, ignore=shutil.ignore_patterns("node_modules", "*.test.mjs"))
    for module in modules:
        for path in module.glob("*.mjs"):
            if not path.name.endswith(".test.mjs"):
                shutil.copyfile(path, project / "games" / name / "web" / path.name)
    for file in ("project.godot", "main.gd", "main.tscn"):
        shutil.copyfile(root / file, project / file)
    presets = (root / "export_presets.cfg").read_text(encoding="utf-8")
    presets = re.sub(r'export_path="[^"]+"', lambda _: f'export_path="{(web / "index.html").as_posix()}"', presets)
    presets = presets.replace('".tools/templates/', f'"{(FOUNDATION / ".tools/templates").as_posix()}/')
    (project / "export_presets.cfg").write_text(presets, encoding="utf-8")
    engine = os.environ.get("GODOT_BIN") or FOUNDATION / ".tools/Godot.app/Contents/MacOS/Godot"
    addon = project / "addons/game_foundation"
    # The SDK is checked as installed; only then is the build's own copy of the font cut down.
    run([sys.executable, addon / "verify_dependency.py", project])
    font = addon / "fonts/NotoSansKR.ttf"
    original = font.read_bytes()
    try:
        shrink_font(project, (project / "games" / name, addon), typed)
        run([engine, "--headless", "--editor", "--path", project, "--import", "--quit"])
        run([engine, "--headless", "--path", project, "--export-release", "Web", web / "index.html"])
    finally:
        font.write_bytes(original)  # the next build checks the SDK again
    for path in (project / "games" / name / "web").glob("*.mjs"):
        shutil.copyfile(path, web / path.name)
    folder = web / "licenses"
    folder.mkdir(exist_ok=True)
    shutil.copyfile(game / "THIRD_PARTY_NOTICES.md", folder / "NOTICE.md")
    shutil.copyfile(addon / "fonts/OFL.txt", folder / "font-OFL.txt")
    shutil.copyfile(FOUNDATION / "LICENSE", folder / "foundation-MIT.txt")
    for item in licenses:
        source, public = item if isinstance(item, tuple) else (item, item.name)
        shutil.copyfile(source, folder / public)
    run([engine, "--headless", "--path", project, "--script", FOUNDATION / "scripts/write-engine-license.gd", "--", folder / "godot-LICENSE.txt"])
    if finish:
        finish(project, web)
    page = web / "index.html"
    page.write_text(page_html(page.read_text(encoding="utf-8"), bridge, head), encoding="utf-8")
    license_page(folder, title, background)
    # nginx gzip_static serves these; the browser downloads about half of the raw size.
    for path in [p for p in web.rglob("*") if p.is_file() and p.suffix in (".wasm", ".pck", ".js", ".mjs")]:
        Path(f"{path}.gz").write_bytes(gzip.compress(path.read_bytes(), 9, mtime=0))
    hashes = {p.relative_to(web).as_posix(): hashlib.sha256(p.read_bytes()).hexdigest() for p in web.rglob("*") if p.is_file()}
    (output / "build-manifest.json").write_text(json.dumps({"foundation": reference, "files": hashes}, indent=2) + "\n", encoding="utf-8")
    print(f"Web build: {web}\nTry it with: node {(FOUNDATION / 'tools/web/serve.mjs').as_posix()} {web.as_posix()} 8099")
