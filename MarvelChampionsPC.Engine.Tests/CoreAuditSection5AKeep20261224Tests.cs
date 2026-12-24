using System;
using System.Linq;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>
    /// 전수조사 구간 5 묶음 A 킵 수정(2026-12-24) 회귀 테스트.
    /// 1) 태클(05015)·충격타(05031) 단계 전환 시 상태 승계(영웅적 일격 03004는 기존 테스트).
    /// 2) 어벤져스 타워(03024) 할인은 누가 다음 [[어벤져]] 동료를 내든 적용.
    /// 3) 팔콘(03011)·스쿼럴 걸(03013) 등장 선택 반응 사전 질문 + 수락 후 취소 시 플레이 유지.
    /// 5) 선두 지휘 재판(04018) 동료 보정은 조종 플레이어 기준.
    /// 6) 명예 어벤져(03025)·스카이 사이클(04015) 타 플레이어 캐릭터 장착 즉시 적용.
    /// 7) 자원/정적 카드 클릭 안내 문구 없음.
    /// 15) 폭발 화살(04006) 플레이어 선택 취소 시 중단(활 미소진·플레이 롤백).
    /// 16) 번역·데이터 5건.
    /// </summary>
    public static partial class Program
    {
        private static void CoreAuditSection5AKeep20261224(StubUi ui)
        {
            Section("구간5A — 태클/충격타 단계 전환 시 상태 승계");
            foreach (var (code, stunned) in new[] { ("05015", true), ("05031", false) })
            {
                ui.Chooser = p => 0;
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, null, "captain-america", 45015);
                g.Form = Form.Hero;
                g.Villain.Status = Status.None;
                g.Villain.Damage = g.Villain.MaxHp - 2;   // 피해 3으로 단계 전환
                foreach (Card c in g.Hand.ToList()) g.DiscardFromHand(c);
                Card ev = g.NewCard(code);
                ev.Zone = Zone.Hand;
                g.Hand.Add(ev);
                for (int i = 0; i < 3; i++)
                {
                    Card res = g.NewCard("01090");   // 힘 — [physical][physical]
                    res.Zone = Zone.Hand;
                    g.Hand.Add(res);
                }
                g.PlayCard(ev);
                Check(g.VillainStage == 1, code + ": 피해로 빌런 단계 전환",
                    "stage " + g.VillainStage);
                Check(stunned ? g.Villain.Stunned : g.Villain.Confused,
                    code + ": " + (stunned ? "기절" : "혼란") + "이 새 단계 빌런에게 승계된다",
                    g.Villain.Name + " status " + g.Villain.Status);
            }

            Section("구간5A — 어벤져스 타워 할인 전 플레이어 적용");
            {
                Game g = NewDuo(ui);
                BothHeroes(g);
                Card tower = PutPlayFor(g, g.Players[0], "03024");
                ui.Chooser = p => 0;
                using (g.As(g.Players[0])) g.ActivateCard(tower);
                Check(g.AvengerAllyDiscount == 1, "03024: 할인 1 누적");
                int costP2;
                using (g.As(g.Players[1])) costP2 = g.ComputeCost(CardDatabase.Get("04014"));
                Check(costP2 == 2, "03024: 다른 플레이어가 내는 [[어벤져]] 동료도 -1",
                    "cost=" + costP2);
                Card ally = HandCardFor(g, g.Players[1], "04014");   // U.S. 에이전트 비용 3
                ui.Pays.Clear();
                using (g.As(g.Players[1])) g.PlayCard(ally);
                PaymentRequest pay = ui.Pays.FirstOrDefault(r => r.Title != null && r.Title.Contains("플레이"));
                Check(pay != null && pay.Cost == 2, "03024: 다른 플레이어 동료 결제 비용 2",
                    pay == null ? "결제 창 없음" : "Cost=" + pay.Cost);
                Check(g.AvengerAllyDiscount == 0, "03024: 동료를 낸 뒤 할인 소모");
            }

            Section("구간5A — 팔콘/스쿼럴 걸 등장 선택 반응");
            {
                // 팔콘 거절 — 위협 제거 없음, 동료는 플레이 영역에 남는다.
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, null, "captain-america", 43011);
                g.Form = Form.Hero;
                g.Threat = 5;
                ui.Chooser = p =>
                {
                    for (int i = 0; i < p.Options.Count; i++)
                        if (p.Options[i].Label == "넘어간다") return i;
                    return 0;
                };
                Card falcon = GiveCard(g, "03011");
                g.PlayCard(falcon);
                Check(g.Play.Contains(falcon), "03011: 반응 거절해도 동료는 플레이 영역에 있다");
                Check(g.Threat == 5, "03011: 반응 거절 시 위협 제거 없음", "threat=" + g.Threat);
            }
            {
                // 팔콘 수락 후 음모 선택 취소 — 동료 플레이 롤백 없음.
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, null, "captain-america", 43012);
                g.Form = Form.Hero;
                g.Threat = 5;
                Card treach = g.NewCard("01106");   // 짓밟기(배반)를 조우 덱 맨 위에
                g.EncounterDeck.Insert(0, treach);
                ui.Chooser = p => p.Title == "음모 선택" ? -1 : 0;
                Card falcon = GiveCard(g, "03011");
                g.PlayCard(falcon);
                Check(g.Play.Contains(falcon) && !g.Hand.Contains(falcon),
                    "03011: 수락 후 대상 취소해도 동료 플레이가 롤백되지 않는다");
                Check(g.Threat == 5, "03011: 대상 취소 시 위협 제거 없음", "threat=" + g.Threat);
            }
            {
                // 스쿼럴 걸 거절/수락.
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, null, "captain-america", 43013);
                g.Form = Form.Hero;
                int villainHp = g.Villain.Damage;
                ui.Chooser = p =>
                {
                    for (int i = 0; i < p.Options.Count; i++)
                        if (p.Options[i].Label == "넘어간다") return i;
                    return 0;
                };
                Card squirrel = GiveCard(g, "03013");
                g.PlayCard(squirrel);
                Check(g.Play.Contains(squirrel) && g.Villain.Damage == villainHp,
                    "03013: 반응 거절 시 피해 없음");

                g = NewSetup(ui, "rhino", Difficulty.Normal, null, "captain-america", 43014);
                g.Form = Form.Hero;
                villainHp = g.Villain.Damage;
                ui.Chooser = p => 0;
                squirrel = GiveCard(g, "03013");
                g.PlayCard(squirrel);
                Check(g.Villain.Damage == villainHp + 1, "03013: 반응 수락 시 각 적 피해 1");
            }

            Section("구간5A — 선두 지휘 재판 동료 보정(조종 플레이어 기준)");
            {
                Game g = NewDuo(ui);
                BothHeroes(g);
                Card ally = PutPlayFor(g, g.Players[0], "04014");
                ally.MaxHp = ally.Def.Hp;
                int atk0 = g.AllyAtkBonus(ally);
                int thw0 = g.AllyThwBonus(ally);
                Card ev = HandCardFor(g, g.Players[1], "04018");
                ui.Chooser = PickPlayerIndex(0);
                using (g.As(g.Players[1])) g.PlayCard(ev);
                // 활성 플레이어가 P2인 상태에서도 P1 동료 보정이 붙어야 한다.
                using (g.As(g.Players[1]))
                {
                    Check(g.AllyAtkBonus(ally) == atk0 + 1 && g.AllyThwBonus(ally) == thw0 + 1,
                        "04018: 다른 플레이어 동료도 공격/저지 +1",
                        "atk " + atk0 + "→" + g.AllyAtkBonus(ally) + ", thw " + thw0 + "→" + g.AllyThwBonus(ally));
                }
            }

            Section("구간5A — 타 플레이어 캐릭터 장착 즉시 적용");
            {
                // 명예 어벤져 → P2 동료(블랙 캣): [[어벤져]] + 체력 +1 즉시.
                Game g = NewDuo(ui, "rhino", Difficulty.Normal, "bomb_scare", "captain-america", "spider-man");
                BothHeroes(g);
                Card ally = PutPlayFor(g, g.Players[1], "01002");   // 블랙 캣(비어벤져)
                ally.MaxHp = ally.Def.Hp;
                g.RefreshGrantedTraits();
                int hp0 = ally.MaxHp;
                Check(!g.HasTrait(ally, "Avenger"), "03025: 장착 전 블랙 캣은 [[어벤져]] 아님");
                Card honorary = HandCardFor(g, g.Players[0], "03025");
                ui.Chooser = p =>
                {
                    for (int i = 0; i < p.Options.Count; i++)
                        if (p.Options[i].Label != null && p.Options[i].Label.Contains(ally.Name)) return i;
                    return 0;
                };
                using (g.As(g.Players[0])) g.PlayCard(honorary);
                Check(ally.Attachments.Contains(honorary), "03025: 다른 플레이어 동료에게 장착됨");
                Check(g.HasTrait(ally, "Avenger"), "03025: 타 플레이어 동료 [[어벤져]] 즉시 적용");
                Check(ally.MaxHp == hp0 + 1, "03025: 타 플레이어 동료 체력 +1 즉시 적용",
                    "hp " + hp0 + "→" + ally.MaxHp);
            }
            {
                // 명예 어벤져 → P2 아이덴티티: 체력 +1 즉시.
                Game g = NewDuo(ui, "rhino", Difficulty.Normal, "bomb_scare", "captain-america", "spider-man");
                BothHeroes(g);
                Card identity2 = g.Players[1].Identity;
                using (g.As(g.Players[1])) g.RecalcIdentity();
                int hp0 = identity2.MaxHp;
                Card honorary = HandCardFor(g, g.Players[0], "03025");
                ui.Chooser = p =>
                {
                    for (int i = 0; i < p.Options.Count; i++)
                        if (p.Options[i].Tag as Card == identity2) return i;
                    for (int i = 0; i < p.Options.Count; i++)
                        if (p.Options[i].Label != null && p.Options[i].Label.Contains(identity2.Name)) return i;
                    return 0;
                };
                using (g.As(g.Players[0])) g.PlayCard(honorary);
                Check(identity2.Attachments.Contains(honorary), "03025: 다른 플레이어 아이덴티티에게 장착됨");
                Check(identity2.MaxHp == hp0 + 1, "03025: 타 플레이어 아이덴티티 체력 +1 즉시 적용",
                    "hp " + hp0 + "→" + identity2.MaxHp);
                Check(g.HasTrait(identity2, "Avenger"), "03025: 타 플레이어 아이덴티티 [[어벤져]] 즉시 적용");
            }
            {
                // 스카이 사이클 → P2 [[어벤져]] 동료: [[비행]] 즉시.
                Game g = NewDuo(ui);
                BothHeroes(g);
                Card ally = PutPlayFor(g, g.Players[1], "04014");   // U.S. 에이전트
                ally.MaxHp = ally.Def.Hp;
                g.RefreshGrantedTraits();
                Check(!g.HasTrait(ally, "Aerial"), "04015: 장착 전 [[비행]] 없음");
                Card cycle = HandCardFor(g, g.Players[0], "04015");
                ui.Chooser = p =>
                {
                    for (int i = 0; i < p.Options.Count; i++)
                        if (p.Options[i].Label != null && p.Options[i].Label.Contains(ally.Name)) return i;
                    return 0;
                };
                using (g.As(g.Players[0])) g.PlayCard(cycle);
                Check(ally.Attachments.Contains(cycle), "04015: 다른 플레이어 동료에게 장착됨");
                Check(g.HasTrait(ally, "Aerial"), "04015: 타 플레이어 동료 [[비행]] 즉시 적용");
            }

            Section("구간5A — 자원/정적 카드 클릭 안내 문구 없음");
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, null, "captain-america", 43010);
                g.Form = Form.Hero;
                ui.Chooser = p => 0;
                foreach (string code in new[] { "03010", "03034", "04010", "04002", "04016", "01033" })
                {
                    Card c = PutPlayFor(g, g.Players[0], code);
                    int log0 = g.Log.Count;
                    g.ActivateCard(c);
                    var newLog = g.Log.Skip(log0).ToList();
                    Check(!newLog.Any(l => l.Contains("자원으로 씁니다") || l.Contains("지속 능력입니다")),
                        code + ": 클릭 안내 문구 없음",
                        string.Join(" | ", newLog));
                }
            }

            Section("구간5A — 폭발 화살 플레이어 선택 취소 시 중단");
            {
                Game g = NewDuo(ui);
                BothHeroes(g);
                Card bow = PutPlayFor(g, g.Players[0], "04002");
                Card m1 = g.NewCard("01101"); m1.Zone = Zone.Play;
                using (g.As(g.Players[0])) g.PutMinion(m1); m1.MaxHp = 9;
                int villainDamage = g.Villain.Damage;
                Card ev = HandCardFor(g, g.Players[0], "04006");
                int hand0 = g.Players[0].Hand.Count;
                ui.Chooser = p => p.Title != null && p.Title.Contains("폭발 화살") ? -1 : 0;
                using (g.As(g.Players[0])) g.PlayCard(ev);
                Check(!bow.Exhausted, "04006: 선택 취소 시 활이 소진되지 않는다");
                Check(g.Players[0].Hand.Contains(ev) && g.Players[0].Hand.Count == hand0,
                    "04006: 선택 취소 시 카드·비용이 되돌아간다",
                    "hand " + hand0 + "→" + g.Players[0].Hand.Count);
                Check(g.Villain.Damage == villainDamage && m1.Damage == 0,
                    "04006: 선택 취소 시 피해 없음");
            }

            Section("구간5A — 번역·데이터");
            {
                Check(!(CardDatabase.Get("03015").TextEn ?? "").Contains("</i>:"),
                    "03015: textEn 태그 오탈자 제거");
                Check((CardDatabase.Get("03009").Text ?? "").Contains("플레이어당 제한 카드는 최대 2장"),
                    "03009: 한글 제한 리마인더 추가");
                Check((CardDatabase.Get("03030").Text ?? "").Contains("그 플레이어와 교전하도록"),
                    "03030: 한글 인칭 수정");
                Check(CardDatabase.Get("03019").CounterName == "시간",
                    "03019: counterName 시간");
                Check(CardDatabase.Get("03028").Quickstrike,
                    "03028: quickstrike 필드");
            }
        }
    }
}
