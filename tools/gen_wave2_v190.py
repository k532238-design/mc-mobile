# -*- coding: utf-8 -*-
"""v1.9.0 — 레드 스컬의 부상(trors) 데이터 병합.

MarvelCDB 공개 API(tools/data/wave2/trors.json)의 수치를 그대로 쓰고,
이름·효과문은 wave2_ko / wave2_enc_ko 의 한국어 문구를 쓴다.
"""
import json, os, sys, collections

ROOT = os.path.dirname(os.path.abspath(__file__))
DATA = os.path.join(ROOT, "..", "MarvelChampionsPC.Engine", "Data", "cards.json")
sys.path.insert(0, ROOT)
import wave2_ko as KO
import wave2_enc_ko as ENC

TYPE_MAP = {
    "hero": "Hero", "alter_ego": "AlterEgo", "ally": "Ally", "event": "Event",
    "upgrade": "Upgrade", "support": "Support", "resource": "Resource",
    "obligation": "Obligation", "villain": "Villain", "main_scheme": "MainScheme",
    "side_scheme": "SideScheme", "minion": "Minion", "treachery": "Treachery",
    "attachment": "Attachment", "environment": "Environment",
}

TRANS = {}
TRANS.update(KO.HERO)
TRANS.update(KO.CAMPAIGN)
TRANS.update(ENC.ENCOUNTER)

# 캠페인 카드만 따로 표시하기 위한 집합
CAMPAIGN_CODES = set(KO.CAMPAIGN.keys())
SKIP = {"10098",          # 캠페인 안내용 중복 카드(Shang-Chi) — 조우본 04098 로 처리
        # A면(a 접미사) 중복 레코드 — 실제 A면은 b 접미사 코드(04061b 등)이고, 숫자 코드는 B면이다.
        "04061a", "04062a", "04063a", "04079a", "04096a", "04112a", "04113a", "04128a", "04129a"}

HEROES = [
    dict(key="hawkeye", ko="호크아이", sub="클린트 바튼", faction="지휘",
         hero="04001a", alter="04001b", deck="hawkeye-leadership", obligation="04026",
         nemesis={"minion": "04027", "scheme": "04028"}, pack="wave2"),
    dict(key="spider-woman", ko="스파이더우먼", sub="제시카 드류", faction="공격+정의",
         hero="04031a", alter="04031b", deck="spider-woman-aggression-justice", obligation="04053",
         nemesis={"minion": "04054", "scheme": "04055"}, pack="wave2"),
]

SIGNATURE = {
    "hawkeye-leadership": [("04002", 1), ("04003", 1), ("04004", 1), ("04005", 2), ("04006", 2),
                           ("04007", 2), ("04008", 2), ("04009", 2), ("04010", 2)],
    "spider-woman-aggression-justice": [("04032", 1), ("04033", 2), ("04034", 1), ("04035", 2),
                                        ("04036", 2), ("04037", 2), ("04038", 2), ("04039", 3)],
}

DECKS = {
    # 15(고유) + 17(지휘) + 8(공용) = 40
    "hawkeye-leadership": ("호크아이 — 지휘", "04001a", [
        ("04011", 1), ("04012", 1), ("04013", 1), ("04014", 1), ("04015", 3),
        ("04016", 3), ("04017", 3), ("04018", 2), ("04019", 2),
        ("04020", 1), ("04021", 1), ("04022", 3), ("04023", 1), ("04024", 1), ("04025", 1),
    ]),
    # 15(고유) + 11(공격) + 11(정의) + 3(공용) = 40
    "spider-woman-aggression-justice": ("스파이더우먼 — 공격·정의", "04031a", [
        ("04040", 1), ("04041", 2), ("04042", 2), ("04043", 3), ("04044", 3),
        ("04045", 1), ("04046", 2), ("04047", 3), ("04048", 2), ("04049", 3),
        ("04023", 1), ("04024", 1), ("04025", 1),
    ]),
}

MODULES = [
    ("hydra_assault", "하이드라 습격", "Hydra Assault", ["04145", "04146", "04147"]),
    ("weap_master", "무기 전문가", "Weapon Master", ["04148", "04149", "04150", "04151"]),
    ("hydra_patrol", "하이드라 순찰", "Hydra Patrol", ["04152", "04153", "04154"]),
]

SCENARIOS = [
    dict(key="crossbones", ko="크로스본즈", en="Crossbones", set="crossbones", order=1,
         villain={"normal": ["04058", "04059"], "expert": ["04059", "04060"]},
         main=[{"code": "04061", "threat": 3, "esc": 1, "lose": False},
               {"code": "04062", "threat": 6, "esc": 1, "lose": False},
               {"code": "04063", "threat": 5, "esc": 1, "lose": True}],
         fixedModules=["hydra_assault", "weap_master", "legions_of_hydra"]),
    dict(key="absorbing_man", ko="앱소빙 맨", en="Absorbing Man", set="absorbing_man", order=2,
         villain={"normal": ["04076", "04077"], "expert": ["04077", "04078"]},
         main=[{"code": "04079", "threat": 12, "esc": 1, "lose": True}],
         fixedModules=["hydra_patrol"]),
    dict(key="taskmaster", ko="태스크마스터", en="Taskmaster", set="taskmaster", order=3,
         villain={"normal": ["04093", "04094"], "expert": ["04094", "04095"]},
         main=[{"code": "04096", "threat": 12, "esc": 1, "lose": True}],
         fixedModules=["hydra_patrol", "weap_master"]),
    dict(key="zola", ko="졸라", en="Zola", set="zola", order=4,
         villain={"normal": ["04109", "04110"], "expert": ["04110", "04111"]},
         main=[{"code": "04112", "threat": 6, "esc": 1, "lose": False},
               {"code": "04113", "threat": 8, "esc": 1, "lose": True}],
         fixedModules=["under_attack"]),
    dict(key="red_skull", ko="레드 스컬", en="Red Skull", set="red_skull", order=5,
         villain={"normal": ["04125", "04126"], "expert": ["04126", "04127"]},
         main=[{"code": "04128", "threat": 8, "esc": 1, "lose": False},
               {"code": "04129", "threat": 11, "esc": 1, "lose": True}],
         fixedModules=["hydra_assault", "hydra_patrol"]),
]


def res_list(c):
    out = []
    for key, name in (("resource_energy", "energy"), ("resource_mental", "mental"),
                      ("resource_physical", "physical"), ("resource_wild", "wild")):
        n = c.get(key) or 0
        out.extend([name] * int(n))
    return out


def num(c, name, default=0):
    v = c.get(name)
    return default if v is None else int(v)


def clean_text(s):
    if not s:
        return ""
    s = s.replace("<p>", "").replace("</p>", "")
    s = s.replace('<span class="icon-star" title="Star"></span>', "[star]")
    return s.strip()


def split_boost(c, tr):
    """영문 원문의 <hr /> 뒤 ★ 부스트 문단을 boostText 로 뺀다."""
    text = clean_text(c.get("text"))
    boost = clean_text(c.get("text") if c.get("text") else "")
    return text, boost


def build_entry(c, tr, pack):
    t = c["type_code"]
    setcode = c.get("card_set_code") or ""
    faction = c.get("faction_code") or "encounter"
    e = collections.OrderedDict()
    e["code"] = c["code"]
    e["ko"] = tr.get("ko") or c["name"]
    e["en"] = c["name"]
    stage = c.get("stage") or ""
    e["stage"] = "" if stage == "" else stage
    e["type"] = TYPE_MAP[t]
    e["set"] = setcode
    e["faction"] = "campaign" if c["code"] in CAMPAIGN_CODES else faction
    e["cost"] = -1 if c.get("cost") is None else int(c["cost"])
    e["atk"] = num(c, "attack")
    e["thw"] = num(c, "thwart")
    e["def"] = num(c, "defense")
    e["hp"] = num(c, "health")
    e["rec"] = num(c, "recover")
    e["sch"] = num(c, "scheme")
    e["threat"] = num(c, "threat")
    e["baseThreat"] = num(c, "base_threat")
    e["esc"] = num(c, "escalation_threat")
    e["boost"] = num(c, "boost")
    e["hand"] = num(c, "hand_size")
    e["hazard"] = num(c, "hazard")
    e["accel"] = 0
    e["qty"] = max(1, num(c, "quantity", 1))
    e["text"] = tr.get("text", "")
    e["textEn"] = clean_text(c.get("text"))
    e["traits"] = tr.get("traits") or c.get("traits") or ""
    e["res"] = res_list(c)
    e["flavor"] = tr.get("flavor", "")
    e["deckLimit"] = tr.get("deckLimit", 1 if c.get("is_unique") else 3)
    if c.get("is_unique"):
        e["unique"] = True
    if tr.get("guard") or "Guard." in (c.get("text") or ""):
        e["guard"] = True
    if tr.get("surge"):
        e["surge"] = True
    if tr.get("maxOne"):
        e["maxOne"] = True
    if tr.get("permanent") or "Permanent." in (c.get("text") or ""):
        e["permanent"] = True
    if tr.get("quickstrike") or "Quickstrike." in (c.get("text") or ""):
        e["quickstrike"] = True
    if c["code"] in CAMPAIGN_CODES and e["cost"] < 0:
        e["cost"] = 0            # 캠페인 업그레이드는 인쇄 비용 0
    if tr.get("piercing"):
        e["piercing"] = True
    if tr.get("ranged"):
        e["ranged"] = True
    inc = tr.get("incite") or 0
    if not inc and "Incite " in (c.get("text") or ""):
        try:
            inc = int((c.get("text") or "").split("Incite ")[1].split()[0].split(".")[0])
        except Exception:
            inc = 1
    if inc:
        e["incite"] = inc
    if tr.get("restricted") or "Restricted." in (c.get("text") or ""):
        e["restricted"] = True
    ret = num(c, "retaliate")
    if not ret:
        ret = {"04109": 1, "04110": 1, "04111": 1, "04130": 1, "04014": 1}.get(c["code"], 0)
    if ret:
        e["retaliate"] = ret
    counters = tr.get("counters")
    if counters:
        n, name = counters
        if n:
            e["defaultCounters"] = n
        e["counterName"] = name
    boost = tr.get("boostText")
    if boost:
        e["boostText"] = boost
    elif "<hr />" in (c.get("text") or ""):
        # 원문에 <hr /> 뒤 ★ 부스트 문단이 있으면 분리한다.
        tail = (c.get("text") or "").split("<hr />")[-1]
        tail = clean_text(tail)
        if "[star]" in tail:
            e["boostText"] = tail
    return e


def main():
    db = json.load(open(DATA, encoding="utf-8"), object_pairs_hook=collections.OrderedDict)
    cards = db["cards"]
    api = json.load(open(os.path.join(ROOT, "data", "wave2", "trors.json"), encoding="utf-8"))
    added = []

    def add(c):
        code = c["code"]
        if code in SKIP:
            return
        if code in cards:
            # 이미 있으면 건너뛴다(재실행 안전).
            return
        if code not in TRANS:
            raise SystemExit("번역 누락: " + code + " " + c["name"])
        cards[code] = build_entry(c, TRANS[code], "trors")
        if code in CAMPAIGN_CODES:
            cards[code]["campaignOnly"] = True
        added.append(code)

    for c in api:
        add(c)
        lc = c.get("linked_card")
        if lc:
            add(lc)

    # ── 영웅 덱
    heroes = {h["key"] for h in db["herodecks"]}
    for h in HEROES:
        if h["key"] in heroes:
            continue
        e = collections.OrderedDict()
        for k in ("key", "ko", "sub", "faction", "hero", "alter", "deck", "obligation"):
            e[k] = h[k]
        e["nemesis"] = collections.OrderedDict([("minion", h["nemesis"]["minion"]), ("scheme", h["nemesis"]["scheme"])])
        e["pack"] = h["pack"]
        db["herodecks"].append(e)

    # ── 추천 기본 덱
    for key, (ko, hero, entries) in DECKS.items():
        if key in db["decks"]:
            continue
        sig = SIGNATURE[key]
        full = collections.OrderedDict()
        for c, n in sig + entries:
            full[c] = full.get(c, 0) + n
        db["decks"][key] = collections.OrderedDict([
            ("ko", ko),
            ("entries", [collections.OrderedDict([("code", c), ("n", n)]) for c, n in full.items()]),
        ])
        print(f"deck {key}: signature {sum(n for _, n in sig)} + {sum(n for _, n in entries)} = {sum(full.values())}")

    # ── 모듈러
    have_mod = {m["key"] for m in db["modules"]}
    for key, ko, en, codes in MODULES:
        if key in have_mod:
            continue
        ent = []
        for code in codes:
            q = 1
            if code in cards:
                q = max(1, int(cards[code].get("qty", 1)))
            ent.append(collections.OrderedDict([("code", code), ("n", q)]))
        db["modules"].append(collections.OrderedDict([("key", key), ("ko", ko), ("en", en), ("entries", ent)]))

    # ── 시나리오
    scar = {s["key"] for s in db["scenarios"]}
    for s in SCENARIOS:
        if s["key"] in scar:
            continue
        entries = []
        for code, c in sorted(cards.items()):
            if c.get("set") != s["set"]:
                continue
            if c.get("type") in ("Villain", "MainScheme"):
                continue
            if c.get("campaignOnly"):
                continue
            # A면(1A/2A) 카드는 조우 덱에 넣지 않는다.
            entries.append(collections.OrderedDict([("code", code), ("n", max(1, int(c.get("qty", 1))))]))
        ent = collections.OrderedDict()
        ent["key"] = s["key"]
        ent["ko"] = s["ko"]
        ent["en"] = s["en"]
        ent["set"] = s["set"]
        ent["pack"] = "trors"
        ent["campaign"] = "redskull"
        ent["campaignOrder"] = s["order"]
        ent["setup"] = s["key"]
        ent["recommend"] = s["fixedModules"][0]
        ent["visibleBeforeUnlock"] = True
        if s["order"] == 1:
            ent["unlockAfter"] = "wrecking_crew"
        else:
            ent["unlockAfter"] = SCENARIOS[s["order"] - 2]["key"]
        ent["fixedModules"] = s["fixedModules"]
        ent["villain"] = collections.OrderedDict([
            ("normal", s["villain"]["normal"]),
            ("expert", s["villain"]["expert"]),
        ])
        ent["main"] = s["main"]
        ent["modules"] = s["fixedModules"][1:]
        ent["entries"] = entries
        db["scenarios"].append(ent)

    json.dump(db, open(DATA, "w", encoding="utf-8"), ensure_ascii=False, indent=1)
    open(os.path.join(ROOT, "data", "wave2", "newcodes.txt"), "w").write("\n".join(added))
    print("cards added:", len(added), "/ total", len(cards))
    print("scenarios:", len(db["scenarios"]), "modules:", len(db["modules"]), "heroes:", len(db["herodecks"]))


if __name__ == "__main__":
    main()
