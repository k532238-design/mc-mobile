using System;
using System.Linq;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>
    /// v3.15.16 — 보복으로 동료가 쓰러져도 "공격한 뒤" 반응은 해결된다(사용자 결정 2026-12-12).
    /// RRG p.13 공격 해결 순서: 7 강제 반응(보복) → 8 일반 반응 → 9 결과 피해.
    /// 보복은 StrikeAndRetaliate 안에서 반응들보다 먼저 해결되므로, 체력 1인 동료가 보복으로
    /// 쓰러지면 예전에는 반응이 스킵됐다(04032는 Play.Contains 게이트, 12017은 장착물 함께 버림,
    /// 21019는 격파 뒤 프롬프트). v3.15.15가 결과 피해 앞으로 옮긴 3개 반응의 보복 버전이다.
    /// 잭 플래그(20011)는 같은 문장("저지한 뒤")이지만 효과가 자기 자신에게 놓는 카운터라,
    /// 결과 피해로 쓰러지면 카운터도 함께 사라져 관측 가능한 차이가 없어 코드 변경 없이 둔다.
    /// </summary>
    public static partial class Program
    {
        private static void V31516(StubUi ui)
        {
            Game g;

            // ══════════════════════════════════════════════════════ 04032 캡틴 마블
            Section("v3.15.16 — 04032 캡틴 마블: 보복으로 쓰러져도 카드 1장");
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "she-hulk");
            g.Form = Form.Hero; g.Play.Clear(); g.Minions.Clear(); g.Hand.Clear();
            Card captain = V3121Play(g, "04032");
            captain.Damage = captain.MaxHp - 1;   // 체력 1
            Card whip1 = V3121Minion(g, "01172", 4);   // 위플래시 — 보복 1
            ui.Chooser = p => 0;
            g.AllyAttack(captain, whip1);
            Check(!g.Play.Contains(captain) && g.Discard.Contains(captain),
                "04032: 보복 1에 체력 1인 캡틴 마블이 격파된다");
            Check(whip1.Damage == 2, "04032: 위플래시가 공격 피해 2를 받는다", "damage=" + whip1.Damage);
            Check(g.Hand.Count == 1, "04032: 격파됐어도 '기본 능력 사용 뒤' 카드 1장을 뽑는다",
                "hand=" + g.Hand.Count);

            // ══════════════════════════════════════════════════════ 12017 파워 글러브
            Section("v3.15.16 — 12017 파워 글러브: 보복으로 쓰러져도 피해 1");
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "she-hulk");
            g.Form = Form.Hero; g.Play.Clear(); g.Minions.Clear(); g.Hand.Clear();
            Card tigra = V3121Play(g, "01051");   // 티그라 — [[어벤져]] 동료, 하수인 격파 아니면 자체 반응 없음
            tigra.Damage = tigra.MaxHp - 1;   // 체력 1
            Card gloves = g.NewCard("12017");
            gloves.Zone = Zone.Play; gloves.Host = tigra; tigra.Attachments.Add(gloves); g.Play.Add(gloves);
            Card whip2 = V3121Minion(g, "01172", 4);   // 위플래시 — 보복 1
            ui.Chooser = p => p.Title != null && p.Title.Contains("파워 글러브")
                ? p.Options.FindIndex(o => (o.Tag as Card) == whip2) : 0;
            g.AllyAttack(tigra, whip2);
            Check(!g.Play.Contains(tigra) && g.Discard.Contains(tigra),
                "12017: 보복 1에 체력 1인 티그라가 격파된다");
            Check(whip2.Damage == 3, "12017: 격파됐어도 파워 글러브 피해 1이 들어간다 (공격 2 + 글러브 1)",
                "damage=" + whip2.Damage);

            // ══════════════════════════════════════════════════════ 21019 블레이드
            Section("v3.15.16 — 21019 블레이드: 보복으로 쓰러지면 프롬프트 없이 넘어간다");
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "she-hulk");
            g.Form = Form.Hero; g.Play.Clear(); g.Minions.Clear(); g.Hand.Clear();
            Card blade = V3121Play(g, "21019");
            blade.Damage = blade.MaxHp - 1;   // 체력 1
            Card whip3 = V3121Minion(g, "01172", 4);   // 위플래시 — 보복 1
            for (int i = 0; i < 3; i++) { Card c = g.NewCard("01083"); c.Zone = Zone.Hand; g.Hand.Add(c); }
            int handBefore = g.Hand.Count;
            int promptsBefore = ui.Prompts.Count;
            ui.Chooser = p => 0;
            g.AllyAttack(blade, whip3);
            Check(!g.Play.Contains(blade) && g.Discard.Contains(blade),
                "21019: 보복 1에 체력 1인 블레이드가 격파된다");
            Check(g.Discard.Count(c => ReferenceEquals(c, blade)) == 1,
                "21019: 블레이드가 버린 더미에 정확히 1장만 있다 (중복 버림 없음)",
                "count=" + g.Discard.Count(c => ReferenceEquals(c, blade)));
            Check(g.Hand.Count == handBefore,
                "21019: 이미 격파돼 '버린다'가 충족됐으므로 자원을 내지 않는다",
                "hand=" + g.Hand.Count + "/" + handBefore);
            Check(!ui.Prompts.Skip(promptsBefore).Any(p => p.Title != null && p.Title.Contains("블레이드")),
                "21019: 격파된 블레이드에게 자원/버림 프롬프트를 띄우지 않는다");
        }
    }
}
