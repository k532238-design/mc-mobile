#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""
cards.json ↔ 엔진·핸들러 자동 감사기 (v3.8)

영문 원문(textEn)에 적힌 키워드·비용·제한·수치가
  · cards.json 플래그(데이터),
  · 한글 본문(text),
  · Cards/Handlers/*.cs 등록,
  · 엔진 코드의 카드 참조
중 어디에서도 처리되지 않는 카드를 정적으로 찾아낸다.

실행:
    python3 tools/audit_card_rules.py            # 리포트만 생성(항상 exit 0)
    python3 tools/audit_card_rules.py --strict   # 새 오류가 있으면 exit 1

산출물:
    build/RULE_AUDIT_REPORT.md   사람이 읽는 요약·상세 리포트
    build/rule_audit.json        테스트 연동용 기계 판독 요약

이 감사기는 카드 로직을 고치지 않는다. 코어 엔진/기존 카드의 문제는 보고만 한다.
"""

import json
import os
import re
import sys
import glob
import datetime

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
PROJ = ROOT  # 이 스크립트는 <프로젝트>/tools/ 에 있다
CARDS_PATH = os.environ.get("AUDIT_CARDS_PATH") or os.path.join(PROJ, "MarvelChampionsPC.Engine", "Data", "cards.json")
EFFECTS_PATH = os.path.join(PROJ, "MarvelChampionsPC.Engine", "Data", "card_effects.json")
BUILD_DIR = os.path.join(PROJ, "build")
REPORT_PATH = os.environ.get("AUDIT_REPORT_PATH") or os.path.join(BUILD_DIR, "RULE_AUDIT_REPORT.md")
JSON_PATH = os.environ.get("AUDIT_JSON_PATH") or os.path.join(BUILD_DIR, "rule_audit.json")
BASELINE_PATH = os.path.join(PROJ, "tools", "rule_audit_baseline.json")
# v3.8.2 — 조우 카드 인쇄 아이콘 4종 기준표(MarvelCDB 덤프에서 생성).
#   tools/fix_v382_data.py --reference 로 다시 만든다.
SCHEME_ICON_REF_PATH = os.path.join(PROJ, "tools", "scheme_icons_reference.json")
SCHEME_ICONS = [("hazard", "수렁"), ("crisis", "위기"), ("accel", "가속"), ("amplify", "증폭")]

# 조우 쪽 카드는 Wave5Keywords 가 코드와 무관하게 첫 줄의 인쇄 키워드를 읽는다(v3.7 0-12).
ENCOUNTER_TYPES = {"Villain", "MainScheme", "SideScheme", "Minion", "Attachment", "Environment", "Treachery"}
PLAYER_TYPES = {"Ally", "Event", "Upgrade", "Support"}
WAVE5_PREFIX = ("27", "28", "29", "30", "31")

# 영문 인쇄 키워드 → cards.json/CardDef 플래그, 한글 표기 후보
KEYWORDS = [
    ("Surge", "surge", ["쇄도"]),
    ("Guard", "guard", ["경호"]),
    ("Patrol", "patrol", ["순찰"]),
    ("Steady", "steady", ["침착"]),
    ("Stalwart", "stalwart", ["완강"]),
    ("Villainous", "villainous", ["악당"]),
    ("Crisis", "crisis", ["위기"]),
    ("Hazard", "hazard", ["위험"]),
    ("Permanent", "permanent", ["영속"]),
    ("Restricted", "restricted", ["제한"]),
    ("Quickstrike", "quickstrike", ["신속"]),
    ("Piercing", "piercing", ["관통"]),
    ("Ranged", "ranged", ["원거리"]),
    ("Incite", "incite", ["선동"]),
    ("Tough", "toughOnEntry", ["강인함"]),
    ("Toughness", "toughOnEntry", ["강인함"]),
]

# 엔진이 실제로 읽는 첫 줄 토큰(정확히 웨이브5 파서와 같다)
ENGINE_TOKEN_FLAG = {
    "침착": "steady", "완강": "stalwart", "순찰": "patrol", "악당": "villainous",
    "경호": "guard", "신속": "quickstrike", "관통": "piercing", "원거리": "ranged",
    "영속": "permanent", "쇄도": "surge", "위기": "crisis", "강인함": "toughOnEntry",
}

# 한글 표기가 다르지만 엔진이 같은 플래그로 읽는 경우(v3.8 — 크리 중위·타노스·로키의 '확고')
KO_ALIASES = {"확고": "stalwart"}

# v3.8 — 엔진(Wave5Keywords.Apply)이 인쇄 키워드를 읽는 카드 범위
#  · 조우 카드 전체 · Wave 5(접두 27~31) · 동료(카드의 인쇄 '강인함')
ALLY_TYPE = "Ally"


def load_json(path, what):
    try:
        with open(path, encoding="utf-8") as f:
            return json.load(f)
    except Exception as e:
        print(f"[감사] {what} 를 읽지 못했습니다: {e}")
        return None


def read_sources():
    """엔진 소스 전체와 핸들러 소스를 읽는다(카드 참조·등록 확인용)."""
    engine, handlers = [], []
    for path in glob.glob(os.path.join(PROJ, "MarvelChampionsPC.Engine", "**", "*.cs"), recursive=True):
        try:
            text = open(path, encoding="utf-8").read()
        except Exception:
            continue
        engine.append((path, text))
        if os.sep + "Handlers" + os.sep in path:
            handlers.append((path, text))
    return engine, handlers


def tagless(s):
    return re.sub(r"<[^>]+>", "", s or "")


def first_line(text):
    return re.sub(r"<br\s*/?>", "\n", text or "").split("\n")[0]


def raw_tokens(text):
    """Wave5Keywords 와 같은 방식 — 태그를 지우지 않고 '.'·',' 로 나눈 첫 줄 토큰."""
    return [t.strip() for t in re.split(r"[.,]", first_line(text)) if t.strip()]


def clean_tokens(text):
    return [tagless(t).strip(" .") for t in raw_tokens(text)]


def strip_italic(text):
    """<i>(규칙 설명)</i> 은 인쇄 키워드가 아니므로 지운다."""
    return re.sub(r"<i>.*?</i>", " ", text or "", flags=re.S | re.I)


def en_has_keyword(text_en, word):
    """영문 인쇄 키워드 위치(문장/줄 맨 앞)에 있는가 — 효과 문장·규칙 설명 속 단어는 세지 않는다."""
    for seg in re.split(r"[.\n]", re.sub(r"<br\s*/?>", "\n", strip_italic(text_en))):
        s = tagless(seg).strip()
        if re.match(r"^" + re.escape(word) + r"\b", s, re.I):
            return True
    return False


def korean_has(text, words):
    return any(w in (text or "") for w in words)


def printed_tokens(text):
    """v3.8 — 엔진(Wave5Keywords.PrintedKeywordTokens)과 같은 토큰화.

    규칙 설명(&lt;i&gt;…&lt;/i&gt;)을 지우고 &lt;br&gt; 을 줄바꿈으로 바꾼 뒤 태그를 벗기고 '.', ',', 줄바꿈으로 나눈다.
    (예전에는 태그를 벗기지 않고 첫 줄만 보아 &lt;b&gt;쇄도.&lt;/b&gt; · 둘째 줄 키워드를 놓쳤다.)
    """
    t = re.sub(r"<i>.*?</i>", " ", text or "", flags=re.S | re.I)
    t = re.sub(r"<br\s*/?>", "\n", t, flags=re.I)
    out = []
    for raw in re.split(r"[.,\n]", t):
        tok = re.sub(r"<[^>]*>", "", raw).strip().strip(".").strip()
        if tok:
            out.append(tok)
    return out


def keyword_scope(card):
    """엔진이 이 카드의 인쇄 키워드를 읽는가."""
    if card.get("type") in ENCOUNTER_TYPES:
        return True
    if str(card.get("code", "")).startswith(WAVE5_PREFIX):
        return True
    return card.get("type") == ALLY_TYPE


def engine_parsed_flags(card):
    """Wave5Keywords.Apply 를 그대로 흉내 낸다 — 엔진이 실제로 세우는 플래그."""
    flags = set()
    if not keyword_scope(card):
        return flags
    for tok in printed_tokens(card.get("text", "")):
        f = ENGINE_TOKEN_FLAG.get(tok)
        if f:
            flags.add(f)
        f = KO_ALIASES.get(tok)
        if f:
            flags.add(f)
    return flags


def accurate_flags(card):
    """사람이 읽는 그대로 — 표기가 맞다면 엔진이 세워야 하는 플래그."""
    flags = set()
    for tok in printed_tokens(card.get("text", "")):
        f = ENGINE_TOKEN_FLAG.get(tok)
        if f:
            flags.add(f)
        f = KO_ALIASES.get(tok)
        if f:
            flags.add(f)
    return flags


def num_after(text, word):
    m = re.search(re.escape(word) + r"\s*(-?\d+)", text or "", re.I)
    return int(m.group(1)) if m else None


def method_block_contains(source, code, method_word):
    """method_word 가 들어간 메서드의 본문({ } 안)에 코드 문자열이 있는가."""
    needle = '"' + code + '"'
    for m in re.finditer(re.escape(method_word), source):
        brace = source.find("{", m.end())
        if brace < 0:
            continue
        depth = 0
        end = brace
        for i in range(brace, min(len(source), brace + 20000)):
            ch = source[i]
            if ch == "{":
                depth += 1
            elif ch == "}":
                depth -= 1
                if depth == 0:
                    end = i
                    break
        if needle in source[brace:end + 1]:
            return True
    return False


class Audit:
    def __init__(self):
        data = load_json(CARDS_PATH, "cards.json")
        if data is None:
            sys.exit(2)
        self.data = data
        self.cards = data.get("cards", {})
        self.scenarios = data.get("scenarios", [])
        effects = load_json(EFFECTS_PATH, "card_effects.json") or {}
        self.effects = set((effects.get("cards") or {}).keys()) if isinstance(effects.get("cards"), dict) else set()
        self.engine, self.handler_files = read_sources()
        self.engine_all = "\n".join(t for _, t in self.engine)
        self.handler_all = "\n".join(t for _, t in self.handler_files)
        self.quoted = set(re.findall(r'"(\d{5}[a-z]?)"', self.engine_all))
        self.handler_codes = set(re.findall(r'\[CardHandler\(\s*"(\d{5}[a-z]?)"', self.handler_all))
        self.baseline = self.load_baseline()
        self.findings = []

    # ── 결과 기록 ─────────────────────────────────────────────
    def add(self, rule, severity, code, title, evidence, hint=""):
        card = self.cards.get(code, {})
        self.findings.append({
            "rule": rule,
            "severity": severity,          # 높음 / 중간 / 낮음 / 참고
            "code": code,
            "ko": card.get("ko", ""),
            "en": card.get("en", ""),
            "type": card.get("type", ""),
            "title": title,
            "evidence": evidence,
            "hint": hint,
        })

    def accepted(self, finding):
        for item in self.baseline.get("accepted", []):
            if item.get("rule") == finding["rule"] and item.get("code") == finding["code"]:
                finding["accepted_reason"] = item.get("reason", "")
                return True
        return False

    def update_baseline(self):
        """지금의 모든 높음·중간 항목을 베이스라인으로 굳힌다 — 앞으로 새로 생기는 것만 빨갛게."""
        items = [{
            "rule": f["rule"], "code": f["code"],
            "reason": "v3.8 최초 감사에서 확인 — 이번 작업에서는 엔진/카드 로직을 수정하지 않기로 함(보고만)."
        } for f in self.findings if f["severity"] in ("높음", "중간")]
        data = {"_doc": "카드 규칙 감사 베이스라인 — 이미 확인한 항목. 새 회귀만 테스트가 잡는다. 갱신: python3 tools/audit_card_rules.py --update-baseline",
                "accepted": items}
        os.makedirs(os.path.dirname(BASELINE_PATH), exist_ok=True)
        with open(BASELINE_PATH, "w", encoding="utf-8") as fp:
            json.dump(data, fp, ensure_ascii=False, indent=2)
        print(f"[감사] 베이스라인 갱신: {len(items)}건 → {BASELINE_PATH}")

    def load_baseline(self):
        if not os.path.exists(BASELINE_PATH):
            return {"accepted": []}
        try:
            with open(BASELINE_PATH, encoding="utf-8") as f:
                return json.load(f)
        except Exception as e:
            print(f"[감사] 베이스라인을 읽지 못했습니다: {e}")
            return {"accepted": []}

    # ── R001/R002: 인쇄 키워드 ────────────────────────────────
    def rule_keywords(self):
        for code, card in sorted(self.cards.items()):
            text_en = card.get("textEn") or ""
            text = card.get("text") or ""
            parsed = engine_parsed_flags(card)
            accurate = accurate_flags(card)
            for en_word, flag, ko_words in KEYWORDS:
                if not en_has_keyword(text_en, en_word):
                    continue
                data_flag = bool(card.get(flag))
                in_korean = korean_has(text, ko_words)
                alt = [w for w in KO_ALIASES if w in text and KO_ALIASES[w] == flag]

                if data_flag or flag in parsed:
                    if not in_korean and not alt and en_word not in ("Tough", "Toughness"):
                        self.add("R006", "낮음", code, f"'{en_word}' 플래그는 있는데 한글 본문에 표기가 없다",
                                 f"EN: {first_line(text_en)[:90]} / KO: {first_line(text)[:60]}")
                    continue

                # 데이터 플래그도 없고 엔진 파서도 못 읽음
                if in_korean or alt:
                    exempt = self.keyword_exempt(code, flag)
                    if flag not in ENGINE_TOKEN_FLAG.values():
                        # 파서가 읽지 않고 데이터로만 쓰는 플래그(제한·선동·위험) — 한글 본문엔 있다.
                        sev = "참고" if exempt else ("높음" if flag == "restricted" else "중간")
                        self.add("R001", sev, code, f"'{en_word}' 가 한글 본문에 있으나 cards.json 플래그가 없다",
                                 f"KO: {first_line(text)[:70]}", "cards.json 에 해당 플래그를 넣는다.")
                    elif flag in accurate or alt:
                        why = ("한글 표기가 '" + alt[0] + "' — 엔진 토큰은 '완강'만 읽는다") if alt else "첫 줄 토큰과 태그가 정확히 일치하지 않는다"
                        sev = "참고" if exempt else "중간"
                        self.add("R002", sev, code, f"'{en_word}' 키워드를 엔진이 읽지 못한다", why + " · 첫 줄: " + first_line(text)[:60],
                                 "첫 줄 키워드 표기를 엔진 토큰(예: 완강)과 맞추거나 태그를 분리한다.")
                    else:
                        sev = "참고" if exempt else "중간"
                        self.add("R001", sev, code, f"'{en_word}' 가 한글 본문에 있지만 첫 줄이 아니어서 엔진이 못 읽는다",
                                 f"첫 줄: {first_line(text)[:60]}", "인쇄 키워드를 첫 줄로 옮긴다.")
                    continue

                # 한글·데이터 어디에도 없음
                exempt = self.keyword_exempt(code, flag) or self.code_sets_status(code, flag)
                if exempt:
                    self.add("R001", "참고", code, f"'{en_word}' 원문 키워드를 코드가 따로 처리", "한글 본문에는 표기가 없지만 엔진 코드가 같은 효과를 준다.", "")
                elif flag in ("restricted", "surge", "guard", "permanent", "incite", "crisis", "hazard"):
                    self.add("R001", "높음", code, f"'{en_word}' 원문 키워드가 한글 본문·데이터에 없다",
                             f"EN: {first_line(text_en)[:90]} / KO: {first_line(text)[:60]}",
                             "한글 본문과 cards.json 플래그를 원문에 맞춘다.")
                else:
                    self.add("R001", "중간", code, f"'{en_word}' 원문 키워드가 한글 본문·데이터에 없다",
                             f"EN: {first_line(text_en)[:90]} / KO: {first_line(text)[:60]}",
                             "한글 본문(첫 줄)과 cards.json 플래그를 원문에 맞춘다.")

    def keyword_exempt(self, code, flag):
        if flag == "stalwart":
            return (method_block_contains(self.engine_all, code, "IsStalwart") or
                    method_block_contains(self.engine_all, code, "Stalwart"))
        if flag == "toughOnEntry":
            return self.code_sets_status(code, "tough")
        if flag == "patrol":
            return method_block_contains(self.engine_all, code, "Patrol")
        if flag == "villainous":
            return method_block_contains(self.engine_all, code, "Villainous")
        return False

    def code_sets_status(self, code, status):
        for _, src in self.engine:
            for m in re.finditer(r'"' + code + r'"', src):
                lo = max(0, m.start() - 400)
                hi = min(len(src), m.end() + 400)
                if "Status.Tough" in src[lo:hi]:
                    return True
        return False

    # ── R003: Uses (N 카운터) ↔ defaultCounters ──────────────
    def rule_uses(self):
        uses_re = re.compile(r"Uses\s*\((\d+)\s*(?:\[per_hero\]|per hero)?\s*([^)]*)\)", re.I)
        for code, card in sorted(self.cards.items()):
            text_en = card.get("textEn") or ""
            m = uses_re.search(text_en)
            if not m:
                continue
            printed = int(m.group(1))
            per_hero = "[per_hero]" in m.group(0).lower() or "per hero" in m.group(0).lower()
            data_count = int(card.get("defaultCounters") or 0)
            name = (card.get("counterName") or "").strip()
            if per_hero:
                # 인원수만큼 놓는 카운터 — 셋업 코드가 Counters 를 직접 채우는지 본다.
                handled = (method_block_contains(self.engine_all, code, "IsPerHeroCounters") or
                           (code in self.quoted and re.search(r'"' + code + r'".{0,600}?\.Counters\s*=', self.engine_all, re.S)))
                if not handled:
                    self.add("R003", "참고", code, f"'Uses ({printed}[per_hero] …)' — 인원수 카운터는 코드 셋업이 채운다",
                             f"defaultCounters={data_count}", "셋업 코드가 Counters 를 채우는지 확인한다.")
                continue
            if data_count != printed:
                handled = re.search(r'"' + code + r'".{0,600}?InitEntryCounters|InitEntryCounters.{0,200}?"' + code + r'"', self.engine_all)
                sev = "참고" if handled else "높음"
                self.add("R003", sev, code, f"'Uses ({printed} 카운터)' 인데 defaultCounters={data_count}",
                         f"EN: {m.group(0)[:80]} · counterName='{name}'",
                         "cards.json 의 defaultCounters(와 counterName)를 인쇄값에 맞춘다.")
            elif not name:
                self.add("R003", "낮음", code, "'Uses (…카운터)' 인데 counterName 이 비어 있다",
                         f"EN: {m.group(0)[:80]}")

    # ── R004: Hinder / Victory 수치 ──────────────────────────
    def rule_numbers(self):
        for code, card in sorted(self.cards.items()):
            text_en = card.get("textEn") or ""
            text = card.get("text") or ""
            en_h = num_after(text_en, "Hinder")
            ko_h = num_after(text, "방해")
            if en_h is not None and ko_h is not None and en_h != ko_h:
                self.add("R004", "중간", code, f"방해 수치 불일치 — EN {en_h} / KO {ko_h}",
                         first_line(text_en)[:90])
            en_v = num_after(text_en, "Victory")
            ko_v = num_after(text, "승리")
            if en_v is not None and ko_v is not None and en_v != ko_v:
                self.add("R004", "중간", code, f"승리 수치 불일치 — EN {en_v} / KO {ko_v}",
                         first_line(text_en)[:90])
            # 영문에만 있고 한글에 아예 없는 경우
            if en_h is not None and ko_h is None and "방해" not in text:
                self.add("R004", "중간", code, f"원문 'Hinder {en_h}' 가 한글 본문에 없다", first_line(text_en)[:90])
            if en_v is not None and ko_v is None and "승리" not in text:
                self.add("R004", "중간", code, f"원문 'Victory {en_v}' 가 한글 본문에 없다", first_line(text_en)[:90])

    # ── R005: 메인 음모 lose 플래그 ──────────────────────────
    def rule_lose(self):
        for sc in self.scenarios:
            for stage_index, stage in enumerate(sc.get("main", [])):
                code = stage.get("code")
                card = self.cards.get(code)
                if not card:
                    self.add("R005", "높음", code, f"시나리오 '{sc.get('key')}' 메인 음모 코드가 cards.json 에 없다", "")
                    continue
                text_en = (card.get("textEn") or "").lower()
                text = card.get("text") or ""
                says_lose = ("lose the game" in text_en or "players lose" in text_en or
                             re.search(r"(완료되면|완료된\s*뒤|완료되면)[^.]{0,40}패배|패배합니다", text or "") is not None)
                flag = bool(stage.get("lose"))
                last_stage = stage_index == len(sc.get("main", [])) - 1
                if flag and not says_lose:
                    # v3.8 — 마지막 메인 음모 단계는 완료되면 플레이어 패배가 기본 규칙이라
                    #  인쇄 문구가 없어도 lose=true 가 맞다(타노스 2B 등).
                    if last_stage:
                        continue
                    self.add("R005", "중간", code, f"시나리오 '{sc.get('key')}' 단계 lose=true 인데 원문에 패배 문구가 없다",
                             f"KO: {first_line(text)[:80]}", "원문/데이터 중 어느 쪽이 맞는지 확인한다.")
                elif says_lose and not flag:
                    self.add("R005", "높음", code, f"시나리오 '{sc.get('key')}' 원문은 '완료되면 패배'인데 lose 플래그가 없다",
                             f"EN: {first_line(card.get('textEn') or '')[:90]}", "시나리오 main[].lose 를 true 로 맞춘다.")

    # ── R006: 한글 본문 누락 ─────────────────────────────────
    def rule_text(self):
        for code, card in sorted(self.cards.items()):
            ko = (card.get("text") or "").strip()
            en = (card.get("textEn") or "").strip()
            if en and not ko:
                self.add("R006", "중간", code, "한글 본문이 비어 있다(영문만 있음)", f"EN: {en[:100]}")
            elif ko and not en:
                self.add("R006", "낮음", code, "영문 원문이 비어 있다(한글만 있음)", f"KO: {ko[:100]}")
            # 영문 트리거 문구가 한글에 남아 있는지(번역 누락) — 카드당 한 번만 보고한다.
            if card.get("type") in ("MainScheme", "Villain", "SideScheme", "Minion", "Attachment", "Environment", "Treachery"):
                continue   # 조우 카드의 A/B면 원문 혼재는 R005·번역 검토에서 따로 본다
            missing = []
            for en_word, ko_pat in (("When Revealed", r"공개될\s*때"), ("Hero Action", r"히어로\s*행동"),
                                    ("Alter-Ego Action", r"일상\s*행동"), ("Max 1 per player", r"플레이어당\s*최대\s*1장")):
                if re.search(re.escape(en_word), strip_italic(en), re.I) and not re.search(ko_pat, ko):
                    missing.append(en_word)
            if missing:
                self.add("R009", "낮음", code, "영문 트리거 문구가 한글 본문에 없다: " + ", ".join(missing),
                         f"KO: {first_line(ko)[:80]}", "한글 본문에 대응 문구를 넣는다(형태 제한·난입 판정이 한글을 읽는다).")

    # ── R007: 금지 패턴 ──────────────────────────────────────
    def rule_forbidden(self):
        patterns = [
            ("페이즈", "페이즈"),
            ("(삽입 참조", "(삽입 참조"),
            ("(규칙 삽입물 참조", "(규칙 삽입물 참조"),
            ("None", "None"),
            ("<b>", "<b>"),  # 한글에 태그가 깨진 채 남은 경우는 아래에서 따로 거른다
        ]
        for code, card in sorted(self.cards.items()):
            text = card.get("text") or ""
            for label, needle in patterns[:4]:
                if needle in text:
                    self.add("R007", "낮음", code, f"금지 표기 '{label}'", text[max(0, text.find(needle) - 30):text.find(needle) + 40])

    # ── R008: 효과 구현 미발견 ───────────────────────────────
    def rule_implementation(self):
        ability = re.compile(r"(Hero Action|Alter-Ego Action|Response|Interrupt|Boost|Forced|Setup|Action)", re.I)
        for code, card in sorted(self.cards.items()):
            if card.get("type") not in PLAYER_TYPES:
                continue
            if card.get("faction") == "encounter":
                continue
            text_en = card.get("textEn") or ""
            if not ability.search(text_en):
                continue
            if card.get("kind") == "Resource" or card.get("type") == "Resource":
                continue
            if code in self.effects or code in self.handler_codes or code in self.quoted:
                continue
            ko = card.get("ko") or ""
            if ko and ko in self.engine_all:
                continue
            self.add("R008", "중간", code, "능력 문구가 있는데 효과·핸들러·엔진 참조가 없다",
                     f"EN: {text_en[:100].replace(chr(10), ' / ')}",
                     "카드 효과를 card_effects.json 이나 [CardHandler] 로 등록한다.")

    # ── R010: ★ 부스트 능력 ↔ boostText ─────────────────────
    def rule_boost(self):
        for code, card in sorted(self.cards.items()):
            text_en = card.get("textEn") or ""
            if not re.search(r"\[star\]\s*<b>Boost</b>|\bBoost\s*:", strip_italic(text_en), re.I):
                continue
            if (card.get("boostText") or "").strip():
                continue
            handled = code in self.quoted
            self.add("R010", "낮음" if handled else "높음", code,
                     "★ 부스트 능력이 있는데 boostText(한글)가 비어 있다" + (" — 효과는 코드가 처리, UI 표시만 빠짐" if handled else ""),
                     f"EN: {first_line(text_en)[:90]}", "cards.json 의 boostText 를 채운다(부스트로 뒤집혔을 때 보여 줄 문구).")

    # ── R011: Peril / Max 1 per player 한글 표기 ─────────────
    def rule_peril_maxone(self):
        for code, card in sorted(self.cards.items()):
            text_en = strip_italic(card.get("textEn") or "")
            text = card.get("text") or ""
            if re.search(r"\bPeril\b", text_en, re.I) and "위험" not in text:
                self.add("R011", "낮음", code, "원문 'Peril'(위험)이 한글 본문에 없다",
                         f"EN: {first_line(text_en)[:80]} / KO: {first_line(text)[:60]}")
            if re.search(r"Max 1 per player", text_en, re.I) and "플레이어당 최대 1장" not in text and not card.get("maxOne"):
                self.add("R011", "낮음", code, "'Max 1 per player' 가 한글 본문에 없다",
                         f"KO: {first_line(text)[:70]}")

    # ── R012: 메인 음모 한글/영문 면 불일치 ──────────────────
    def rule_scheme_sides(self):
        for code, card in sorted(self.cards.items()):
            if card.get("type") != "MainScheme":
                continue
            # v3.8 — 'A'면(구성·셋업) 카드는 엔진이 플레이에 쓰지 않는다(main[] 는 B면 코드를 쓴다).
            #  원문(A면)이 MarvelCDB 에 비어 있어 영문란을 B면 능력으로 채워 둔 경우가 많다 —
            #  플레이에 쓰이는 B면만 한글/영문 면을 대조한다.
            if re.search(r"\(\d+\s*A\)", card.get("ko") or "") or "<b>구성</b>" in (card.get("text") or ""):
                continue
            ko = card.get("text") or ""
            en = strip_italic(card.get("textEn") or "")
            if ("<b>구성</b>" in ko or "<b>셋업</b>" in ko) and not re.search(r"Setup|Contents|Configuration", en, re.I):
                self.add("R012", "낮음", code, "한글은 A면(구성·셋업)인데 영문 원문은 B면 능력이다",
                         f"EN: {first_line(en)[:80]}", "카드 코드·면과 원문을 맞춘다(엔진은 한글을 읽는다).")
            if re.search(r"Contents:", en, re.I) and "<b>구성</b>" not in ko:
                self.add("R012", "낮음", code, "영문 원문은 박스 구성(Contents)인데 한글은 능력 설명이다",
                         f"EN: {first_line(en)[:80]}")

    # ── R013: 조우 카드 인쇄 아이콘 4종(수렁·위기·가속·증폭) ↔ cards.json ──
    def rule_scheme_icons(self):
        if not os.path.exists(SCHEME_ICON_REF_PATH):
            print("[감사] 인쇄 아이콘 기준표가 없어 R013 을 건너뜁니다 — python3 tools/fix_v382_data.py --reference")
            return
        ref = load_json(SCHEME_ICON_REF_PATH, "인쇄 아이콘 기준표") or {}
        table = ref.get("cards") or {}
        if not table:
            return
        for code, card in sorted(self.cards.items()):
            want = table.get(code)
            if want is None:
                continue          # 기준표에 없는 카드(원본 덤프에 없음)는 건너뛴다.
            for key, ko in SCHEME_ICONS:
                w = int(want.get(key) or 0)
                raw = card.get("crisis") if key == "crisis" else card.get(key)
                h = 1 if raw else 0
                if key != "crisis":
                    try:
                        h = int(raw or 0)
                    except (TypeError, ValueError):
                        h = 1
                if w == h:
                    continue
                if w > h:
                    self.add("R013", "높음", code, f"인쇄 {ko} 아이콘 {w}개인데 cards.json {key} 값이 {h}",
                             f"{card.get('ko', '')} ({card.get('type', '')})",
                             f"cards.json 에 \"{key}\": {w} 를 넣는다(플레이 표시·엔진 판정에 쓰인다).")
                else:
                    self.add("R013", "높음", code, f"cards.json {key} 값이 {h}인데 인쇄 {ko} 아이콘은 {w}개",
                             f"{card.get('ko', '')} ({card.get('type', '')})",
                             "원작 인쇄 아이콘 기준으로 값을 고친다(플레이어 카드에는 이 아이콘이 없다).")

    # ── 실행/리포트 ─────────────────────────────────────────
    def run(self):
        self.rule_keywords()
        self.rule_uses()
        self.rule_numbers()
        self.rule_lose()
        self.rule_text()
        self.rule_forbidden()
        self.rule_implementation()
        self.rule_boost()
        self.rule_peril_maxone()
        self.rule_scheme_sides()
        self.rule_scheme_icons()
        for f in self.findings:
            f["accepted"] = self.accepted(f)
        return self.write()

    def summarize(self):
        rules = {}
        for f in self.findings:
            r = rules.setdefault(f["rule"], {"rule": f["rule"], "높음": 0, "중간": 0, "낮음": 0, "참고": 0, "수용": 0})
            if f.get("accepted"):
                r["수용"] += 1
            else:
                r[f["severity"]] += 1
        return rules

    def write(self):
        os.makedirs(BUILD_DIR, exist_ok=True)
        new = [f for f in self.findings if not f.get("accepted")]
        errors = [f for f in new if f["severity"] in ("높음", "중간")]
        notes = [f for f in new if f["severity"] in ("낮음", "참고")]
        accepted = [f for f in self.findings if f.get("accepted")]
        rules = self.summarize()

        rule_titles = {
            "R001": "원문 인쇄 키워드가 한글·데이터에 없음",
            "R002": "키워드 표기/태그 때문에 엔진이 읽지 못함",
            "R003": "Uses(N 카운터) ↔ defaultCounters 불일치",
            "R004": "Hinder·Victory 수치 불일치/누락",
            "R005": "메인 음모 lose 플래그 불일치",
            "R006": "한글/영문 본문 누락",
            "R007": "금지 표기(페이즈·삽입 참조 등)",
            "R008": "효과 구현 미발견(등록·참조 없음)",
            "R009": "영문 트리거 문구가 한글 본문에 없음",
            "R010": "★ 부스트 능력 ↔ boostText 누락",
            "R011": "Peril·Max 1 per player 한글 표기 누락",
            "R012": "메인 음모 한글/영문 면 불일치 의심",
            "R013": "인쇄 아이콘(수렁·위기·가속·증폭) 불일치",
        }

        lines = []
        lines.append("# 카드 규칙 감사 리포트 (자동 생성)")
        lines.append("")
        lines.append(f"- 실행: {datetime.datetime.now().strftime('%Y-%m-%d %H:%M:%S')}")
        lines.append(f"- 대상: cards.json **{len(self.cards):,}장** · 시나리오 {len(self.scenarios)}종 · card_effects {len(self.effects)}종 · 핸들러 {len(self.handler_codes)}코드")
        lines.append(f"- **신규 오류(베이스라인 이후): {len(errors)}건** · **기존 적발(미수정): {len([f for f in accepted if f['severity'] in ('높음','중간')])}건** · 확인 필요(낮음/참고): {len(notes)}건")
        lines.append("")
        # 한눈에 보는 주요 사례 — 높음 먼저, 규칙 순.
        top = sorted([f for f in new if f["severity"] in ("높음", "중간")] + [f for f in accepted if f["severity"] in ("높음", "중간")],
                     key=lambda x: ({"높음": 0, "중간": 1}.get(x["severity"], 2), x["rule"], x["code"]))[:10]
        if top:
            lines.append("### 주요 사례")
            lines.append("")
            for f in top:
                lines.append(f"- [{f['severity']}] `{f['code']}` **{f['ko']}** — {f['title']}")
            lines.append("")
        lines.append("## 규칙별 요약")
        lines.append("")
        lines.append("| 규칙 | 내용 | 높음 | 중간 | 낮음 | 참고 | 수용 |")
        lines.append("|---|---|---:|---:|---:|---:|---:|")
        for rule in sorted(rule_titles):
            r = rules.get(rule, {"높음": 0, "중간": 0, "낮음": 0, "참고": 0, "수용": 0})
            lines.append(f"| {rule} | {rule_titles[rule]} | {r['높음']} | {r['중간']} | {r['낮음']} | {r['참고']} | {r['수용']} |")
        lines.append("")

        def section2(title, items):
            out = [f"## {title} ({len(items)}건)", ""]
            if not items:
                out.append("없음.")
            for f in items:
                out.append(f"- `{f['code']}` **{f['ko']}** ({f['type']}) — {f['title']}")
                if f.get("evidence"):
                    out.append(f"  - 근거: {f['evidence']}")
                if f.get("hint"):
                    out.append(f"  - 조치: {f['hint']}")
            out.append("")
            return out

        lines.extend(section2("새 오류 — 베이스라인 이후 새로 생긴 것 (높음·중간)", sorted(errors, key=lambda x: (x["rule"], x["code"]))))
        acc_errors = sorted([f for f in accepted if f["severity"] in ("높음", "중간")], key=lambda x: (x["rule"], x["code"]))
        out = [f"## 기존 적발 — 이번 작업에서 수정하지 않은 항목 ({len(acc_errors)}건)", ""]
        if not acc_errors:
            out.append("없음.")
        for f in acc_errors:
            out.append(f"- `{f['code']}` **{f['ko']}** ({f['type']}) — {f['title']}")
            if f.get("evidence"):
                out.append(f"  - 근거: {f['evidence']}")
            if f.get("accepted_reason"):
                out.append(f"  - 처리: {f['accepted_reason']}")
        out.append("")
        lines.extend(out)
        lines.extend(section2("확인 필요 (낮음·참고)", sorted(notes, key=lambda x: (x["rule"], x["code"]))))
        acc_notes = sorted([f for f in accepted if f["severity"] not in ("높음", "중간")], key=lambda x: (x["rule"], x["code"]))
        if acc_notes:
            lines.append(f"## 수용한 참고 항목 ({len(acc_notes)}건)")
            lines.append("")
            for f in acc_notes:
                lines.append(f"- `{f['code']}` **{f['ko']}** — {f['title']} · {f.get('accepted_reason', '')}")
            lines.append("")
        lines.append("## 감사기가 보는 것과 한계")
        lines.append("")
        lines.append("- 인쇄 키워드는 **영문 원문의 문장/줄 맨 앞**만 본다(효과 문장 속 'gains tough' 같은 단어는 세지 않는다).")
        lines.append("- 엔진의 실제 키워드 파서(`Wave5Keywords`)를 그대로 흉내 내, **표기는 맞는데 태그 때문에 못 읽는 경우**를 따로 잡는다.")
        lines.append("- 코드가 예외로 처리하는 카드(예: `IsStalwart` 목록, 등장 시 `Status.Tough`)는 '참고'로 낮춘다.")
        lines.append("- 효과 구현 여부는 `card_effects.json`·`[CardHandler]`·엔진 코드의 카드 코드/이름 참조로 판정한다. 텍스트만 보고 효과를 해석하는 옛 카드는 이름 참조가 없으면 '확인 필요'로 남는다(오탐 가능).")
        lines.append("- 이 감사기는 카드 로직을 수정하지 않는다. 발견 항목은 사람이 확인해 고친다.")

        report = "\n".join(lines)
        with open(REPORT_PATH, "w", encoding="utf-8") as f:
            f.write(report)

        summary = {
            "generatedAt": datetime.datetime.now().isoformat(timespec="seconds"),
            "cardCount": len(self.cards),
            "scenarioCount": len(self.scenarios),
            "effectCount": len(self.effects),
            "handlerCodeCount": len(self.handler_codes),
            "errorCount": len(errors),
            "noteCount": len(notes),
            "acceptedCount": len(accepted),
            "byRule": {k: v for k, v in sorted(rules.items())},
            "errors": [{"rule": f["rule"], "code": f["code"], "ko": f["ko"], "severity": f["severity"], "title": f["title"]} for f in sorted(errors, key=lambda x: (x["rule"], x["code"]))],
        }
        with open(JSON_PATH, "w", encoding="utf-8") as f:
            json.dump(summary, f, ensure_ascii=False, indent=2)

        print(f"[감사] 카드 {len(self.cards)}장 · 새 오류 {len(errors)}건 · 확인 필요 {len(notes)}건 · 수용 {len(accepted)}건")
        print(f"[감사] 리포트: {REPORT_PATH}")
        return len(errors)


def main():
    audit = Audit()
    if "--update-baseline" in sys.argv:
        # 베이스라인을 굳히기 전에는 기존 수용 표시를 비운다(전체를 다시 기록).
        audit.baseline = {"accepted": []}
        for f in audit.findings:
            f.pop("accepted", None)
        audit.findings = []
        audit.rule_keywords(); audit.rule_uses(); audit.rule_numbers(); audit.rule_lose()
        audit.rule_text(); audit.rule_forbidden(); audit.rule_implementation()
        audit.update_baseline()
        return 0
    errors = audit.run()
    if "--strict" in sys.argv and errors:
        return 1
    return 0


if __name__ == "__main__":
    sys.exit(main())
