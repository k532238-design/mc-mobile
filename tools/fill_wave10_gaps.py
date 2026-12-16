# -*- coding: utf-8 -*-
"""Wave 10 — Hall of Heroes 보완 + 재판/동일 카드 대체로 남은 이미지를 채운다.

입력
  · build/wave10_probe/*.jpg  : HoH 업로드 프로브(코드__YYYY-MM.jpg)
  · build/wave10_api/*.json   : 카드 목록(duplicate_of_code 조회)

처리 순서
  1) 프로브에서 코드가 정확히 일치하는 파일 → 규격화 저장
  2) 양면 카드(57005/57006/57044/57045)는 HoH에 앞면 1장만 있음 → a·b 양쪽에 같은 아트 사용
  3) duplicate_of_code 가 있으면 그 코드의 에셋 PNG를 바이트 복사(같은 카드)
  4) 그래도 남는 얼굴(56128b 등)은 같은 카드의 앞면 아트로 대체하고 내역 기록
"""
import json
import os
import shutil

from PIL import Image

BASE = os.path.normpath(os.path.join(os.path.dirname(os.path.abspath(__file__)), ".."))
DEST = os.path.join(BASE, "MarvelChampionsPC", "Assets", "Cards")
PROBE = os.path.join(BASE, "build", "wave10_probe")
PACKS = ["cw", "synthezoid", "wonder_man", "hercules"]
LOG = os.path.join(BASE, "build", "wave10_fill_log.json")


def load_cards():
    allc = {}
    for p in PACKS:
        for c in json.load(open(os.path.join(BASE, "build", "wave10_api", p + ".json"), encoding="utf-8")):
            allc.setdefault(c["code"], dict(c, pack_code=p))
            lc = c.get("linked_card")
            if isinstance(lc, dict) and lc.get("code"):
                allc.setdefault(lc["code"], dict(lc, pack_code=p))
    return allc


def save_png(code, path):
    im = Image.open(path).convert("RGB")
    target = (419, 300) if im.size[0] > im.size[1] else (300, 419)
    if im.size != target:
        im = im.resize(target, Image.LANCZOS)
    im.info = {}
    im.quantize(colors=256, method=Image.MEDIANCUT).save(
        os.path.join(DEST, code + ".png"), optimize=True)


def main():
    cards = load_cards()
    log = {"hoh": [], "twoface": [], "duplicate": [], "face_fallback": []}

    # 1) 프로브 정확 일치
    probe = {}
    for f in os.listdir(PROBE):
        try:
            Image.open(os.path.join(PROBE, f)).load()
        except Exception:
            continue
        code = f[:-4].split("__")[0]
        probe.setdefault(code, []).append(os.path.join(PROBE, f))

    missing = [l.strip() for l in open(os.path.join(BASE, "build", "wave10_missing.txt")) if l.strip()]
    for code in missing:
        if code in probe:
            save_png(code, probe[code][0])
            log["hoh"].append(code)

    # 2) 양면 카드 — 앞면만 있는 경우 a·b 같은 아트
    for front in ["57005", "57006", "57044", "57045"]:
        if front in probe and not os.path.exists(os.path.join(DEST, front + "b.png")):
            src = os.path.join(DEST, front + "a.png")
            if not os.path.exists(src):
                save_png(front + "a", probe[front][0])
                src = os.path.join(DEST, front + "a.png")
            shutil.copyfile(src, os.path.join(DEST, front + "b.png"))
            log["twoface"].append([front + "a", front + "b"])

    # 3) duplicate_of_code → 같은 카드 PNG 복사 (체인 허용)
    changed = True
    while changed:
        changed = False
        for code in missing:
            if os.path.exists(os.path.join(DEST, code + ".png")):
                continue
            dup = (cards.get(code) or {}).get("duplicate_of_code")
            if not dup:
                continue
            src = os.path.join(DEST, dup + ".png")
            if os.path.exists(src):
                shutil.copyfile(src, os.path.join(DEST, code + ".png"))
                log["duplicate"].append([code, dup])
                changed = True

    # 3b) 같은 카드(이름·타입 동일)인데 duplicate 표기가 없는 경우 (57005a 등)
    for code in missing:
        if os.path.exists(os.path.join(DEST, code + ".png")):
            continue
        me = cards.get(code) or {}
        for other, o in cards.items():
            if other == code or o.get("pack_code") == me.get("pack_code"):
                continue
            if o.get("name") == me.get("name") and o.get("type_code") == me.get("type_code"):
                p = os.path.join(DEST, other + ".png")
                if os.path.exists(p):
                    shutil.copyfile(p, os.path.join(DEST, code + ".png"))
                    log["duplicate"].append([code, other])
                    break

    # 4) 남은 얼굴 — 같은 카드 앞면 아트로 대체
    for code in missing:
        if os.path.exists(os.path.join(DEST, code + ".png")):
            continue
        base = code[:-1]
        alt = os.path.join(DEST, base + "a.png")
        if os.path.exists(alt):
            shutil.copyfile(alt, os.path.join(DEST, code + ".png"))
            log["face_fallback"].append([code, base + "a"])

    rest = [c for c in missing if not os.path.exists(os.path.join(DEST, c + ".png"))]
    print("보완:", {k: len(v) for k, v in log.items()})
    print("여전히 없음:", rest)
    json.dump(log, open(LOG, "w"), indent=1)


if __name__ == "__main__":
    main()
