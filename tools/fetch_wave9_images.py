# -*- coding: utf-8 -*-
"""Wave 9 (Agents of S.H.I.E.L.D. 웨이브) 카드 이미지 다운로드 — 6개 팩.

  · aos (캠페인 박스) / bp (Black Panther/Shuri) / silk / falcon / winter / tt (Trickster Takeover)
  · 카드 목록은 API 팩 엔드포인트(build/wave9_api/{pack}.json)에서 읽고,
    linked_card(뒷면·alter_ego 등) 코드도 함께 포함한다.
  · imagesrc 우선(https://marvelcdb.com{imagesrc}), 실패 시 /bundles/cards/{code}.jpg → .png.
    (2025년 이후 팩은 MarvelCDB 번들 파일이 .jpg 다.)
  · 가로형 419x300, 세로형 300x419 로 LANCZOS 리사이즈 후 256색 MEDIANCUT PNG 저장.
  · 끝에 누락/해상도/테두리 여백 전수 검사(--check).

사용: python3 tools/fetch_wave9_images.py [--check] [--codes 50001a,51001b]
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
APIDIR = os.path.join(BASE, "build", "wave9_api")

PACKS = ["aos", "bp", "silk", "falcon", "winter", "tt"]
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
NOIMAGE_TXT = os.path.join(BASE, "build", "wave9_noimage.txt")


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


def get(url, tries=4):
    for i in range(tries):
        try:
            req = urllib.request.Request(url, headers=UA)
            return urllib.request.urlopen(req, timeout=40).read(), None
        except urllib.error.HTTPError as e:
            if e.code == 429:
                time.sleep(15 + 15 * i)
                continue
            return None, str(e.code)
        except Exception as e:
            time.sleep(3)
            return None, "err:%s" % e
    return None, "retries"


def save(code, data):
    im = Image.open(io.BytesIO(data)).convert("RGB")
    target = (419, 300) if im.size[0] > im.size[1] else (300, 419)
    if im.size != target:
        im = im.resize(target, Image.LANCZOS)
    im.info = {}
    im.quantize(colors=256, method=Image.MEDIANCUT).save(
        os.path.join(DEST, code + ".png"), optimize=True)


def fetch_one(code):
    path = os.path.join(DEST, code + ".png")
    if os.path.exists(path):
        return ("skip", code)
    src = (card_of(code) or {}).get("imagesrc")
    urls = []
    if src:
        urls.append(src if src.startswith("http") else "https://marvelcdb.com" + src)
    else:
        # imagesrc 가 없는 카드는 MarvelCDB 에 스캔 자체가 없다(HoH 로 넘김).
        # 404 응답이 20초씩 걸려 예산을 낭비하므로 번들 추측 경로는 건너뛴다.
        return ("noimg", code)
    urls.append("https://marvelcdb.com/bundles/cards/%s.jpg" % code)
    last = "none"
    for url in urls:
        data, err = get(url)
        if data is None:
            last = err
            continue
        try:
            save(code, data)
        except Exception as e:
            last = "badimage:%s" % e
            continue
        return ("ok", code)
    return (last, code)


def border_ratio(code):
    path = os.path.join(DEST, code + ".png")
    if not os.path.exists(path):
        return -1.0
    im = Image.open(path).convert("RGB")
    w, h = im.size
    px = im.load()
    total = white = 0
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


def main():
    args = sys.argv[1:]
    codes = ALL_CODES
    if "--codes" in args:
        codes = args[args.index("--codes") + 1].split(",")
    budget = None
    if "--budget" in args:
        budget = int(args[args.index("--budget") + 1])
    threads = 1
    if "--threads" in args:
        threads = int(args[args.index("--threads") + 1])
    print("대상 %d장 — 팩별: %s" % (
        len(codes), ", ".join("%s %d" % (p, len(PACK_CARDS[p])) for p in PACKS)))
    no_image = set()
    stats = {}
    t0 = time.time()
    if threads > 1:
        from concurrent.futures import ThreadPoolExecutor, as_completed
        todo = [c for c in codes if not os.path.exists(os.path.join(DEST, c + ".png"))]
        print("병렬 %d스레드 — 남은 %d장" % (threads, len(todo)))
        with ThreadPoolExecutor(max_workers=threads) as ex:
            futs = {ex.submit(fetch_one, c): c for c in todo}
            for fu in as_completed(futs):
                st, c = fu.result()
                stats[st] = stats.get(st, 0) + 1
                if st not in ("ok", "skip"):
                    no_image.add(c)
                    print("  %s %s %s %s" % (st, c, (card_of(c) or {}).get("type_code"), (card_of(c) or {}).get("name")), flush=True)
                elif st == "ok":
                    print("  ok %s" % c, flush=True)
                if budget and time.time() - t0 > budget:
                    print("예산 소진")
                    break
        codes = todo
    else:
        for code in codes:
            if budget and time.time() - t0 > budget:
                print("예산 소진 — 남은 %d장" % len([c for c in codes if not os.path.exists(os.path.join(DEST, c + '.png'))]))
                break
            st, c = fetch_one(code)
            stats[st] = stats.get(st, 0) + 1
            if st not in ("ok", "skip"):
                no_image.add(code)
                print("  %s %s %s %s" % (st, c, (card_of(c) or {}).get("type_code"), (card_of(c) or {}).get("name")), flush=True)
            elif st == "ok":
                print("  ok %s" % c, flush=True)
    if no_image:
        prev = set()
        if os.path.exists(NOIMAGE_TXT):
            prev = set(l.strip() for l in open(NOIMAGE_TXT) if l.strip())
        with open(NOIMAGE_TXT, "w") as f:
            f.write("\n".join(sorted(prev | no_image)) + "\n")
    print("결과:", stats)
    print("남음:", len([c for c in codes if not os.path.exists(os.path.join(DEST, c + '.png'))]))
    if "--check" in args:
        check(codes)


if __name__ == "__main__":
    main()
