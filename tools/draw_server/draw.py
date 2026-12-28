"""Client for the drawing server. One file, standard library only: copy it to any computer with Python 3.8+.

    python draw.py request.json --out result [--file image=sheet.png]

Server address and key come from DRAW_SERVER and DRAW_TOKEN. --file uploads a picture or GLB and puts its
reference into that field of the request.
"""

import argparse
import json
import os
import sys
import time
import urllib.error
import urllib.request


def call(server, token, path, data=None, content="application/json"):
    request = urllib.request.Request(server.rstrip("/") + path, data=data,
                                     headers={"Authorization": "Bearer " + token, "Content-Type": content})
    try:
        with urllib.request.urlopen(request, timeout=120) as response:
            return response.read()
    except urllib.error.HTTPError as error:
        raise SystemExit("거절됨(%d): %s" % (error.code, error.read().decode("utf-8", "replace")))


def main():
    parser = argparse.ArgumentParser(description="그림 요청 보내고 결과 받기")
    parser.add_argument("request")
    parser.add_argument("--out", required=True)
    parser.add_argument("--file", action="append", default=[], help="항목=파일. 여러 번 씀")
    parser.add_argument("--server", default=os.environ.get("DRAW_SERVER"))
    args = parser.parse_args()
    token = os.environ.get("DRAW_TOKEN")
    if not args.server or not token:
        raise SystemExit("DRAW_SERVER(주소)와 DRAW_TOKEN(비밀 키) 환경 변수가 필요합니다.")
    with open(args.request, encoding="utf-8") as handle:
        request = json.load(handle)
    for pair in args.file:
        field, _, path = pair.partition("=")
        with open(path, "rb") as handle:
            request[field] = json.loads(call(args.server, token, "/v1/uploads", handle.read(), "application/octet-stream"))["file"]
    job = json.loads(call(args.server, token, "/v1/jobs", json.dumps(request).encode("utf-8")))
    print("접수: " + job["id"], flush=True)
    said = None
    while job["status"] in ("QUEUED", "RUNNING"):
        now = "앞에 %d건" % job.get("ahead", 0) if job["status"] == "QUEUED" else "%s/%s %s" % (
            job.get("step", 1), job.get("steps", 1), job.get("doing", ""))
        if now != said:
            print(now, flush=True)
            said = now
        time.sleep(3)
        job = json.loads(call(args.server, token, "/v1/jobs/" + job["id"]))
    os.makedirs(args.out, exist_ok=True)
    for item in job.get("files", []):
        data = call(args.server, token, item["url"])
        with open(os.path.join(args.out, os.path.basename(item["name"])), "wb") as handle:
            handle.write(data)
        print("받음: %s (%d바이트)" % (item["name"], len(data)))
    for note in job.get("notes", []):
        print(note)
    if job["status"] != "DONE":
        raise SystemExit("실패: " + job.get("error", ""))
    print("완료")


if __name__ == "__main__":
    if hasattr(sys.stdout, "reconfigure"):
        sys.stdout.reconfigure(encoding="utf-8")
        sys.stderr.reconfigure(encoding="utf-8")
    main()
