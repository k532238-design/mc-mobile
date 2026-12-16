# -*- coding: utf-8 -*-
"""Wave 4 코드 목록 + 이미지 확보 가능성 점검."""
import json, os, re, urllib.request

ROOT = os.path.dirname(os.path.abspath(__file__))
PACKS = ("mts", "hood", "nebu", "warm", "valk", "vision")
DATA = os.path.join(ROOT, "..", "MarvelChampionsPC.Engine", "Data", "cards.json")

api, src = {}, {}
for pack in PACKS:
    for c in json.load(open(os.path.join(ROOT, "data", "wave4", pack + ".json"), encoding="utf-8")):
        api[c["code"]] = c
        if c.get("imagesrc"):
            src[c["code"]] = c["imagesrc"]
        lc = c.get("linked_card") or {}
        if lc.get("code"):
            api.setdefault(lc["code"], lc)
            if lc.get("imagesrc"):
                src.setdefault(lc["code"], lc["imagesrc"])

db = json.load(open(DATA, encoding="utf-8"))["cards"]


def norm(t):
    t = re.sub(r"<[^>]+>", "", t or "")
    return re.sub(r"\s+", " ", t).strip().lower()


existing = {}
for code, c in db.items():
    existing.setdefault((c.get("en", ""), norm(c.get("textEn", ""))), code)
byname = {}
for code, c in db.items():
    byname.setdefault(c.get("en", ""), []).append(code)

print("총 코드:", len(api), " imagesrc 있음:", len(src))
noimg = [c for c in api if c not in src]
print("imagesrc 없음:", len(noimg))
hit, miss = [], []
for code in sorted(noimg):
    c = api[code]
    key = (c.get("name", ""), norm(c.get("text")))
    if key in existing:
        hit.append((code, existing[key]))
    else:
        cands = byname.get(c.get("name", ""), [])
        miss.append((code, c.get("name"), c.get("type_code"), cands[:4]))

print("재판 대응(이름+본문):", len(hit))
print("대응 없음:", len(miss))
for m in miss:
    print("   ", m)
with open(os.path.join(ROOT, "data", "wave4", "codecheck.txt"), "w", encoding="utf-8") as f:
    f.write("\n".join(sorted(api)))
