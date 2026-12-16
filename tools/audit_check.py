#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""
자동 검사기 — 웨이브1~4 검수에서 반복된 패턴을 기계로 차단한다.

검사 항목
  1. 인당 시작 위협: 엔진 전 파일의 코드 표·전용 분기와 레지스트리 분류 대조.
     - 부가 음모가 레지스트리에 없으면 실패 (새 카드 = 실물 인당 아이콘 확인 후 분류 필수)
     - 레지스트리 per-hero인데 코드 표/특수 경로에 없으면 실패 (표 누락 = 2인 절반 버그)
     - 표 값 != cards.json baseThreat 이면 실패, 중복·충돌 실패
  2. Threat 직접 대입: `.Threat +=/-=` 등 PlaceThreat/RemoveThreat 우회 지점.
     베이스라인(tools/audit_registry.json)에 없는 새 지점은 실패.
  3. 부스트 배선: ★부스트(boostText) 카드가 핸들러/레거시 부스트 함수/공용 경로 중
     어디에도 없으면 실패. 핸들러 Pack이 디스패치되지 않는 팩이면 실패(고아 핸들러).
  4. deckLimit: 본문 "Max N per deck"과 데이터 불일치 중 베이스라인에 없는 새 건 실패.
  5. 경고 전용(실패 아님, 2026-12-14 웨이브6·7 검수 제안 반영):
     - baseThreatFixed=false인데 인당 표/특수 경로에 없는 부가 음모 (로컬 데이터에
       필드가 있는 카드만 — CDB 원본이 로컬에 없어 전수 대조는 불가)
     - Alliance인데 costPerHero가 없는 카드 (실물 비용 인당 아이콘 확인 후보.
       확인 끝난 고정 비용 카드는 레지스트리 costPerHeroChecked에 등록)
     - 본문 "Team-Up (A and B)"인데 Deck.cs TeamUpPairs에 없는 카드
     - 모듈러 엔트리 수량 n != cards.json qty (의도적이면 moduleQtyKnown 등록)
     - textEn에 <hr /> 구간이 있는데 Boost 구간이 없으면서 boostText가 있는 카드
  6. 동료 한도 제외: 본문 "동료 제한에 포함되지 않" 카드가 AllyCount 제외 목록/
     전용 함수에 없으면 실패 (웨이브9 검수 55063~55066).
  7. ★부스트 아이콘 보정 함수 배선: *ExtraBoostIcons/*BoostIconBonus public 함수가
     호출 0회면 실패 (웨이브10 검수 W103/W104 미배선).
  8. 웨이브11 중앙 검수 제안:
     - U+FFFD 깨진 문자가 cards.json·엔진 소스에 있으면 실패
     - 조각 파일(tools/*_fragment.json) 수치와 cards.json 불일치면 실패
       (병합 때 ★를 부스트 아이콘으로 중복 계산한 62030·62032 재발 방지.
        의도적 차이는 레지스트리 fragmentMismatchKnown에 등록)
     - PreDamageBoostCodes 집합과 ResolveBoostEffectsPreDamage switch 케이스 불일치,
       레지스트리 preDamageBoostExpected 코드가 집합에 없으면 실패
     - 본문에 Vulnerable/취약인 카드가 취약 처리 함수·코드 집합에 없으면 실패
     - 경고 전용: 장착물 코드를 Play/AllPlay 목록에서 직접 찾는 지점
       (장착물은 호스트 Attachments에 있어 Play 검색이 빗나갈 수 있다)
     부스트 본문 인식: boostText가 없어도 본문 [star] 부스트 문단이 있으면 ★로 센다
     (빌런이 부여하는 경우는 제외 — 퍼플맨 60097~60099 오탐 방지).
  9. 웨이브11 외부감사 §5 검사기 보완 (예외 목록은 AUDIT_RULES.md에서 파싱):
     - 파일 머리말(첫 class 앞 ///)에 적힌 훅 이름(W###…/V###…)이 엔진 전체에서
       정의 외 호출 0회면 실패 (60040a/b/c 사진 기억 반사 미배선 유형).
       무해한 죽은 함수·머리말 잔재는 AUDIT_RULES.md "머리말 훅 검사 예외"에 등록.
     - PlayBlock 핸들러뿐이고 비용 ★(cost<0)인 플레이어 카드는 PlayerActions에서
       도달 가능한 대체 경로(직접 코드 리터럴 또는 PlayerActions가 부르는 함수
       본문의 코드, 2단계까지)가 없으면 실패 ("낼 수 없는 카드").
     - 인당비용 경고에서 비용 0 이하 Alliance 제외 (61026 삶의 기쁨 오탐).
     - 경고 전용: 승리값(데이터 victory, 없으면 본문 "승리 N")이 0이 아닌
       동료/하수인/부가 음모가 격파 경로(DefeatAlly/DefeatMinion/
       CompleteSideScheme/W71CompletePlayerSideScheme)의 공용 분기나 코드
       하드코딩 어디에도 걸리지 않으면 경고 (60210a/b 승리 -1 유형).
     CDB 수치 대조(§5-3·5-4)는 로컬 CDB 덤프(build/wave11_api/)가 작업본에
     없어 구현하지 않았다. 덤프가 복원되면 필드별 대조를 여기에 추가하고,
     CDB가 인쇄와 다른 사례(63027·60068b·62031)는 AUDIT_RULES.md 예외로 관리한다.

사용:  python3 tools/audit_check.py            # 검사 (실패 시 exit 1)
       python3 tools/audit_check.py --init-registry   # 레지스트리 최초 생성(덮어씀 주의)

오탐 규칙은 AUDIT_RULES.md 참조. 카드 효과 로직 자체는 이 검사기가 잡지 못한다.
"""
import functools
import glob
import json
import os
import re
import sys
from collections import Counter, defaultdict

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
ENGINE = os.path.join(ROOT, "MarvelChampionsPC.Engine")
REGISTRY_PATH = os.path.join(ROOT, "tools", "audit_registry.json")

FAILURES = []
WARNINGS = []


def fail(section, msg):
    FAILURES.append(f"[{section}] {msg}")


def warn(section, msg):
    WARNINGS.append(f"[{section}] {msg}")


def load_cards():
    with open(os.path.join(ENGINE, "Data", "cards.json"), encoding="utf-8") as f:
        return json.load(f)["cards"]


def read(path):
    with open(path, encoding="utf-8", errors="ignore") as f:
        return f.read()


def engine_sources():
    return sorted(glob.glob(os.path.join(ENGINE, "**", "*.cs"), recursive=True))


_CODE_TOKEN = re.compile(r'//|/\*|"""|(?:\$@|@\$|\$|@)"|"|\'')
_CODE_TOKEN_HOLE = re.compile(r'//|/\*|"""|(?:\$@|@\$|\$|@)"|"|\'|[{}]')
_STR_TOKEN = re.compile(r'["\\]')
_STR_TOKEN_VERBATIM = re.compile(r'"')
_STR_TOKEN_INTERP = re.compile(r'["\\{}]')
_STR_TOKEN_INTERP_VERBATIM = re.compile(r'["{}]')


def strip_cs_comments(src):
    """C# 주석(//, /* */, ///)을 공백으로 지운다. 문자열·문자 리터럴 안은 보존.

    길이를 유지하므로 위치가 어긋나지 않는다. 일반/축자(@)/원시(\"\"\") 문자열과
    보간 문자열의 { } 구멍 안 코드(주석 포함)까지 구분한다.
    """
    out = list(src)
    n = len(src)
    i = 0
    # 상태 스택: ("code", 보간 구멍 중괄호 깊이 or None) / ("str", verbatim, interpolated)
    stack = [("code", None)]
    while i < n:
        state = stack[-1]
        if state[0] == "code":
            token_re = _CODE_TOKEN_HOLE if state[1] is not None else _CODE_TOKEN
            m = token_re.search(src, i)
            if not m:
                break
            tok = m.group(0)
            i = m.end()
            if tok == "//":
                end = src.find("\n", i)
                end = n if end < 0 else end
                for k in range(m.start(), end):
                    out[k] = " "
                i = end
            elif tok == "/*":
                end = src.find("*/", i)
                end = n if end < 0 else end + 2
                for k in range(m.start(), end):
                    if out[k] != "\n":
                        out[k] = " "
                i = end
            elif tok == '"""':
                end = src.find('"""', i)
                i = n if end < 0 else end + 3
            elif tok == "'":
                # 문자 리터럴: 닫는 ' 까지 (이스케이프 포함)
                while i < n and src[i] not in "'\n":
                    i += 2 if src[i] == "\\" else 1
                i += 1
            elif tok == "{":
                stack[-1] = ("code", state[1] + 1)
            elif tok == "}":
                if state[1] == 0:
                    stack.pop()
                else:
                    stack[-1] = ("code", state[1] - 1)
            else:  # 문자열 시작 (접두사 포함 가능)
                stack.append(("str", "@" in tok, "$" in tok))
        else:
            _, verbatim, interpolated = state
            if interpolated:
                token_re = _STR_TOKEN_INTERP_VERBATIM if verbatim else _STR_TOKEN_INTERP
            else:
                token_re = _STR_TOKEN_VERBATIM if verbatim else _STR_TOKEN
            m = token_re.search(src, i)
            if not m:
                break
            tok = m.group(0)
            i = m.end()
            if tok == "\\":
                i += 1
            elif tok == "{":
                if i < n and src[i] == "{":  # {{ 이스케이프
                    i += 1
                else:
                    stack.append(("code", 0))
            elif tok == "}":
                if i < n and src[i] == "}":  # }} 이스케이프
                    i += 1
            elif tok == '"':
                if verbatim and i < n and src[i] == '"':  # "" 이스케이프
                    i += 1
                else:
                    stack.pop()
    return "".join(out)


@functools.lru_cache(maxsize=None)
def read_code(path):
    """주석을 지운 소스. 검사 패턴이 주석 속 예시에 걸리지 않게 한다."""
    return strip_cs_comments(read(path))


def _balanced(src, start, open_ch, close_ch):
    """start 위치의 open_ch에 대응하는 close_ch 다음 인덱스. 실패 시 len(src)."""
    depth = 0
    i = start
    in_str = None
    while i < len(src):
        c = src[i]
        if in_str:
            if c == "\\" and in_str == '"':
                i += 1
            elif c == in_str:
                in_str = None
        elif c in "\"'":
            in_str = c
        elif c == open_ch:
            depth += 1
        elif c == close_ch:
            depth -= 1
            if depth == 0:
                return i + 1
        i += 1
    return len(src)


def method_bodies(src, name_re):
    """선언된 메서드 중 이름이 name_re에 맞는 것들의 (이름, 본문) 목록.

    본문은 { ... } 블록 또는 => 식 본문(다음 ;까지). 호출부는 제외한다
    (선언은 반환 타입 뒤에 이름이 오는 형태만 인정).
    """
    results = []
    decl = re.compile(r"(?<![\w.])(int|long|string|bool|void|var|[\w<>\[\],?]+)\s+"
                      r"(" + name_re + r")\s*\(")
    keywords = {"return", "if", "while", "for", "foreach", "switch", "catch",
                "using", "lock", "new", "else", "do", "throw", "case"}
    for m in decl.finditer(src):
        if m.group(1) in keywords:
            continue
        paren_end = _balanced(src, m.end() - 1, "(", ")")
        rest = src[paren_end:paren_end + 300]
        brace = re.match(r"\s*(?:where[^{;=>]*)?\{", rest)
        arrow = re.match(r"\s*=>", rest)
        if brace:
            start = paren_end + brace.end() - 1
            results.append((m.group(2), src[start:_balanced(src, start, "{", "}")]))
        elif arrow:
            start = paren_end + arrow.end()
            end = start
            depth = 0
            while end < len(src):
                if src[end] in "([{":
                    depth += 1
                elif src[end] in ")]}":
                    depth -= 1
                elif src[end] == ";" and depth == 0:
                    break
                end += 1
            results.append((m.group(2), src[start:end]))
    return results


# ── 1. 인당 시작 위협 ──────────────────────────────────────────────

PER_HERO_METHOD = r"\w*(?:SideSchemeBasePerHero|BaseThreatPerHero|SideSchemePerHeroThreat)\w*"
CODE_RE = r"([0-9]{5}[a-z]?)"


def _per_hero_entries_from_body(body):
    """인당 표 메서드 본문에서 (code, value) 추출. switch/식/조건문 형태 모두."""
    entries = []
    # switch 문: case fallthrough 누적 후 return N
    pending = []
    for m in re.finditer(r'case\s+"' + CODE_RE + r'"\s*:|default\s*:|return\s+(-?\d+)\s*;', body):
        if m.group(1):
            pending.append(m.group(1))
        elif m.group(2) is not None:
            value = int(m.group(2))
            if value > 0:
                entries += [(code, value) for code in pending]
            pending = []
        else:
            pending = []
    # switch 식: "code" or "code2" => N
    for m in re.finditer(r'((?:"' + CODE_RE + r'"\s*(?:or\s*)?)+)\s*=>\s*(\d+)', body):
        value = int(m.group(3))
        if value > 0:
            entries += [(code, value) for code in re.findall(r'"' + CODE_RE + r'"', m.group(1))]
    # 조건문: if (...Code == "code"...) return N / per = N, 삼항 code == "code" ? N
    for m in re.finditer(r'Code\s*==\s*"' + CODE_RE + r'"[^;{}]*?(?:return\s+|per\s*=\s*|\?\s*)(\d+)', body):
        if int(m.group(2)) > 0:
            entries.append((m.group(1), int(m.group(2))))
    # 다중 코드 조건: if (Code == "a" || Code == "b") return N / per = N
    for m in re.finditer(r"\b(?:return\s+|per\s*=\s*)(\d+)\s*;", body):
        value = int(m.group(1))
        if value <= 0:
            continue
        seg_start = max(body.rfind(";", 0, m.start()), body.rfind("{", 0, m.start()),
                        body.rfind("}", 0, m.start()), m.start() - 800)
        segment = body[seg_start + 1:m.start()]
        if "if" in segment:
            entries += [(code, value)
                        for code in re.findall(r'Code\s*==\s*"' + CODE_RE + r'"', segment)]
    # 딕셔너리 초기화: ["code"] = N / { "code", N }
    for m in re.finditer(r'\[\s*"' + CODE_RE + r'"\s*\]\s*=\s*(\d+)', body):
        if int(m.group(2)) > 0:
            entries.append((m.group(1), int(m.group(2))))
    for m in re.finditer(r'\{\s*"' + CODE_RE + r'"\s*,\s*(\d+)\s*\}', body):
        if int(m.group(2)) > 0:
            entries.append((m.group(1), int(m.group(2))))
    return entries


def parse_per_hero_tables():
    """엔진 전 파일에서 {code: perHeroValue or None} 추출. 출처도 함께.

    잡는 형태 (웨이브 전용 파일에 흩어져 있어도 됨):
      - *SideSchemeBasePerHero* 류 메서드 (switch/switch 식/조건문/딕셔너리)
        ※ *HinderPerHero*는 방해 가산이라 제외한다.
      - SideSchemeBaseThreat 본문의 인라인 if (per <= 0 && Code == ...) per = N
      - 그 밖의 파일에 있는 같은 인라인 분기 (전용 경로)
      - *PerHero* 이름의 딕셔너리/컬렉션 초기화
      - 코드가 특정된 전용 곱셈: var = NewCard("code") 뒤
        var.Threat = var.Def.BaseThreat * PlayerCount → 값은 None
        (인당값 = baseThreat 자체라는 뜻이라 check에서 값 대조를 건너뛴다)
    """
    table = {}
    origin = {}

    def put(code, value, where):
        if code in table:
            old = table[code]
            if old is not None and value is not None and old != value:
                fail("인당위협", f"{code} 표 값 충돌: {old}({origin[code]}) vs {value}({where})")
                return
            if old is not None:
                return  # 구체값이 이미 있으면 None(전용 경로)으로 덮지 않는다
        table[code] = value
        origin[code] = where

    for path in engine_sources():
        rel = os.path.relpath(path, ROOT)
        src = read_code(path)

        # 1) 인당 표 메서드 + SideSchemeBaseThreat (전 파일)
        bodies = (method_bodies(src, PER_HERO_METHOD + r"|SideSchemeBaseThreat")
                  if "PerHero" in src or "SideSchemeBaseThreat" in src else [])
        for name, body in bodies:
            if "Hinder" in name:
                continue
            for code, value in _per_hero_entries_from_body(body):
                put(code, value, f"{rel}:{name}")

        # 2) 메서드 밖 인라인 분기: if (... Code == "code" ...) per = N
        for m in (re.finditer(r"\bper\s*=\s*(\d+)\s*;", src) if "Code ==" in src else []):
            value = int(m.group(1))
            if value <= 0:
                continue
            seg_start = max(src.rfind(";", 0, m.start()), src.rfind("{", 0, m.start()),
                            src.rfind("}", 0, m.start()), m.start() - 800)
            segment = src[seg_start + 1:m.start()]
            if "if" not in segment:
                continue
            for code in re.findall(r'Code\s*==\s*"' + CODE_RE + r'"', segment):
                put(code, value, f"{rel}:인라인분기")

        # 3) *PerHero* 이름 딕셔너리/컬렉션 (Hinder 제외)
        for m in (re.finditer(r"\b(\w*PerHero\w*)\s*=\s*new\b[^{;]*\{", src)
                  if "PerHero" in src else []):
            if "Hinder" in m.group(1):
                continue
            start = m.end() - 1
            body = src[start:_balanced(src, start, "{", "}")]
            for code, value in _per_hero_entries_from_body(body):
                put(code, value, f"{rel}:{m.group(1)}")

        # 4) 코드 특정 전용 곱셈: var = NewCard("code") → var.Threat = ...BaseThreat * PlayerCount
        if "BaseThreat" not in src or "PlayerCount" not in src:
            continue
        for m in re.finditer(r"\b(\w+)\s*=\s*(?:\w+\.)?NewCard\(\s*\"" + CODE_RE + r"\"\s*\)", src):
            var, code = m.group(1), m.group(2)
            window = src[m.end():m.end() + 2000]
            if re.search(r"\b" + re.escape(var) + r"\.Threat\s*=\s*(?:\w+\.)?"
                         + re.escape(var) + r"\.Def\.BaseThreat\s*\*\s*"
                         r"(?:Math\.Max\(\s*1\s*,\s*)?PlayerCount", window):
                put(code, None, f"{rel}:전용곱셈")
        #    코드 가드 뒤 전용 곱셈: if (...Code == "code"...) ...Threat = ...BaseThreat * PlayerCount
        for m in re.finditer(r"\.Threat\s*=\s*[\w.]+\.Def\.BaseThreat\s*\*\s*"
                             r"(?:Math\.Max\(\s*1\s*,\s*)?PlayerCount", src):
            seg_start = max(src.rfind(";", 0, m.start()), m.start() - 500)
            segment = src[seg_start + 1:m.start()]
            for code in re.findall(r'Code\s*==\s*"' + CODE_RE + r'"', segment):
                put(code, None, f"{rel}:전용곱셈")
    return table, origin

def check_per_hero(cards, registry):
    table, origin = parse_per_hero_tables()
    classified = registry.get("threatClassification", {})
    special = registry.get("perHeroSpecialPath", {})
    side_schemes = {c: v for c, v in cards.items()
                    if v.get("type") in ("SideScheme", "PlayerSideScheme")}

    for code, value in sorted(table.items()):
        card = cards.get(code)
        if card is None:
            fail("인당위협", f"{code} 표({origin[code]})에 있으나 cards.json에 없음")
            continue
        if code not in side_schemes:
            fail("인당위협", f"{code} {card.get('ko')} 표에 있으나 타입이 {card.get('type')}")
        if value is not None and card.get("baseThreat") != value:
            fail("인당위협",
                 f"{code} {card.get('ko')} 표 값 {value} != baseThreat {card.get('baseThreat')}")
        if card.get("baseThreatFixed") in (True, 1):
            fail("인당위협", f"{code} {card.get('ko')} baseThreatFixed=true인데 인당 표에 있음")
        if classified.get(code) != "per-hero":
            fail("인당위협", f"{code} {card.get('ko')} 표에 있으나 레지스트리 분류가 "
                             f"{classified.get(code)!r} (per-hero여야 함)")

    for code, card in sorted(side_schemes.items()):
        cls = classified.get(code)
        if cls is None:
            fail("인당위협", f"{code} {card.get('ko')} 미분류 — 실물 인당 아이콘 확인 후 "
                             f"audit_registry.json threatClassification에 per-hero/fixed 등록")
        elif cls == "per-hero" and code not in table and code not in special:
            fail("인당위협", f"{code} {card.get('ko')} per-hero 분류인데 코드 표에도 "
                             f"특수 경로에도 없음 (2인에서 절반으로 놓임)")
        elif cls == "fixed" and code in table:
            fail("인당위협", f"{code} {card.get('ko')} fixed 분류인데 인당 표에 있음")

    for code in sorted(set(classified) - set(side_schemes)):
        warn("인당위협", f"레지스트리 {code}가 부가 음모가 아님/데이터에 없음 (정리 대상)")
    return table


# ── 2. Threat 직접 대입 ────────────────────────────────────────────

THREAT_DIRECT = re.compile(
    r"\.Threat\s*(\+=|-=)|(?<![\w.])Threat\s*(\+=|-=)|\.Threat\s*=\s*[^;]*\.Threat\s*[+-]")


def threat_direct_sites():
    sites = []
    for path in engine_sources():
        rel = os.path.relpath(path, ROOT)
        for i, line in enumerate(read(path).split("\n"), 1):
            code_part = line.split("//")[0]
            if THREAT_DIRECT.search(code_part):
                snippet = re.sub(r"\s+", " ", line.strip())
                sites.append({"file": rel, "line": i, "snippet": snippet})
    return sites


def check_threat_direct(registry):
    baseline = {(b["file"], b["snippet"]): b
                for b in registry.get("threatDirectBaseline", [])}
    sites = threat_direct_sites()
    counts = Counter((s["file"], s["snippet"]) for s in sites)
    first_line = {}
    for s in sites:
        first_line.setdefault((s["file"], s["snippet"]), s["line"])
    for key, n in sorted(counts.items()):
        allowed = baseline.get(key, {}).get("count", 0)
        if n > allowed:
            fail("Threat직접대입",
                 f"{key[0]}:{first_line[key]} 직접 대입 {n}곳 > 베이스라인 {allowed}곳 — "
                 f"PlaceThreat/RemoveThreat 경유로 고치거나, 정당하면 레지스트리 베이스라인에 "
                 f"사유(tag)와 함께 등록: {key[1][:90]}")
    for key in sorted(baseline):
        if key not in counts:
            warn("Threat직접대입", f"베이스라인 지점 소멸(정리 대상): {key[0]} {key[1][:70]}")
    candidates = [b for b in registry.get("threatDirectBaseline", [])
                  if b.get("tag") == "known-candidate"]
    return sites, candidates


# ── 3. 부스트 배선 ─────────────────────────────────────────────────

@functools.lru_cache(maxsize=8)
def string_constants(needed=None):
    """문자열 상수·변수 정의 {단순이름: {값...}, "클래스.이름": {값...}}.

    needed(단순 이름 집합)를 주면 그 이름들의 정의만 스캔한다(속도).
    정의 식이 다른 상수를 참조하면 그 이름까지 넓혀 다시 스캔한다.
    const/static readonly 선언, 지역 string/var 선언, 단순 대입을 모두 모은다.
    스코프를 구분하지 않고 이름별로 합치므로 같은 이름의 지역 변수가 여럿이면
    값이 합쳐진다(과대 근사 — 오탐(고아 판정)을 막는 쪽으로 기울인다).
    """
    by_name = defaultdict(set)
    wanted = None if needed is None else set(needed)
    decl_re = re.compile(
        r"\b(?:const|static\s+readonly|readonly\s+static|static|string|var)\s+"
        r"(?:string\s+)?(\w+)\s*=\s*([^;]+);")
    assign_re = re.compile(r"(?<![\w.])(\w+)\s*=(?!=)\s*([^;]+);")
    for _pass in range(4):
        pending = []  # (이름, 식, 수식이름) — 식이 리터럴이 아닌 정의
        for path in engine_sources():
            src = read_code(path)
            if wanted is not None and not any(name in src for name in wanted):
                continue
            classes = [(m.start(), m.group(1))
                       for m in re.finditer(r"\bclass\s+(\w+)", src)]

            def qualified(pos, name, classes=classes):
                cls = None
                for start, cname in classes:
                    if start > pos:
                        break
                    cls = cname
                return f"{cls}.{name}" if cls else None

            for m in decl_re.finditer(src):
                name, expr = m.group(1), m.group(2).strip()
                if wanted is not None and name not in wanted:
                    continue
                values = _eval_string_expr(expr, by_name)
                if values is None:
                    pending.append((name, expr, qualified(m.start(), name)))
                else:
                    by_name[name] |= values
                    q = qualified(m.start(), name)
                    if q:
                        by_name[q] |= values
            for m in assign_re.finditer(src):
                if wanted is not None and m.group(1) not in wanted:
                    continue
                # 선언으로 이미 잡힌 대입은 중복이라 무해하다. 리터럴 대입만 모은다.
                values = _eval_string_expr(m.group(2).strip(), by_name)
                if values:
                    by_name[m.group(1)] |= values
        for _ in range(5):  # 상수 참조 체인 해소
            progressed = False
            for name, expr, q in pending:
                values = _eval_string_expr(expr, by_name)
                if values and not values <= by_name[name]:
                    by_name[name] |= values
                    if q:
                        by_name[q] |= values
                    progressed = True
            if not progressed:
                break
        if wanted is None:
            break
        # 아직 못 푼 정의가 참조하는 이름까지 넓혀 재스캔
        referenced = set()
        for name, expr, _q in pending:
            if name not in by_name:
                referenced |= {tok.rsplit(".", 1)[-1]
                               for tok in re.findall(r"[A-Za-z_]\w*(?:\.\w+)?", expr)}
        new_names = referenced - wanted - {"null", "true", "false"}
        if not new_names:
            break
        wanted |= new_names
    return by_name


def _needed_names(exprs):
    names = set()
    for expr in exprs:
        expr = re.sub(r'@"(?:[^"]|"")*"|"(?:\\.|[^"\\])*"', '""', expr)
        names |= {tok.rsplit(".", 1)[-1]
                  for tok in re.findall(r"[A-Za-z_]\w*(?:\.\w+)?", expr)}
    return frozenset(names - {"null", "true", "false"})

def _eval_string_expr(expr, constants):
    """문자열 식을 값 집합으로 평가. 모르면 None.

    리터럴, 상수/변수 이름(수식 포함), + 연결, 삼항(?:)의 양쪽,
    null(→ {""}가 아니라 {None}으로 표시해 호출부가 구분), 괄호를 처리한다.
    """
    expr = expr.strip()
    if expr == "null":
        return {None}
    # 빠른 거부: 숫자·메서드 호출 등 문자열 식이 될 수 없는 형태
    if not expr or expr[0].isdigit() or expr[0] in "-!~":
        return None
    if "?" not in expr and "+" not in expr and not expr.startswith(('"', '@"', "(")) \
            and not re.fullmatch(r"[\w.]+", expr):
        return None
    # 삼항: cond ? a : b — 양쪽 모두 후보 (문자열 밖 최상위 ?/:만)
    qpos = _top_level_index(expr, "?")
    if qpos is not None:
        rest = expr[qpos + 1:]
        cpos = _top_level_index(rest, ":")
        if cpos is not None:
            left = _eval_string_expr(rest[:cpos], constants)
            right = _eval_string_expr(rest[cpos + 1:], constants)
            if left is None and right is None:
                return None
            return (left or set()) | (right or set())
    # + 연결
    parts = _split_top_level(expr, "+")
    if len(parts) > 1:
        result = {""}
        for part in parts:
            values = _eval_string_expr(part, constants)
            if values is None or None in values:
                return None
            result = {a + b for a in result for b in values}
            if len(result) > 16:
                return None
        return result
    if expr.startswith("(") and _balanced(expr, 0, "(", ")") == len(expr):
        return _eval_string_expr(expr[1:-1], constants)
    m = re.fullmatch(r'"((?:\\.|[^"\\])*)"', expr)
    if m:
        raw = m.group(1)
        raw = re.sub(r"\\u([0-9a-fA-F]{4})", lambda u: chr(int(u.group(1), 16)), raw)
        return {raw.replace("\\n", "\n").replace("\\t", "\t")
                   .replace('\\"', '"').replace("\\\\", "\\")}
    m = re.fullmatch(r'@"((?:[^"]|"")*)"', expr)
    if m:
        return {m.group(1).replace('""', '"')}
    if re.fullmatch(r"[\w.]+", expr):
        if expr in constants:
            return set(constants[expr])
        simple = expr.rsplit(".", 1)[-1]
        if simple in constants:
            return set(constants[simple])
    return None


def _top_level_index(expr, ch):
    depth, in_str = 0, None
    i = 0
    while i < len(expr):
        c = expr[i]
        if in_str:
            if c == "\\":
                i += 1
            elif c == in_str:
                in_str = None
        elif c in "\"'":
            in_str = c
        elif c in "([{":
            depth += 1
        elif c in ")]}":
            depth -= 1
        elif c == ch and depth == 0:
            return i
        i += 1
    return None


def _split_top_level(expr, sep):
    parts, depth, in_str, start = [], 0, None, 0
    i = 0
    while i < len(expr):
        c = expr[i]
        if in_str:
            if c == "\\":
                i += 1
            elif c == in_str:
                in_str = None
        elif c in "\"'":
            in_str = c
        elif c in "([{":
            depth += 1
        elif c in ")]}":
            depth -= 1
        elif depth == 0 and expr.startswith(sep, i):
            parts.append(expr[start:i])
            i += len(sep)
            start = i
            continue
        i += 1
    parts.append(expr[start:])
    return parts


def boost_handlers(constants=None):
    """{code: [pack, ...]} — CardTrigger.Boost 핸들러 등록. 주석 속 표기는 제외."""
    raw = []  # (code, pack 식 or None)
    for path in engine_sources():
        for code, attrs in re.findall(r'CardHandler\("([0-9a-z]+)"([^)]*)\)', read_code(path)):
            if "CardTrigger.Boost" not in attrs:
                continue
            m = re.search(r"Pack\s*=\s*(\"[^\"]*\"|[\w.]+)", attrs)
            raw.append((code, m.group(1) if m else None))
    if constants is None:
        constants = string_constants(_needed_names(e for _c, e in raw if e))
    handlers = defaultdict(list)
    for code, pack_expr in raw:
        if pack_expr is None:
            handlers[code].append("")
            continue
        values = _eval_string_expr(pack_expr, constants)
        if values:
            handlers[code] += sorted(v for v in values if v is not None) or [""]
        else:
            handlers[code].append(pack_expr)  # 해석 불가 — 원문 그대로 두어 실패로 드러냄
    return handlers


def dispatched_packs(constants=None):
    """(팩 이름 집합, 해석 불가 인자 목록).

    TryBoost 호출의 4번째 인자(pack)를 리터럴뿐 아니라 상수·변수·삼항·연결·
    이름 있는 인자(pack: ...)까지 평가한다. 인자가 없으면 기본값 null인데,
    기존 관례대로 코어 경로("")만 인정한다(특정 코드 전용 호출이라 전 팩
    디스패치로 치면 고아 검사가 무력해진다).
    """
    raw = []  # (path, pack 식)
    for path in engine_sources():
        src = read_code(path)
        if "TryBoost" not in src:
            continue
        for m in re.finditer(r"\bTryBoost\s*\(", src):
            if re.search(r"\bbool\s+$", src[max(0, m.start() - 30):m.start()]):
                continue  # TryBoost 선언 자체
            end = _balanced(src, m.end() - 1, "(", ")")
            args = _split_top_level(src[m.end():end - 1], ",")
            pack_expr = None
            for arg in args:
                named = re.match(r"\s*pack\s*(?::|=(?!=))\s*(.+)$", arg, re.S)
                if named:
                    pack_expr = named.group(1)
            if pack_expr is None and len(args) >= 4:
                pack_expr = args[3]
            if pack_expr is not None:
                raw.append((path, pack_expr))
    if constants is None:
        constants = string_constants(_needed_names(e for _p, e in raw))
    packs = {""}
    unknown = []
    for path, pack_expr in raw:
        values = _eval_string_expr(pack_expr, constants)
        if values is None:
            unknown.append(f"{os.path.relpath(path, ROOT)}: {pack_expr.strip()[:60]}")
        else:
            packs |= {v for v in values if v is not None}
    return packs, unknown


def boost_legacy_covered():
    """이름에 Boost가 든 메서드 본문에 코드 리터럴이 있는 카드 집합."""
    covered = set()
    for path in engine_sources():
        src = read_code(path)
        for m in re.finditer(r"\b(\w*Boost\w*)\s*\([^;{]*\)\s*(?://[^\n]*)?\s*\{", src):
            i = m.end() - 1
            depth, k = 0, i
            while k < len(src):
                if src[k] == "{":
                    depth += 1
                elif src[k] == "}":
                    depth -= 1
                    if depth == 0:
                        break
                k += 1
            covered |= set(re.findall(r'"(\d{5}[a-z]?)"', src[i:k + 1]))
    return covered


def check_boost(cards, registry):
    handlers = boost_handlers()
    packs, unknown_dispatch = dispatched_packs()
    legacy = boost_legacy_covered()
    extra = registry.get("boostCoveredExtra", {})
    known_uncovered = set(registry.get("boostUncoveredKnown", []))
    known_no_text = set(registry.get("boostHandlerNoTextKnown", []))

    for code, pack_list in sorted(handlers.items()):
        if code not in cards:
            fail("부스트", f"{code} 부스트 핸들러가 있으나 cards.json에 없음")
        for pack in pack_list:
            if pack not in packs:
                msg = (f"{code} {cards.get(code, {}).get('ko', '')} 핸들러 Pack={pack!r}가 "
                       f"어디서도 디스패치되지 않음 (고아 핸들러, 발동 안 함)")
                if unknown_dispatch:
                    # 해석 못 한 TryBoost 인자가 있으면 그쪽으로 불릴 수 있어 단정하지 않는다
                    warn("부스트", msg + f" — 단, 해석 불가 디스패치 {len(unknown_dispatch)}곳 존재")
                else:
                    fail("부스트", msg)
    for expr in unknown_dispatch:
        warn("부스트", f"TryBoost 팩 인자 해석 불가: {expr}")

    boost_text = {c for c, v in cards.items() if v.get("boostText")}
    # 웨이브10 검수 — 본문 [star] 부스트 문단도 ★로 인식 (빌런 부여형 제외)
    body_boost = {c for c, v in cards.items()
                  if v.get("type") != "Villain"
                  and re.search(r"\[star\]\s*\n?<b>부스트</b>", v.get("text") or "")}
    for code in sorted(boost_text | body_boost):
        if code in handlers or code in legacy or code in extra:
            continue
        if code in known_uncovered:
            warn("부스트", f"{code} {cards[code].get('ko')} ★부스트 미커버 후보(기존 등록) — "
                           f"{(cards[code].get('boostText') or '')[:50]}")
        else:
            fail("부스트", f"{code} {cards[code].get('ko')} ★부스트가 핸들러/레거시/공용 경로 "
                           f"어디에도 없음 — {cards[code]['boostText'][:50]}")
    for code in sorted(set(handlers) - boost_text - body_boost):
        if code not in known_no_text:
            warn("부스트", f"{code} {cards.get(code, {}).get('ko', '')} 부스트 핸들러는 있으나 "
                           f"boostText 없음 (데이터 누락 또는 의도 확인)")
    return handlers, boost_text


# ── 4. deckLimit ───────────────────────────────────────────────────

def check_deck_limit(cards, registry):
    known = registry.get("deckLimitMismatchKnown", {})
    mismatches = {}
    for code, card in cards.items():
        m = re.search(r"Max (\d+) per deck", card.get("textEn") or "")
        if m and card.get("deckLimit") != int(m.group(1)):
            mismatches[code] = (int(m.group(1)), card.get("deckLimit"))
    for code, (printed, data) in sorted(mismatches.items()):
        if code not in known:
            fail("deckLimit", f"{code} {cards[code].get('ko')} 인쇄 Max {printed} per deck인데 "
                              f"deckLimit={data}")
    return mismatches


# ── 5. 경고 전용 검사 (웨이브6·7 검수 제안) ─────────────────────────
# 전부 경고로만 띄운다. 실물 이미지 확인이 필요한 후보를 드러내는 용도이며,
# 확인이 끝난 카드는 레지스트리의 *Checked/*Known에 사유와 함께 등록해 끈다.

def check_base_threat_fixed_local(cards, registry, table):
    """cards.json baseThreatFixed=false인데 인당 처리 경로가 없는 부가 음모 경고.

    웨이브6 §6-1 제안의 로컬 구현. CDB base_threat_fixed 원본은 로컬에 없고
    cards.json 필드는 일부 카드에만 있어(부가 음모 398장 중 대부분 미기입)
    전수 대조는 못 한다. 필드가 false로 명시된 카드만 잡는다.
    """
    special = registry.get("perHeroSpecialPath", {})
    for code, card in sorted(cards.items()):
        if card.get("type") not in ("SideScheme", "PlayerSideScheme"):
            continue
        if card.get("baseThreatFixed") is False and code not in table and code not in special:
            warn("인당위협", f"{code} {card.get('ko')} baseThreatFixed=false인데 인당 표에도 "
                             f"특수 경로에도 없음 — 실물 인당 아이콘 확인 후보")


def check_cost_per_hero(cards, registry):
    """Alliance인데 costPerHero가 없는 카드 경고 (웨이브7 §6-2).

    Alliance 키워드 자체는 인당 비용을 뜻하지 않는다(13장 중 인쇄 인당 비용은
    40053·44046·53019뿐, 2026-12-14 실물 이미지 확인). CDB cost_per_hero가
    로컬에 없어 자동 판정은 불가하므로, 실물 확인이 끝난 고정 비용 카드를
    레지스트리 costPerHeroChecked에 등록해 경고를 끄는 방식이다.
    비용 0 이하 카드는 인당 비용 아이콘이 있을 수 없어 제외한다
    (웨이브11 외부감사 §5-5 — 61026 삶의 기쁨 비용 0 Alliance 오탐.
     61026은 레지스트리 costPerHeroChecked에도 이미 등록돼 있다).
    """
    checked = registry.get("costPerHeroChecked", {})
    for code, card in sorted(cards.items()):
        if not re.search(r"\bAlliance\b", card.get("textEn") or ""):
            continue
        if card.get("costPerHero"):
            continue
        if (card.get("cost") or 0) <= 0:
            continue
        if code in checked:
            continue
        warn("인당비용", f"{code} {card.get('ko')} Alliance인데 costPerHero 없음 — "
                         f"실물 비용 인당 아이콘 확인 후보 (고정 비용이면 costPerHeroChecked 등록)")


def check_team_up_registration(cards, registry):
    """본문 Team-Up 카드가 Deck.cs TeamUpPairs에 등록됐는지 경고 (웨이브7 §6-3).

    등록이 없으면 아무 영웅 덱에나 들어가고 플레이 조건 판정도 열리지 않는다.
    자체 PlayBlock 판정 카드의 캐릭터 쌍 대조는 이름→코드 매핑이 데이터에
    없어 자동화하지 않는다(수동 검수 몫).
    """
    known = registry.get("teamUpUnregisteredKnown", {})
    deck_src = read_code(os.path.join(ENGINE, "Deck.cs"))
    m = re.search(r"TeamUpPairs\s*=\s*new Dictionary.*?\n\s*\};", deck_src, re.S)
    registered = set(re.findall(r'\{\s*"([0-9]{5}[a-z]?)"', m.group(0))) if m else set()
    if not registered:
        warn("팀업", "Deck.cs TeamUpPairs를 파싱하지 못해 팀업 등록 검사를 건너뜀")
        return
    for code, card in sorted(cards.items()):
        if re.search(r"Team-Up \(", card.get("textEn") or "") and code not in registered \
                and code not in known:
            warn("팀업", f"{code} {card.get('ko')} 본문에 Team-Up이 있는데 "
                         f"Deck.cs TeamUpPairs에 없음 — 덱 제한·플레이 조건 미등록 후보")
    for code in sorted(registered):
        card = cards.get(code)
        if card is not None and not re.search(r"Team-Up \(", card.get("textEn") or ""):
            warn("팀업", f"{code} {card.get('ko')} TeamUpPairs에 있으나 본문에 Team-Up 없음 "
                         f"(데이터/등록 확인)")


def check_module_quantities(cards, registry):
    """모듈러 엔트리 수량 n과 cards.json qty 불일치 경고 (웨이브6 §6-4)."""
    known = registry.get("moduleQtyKnown", {})
    with open(os.path.join(ENGINE, "Data", "cards.json"), encoding="utf-8") as f:
        modules = json.load(f).get("modules", [])
    for mod in modules:
        for entry in mod.get("entries", []):
            code, n = entry.get("code"), entry.get("n")
            card = cards.get(code)
            if card is None:
                warn("모듈러", f"{mod.get('key')} 엔트리 {code}가 cards.json에 없음")
                continue
            qty = card.get("qty")
            if qty is not None and n != qty and f"{mod.get('key')}:{code}" not in known:
                warn("모듈러", f"{mod.get('key')}({mod.get('ko')}) {code} {card.get('ko')} "
                               f"엔트리 {n}장 != qty {qty}장 — 물리 수량 확인 후보 "
                               f"(의도적이면 moduleQtyKnown에 '{mod.get('key')}:{code}' 등록)")


def check_boost_text_split(cards, registry):
    """textEn <hr /> 구간에 Boost가 없는데 boostText가 있는 카드 경고 (웨이브6 §6-3).

    textEn이 CDB식 전체 본문(<hr /> 뒤 부스트 구간 포함)인 카드만 판정할 수 있다.
    구 팩 카드는 textEn에서 부스트 구간이 빠져 있어(32028류) 이 규칙으로 못 잡는다 —
    그쪽은 CDB real_text 스냅샷이 있어야 전수 대조가 된다.
    """
    known = registry.get("boostTextSplitKnown", {})
    for code, card in sorted(cards.items()):
        text_en = card.get("textEn") or ""
        if not card.get("boostText") or "<hr />" not in text_en or code in known:
            continue
        if not any("Boost" in seg for seg in text_en.split("<hr />")[1:]):
            warn("부스트분리", f"{code} {card.get('ko')} textEn <hr /> 뒤에 Boost 구간이 "
                               f"없는데 boostText가 있음 — 본문 ★능력을 boostText로 옮긴 후보")


# ── 레지스트리 초기화 ──────────────────────────────────────────────

def tag_threat_site(site):
    f, s = site["file"], site["snippet"]
    if f.endswith("Game.cs"):
        return "internal"          # PlaceThreat/RemoveThreat 내부 구현
    if "Setup" in s or "CampaignSetup" in f:
        return "setup"
    if "Wave66" in f and re.search(r"\b(ch|minion|Identity|mole|c)\.Threat", s):
        return "counter-reuse"     # 모조 캐릭터 위협 카운터를 Threat 필드에 저장
    if "Wave91" in f or "Wave92" in f:
        return "dedicated-counter"  # 슈트/경보 카운터 전용 경로
    if "WreckingCrew" in f:
        return "known-candidate"   # AddCrewThreatDirect — 방지 창 우회 확인됨
    return "known-candidate"


def init_registry():
    cards = load_cards()
    table, _ = parse_per_hero_tables()
    # 웨이브6 캠페인 부가 음모 5장은 공용 표가 아닌 Wave6Campaign 전용 경로로 인당 처리
    special = {c: "Wave6Campaign.cs 캠페인 셋업에서 BaseThreat×PlayerCount"
               for c in ("32171a", "32172a", "32173a", "32174a", "32175a")}
    # 웨이브7 캠페인 부가 음모 6장도 같은 방식 (W72CampaignSetup이 BaseThreat×PlayerCount,
    # 실물 인당 아이콘 확인 — 웨이브7 §6-5). 분류는 per-hero로 잡힌다.
    special.update({c: "Wave72Campaign.cs W72CampaignSetup에서 BaseThreat×PlayerCount (캠페인 특수 경로)"
                    for c in ("40190a", "40191a", "40192a", "40193a", "40194a", "40195a")})
    classified = {}
    for code, card in sorted(cards.items()):
        if card.get("type") in ("SideScheme", "PlayerSideScheme"):
            classified[code] = "per-hero" if code in table or code in special else "fixed"

    baseline, seen = [], {}
    for site in threat_direct_sites():
        key = (site["file"], site["snippet"])
        if key in seen:
            seen[key]["count"] += 1
            continue
        entry = {"file": site["file"], "snippet": site["snippet"],
                 "tag": tag_threat_site(site), "count": 1}
        seen[key] = entry
        baseline.append(entry)

    handlers = boost_handlers()
    legacy = boost_legacy_covered()
    boost_text = {c for c, v in cards.items() if v.get("boostText")}
    uncovered = sorted(boost_text - set(handlers) - legacy)
    # 공용 경로로 처리되는 것이 확인된 카드 (관통/압살/원거리 부여, 장착 전환)
    extra = {
        "16117": "Wave2.cs/VillainPhase.cs 압살·관통·원거리 부여 판정",
        "16132": "Wave2.cs 관통 부여 판정",
        "16134": "VillainPhase.cs 압살 부여 판정",
        "12028": "V192Extra.cs 부스트 시 장착 전환",
        "32028": "Wave2.cs/Wave6Cards.cs 장착 적 압살·관통 판정",
    }
    known_uncovered = [c for c in uncovered if c not in extra]
    no_text = sorted(set(handlers) - boost_text)

    deck_known = {}
    for code, card in sorted(cards.items()):
        m = re.search(r"Max (\d+) per deck", card.get("textEn") or "")
        if m and card.get("deckLimit") != int(m.group(1)):
            deck_known[code] = "기존 확인분 — 재판 대표 코드 통합 또는 미수정 후보 (AUDIT_RULES.md)"

    registry = {
        "_note": "tools/audit_check.py 레지스트리. 새 부가 음모는 threatClassification에 "
                 "실물 인당 아이콘 확인 후 분류해야 검사를 통과한다. "
                 "fixed 초기값은 웨이브1~9 기존 감사 기준 가정이며, 후속 검수에서 뒤집히면 "
                 "분류와 코드 표를 함께 고친다.",
        "threatClassification": classified,
        "perHeroSpecialPath": special,
        "threatDirectBaseline": baseline,
        "boostCoveredExtra": extra,
        "boostUncoveredKnown": known_uncovered,
        "boostHandlerNoTextKnown": no_text,
        "deckLimitMismatchKnown": deck_known,
        # 경고 전용 검사의 확인 완료 등록 (사유와 함께 사람이 채운다)
        "costPerHeroChecked": {},
        "teamUpUnregisteredKnown": {},
        "moduleQtyKnown": {},
        "boostTextSplitKnown": {},
    }
    with open(REGISTRY_PATH, "w", encoding="utf-8") as f:
        json.dump(registry, f, ensure_ascii=False, indent=1, sort_keys=True)
    print(f"레지스트리 생성: {REGISTRY_PATH}")
    print(f"  부가 음모 분류 {len(classified)}장 "
          f"(per-hero {sum(1 for v in classified.values() if v == 'per-hero')} / "
          f"fixed {sum(1 for v in classified.values() if v == 'fixed')})")
    print(f"  Threat 직접 대입 베이스라인 {len(baseline)}곳 "
          f"{dict(Counter(b['tag'] for b in baseline))}")
    print(f"  부스트 미커버 후보 {known_uncovered}")
    print(f"  deckLimit 불일치 기존분 {sorted(deck_known)}")



# ── 6. 동료 한도 제외 목록 ────────────────────────────────────
def check_ally_limit_exclusions(cards, registry):
    """본문 '동료 제한에 포함되지 않' 카드가 AllyCount 제외에 있는지 (웨이브9 §6-4)."""
    excluded = set()
    for path in engine_sources():
        src = read_code(path)
        # Players.cs AllyCount 줄 + 전용 제외 함수 본문의 코드 리터럴
        for m in re.finditer(r"AllyCount[^\n]*", src):
            excluded |= set(re.findall(r'"(\d{5}[a-z]?)"', m.group(0)))
        for fname in ("W93IsRescuedAlly", "W84LinkedAllyFree"):
            i = src.find("bool " + fname)
            if i >= 0:
                excluded |= set(re.findall(r'"(\d{5}[a-z]?)"', src[i:i + 2000]))
    known = registry.get("allyLimitExclusionKnown", {})
    for code, card in sorted(cards.items()):
        text = (card.get("text") or "") + (card.get("textEn") or "")
        if "동료 제한에 포함되지 않" in text or "does not count against your ally limit" in text:
            if code not in excluded and code not in known:
                fail("동료한도", f"{code} {card.get('ko')} 동료 제한 제외 문구가 있으나 "
                                 f"AllyCount 제외 목록/전용 함수에 없음")


# ── 7. ★부스트 아이콘 보정 함수 배선 ──────────────────────────
def check_dead_boost_helpers(cards, registry):
    """*ExtraBoostIcons/*BoostIconBonus public 함수의 호출 0회 검출 (웨이브10 §5-3)."""
    defs = {}
    all_src = ""
    for path in engine_sources():
        src = read_code(path)
        all_src += src + "\n"
        for m in re.finditer(r"public\s+(?:static\s+)?int\s+(\w*(?:ExtraBoostIcons|BoostIconBonus))\s*\(", src):
            defs[m.group(1)] = os.path.relpath(path, ROOT)
    known = registry.get("deadBoostHelperKnown", {})
    for name, path in sorted(defs.items()):
        calls = len(re.findall(r"\b" + re.escape(name) + r"\s*\(", all_src)) - 1  # 정의 제외
        if calls <= 0 and name not in known:
            fail("부스트배선", f"{name} ({path}) 호출 0회 — 아이콘 합산에 배선되지 않음")


# ── 8. 웨이브11 중앙 검수 제안 ─────────────────────────────────────
def check_replacement_char(cards, registry):
    """U+FFFD 깨진 문자 — cards.json 본문과 엔진 소스 전수."""
    for code, card in sorted(cards.items()):
        for field in ("ko", "text", "textEn", "boostText", "boostTextEn", "flavor"):
            if "\ufffd" in (card.get(field) or ""):
                fail("깨진문자", f"{code} {card.get('ko')} {field}에 U+FFFD")
    for path in engine_sources():
        if "\ufffd" in read(path):
            fail("깨진문자", f"{os.path.relpath(path, ROOT)}에 U+FFFD")


def check_fragment_mismatch(cards, registry):
    """조각 파일 수치 vs cards.json — 병합 오류(62030·62032 boost) 재발 방지."""
    known = registry.get("fragmentMismatchKnown", {})
    keys = ("boost", "atk", "thw", "def", "hp", "cost", "baseThreat")
    for fp in sorted(glob.glob(os.path.join(ROOT, "tools", "*_fragment.json"))):
        with open(fp, encoding="utf-8") as f:
            data = json.load(f)
        frag = data.get("cards", data)
        if isinstance(frag, list):
            frag = {c["code"]: c for c in frag if isinstance(c, dict) and "code" in c}
        for code, fc in sorted(frag.items()):
            card = cards.get(code)
            if not card or not isinstance(fc, dict):
                continue
            for k in keys:
                if k in fc and k in card and fc[k] != card[k] and code not in known:
                    fail("조각병합", f"{code} {card.get('ko')} {k}: 조각 {fc[k]} != cards.json {card[k]} "
                                     f"({os.path.basename(fp)}; 의도적이면 fragmentMismatchKnown 등록)")


def check_predamage_boost(cards, registry):
    """PreDamageBoostCodes 집합 ↔ ResolveBoostEffectsPreDamage switch 케이스 대조."""
    src = read_code(os.path.join(ENGINE, "VillainPhase.cs"))
    m = re.search(r"PreDamageBoostCodes = new HashSet<string>\s*\{(.*?)\};", src, re.S)
    code_set = set(re.findall(r'"(\d{5}[a-z]?)"', m.group(1))) if m else set()
    body = ""
    i = src.find("void ResolveBoostEffectsPreDamage()")
    if i >= 0:
        j = src.find("PreDamageBoostCodes = new HashSet", i)
        body = src[i:j if j > i else len(src)]
    case_set = set(re.findall(r'case\s+"(\d{5}[a-z]?)"', body))
    for code in sorted(code_set - case_set):
        fail("피해전부스트", f"{code} {cards.get(code, {}).get('ko')} PreDamageBoostCodes에 있으나 "
                             f"ResolveBoostEffectsPreDamage 케이스 없음(해결되지 않음)")
    for code in sorted(case_set - code_set):
        fail("피해전부스트", f"{code} {cards.get(code, {}).get('ko')} 케이스는 있으나 "
                             f"PreDamageBoostCodes에 없음(도달 불가)")
    for code in registry.get("preDamageBoostExpected", []):
        if code not in code_set:
            fail("피해전부스트", f"{code} {cards.get(code, {}).get('ko')} 피해 전 해결이 필요한데 "
                                 f"PreDamageBoostCodes에 없음(레지스트리 preDamageBoostExpected)")


def check_vulnerable(cards, registry):
    """취약 목록 대조 — 본문 Vulnerable 카드가 취약 처리 코드에 있는지."""
    covered = set()
    for path in engine_sources():
        src = read_code(path)
        # *VulnerableCodes 집합 리터럴
        for m in re.finditer(r"\w*VulnerableCodes\s*=\s*new HashSet<string>\s*\{(.*?)\};", src, re.S):
            covered |= set(re.findall(r'"(\d{5}[a-z]?)"', m.group(1)))
        # 취약 처리 함수 본문
        for m in re.finditer(r"(?:public|private|internal)[^\n]*\b(\w*(?:Vulnerable|AfterStatusAdded)\w*)\s*\([^)]*\)\s*\{", src):
            i = m.end()
            depth, j = 1, i
            while j < len(src) and depth:
                depth += {"{": 1, "}": -1}.get(src[j], 0)
                j += 1
            covered |= set(re.findall(r'"(\d{5}[a-z]?)"', src[i:j]))
    known = registry.get("vulnerableKnown", {})
    for code, card in sorted(cards.items()):
        if "Vulnerable" in (card.get("textEn") or "") and code not in covered and code not in known:
            fail("취약", f"{code} {card.get('ko')} 본문에 Vulnerable이 있으나 취약 처리 함수/집합에 없음")


def check_attachment_play_search(cards, registry):
    """경고 전용 — 장착물 코드를 Play/AllPlay에서 직접 찾는 지점.

    장착물은 호스트 Attachments에 붙어 있어 Play 목록 검색이 빗나갈 수 있다.
    Sense 업그레이드처럼 Play에 놓이는 장착물도 있어 실패가 아닌 경고로 둔다.
    """
    attachments = {c for c, x in cards.items() if x.get("kind") == "attachment"}
    known = registry.get("attachmentPlaySearchKnown", {})
    for path in engine_sources():
        for n, line in enumerate(read_code(path).splitlines(), 1):
            if not re.search(r"\b(?:AllPlay|Play)\.(?:FirstOrDefault|Where|Any|Count|First)\b", line):
                continue
            for code in re.findall(r'"(\d{5}[a-z]?)"', line):
                if code in attachments and code not in known:
                    warn("장착Play검색", f"{os.path.relpath(path, ROOT)}:{n} 장착물 {code} "
                                         f"{cards[code].get('ko')}를 Play에서 찾음 — 호스트 Attachments 확인 필요")


def check_top_look_truncation(cards, registry):
    """실패 — 플레이어 덱 맨 위 N장을 Deck.Take로 바로 자르는 지점.

    덱이 N장보다 적으면 버린 더미를 섞어 모자란 만큼 마저 봐야 한다
    (2026-12-15 결정, 제시카 드류의 아파트). TakeTopPlayerCards를 쓸 것.
    조우 덱(EncounterDeck.Take)은 대상이 아니다.
    """
    for path in engine_sources():
        for n, line in enumerate(read_code(path).splitlines(), 1):
            if re.search(r"(?<!Encounter)(?<!\w)Deck\.Take\(|\.Deck\.Take\(", line):
                fail("맨위보기절단", f"{os.path.relpath(path, ROOT)}:{n} Deck.Take 직접 사용 — "
                                      f"TakeTopPlayerCards로 교체 필요: {line.strip()[:100]}")


def check_auto_resource_payment(cards, registry):
    """실패 — 자원 비용을 플레이어 선택 없이 자동 버림으로 지불하는 패턴.

    2026-12-15 오상님 지시: 코스트로 자원을 지불할 때는 후보가 1장뿐이어도
    결제 창(Ui.Pay)이나 선택 창에서 직접 고르게 한다. 손패에서 자원 아이콘
    카드를 FirstOrDefault/비용순으로 골라 버리는 코드는 재도입 금지.
    """
    patterns = [
        re.compile(r"Hand\.FirstOrDefault\([^)]*\.Res\b"),
        re.compile(r"Hand\.Where\([^)]*\.Res\.Count > 0\)\s*\n?\s*\.OrderBy\([^)]*Cost[^)]*\)\.FirstOrDefault"),
    ]
    for path in engine_sources():
        src = read_code(path)
        for pat in patterns:
            for m in pat.finditer(src):
                n = src[:m.start()].count("\n") + 1
                fail("자동자원지불", f"{os.path.relpath(path, ROOT)}:{n} 자원 비용 자동 선택 — "
                                      f"Ui.Pay 결제 창으로 교체 필요")


def check_log_name_first_wins(cards, registry):
    """실패 — 로그 카드명 태그가 이름→첫 코드 표로 동명 카드를 뭉개는 패턴.

    동명 카드가 532종(히어로/동료/하수인 캡틴 마블 등)이라 이름→코드 표에
    첫 코드만 남기면 동료 로그에 히어로 상세가 뜬다(2026-12-15 제보).
    판정은 엔진 LogCardNames.Resolve(구역+문맥)를 쓸 것.
    """
    pat = re.compile(r"if\s*\(\s*!\s*(\w+)\.ContainsKey\([^)]*\.Ko\)\s*\)\s*\1\[[^\]]*\.Ko\]\s*=")
    for path in engine_sources() + sorted(glob.glob(os.path.join(ROOT, "MarvelChampionsPC", "**", "*.cs"), recursive=True)):
        if os.sep + "obj" + os.sep in path or os.sep + "bin" + os.sep in path:
            continue
        src = read_code(path)
        for m in pat.finditer(src):
            n = src[:m.start()].count("\n") + 1
            fail("로그동명카드", f"{os.path.relpath(path, ROOT)}:{n} 이름→첫 코드 표 — "
                                  f"동명 카드가 뭉개진다. LogCardNames.Resolve로 교체 필요")


def check_resource_times_display(cards, registry):
    """실패 — 자원 개수를 '육체 ×2'로 접어 표시하는 패턴.

    2026-12-15 오상님 지시: 소모 아이콘은 개수만큼 나란히 보여 준다
    (드랭의 창 정신·육체·육체). 평문은 CardText.IconsKo /
    PaymentRules.Describe를 쓸 것. 위협·피해 등 자원 아닌 × 표기는 대상 아님.
    """
    pat = re.compile(r'(?:정신|육체|에너지|만능|ResName\([^)]*\))[^"\n]{0,12}×')
    ui = sorted(glob.glob(os.path.join(ROOT, "MarvelChampionsPC", "**", "*.cs"), recursive=True))
    for path in engine_sources() + ui:
        if os.sep + "obj" + os.sep in path or os.sep + "bin" + os.sep in path:
            continue
        src = read_code(path)
        for m in pat.finditer(src):
            n = src[:m.start()].count("\n") + 1
            fail("자원아이콘표기", f"{os.path.relpath(path, ROOT)}:{n} 자원 ×N 접기 표기 — "
                                  f"아이콘 개수만큼 나란히(CardText.IconsKo) 교체 필요")


# ── 9. 웨이브11 외부감사 §5 검사기 보완 ─────────────────────────────
# 예외 목록은 레지스트리가 아니라 AUDIT_RULES.md에서 파싱한다(사유를 사람이 읽는
# 문서에 남기기 위함). 형식: "### <marker> ..." 절 아래 "- `항목` — 사유" 줄.

AUDIT_RULES_PATH = os.path.join(ROOT, "AUDIT_RULES.md")


def audit_rules_exceptions(marker):
    try:
        text = read(AUDIT_RULES_PATH)
    except OSError:
        return set()
    items = set()
    in_section = False
    for line in text.splitlines():
        if re.match(r"#{2,3}\s", line):
            in_section = marker in line
            continue
        if in_section:
            m = re.match(r"\s*-\s*`([^`]+)`", line)
            if m:
                items.add(m.group(1).strip())
    return items


_HOOK_NAME = r"(?:Run)?W\d{2,3}[A-Z]\w*|V\d{3}[A-Z]\w*"
_HOOK_CALL_RE = re.compile(r"\b(" + _HOOK_NAME + r")\s*\(")
_HOOK_WORD_RE = re.compile(r"\b(?:" + _HOOK_NAME + r")\b")
_HOOK_DECL_RE = re.compile(
    r"(?m)^[ \t]*(?:public|private|internal|protected)\b[^;{}()\n]*?\b("
    + _HOOK_NAME + r")\s*\(")


def check_header_hooks(cards, registry):
    """파일 머리말 훅 이름 ↔ 호출부 0회 검사 (웨이브11 외부감사 §5-1).

    각 엔진 파일의 첫 class 선언 앞 /// 머리말에 "W###…(" 형태로 적힌 훅은
    중앙 병합 때 공용 파일에 연결해야 하는 지점이다. 엔진 전체(주석 제거)에서
    이름 등장 횟수에서 선언 횟수를 뺀 값이 0이면 어디서도 불리지 않는다는 뜻이라
    실패로 잡는다(정의조차 없는 머리말 잔재도 포함). 자기 재귀 호출만 있는
    함수는 통과하는 한계가 있다. 무해함이 확인된 죽은 함수는 AUDIT_RULES.md
    "머리말 훅 검사 예외"에 사유와 함께 등록하고, 배선돼 예외가 낡으면 경고한다.
    """
    word_count = Counter()
    decl_count = Counter()
    for path in engine_sources():
        src = read_code(path)
        word_count.update(_HOOK_WORD_RE.findall(src))
        decl_count.update(_HOOK_DECL_RE.findall(src))

    header_names = {}  # 이름 -> 머리말에 적힌 파일들
    for path in engine_sources():
        header = []
        for line in read(path).splitlines()[:400]:
            if header and re.search(r"\bclass\s+\w+", line):
                break
            if line.strip().startswith("///"):
                header.append(line)
        for name in set(_HOOK_CALL_RE.findall("\n".join(header))):
            header_names.setdefault(name, []).append(os.path.relpath(path, ROOT))

    exceptions = audit_rules_exceptions("머리말 훅 검사 예외")
    for name in sorted(header_names):
        calls = word_count[name] - decl_count[name]
        if calls <= 0 and name not in exceptions:
            fail("머리말훅", f"{name} ({', '.join(header_names[name])} 머리말) 호출 0회 — "
                             f"공용 파일에 배선되지 않았거나 머리말 잔재다. 배선하거나, "
                             f"무해하면 AUDIT_RULES.md '머리말 훅 검사 예외'에 사유와 함께 등록")
    for name in sorted(exceptions):
        calls = word_count[name] - decl_count[name]
        if calls > 0:
            warn("머리말훅", f"예외 {name}에 호출이 생김 — AUDIT_RULES.md 예외 목록 정리 대상")
        elif name not in header_names and word_count[name] == 0:
            warn("머리말훅", f"예외 {name}이 머리말에도 코드에도 없음 — 예외 목록 정리 대상")
    return len(header_names)


def check_playblock_only(cards, registry):
    """PlayBlock 전용 카드 검사 (웨이브11 외부감사 §5-2).

    핸들러가 PlayBlock뿐인 카드는 직접 플레이를 막는 판정만 있고 효과 해결
    핸들러가 없다. 비용이 정상(0 이상)이면 일반 플레이 흐름·인라인 코드가
    효과를 맡을 수 있어, 코드 리터럴이 핸들러 파일 밖에 전혀 없을 때만 경고한다.
    비용 ★(cost<0)는 직접 결제가 불가능하므로 대체 경로가 필수다:
    PlayerActions.cs에 코드 리터럴이 있거나, PlayerActions가 부르는 함수
    (2단계 호출까지) 본문에 코드 리터럴이 있어야 통과한다. 60040a/b/c는
    W111TryPhotographic이 PlayCardCore에 배선되기 전에는 이 검사에 걸렸다.
    """
    triggers = defaultdict(set)
    for path in engine_sources():
        for code, attrs in re.findall(r'CardHandler\("([0-9a-z]+)"([^)]*)\)',
                                      read_code(path)):
            m = re.search(r"Trigger\s*=\s*CardTrigger\.(\w+)", attrs)
            triggers[code].add(m.group(1) if m else "Event")  # 기본값 Event
    only = sorted(c for c, t in triggers.items() if t == {"PlayBlock"})

    # 대체 경로 증거: PlayerActions 직접 리터럴 + 거기서 부르는 함수 본문의 리터럴
    pa_src = read_code(os.path.join(ENGINE, "PlayerActions.cs"))
    alt_codes = set(re.findall(r'"(\d{5}[a-z]?)"', pa_src))
    bodies = defaultdict(list)
    for path in engine_sources():
        src = read_code(path)
        if '"' not in src:
            continue
        for name, body in method_bodies(src, r"[A-Za-z_]\w*"):
            if '"' in body:
                bodies[name].append(body)
    frontier = set(re.findall(r"\b([A-Za-z_]\w*)\s*\(", pa_src))
    seen = set()
    for _ in range(2):
        nxt = set()
        for name in frontier - seen:
            seen.add(name)
            for body in bodies.get(name, []):
                alt_codes |= set(re.findall(r'"(\d{5}[a-z]?)"', body))
                nxt |= set(re.findall(r"\b([A-Za-z_]\w*)\s*\(", body))
        frontier = nxt

    exceptions = audit_rules_exceptions("PlayBlock 전용 검사 예외")
    for code in only:
        card = cards.get(code)
        if card is None or code in exceptions:
            continue
        cost = card.get("cost")
        if cost is not None and cost < 0 and \
                card.get("type") in ("Event", "Ally", "Upgrade", "Support",
                                     "PlayerSideScheme"):
            if code not in alt_codes:
                fail("PlayBlock전용", f"{code} {card.get('ko')} PlayBlock 핸들러뿐이고 "
                                       f"비용 ★인데 PlayerActions에서 도달 가능한 대체 "
                                       f"경로가 없음 — 낼 수 없는 카드 후보")
        else:
            outside = any(f'"{code}"' in read_code(p) for p in engine_sources()
                          if "Cards" + os.sep + "Handlers" not in p)
            if not outside:
                warn("PlayBlock전용", f"{code} {card.get('ko')} PlayBlock 핸들러뿐이고 "
                                       f"코드 리터럴이 핸들러 파일 밖에 없음 — 효과 경로 확인 후보")
    return len(only)


def _victory_value(card):
    if card.get("victory") is not None:
        return card["victory"]
    m = re.search(r"승리\s*(-?\d+)", card.get("text") or "")
    return int(m.group(1)) if m else None


def _sign_covered(body, value):
    """본문의 VictoryValue 부호 조건이 value를 덮는가."""
    ops = {"<": lambda a, b: a < b, ">": lambda a, b: a > b,
           "<=": lambda a, b: a <= b, ">=": lambda a, b: a >= b,
           "==": lambda a, b: a == b, "!=": lambda a, b: a != b}
    for op, num in re.findall(r"VictoryValue\s*(<=|>=|==|!=|<|>)\s*(-?\d+)", body):
        if ops[op](value, int(num)):
            return True
    return False


def check_victory_defeat_path(cards, registry):
    """승리값 ≠ 0 카드 격파경로 경고 (웨이브11 외부감사 §5-6).

    값은 데이터 victory 필드, 없으면 본문 "승리 N"(엔진 Sm.cs 파서와 같은 기준).
    타입별 격파 함수 본문에 코드 하드코딩이 있거나, VictoryValue 부호 공용
    분기가 값을 덮거나, 하수인/부가 음모는 SmTryScoreVictory(승리값 ≠ 0 공용)나
    ToEncounterDiscard(HasVictory 공용 분기)를 경유하면 통과한다.
    플레이어 부가 음모는 W71HasVictoryKeyword 경로를 본다. 경고 전용이다 —
    시나리오 전용 처리처럼 정적 판정이 안 되는 경로가 있을 수 있다.
    """
    bodies = {}
    for path in engine_sources():
        src = read_code(path)
        for name in ("DefeatAlly", "DefeatMinion", "CompleteSideScheme",
                     "ToEncounterDiscard", "SmTryScoreVictory",
                     "W71CompletePlayerSideScheme"):
            if name in src and name not in bodies:
                found = method_bodies(src, name)
                if found:
                    bodies[name] = found[0][1]
    exceptions = audit_rules_exceptions("승리 격파경로 검사 예외")
    checked = 0
    for code, card in sorted(cards.items()):
        if card.get("type") not in ("Ally", "Minion", "SideScheme",
                                    "PlayerSideScheme"):
            continue
        value = _victory_value(card)
        if not value or code in exceptions:
            continue
        checked += 1
        body_name = {"Ally": "DefeatAlly", "Minion": "DefeatMinion",
                     "SideScheme": "CompleteSideScheme",
                     "PlayerSideScheme": "W71CompletePlayerSideScheme"}[card["type"]]
        body = bodies.get(body_name, "")
        covered = f'"{code}"' in body or _sign_covered(body, value)
        if not covered and card["type"] in ("Minion", "SideScheme"):
            sm = bodies.get("SmTryScoreVictory", "")
            if "SmTryScoreVictory(" in body and "VictoryDisplay.Add" in sm:
                covered = True  # 승리값 ≠ 0이면 승리 영역 (음수 포함)
            td = bodies.get("ToEncounterDiscard", "")
            if "ToEncounterDiscard(" in body and _sign_covered(td, value):
                covered = True
        if not covered and card["type"] == "PlayerSideScheme":
            covered = "W71HasVictoryKeyword(" in body and \
                "VictoryDisplay.Add" in body and \
                ("Victory " in (card.get("textEn") or "")
                 or (card.get("text") or "").startswith("승리"))
        if not covered:
            warn("승리격파경로", f"{code} {card.get('ko')} 승리 {value}인데 "
                                 f"{body_name} 공용 분기·코드 하드코딩 어디에도 없음 — "
                                 f"격파 시 승리 영역으로 가는지 확인 후보")
    return checked


def main():
    if "--init-registry" in sys.argv:
        init_registry()
        return 0
    if not os.path.exists(REGISTRY_PATH):
        print("레지스트리가 없습니다. 먼저 --init-registry 로 생성하세요.")
        return 2
    with open(REGISTRY_PATH, encoding="utf-8") as f:
        registry = json.load(f)
    cards = load_cards()

    table = check_per_hero(cards, registry)
    sites, candidates = check_threat_direct(registry)
    handlers, boost_text = check_boost(cards, registry)
    mismatches = check_deck_limit(cards, registry)
    # 경고 전용 (실패로 만들지 않는다)
    check_base_threat_fixed_local(cards, registry, table)
    check_cost_per_hero(cards, registry)
    check_team_up_registration(cards, registry)
    check_module_quantities(cards, registry)
    check_boost_text_split(cards, registry)
    check_ally_limit_exclusions(cards, registry)
    check_dead_boost_helpers(cards, registry)
    check_replacement_char(cards, registry)
    check_fragment_mismatch(cards, registry)
    check_predamage_boost(cards, registry)
    check_vulnerable(cards, registry)
    check_attachment_play_search(cards, registry)
    check_top_look_truncation(cards, registry)
    check_auto_resource_payment(cards, registry)
    check_log_name_first_wins(cards, registry)
    check_resource_times_display(cards, registry)
    # 웨이브11 외부감사 §5 보완
    header_hooks = check_header_hooks(cards, registry)
    playblock_only = check_playblock_only(cards, registry)
    victory_checked = check_victory_defeat_path(cards, registry)

    print(f"인당 시작 위협: 표 {len(table)}장, 부가 음모 분류 "
          f"{len(registry.get('threatClassification', {}))}장")
    print(f"Threat 직접 대입: {len(sites)}곳 (미수정 후보 {len(candidates)}곳은 경고로만 표시)")
    print(f"부스트: ★부스트 {len(boost_text)}장, 핸들러 {len(handlers)}코드")
    print(f"deckLimit 불일치: {len(mismatches)}장 (전부 기존 등록분이면 통과)")
    print(f"머리말 훅: {header_hooks}개, PlayBlock 전용: {playblock_only}장, "
          f"승리값≠0 격파경로: {victory_checked}장")
    for w in WARNINGS:
        print("  경고", w)
    if FAILURES:
        print(f"\n실패 {len(FAILURES)}건:")
        for msg in FAILURES:
            print("  ✗", msg)
        return 1
    print("\n검사 통과 (경고는 기존 후보 목록)")
    return 0


if __name__ == "__main__":
    sys.exit(main())
