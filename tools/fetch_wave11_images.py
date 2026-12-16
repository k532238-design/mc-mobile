# -*- coding: utf-8 -*-
"""Wave 11 (Defenders 웨이브) 카드 이미지 다운로드 — 5개 팩.

  · fne (Fear No Evil 캠페인 박스) / jj (Jessica Jones) / luke_cage / elektra / iron_fist
  · 카드 목록은 API 팩 엔드포인트(build/wave11_api/{pack}.json)에서 읽고,
    linked_card(뒷면·alter_ego 등) 코드도 함께 포함한다(중복 코드 제거).
  · 1순위 MarvelCDB: imagesrc(https://marvelcdb.com{imagesrc}), 실패 시 /bundles/cards/{code}.png|jpg
  · 2순위 Hall of Heroes: 팩 페이지 갤러리에서 코드 이름 이미지(접미사 변형 포함) 보완
  · 3순위 재판/기본 카드: duplicate_of_code 의 기존 에셋 PNG 를 그대로 복사
  · 가로형 419x300, 세로형 300x419 로 LANCZOS 리사이즈 후 256색 MEDIANCUT PNG 저장.

사용: python3 tools/fetch_wave11_images.py [--codes ...] [--check] [--budget SEC]
"""
import io
import json
import os
import re
import shutil
import sys
import time

import requests

from PIL import Image

ROOT = os.path.dirname(os.path.abspath(__file__))
BASE = os.path.normpath(os.path.join(ROOT, ".."))
DEST = os.path.join(BASE, "MarvelChampionsPC", "Assets", "Cards")
APIDIR = os.path.join(BASE, "build", "wave11_api")
RAW = os.path.join(BASE, "build", "wave11_raw")
LOG = os.path.join(BASE, "build", "wave11_fetch_log.json")
NOIMAGE_TXT = os.path.join(BASE, "build", "wave11_noimage.txt")

PACKS = ["fne", "jj", "luke_cage", "elektra", "iron_fist"]
HOH_PAGES = {
    "fne": "build/hoh_w11_fear-no-evil.html",
    "jj": "build/hoh_w11_jessica-jones.html",
    "luke_cage": "build/hoh_w11_luke-cage.html",
    "elektra": "build/hoh_w11_elektra.html",
    "iron_fist": "build/hoh_w11_iron_fist.html",
}
UA = {"User-Agent": "Mozilla/5.0"}


def load_pack(pack):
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


def norm(name):
    """HoH 이미지 파일명 → 카드 코드 비교용 정규화(접미사 변형 제거)."""
    n = name.strip()
    n = n.replace("&#8211;", " ").replace("&amp;#8211;", " ").replace("&#038;", "&")
    n = re.sub(r"\s*-?\s*copy(\s*\(\d\))?", "", n, flags=re.I)
    n = re.sub(r"[_\-]\d+$", "", n)
    n = re.sub(r"[^A-Za-z0-9]", "", n)
    return n.lower()


def hoh_index(pack):
    """팩 페이지 이미지 → {정규화 이름: [(면적, 가로여부, url)]}

    카드 코드로만 조회하므로 스플래시/스크린샷(제목이 mc60_…·screenshot 등)은 매칭되지 않는다.
    """
    path = os.path.join(BASE, HOH_PAGES[pack])
    html = open(path, encoding="utf-8", errors="replace").read()
    idx = {}
    for m in re.finditer(r"<img\b[^>]*>", html):
        tag = m.group(0)
        u = re.search(r'data-orig-file="([^"]+)"', tag) or re.search(r'\bsrc="([^"]+)"', tag)
        sz = re.search(r'data-orig-size="(\d+),(\d+)"', tag)
        ti = re.search(r'data-image-title="([^"]*)"', tag)
        if not u or not sz:
            continue
        url = u.group(1).replace("&#038;", "&").replace("&amp;", "&")
        if "wp-content/uploads/" not in url:
            continue
        w, h = int(sz.group(1)), int(sz.group(2))
        base = url.split("?")[0].rsplit("/", 1)[-1]
        base = re.sub(r"\.(jpg|png|jpeg)$", "", base, flags=re.I)
        horiz = w > h
        for key in (norm(base), norm(ti.group(1)) if ti else ""):
            if key:
                idx.setdefault(key, []).append((w * h, horiz, url))
    return idx


HOH = {}


SESS = requests.Session()
SESS.headers.update(UA)
ADAPTER = requests.adapters.HTTPAdapter(pool_connections=4, pool_maxsize=4, max_retries=0)
SESS.mount("https://", ADAPTER)


def get(url, tries=4, sleep_429=20):
    for i in range(tries):
        try:
            r = SESS.get(url, timeout=45)
            if r.status_code == 429:
                time.sleep(sleep_429 + sleep_429 * i)
                continue
            if r.status_code != 200 or not r.content:
                return None, str(r.status_code)
            return r.content, None
        except Exception as e:
            time.sleep(2)
            return None, "err:%s" % type(e).__name__
    return None, "retries"


def save(code, data, source):
    im = Image.open(io.BytesIO(data)).convert("RGB")
    target = (419, 300) if im.size[0] > im.size[1] else (300, 419)
    if im.size != target:
        im = im.resize(target, Image.LANCZOS)
    im.info = {}
    im.quantize(colors=256, method=Image.MEDIANCUT).save(
        os.path.join(DEST, code + ".png"), optimize=True)
    os.makedirs(RAW, exist_ok=True)
    ext = ".jpg" if data[:3] == b"\xff\xd8\xff" else ".png"
    with open(os.path.join(RAW, code + ext), "wb") as f:
        f.write(data)
    return source


def fetch_cdb(code):
    src = (card_of(code) or {}).get("imagesrc")
    urls = []
    if src:
        urls.append(src if src.startswith("http") else "https://marvelcdb.com" + src)
    urls += ["https://marvelcdb.com/bundles/cards/%s.png" % code,
             "https://marvelcdb.com/bundles/cards/%s.jpg" % code]
    last = "none"
    for url in urls:
        data, err = get(url, tries=2)
        if data is None:
            last = err
            continue
        try:
            return "cdb", save(code, data, "cdb:" + url)
        except Exception as e:
            last = "badimage:%s" % type(e).__name__
    return last, None


def fetch_hoh(code):
    pack = pack_of(code)
    if pack not in HOH:
        HOH[pack] = hoh_index(pack)
    want_horiz = (card_of(code) or {}).get("type_code") == "main_scheme"
    cands = HOH[pack].get(norm(code), [])
    # 카드 방향과 같은 후보를 먼저, 그다음 면적 큰 순
    cands = sorted(cands, key=lambda t: (t[1] != want_horiz, -t[0]))
    for _, _, url in cands:
        data, err = get(url)
        if data is None:
            continue
        try:
            return "hoh", save(code, data, "hoh:" + url)
        except Exception:
            continue
        finally:
            time.sleep(1.2)
    return ("none" if not cands else "hohfail"), None


def copy_dup(code):
    dc = (card_of(code) or {}).get("duplicate_of_code")
    if not dc:
        return False
    src = os.path.join(DEST, dc + ".png")
    if not os.path.exists(src):
        return False
    shutil.copyfile(src, os.path.join(DEST, code + ".png"))
    return True


def main():
    args = sys.argv[1:]
    codes = ALL_CODES
    if "--codes" in args:
        codes = args[args.index("--codes") + 1].split(",")
    budget = None
    if "--budget" in args:
        budget = int(args[args.index("--budget") + 1])
    if "--only-missing" in args:
        pass
    print("대상 %d장 — 팩별: %s" % (
        len(codes), ", ".join("%s %d" % (p, len(PACK_CARDS[p])) for p in PACKS)))
    log = {}
    if os.path.exists(LOG):
        log = json.load(open(LOG, encoding="utf-8"))
    stats = {}
    t0 = time.time()
    pending = [c for c in codes if not os.path.exists(os.path.join(DEST, c + ".png"))]
    print("이미 있음 %d · 받을 카드 %d" % (len(codes) - len(pending), len(pending)))
    for code in pending:
        if budget and time.time() - t0 > budget:
            print("예산 소진 — 남은 %d장" % len(
                [c for c in pending if not os.path.exists(os.path.join(DEST, c + '.png'))]))
            break
        st, src = fetch_cdb(code) if "--hoh-only" not in args else ("hohonly", None)
        if src is None:
            st2, src = fetch_hoh(code)
            if src is not None:
                st, src = st2, src
        if src is None:
            if copy_dup(code):
                st, src = "dup", "dup:" + card_of(code)["duplicate_of_code"]
        stats[st] = stats.get(st, 0) + 1
        log[code] = src if src else "MISSING"
        if len(log) % 10 == 0:
            json.dump(log, open(LOG, "w", encoding="utf-8"), ensure_ascii=False, indent=1, sort_keys=True)
        if src:
            print("  %s %s %s" % (st, code, src.rsplit('/', 1)[-1]), flush=True)
        else:
            print("  MISS %s %s %s" % (code, (card_of(code) or {}).get("type_code"),
                                       (card_of(code) or {}).get("name")), flush=True)
        time.sleep(0.05)
    # 재판 대체 2차: 이번 웨이브 안에서 뒤늦게 받아진 원본으로 채우기
    for _ in range(3):
        filled = [c for c in codes if not os.path.exists(os.path.join(DEST, c + ".png")) and copy_dup(c)]
        if not filled:
            break
        for c in filled:
            log[c] = "dup:" + card_of(c)["duplicate_of_code"]
            stats["dup"] = stats.get("dup", 0) + 1
            print("  dup(late) %s <- %s" % (c, card_of(c)["duplicate_of_code"]), flush=True)
    json.dump(log, open(LOG, "w", encoding="utf-8"), ensure_ascii=False, indent=1, sort_keys=True)
    missing = [c for c in codes if not os.path.exists(os.path.join(DEST, c + ".png"))]
    print("결과:", stats)
    print("남음: %d" % len(missing))
    with open(NOIMAGE_TXT, "w") as f:
        f.write("\n".join(missing) + ("\n" if missing else ""))
    if "--check" in args:
        check(codes)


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
        s = Image.open(p).size
        if s not in ((300, 419), (419, 300)):
            bad.append((c, s))
    print("해상도 이상: %d" % len(bad))
    for c, s in bad:
        print("   ", c, s)
    high = []
    for c in codes:
        if c in missing:
            continue
        r = border_ratio(c)
        if r > 0.05:
            high.append((c, r))
    print("테두리 흰 여백 5%% 초과: %d" % len(high))
    for c, r in sorted(high, key=lambda t: -t[1])[:40]:
        print("   ", c, "%.3f" % r)


if __name__ == "__main__":
    main()
