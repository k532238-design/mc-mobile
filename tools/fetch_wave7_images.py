# -*- coding: utf-8 -*-
"""Wave 7 (NeXt Evolution 웨이브) 카드 이미지 다운로드 — 5개 팩.

  · next_evol (캠페인 박스) / psylocke / angel / x23 / deadpool
  · 카드 목록은 API 팩 엔드포인트(build/wave7_api/{pack}.json)에서 읽고,
    linked_card(뒷면·alter_ego 등) 코드도 함께 포함한다.
  · imagesrc 우선(https://marvelcdb.com{imagesrc}), 실패 시 /bundles/cards/{code}.png.
  · 가로형 419x300, 세로형 300x419 로 LANCZOS 리사이즈 후 256색 MEDIANCUT PNG 저장.
  · 끝에 누락/해상도/테두리 여백 전수 검사(--check).

사용: python3 tools/fetch_wave7_images.py [--check] [--codes 40001a,41001b]
"""
import io
import json
import os
import sys
import urllib.error
import urllib.request
from concurrent.futures import ThreadPoolExecutor

from PIL import Image

ROOT = os.path.dirname(os.path.abspath(__file__))
BASE = os.path.join(ROOT, "..")
DEST = os.path.join(BASE, "MarvelChampionsPC", "Assets", "Cards")
APIDIR = os.path.join(BASE, "build", "wave7_api")

PACKS = ["next_evol", "psylocke", "angel", "x23", "deadpool"]

UA = {"User-Agent": "Mozilla/5.0"}


def load_pack(pack):
    """팩의 카드 코드 → 카드 dict. linked_card 코드도 포함(중복 코드 제거)."""
    data = json.load(open(os.path.join(APIDIR, pack + ".json"), encoding="utf-8"))
    cards = {}
    for c in data:
        cards.setdefault(c["code"], c)
        lc = c.get("linked_card")
        if isinstance(lc, dict) and lc.get("code"):
            prev = cards.get(lc["code"])
            if prev is None or (not prev.get("imagesrc") and lc.get("imagesrc")):
                cards[lc["code"]] = dict(lc, pack_code=pack)
    return cards


PACK_CARDS = {p: load_pack(p) for p in PACKS}
ALL_CODES = sorted({c for p in PACKS for c in PACK_CARDS[p]})


def pack_of(code):
    for p in PACKS:
        if code in PACK_CARDS[p]:
            return p
    return "?"


def card_of(code):
    for p in PACKS:
        if code in PACK_CARDS[p]:
            return PACK_CARDS[p][code]
    return {}


def fetch(code):
    path = os.path.join(DEST, code + ".png")
    if os.path.exists(path):
        return ("skip", code)
    src = (card_of(code) or {}).get("imagesrc")
    urls = []
    if src:
        urls.append(src if src.startswith("http") else "https://marvelcdb.com" + src)
    urls.append("https://marvelcdb.com/bundles/cards/%s.png" % code)
    data, err = None, ""
    for url in urls:
        try:
            req = urllib.request.Request(url, headers=UA)
            data = urllib.request.urlopen(req, timeout=30).read()
            break
        except Exception as e:
            err = "%s %s" % (url.rsplit("/", 1)[-1], e)
    if data is None:
        return ("fail", code + " :: " + err)
    try:
        im = Image.open(io.BytesIO(data)).convert("RGB")
    except Exception as e:
        return ("fail", code + " :: not image " + str(e))
    target = (419, 300) if im.size[0] > im.size[1] else (300, 419)
    if im.size != target:
        im = im.resize(target, Image.LANCZOS)
    im.info = {}   # 원본 tRNS 등 부가 정보 제거(P 모드 저장 오류 방지)
    im.quantize(colors=256, method=Image.MEDIANCUT).save(path, optimize=True)
    return ("ok", code)


def border_ratio(code):
    path = os.path.join(DEST, code + ".png")
    if not os.path.exists(path):
        return -1.0
    im = Image.open(path).convert("RGB")
    w, h = im.size
    px = im.load()
    total = 0
    white = 0
    for x in range(w):
        for y in list(range(2)) + list(range(h - 2, h)):
            r, g, b = px[x, y]
            total += 1
            if r > 240 and g > 240 and b > 240:
                white += 1
    for y in range(h):
        for x in list(range(2)) + list(range(w - 2, w)):
            r, g, b = px[x, y]
            total += 1
            if r > 240 and g > 240 and b > 240:
                white += 1
    return white / max(1, total)


def check(codes):
    missing = [c for c in codes if not os.path.exists(os.path.join(DEST, c + ".png"))]
    print("이미지 없음: %d" % len(missing))
    for c in missing:
        print("   ", c, pack_of(c), (card_of(c) or {}).get("type_code"), (card_of(c) or {}).get("name"))
    bad = []
    for c in codes:
        p = os.path.join(DEST, c + ".png")
        if not os.path.exists(p):
            continue
        if Image.open(p).size not in ((300, 419), (419, 300)):
            bad.append((c, Image.open(p).size))
    print("해상도 이상: %d" % len(bad))
    for c, s in bad:
        print("   ", c, s)
    borders = []
    for c in codes:
        r = border_ratio(c)
        if r >= 0:
            borders.append((c, r))
    high = [(c, r) for c, r in borders if r > 0.05]
    print("테두리 흰 여백 5%% 초과: %d" % len(high))
    for c, r in sorted(high, key=lambda t: -t[1]):
        print("   ", c, "%.3f" % r)


def fetch_one(code, path):
    """한 장 받아 PNG 로 저장. (status, code) — status: ok / skip / 404 / err:..."""
    if os.path.exists(path):
        return ("skip", code)
    src = (card_of(code) or {}).get("imagesrc")
    urls = []
    if src:
        urls.append(src if src.startswith("http") else "https://marvelcdb.com" + src)
    urls.append("https://marvelcdb.com/bundles/cards/%s.png" % code)
    data, last = None, "none"
    for url in urls:
        try:
            req = urllib.request.Request(url, headers=UA)
            data = urllib.request.urlopen(req, timeout=30).read()
            break
        except urllib.error.HTTPError as e:
            last = str(e.code)
        except Exception as e:
            last = "err:%s" % e
    if data is None:
        return (last, code)
    try:
        im = Image.open(io.BytesIO(data)).convert("RGB")
    except Exception as e:
        return ("badimage", code)
    target = (419, 300) if im.size[0] > im.size[1] else (300, 419)
    if im.size != target:
        im = im.resize(target, Image.LANCZOS)
    im.info = {}
    im.quantize(colors=256, method=Image.MEDIANCUT).save(path, optimize=True)
    return ("ok", code)


def main_seq(budget):
    """병렬은 서버가 느려지므로 한 장씩(순차) 받는다. 시간 예산까지만."""
    import time
    t0 = time.time()
    nf_path = os.path.join(BASE, "build", "wave7_noimage.txt")
    no_image = set(l.strip() for l in open(nf_path) if l.strip()) if os.path.exists(nf_path) else set()
    todo = [c for c in ALL_CODES
            if not os.path.exists(os.path.join(DEST, c + ".png")) and c not in no_image]
    print("남은 %d장 / 예산 %ds (404 기록 %d장 제외)" % (len(todo), budget, len(no_image)))
    stats = {}
    for code in todo:
        if time.time() - t0 > budget:
            print("예산 소진 — 남은 %d장" % (len([c for c in todo if not os.path.exists(os.path.join(DEST, c + '.png'))])))
            break
        st, c = fetch_one(code, os.path.join(DEST, code + ".png"))
        stats[st] = stats.get(st, 0) + 1
        if st == "404":
            no_image.add(code)
            with open(nf_path, "w") as f:
                f.write("\n".join(sorted(no_image)) + "\n")
        if st not in ("ok", "skip"):
            print("  %s %s %s" % (st, c, (card_of(c) or {}).get("name")), flush=True)
        elif st == "ok":
            print("  ok %s" % c, flush=True)
    print("결과:", stats)
    print("남음:", len([c for c in ALL_CODES if not os.path.exists(os.path.join(DEST, c + '.png'))]))


def main():
    args = sys.argv[1:]
    if "--seq" in args:
        budget = 200
        if "--budget" in args:
            budget = int(args[args.index("--budget") + 1])
        main_seq(budget)
        return
    codes = ALL_CODES
    if "--codes" in args:
        codes = args[args.index("--codes") + 1].split(",")
    print("대상 %d장 — 팩별: %s" % (
        len(codes),
        ", ".join("%s %d" % (p, len(PACK_CARDS[p])) for p in PACKS)))
    with ThreadPoolExecutor(max_workers=6) as ex:
        results = list(ex.map(fetch, codes))
    ok = [r for r in results if r[0] == "ok"]
    sk = [r for r in results if r[0] == "skip"]
    bad = [r for r in results if r[0] == "fail"]
    print("ok %d · skip %d · fail %d" % (len(ok), len(sk), len(bad)))
    for r in bad:
        print("  FAIL", r[1])
    if "--check" in args:
        check(codes)


if __name__ == "__main__":
    main()
