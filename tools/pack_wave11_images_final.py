# -*- coding: utf-8 -*-
"""Wave 11 최종 배포 zip — 31장 보완분 + 전체 394장 분할.

  1) work/MarvelChampionsPC_wave11_images_missing31.zip  (누락 보완 31장만)
  2) work/MarvelChampionsPC_wave11_images_part1.zip ...   (전체 394장, 각 24.5MiB 이하)

  · 내부 경로: MarvelChampionsPC/Assets/Cards/{code}.png
  · 만든 뒤 testzip() + 엔트리별 CRC 를 원본 파일 zlib.crc32 와 대조한다.

사용: python3 tools/pack_wave11_images_final.py
"""
import json
import os
import time
import zipfile
import zlib

ROOT = os.path.dirname(os.path.abspath(__file__))
BASE = os.path.normpath(os.path.join(ROOT, ".."))
WORK = os.path.dirname(BASE)
CARDS = os.path.join(BASE, "MarvelChampionsPC", "Assets", "Cards")
APIDIR = os.path.join(BASE, "build", "wave11_api")
PACKS = ["fne", "jj", "luke_cage", "elektra", "iron_fist"]
LIMIT = 25_690_112
NOW = time.localtime()[:6]
OVERHEAD = 200

NEW31 = """63010 63011 63014 63021 63022 63028 63029 63030 63031 63032 63033
63034 63035 63036 63037 63038 63039 64009 64011 64014 64021 64023 64025
64026 64027 64028 64029 64030 64031 64032 64033""".split()


def load_cards():
    cards = {}
    for p in PACKS:
        for x in json.load(open(os.path.join(APIDIR, p + ".json"), encoding="utf-8")):
            cards.setdefault(x["code"], dict(x, pack_code=p))
            lc = x.get("linked_card")
            if isinstance(lc, dict) and lc.get("code"):
                cards.setdefault(lc["code"], dict(lc, pack_code=p))
    return cards


def ordered(cards):
    out = []
    for p in PACKS:
        out += sorted(c for c, v in cards.items() if v.get("pack_code") == p)
    return out


def write_zip(path, codes):
    with zipfile.ZipFile(path, "w", zipfile.ZIP_DEFLATED) as zf:
        for code in codes:
            info = zipfile.ZipInfo("MarvelChampionsPC/Assets/Cards/%s.png" % code, date_time=NOW)
            info.compress_type = zipfile.ZIP_DEFLATED
            with open(os.path.join(CARDS, code + ".png"), "rb") as f:
                zf.writestr(info, f.read())


def verify(path, codes):
    with zipfile.ZipFile(path) as zf:
        bad = zf.testzip()
        names = zf.namelist()
        crc_bad = []
        for code in codes:
            rel = "MarvelChampionsPC/Assets/Cards/%s.png" % code
            data = zf.read(rel)
            want = zlib.crc32(open(os.path.join(CARDS, code + ".png"), "rb").read()) & 0xFFFFFFFF
            if zlib.crc32(data) & 0xFFFFFFFF != want:
                crc_bad.append(code)
        total = sum(i.file_size for i in zf.infolist())
    return dict(bad=bad, n=len(names), uniq=len(set(names)), crc_bad=crc_bad, total=total, names=set(names))


def main():
    cards = load_cards()
    allc = ordered(cards)
    missing = [c for c in allc if not os.path.exists(os.path.join(CARDS, c + ".png"))]
    print("카드 %d장 · 이미지 %d장 · 없음 %d" % (len(allc), len(allc) - len(missing), len(missing)))

    # 1) 31장 zip
    p31 = os.path.join(WORK, "MarvelChampionsPC_wave11_images_missing31.zip")
    write_zip(p31, NEW31)
    v = verify(p31, NEW31)
    print("missing31 %s  %d bytes (%.2f MB)  %d장  testzip=%s  CRC불일치=%d  압축해제 %.2f MB"
          % (os.path.basename(p31), os.path.getsize(p31), os.path.getsize(p31) / 1e6,
             v["n"], v["bad"], len(v["crc_bad"]), v["total"] / 1e6))
    assert v["bad"] is None and not v["crc_bad"] and v["n"] == len(NEW31)

    # 2) 전체 분할 zip
    have = [c for c in allc if c not in missing]
    sizes = {}
    for c in have:
        data = open(os.path.join(CARDS, c + ".png"), "rb").read()
        co = zlib.compressobj(9)
        sizes[c] = len(co.compress(data) + co.flush())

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

    results = []
    for i, part in enumerate(parts, 1):
        out = os.path.join(WORK, "MarvelChampionsPC_wave11_images_part%d.zip" % i)
        while True:
            write_zip(out, part)
            if os.path.getsize(out) <= LIMIT or len(part) == 1:
                break
            last = part.pop()
            if i < len(parts):
                parts[i].insert(0, last)
            else:
                parts.append([last])
            print("  part%d 초과 → %s 다음 파트로" %
                  (i, last))
        v = verify(out, part)
        assert v["bad"] is None and not v["crc_bad"], (out, v["bad"], v["crc_bad"])
        results.append((out, os.path.getsize(out), len(part), part[0], part[-1], v["total"]))
        print("part%d %s  %d bytes (%.2f MB / %.2f MiB)  %d장  %s~%s  압축해제 %.2f MB  testzip=%s"
              % (i, os.path.basename(out), os.path.getsize(out), os.path.getsize(out) / 1e6,
                 os.path.getsize(out) / 2**20, len(part), part[0], part[-1],
                 v["total"] / 1e6, v["bad"]))

    # 전체 엔트리 검증
    seen = []
    for out, *_ in results:
        with zipfile.ZipFile(out) as zf:
            seen += zf.namelist()
    expect = set("MarvelChampionsPC/Assets/Cards/%s.png" % c for c in have)
    print("파트 %d개 · 엔트리 %d · 중복 %d · 빠짐 %d · 여분 %d · 한도초과 %d"
          % (len(results), len(seen), len(seen) - len(set(seen)),
             len(expect - set(seen)), len(set(seen) - expect),
             sum(1 for r in results if r[1] > LIMIT)))
    # 남은 옛 파트 파일 정리 안내
    existing = sorted(f for f in os.listdir(WORK)
                      if f.startswith("MarvelChampionsPC_wave11_images_part") and f.endswith(".zip"))
    stale = [f for f in existing if f not in [os.path.basename(r[0]) for r in results]]
    if stale:
        for f in stale:
            os.remove(os.path.join(WORK, f))
            print("오래된 파트 삭제:", f)


if __name__ == "__main__":
    main()
