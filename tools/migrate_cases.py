#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""Wave 1B / Wave 2 카드 switch case 를 [CardHandler] 클래스로 옮긴다.

- case 본문은 **글자 그대로** 옮기고, Game 멤버 참조만 `g.` 로 한정한다.
- 옛 switch 는 같은 자리에서 새 시스템 호출로 바뀐다.
"""
import re
import sys

sys.path.insert(0, 'tools')
from extract_cases import read_lines, find_method, find_switch, parse_switch, body_source

MEMBERS = set(open('tools/game_members.txt', encoding='utf-8').read().split('\n'))
# 타입·enum 이름 — `Form.Hero` 처럼 점이 붙으면 그대로 둔다.
TYPE_NAMES = set('''Form Status Zone AnimKind SoundKind CardType ChoiceMode ThreatRemovalSource BoostKind Faction
Math Card CardDef PlayerState Game CardRuntime List Dictionary HashSet String Enum'''.split())
# 오브젝트 이니셜라이저 키로 쓰이는 이름 — `Title =` 처럼 왼쪽에 오면 그대로 둔다.
INIT_KEYS = set('''Title Message Label Name Code Index Size Detail Available Use MessageOf Card Cost Mode Options
PreviewCode CancelLabel CardKo RequireMix RequireEnergy EnergyNeeded RequirePhysical PhysicalNeeded Kind Text'''.split())
# 본문이 직접 대입하는 Game 속성 — `=` 왼쪽이어도 `g.` 를 붙인다.
ALLOW_ASSIGN = set('''EventCostPenalty FormChangedThisRound LeadFromTheFront AvengerAllyDiscount GoliathBoosted
Threat Form AttackBoost AttackBoostOverkill AerialTemp HelicarrierBonus'''.split())
# Game 의 static 멤버 — 인스턴스로 부를 수 없다.
STATIC_MEMBERS = set(open('tools/game_statics.txt', encoding='utf-8').read().split('\n'))
GAME_METHODS = set(open('tools/game_methods.txt', encoding='utf-8').read().split('\n'))

SKIP = {'G', 'null', 'true', 'false', 'this', 'base', 'default', 'typeof', 'nameof', 'new', 'is', 'as', 'var', 'out', 'ref', 'in', 'value'}

DECL = re.compile(r'\b(Card|int|bool|string|var|List<Card>|PlayerState|Status|ChoicePrompt|PaymentRequest|'
                  r'PaymentResult|HashSet<CardType>|HashSet<string>|int\[\]|CardDef|Faction|ResourceOption)\s+(\w+)')
FOREACH = re.compile(r'foreach\s*\(\s*\w+(?:<[^>]+>)?\s+(\w+)\s+in')
LAMBDA = re.compile(r'(\w+)\s*=>')
OUTIS = re.compile(r'\b(?:out|is)\s+(?:Card|int|bool|string|var)\s+(\w+)')


def locals_of(text):
    loc = set()
    for m in DECL.finditer(text):
        loc.add(m.group(2))
    for m in FOREACH.finditer(text):
        loc.add(m.group(1))
    for m in LAMBDA.finditer(text):
        loc.add(m.group(1))
    for m in OUTIS.finditer(text):
        loc.add(m.group(1))
    return loc


def transform_code(code, loc):
    """코드 조각에서 Game 멤버 참조에 g. 를 붙인다(문자열 리터럴 제외)."""
    out = []
    i = 0
    n = len(code)
    while i < n:
        ch = code[i]
        # 문자열 리터럴
        if ch == '"' or (ch == '$' and i + 1 < n and code[i + 1] == '"'):
            verbatim = ch == '$' and i + 1 < n and code[i + 1] == '@'
            start = i
            i += 1
            if ch == '$' and i < n and code[i] == '"':
                i += 1
            while i < n:
                if code[i] == '\\' and (i + 1 < n) and not verbatim:
                    i += 2
                    continue
                if code[i] == '"':
                    i += 1
                    break
                i += 1
            lit = code[start:i]
            # 보간 문자열의 { … } 안쪽만 코드로 취급
            if lit.startswith('$'):
                lit = re.sub(r'\{([^{}]*)\}', lambda m: '{' + transform_code(m.group(1), loc) + '}', lit)
            out.append(lit)
            continue
        if ch.isalpha() or ch == '_':
            j = i
            while j < n and (code[j].isalnum() or code[j] == '_'):
                j += 1
            ident = code[i:j]
            prev = code[i - 1] if i > 0 else ' '
            k = j
            while k < n and code[k] == ' ':
                k += 1
            at = code.find('//', j)
            nxt = code[k] if k < n else ' '
            word = ident
            if ident in STATIC_MEMBERS and prev != '.':
                word = 'Game.' + ident
            elif ident in MEMBERS and ident not in loc and ident not in SKIP and prev != '.':
                # 타입·enum 이름은 선언 위치(`Card x`)나 멤버 접근(`Form.Hero`)일 때 그대로 둔다.
                if ident in TYPE_NAMES and (nxt == '.' or prev == '<' or nxt in '>)],;' or
                                            (prev == '(' and nxt == ')') or
                                            (k < n and (code[k].isalpha() or code[k] == '_'))):
                    pass
                elif (nxt == '=' or (nxt in '+-|' and code[k + 1:k + 2] == '=')) and ident not in ALLOW_ASSIGN:
                    pass
                elif prev == '(' and nxt == ')' and ident in GAME_METHODS:
                    pass          # 메서드 그룹(`Select(ResName)`)
                else:
                    word = 'g.' + ident
            out.append(word)
            i = j
            continue
        out.append(ch)
        i += 1
    return ''.join(out)


def split_comment(line):
    """문자열 밖의 `//` 앞까지를 코드로, 나머지를 주석으로 나눈다."""
    in_str = False
    esc = False
    for i in range(len(line) - 1):
        ch = line[i]
        if in_str:
            if esc:
                esc = False
            elif ch == '\\':
                esc = True
            elif ch == '"':
                in_str = False
        else:
            if ch == '"':
                in_str = True
            elif ch == '/' and line[i + 1] == '/':
                return line[:i], line[i:]
    return line, ''


RETURN_EXPR = re.compile(r'^(\s*)return (.+);\s*$')


def transform_body(body, loc, convert_returns=True):
    res = []
    for line in body:
        code, comment = split_comment(line)
        code = transform_code(code, loc)
        if convert_returns:
            code = code.replace('return true;', 'return;').replace('return false;', 'return;')
        m = RETURN_EXPR.match(code)
        if m and m.group(2).strip() not in ('', 'true', 'false'):
            # void 핸들러 — 값을 돌려주는 `return X;` 는 `X;` + `return;` 로 나눈다.
            res.append(m.group(1) + m.group(2).strip() + ';' + comment)
            res.append(m.group(1) + 'return;')
            continue
        res.append(code + comment)
    return res


def dedent(lines, width=None):
    """공통 들여쓰기를 없엔다(기본: 가장 작은 들여쓰기)."""
    widths = [len(l) - len(l.lstrip(' ')) for l in lines if l.strip()]
    if not widths:
        return list(lines)
    w = min(widths) if width is None else width
    out = []
    for l in lines:
        if l.startswith(' ' * w):
            out.append(l[w:])
        elif not l.strip():
            out.append('')
        else:
            out.append(l.lstrip(' '))
    return out


def reindent(lines, width):
    pad = ' ' * width
    return [(pad + l) if l.strip() else '' for l in lines]


def strip_outer_brace(lines):
    b = list(lines)
    if b and b[0].strip() == '{':
        b = b[1:]
        # 마지막 `}` 는 본문 끝
        for i in range(len(b) - 1, -1, -1):
            if b[i].strip() == '}':
                b = b[:i] + b[i + 1:]
                break
    return b


def top_break_to_return(lines, to='return;'):
    depth = 0
    out = []
    for l in lines:
        code, comment = split_comment(l)
        if depth == 0 and 'break;' in code:
            code = code.replace('break;', to)
        out.append(code + comment)
        depth += l.count('{') - l.count('}')
    return out


TRIG = {
    'Event': ('CardTrigger.Event', 'IEventCardHandler',
              'void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay)', 'card'),
    'AllyEnter': ('CardTrigger.AllyEnter', 'IAllyEnterHandler',
                  'void OnEnterPlay(CardRuntime rt, Card ally)', 'ally'),
    'Activate': ('CardTrigger.Activate', 'IActivateHandler',
                 'void Activate(CardRuntime rt, Card c)', 'c'),
    'Treachery': ('CardTrigger.Treachery', 'ITreacheryHandler',
                  'void ResolveWhenRevealed(CardRuntime rt, Card c)', 'c'),
    'MinionEnter': ('CardTrigger.MinionEnter', 'IMinionEnterHandler',
                    'void OnMinionEnter(CardRuntime rt, Card m)', 'm'),
    'SideSchemeEnter': ('CardTrigger.SideSchemeEnter', 'ISideSchemeEnterHandler',
                        'void OnSideSchemeEnter(CardRuntime rt, Card s)', 's'),
    'SideSchemeDefeat': ('CardTrigger.SideSchemeDefeat', 'ISideSchemeDefeatHandler',
                         'void OnSideSchemeDefeated(CardRuntime rt, Card s)', 's'),
    'Obligation': ('CardTrigger.Obligation', 'IObligationHandler',
                   'void ResolveSecondOption(CardRuntime rt, Card c)', 'c'),
    'Attach': ('CardTrigger.Attach', 'IAttachHandler',
               'void Attach(CardRuntime rt, Card c)', 'c'),
}


class Job(object):
    def __init__(self, path, method, trigger, prefix, title, param, skip=(), pack=None, prelude=None,
                 no_delegate=False, bool_return=False):
        self.path = path
        self.method = method
        self.trigger = trigger
        self.prefix = prefix          # 클래스 이름 접두 (Wave1BEvent 등)
        self.title = title            # 문서 주석용
        self.param = param            # 위임 호출에 넘길 인자 이름
        self.skip = set(skip)
        self.pack = pack
        self.prelude = prelude
        self.no_delegate = no_delegate   # switch 만 지운다(디스패치는 앞선 공용 진입점이 이미 한다)
        self.bool_return = bool_return   # 핸들러가 bool 을 돌려준다(장착: 못 붙였으면 기본 경로로)


def generate(jobs):
    classes = []
    delegations = {}
    stats = []
    for job in jobs:
        lines = read_lines(job.path)
        m = find_method(lines, job.method)
        sw = find_switch(lines, m)
        groups, end = parse_switch(lines, sw)
        trig, iface, sig, pname = TRIG[job.trigger]
        if job.bool_return:
            sig = sig.replace('void Attach(', 'bool Attach(')
        count = 0
        for labels, comment, body in groups:
            codes = [c for c in labels if c not in job.skip]
            if not codes:
                continue
            body = body_source(body)
            loc = locals_of('\n'.join(body))
            b = strip_outer_brace(body)
            b = dedent(b)
            b = top_break_to_return(b, 'return true;' if job.bool_return else 'return;')
            b = [l.replace('new PlayCanceledException()', 'new Game.PlayCanceledException()') for l in b]
            b = transform_body(b, loc, convert_returns=not job.bool_return)
            b = reindent(b, 12)
            if all((not x.strip()) or x.strip().startswith('//') or x.strip().startswith('return;') for x in b):
                continue          # 하는 일이 없는 칸(예: 09002 웡 — 행동으로 사용)은 등록하지 않는다
            def _ends_with_return(lines):
                idx = [k for k, x in enumerate(lines) if x.strip()]
                if not idx:
                    return False
                k = idx[-1]
                if lines[k].strip().startswith('return'):
                    return True
                if lines[k].strip() == '}':
                    inner = [j for j in idx[:-1]]
                    return bool(inner) and lines[inner[-1]].strip().startswith('return')
                return False
            if not _ends_with_return(b):
                b.append(' ' * 12 + ('return true;' if job.bool_return else 'return;'))
            doc = ('%s — %s' % (codes[0], comment if comment else job.title))
            cls = '%s_%s' % (job.prefix, codes[0])
            pack_arg = ', Pack = "%s"' % job.pack if job.pack else ''
            attrs = '\n'.join('    [CardHandler("%s", Trigger = %s%s)]' % (c, trig, pack_arg) for c in codes)
            code = []
            code.append('    /// <summary>%s</summary>' % doc)
            code.append(attrs)
            code.append('    public sealed class %s : %s' % (cls, iface))
            code.append('    {')
            code.append('        public %s' % sig)
            code.append('        {')
            code.append('            Game g = rt.Game;')
            if job.prelude:
                code.append('            ' + job.prelude)
            code.extend(b)
            code.append('        }')
            code.append('    }')
            classes.append('\n'.join(code))
            count += len(codes)
        delegations[job.method] = (job, sw, end)
        stats.append((job.method, count))
    return classes, delegations, stats


def apply_edits(edits):
    """(path, sw, end, new_line) 목록을 파일별로 아래에서부터 적용한다."""
    by_file = {}
    for path, sw, end, line in edits:
        by_file.setdefault(path, []).append((sw, end, line))
    for path, items in by_file.items():
        lines = read_lines(path)
        for sw, end, new in sorted(items, key=lambda x: -x[0]):
            if new is None:
                out = lines[:sw] + lines[end + 1:]          # switch 만 삭제 — 뒤의 코드는 그대로
            else:
                out = lines[:sw] + [new] + lines[end + 1:]
                for i in range(sw + 1, len(out)):
                    if out[i].strip() == '':
                        continue
                    if out[i].strip() == 'return false;':
                        del out[i]
                    break
            lines = out
        with open(path, 'w', encoding='utf-8') as f:
            f.write('\n'.join(lines))


def rewrite_source(job, sw, end, trigger, call):
    """switch 블록을 새 시스템 호출로 바꾸고, 뒤따르는 `return false;` 를 지운다."""
    lines = read_lines(job.path)
    indent = ' ' * 12
    if trigger in ('Event', 'Activate', 'Obligation', 'Treachery', 'Attach'):
        new = indent + 'return ' + call + ';'
    else:
        new = indent + call + ';'
    out = lines[:sw] + [new] + lines[end + 1:]
    # 직후 `return false;` 제거(도달 불가)
    for i in range(sw + 1, len(out)):
        if out[i].strip() == '':
            continue
        if out[i].strip() == 'return false;':
            del out[i]
        break
    with open(job.path, 'w', encoding='utf-8') as f:
        f.write('\n'.join(out))
