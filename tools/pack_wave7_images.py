# -*- coding: utf-8 -*-
"""Wave 7 카드 이미지 416장을 25MB 이하 분할 zip 으로 묶는다.

  · 내부 경로: MarvelChampionsPC/Assets/Cards/{code}.png  (한 폴더에 풀면 그대로 합쳐짐)
  · 각 zip 은 24,500,000 bytes 이하 (25MB = 26,214,400 기준 안전 여유)
  · 팩 순서(next_evol → psylocke → angel → x23 → deadpool) → 코드 오름차순으로 채운다.
  · 만든 뒤 zipfile.testzip() 으로 무결성 확인 + 실제 크기/장수를 출력한다.

사용: python3 tools/pack_wave7_images.py
"""
import json
import os
import time
import zipfile
import zlib

ROOT = os.path.dirname(os.path.abspath(__file__))
BASE = os.path.normpath(os.path.join(ROOT, ".."))   # /workspace/work/MarvelChampionsPC
WORK = os.path.dirname(BASE)                         # /workspace/work
CARDS = os.path.join(BASE, "MarvelChampionsPC", "Assets", "Cards")
PACKS = ["next_evol", "psylocke", "angel", "x23", "deadpool"]
LIMIT = 24_500_000                            # 24.5MB (25MB = 26,214,400 이하 안전)
NOW = time.localtime()[:6]
OVERHEAD = 200                                # 엔트리당 헤더/중앙디렉터리 여유


def ordered_codes():
    cards = json.load(open(os.path.join(BASE, "build", "wave7_cards.json"), encoding="utf-8"))
    order = {}
    for p in PACKS:
        for c in sorted(k for k, v in cards.items() if v.get("pack_code") == p):
            order[c] = p
    # pack_code 가 없는(링크로만 들어온) 코드는 뒤에 붙인다
    for c in sorted(cards):
        order.setdefault(c, "?")
    seen, out = set(), []
    for c in order:
        if c not in seen:
            seen.add(c)
            out.append(c)
    return out, cards


def comp_size(path):
    data = open(path, "rb").read()
    co = zlib.compressobj(9)
    return len(co.compress(data) + co.flush())


def main():
    codes, cards = ordered_codes()
    sizes = {}
    for c in codes:
        p = os.path.join(CARDS, c + ".png")
        if not os.path.exists(p):
            raise SystemExit("없는 이미지: " + c)
        sizes[c] = comp_size(p)
    print("이미지 %d장, 원본 %.2f MB" % (len(codes), sum(os.path.getsize(os.path.join(CARDS, c + ".png")) for c in codes) / 1e6))

    parts, cur, cur_size = [], [], 22
    for c in codes:
        need = sizes[c] + OVERHEAD
        if cur and cur_size + need > LIMIT:
            parts.append(cur)
            cur, cur_size = [], 22
        cur.append(c)
        cur_size += need
    if cur:
        parts.append(cur)

    outs = []
    for i, part in enumerate(parts, 1):
        out = os.path.join(WORK, "MarvelChampionsPC_wave7_images_part%d.zip" % i)
        while True:
            with zipfile.ZipFile(out, "w", zipfile.ZIP_DEFLATED) as zf:
                for code in part:
                    rel = "MarvelChampionsPC/Assets/Cards/%s.png" % code
                    info = zipfile.ZipInfo(rel, date_time=NOW)
                    info.compress_type = zipfile.ZIP_DEFLATED
                    with open(os.path.join(CARDS, code + ".png"), "rb") as f:
                        zf.writestr(info, f.read())
            size = os.path.getsize(out)
            if size <= LIMIT or len(part) == 1:
                break
            # 실제 크기가 한도를 넘으면 마지막 장을 다음 파트로 넘기고 다시 만든다
            last = part.pop()
            if i < len(parts):
                parts[i].insert(0, last)
            else:
                parts.append([last])
            print("  part%d 초과(%d bytes) → %s 다음 파트로" % (i, size, last))
        with zipfile.ZipFile(out) as zf:
            bad = zf.testzip()
            n = len(zf.namelist())
        outs.append((out, os.path.getsize(out), n, bad, part[0], part[-1]))
        print("part%d %s  %d bytes (%.2f MB)  %d장  %s~%s  testzip=%s"
              % (i, os.path.basename(out), os.path.getsize(out), os.path.getsize(out) / 1e6, n, part[0], part[-1], bad))
    print("총 %d개 파트" % len(outs))


if __name__ == "__main__":
    main()
