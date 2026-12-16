#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""
Wave 2(레드 스컬의 부상) 카드 이관 드라이버 (3단계-②).

  python3 tools/migrate_wave2.py [--apply]
"""
# ⚠️ 1회용 이관 스크립트 — 소스를 **이관 전 상태**로 되돌린 뒤에만 다시 쓸 수 있다.
#    (이관 전 원본: build/pre_v23_src/*.cs) 지금 소스에는 옛 switch 가 없어 그대로 실행하면 안 된다.

import sys

sys.path.insert(0, 'tools')
from migrate_cases import Job, generate, apply_edits, TRIG

ENGINE = 'MarvelChampionsPC.Engine/'

# 발동 공통 관문 — ActivateWave2 첫머리의 '기술 절도' 검사(등록 카드도 같은 문구로 막힌다).
BLANK_GUARD = '''if (g.IsTextBlanked(c)) { g.Say(g.TextBlankBlock(c)); g.Ui.Sound(SoundKind.Deny); return; }'''

JOBS = [
    Job(ENGINE + 'Wave2.cs', 'ResolveWave2Event', 'Event', 'Wave2Event', 'Wave 2 이벤트', 'card', pack='wave2'),
    Job(ENGINE + 'Wave2Cards.cs', 'ActivateWave2', 'Activate', 'Wave2Activate', 'Wave 2 업그레이드·서포트·동료 발동', 'card',
        pack='wave2', prelude=BLANK_GUARD),
    Job(ENGINE + 'Wave2Cards.cs', 'OnWave2AllyEnter', 'AllyEnter', 'Wave2Ally', 'Wave 2 동료 등장', 'ally', pack='wave2'),
    Job(ENGINE + 'Wave2Cards.cs', 'ResolveWave2Obligation', 'Obligation', 'Wave2Obligation', 'Wave 2 의무', 'card', pack='wave2'),
    Job(ENGINE + 'Wave2Cards.cs', 'ResolveWave2Treachery', 'Treachery', 'Wave2Treachery', 'Wave 2 배반', 'card', pack='wave2'),
    Job(ENGINE + 'Wave2Cards.cs', 'OnWave2MinionEnter', 'MinionEnter', 'Wave2Minion', 'Wave 2 하수인 등장', 'm', pack='wave2',
        no_delegate=True),
    Job(ENGINE + 'Wave2Cards.cs', 'OnWave2SideSchemeEnter', 'SideSchemeEnter', 'Wave2SchemeEnter', 'Wave 2 부가 음모 등장', 's', pack='wave2'),
    Job(ENGINE + 'Wave2Cards.cs', 'OnWave2SideSchemeDefeated', 'SideSchemeDefeat', 'Wave2SchemeDefeat', 'Wave 2 부가 음모 격파', 's', pack='wave2',
        no_delegate=True),
    Job(ENGINE + 'Wave2Cards.cs', 'AttachWave2', 'Attach', 'Wave2Attach', 'Wave 2 장착', 'card', pack='wave2', skip=('04084',),
        no_delegate=True, bool_return=True),
]

CALL = {
    'Event': 'TryResolveEvent',
    'Activate': 'TryActivate',
    'AllyEnter': 'TryAllyEnter',
    'Obligation': 'TryObligation',
    'Treachery': 'TryTreachery',
    'MinionEnter': 'TryMinionEnter',
    'SideSchemeEnter': 'TrySideSchemeEnter',
    'SideSchemeDefeat': 'TrySideSchemeDefeat',
    'Attach': 'TryAttach',
}

RETURNS = ('Event', 'Activate', 'Obligation', 'Treachery', 'Attach')

HEADER = '''using System;
using System.Collections.Generic;
using System.Linq;

namespace MarvelChampionsPC.Engine.Cards.Handlers
{
    /// <summary>
    /// Wave 2(호크아이 · 스파이더우먼 · 레드 스컬의 부상) 플레이어 카드 · 조우 카드 핸들러.
    ///
    /// 기존 `Wave2.cs`(이벤트) · `Wave2Cards.cs`(발동·동료 등장·의무·배반·하수인·부가 음모·장착) 의
    /// switch 본문을 **글자 그대로** 옮긴 것이다. 로그 문구·호출 순서·연출은 한 글자도 바꾸지 않는다
    /// (카드 골든 765/765 · 영웅 골든 1,236/1,236 · 조우 골든 715/715 로 확인).
    ///
    /// 발동(Activate) 카드에는 `ActivateWave2` 첫머리의 '기술 절도' 관문을 그대로 넣었다 —
    /// 등록 카드도 본문이 무효면 같은 문구로 막힌다.
    /// </summary>
    public static class Wave2Handlers
    {
    }

'''


def main():
    apply = '--apply' in sys.argv
    classes, delegations, stats = generate(JOBS)
    text = HEADER + '\n'.join(classes) + '\n}\n'
    path = ENGINE + 'Cards/Handlers/Wave2Handlers.cs'
    if apply:
        with open(path, 'w', encoding='utf-8') as f:
            f.write(text)
        edits = []
        for method, (job, sw, end) in delegations.items():
            call = 'Cards.CardSystem.%s(this, %s%s%s)' % (
                CALL[job.trigger], TRIG[job.trigger][3],
                ', pay' if job.trigger == 'Event' else '',
                (', "' + job.pack + '"') if job.pack else '')
            if job.no_delegate:
                edits.append((job.path, sw, end, None))
                continue
            new = (' ' * 12 + 'return ' + call + ';') if job.trigger in RETURNS else (' ' * 12 + call + ';')
            edits.append((job.path, sw, end, new))
        apply_edits(edits)
    else:
        with open('build/preview_Wave2Handlers.cs', 'w', encoding='utf-8') as f:
            f.write(text)
    for m, c in stats:
        print('%-28s %3d codes' % (m, c))
    print('합계', sum(c for _, c in stats), 'codes /', len(classes), 'classes')


if __name__ == '__main__':
    main()
