using System;
using System.Collections.Generic;
using System.Linq;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>
    /// v1.9.14 — 1인용 회귀 기준선 패치. DUO_SPEC 4.5절의 기존 결함 후보 B1~B4 를
    /// 원작 인쇄 텍스트(`cards.json`)와 대조해 고친 부분만 단위 테스트로 고정한다.
    ///   · B1 01128 악의 지배자들 · 01151 습격 — [per_hero] 가 없는데 위협 +1 이 붙던 목록에서 제외
    ///   · B2 04071 몰린 직원들 — [per_hero] 1장 버리기 · 위협은 이 카드 자신에게, 그리고 실제로 실행되게
    ///   · B3 08027 고용된 살인자 — 누락된 '공개될 때 위협 +1[per_hero]' 구현
    ///   · B4 02004 적대적 인수 1B · 02006a 범죄 조직 — [per_hero] 값을 PlayerCount 로 명시(1인 = 인쇄값 그대로)
    /// </summary>
    public static partial class Program
    {
        private static void V1914(StubUi ui)
        {
            // ══════════════════════════════════════════ 원작 텍스트 대조 (cards.json)
            Section("v1.9.14 — B1~B4 원작 인쇄 텍스트 확인");
            {
                CardDef moe = CardDatabase.Get("01128");
                CardDef raid = CardDatabase.Get("01151");
                CardDef killer = CardDatabase.Get("08027");
                CardDef staff = CardDatabase.Get("04071");
                CardDef takeover = CardDatabase.Get("02004b");
                CardDef enterprise = CardDatabase.Get("02006a");

                Check(!moe.TextEn.Contains("[per_hero]"),
                    "01128 악의 지배자들 — 인쇄 텍스트에 [per_hero] 없음", moe.TextEn);
                Check(!raid.TextEn.Contains("[per_hero]"),
                    "01151 습격 — 인쇄 텍스트에 [per_hero] 없음", raid.TextEn);
                Check(killer.TextEn.Contains("[per_hero]") && killer.TextEn.Contains("threat here"),
                    "08027 고용된 살인자 — 'additional 1[per_hero] threat here'", killer.TextEn);
                Check(staff.TextEn.Contains("1[per_hero] cards") && staff.TextEn.Contains("threat here"),
                    "04071 몰린 직원들 — '1[per_hero] cards … threat here'", staff.TextEn);
                Check(takeover.TextEn.Contains("infamy counters") &&
                      (takeover.TextEn.Contains("[per_hero]") || takeover.TextEn.Contains("icon-per_hero")),
                    "02004 적대적 인수 (1B) — '1[per_hero] infamy counters'", takeover.TextEn);
                Check(enterprise.TextEn.Contains("2[per_hero] infamy"),
                    "02006a 범죄 조직 — '2[per_hero] infamy counters'", enterprise.TextEn);
            }

            // ══════════════════════════════════════════ B1
            Section("v1.9.14 — B1 [per_hero] 위협 목록 정리 (01128 · 01151 제외)");
            {
                var u = new StubUi();
                Game g = NewSetup(u, "klaw", Difficulty.Normal, "masters_of_evil", "captain-marvel");
                u.Chooser = p => 0;

                Card moe = g.NewCard("01128");
                g.PutSideScheme(moe, "테스트");
                Check(moe.Threat == 3, "01128 악의 지배자들 위협 3 (인쇄값 그대로 — +1 없음)", moe.Threat.ToString());

                Card raid = g.NewCard("01151");
                g.PutSideScheme(raid, "테스트");
                Check(raid.Threat == 5, "01151 습격 위협 5 (3 + 선택한 위협 2)", raid.Threat.ToString());

                // [per_hero] 가 실제로 있는 카드는 그대로 +1 이어야 한다(회귀).
                Card breakin = g.NewCard("01107");
                g.PutSideScheme(breakin, "테스트");
                Check(breakin.Threat == 3, "01107 부수고 털고 위협 3 (2 + [per_hero] 1)", breakin.Threat.ToString());

                Card network = g.NewCard("01125");
                g.PutSideScheme(network, "테스트");
                Check(network.Threat == 3, "01125 방어 네트워크 위협 3 (2 + [per_hero] 1)", network.Threat.ToString());

                Card viper = g.NewCard("04055");
                g.PutSideScheme(viper, "테스트");
                Check(viper.Threat == CardDatabase.Get("04055").BaseThreat + 1,
                    "04055 바이퍼의 야망 — [per_hero] 1 그대로",
                    viper.Threat + " / 인쇄 " + CardDatabase.Get("04055").BaseThreat);

                // [per_hero] 목록에 없던 같은 종류 누락 (v1.9.14 전수 점검)
                var u10 = new StubUi();
                Game g10 = NewSetup(u10, "risky_business", Difficulty.Normal, "goblin_gimmicks", "spider-man");
                Check(g10.IsNormanSide, "02010 검사 — 노먼 오스본 면");
                Card oscorp = g10.NewCard("02010");
                g10.PutSideScheme(oscorp, "테스트");
                Check(oscorp.Threat == 3, "02010 오스코프 제조 공장 — 2 + [per_hero] 1 = 3", oscorp.Threat.ToString());
            }

            // ══════════════════════════════════════════ B2
            Section("v1.9.14 — B2 04071 몰린 직원들 (1장 버리기 · 이 카드에 위협)");
            {
                var u = new StubUi();
                Game g = NewSetup(u, "crossbones", Difficulty.Normal, "hydra_assault", "hawkeye");
                u.Chooser = p => 0;

                // 조우 덱 맨 위를 통제한다 — 첫 장 부스트 3, 둘째 장 부스트 2.
                Card first = g.NewCard("01151");    // 부스트 3
                Card second = g.NewCard("01128");   // 부스트 2
                Check(first.Def.Boost == 3 && second.Def.Boost == 2, "테스트 준비 — 부스트 3 / 2 카드",
                    first.Def.Boost + " / " + second.Def.Boost);
                g.EncounterDeck.Clear();
                g.EncounterDiscard.Clear();
                first.Zone = Zone.EncounterDeck;
                second.Zone = Zone.EncounterDeck;
                g.EncounterDeck.Add(first);
                g.EncounterDeck.Add(second);

                int mainBefore = g.MainScheme != null ? g.MainScheme.Threat : 0;
                Card staff = g.NewCard("04071");
                g.PutSideScheme(staff, "테스트");

                Check(staff.Threat == 6, "04071 위협 3 + 부스트 아이콘 3 = 6", staff.Threat.ToString());
                Check(g.Log.Any(l => l.Contains("몰린 직원들")),
                    "04071 '공개될 때'가 실제로 실행된다", string.Join(" / ", g.Log.Where(l => l.Contains("몰린")).Take(2)));
                Check(g.EncounterDiscard.Count(c => c == first) == 1, "조우 덱 맨 위 1장만 버린다 ([per_hero] 1)");
                Check(g.EncounterDeck.Contains(second), "두 번째 카드는 조우 덱에 그대로 남는다");
                Check((g.MainScheme != null ? g.MainScheme.Threat : 0) == mainBefore,
                    "위협은 메인 음모가 아니라 04071 자신에게 놓인다", mainBefore + " → " + (g.MainScheme != null ? g.MainScheme.Threat : 0));

                // 부스트 0 카드만 있으면 위협은 늘지 않는다.
                var u2 = new StubUi();
                Game g2 = NewSetup(u2, "crossbones", Difficulty.Normal, "hydra_assault", "hawkeye");
                Card zero = g2.NewCard("01104");   // 부스트 0 배반 카드(버리기만 한다)
                int zeroBoost = zero.Def.Boost;
                g2.EncounterDeck.Clear();
                g2.EncounterDiscard.Clear();
                zero.Zone = Zone.EncounterDeck;
                g2.EncounterDeck.Add(zero);
                Card staff2 = g2.NewCard("04071");
                g2.PutSideScheme(staff2, "테스트");
                Check(staff2.Threat == 3 + zeroBoost,
                    "04071 — 버린 카드 부스트 " + zeroBoost + " 만큼만 위협", staff2.Threat.ToString());
            }

            // ══════════════════════════════════════════ B3
            Section("v1.9.14 — B3 08027 고용된 살인자 ('공개될 때' 위협 +1[per_hero])");
            {
                var u = new StubUi();
                Game g = NewSetup(u, "rhino", Difficulty.Normal, "bomb_scare", "bwid");
                Card killer = g.NewCard("08027");
                g.PutSideScheme(killer, "테스트");
                Check(killer.Threat == 4, "08027 위협 4 (3 + [per_hero] 1)", killer.Threat.ToString());
            }

            // ══════════════════════════════════════════ B4
            Section("v1.9.14 — B4 02004 적대적 인수 1B · 02006a 범죄 조직 ([per_hero] 확인)");
            {
                var u = new StubUi();
                Game g = NewSetup(u, "risky_business", Difficulty.Normal, "goblin_gimmicks", "spider-man");

                Check(g.GoblinEnv != null && g.GoblinEnv.Def.Code == "02006a",
                    "위험한 사업 셋업 — 범죄 조직이 플레이 영역에 있다");
                Check(g.Infamy == 2, "셋업 악명 2개 (2[per_hero] × 1인)", g.Infamy.ToString());

                Check(g.MainScheme != null && g.MainScheme.Def.Code == "02004b", "1B 적대적 인수로 시작",
                    g.MainScheme == null ? "-" : g.MainScheme.Def.Code);
                g.AdvanceMainScheme();
                Check(g.Log.Any(l => l.Contains("적대적 인수 (1B) 완료: 악명 3개")),
                    "적대적 인수 1B 완료가 실행된다 — 악명 3개(2+1) 기준으로 덱을 버림",
                    string.Join(" / ", g.Log.Where(l => l.Contains("적대적 인수")).Take(2)));
                Check(!g.GameEnded && g.MainScheme != null && g.MainScheme.Def.Code == "02005b",
                    "2단계 메인 음모로 진행", g.MainScheme == null ? "-" : g.MainScheme.Def.Code);

                // 효과 자체 — 1B 완료 시 악명 +1[per_hero] (1인 = 1개)
                var u3 = new StubUi();
                Game g3 = NewSetup(u3, "risky_business", Difficulty.Normal, "goblin_gimmicks", "spider-man");
                Check(g3.Infamy == 2, "새 판 — 악명 2개에서 시작", g3.Infamy.ToString());
                g3.OnRiskyBusinessStageCompleted();
                Check(g3.Infamy == 3, "1B 완료 효과 — 악명 +1 (1[per_hero] × 1인)", g3.Infamy.ToString());

                // 뒤집기 — 범죄 조직/광기의 상태 모두 2[per_hero] = 2개로 다시 시작한다.
                g.FlipGoblinForm(true);
                Check(g.Madness == 2, "광기의 상태 — 광기 2개 (2[per_hero])", g.Madness.ToString());
                g.FlipGoblinForm(false);
                Check(g.Infamy == 2, "범죄 조직으로 되돌면 악명 2개로 다시 시작", g.Infamy.ToString());
            }
        }
    }
}
