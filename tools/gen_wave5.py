# -*- coding: utf-8 -*-
"""v3.2 — 사악한 동기(Wave 5) 1/3 데이터 병합.

MarvelCDB 공개 API(tools/data/wave5/*.json)의 수치를 그대로 쓰고,
이름·효과문은 ko_wave5_* 의 한국어 문구를 쓴다.

pack: sm(캠페인 박스) · nova · ironheart · spiderham · spdr
"""
import json, os, sys, collections, re

ROOT = os.path.dirname(os.path.abspath(__file__))
DATA = os.path.join(ROOT, "..", "MarvelChampionsPC.Engine", "Data", "cards.json")
sys.path.insert(0, ROOT)
import ko_wave5_gs as GS
import ko_wave5_sm_player as SP
import ko_wave5_sm_scen as SS
import ko_wave5_sm_mod as SM
import ko_wave5_nova as NV
import ko_wave5_ih as IH
import ko_wave5_sh as SH
import ko_wave5_spdr as DR

TYPE_MAP = {
    "hero": "Hero", "alter_ego": "AlterEgo", "ally": "Ally", "event": "Event",
    "upgrade": "Upgrade", "support": "Support", "resource": "Resource",
    "obligation": "Obligation", "villain": "Villain", "main_scheme": "MainScheme",
    "side_scheme": "SideScheme", "minion": "Minion", "treachery": "Treachery",
    "attachment": "Attachment", "environment": "Environment",
}

TRANS = {}
for mod in (GS, SP, SS, SM, NV, IH, SH, DR):
    TRANS.update(mod.CARDS)

PACKS = ["sm", "nova", "ironheart", "spiderham", "spdr"]

# 같은 카드의 A면(구성/셋업) 레코드 — 숫자 코드나 B면이 실제 플레이 면이다.
SKIP = {
    "27064a", "27076a", "27087a", "27088a", "27100a", "27101a", "27116a",
    # B면이 이미 숫자 코드(27064·27087·27088·27100)로 내려오는 중복 사본
    "27064b", "27087b", "27088b", "27100b",
}

# 재판 — 같은 영문명·같은 본문의 기존 카드 한국어를 그대로 복사한다.
REPRINTS = {
    "27013": "15030", "27020": "01088", "27021": "01089", "27022": "01090",
    "27039": "01008", "27045": "01064", "27051": "01088", "27052": "01089",
    "27053": "01090", "28011": "01052", "28015": "01055", "29019": "05032",
    "29021": "01072", "30015": "01061", "30016": "20013", "30017": "22015",
    "30018": "03032", "30022": "12024", "31018": "05017",
}

# MarvelCDB 팩 API 가 내려 주지 않는 면(수동 등록).
EXTRA = [
    dict(code="31002a", name="Peni Parker", type_code="alter_ego", card_set_code="spdr",
         faction_code="hero", health=14, recover=4, hand_size=4, quantity=1, traits="Civilian.",
         text="<i>Psychogenetic Compatibility</i> — <b>Setup</b>: Put SP//dr Suit into play, [[Inactive]] side faceup.\n"
              "<i>Maintenance</i> — <b>Alter-Ego Action</b>: Exhaust SP//dr Suit → draw 2 cards.",
         imagesrc="/bundles/cards/31002a.png"),
    dict(code="31002b", name="SP//dr", type_code="upgrade", card_set_code="spdr",
         faction_code="hero", quantity=1, traits="Interface. Pilot.",
         text="Permanent. This card's printed text box cannot be treated as if it were blank.\n"
              "<i>Suit Up!</i> — <b>Forced Interrupt</b>: When you flip to this side, flip SP//dr Suit to its [[Active]] side. "
              "Attach this card to SP//dr Suit, moving all counters on this cards or cards attached to this card to SP//dr Suit.",
         imagesrc="/bundles/cards/31002b.png"),
]

HEROES = [
    dict(key="ghost-spider", ko="고스트 스파이더", sub="그웬 스테이시", faction="보호",
         hero="27001a", alter="27001b", deck="ghost-spider-protection", obligation="27025",
         nemesis={"minion": "27027", "scheme": "27026"}, pack="sm"),
    dict(key="miles-morales", ko="스파이더맨", sub="마일즈 모랄레스", faction="정의",
         hero="27030a", alter="27030b", deck="miles-morales-justice", obligation="27056",
         nemesis={"minion": "27058", "scheme": "27057"}, pack="sm"),
    dict(key="nova", ko="노바", sub="샘 알렉산더", faction="공격",
         hero="28001a", alter="28001b", deck="nova-aggression", obligation="28021",
         nemesis={"minion": "28023", "scheme": "28022"}, pack="nova"),
    dict(key="ironheart", ko="아이언하트", sub="리리 윌리엄스", faction="지휘",
         hero="29001a", alter="29001b", deck="ironheart-leadership", obligation="29028",
         nemesis={"minion": "29030", "scheme": "29029"}, pack="ironheart"),
    dict(key="spider-ham", ko="스파이더햄", sub="피터 포커", faction="정의",
         hero="30001a", alter="30001b", deck="spider-ham-justice", obligation="30024",
         nemesis={"minion": "30026", "scheme": "30025"}, pack="spiderham"),
    dict(key="spdr", ko="SP//dr", sub="페니 파커", faction="보호",
         hero="31001a", alter="31002a", deck="spdr-protection", obligation="31025",
         nemesis={"minion": "31027", "scheme": "31026"}, pack="spdr"),
]

# 추천 기본 덱 — 영웅 시그니처 세트 + 동봉 성향/기본 카드. (정확히 40장)
DECKS = [
    ("ghost-spider-protection", "고스트 스파이더 — 보호", "27001a",
     ["27002", "27003", "27004", "27005", "27006", "27007", "27008", "27009"] +
     ["270%02d" % i for i in range(10, 25)]),
    ("miles-morales-justice", "스파이더맨(마일즈) — 정의", "27030a",
     ["27031", "27032", "27033", "27034", "27035", "27036", "27037", "27038", "27039"] +
     ["270%02d" % i for i in range(40, 56)]),
    ("nova-aggression", "노바 — 공격", "28001a",
     ["28002", "28003", "28004", "28005", "28006", "28007", "28008", "28009"] +
     ["280%02d" % i for i in range(10, 21)]),
    ("ironheart-leadership", "아이언하트 — 지휘", "29001a",
     ["29004", "29005", "29006", "29007", "29008", "29009", "29010", "29011", "29012", "29013"] +
     ["290%02d" % i for i in range(14, 28)]),
    ("spider-ham-justice", "스파이더햄 — 정의", "30001a",
     ["30002", "30003", "30004", "30005", "30006", "30007", "30008", "30009", "30010", "30011"] +
     ["300%02d" % i for i in range(12, 24)]),
    ("spdr-protection", "SP//dr — 보호", "31001a",
     ["31003", "31004", "31005", "31006", "31007", "31008", "31009", "31010", "31011", "31012", "31013"] +
     ["310%02d" % i for i in range(14, 25)]),
]

MODULES = [
    ("city_in_chaos", "도시의 혼란", "City in Chaos", "city_in_chaos"),
    ("down_to_earth", "땅으로 내려오다", "Down to Earth", "down_to_earth"),
    ("goblin_gear", "고블린 장비", "Goblin Gear", "goblin_gear"),
    ("guerrilla_tactics", "게릴라 전술", "Guerrilla Tactics", "guerrilla_tactics"),
    ("osborn_tech", "오스본 기술", "Osborn Tech", "osborn_tech"),
    ("personal_nightmare", "개인적인 악몽", "Personal Nightmare", "personal_nightmare"),
    ("sinister_assault", "사악한 습격", "Sinister Assault", "sinister_assault"),
    ("symbiotic_strength", "심비오트의 힘", "Symbiotic Strength", "symbiotic_strength"),
    ("whispers_of_paranoia", "편집증의 속삭임", "Whispers of Paranoia", "whispers_of_paranoia"),
    ("armadillo", "아르마딜로", "Armadillo", "armadillo"),
    ("zzzax", "즈작스", "Zzzax", "zzzax"),
    ("inheritors", "인헤리터", "Inheritors", "inheritors"),
    ("ironspider_sinister", "아이언 스파이더의 시니스터 식스", "Iron Spider's Sinister Six", "ironspider_sinister"),
]

SCENARIOS = [
    dict(key="sandman", ko="샌드맨", en="Sandman", pack="sm",
         sets=["sandman", "city_in_chaos"], modular=["down_to_earth"],
         villain={"normal": ["27061", "27062"], "expert": ["27062", "27063"]},
         main=[{"code": "27064", "threat": 9, "esc": 1, "lose": True}], after="the_hood"),
    dict(key="venom", ko="베놈", en="Venom", pack="sm",
         sets=["venom", "symbiotic_strength"], modular=["down_to_earth"],
         villain={"normal": ["27073", "27074"], "expert": ["27074", "27075"]},
         main=[{"code": "27076b", "threat": 10, "esc": 1, "lose": True}], after="sandman"),
    dict(key="mysterio", ko="미스테리오", en="Mysterio", pack="sm",
         sets=["mysterio", "personal_nightmare"], modular=["whispers_of_paranoia"],
         villain={"normal": ["27084", "27085"], "expert": ["27085", "27086"]},
         main=[{"code": "27087", "threat": 8, "esc": 1, "lose": False},
               {"code": "27088", "threat": 9, "esc": 1, "lose": True}], after="venom"),
    dict(key="sinister_six", ko="시니스터 식스", en="Sinister Six", pack="sm",
         sets=["sinister_six", "guerrilla_tactics"], modular=[],
         villain={"normal": ["27094", "27095", "27096", "27097", "27098", "27099"],
                  "expert": ["27094", "27095", "27096", "27097", "27098", "27099"]},
         main=[{"code": "27100", "threat": 8, "esc": 1, "lose": False},
               {"code": "27101b", "threat": 7, "esc": 1, "lose": True}], after="mysterio"),
    dict(key="venom_goblin", ko="베놈 고블린", en="Venom Goblin", pack="sm",
         sets=["venom_goblin", "symbiotic_strength"], modular=["goblin_gear"],
         villain={"normal": ["27113", "27114"], "expert": ["27114", "27115"]},
         main=[{"code": "27117a", "threat": 11, "esc": 1, "lose": False}], after="sinister_six"),
]

# 인쇄 비용이 없는 카드(캠페인 업그레이드·아이덴티티 뒷면) — 데이터 검사는 cost ≥ 0 을 요구한다.
COST_ZERO = {
    "27182a", "27182b", "27183a", "27183b", "27184a", "27184b", "27185a", "27185b",
    "27186a", "27186b", "27187a", "27187b", "27188a", "27188b", "27189a", "27189b",
    "31001b", "31002b",
}

# 아이덴티티의 상태 카드(슈트 비활성 면·조종 업그레이드)는 덱 카드가 아니다 — 세트를 따로 두어
# DeckRules.Signature(영웅 세트 카드)에 끼지 않게 한다. 팩 귀속은 접두 번호(31)로 그대로 spdr 이다.
SET_OVERRIDE = {"31001b": "spdr_suit", "31002b": "spdr_suit"}

# 셋업으로 바로 놓이는 카드(조우 덱에 섞지 않는다)
SETUP_CODES = {"27065", "27077a", "27077b", "27102a", "27102b",
               "27116b", "27117b", "27118b", "27119b"}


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
    s = re.sub(r'<span class="icon-([a-z_]+)" title="[^"]*"></span>', r"[\1]", s)
    s = re.sub(r'<b class="card-traits"><i>([^<]+)</i></b>', r"[[\1]]", s)
    s = re.sub(r'<b class="card-traits">\s*<i>([^<]+)</i>\s*</b>', r"[[\1]]", s)
    return s.strip()


def split_boost(c):
    text = c.get("text") or ""
    if "<hr />" not in text:
        return clean_text(text), ""
    head, tail = text.split("<hr />", 1)
    tail = clean_text(tail)
    if "[star]" not in tail:
        return clean_text(text), ""
    return clean_text(head), tail


def build_entry(c, tr):
    e = collections.OrderedDict()
    code = c["code"]
    e["code"] = code
    e["ko"] = tr.get("ko") or c["name"]
    e["en"] = c["name"]
    stage = tr.get("stage", c.get("stage") or "")
    e["stage"] = "" if stage == "" else stage
    e["type"] = TYPE_MAP[c["type_code"]]
    e["set"] = SET_OVERRIDE.get(code, c.get("card_set_code") or "")
    faction = c.get("faction_code") or "encounter"
    e["faction"] = faction
    if code in COST_ZERO:
        e["cost"] = 0
    else:
        e["cost"] = tr["cost"] if "cost" in tr else (-1 if c.get("cost") is None else int(c["cost"]))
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
    en_text, en_boost = split_boost(c)
    text_ko = tr.get("text", "")
    if not text_ko and en_text:
        text_ko = en_text
    text_ko = text_ko.replace("[star] <b>", "[star]\n<b>")
    text_ko = re.sub(r"\n?\([^()]*네메시스 하수인\.?\)", "", text_ko)
    text_ko = text_ko.replace("([boost])", "[boost]")
    e["text"] = text_ko
    e["textEn"] = en_text
    e["traits"] = tr.get("traits") or c.get("traits") or ""
    e["res"] = res_list(c)
    e["flavor"] = tr.get("flavor", "")
    raw = c.get("text") or ""
    e["deckLimit"] = tr.get("deckLimit", 1 if c.get("is_unique") else 3)
    if c.get("is_unique"):
        e["unique"] = True
    if tr.get("guard") or re.search(r"(^|\n|\. )Guard\.", raw):
        e["guard"] = True
    if tr.get("surge") or re.search(r"(^|\n|\. )Surge\.", raw):
        e["surge"] = True
    if tr.get("maxOne") or "Max 1 per player" in raw:
        e["maxOne"] = True
    if tr.get("permanent") or "Permanent." in raw:
        e["permanent"] = True
    if tr.get("quickstrike") or "Quickstrike." in raw:
        e["quickstrike"] = True
    if tr.get("piercing") or re.search(r"(^|\n|\. )Piercing\.", raw):
        e["piercing"] = True
    if tr.get("ranged") or re.search(r"(^|\n|\. )Ranged\.", raw):
        e["ranged"] = True
    if tr.get("restricted") or "Restricted." in raw:
        e["restricted"] = True
    inc = tr.get("incite") or 0
    if not inc:
        m = re.search(r"Incite (\d+)", raw)
        if m:
            inc = int(m.group(1))
        elif "Incite" in raw:
            inc = 1
    if inc:
        e["incite"] = inc
    ret = tr.get("retaliate") or 0
    if not ret:
        m = re.search(r"Retaliate (\d+)", raw)
        if m:
            ret = int(m.group(1))
    if not ret and tr.get("retaliateFromKo"):
        m = re.search(r"보복 (\d+)", text_ko)
        if m:
            ret = int(m.group(1))
    if ret:
        e["retaliate"] = ret
    counters = tr.get("counters")
    if counters:
        n, name = counters
        if n:
            e["defaultCounters"] = n
        e["counterName"] = name
    boost = tr.get("boostText") or en_boost
    if boost:
        boost = re.sub(r"^\[star\]\s*<b>부스트</b>\s*:\s*", "", boost).strip()
        boost = re.sub(r"^<b>Boost</b>\s*:\s*", "", boost).strip()
        boost = re.sub(r"^<b>부스트</b>\s*:\s*", "", boost).strip()
        boost = re.sub(r"^\[star\]\s*", "", boost).strip()
        boost = boost.replace("([boost])", "[boost]")
        e["boostText"] = boost
    if faction == "campaign" or (c.get("card_set_code") or "") in (
            "bad_publicity", "community_service", "snitches_get_stitches", "shield_tech"):
        e["campaignOnly"] = True
    return e


def main():
    db = json.load(open(DATA, encoding="utf-8"), object_pairs_hook=collections.OrderedDict)
    cards = db["cards"]
    api = collections.OrderedDict()
    for pack in PACKS:
        for c in json.load(open(os.path.join(ROOT, "data", "wave5", pack + ".json"), encoding="utf-8")):
            api[c["code"]] = c
            lc = c.get("linked_card") or {}
            if lc.get("code") and lc["code"] not in api:
                api[lc["code"]] = lc
    for c in EXTRA:
        api[c["code"]] = c

    added, missing = [], []
    for code, c in api.items():
        if code in SKIP or code in cards:
            continue
        if code in REPRINTS:
            src = cards[REPRINTS[code]]
            tr = dict(ko=src["ko"], text=src["text"], flavor=src.get("flavor", ""))
            if src.get("boostText"):
                tr["boostText"] = src["boostText"]
        else:
            tr = TRANS.get(code)
        if tr is None:
            missing.append(code + " " + c.get("name", ""))
            continue
        cards[code] = build_entry(c, tr)
        added.append(code)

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
    for key, ko, hero, codes in DECKS:
        if key in db["decks"]:
            continue
        entries = collections.OrderedDict()
        for code in codes:
            if code not in cards:
                raise SystemExit("덱 카드 누락: %s %s" % (key, code))
            entries[code] = entries.get(code, 0) + max(1, int(cards[code].get("qty", 1)))
        total = sum(entries.values())
        if total != 40:
            raise SystemExit("덱 장수 오류: %s = %d장" % (key, total))
        db["decks"][key] = collections.OrderedDict([
            ("ko", ko),
            ("entries", [collections.OrderedDict([("code", c), ("n", n)]) for c, n in entries.items()]),
        ])
        print("deck %s: %d장" % (key, total))

    # ── 모듈러
    have_mod = {m["key"] for m in db["modules"]}
    for key, ko, en, setcode in MODULES:
        if key in have_mod:
            continue
        ent = []
        for code, c in sorted(cards.items()):
            if c.get("set") != setcode:
                continue
            if c.get("type") in ("Villain", "MainScheme", "Hero", "AlterEgo"):
                continue
            if c.get("campaignOnly"):
                continue
            if code in SETUP_CODES:
                continue
            ent.append(collections.OrderedDict([("code", code), ("n", max(1, int(c.get("qty", 1))))]))
        db["modules"].append(collections.OrderedDict([("key", key), ("ko", ko), ("en", en), ("entries", ent)]))

    # ── 시나리오
    scar = {s["key"] for s in db["scenarios"]}
    for s in SCENARIOS:
        if s["key"] in scar:
            continue
        entries = []
        for code, c in sorted(cards.items()):
            if c.get("set") not in s["sets"]:
                continue
            if c.get("type") in ("Villain", "MainScheme", "Hero", "AlterEgo"):
                continue
            if c.get("campaignOnly"):
                continue
            if code in SETUP_CODES:
                continue
            entries.append(collections.OrderedDict([("code", code), ("n", max(1, int(c.get("qty", 1))))]))
        ent = collections.OrderedDict()
        ent["key"] = s["key"]
        ent["ko"] = s["ko"]
        ent["en"] = s["en"]
        ent["set"] = s["sets"][0]
        ent["pack"] = s["pack"]
        ent["recommend"] = s["modular"][0] if s["modular"] else ""
        ent["visibleBeforeUnlock"] = False
        ent["unlockAfter"] = s["after"]
        ent["fixedModules"] = s["modular"]
        ent["villain"] = collections.OrderedDict([
            ("normal", s["villain"]["normal"]),
            ("expert", s["villain"]["expert"]),
        ])
        ent["main"] = s["main"]
        ent["modules"] = s["modular"]
        ent["entries"] = entries
        db["scenarios"].append(ent)

    json.dump(db, open(DATA, "w", encoding="utf-8"), ensure_ascii=False, indent=1)
    with open(os.path.join(ROOT, "data", "wave5", "newcodes.txt"), "w") as f:
        f.write("\n".join(added))
    print("cards added:", len(added), "/ total", len(cards))
    if missing:
        print("번역 누락:", len(missing))
        for m in missing:
            print("   ", m)
    print("scenarios:", len(db["scenarios"]), "modules:", len(db["modules"]), "heroes:", len(db["herodecks"]))


if __name__ == "__main__":
    main()
