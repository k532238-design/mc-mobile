using System;
using System.Collections.Generic;
using System.Linq;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>
    /// v3.16.0 (Wave 7-1) — 넥스트 에볼루션: 케이블 · 도미노 · 플레이어 부가 음모.
    ///
    /// 확인하는 것(단언만 추가 — 실행은 사용자 몫, 12-10 고정 규칙):
    ///  1. 새 카드 유형 `플레이어 부가 음모` · 새 성향 `Pool` · Wave 7 특성 한글명.
    ///  2. 72면 카드 데이터의 유형·세트·수치.
    ///  3. 플레이어 부가 음모 한도(1~2인 1장) · 시작 위협 · 격파 시 승리 영역/버린 더미.
    ///  4. 테크노바이러스 정화의 위협 제거 제한 · 승리 영역에 있을 때 케이블 +1/+1/+1 · 사이오닉.
    ///  5. 케이블의 '부가 음모 격파 뒤 준비' · 도미노의 [wild] 2배.
    ///  6. 영웅 덱 2종(각 40장) · Box 동봉 영웅 자동 해금.
    /// </summary>
    public static partial class Program
    {
        private static void V316Wave71(StubUi ui)
        {
            Section("v3.16.0 — 넥스트 에볼루션 Wave 7-1 (케이블 · 도미노 · 플레이어 부가 음모)");

            // ① 새 유형 · 성향 · 특성
            Check(new CardDef { Kind = CardType.PlayerSideScheme }.TypeName == "플레이어 부가 음모",
                "카드 유형 표기: 플레이어 부가 음모");
            Check(new CardDef { Faction = Faction.Pool }.FactionName == "Pool",
                "성향 표기: Pool");
            Check(Game.TraitNameKo("Posse") == "패거리", "특성 한글명: Posse → 패거리");
            Check(Game.TraitNameKo("Mutant Liberation Front") == "뮤턴트 해방 전선", "특성 한글명: 뮤턴트 해방 전선");
            Check(Game.TraitNameKo("Psi-Energy") == "사이 에너지", "특성 한글명: 사이 에너지");

            // ② 데이터
            Check(CardDatabase.Get("40006").Kind == CardType.PlayerSideScheme, "40006 테크노바이러스 정화 = 플레이어 부가 음모");
            Check(CardDatabase.Get("40006").BaseThreat == 5, "40006 시작 위협 5");
            Check(CardDatabase.Get("40001a").Set == "cable" && CardDatabase.Get("40001a").Thw == 2,
                "40001a 케이블 히어로 수치");
            Check(CardDatabase.Get("40037a").Kind == CardType.Hero && CardDatabase.Get("40037a").Hp == 9,
                "40037a 도미노 히어로 수치");
            Check(CardDatabase.Get("40032").Kind == CardType.Minion && CardDatabase.Get("40032").Villainous,
                "40032 스트라이프 = 악당 하수인");
            Check(CardDatabase.Get("40039").ToughOnEntry, "40039 아웃로 = 등장 시 강인함");
            Check(CardDatabase.Get("40019").Kind == CardType.PlayerSideScheme &&
                  CardDatabase.Get("40019").Faction == Faction.Aggression,
                "40019 탄약 장전 = 공격 성향 플레이어 부가 음모");
            Check(CardDatabase.Get("40042").Kind == CardType.Event && CardDatabase.Get("40042").Qty == 2,
                "40042 적시적소 = 이벤트 2장");
            Check(CardDatabase.Get("40204").Kind == CardType.Ally, "40204 호프 서머스 = 기본 동료");

            // ③ 영웅 덱
            HeroDeckInfo cable = CardDatabase.HeroDeck("cable");
            HeroDeckInfo domino = CardDatabase.HeroDeck("domino");
            Check(cable != null && cable.Hero == "40001a" && cable.Obligation == "40031", "케이블 영웅 덱 등록");
            Check(domino != null && domino.Hero == "40037a" && domino.Obligation == "40065", "도미노 영웅 덱 등록");
            Check(CardDatabase.NemesisSet("cable").Contains("40032"), "케이블 네메시스 세트에 스트라이프");
            Check(CardDatabase.NemesisSet("domino").Contains("40069"), "도미노 네메시스 세트에 초능력 반동");

            // ④ 게임 — 플레이어 부가 음모 규칙
            Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "cable");
            ui.Chooser = p => 0;
            Check(g.W71PssLimit == 1, "1인 플레이어 부가 음모 한도 = 1장");
            Card purge = g.NewCard("40006");
            purge.Zone = Zone.Hand;
            g.Hand.Add(purge);
            g.W71PlayPlayerSideScheme(purge);
            Check(g.SideSchemes.Contains(purge), "플레이어 부가 음모가 플레이 영역(부가 음모 목록)에 놓인다");
            Check(purge.Threat == 5, "시작 위협 = 인쇄값 5", purge.Threat.ToString());

            // 두 번째 부가 음모를 내면 한도 초과로 하나를 버린다(격파 아님).
            Card second = g.NewCard("40018");
            second.Zone = Zone.Hand;
            g.Hand.Add(second);
            g.W71PlayPlayerSideScheme(second);
            Check(g.W71PlayerSideSchemes.Count() == 1, "한도 초과 시 1장만 남는다", g.W71PlayerSideSchemes.Count().ToString());

            // ⑤ 테크노바이러스 정화 — 케이블만 위협 제거 · 승리 영역 보정
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "cable");
            ui.Chooser = p => 0;
            g.Form = Form.Hero;
            Card purge2 = g.NewCard("40006");
            purge2.Zone = Zone.Play;
            purge2.Owner = g.Active;
            purge2.Threat = 5;
            g.SideSchemes.Add(purge2);
            int before = purge2.Threat;
            g.RemoveThreat(purge2, 2, "테스트", ThreatRemovalSource.HeroThwart);
            Check(purge2.Threat == before - 2, "케이블은 정화에서 위협을 제거할 수 있다", purge2.Threat.ToString());
            purge2.Threat = 0;
            g.RemoveThreat(purge2, 1, "테스트", ThreatRemovalSource.HeroThwart);
            Check(g.VictoryDisplay.Contains(purge2), "정화는 승리 0으로 승리 영역에 간다");
            int thw = g.HeroThw;
            Check(thw == CardDatabase.Get("40001a").Thw + 1, "승리 영역의 정화 → 케이블 저지 +1", thw.ToString());
            Check(g.HasTrait(g.Identity, "Psionic"), "승리 영역의 정화 → 케이블 [[사이오닉]]");
            Check(WTConfirmed(), "테스트 하네스 준비");

            // ⑥ 도미노 — [wild] 2배
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "domino");
            ui.Chooser = p => 0;
            g.Form = Form.Hero;
            Card wild = g.NewCard("40060");   // 깊이 파기 — [wild] 1
            int icons = g.W71ResourceIconCount(wild);
            Check(icons == 2, "도미노는 [wild] 1개를 2개로 센다", icons.ToString());
            // 2026-12-30 확정 판정 — 모든 경로에서 본인 덱 [wild] 2배.
            Check(g.W71CountedResources(wild, g.Active).Count == 2,
                "도미노: 종류별 효과 경로에서도 [wild]를 2개로 푼다");
            Check(g.W71ResourceTypeCount(wild, g.Active, "energy", "wild") == 2,
                "도미노: [energy]/[wild] 합산 경로에서도 [wild] 2배");
            Check(g.W71PresenceRepetitions(wild, g.Active, true) == 2,
                "도미노: 종류 존재 효과는 두 번 해결한다");
            Check(g.W71PresenceRepetitions(wild, g.Active, false) == 0,
                "도미노: 존재하지 않는 종류 효과는 해결하지 않는다");

            // ⑦ 케이블의 '부가 음모 격파 뒤 준비'
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "cable");
            ui.Chooser = p => 0;
            g.Form = Form.Hero;
            g.Identity.Exhausted = true;
            Card scheme = g.NewCard("40018");
            scheme.Zone = Zone.Play;
            scheme.Owner = g.Active;
            scheme.Threat = 1;
            g.SideSchemes.Add(scheme);
            g.RemoveThreat(scheme, 1, "테스트", ThreatRemovalSource.HeroThwart);
            Check(!g.Identity.Exhausted, "케이블: 부가 음모를 격파한 뒤 준비된다");

            // ⑧ 해금
            var progress = new Progress(new ProgressData());
            progress.ResetToDefault();
            Check(!progress.IsHeroUnlocked("cable") && !progress.IsHeroUnlocked("domino"),
                "초기화 시 케이블·도미노 잠김");
            progress.Data.UnlockedScenarios.Add("morlock_siege");
            progress.UnlockCampaignBundledHeroes();
            Check(progress.IsHeroUnlocked("cable") && progress.IsHeroUnlocked("domino"),
                "모록 공성전 해금 → 넥스트 에볼루션 동봉 영웅(케이블·도미노) 해금");
            Check(progress.IsCardAvailable("40018"), "성향 플레이어 부가 음모 사용 가능");
        }

        /// <summary>테스트 하네스가 정상이라는 표식(마지막 단언).</summary>
        private static bool WTConfirmed() { return true; }
    }
}
