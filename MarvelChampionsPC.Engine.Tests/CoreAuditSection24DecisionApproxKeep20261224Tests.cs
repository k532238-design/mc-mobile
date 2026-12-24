using System.Linq;
using MarvelChampionsPC.Engine;
using MarvelChampionsPC.Engine.Cards;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>2026-12-24 전수조사 구간24 판단 P1-P5·근사 A1-A6·번역데이터 킵 회귀 테스트.</summary>
    public static partial class Program
    {
        private static void CoreAuditSection24DecisionApproxKeep20261224(StubUi ui)
        {
            Section("전수조사 구간24 판단·근사 킵 (2026-12-24)");
            ui.MultiChooser = null; ui.PayOverride = null; ui.Chooser = p => 0;

            // P1 — 연합은 서로 다른 2명(25033·25036·23032 통일)
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "war-machine", 24);
                g.FlipForm();
                foreach (Card c in g.Play.Where(c => c.Def.Kind == CardType.Ally).ToList()) g.Play.Remove(c);
                Card honor = g.NewCard("22035"); honor.Zone = Zone.Play; honor.Host = g.Identity;
                g.Play.Add(honor); g.Identity.Attachments.Add(honor);
                Check(CardSystem.PlayBlock(g, g.NewCard("25033")) != null, "P1 문제 해결사: 한 캐릭터 두 특성만으로는 차단");
                Check(CardSystem.PlayBlock(g, g.NewCard("25036")) != null, "P1 코스믹 동맹: 한 캐릭터 두 특성만으로는 차단");
                Check(CardSystem.PlayBlock(g, g.NewCard("23032")) != null, "P1 하나되어!: 한 캐릭터 두 특성만으로는 차단");
                PutPlay(g, "22002");   // 가모라(가디언) — 서로 다른 2명이 된다
                Check(CardSystem.PlayBlock(g, g.NewCard("25036")) == null, "P1 코스믹 동맹: 서로 다른 2명이면 플레이 가능");
            }

            // P2 — 드래곤팽 +2는 공격 중에만(최선의 방어… 방어 값은 상시 +1만)
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "valkyrie", 24);
                g.FlipForm();
                PutPlay(g, "25006");
                Card dg = g.NewCard("25002"); dg.Zone = Zone.Play; dg.Host = g.Villain;
                g.Villain.Attachments.Add(dg);
                GiveCard(g, "25020");
                int before = g.Identity.Damage;
                ui.Prompts.Clear();
                ui.Chooser = p =>
                {
                    for (int i = 0; i < p.Options.Count; i++)
                        if (p.Options[i].Enabled && (p.Options[i].Tag as string) == "bestdefense") return i;
                    return p.Title.Contains("최선의 방어") ? 0 : (p.Cancelable ? -1 : 0);
                };
                g.AttackPlayer(5, false, false, "테스트", true, g.Villain);
                Check(g.Identity.Damage - before == 2, "P2 최선의 방어…: 방어 값 3(기본2+상시1), 추가분 없음",
                    "피해 " + (g.Identity.Damage - before));
            }

            // P3 — 재부팅(26024) 준비는 TryReady 경유(미스터 피어 추가 비용)
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "vision", 24);
                g.FlipForm();
                Card jocasta = g.NewCard("26013"); jocasta.Zone = Zone.Play; jocasta.Exhausted = true;
                jocasta.Damage = 2; g.Play.Add(jocasta);
                Card fear = g.NewCard("24027"); fear.Zone = Zone.Play; fear.MaxHp = fear.Def.Hp;
                fear.EngagedWith = g.Active; g.Minions.Add(fear);
                Card reboot = GiveCard(g, "26024");   // 자원 카드는 에너지뿐이라 [mental] 추가 비용을 못 낸다
                ui.Chooser = p =>
                {
                    if (p.Title.Contains("미스터 피어")) return -1;
                    for (int i = 0; i < p.Options.Count; i++)
                        if (p.Options[i].Label.Contains("조캐스타")) return i;
                    return 0;
                };
                g.PlayCard(reboot);
                Check(jocasta.Exhausted, "P3 재부팅: 미스터 피어 비용을 못 내면 준비 안 됨");
                Check(jocasta.Damage == 1, "P3 재부팅: 치료 1점은 적용");
            }

            // P4 — 교차 방어에서도 최선의 방어… 제시
            {
                Game g = NewDuo(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man", "valkyrie");
                PlayerState p2 = g.Players[1];
                using (g.As(p2))
                {
                    g.FlipForm();
                    GiveCard(g, "25020");
                }
                int before = p2.Identity.Damage;
                ui.Chooser = p =>
                {
                    for (int i = 0; i < p.Options.Count; i++)
                        if (p.Options[i].Enabled && ((p.Options[i].Tag as string) ?? "").StartsWith("crossbestdefense")) return i;
                    return p.Title.Contains("최선의 방어") ? 0 : (p.Cancelable ? -1 : 0);
                };
                g.AttackPlayer(5, false, false, "테스트", true, g.Villain);
                Check(p2.Identity.Damage - before == 3, "P4 교차 최선의 방어…: P2가 공격 값 2로 방어",
                    "피해 " + (p2.Identity.Damage - before));
                Check(g.Players[0].Identity.Damage == 0, "P4 교차 방어: 원래 대상은 피해 없음");
            }

            // P4+P5 — 교차 질량 증가 제시, 기절은 공격 해결 뒤
            {
                Game g = NewDuo(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man", "vision");
                PlayerState p2 = g.Players[1];
                using (g.As(p2))
                {
                    g.FlipForm();
                    foreach (Card c in g.Play.Where(c => c.Def.Code == "26002" || c.Def.Code == "26002b"))
                        c.FaceDown = c.Def.Code == "26002";
                    PutPlay(g, "26017");   // 방어한 뒤 반응 창에서 기절 시점을 관찰
                    GiveCard(g, "26012");
                }
                bool stunnedAtDefendedPrompt = true;
                ui.Chooser = p =>
                {
                    if (p.Title.Contains("불굴")) { stunnedAtDefendedPrompt = g.Villain.Stunned; return -1; }
                    for (int i = 0; i < p.Options.Count; i++)
                        if (p.Options[i].Enabled && ((p.Options[i].Tag as string) ?? "").StartsWith("crossmassincrease")) return i;
                    return p.Cancelable ? -1 : 0;
                };
                g.AttackPlayer(4, false, false, "테스트", true, g.Villain);
                Check(p2.Identity.Damage == 0 && p2.Identity.Exhausted, "P4 교차 질량 증가: 피해 모두 방지·비전 소진");
                Check(!stunnedAtDefendedPrompt, "P5 질량 증가: 방어한 뒤 반응 시점에는 아직 기절 아님");
                Check(g.Villain.Stunned, "P5 질량 증가: 공격 해결 뒤 공격한 적 기절");
            }

            // A1 — 보존(26021) 선택 반응
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man", 24);
                g.FlipForm();
                g.Identity.Damage = 3;
                ui.Chooser = p => -1;
                g.Wave4BAfterResourceSpent(g.NewCard("26021"));
                Check(g.Identity.Damage == 3, "A1 보존: 거절하면 치료 없음");
                ui.Chooser = p => 0;
                g.Wave4BAfterResourceSpent(g.NewCard("26021"));
                Check(g.Identity.Damage == 2, "A1 보존: 수락하면 피해 1 치료");
            }

            // A2 — 우연한 만남 음모당 최대 1장(60025 포함, 양방향)
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man", 24);
                Card scheme = g.NewCard("01166"); scheme.Zone = Zone.Play; scheme.Threat = 3;
                g.SideSchemes.Add(scheme);
                Card reprint = g.NewCard("60025"); reprint.Zone = Zone.Play; reprint.Host = scheme;
                scheme.Attachments.Add(reprint);
                Check(CardSystem.PlayBlock(g, g.NewCard("26034")) != null, "A2 60025 붙은 음모에 26034 장착 불가");
                scheme.Attachments.Remove(reprint);
                Card orig = g.NewCard("26034"); orig.Zone = Zone.Play; orig.Host = scheme;
                scheme.Attachments.Add(orig);
                Check(CardSystem.PlayBlock(g, g.NewCard("60025")) != null, "A2 26034 붙은 음모에 60025 장착 불가");
                scheme.Attachments.Remove(orig);
                Check(CardSystem.PlayBlock(g, g.NewCard("26034")) == null, "A2 빈 음모에는 장착 가능");
            }

            // A3 — 반항(26018) 형태 유전 + 뒷면 부스트 이름 숨김(번역)
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "ms-marvel", 24);
                g.FlipForm();
                Card boost = g.NewCard("01120");
                g.BoostCards.Add(boost);
                g.LastBoostKind = BoostKind.Attack;
                Card defiance = GiveCard(g, "26018");
                ui.Prompts.Clear();
                ui.Chooser = p => 0;
                g.Wave4BOfferDefiance();
                Check(g.Hand.Contains(defiance) && g.Identity.Exhausted,
                    "A3 반항: 형태 유전으로 손으로 되돌리고 미즈 마블 소진");
                Check(!g.BoostCards.Contains(boost), "A3 반항: 부스트 카드 버림");
                Check(ui.Prompts.All(p => !p.Message.Contains(boost.Name)),
                    "번역 반항: 창 메시지에 뒷면 부스트 카드 이름 없음");
            }

            // A3 — 최선의 방어…(25020) 형태 유전 제시
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "ms-marvel", 24);
                g.FlipForm();
                Card best = GiveCard(g, "25020");
                ui.Chooser = p =>
                {
                    for (int i = 0; i < p.Options.Count; i++)
                        if (p.Options[i].Enabled && (p.Options[i].Tag as string) == "bestdefense") return i;
                    return 0;
                };
                g.AttackPlayer(3, false, false, "테스트", true, g.Villain);
                Check(g.Hand.Contains(best), "A3 최선의 방어…: 형태 유전으로 손으로 되돌림");
            }

            // A4 — 죽음의 감지는 PlayCard 경유(결제 취소 시 따로 놓은 영역으로 복귀)
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "valkyrie", 24);
                g.FlipForm();
                Card foe = g.NewCard("01120"); foe.Zone = Zone.Play; foe.MaxHp = foe.Def.Hp;
                foe.EngagedWith = g.Active; g.Minions.Add(foe);
                ui.PayOverride = r => new PaymentResult { Cancelled = true };
                ui.Chooser = p => 0;
                g.ValkyrieSenseDeath();
                ui.PayOverride = null;
                Check(g.SetAside.Any(c => c.Def.Code == "25002") && !g.Hand.Any(c => c.Def.Code == "25002"),
                    "A4 죽음의 감지: 결제 취소하면 죽음의 빛이 따로 놓은 영역으로 복귀");
                GiveCard(g, "01088");
                g.ValkyrieSenseDeath();
                Check(g.ValkyrieDeathGlowEnemy != null && !g.Hand.Any(c => c.Def.Code == "25002"),
                    "A4 죽음의 감지: PlayCard로 장착 완료");
            }

            // A5 — 본문 무효 발동·후처리 차단
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man", 24);
                foreach (string code in new[] { "25023", "26023", "25034", "26033" })
                {
                    Card c = g.NewCard(code); c.Zone = Zone.Play; c.Counters = 2; g.Play.Add(c);
                    g.VivianBlankedCards.Add(c);
                    g.ActivateCard(c);
                    Check(!c.Exhausted && c.Counters == 2, "A5 본문 무효 " + code + ": 발동 없음");
                    g.Play.Remove(c);
                }
                // 일상 형태 전용: 영웅의 전당·616 히코리
                foreach (string code in new[] { "25016", "26004" })
                {
                    Card c = g.NewCard(code); c.Zone = Zone.Play; c.Counters = 3; g.Play.Add(c);
                    g.VivianBlankedCards.Add(c);
                    g.ActivateCard(c);
                    Check(!c.Exhausted && c.Counters == 3, "A5 본문 무효 " + code + ": 발동 없음");
                    g.Play.Remove(c);
                }
                // 조캐스타 발동
                Card jocasta = g.NewCard("26013"); jocasta.Zone = Zone.Play; g.Play.Add(jocasta);
                Card attached = g.NewCard("26019"); attached.Zone = Zone.Play; attached.FaceDown = true;
                attached.Host = jocasta; jocasta.Attachments.Add(attached);
                g.VivianBlankedCards.Add(jocasta);
                g.ActivateCard(jocasta);
                Check(jocasta.Attachments.Contains(attached), "A5 본문 무효 조캐스타: 장착 이벤트를 플레이하지 않음");
                // 우연한 만남 격파 난입
                Card scheme = g.NewCard("01166"); scheme.Zone = Zone.Play; scheme.Threat = 1;
                g.SideSchemes.Add(scheme);
                Card chance = g.NewCard("26034"); chance.Zone = Zone.Play; chance.Host = scheme;
                scheme.Attachments.Add(chance);
                g.VivianBlankedCards.Add(chance);
                Check(!g.V38TryChanceEncounter(scheme), "A5 본문 무효 우연한 만남: 격파 난입 없음");
                // 자원 반응 대담함·보존
                g.FlipForm();
                g.Identity.Damage = 2;
                int villainDamage = g.Villain.Damage;
                Card bold = g.NewCard("25021"); g.VivianBlankedCards.Add(bold);
                Card pres = g.NewCard("26021"); g.VivianBlankedCards.Add(pres);
                ui.Chooser = p => 0;
                g.Wave4BAfterResourceSpent(bold);
                g.Wave4BAfterResourceSpent(pres);
                Check(g.Villain.Damage == villainDamage && g.Identity.Damage == 2,
                    "A5 본문 무효 대담함·보존: 자원 반응 없음");
            }

            // A6 — 죽은 자를 고르는 자 플레이 차단 / 신과 같은 체력·문제를 부숴라 경계
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "valkyrie", 24);
                g.FlipForm();
                g.EncounterDeck.RemoveAll(c => c.Def.Kind == CardType.Minion);
                g.EncounterDiscard.RemoveAll(c => c.Def.Kind == CardType.Minion);
                Check(CardSystem.PlayBlock(g, g.NewCard("25010")) != null,
                    "A6 죽은 자를 고르는 자: 하수인이 없으면 플레이 차단");
                Card minion = g.NewCard("01120"); minion.Zone = Zone.EncounterDiscard;
                g.EncounterDiscard.Add(minion);
                Check(CardSystem.PlayBlock(g, g.NewCard("25010")) == null,
                    "A6 죽은 자를 고르는 자: 하수인이 있으면 플레이 가능");
                // 신과 같은 체력: 상태 제거는 선택(취소 가능)
                g.Identity.Damage = 3;
                g.Identity.Status |= Status.Stunned;
                ui.Chooser = p => -1;
                Card stamina = g.NewCard("25024"); stamina.Zone = Zone.Discard;
                CardSystem.TryResolveEvent(g, stamina, null);
                Check(g.Identity.Damage == 1 && g.Identity.Stunned,
                    "A6 신과 같은 체력: 치료 2, 상태 제거는 취소 가능");
                // 문제를 부숴라: 음모 선택 취소 시 소진 비용을 치르지 않음
                g.Identity.Status &= ~Status.Stunned;
                ui.Chooser = p => -1;
                Card smash = g.NewCard("25019"); smash.Zone = Zone.Discard;
                CardSystem.TryResolveEvent(g, smash, null);
                Check(!g.Identity.Exhausted, "A6 문제를 부숴라: 선택 취소 시 히어로 소진 없음");
            }

            // 번역·데이터 — 비실체 명칭 통일, 영웅의 전당 카운터 이름
            {
                Check(CardDatabase.Get("26002").Ko == "비실체", "번역 26002 카드명 비실체");
                Check(CardDatabase.Get("26011").Text.Contains("비실체") && !CardDatabase.Get("26011").Text.Contains("투과"),
                    "번역 26011 본문 비실체로 통일");
                Check(CardDatabase.Get("26001b").Text.Contains("비실체"), "번역 26001b 본문 비실체로 통일");
                Check(Game.PrintedCounterName("25016") == "영광", "데이터 25016 카운터 이름 영광");
            }
            ui.Chooser = p => 0; ui.PayOverride = null; ui.MultiChooser = null;
        }
    }
}
