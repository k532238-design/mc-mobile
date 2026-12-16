# -*- coding: utf-8 -*-
"""MarvelCDB 원본 카드 이미지 일괄 내려받기 (재개 가능, keep-alive 세션).

- `build/marvelcdb_cards_all.json` (API `/api/public/cards/?encounter=1`) 의 imagesrc 를
  우선 사용하고, 없으면 `/bundles/cards/{code}.png` 를 시도한다.
- 이미 받은 파일은 건너뛴다(중단 후 다시 실행하면 이어서 받는다).
- 결과는 build/cdb_download.json 에 코드별 상태로 남긴다.

사용: python3 tools/fetch_cdb_all.py [--limit N] [--prefix 27]
"""
import json, os, sys, time
import requests
from concurrent.futures import ThreadPoolExecutor

ROOT = os.path.dirname(os.path.abspath(__file__))
DEST = os.path.join(ROOT, "..", "build", "cdb_orig")
API = os.path.join(ROOT, "..", "build", "marvelcdb_cards_all.json")
STATUS = os.path.join(ROOT, "..", "build", "cdb_download.json")
CARDS = os.path.join(ROOT, "..", "MarvelChampionsPC.Engine", "Data", "cards.json")

args = sys.argv[1:]
limit = int(args[args.index("--limit") + 1]) if "--limit" in args else None
prefix = args[args.index("--prefix") + 1] if "--prefix" in args else None

api = {c["code"]: c for c in json.load(open(API, encoding="utf-8"))}
db = json.load(open(CARDS, encoding="utf-8"))["cards"]
codes = sorted(db)
if prefix:
    codes = [c for c in codes if c.startswith(prefix)]

os.makedirs(DEST, exist_ok=True)
status = json.load(open(STATUS, encoding="utf-8")) if os.path.exists(STATUS) else {}


def url_for(code):
    s = (api.get(code) or {}).get("imagesrc")
    if s:
        return s if s.startswith("http") else "https://marvelcdb.com" + s
    return "https://marvelcdb.com/bundles/cards/%s.png" % code


def worker(chunk):
    s = requests.Session()
    s.headers.update({"User-Agent": "Mozilla/5.0"})
    out = []
    for code in chunk:
        p = os.path.join(DEST, code + ".png")
        if os.path.exists(p) and os.path.getsize(p) > 2000:
            out.append((code, "cached"))
            continue
        url = url_for(code)
        try:
            r = s.get(url, timeout=25)
            if r.status_code == 404:
                out.append((code, "404 " + url.rsplit("/", 1)[-1]))
                continue
            r.raise_for_status()
            if len(r.content) < 2000:
                out.append((code, "small %d" % len(r.content)))
                continue
            open(p, "wb").write(r.content)
            out.append((code, "200 %d" % len(r.content)))
        except Exception as e:
            out.append((code, "ERR " + str(e)[:40]))
    return out


todo = [c for c in codes if not (os.path.exists(os.path.join(DEST, c + ".png")) and
                                 os.path.getsize(os.path.join(DEST, c + ".png")) > 2000)]
print("total", len(codes), "already", len(codes) - len(todo), "todo", len(todo), flush=True)
if limit:
    todo = todo[:limit]

N = 6
chunks = [todo[i::N] for i in range(N)]
t0 = time.time()
with ThreadPoolExecutor(max_workers=N) as ex:
    for res in ex.map(worker, chunks):
        for code, st in res:
            status[code] = st
        print("chunk done", len(res), round(time.time() - t0, 1), "s", flush=True)
json.dump(status, open(STATUS, "w", encoding="utf-8"), ensure_ascii=False)
ok = sum(1 for v in status.values() if v.startswith("200") or v == "cached")
bad = {k: v for k, v in status.items() if not (v.startswith("200") or v == "cached")}
print("done", len(status), "ok", ok, "bad", len(bad))
for k, v in list(bad.items())[:25]:
    print("  ", k, v)
