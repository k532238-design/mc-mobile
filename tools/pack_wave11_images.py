# -*- coding: utf-8 -*-
"""Wave 11(Defenders 웨이브) 카드 이미지를 25MB 이하 분할 zip 으로 묶는다.

  · 내부 경로: MarvelChampionsPC/Assets/Cards/{code}.png  (한 폴더에 풀면 그대로 합쳐짐)
  · 각 zip 은 25,690,112 bytes(=24.5MiB) 이하
  · 팩 순서(fne → jj → luke_cage → elektra → iron_fist) → 코드 오름차순으로 채운다.
  · 이미지가 없는 카드(공개 스캔 없음)는 건너뛰고 목록을 출력한다.
  · 만든 뒤 zipfile.testzip() 으로 무결성 확인 + 실제 크기/장수를 출력한다.

사용: python3 tools/pack_wave11_images.py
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
APIDIR = os.path.join(BASE, "build", "wave11_api")
PACKS = ["fne", "jj", "luke_cage", "elektra", "iron_fist"]
LIMIT = 25_690_112                            # 24.5 MiB
NOW = time.localtime()[:6]
OVERHEAD = 200                                # 엔트리당 헤더/중앙디렉터리 여유


def load_cards():
    cards = {}
    for p in PACKS:
        for x in json.load(open(os.path.join(APIDIR, p + ".json"), encoding="utf-8")):
            if x["code"] not in cards:
                cards[x["code"]] = dict(x, pack_code=p)
            lc = x.get("linked_card")
            if isinstance(lc, dict) and lc.get("code") and lc["code"] not in cards:
                cards[lc["code"]] = dict(lc, pack_code=p)
    return cards


def ordered_codes(cards):
    out = []
    for p in PACKS:
        out += sorted(c for c, v in cards.items() if v.get("pack_code") == p)
    return out


def comp_size(path):
    data = open(path, "rb").read()
    co = zlib.compressobj(9)
    return len(co.compress(data) + co.flush())


def main():
    cards = load_cards()
    codes = ordered_codes(cards)
    have, miss = [], []
    for c in codes:
        p = os.path.join(CARDS, c + ".png")
        (have if os.path.exists(p) else miss).append(c)
    print("이미지 %d장 / 카드 %d장 (없음 %d장)" % (len(have), len(codes), len(miss)))
    if miss:
        print("없음:", ",".join(miss))
    sizes = {c: comp_size(os.path.join(CARDS, c + ".png")) for c in have}
    print("원본 %.2f MB" % (sum(os.path.getsize(os.path.join(CARDS, c + ".png")) for c in have) / 1e6))

    parts, cur, cur_size = [], [], 22
    for c in have:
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
        out = os.path.join(WORK, "MarvelChampionsPC_wave11_images_part%d.zip" % i)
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
            last = part.pop()
            if i < len(parts):
                parts[i].insert(0, last)
            else:
                parts.append([last])
            print("  part%d 초과(%d bytes) → %s 다음 파트로" % (i, size, last))
        with zipfile.ZipFile(out) as zf:
            bad = zf.testzip()
            n = len(zf.namelist())
            names = zf.namelist()
            total = sum(x.file_size for x in zf.infolist())
        outs.append((out, os.path.getsize(out), n, bad, part[0], part[-1]))
        print("part%d %s  %d bytes (%.2f MB / %.2f MiB)  %d장  %s~%s  압축해제 %.2f MB  testzip=%s"
              % (i, os.path.basename(out), os.path.getsize(out), os.path.getsize(out) / 1e6,
                 os.path.getsize(out) / 2**20, n, part[0], part[-1], total / 1e6, bad))
        assert all(x.path if hasattr(x, "path") else True for x in [])
    print("총 %d개 파트, %d장" % (len(outs), sum(o[2] for o in outs)))
    # 전체 엔트리 합계 검증
    all_names = []
    for out, *_ in outs:
        with zipfile.ZipFile(out) as zf:
            all_names += zf.namelist()
    expect = set("MarvelChampionsPC/Assets/Cards/%s.png" % c for c in have)
    print("엔트리 중복:", len(all_names) - len(set(all_names)),
          "· 빠짐:", len(expect - set(all_names)), "· 여분:", len(set(all_names) - expect))


if __name__ == "__main__":
    main()
