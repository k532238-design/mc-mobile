#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""카드 switch case 블록을 (라벨 목록, 본문) 으로 뽑아낸다.

이관 스크립트(migrate_wave_*.py)의 공용 파서.
"""
import re


def read_lines(path):
    with open(path, encoding='utf-8-sig') as f:
        return f.read().split('\n')


def find_method(lines, name):
    """`public ... name(` 선언 줄 index(0-base) 를 돌려준다."""
    pat = re.compile(r'^        (public|internal|private|protected)[^=;]*\b' + re.escape(name) + r'\s*\(')
    for i, l in enumerate(lines):
        if pat.match(l):
            return i
    raise SystemExit('method not found: ' + name)


def find_switch(lines, start):
    """start 이후 첫 `switch (` 줄 index."""
    for i in range(start, len(lines)):
        if 'switch (' in lines[i]:
            return i
    raise SystemExit('switch not found after line ' + str(start))


def find_open_brace(lines, start):
    for i in range(start, len(lines)):
        if '{' in lines[i]:
            return i
    raise SystemExit('no brace after line ' + str(start))


def match_brace(lines, open_line):
    """open_line 에서 열린 `{` 의 짝 `}` 줄 index."""
    depth = 0
    for i in range(open_line, len(lines)):
        depth += lines[i].count('{') - lines[i].count('}')
        if depth == 0 and i > open_line:
            return i
    raise SystemExit('unbalanced braces from line ' + str(open_line))


CASE_RE = re.compile(r'^\s*case "([0-9a-zA-Z]+)":\s*(.*)$')


def _emitted(body):
    return any(l.strip() not in ('', '{', '}') for l in body)


def parse_switch(lines, switch_line):
    """switch 블록에서 [(labels, comment, body_lines)] 를 뽑는다.

    연달아 붙은 라벨(공유 본문)은 한 그룹으로 묶는다.
    """
    ob = find_open_brace(lines, switch_line)
    end = match_brace(lines, ob)
    i = ob + 1
    groups = []
    labels, comment = [], ''
    body = []
    depth = 0
    while i < end:
        line = lines[i]
        stripped = line.strip()
        if depth == 0:
            m = CASE_RE.match(line)
            if m:
                rest = m.group(2).strip()
                if labels and _emitted(body):
                    groups.append((labels, comment, body))
                    labels, comment, body = [], '', []
                labels.append(m.group(1))
                if rest.startswith('//'):
                    comment = rest[2:].strip()
                elif rest:
                    body.append(rest)
                i += 1
                continue
            if stripped.startswith('case '):
                raise SystemExit('unparsed case label: ' + line)
        if labels:
            body.append(line)
        depth += line.count('{') - line.count('}')
        i += 1
    if labels:
        groups.append((labels, comment, body))
    # case 사이에 놓인 주석(// ── 스파이더우먼 같은 구역 표시)은 **다음** 카드의 것으로 옮긴다.
    for i in range(len(groups) - 1):
        labels, comment, body = groups[i]
        tail = []
        while body and (not body[-1].strip() or body[-1].strip().startswith('//')):
            tail.insert(0, body.pop())
        if body:
            groups[i] = (labels, comment, body)
            nlabels, ncomment, nbody = groups[i + 1]
            groups[i + 1] = (nlabels, ncomment, tail + nbody)
    return groups, end


def body_source(body):
    """본문 줄 목록에서 앞뒤 공백 줄을 정리한다."""
    b = list(body)
    while b and not b[0].strip():
        b.pop(0)
    while b and not b[-1].strip():
        b.pop()
    return b
