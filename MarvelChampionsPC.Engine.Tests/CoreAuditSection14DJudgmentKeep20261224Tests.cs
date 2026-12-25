using System;
using System.Linq;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>
    /// 전수조사 구간 14 덩어리 D — 판단 필요 중 확정 가능 후반부 킵 수정(2026-12-24).
    /// 16045 후속타 선택 난입 확인 창 · 16005 뿌리 밟기 격파 판정 ·
    /// 16018 복수 사본/본문 무효 · 16012 스타호크 장착물 정리 ·
    /// 16008 덩굴 복수 사본 · 16010 본문 무효 · 16020 그루트 동료 TryReady ·
    /// 16043 탐색 상한 없음(덱 전체).
    /// </summary>
    public static partial class Program
    {
        private static Card S14DMinion(Game g, string code, int hp)
        {
            Card m = g.NewCard(code);
            m.Zone = Zone.Play;
            m.MaxHp = hp;
            m.EngagedWith = g.Active;
            g.Minions.Add(m);
            return m;
        }

        private static Card S14DPlay(Game g, string code)
        {
            Card c = g.NewCard(code);
            c.Zone = Zone.Play;
            if (c.Def.Hp > 0) c.MaxHp = c.Def.Hp;
            g.Play.Add(c);
            return c;
        }

        private static void CoreAuditSection14DJudgmentKeep20261224(StubUi ui)
        {
            Section("전수조사 구간14 덩어리D 판단 확정 킵 (2026-12-24)");
            ui.MultiChooser = null; ui.PayOverride = null;

            // 1a) 16045 후속타 — 선택 난입이라 거절하면 초과 피해 +1이 없다
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "rocket");
                g.Form = Form.Hero; g.Minions.Clear();
                S14DPlay(g, "16045");
                Card m = S14DMinion(g, "01121", 2);
                ui.Prompts.Clear();
                ui.Chooser = p => p.Title == "후속타" ? -1 : (p.Cancelable ? -1 : 0);
                g.StrikeAndRetaliate(g.Identity, m, 6, "테스트 공격", true);
                Check(ui.Prompts.Any(p => p.Title == "후속타"), "16045: 초과 피해 시 확인 창 제시");
                Check(g.LastStrikePostPreventionAmount == 6,
                    "16045: 거절하면 피해 6 그대로", g.LastStrikePostPreventionAmount.ToString());
            }

            // 1b) 16045 후속타 — 수락하면 초과 피해 +1 (복수 사본은 각각)
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "rocket");
                g.Form = Form.Hero; g.Minions.Clear();
                S14DPlay(g, "16045");
                S14DPlay(g, "16045");
                Card m = S14DMinion(g, "01121", 2);
                ui.Chooser = p => p.Title == "후속타" ? 0 : (p.Cancelable ? -1 : 0);
                g.StrikeAndRetaliate(g.Identity, m, 6, "테스트 공격", true);
                Check(g.LastStrikePostPreventionAmount == 8,
                    "16045: 복수 사본 각각 수락 시 피해 6→8", g.LastStrikePostPreventionAmount.ToString());
            }

            // 2a) 16005 뿌리 밟기 — 격파하면 성장 +1
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "groot");
                g.Form = Form.Hero; g.Minions.Clear();
                g.Identity.Counters = 0;
                Card m = S14DMinion(g, "01121", 3);
                Card ev = GiveCard(g, "16005");
                ui.Chooser = p =>
                {
                    int i = p.Options.FindIndex(o => o.Tag == m);
                    return i >= 0 ? i : (p.Cancelable ? -1 : 0);
                };
                g.PlayCardFree(ev);
                Check(!g.Minions.Contains(m) && g.Identity.Counters == 1,
                    "16005: 격파 시 성장 카운터 +1", "growth=" + g.Identity.Counters);
            }

            // 2b) 16005 뿌리 밟기 — 강인함으로 방지돼 격파 못 하면 성장 없음
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "groot");
                g.Form = Form.Hero; g.Minions.Clear();
                g.Identity.Counters = 0;
                Card m = S14DMinion(g, "01121", 3);
                g.AddStatus(m, Status.Tough, "테스트");
                Card ev = GiveCard(g, "16005");
                ui.Chooser = p =>
                {
                    int i = p.Options.FindIndex(o => o.Tag == m);
                    return i >= 0 ? i : (p.Cancelable ? -1 : 0);
                };
                g.PlayCardFree(ev);
                Check(g.Minions.Contains(m) && g.Identity.Counters == 0,
                    "16005: 강인함 방지 시 성장 카운터 없음", "growth=" + g.Identity.Counters);
            }

            // 3) 16018 불굴의 정신 — 복수 사본 각각 제시·버림, 본문 무효 사본은 미제시
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "groot");
                g.Form = Form.Hero; g.Minions.Clear();
                Card a = S14DPlay(g, "16018");
                Card b = S14DPlay(g, "16018");
                Card blanked = S14DPlay(g, "16018");
                g.VivianBlankedCards.Add(blanked);
                g.Hand.Clear();
                ui.Prompts.Clear();
                // 정리1A C8 — 16018도 방어 해결 뒤 공용 반응 창으로 통일(옛 GmwAfterHeroDefended 전용 창 폐지)
                ui.Chooser = p =>
                {
                    if (p.Title == "방어 선택") return p.IndexOfTag("hero");
                    int i = p.Options.FindIndex(o => o.Label.Contains("불굴의 정신"));
                    return i >= 0 ? i : -1;
                };
                g.AttackPlayer(4, false, false, "라이노");
                Check(!g.Play.Contains(a) && !g.Play.Contains(b) && g.Play.Contains(blanked),
                    "16018: 복수 사본 각각 버리고 본문 무효 사본은 남음");
                Check(ui.Prompts.Count(p => p.Options.Any(o => o.Label.Contains("불굴의 정신"))) == 2,
                    "16018: 제시 창 2회(무효 사본 제외)",
                    ui.Prompts.Count(p => p.Options.Any(o => o.Label.Contains("불굴의 정신"))).ToString());
            }

            // 4) 16012 스타호크 — 손으로 되돌릴 때 장착물이 버려진다(사라지지 않는다)
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "rocket");
                g.Form = Form.Hero; g.Minions.Clear();
                Card star = S14DPlay(g, "16012");
                star.MaxHp = 3; star.Damage = 1;
                Card attach = g.NewCard("01057");   // 장착 업그레이드
                attach.Zone = Zone.Play;
                attach.Owner = g.Active;
                attach.Host = star;
                star.Attachments.Add(attach);
                g.Play.Add(attach);
                ui.Chooser = p => p.Title == "스타호크" ? 0 : (p.Cancelable ? -1 : 0);
                bool prevented = g.GmwTryPreventLethal(star, 2);
                Check(prevented && g.Hand.Contains(star),
                    "16012: 남은 체력과 같은 피해 시 손으로 되돌아감");
                Check(!g.Play.Contains(attach) && (g.Discard.Contains(attach) || attach.Zone == Zone.Discard),
                    "16012: 장착물이 버린 더미로 간다", "zone=" + attach.Zone);
            }

            // 5) 16008 휘감는 덩굴 — 복수 사본 각각 사용, 원복량 누적
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "groot");
                g.Form = Form.Hero; g.Minions.Clear();
                g.Identity.Counters = 2;
                S14DPlay(g, "16008");
                S14DPlay(g, "16008");
                int thwBefore = g.Identity.TempThw;
                ui.Chooser = p => p.Title == "휘감는 덩굴" ? 0 : (p.Cancelable ? -1 : 0);
                g.GmwOfferBasicThwartUpgrade();
                Check(g.Identity.TempThw == thwBefore + 4 && g.GmwTempThwUsed == 4,
                    "16008: 복수 사본 각각 저지 +2, 원복량 4 누적",
                    "tempThw=" + g.Identity.TempThw + " used=" + g.GmwTempThwUsed);
            }

            // 6) 16010 덩굴 방패 — 본문 무효면 방어 난입에 제시되지 않는다
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "groot");
                g.Form = Form.Hero; g.Minions.Clear();
                g.Identity.Counters = 2;
                Card shield = S14DPlay(g, "16010");
                var offers = new System.Collections.Generic.List<ReactionOffer>();
                g.GmwAddDefenseOffers(offers, new int[] { 1 });
                var offer = offers.FirstOrDefault(o => o.Code == "16010");
                Check(offer != null && offer.Available(), "16010: 정상 사본은 방어 난입 제시");
                g.VivianBlankedCards.Add(shield);
                Check(offer != null && !offer.Available(), "16010: 본문 무효면 방어 난입 미제시");
            }

            // 7) 16020 동식물 — 그루트 동료 준비도 TryReady 경유(준비 불가면 막힘)
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "rocket");
                g.Form = Form.Hero; g.Minions.Clear();
                Card grootAlly = S14DPlay(g, "16047");
                grootAlly.Exhausted = true;
                S14DPlay(g, "44032");   // 준비 불가 효과(구간14 덩어리C 15010과 같은 카드)
                Card ev = GiveCard(g, "16020");
                ui.Chooser = p => p.Title == "동식물" ? 0 : (p.Cancelable ? -1 : 0);
                g.PlayCardFree(ev);
                Check(grootAlly.Exhausted,
                    "16020: 준비 불가 아래 그루트 동료는 준비되지 않음(TryReady 경유)");
            }

            // 8) 16043 문제를 찾아서 — 탐색 상한 없이 덱 전체(41장째 하수인)까지 버린다
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "rocket");
                g.Form = Form.Hero; g.Minions.Clear(); g.Threat = 10;
                g.EncounterDeck.Clear();
                for (int i = 0; i < 40; i++)
                {
                    Card filler = g.NewCard("01127");   // 부가 음모(하수인 아님)
                    filler.Zone = Zone.EncounterDeck;
                    g.EncounterDeck.Add(filler);
                }
                Card minion = g.NewCard("01121");
                minion.Zone = Zone.EncounterDeck;
                g.EncounterDeck.Add(minion);
                Card ev = GiveCard(g, "16043");
                ui.Chooser = p => p.Cancelable ? -1 : 0;
                g.PlayCardFree(ev);
                Check(g.Minions.Contains(minion) && g.Threat == 7,
                    "16043: 41장째 하수인까지 탐색해 교전·메인 위협 3 제거",
                    "minions=" + g.Minions.Count + " threat=" + g.Threat);
            }
        }
    }
}
