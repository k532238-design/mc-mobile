# -*- coding: utf-8 -*-
"""번역용 카드 덤프 — 코드/종류/수치/특성/영문 본문/플레이버."""
import json, os

ROOT = os.path.dirname(os.path.abspath(__file__))
PACKS = ("mts", "hood", "nebu", "warm", "valk", "vision")
api = {}
for pack in PACKS:
    for c in json.load(open(os.path.join(ROOT, "data", "wave4", pack + ".json"), encoding="utf-8")):
        api[c["code"]] = c
        lc = c.get("linked_card") or {}
        if lc.get("code"):
            api.setdefault(lc["code"], lc)

out = []
for code in sorted(api):
    c = api[code]
    res = []
    for k, n in (("resource_energy", "E"), ("resource_mental", "M"), ("resource_physical", "P"), ("resource_wild", "W")):
        res += [n] * int(c.get(k) or 0)
    nums = " ".join("%s=%s" % (k, c.get(k)) for k in ("cost", "attack", "thwart", "defense", "health", "recover", "scheme", "base_threat", "threat", "hand_size")
                    if c.get(k) is not None)
    out.append("### %s | %s | set=%s | faction=%s | %s | res=%s | traits=%s" % (
        code, c.get("type_code"), c.get("card_set_code"), c.get("faction_code"), nums, "".join(res), c.get("traits")))
    if c.get("text"):
        out.append(c["text"].replace("\n", " ⏎ "))
    if c.get("flavor"):
        out.append("  flavor: " + c["flavor"].replace("\n", " "))
with open(os.path.join(ROOT, "data", "wave4", "dump.txt"), "w", encoding="utf-8") as f:
    f.write("\n".join(out))
print("lines", len(out))
