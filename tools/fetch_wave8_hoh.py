# -*- coding: utf-8 -*-
"""Wave 8 — MarvelCDB 에 스캔이 없는 카드를 Hall of Heroes(hallofheroeslcg.com) 이미지로 보완한다.

  · build/wave8_hoh_candidates.json (코드 → HoH 업로드 URL 후보) 을 읽어
    후보 순서대로 받아 PNG 로 규격화(가로 419x300 / 세로 300x419, 256색 MEDIANCUT) 저장.
  · 서버가 429 를 주면 잠시 쉬고 다시 시도한다(순차 다운로드).

사용: python3 tools/fetch_wave8_hoh.py [--budget 240]
"""
import io
import json
import os
import sys
import time
import urllib.error
import urllib.request

from PIL import Image

ROOT = os.path.dirname(os.path.abspath(__file__))
BASE = os.path.normpath(os.path.join(ROOT, ".."))
DEST = os.path.join(BASE, "MarvelChampionsPC", "Assets", "Cards")
CAND = os.path.join(BASE, "build", "wave8_hoh_candidates.json")
RAW = os.path.join(BASE, "build", "wave8_raw")
UA = {"User-Agent": "Mozilla/5.0"}


def get(url, tries=4):
    for i in range(tries):
        try:
            req = urllib.request.Request(url, headers=UA)
            return urllib.request.urlopen(req, timeout=40).read()
        except urllib.error.HTTPError as e:
            if e.code == 429:
                time.sleep(20 + 20 * i)
                continue
            return None
        except Exception:
            time.sleep(3)
    return None


def save(code, data):
    im = Image.open(io.BytesIO(data)).convert("RGB")
    target = (419, 300) if im.size[0] > im.size[1] else (300, 419)
    if im.size != target:
        im = im.resize(target, Image.LANCZOS)
    im.info = {}
    im.quantize(colors=256, method=Image.MEDIANCUT).save(os.path.join(DEST, code + ".png"), optimize=True)
    with open(os.path.join(RAW, code + ".hoh.jpg"), "wb") as f:
        f.write(data)


def main():
    args = sys.argv[1:]
    budget = 240
    if "--budget" in args:
        budget = int(args[args.index("--budget") + 1])
    os.makedirs(RAW, exist_ok=True)
    cand = json.load(open(CAND, encoding="utf-8"))
    todo = [c for c in sorted(cand) if not os.path.exists(os.path.join(DEST, c + ".png"))]
    print("Hall of Heroes 보완 대상 %d장" % len(todo))
    ok, bad = [], []
    t0 = time.time()
    for code in todo:
        if time.time() - t0 > budget:
            print("예산 소진 — 남은 %d장" % len([c for c in todo if not os.path.exists(os.path.join(DEST, c + '.png'))]))
            break
        done = False
        for url in cand[code]:
            data = get(url)
            if not data:
                continue
            try:
                save(code, data)
            except Exception as e:
                print("  bad", code, url, e, flush=True)
                continue
            print("  ok", code, url.rsplit("/", 1)[-1],
                  Image.open(os.path.join(DEST, code + ".png")).size, flush=True)
            ok.append(code)
            done = True
            break
        if not done:
            bad.append(code)
            print("  FAIL", code, flush=True)
        time.sleep(1.0)
    print("완료 %d · 실패 %d" % (len(ok), len(bad)))
    if bad:
        print("실패:", bad)


if __name__ == "__main__":
    main()
