using System.Collections.Generic;
using System.Linq;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>
    /// 2026-12-24 결정 6건 회귀 테스트.
    /// 1) 화살통(04003) 장착 화살은 사용 시에만 손패 취급
    /// 2) 헬멧(03008) 먼저, 그 뒤 Git Gud(44028)
    /// 3) 단계 한정 보정은 페이즈 종료 효과보다 먼저 만료
    /// 7) "그 값 치를 거야!"(10016) 음모 후보 없어도 제시
    /// 12) 위기 모면(15012) 허용하고 효과만 무효(현행 고정)
    /// 13) 분자 붕괴(15005) 피해 5 뒤 버리기·추가 피해 별도 해결
    /// </summary>
    public static partial class Program
    {
        private static void Decisions20261224(StubUi ui)
        {
            ui.MultiChooser = null; ui.PayOverride = null; ui.OptionalDiscardChooser = null;

            Section("결정1 — 화살통 장착 화살은 평상시 손패 아님");
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "hawkeye", 61241);
                g.Form = Form.Hero;
                g.Play.Clear(); g.Minions.Clear(); g.Hand.Clear();
                Card bow = g.NewCard("04002"); bow.Zone = Zone.Play; g.Play.Add(bow);
                Card quiver = g.NewCard("04003"); quiver.Zone = Zone.Play; g.Play.Add(quiver);
                Card arrow = g.NewCard("04008"); arrow.Zone = Zone.Play; arrow.Host = quiver;
                quiver.Attachments.Add(arrow);
                for (int i = 0; i < g.MaxHandSize; i++)
                {
                    Card res = g.NewCard("01088"); res.Zone = Zone.Hand; g.Hand.Add(res);
                }
                Check(!g.Hand.Contains(arrow) && g.Hand.Count == g.MaxHandSize,
                    "04003: 장착 화살은 손패 장수에 안 들어간다",
                    "hand=" + g.Hand.Count + "/" + g.MaxHandSize);
                Check(!g.HandLikeCards().Contains(arrow) && !g.IsHandLike(arrow),
                    "04003: 장착 화살은 손패처럼 수집되지 않는다");
                ChoicePrompt discardPrompt = null;
                ui.OptionalDiscardChooser = p => { discardPrompt = p; return -1; };
                g.DiscardDownToHandSize();
                ui.OptionalDiscardChooser = null;
                Check(discardPrompt != null && discardPrompt.Title == "손패 버림" &&
                      discardPrompt.Options.All(o => !ReferenceEquals(o.Tag, arrow)),
                    "04003: 손패가 상한이어도 화살 때문에 초과 버림이 되지 않고 버리기 후보에도 없다",
                    discardPrompt == null ? "prompt 없음" : discardPrompt.Title);
            }
            {
                // 사용 순간에만 손패로 옮겨 플레이하고, 손패 플레이 후처리를 받는다.
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "hawkeye", 61242);
                g.Form = Form.Hero;
                g.Play.Clear(); g.Minions.Clear(); g.Hand.Clear();
                Card bow = g.NewCard("04002"); bow.Zone = Zone.Play; g.Play.Add(bow);
                Card quiver = g.NewCard("04003"); quiver.Zone = Zone.Play; g.Play.Add(quiver);
                Card arrow = g.NewCard("04008"); arrow.Zone = Zone.Play; arrow.Host = quiver;
                quiver.Attachments.Add(arrow);
                for (int i = 0; i < 4; i++)
                {
                    Card res = g.NewCard("01088"); res.Zone = Zone.Hand; g.Hand.Add(res);
                }
                g.Threat = 5;
                bool inHandAtPayment = false;
                ui.PayOverride = r => { inHandAtPayment = g.Hand.Contains(arrow); return null; };
                ui.Chooser = p => 0;
                int played0 = g.Active.CardsPlayedThisRound;
                g.ActivateCard(quiver);
                ui.PayOverride = null;
                Check(inHandAtPayment,
                    "04003: 화살통 경유 플레이 순간에는 손패로 취급된다");
                Check(g.Discard.Contains(arrow) && g.Threat == 2 &&
                      g.Active.CardsPlayedThisRound == played0 + 1,
                    "04003: 손패 플레이로 해결되고 후처리도 받는다",
                    "threat=" + g.Threat);
            }
            {
                // 결제 취소하면 손패에 남지 않고 화살통으로 돌아간다.
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "hawkeye", 61243);
                g.Form = Form.Hero;
                g.Play.Clear(); g.Minions.Clear(); g.Hand.Clear();
                Card bow = g.NewCard("04002"); bow.Zone = Zone.Play; g.Play.Add(bow);
                Card quiver = g.NewCard("04003"); quiver.Zone = Zone.Play; g.Play.Add(quiver);
                Card arrow = g.NewCard("04008"); arrow.Zone = Zone.Play; arrow.Host = quiver;
                quiver.Attachments.Add(arrow);
                for (int i = 0; i < 4; i++)
                {
                    Card res = g.NewCard("01088"); res.Zone = Zone.Hand; g.Hand.Add(res);
                }
                ui.PayOverride = r => new PaymentResult { Cancelled = true };
                ui.Chooser = p => 0;
                g.ActivateCard(quiver);
                ui.PayOverride = null;
                Check(quiver.Attachments.Contains(arrow) && arrow.Host == quiver &&
                      !g.Hand.Contains(arrow),
                    "04003: 결제 취소 시 화살은 손패에 남지 않고 화살통으로 돌아간다");
            }

            Section("결정2 — 헬멧 먼저, 그 뒤 Git Gud");
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "captain-america", 61244);
                g.Form = Form.Hero;
                g.Play.Clear(); g.Minions.Clear(); g.Hand.Clear();
                Card helmet = g.NewCard("03008"); helmet.Zone = Zone.Play; g.Play.Add(helmet);
                Card git = g.NewCard("44028"); git.Zone = Zone.Play; g.Play.Add(git);
                g.Identity.Damage = g.Identity.MaxHp;
                var titles = new List<string>();
                ui.Chooser = p => { titles.Add(p.Title); return 0; };   // 헬멧 사용
                bool saved = g.TryIdentityDefeatReplacement(g.Active);
                Check(saved && titles.Count > 0 && titles[0].Contains("헬멧"),
                    "03008/44028: 헬멧이 Git Gud보다 먼저 제시된다",
                    string.Join(" > ", titles));
                Check(g.Discard.Contains(helmet) && g.Play.Contains(git) &&
                      g.Form == Form.Hero && g.Identity.MaxHp - g.Identity.Damage == 1,
                    "03008: 헬멧으로 버티면 Git Gud은 남고 히어로 형태·체력 1이다");
            }
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "captain-america", 61245);
                g.Form = Form.Hero;
                g.Play.Clear(); g.Minions.Clear(); g.Hand.Clear();
                Card helmet = g.NewCard("03008"); helmet.Zone = Zone.Play; g.Play.Add(helmet);
                Card git = g.NewCard("44028"); git.Zone = Zone.Play; g.Play.Add(git);
                g.Identity.Damage = g.Identity.MaxHp;
                var titles = new List<string>();
                ui.Chooser = p =>
                {
                    titles.Add(p.Title);
                    return p.Title.Contains("헬멧") ? 1 : 0;   // 헬멧 거절 → Git Gud 사용
                };
                bool saved = g.TryIdentityDefeatReplacement(g.Active);
                Check(saved && titles.Count >= 2 && titles[0].Contains("헬멧") &&
                      titles[1].Contains("Git Gud"),
                    "03008/44028: 헬멧을 거절하면 그 뒤에 Git Gud이 제시된다",
                    string.Join(" > ", titles));
                Check(g.Play.Contains(helmet) && !g.Play.Contains(git) &&
                      g.Form == Form.AlterEgo,
                    "44028: Git Gud으로 살아나면 헬멧은 남고 일상 형태가 된다");
            }

            Section("결정3 — 단계 보정은 페이즈 종료 효과보다 먼저 만료");
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "captain-america", 61246);
                g.Form = Form.Hero;
                g.Play.Clear(); g.Minions.Clear(); g.Hand.Clear();
                for (int i = 0; i < g.MaxHandSize + 2; i++)
                {
                    Card res = g.NewCard("01088"); res.Zone = Zone.Hand; g.Hand.Add(res);
                }
                g.W5FAddPhaseTemp(g.Identity, 2, 1);
                g.V192TurnAtk = 1;
                int seenTempAtk = int.MinValue, seenTurnAtk = int.MinValue;
                ui.Chooser = p =>
                {
                    if (seenTempAtk == int.MinValue)
                    {
                        seenTempAtk = g.Identity.TempAtk;
                        seenTurnAtk = g.V192TurnAtk;
                    }
                    return p.Cancelable ? -1 : 0;
                };
                g.EndOfPlayerPhase();
                Check(seenTempAtk == 0 && seenTurnAtk == 0,
                    "결정3: 플레이어 페이즈 종료 절차(첫 창) 시점에 단계 보정이 이미 만료됐다",
                    "tempAtk=" + seenTempAtk + " turnAtk=" + seenTurnAtk);
                Check(g.Identity.TempAtk == 0 && g.Identity.TempThw == 0 && g.V192TurnAtk == 0,
                    "결정3: 플레이어 페이즈 뒤 단계 보정이 남아 있지 않다");
            }
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "captain-america", 61247);
                g.Form = Form.Hero;
                g.Play.Clear(); g.Minions.Clear();
                g.W5FAddPhaseTemp(g.Identity, 2, 0);
                g.V192TurnThw = 1;
                ui.Chooser = Decline;
                g.EndOfVillainPhase();
                Check(g.Identity.TempAtk == 0 && g.V192TurnThw == 0,
                    "결정3: 빌런 페이즈에 부여된 단계 보정도 라운드 종료 효과 전에 만료된다");
            }

            Section("결정7 — 그 값 치를 거야! 후보 없어도 제시");
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "hlk", 61248);
                g.Form = Form.Hero; g.Threat = 0;
                g.SideSchemes.Clear(); g.Minions.Clear();
                g.AddStatus(g.Identity, Status.Confused, "혼란");
                Card payback = GiveCard(g, "10016");
                ui.Prompts.Clear();
                ui.Chooser = p => { int i = PickOffer(p, "10016", "그 값"); return i != -2 ? i : Decline(p); };
                g.AfterWave1BEnemyAttack(g.Villain, 3, true, 3);
                Check(ui.Prompts.Any(p => PromptOffers(p, "10016", "그 값")),
                    "10016: 제거할 음모가 없어도 제시된다");
                Check(!g.Identity.Confused && g.Discard.Contains(payback) && g.Threat == 0,
                    "10016: 혼란이면 혼란 버리기만으로 사용된다");
            }

            Section("결정12 — 위기 모면 허용·효과만 무효");
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "scarlet-witch", 61249);
                g.Form = Form.Hero; g.Minions.Clear(); g.Threat = 10;
                Card crisis = g.NewCard("01125"); crisis.Zone = Zone.Play; crisis.Threat = 3;
                g.SideSchemes.Add(crisis);
                Check(g.CrisisInPlay, "15012 셋업: 위기 아이콘이 플레이에 있다");
                Card ev = GiveCard(g, "15012");
                Check(g.PlayBlockReason(ev) == null,
                    "15012: 위기 중에도 플레이 자체는 막히지 않는다",
                    g.PlayBlockReason(ev) ?? "");
                ui.Chooser = p => p.Cancelable ? -1 : 0;
                g.PlayCardFree(ev);   // 정신 자원 지불 없음
                Check(g.Threat == 10 && g.Discard.Contains(ev),
                    "15012: 카드는 쓰이고 메인 위협 제거 효과만 무효다",
                    "threat=" + g.Threat);
            }

            Section("결정13 — 분자 붕괴 별도 피해");
            {
                // 강인함: 첫 피해 5가 막히고, 추가 피해 2는 별도로 들어간다.
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "scarlet-witch", 61250);
                g.Form = Form.Hero; g.Minions.Clear(); g.Play.Clear();
                g.Villain.Status |= Status.Tough;
                for (int i = 0; i < 2; i++)
                {
                    Card top = g.NewCard("01153");   // 부스트 1
                    top.Zone = Zone.EncounterDeck;
                    g.EncounterDeck.Insert(0, top);
                }
                Card ev = GiveCard(g, "15005");
                ui.Chooser = p =>
                {
                    if (p.Title.Contains("혼돈") || p.Title.Contains("문장")) return -1;
                    int i = p.Options.FindIndex(o => ReferenceEquals(o.Tag, g.Villain));
                    return i >= 0 ? i : Decline(p);
                };
                int before = g.Villain.Damage;
                g.PlayCardFree(ev);
                Check(g.Villain.Damage == before + 2 && !g.Villain.Tough,
                    "15005: 강인함이 첫 피해 5만 막고 추가 피해 2는 별도로 들어간다",
                    "damage=" + (g.Villain.Damage - before));
            }
            {
                // 첫 피해로 격파되면 버리기는 그대로, 추가 피해는 대상이 없어 없다.
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "scarlet-witch", 61251);
                g.Form = Form.Hero; g.Minions.Clear(); g.Play.Clear();
                Card minion = g.NewCard("16119");
                minion.Zone = Zone.Play; minion.MaxHp = 5; minion.Damage = 0;
                minion.EngagedWith = g.Active;
                g.Minions.Add(minion);
                var tops = new List<Card>();
                for (int i = 0; i < 2; i++)
                {
                    Card top = g.NewCard("01153");   // 부스트 1
                    top.Zone = Zone.EncounterDeck;
                    g.EncounterDeck.Insert(0, top);
                    tops.Add(top);
                }
                Card ev = GiveCard(g, "15005");
                ui.Chooser = p =>
                {
                    if (p.Title.Contains("혼돈") || p.Title.Contains("문장")) return -1;
                    int i = p.Options.FindIndex(o => ReferenceEquals(o.Tag, minion));
                    return i >= 0 ? i : Decline(p);
                };
                int villainBefore = g.Villain.Damage;
                g.PlayCardFree(ev);
                Check(!g.Minions.Contains(minion) &&
                      tops.All(t => g.EncounterDiscard.Contains(t)) &&
                      g.Villain.Damage == villainBefore,
                    "15005: 피해 5로 격파한 뒤에도 조우 덱 2장을 버리고 추가 피해는 없다");
            }

            ui.PayOverride = null; ui.OptionalDiscardChooser = null;
        }
    }
}
