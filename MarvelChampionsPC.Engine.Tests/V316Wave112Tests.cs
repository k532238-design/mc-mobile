using System;
using System.Linq;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>
    /// Wave 11 구간 B — Fear No Evil [[부하]] 빌런 5종(불스아이·일렉트로·해머헤드·퍼플맨·타이포이드 메리).
    /// 실행은 사용자 몫(빌드/테스트 미실행 규칙) — 등록·수치·핵심 헬퍼만 확인한다.
    /// Program 등록: V316Wave112(ui); 한 줄 추가 필요(중앙 병합 담당).
    /// 전제: tools/wave11_60b_fragment.json이 cards.json에 병합되고, Wave112.cs 머리말의
    /// 중앙 배선(셋업 순서·부스트/피해/활성화 훅)이 연결된 상태. 시나리오 등록 자체는 구간 C 담당이라
    /// 여기서는 기본 게임 위에 카드를 직접 올려 헬퍼를 검증한다.
    /// </summary>
    public static partial class Program
    {
        private static void V316Wave112(StubUi ui)
        {
            Section("Wave 11 구간 B — 부하 빌런 5종");

            // 60면 등록(60065~60120 56코드 + 양면 4면)
            string[] must =
            {
                "60065", "60066", "60067", "60068a", "60068b", "60069", "60070", "60071",
                "60072", "60073", "60074", "60075", "60076", "60077", "60078", "60079",
                "60080", "60081", "60082", "60083", "60084", "60085", "60086", "60087",
                "60088", "60089", "60090", "60091", "60092", "60093", "60094", "60095",
                "60096", "60097", "60098", "60099", "60100", "60101", "60102", "60103",
                "60104", "60105", "60106", "60107", "60108", "60109", "60110a", "60110b",
                "60111a", "60111b", "60112", "60113a", "60113b", "60114", "60115", "60116",
                "60117", "60118", "60119", "60120",
            };
            int missing = must.Count(c => !CardDatabase.All.ContainsKey(c));
            Check(missing == 0 && must.Length == 60, "부하 빌런 60면 등록", "없는 코드 " + missing);

            // 빌런 수치(실물 이미지 대조)
            Check(CardDatabase.Get("60065").Sch == 0 && CardDatabase.Get("60065").Atk == 1 &&
                  CardDatabase.Get("60065").Hp == 14, "불스아이 (I) 암약0·공격1·HP14");
            Check(CardDatabase.Get("60067").Atk == 3 && CardDatabase.Get("60067").Hp == 18,
                "불스아이 (III) 공격3·HP18");
            Check(CardDatabase.Get("60076").Hp == 15 && CardDatabase.Get("60078").Sch == 2 &&
                  CardDatabase.Get("60078").Hp == 20, "일렉트로 (I) HP15 · (III) 암약2·HP20");
            Check(CardDatabase.Get("60086").Sch == 2 && CardDatabase.Get("60088").Atk == 3 &&
                  CardDatabase.Get("60088").Hp == 16, "해머헤드 (I) 암약2 · (III) 공격3·HP16");
            Check(CardDatabase.Get("60097").Atk == 0 && CardDatabase.Get("60099").Sch == 3 &&
                  CardDatabase.Get("60099").Hp == 17, "퍼플맨 (I) 공격0 · (III) 암약3·HP17");
            Check(CardDatabase.Get("60110a").Sch == 2 && CardDatabase.Get("60110a").Atk == 1 &&
                  CardDatabase.Get("60110a").Hp == 10, "타이포이드 메리 (A) 암약2·공격1·HP10");
            Check(CardDatabase.Get("60110b").Sch == 1 && CardDatabase.Get("60110b").Atk == 2 &&
                  CardDatabase.Get("60110b").Hp == 10, "블러디 메리 (A) 암약1·공격2·HP10");
            Check(CardDatabase.Get("60111a").Sch == 3 && CardDatabase.Get("60111b").Atk == 3 &&
                  CardDatabase.Get("60111a").Hp == 13 && CardDatabase.Get("60111b").Hp == 13,
                "타이포이드/블러디 메리 (B) HP13");

            // 확정 명칭·수량·부스트·증폭·영속
            Check(CardDatabase.Get("60068a").Ko == "아다만티움으로 보강된 척추" &&
                  CardDatabase.Get("60068b").Ko == "손상된 척추", "척추 양면 명칭");
            Check(CardDatabase.Get("60113a").Ko == "신뢰 구축" &&
                  CardDatabase.Get("60113b").Ko == "메리 워커", "신뢰 구축/메리 워커 명칭");
            Check(CardDatabase.Get("60071").Qty == 3 && CardDatabase.Get("60120").Qty == 3 &&
                  CardDatabase.Get("60101").Qty == 2, "끈질긴 추격·핸드의 감시자 3장, 소방관 2장");
            Check(CardDatabase.Get("60069").Boost == 3 && CardDatabase.Get("60115").Boost == 0,
                "판돈 올리기 부스트3 · 사이오닉 베기 부스트0");
            Check(CardDatabase.Get("60073").Amplify == 1 && CardDatabase.Get("60108").Amplify == 1 &&
                  CardDatabase.Get("60094").Amplify == 0, "증폭: 광적인 피의 갈망·암시의 힘");
            Check(CardDatabase.Get("60068a").Permanent && CardDatabase.Get("60079").Permanent &&
                  CardDatabase.Get("60113a").Permanent, "영속: 척추·전기 충전·신뢰 구축");
            Check(CardDatabase.Get("60073").BaseThreat == 4 && CardDatabase.Get("60113a").BaseThreat == 8,
                "고정 시작 위협: 광적인 피의 갈망 4 · 신뢰 구축 8");

            Game g = NewGame(ui);
            ui.Chooser = p => 0;

            // 아다만티움 척추: 한 번에 3까지만 받고 초과분은 카운터로, 6개 이상이면 뒤집힌다
            Card spine = new Card(CardDatabase.Get("60068a"));
            spine.Zone = Zone.Play;
            spine.Host = g.Villain;
            g.Villain.Attachments.Add(spine);
            int adjusted = g.W112AdjustVillainDamage(g.Villain, 8);
            Check(adjusted == 3 && spine.Def.Code == "60068a" && spine.Counters == 5,
                "척추가 피해 8을 3으로 제한(방지 5 카운터)");
            adjusted = g.W112AdjustVillainDamage(g.Villain, 5);
            Check(adjusted == 3 && spine.Def.Code == "60068b" && spine.Counters == 7,
                "척추 카운터 6개 이상이면 손상된 척추로 뒤집힘");
            g.Villain.Attachments.Remove(spine);

            // 조립 갑옷: 피해를 전부 카운터로 받고 5개 이상이면 버려진다
            Card armor = new Card(CardDatabase.Get("60117"));
            armor.Zone = Zone.Play;
            armor.Host = g.Villain;
            g.Villain.Attachments.Add(armor);
            armor.Counters = 3;
            adjusted = g.W112AdjustVillainDamage(g.Villain, 2);
            Check(adjusted == 0 && !g.Villain.Attachments.Contains(armor),
                "조립 갑옷이 피해 2 흡수(누적 5, 버림)");

            // 퍼플맨 단계별 키워드 부여: (I) 경호만, (II) +악당, (III) +순찰
            Card villainSave = g.Villain;
            Card firefighter = new Card(CardDatabase.Get("60101"));
            firefighter.Zone = Zone.Play;
            g.Minions.Add(firefighter);
            g.Villain = new Card(CardDatabase.Get("60097"));
            Check(g.W112HasGuard(firefighter) && !g.W112GrantVillainous(firefighter) &&
                  !g.W112HasPatrol(firefighter), "퍼플맨 (I): 조종 하수인 경호만");
            g.Villain = new Card(CardDatabase.Get("60098"));
            Check(g.W112HasGuard(firefighter) && g.W112GrantVillainous(firefighter) &&
                  !g.W112HasPatrol(firefighter), "퍼플맨 (II): 경호+악당");
            g.Villain = new Card(CardDatabase.Get("60099"));
            Check(g.W112HasGuard(firefighter) && g.W112GrantVillainous(firefighter) &&
                  g.W112HasPatrol(firefighter), "퍼플맨 (III): 경호+악당+순찰");
            g.Minions.Remove(firefighter);
            g.Villain = villainSave;

            // 취약: 소방관에 기절 토큰이 놓이면 격파된다
            Card ff2 = new Card(CardDatabase.Get("60101"));
            ff2.Zone = Zone.Play;
            g.Minions.Add(ff2);
            g.AddStatus(ff2, Status.Stunned, "테스트");
            Check(!g.Minions.Contains(ff2), "취약 하수인은 상태 토큰이 놓이면 격파");

            // 조종: 가장 비싼 동료가 조종 하수인이 된다(동료 없으면 쇄도)
            Card ally = new Card(CardDatabase.Get("01002")); // 블랙 캣 비용2
            ally.Zone = Zone.Play;
            ally.Owner = g.Active;
            g.Active.Play.Add(ally);
            Card converted = new Card(CardDatabase.Get("60100"));
            bool attached = g.W112Attach(converted);
            Check(attached && ally.AsMinion && g.Minions.Contains(ally),
                "조종이 동료를 조종 하수인으로 만든다");
            g.Minions.Remove(ally);
            ally.AsMinion = false;

            // 명령 의무: 카운터 3으로 플레이 영역에 남고, 행동으로 카운터가 준다
            Card order = new Card(CardDatabase.Get("60106"));
            g.W112ResolveObligation(order);
            Check(g.Active.Play.Contains(order) && order.Counters == 3, "“보호하라.” 카운터 3으로 남는다");
            g.W112CardAction(order);
            Check(order.Counters == 2 && order.Exhausted && g.Villain.Tough,
                "“보호하라.” 행동: 빌런 강인함, 카운터 2");

            // 타이포이드 메리: 격파 대신 토큰이 쌓이고 HP가 되돌아온다
            Game g2 = NewGame(ui);
            ui.Chooser = p => 0;
            Card psyche = new Card(CardDatabase.Get("60112"));
            psyche.Zone = Zone.Play;
            psyche.Owner = g2.Active;
            g2.Active.Play.Add(psyche);
            g2.Villain = new Card(CardDatabase.Get("60110a"));
            g2.Villain.MaxHp = g2.Villain.Def.Hp * g2.PlayerCount;
            g2.Villain.Damage = g2.Villain.MaxHp;
            bool intercepted = g2.W112VillainDefeatIntercept();
            Check(intercepted && g2.W112PsycheDamageTokens == 1 && psyche.Counters == 1 &&
                  g2.Villain.Damage == 0 && !g2.GameEnded,
                "타이포이드 메리 격파 대신 피해 토큰 1, HP 회복");
            g2.W112AddPsycheToken(false, "테스트");
            g2.W112AddPsycheToken(true, "테스트");
            Check(g2.GameEnded && g2.PlayerWon, "불안정한 정신 토큰 3개면 플레이어 승리");

            // 신뢰 구축 격파: 메리 워커로 뒤집혀 빌런에 장착되고 위협 토큰이 쌓인다
            Game g3 = NewGame(ui);
            ui.Chooser = p => 0;
            Card psyche3 = new Card(CardDatabase.Get("60112"));
            psyche3.Zone = Zone.Play;
            psyche3.Owner = g3.Active;
            g3.Active.Play.Add(psyche3);
            g3.Villain = new Card(CardDatabase.Get("60110a"));
            g3.Villain.MaxHp = g3.Villain.Def.Hp * g3.PlayerCount;
            Card trust = new Card(CardDatabase.Get("60113a"));
            trust.Zone = Zone.Play;
            g3.SideSchemes.Add(trust);
            g3.W112SideSchemeDefeated(trust);
            Check(trust.Def.Code == "60113b" && g3.Villain.Attachments.Contains(trust) &&
                  g3.W112PsycheThreatTokens == 1 && g3.W112VillainCannotActivate(),
                "신뢰 구축 격파 → 메리 워커 장착, 빌런 활성화 불가, 위협 토큰 1");

            // 메리 워커 강제 반응: 빌런이 피해를 받으면 뒤집혀 신뢰 구축이 다시 공개된다
            g3.W112AfterDamageDealt(g3.Villain, 1);
            Check(trust.Def.Code == "60113a" && g3.SideSchemes.Contains(trust) &&
                  !g3.W112VillainCannotActivate(),
                "빌런 피해 뒤 메리 워커가 신뢰 구축으로 뒤집힌다");

            // 전기 충전 셋업 카운터: 일렉트로 (I) 공개 시 인당 2개
            Game g4 = NewGame(ui);
            ui.Chooser = p => 0;
            g4.Villain = new Card(CardDatabase.Get("60076"));
            g4.EncounterDeck.Add(new Card(CardDatabase.Get("60079")));   // 일렉트로 세트 조우 카드
            g4.W112VillainRevealed(g4.Villain);
            Card charge = g4.Villain.Attachments.FirstOrDefault(a => a.Def.Code == "60079");
            Check(charge != null && charge.Counters == 2 * g4.PlayerCount,
                "일렉트로 (I) 공개: 전기 충전 + 충전 카운터 인당 2");
            g4.W112AfterVillainSchemes();
            Check(charge.Counters == 2 * g4.PlayerCount + 1, "일렉트로 암약 뒤 충전 카운터 +1");
        }
    }
}
