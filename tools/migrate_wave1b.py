#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""
Wave 1B 카드 이관 드라이버 (3단계-②).

  python3 tools/migrate_wave1b.py [--apply]

--apply 없이 실행하면 생성될 핸들러 파일을 /tmp 에만 쓴다(미리보기).
"""
# ⚠️ 1회용 이관 스크립트 — 소스를 **이관 전 상태**로 되돌린 뒤에만 다시 쓸 수 있다.
#    (이관 전 원본: build/pre_v23_src/*.cs) 지금 소스에는 옛 switch 가 없어 그대로 실행하면 안 된다.

import sys

sys.path.insert(0, 'tools')
from migrate_cases import Job, generate, rewrite_source, TRIG

ENGINE = 'MarvelChampionsPC.Engine/'

JOBS = [
    Job(ENGINE + 'Wave1B.cs', 'ResolveWave1BEvent', 'Event', 'Wave1BEvent', 'Wave 1B 이벤트', 'card', pack='wave1b'),
    Job(ENGINE + 'Wave1B.cs', 'ActivateWave1B', 'Activate', 'Wave1BActivate', 'Wave 1B 업그레이드·서포트·동료 발동', 'card', pack='wave1b'),
    Job(ENGINE + 'Wave1B.cs', 'OnWave1BAllyEnter', 'AllyEnter', 'Wave1BAlly', 'Wave 1B 동료 등장', 'ally', pack='wave1b'),
    Job(ENGINE + 'Wave1B.cs', 'ResolveWave1BObligation', 'Obligation', 'Wave1BObligation', 'Wave 1B 의무', 'card', pack='wave1b'),
    Job(ENGINE + 'Wave1B.cs', 'ResolveWave1BTreachery', 'Treachery', 'Wave1BTreachery', 'Wave 1B 배반', 'card', pack='wave1b'),
]

HEADER = '''using System;
using System.Collections.Generic;
using System.Linq;

namespace MarvelChampionsPC.Engine.Cards.Handlers
{
    /// <summary>
    /// Wave 1B(토르 · 닥터 스트레인지 · 블랙 위도우 · 헐크 + 네메시스) 플레이어 카드 핸들러.
    ///
    /// 기존 `Wave1B.cs` 의 switch 본문을 **글자 그대로** 옮긴 것이다. 게임 상태는 `rt.Game` 의
    /// 공개 API로만 건드리고, 로그 문구·호출 순서·연출은 한 글자도 바꾸지 않는다
    /// (카드 골든 765/765 · 영웅 골든 1,236/1,236 · 조우 골든 715/715 로 확인).
    ///
    /// 카드 한 장의 본문은 클래스 하나에 모은다. 같은 본문을 쓰는 카드(지속 능력·자원 카드)는
    /// [CardHandler] 를 여러 번 붙인 클래스 하나로 묶었다.
    /// </summary>
    public static class Wave1BPlayerHandlers
    {
    }

'''


def main():
    apply = '--apply' in sys.argv
    classes, delegations, stats = generate(JOBS)
    text = HEADER + '\n'.join(classes) + '\n}\n'
    path = ENGINE + 'Cards/Handlers/Wave1BHandlers.cs'
    if apply:
        with open(path, 'w', encoding='utf-8') as f:
            f.write(text)
        # 원본 switch → 새 시스템 호출
        edits = []
        for method, (job, sw, end) in delegations.items():
            call = 'Cards.CardSystem.%s(this, %s%s%s)' % (
                {'Event': 'TryResolveEvent', 'Activate': 'TryActivate', 'AllyEnter': 'TryAllyEnter',
                 'Obligation': 'TryObligation', 'Treachery': 'TryTreachery'}[job.trigger],
                TRIG[job.trigger][3], ', pay' if job.trigger == 'Event' else '',
                (', "' + job.pack + '"') if job.pack else '')
            if job.trigger in ('Event', 'Activate', 'Obligation', 'Treachery', 'Attach'):
                new = ' ' * 12 + 'return ' + call + ';'
            else:
                new = ' ' * 12 + call + ';'
            edits.append((job.path, sw, end, new))
        from migrate_cases import apply_edits
        apply_edits(edits)
    else:
        with open('build/preview_Wave1BHandlers.cs', 'w', encoding='utf-8') as f:
            f.write(text)
    for m, c in stats:
        print('%-28s %3d codes' % (m, c))
    print('합계', sum(c for _, c in stats), 'codes /', len(classes), 'classes')


if __name__ == '__main__':
    main()
