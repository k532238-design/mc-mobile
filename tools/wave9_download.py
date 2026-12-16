# -*- coding: utf-8 -*-
"""Wave 9 원본 이미지 병렬 다운로드 + 규격화 (MarvelCDB / Hall of Heroes 공용).

  · codes 파일(한 줄에 코드 하나)을 읽어, 각 코드의 원본을 RAW/{code}.{ext} 에 받는다.
  · URL 후보는 build/wave9_hoh_candidates.json (code → [url,...]) 또는 MarvelCDB imagesrc.
  · 받은 원본을 419x300(가로)/300x419(세로) LANCZOS 리사이즈, 256색 MEDIANCUT PNG 로
    Assets/Cards/{code}.png 에 저장.
  · 서버 응답이 느리거나 429/타임아웃이면 재시도(최대 --tries). --minutes 로 시간 예산.

사용: python3 tools/wave9_download.py --codes build/wave9_missing_cdb.txt --source cdb --threads 6 --minutes 4
"""
import io
import json
import os
import sys
import time
import urllib.error
import urllib.request
from concurrent.futures import ThreadPoolExecutor, as_completed

from PIL import Image

ROOT = os.path.dirname(os.path.abspath(__file__))
BASE = os.path.normpath(os.path.join(ROOT, ".."))
DEST = os.path.join(BASE, "MarvelChampionsPC", "Assets", "Cards")
RAW = os.path.join(BASE, "build", "wave9_raw")
CAND = os.path.join(BASE, "build", "wave9_hoh_candidates.json")
UA = {"User-Agent": "Mozilla/5.0"}
LOCK = None

try:
    import threading
    LOCK = threading.Lock()
except Exception:
    pass


def norm(code, data, path):
    im = Image.open(io.BytesIO(data)).convert("RGB")
    target = (419, 300) if im.size[0] > im.size[1] else (300, 419)
    if im.size != target:
        im = im.resize(target, Image.LANCZOS)
    im.info = {}
    im.quantize(colors=256, method=Image.MEDIANCUT).save(path, optimize=True)


def get(url, timeout=25):
    req = urllib.request.Request(url, headers=UA)
    return urllib.request.urlopen(req, timeout=timeout).read()


def urls_for(code, source, cand):
    if source == "hoh":
        return cand.get(code, [])
    out = []
    try:
        cards = json.load(open(os.path.join(BASE, "build", "wave9_api_all.json"), encoding="utf-8"))
        src = (cards.get(code) or {}).get("imagesrc")
        if src:
            out.append(src if src.startswith("http") else "https://marvelcdb.com" + src)
    except Exception:
        pass
    out.append("https://marvelcdb.com/bundles/cards/%s.jpg" % code)
    return out


def work(code, urls, tries):
    out = os.path.join(DEST, code + ".png")
    if os.path.exists(out):
        return ("skip", code, 0)
    last = "none"
    t0 = time.time()
    for attempt in range(tries):
        for url in urls:
            try:
                data = get(url)
            except urllib.error.HTTPError as e:
                last = str(e.code)
                if e.code == 429:
                    time.sleep(5 + 5 * attempt)
                continue
            except Exception as e:
                last = "err:%s" % type(e).__name__
                time.sleep(1 + attempt)
                continue
            try:
                norm(code, data, out)
            except Exception as e:
                last = "bad:%s" % e
                continue
            return ("ok", code, time.time() - t0)
        time.sleep(1 + attempt)
    return (last, code, time.time() - t0)


def main():
    a = sys.argv[1:]
    codes_path = a[a.index("--codes") + 1]
    source = a[a.index("--source") + 1] if "--source" in a else "cdb"
    threads = int(a[a.index("--threads") + 1]) if "--threads" in a else 6
    minutes = float(a[a.index("--minutes") + 1]) if "--minutes" in a else 4.0
    tries = int(a[a.index("--tries") + 1]) if "--tries" in a else 5
    os.makedirs(RAW, exist_ok=True)
    cand = json.load(open(CAND, encoding="utf-8")) if os.path.exists(CAND) else {}
    codes = [l.strip() for l in open(codes_path) if l.strip()]
    todo = [c for c in codes if not os.path.exists(os.path.join(DEST, c + ".png"))]
    print("대상 %d · 남음 %d · source=%s threads=%d" % (len(codes), len(todo), source, threads), flush=True)
    t0 = time.time()
    deadline = t0 + minutes * 60
    stats = {}
    i = 0
    while i < len(todo) and time.time() < deadline:
        if "--all" in a:
            chunk = todo[i:]
        else:
            chunk = todo[i:i + threads * 2]
        i += len(chunk)
        with ThreadPoolExecutor(max_workers=threads) as ex:
            futs = {ex.submit(work, c, urls_for(c, source, cand), tries): c for c in chunk}
            for fu in as_completed(futs):
                st, c, dt = fu.result()
                stats[st] = stats.get(st, 0) + 1
                if st != "ok" and st != "skip":
                    print("  %s %s %.1fs" % (st, c, dt), flush=True)
        print("  [%d/%d] %.0fs  %s" % (i, len(todo), time.time() - t0, stats), flush=True)
    left = [c for c in codes if not os.path.exists(os.path.join(DEST, c + ".png"))]
    print("결과 %s · 남음 %d장" % (stats, len(left)))
    if left:
        print("남은 코드:", " ".join(left[:80]))


if __name__ == "__main__":
    main()
