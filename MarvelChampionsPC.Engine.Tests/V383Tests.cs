using System;
using System.Collections.Generic;
using System.Linq;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>
    /// v3.8.3 — 수렁(Hazard) · 위기(Crisis) · 가속(Accel)을 부가 음모뿐 아니라
    /// **플레이 영역 전체의 앞면 카드**(장착 · 환경 · 의무 · 하수인 · 동료 · 업그레이드 · 서포트 ·
    /// 빌런 · 메인 음모)에서 세도록 엔진을 확장한 것을 검증한다.
    /// </summary>
    public static partial class Program
    {
        private static void V383Patch(StubUi ui)
        {
            ui.Chooser = p => { for (int i = 0; i < p.Options.Count; i++) if (p.Options[i].Enabled) return i; return 0; };

            // ══════════════════════════════════════════ 1. 데이터(인쇄 아이콘)
            Section("v3.8.3 — 비음모 카드의 인쇄 아이콘 (10)");
            Check(CardDatabase.Get("27174a").Accel == 1, "27174a 공개적 분노 (표준) — 환경 가속");
            Check(CardDatabase.Get("27174b").Hazard == 1, "27174b 공개적 분노 (전문가) — 환경 수렁");
            Check(CardDatabase.Get("24049b").Accel == 1, "24049b 강적 (익스퍼트) — 환경 가속");
            Check(CardDatabase.Get("16108").Hazard == 1, "16108 크리 지휘함 — 환경 수렁");
            Check(CardDatabase.Get("27105").Crisis, "27105 팀 리더 — 장착 위기");
            Check(CardDatabase.Get("16126").Hazard == 1, "16126 반다르의 힘 지팡이 — 장착 수렁");
            Check(CardDatabase.Get("04163").Accel == 1, "04163 졸라의 알고리즘 — 의무 가속");
            Check(CardDatabase.Get("27190").Hazard == 1, "27190 베놈 — 동료 수렁");
            Check(CardDatabase.Get("27191").Hazard == 1, "27191 심비오트 슈트 — 업그레이드 수렁");
            Check(CardDatabase.Get("01136").Hazard == 0 && CardDatabase.Get("02005b").Hazard == 1,
                "01136 울트론 (III) 은 인쇄에 수렁이 없다(v3.15.5, 2026-12-17 실물·에라타 재확인) · 02005b 기업 인수 (2B) — 메인 음모의 수렁");
            // MarvelCDB scheme_hazard 1·base_threat 3 은 둘 다 실물에 없는 데이터 오류다.
            Check(CardDatabase.Get("01136").BaseThreat == 0,
                "01136 울트론 (III) 시작 위협 없음 — MarvelCDB base_threat 3 은 오류(2026-12-17)");

            // ══════════════════════════════════════════ 2. 플레이 영역 목록
            Section("v3.8.3 — CardsInPlay(): 플레이 영역의 앞면 카드 (6)");
            Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
            g.TestFreePlay = true;
            var inPlay = g.CardsInPlay();
            Check(inPlay.Any(c => ReferenceEquals(c, g.Identity)), "아이덴티티가 들어 있다");
            Check(inPlay.Any(c => ReferenceEquals(c, g.MainScheme)), "메인 음모가 들어 있다");
            Check(inPlay.Any(c => ReferenceEquals(c, g.Villain)), "빌런이 들어 있다");
            Check(inPlay.Select(c => c.Uid).Distinct().Count() == inPlay.Count, "같은 카드는 한 번만 들어간다");

            // 같은 카드를 두 목록에 넣어도 한 번만.
            Card dup = g.NewCard("01107");   // 부수고 털고 — 부가 음모·수렁 1
            dup.Zone = Zone.Play;
            g.SideSchemes.Add(dup);
            g.SideSchemes.Add(dup);
            Check(g.CardsInPlay().Count(c => ReferenceEquals(c, dup)) == 1, "두 목록에 든 카드도 한 번만 센다");

            // 뒷면 조우 카드는 플레이 영역의 앞면 카드가 아니다.
            Card hidden = g.NewCard("16126");
            hidden.Zone = Zone.Play;
            hidden.FaceDown = true;
            g.Play.Add(hidden);
            Check(!g.CardsInPlay().Any(c => ReferenceEquals(c, hidden)), "뒷면 조우 카드는 제외");

            // ══════════════════════════════════════════ 3. 수렁(Hazard)
            Section("v3.8.3 — 수렁: 플레이 영역 전체 합산 (8)");
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
            g.TestFreePlay = true;
            Check(g.HazardIconsInPlay() == 0, "아이콘이 있는 카드가 없으면 0", g.HazardIconsInPlay().ToString());

            Card side = g.NewCard("01107");   // 부가 음모 · 수렁 1
            side.Zone = Zone.Play;
            g.SideSchemes.Add(side);
            Check(g.HazardIconsInPlay() == 1, "부가 음모 수렁 1");

            PutPlay(g, "27190");              // 동료 · 수렁 1
            Check(g.HazardIconsInPlay() == 2, "동료(27190 베놈)의 수렁도 센다");

            PutPlay(g, "27191");              // 업그레이드 · 수렁 1
            Check(g.HazardIconsInPlay() == 3, "업그레이드(27191 심비오트 슈트)의 수렁도 센다");

            Card staff = g.NewCard("16126");  // 장착 · 수렁 1
            staff.Zone = Zone.Play;
            staff.Host = g.Villain;
            g.Villain.Attachments.Add(staff);

            g.Villain = g.NewCard("01136");       // 빌런 · 수렁 없음(v3.15.5 — 인쇄에 수렁 아이콘이 없다)
            g.Villain.Zone = Zone.Play;
            Check(g.HazardIconsInPlay() == 3, "01136 울트론 III 는 수렁이 없어 세지 않는다",
                g.HazardIconsInPlay() + " / " + string.Join(",", g.CardsInPlay().Where(c => c.Def.Hazard > 0).Select(c => c.Def.Code)));

            // 빌런을 바꾸면 예전 빌런에 붙어 있던 장착은 함께 빠진다 — 새 빌런에 다시 붙인다.
            staff.Host = g.Villain;
            g.Villain.Attachments.Add(staff);
            Check(g.HazardIconsInPlay() == 4, "빌런 장착(16126 반다르의 힘 지팡이)의 수렁도 센다",
                string.Join(",", g.CardsInPlay().Where(c => c.Def.Hazard > 0).Select(c => c.Def.Code)));

            g.MainScheme = g.NewCard("02005b");   // 메인 음모 · 수렁 1
            g.MainScheme.Zone = Zone.Play;
            Check(g.HazardIconsInPlay() == 5, "메인 음모 자체의 수렁(02005b 기업 인수 2B)도 센다",
                string.Join(",", g.CardsInPlay().Where(c => c.Def.Hazard > 0).Select(c => c.Def.Code)));

            PutPlay(g, "16108");             // 환경 · 수렁 1
            Check(g.HazardIconsInPlay() == 6, "환경(16108 크리 지휘함)의 수렁도 센다",
                string.Join(",", g.CardsInPlay().Where(c => c.Def.Hazard > 0).Select(c => c.Def.Code)));

            // 뒷면으로 놓인 수렁 카드는 세지 않는다.
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
            g.TestFreePlay = true;
            Card back = g.NewCard("16126");
            back.Zone = Zone.Play;
            back.FaceDown = true;
            g.Play.Add(back);
            Check(g.HazardIconsInPlay() == 0, "뒷면 카드의 수렁은 세지 않는다");

            // ══════════════════════════════════════════ 4. 가속(Accel)
            Section("v3.8.3 — 가속: 플레이 영역 전체 합산 (6)");
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
            g.TestFreePlay = true;
            g.MainAccel = 0;
            Check(g.AccelIconsInPlay() == 0 && g.AccelTotal() == 0, "가속 카드가 없으면 0");

            PutPlay(g, "27174a");            // 환경 · 가속 1
            Check(g.AccelIconsInPlay() == 1, "환경(27174a 공개적 분노)의 가속을 센다");

            PutPlay(g, "04163");             // 의무 · 가속 1
            Check(g.AccelIconsInPlay() == 2, "의무(04163 졸라의 알고리즘)의 가속을 센다");

            Card horn = g.NewCard("21189b");  // 장착 · 가속 1 (요르문간드)
            horn.Zone = Zone.Play;
            horn.Host = g.Villain;
            g.Villain.Attachments.Add(horn);
            Check(g.AccelIconsInPlay() == 3, "장착(21189b 요르문간드)의 가속도 센다");

            g.MainAccel = 3;                 // 조우 덱 재섞기로 쌓인 가속 토큰
            Check(g.AccelTotal() == 6, "가속 합계 = 아이콘 3 + 가속 토큰 3", g.AccelTotal().ToString());

            // ══════════════════════════════════════════ 5. 위기(Crisis)
            Section("v3.8.3 — 위기: 플레이 영역 전체 판정 (4)");
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
            g.TestFreePlay = true;
            g.Form = Form.Hero;
            Check(!g.CrisisInPlay, "위기 카드가 없으면 메인 음모 저지 가능");

            Card lead = g.NewCard("27105");   // 장착 · 위기
            lead.Zone = Zone.Play;
            lead.Host = g.Villain;
            g.Villain.Attachments.Add(lead);
            Check(g.CrisisInPlay && g.HasCrisisInPlay(), "빌런 장착(27105 팀 리더)의 위기로 메인 음모 저지 차단");

            g.Threat = 5;
            g.Identity.Exhausted = false;
            g.HeroThwartTarget(g.MainScheme);
            Check(g.Threat == 5, "위기가 있는 동안 메인 음모 위협이 줄지 않는다", g.Threat.ToString());

            g.Villain.Attachments.Remove(lead);
            lead.Host = null;
            g.Threat = 5;
            g.Identity.Exhausted = false;
            g.HeroThwartTarget(g.MainScheme);
            Check(g.Threat < 5, "위기를 치우면 메인 음모를 저지할 수 있다", g.Threat.ToString());

            // ══════════════════════════════════════════ 6. 빌런 페이즈 판정 연동
            Section("v3.8.3 — 빌런 페이즈 1·3단계에 실제 적용 (7)");
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
            g.TestFreePlay = true;
            g.MainAccel = 0;
            int baseAmount = g.VillainPhaseStepOneAmount();
            int esc = g.CurrentMainStage != null ? g.CurrentMainStage.Esc : 1;
            Check(baseAmount == esc, "가속이 없으면 1단계 위협 = 에스컬레이션", baseAmount + "/" + esc);

            PutPlay(g, "27174a");            // 환경 가속 1
            Check(g.VillainPhaseStepOneAmount() == baseAmount + 1,
                "환경 가속 1 → 1단계 위협 +1", g.VillainPhaseStepOneAmount().ToString());

            PutPlay(g, "04163");             // 의무 가속 1
            Check(g.VillainPhaseStepOneAmount() == baseAmount + 2,
                "의무 가속까지 더해 +2", g.VillainPhaseStepOneAmount().ToString());

            Check(g.EncounterCardsPerPlayer() == 1, "수렁이 없으면 조우 카드 1장",
                g.EncounterCardsPerPlayer().ToString());
            PutPlay(g, "27190");             // 동료 수렁 1
            PutPlay(g, "27191");             // 업그레이드 수렁 1
            Check(g.EncounterCardsPerPlayer() == 3, "수렁 2개 → 플레이어마다 조우 카드 3장",
                g.EncounterCardsPerPlayer().ToString());

            // 실제 조우 단계 — 수렁만큼 더 공개하는지 프롬프트로 확인.
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
            g.TestFreePlay = true;
            g.EncounterDeck.Clear();
            g.EncounterDiscard.Clear();
            for (int i = 0; i < 12; i++)
            {
                Card c = g.NewCard("01106");
                c.Zone = Zone.EncounterDeck;
                g.EncounterDeck.Add(c);
            }
            PutPlay(g, "27190");             // 동료 수렁 1
            ui.Prompts.Clear();
            g.DealEncounterCards();
            var reveals = ui.Prompts.Where(p => p.Mode == ChoiceMode.EncounterReveal).ToList();
            Check(reveals.Any(p => p.EncounterIndex == 1 && p.EncounterTotal == 2),
                "동료 수렁 1 → 조우 카드 2장 공개 (1/2)",
                string.Join(",", reveals.Select(p => p.EncounterIndex + "/" + p.EncounterTotal)));

            // 실제 빌런 페이즈를 돌려 1단계 로그에 가속이 반영되는지 확인.
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
            g.TestFreePlay = true;
            g.MainAccel = 0;
            PutPlay(g, "27174a");            // 환경 가속 1
            g.Log.Clear();
            g.RunVillainPhase();
            Check(g.Log.Any(l => l.Contains("1) 메인 음모에 위협") && l.Contains("가속 1")),
                "실제 빌런 페이즈 1단계 로그에 환경 가속이 반영된다",
                string.Join(" | ", g.Log.Where(l => l.Contains("1) 메인 음모에 위협")).Take(2)));

            // ══════════════════════════════════════════ 7. 증폭(기존) 회귀
            Section("v3.8.3 — 증폭 계산이 같은 헬퍼로 유지된다 (2)");
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
            g.TestFreePlay = true;
            Check(g.AmplifyIconsInPlay() == 0, "증폭 카드가 없으면 0");
            PutPlay(g, "27164");             // 장착 · 증폭 1
            Check(g.AmplifyIconsInPlay() == 1, "플레이 영역의 장착 증폭도 그대로 센다");
        }
    }
}
