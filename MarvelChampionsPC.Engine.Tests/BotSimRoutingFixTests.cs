using System;
using System.Collections.Generic;
using System.Linq;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>
    /// 봇 시뮬레이션(2026-12-15) 진짜 버그 패턴 ③④⑤+혼합+별건 회귀 테스트.
    /// ③ 단발 라우팅 누락(카드가 두 구역에 동시 존재)
    /// ④ 호스트 잃은 부착 카드 증발
    /// ⑤ 하수인 아래 숨긴 플레이어 카드를 뒷면 부스트로 전용
    /// 혼합 에코 1인 군대(60048) 플레이 취소 롤백이 끼워진 목록 미복원
    /// 별건 가장 깊은 공포(27157) 등 덱 위 직접 버리기가 거울의 미로를 우회
    /// </summary>
    public static partial class Program
    {
        private static int BsrCountEverywhere(Game g, Card c)
        {
            int n = 0;
            foreach (var list in new[] { g.Hand, g.Deck, g.Discard, g.Play, g.Minions,
                         g.SideSchemes, g.EncounterDeck, g.EncounterDiscard,
                         g.Collection, g.VictoryDisplay, g.SetAside })
                n += list.Count(x => ReferenceEquals(x, c));
            n += g.W111EchoTucked(g.Active).Count(x => ReferenceEquals(x, c));
            n += g.Active.FacedownEncounters.Count(x => ReferenceEquals(x, c));
            var hosts = new List<Card>();
            if (g.Villain != null) hosts.Add(g.Villain);
            if (g.MainScheme != null) hosts.Add(g.MainScheme);
            hosts.AddRange(g.Minions); hosts.AddRange(g.SideSchemes); hosts.AddRange(g.Play);
            foreach (Card h in hosts)
            {
                n += h.Attachments.Count(x => ReferenceEquals(x, c));
                n += h.FacedownBoosts.Count(x => ReferenceEquals(x, c));
            }
            return n;
        }

        private static Card BsrCard(Game g, string code, Zone zone, List<Card> list)
        {
            Card c = g.NewCard(code);
            c.Zone = zone;
            c.Owner = g.Active;
            if (c.Def.Kind == CardType.Ally || c.Def.Kind == CardType.Minion)
                c.MaxHp = Math.Max(1, c.Def.Hp);
            list.Add(c);
            return c;
        }

        private static void BotSimRoutingFixes(StubUi ui)
        {
            Game g;
            ui.Chooser = p => 0;

            // ── ③ 수집품 투입이 손패 카드를 빼지 않던 문제('우주를 보다')
            Section("봇 검수 ③ 수집품 투입 — 손패에서 빠진다");
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
            g.Form = Form.Hero;
            Card handCard = BsrCard(g, "01083", Zone.Hand, g.Hand);
            g.GmwPutIntoCollection(handCard);
            Check(!g.Hand.Contains(handCard) && g.Collection.Count(c => ReferenceEquals(c, handCard)) == 1,
                "③ 수집품: 손패 카드가 수집품으로만 이동");
            Check(BsrCountEverywhere(g, handCard) == 1, "③ 수집품: 카드가 정확히 한 곳에만 있음");

            // ── ③ 하수인 버리기 미제거 / 조우 버린 더미 겹침
            Section("봇 검수 ③ 하수인 버리기 — 하수인 목록·조우 버린 더미 중복 없음");
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
            g.Form = Form.Hero;
            Card minion = BsrCard(g, "01121", Zone.Play, g.Minions);
            g.DiscardFromPlay(minion);
            Check(!g.Minions.Contains(minion), "③ 하수인 버리기: 하수인 목록에서 제거됨");
            Check(g.EncounterDiscard.Count(c => ReferenceEquals(c, minion)) == 1,
                "③ 하수인 버리기: 조우 버린 더미에 1장만");
            g.ToEncounterDiscard(minion);   // 부스트 정리 등이 다시 불러도 중복 금지
            Check(g.EncounterDiscard.Count(c => ReferenceEquals(c, minion)) == 1,
                "③ 조우 버린 더미 재호출: 중복 추가 없음");

            // ── ③ 동료-as-하수인 격파 후 소유자 버린 더미에만 남는다
            Section("봇 검수 ③ 동료-as-하수인 격파 — 잔재 없음");
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
            g.Form = Form.Hero;
            Card allyMinion = BsrCard(g, "01002", Zone.Play, g.Minions);
            allyMinion.AsMinion = true;
            g.DefeatMinion(allyMinion);
            Check(!g.Minions.Contains(allyMinion) && !g.EncounterDiscard.Contains(allyMinion),
                "③ 동료-as-하수인: 하수인 목록·조우 버린 더미에 남지 않음");
            Check(g.Discard.Count(c => ReferenceEquals(c, allyMinion)) == 1,
                "③ 동료-as-하수인: 소유자 버린 더미에 1장만");

            // ── ④ 정신 지배(34009) 지배 하수인 격파 시 부착물 정리
            Section("봇 검수 ④ 정신 지배 — 부착물이 증발하지 않는다");
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
            g.Form = Form.Hero;
            Card controlled = BsrCard(g, "01121", Zone.Play, g.Play);
            Card mindControl = g.NewCard("34009");
            mindControl.Zone = Zone.Play; mindControl.Owner = g.Active; mindControl.Host = controlled;
            controlled.Attachments.Add(mindControl);
            Card gear = g.NewCard("01057");
            gear.Zone = Zone.Play; gear.Owner = g.Active; gear.Host = controlled;
            controlled.Attachments.Add(gear);
            g.W63DiscardControlledAlly(controlled);
            Check(g.EncounterDiscard.Count(c => ReferenceEquals(c, controlled)) == 1 && !g.Play.Contains(controlled),
                "④ 정신 지배: 지배 하수인은 조우 버린 더미로만");
            Check(BsrCountEverywhere(g, mindControl) == 1 && BsrCountEverywhere(g, gear) == 1,
                "④ 정신 지배: 부착물 2장이 각각 한 곳에 남아 있음(증발 없음)",
                $"mc={BsrCountEverywhere(g, mindControl)}, gear={BsrCountEverywhere(g, gear)}");

            // ── ④ 감시(40055) 메인 음모 진행 시 버려진다
            Section("봇 검수 ④ 감시 — 메인 음모 진행 시 장착물 버리기");
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
            g.Form = Form.Hero;
            Card surveillance = g.NewCard("40055");
            surveillance.Zone = Zone.Play; surveillance.Owner = g.Active; surveillance.Host = g.MainScheme;
            g.MainScheme.Attachments.Add(surveillance);
            // 라이노는 메인 음모가 1단계뿐이라 진행 대신 패배가 된다 — 다음 단계를 붙인다.
            g.MainStages.Add(new MainStageInfo { Code = g.MainScheme.Def.Code, Threat = 9, Esc = 1 });
            g.AdvanceMainScheme();
            Check(BsrCountEverywhere(g, surveillance) == 1 && g.Discard.Contains(surveillance),
                "④ 감시: 메인 음모 진행으로 소유자 버린 더미로 이동(증발 없음)");

            // ── ④ 동료 장착물 고아(닉 퓨리 시니어 라운드 종료 버리기 경로)
            Section("봇 검수 ④ 동료 버리기 — 장착물도 함께 정리");
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
            g.Form = Form.Hero;
            Card ally = BsrCard(g, "01002", Zone.Play, g.Play);
            Card training = g.NewCard("34016");
            training.Zone = Zone.Play; training.Owner = g.Active; training.Host = ally;
            ally.Attachments.Add(training);
            g.DiscardPlayerCard(ally);
            Check(BsrCountEverywhere(g, ally) == 1 && BsrCountEverywhere(g, training) == 1,
                "④ 동료 버리기: 동료·장착물 모두 한 곳에만 있음",
                $"ally={BsrCountEverywhere(g, ally)}, training={BsrCountEverywhere(g, training)}");

            // ── ④ 부가 음모 격파 시 업그레이드 장착물은 손이 아니라 버린 더미로
            Section("봇 검수 ④ 부가 음모 장착물 — 포로만 손 반환");
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
            g.Form = Form.Hero;
            Card scheme = BsrCard(g, "01125", Zone.Play, g.SideSchemes);
            scheme.Threat = 1;
            Card chance = g.NewCard("26034");   // 우연한 만남(업그레이드)
            chance.Zone = Zone.Play; chance.Owner = g.Active; chance.Host = scheme;
            scheme.Attachments.Add(chance);
            g.CompleteSideSchemePublic(scheme);
            Check(!g.Hand.Contains(chance) && BsrCountEverywhere(g, chance) == 1,
                "④ 우연한 만남: 격파 시 손으로 돌아가지 않고 한 곳에만 있음");

            // ── ⑤ 토드 2.0 아래 숨긴 플레이어 카드는 뒷면 부스트가 아니다
            Section("봇 검수 ⑤ 숨긴 카드 — 뒷면 부스트로 전용 금지");
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
            g.Form = Form.Hero;
            Card toad = BsrCard(g, "39058", Zone.Play, g.Minions);
            Card hidden = g.NewCard("01057");   // 플레이어 업그레이드
            hidden.Zone = Zone.SetAside; hidden.FaceDown = true; hidden.Owner = g.Active; hidden.Host = toad;
            toad.Attachments.Add(hidden);
            Check(!g.W5FHasFacedownBoost(toad), "⑤ 숨긴 플레이어 카드만 있으면 뒷면 부스트 없음");
            var into = new List<Card>();
            int taken = g.W5FTakeFacedownBoosts(toad, into);
            Check(taken == 0 && toad.Attachments.Contains(hidden) && hidden.FaceDown,
                "⑤ 숨긴 플레이어 카드는 부스트로 끌려 나오지 않음");
            Card boostCard = g.NewCard("01103");   // 조우 카드 뒷면 부스트
            boostCard.Zone = Zone.SetAside; boostCard.FaceDown = true; boostCard.Host = toad;
            toad.FacedownBoosts.Add(boostCard);
            Check(g.W5FHasFacedownBoost(toad), "⑤ 조우 카드 뒷면 부스트는 정상 인식");
            taken = g.W5FTakeFacedownBoosts(toad, into);
            Check(taken == 1 && into.Contains(boostCard) && toad.Attachments.Contains(hidden),
                "⑤ 조우 부스트만 소모되고 숨긴 카드는 남음");

            // ── 혼합 에코 1인 군대(60048) 플레이 취소 — 카드가 한 곳에만
            Section("봇 검수 혼합 에코 60048 — 취소 롤백 후 중복 없음");
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "echo");
            g.Form = Form.Hero;
            g.Hand.Clear();
            Card army = BsrCard(g, "60048", Zone.Hand, g.Hand);
            BsrCard(g, "01083", Zone.Hand, g.Hand);
            BsrCard(g, "01083", Zone.Hand, g.Hand);
            BsrCard(g, "01083", Zone.Hand, g.Hand);
            int prompts = 0;
            ui.Chooser = p => { prompts++; return prompts >= 2 ? -1 : 0; };
            g.PlayCard(army);
            Check(BsrCountEverywhere(g, army) == 1,
                "혼합 에코: 취소/해결 후 1인 군대가 정확히 한 곳에만 있음",
                $"count={BsrCountEverywhere(g, army)}, prompts={prompts}");
            ui.Chooser = p => 0;

            // ── 별건 가장 깊은 공포(27157) — 거울의 미로 강제 난입을 우회하지 않는다
            Section("봇 검수 별건 27157 — 거울의 미로 난입");
            g = NewSetup(ui, "mysterio", Difficulty.Normal, "goblin_gear", "spider-man");
            g.Form = Form.Hero;
            g.MainScheme = g.NewCard("27087");
            g.MainScheme.Zone = Zone.Play;
            g.Hand.Clear(); g.Deck.Clear(); g.Discard.Clear();
            BsrCard(g, "01083", Zone.Hand, g.Hand);            // 손 1장 → 덱 위 1장 버리기
            Card encTop = BsrCard(g, "01121", Zone.Deck, g.Deck);   // 덱 위 조우 카드
            BsrCard(g, "01083", Zone.Deck, g.Deck);
            int facedown0 = g.Active.FacedownEncounters.Count;
            Card fear = g.NewCard("27157");
            g.ResolveEncounter(fear);
            Check(g.Active.FacedownEncounters.Contains(encTop) &&
                  g.Active.FacedownEncounters.Count == facedown0 + 1,
                "별건 27157: 덱 위 조우 카드가 뒷면 조우 카드로 전환됨(미로 난입)",
                $"facedown={g.Active.FacedownEncounters.Count}, before={facedown0}");
            Check(!g.Discard.Contains(encTop), "별건 27157: 조우 카드가 버린 더미로 직접 가지 않음");
        }
    }
}
