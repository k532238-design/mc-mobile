using System.Collections.Generic;
using System.Linq;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>
    /// 전수조사 구간54 묶음A — 확정 E1~E6 (2026-12-25).
    /// 55029a 개구쟁이 로키 부스트 강제 반응 · 55009b 오만의 무아경 부가 음모 후보 ·
    /// 55015 유혹 대상 클릭 기본 공격 · 55034a 전문가 집중 체력.
    /// </summary>
    public static partial class Program
    {
        private static Card S54AAttach(Game g, Card host, string code)
        {
            Card a = g.NewCard(code);
            a.Zone = Zone.Play;
            a.Owner = g.Active;
            a.Host = host;
            host.Attachments.Add(a);
            return a;
        }

        private static Game S54ARascalGame(StubUi ui, Form form)
        {
            Game g = NewSetup(ui, "god_of_lies", Difficulty.Normal, "trickster_magic", "spider-man", 54);
            g.Villain.Def = CardDatabase.Get("55029a");
            g.Villain.MaxHp = 15;
            g.Villain.Damage = 0;
            g.Villain.FacedownBoosts.Clear();
            g.Form = form;
            g.RecalcIdentity();
            g.Identity.Exhausted = false;
            g.Identity.Damage = 0;
            g.Threat = 0;
            g.Active.FacedownEncounters.Clear();
            return g;
        }

        private static void CoreAuditSection54A20261225(StubUi ui)
        {
            Section("전수조사 구간54 묶음A E1~E6 (2026-12-25)");
            ui.MultiChooser = null; ui.PayOverride = null;

            // ── E1·E2 — 공격 활성화: 배반 부스트 강제 반응이 제시되고,
            //    그 부스트 카드 자체가 뒷면 조우 카드로 온다(덱 맨 위 카드 아님).
            {
                Game g = S54ARascalGame(ui, Form.Hero);
                Card treachery = g.NewCard("55023"); treachery.Zone = Zone.EncounterDeck;
                Card next = g.NewCard("01103"); next.Zone = Zone.EncounterDeck;
                g.EncounterDeck.Clear(); g.EncounterDiscard.Clear();
                g.EncounterDeck.Add(treachery); g.EncounterDeck.Add(next);
                int promptsBefore = ui.Prompts.Count(p => p.Title == "개구쟁이 로키");
                ui.Chooser = p => p.Title == "개구쟁이 로키" ? 0 : 0;
                g.VillainActivation();
                var rascalPrompts = ui.Prompts.Where(p => p.Title == "개구쟁이 로키").ToList();
                Check(rascalPrompts.Count == promptsBefore + 1,
                    "E1 공격 활성화 뒤 개구쟁이 로키 강제 반응 제시",
                    "프롬프트 " + rascalPrompts.Count);
                Check(rascalPrompts.Count > 0 && !rascalPrompts[rascalPrompts.Count - 1].Cancelable,
                    "E1 강제 반응은 취소 불가");
                Check(g.Active.FacedownEncounters.Contains(treachery) &&
                      !g.EncounterDiscard.Contains(treachery),
                    "E2 뒷면 조우 카드는 해결한 배반 부스트 카드 자체");
                Check(g.EncounterDeck.Contains(next) && !g.Active.FacedownEncounters.Contains(next),
                    "E2 조우 덱 맨 위 다음 카드는 그대로 남음");
            }

            // ── E1·E3 — 암약 활성화: 아무 종류 자원(에너지뿐이어도)으로 소비 가능.
            {
                Game g = S54ARascalGame(ui, Form.AlterEgo);
                Card treachery = g.NewCard("55023"); treachery.Zone = Zone.EncounterDeck;
                g.EncounterDeck.Clear(); g.EncounterDiscard.Clear();
                g.EncounterDeck.Add(treachery);
                g.Hand.Clear();
                Card energy = g.NewCard("54024"); energy.Zone = Zone.Hand;   // [energy][energy] 자원
                g.Hand.Add(energy);
                ChoicePrompt seen = null;
                ui.Chooser = p =>
                {
                    if (p.Title == "개구쟁이 로키") { seen = p; return 1; }
                    return 0;
                };
                g.VillainActivation();
                Check(seen != null && seen.Options.Count == 2 && seen.Options[1].Enabled,
                    "E3 에너지 자원만 있어도 자원 소비 선택지 활성");
                Check(!g.Hand.Contains(energy) && g.Active.FacedownEncounters.Count == 0 &&
                      g.EncounterDiscard.Contains(treachery),
                    "E3 자원 1개 소비로 뒷면 조우 카드를 받지 않음");
            }

            // ── E1 — 배반 부스트가 여러 장이면 장마다 강제 반응. 본문 무효면 없음.
            {
                Game g = S54ARascalGame(ui, Form.Hero);
                var boosts = new List<Card>();
                for (int i = 0; i < 2; i++)
                {
                    Card t = g.NewCard("55023"); t.Zone = Zone.EncounterDiscard;
                    g.EncounterDiscard.Add(t); boosts.Add(t);
                }
                ui.Chooser = p => 0;
                g.W99RascalBoostCheck(boosts);
                Check(boosts.All(t => g.Active.FacedownEncounters.Contains(t)),
                    "E1 배반 부스트 2장이면 강제 반응 2회로 둘 다 뒷면 지급");

                Game g2 = S54ARascalGame(ui, Form.Hero);
                Card t2 = g2.NewCard("55023"); t2.Zone = Zone.EncounterDiscard;
                g2.EncounterDiscard.Add(t2);
                g2.VivianBlankedCards.Add(g2.Villain);
                int before = ui.Prompts.Count(p => p.Title == "개구쟁이 로키");
                g2.W99RascalBoostCheck(new List<Card> { t2 });
                Check(ui.Prompts.Count(p => p.Title == "개구쟁이 로키") == before &&
                      g2.Active.FacedownEncounters.Count == 0,
                    "E1 본문 무효인 개구쟁이 로키는 강제 반응 없음");
            }

            // ── E4 — 오만의 무아경: 부가 음모에서만 위협 2 제거(메인 후보 제외).
            {
                Game g = NewSetup(ui, "enchantress_villain", Difficulty.Normal, "trickster_magic", "spider-man", 54);
                Card pride = S54AAttach(g, g.Identity, "55009b");
                Card side = g.NewCard("55021"); side.Zone = Zone.Play; side.Threat = 2;
                g.SideSchemes.Clear(); g.SideSchemes.Add(side);
                g.Threat = 3;
                ChoicePrompt seen = null;
                ui.Chooser = p => { if (p.Title.Contains("오만의 무아경")) seen = p; return 0; };
                g.W99ForcedAction(pride);
                Check(g.Threat == 4 && side.Threat == 0,
                    "E4 메인 위협 +1, 부가 음모 위협 2 제거",
                    $"메인 {g.Threat} 부가 {side.Threat}");
                Check(seen == null || seen.Options.All(o => o.Tag != g.MainScheme),
                    "E4 선택 후보에 메인 음모 없음");

                // 부가 음모가 없으면 메인에서 대신 제거하지 않는다.
                Game g2 = NewSetup(ui, "enchantress_villain", Difficulty.Normal, "trickster_magic", "spider-man", 54);
                Card pride2 = S54AAttach(g2, g2.Identity, "55009b");
                g2.SideSchemes.Clear();
                g2.Threat = 3;
                ui.Chooser = p => 0;
                g2.W99ForcedAction(pride2);
                Check(g2.Threat == 4, "E4 부가 음모가 없으면 메인 위협은 +1만");

                // 본문 무효면 강제 행동 자체가 없다.
                Game g3 = NewSetup(ui, "enchantress_villain", Difficulty.Normal, "trickster_magic", "spider-man", 54);
                Card pride3 = S54AAttach(g3, g3.Identity, "55009b");
                g3.VivianBlankedCards.Add(pride3);
                g3.Threat = 3;
                g3.W99ForcedAction(pride3);
                Check(!pride3.Exhausted && g3.Threat == 3,
                    "E4 본문 무효인 오만의 무아경은 강제 행동 없음");
            }

            // ── E5 — 유혹(55015): 대상 클릭 기본 공격도 차단. 본문 무효면 공격 가능.
            {
                Game g = NewSetup(ui, "enchantress_villain", Difficulty.Normal, "trickster_magic", "spider-man", 54);
                g.Form = Form.Hero; g.RecalcIdentity();
                g.Identity.Exhausted = false;
                Card seduced = S54AAttach(g, g.Identity, "55015");
                int dmgBefore = g.Villain.Damage;
                ui.Chooser = p => 0;
                g.HeroAttackTarget(g.Villain);
                Check(g.Villain.Damage == dmgBefore && !g.Identity.Exhausted,
                    "E5 유혹 장착 중 대상 클릭 기본 공격 차단");

                g.VivianBlankedCards.Add(seduced);
                g.HeroAttackTarget(g.Villain);
                Check(g.Villain.Damage > dmgBefore && g.Identity.Exhausted,
                    "E5 본문 무효인 유혹은 기본 공격을 막지 않음");
            }

            // ── E6 — 전문가 셋업: 강렬한 집중 장착 직후 아바타 체력 17.
            {
                Game g = NewSetup(ui, "god_of_lies", Difficulty.Expert, "trickster_magic", "spider-man", 54);
                Check(g.Villain.Attachments.Any(a => a.Def.Code == "55034a"),
                    "E6 전문가 셋업에서 강렬한 집중 장착");
                // 잔존 근사 11 — 집중 +2는 MaxHp 게터 동적 보정이라 유효 최대치는
                // 17이고, W99AvatarMaxHp()는 세터에 넣는 기본값 15를 돌려준다
                // (17을 넣으면 게터가 +2를 또 더해 19가 된다).
                Check(g.Villain.MaxHp == 17 && g.W99AvatarMaxHp() == 15,
                    "E6 전문가 아바타 최대 체력 15+2=17(기본값 15)", "MaxHp=" + g.Villain.MaxHp);
                Check(g.W99IsSteady(g.Villain), "E6 집중 장착 아바타는 침착");

                Game g2 = NewSetup(ui, "god_of_lies", Difficulty.Normal, "trickster_magic", "spider-man", 54);
                Check(g2.Villain.MaxHp == 15, "E6 표준 셋업 아바타 최대 체력 15");
            }

            // ── E6 부수 — 집중 공개 덱 버리기: 버리는 도중 덱이 비면 멈춘다.
            {
                Game g = NewSetup(ui, "god_of_lies", Difficulty.Normal, "trickster_magic", "spider-man", 54);
                ui.Chooser = p => 0;
                g.EncounterDeck.Clear(); g.EncounterDiscard.Clear();
                Card encTop = g.NewCard("01103"); encTop.Zone = Zone.EncounterDeck;
                g.EncounterDeck.Add(encTop);
                for (int i = 0; i < 3; i++)
                {
                    Card d = g.NewCard("01103"); d.Zone = Zone.EncounterDiscard;
                    g.EncounterDiscard.Add(d);
                }
                g.Deck.Clear(); g.Discard.Clear();
                for (int i = 0; i < 2; i++)
                {
                    Card d = g.NewCard("01088"); d.Zone = Zone.Deck; g.Deck.Add(d);
                }
                for (int i = 0; i < 3; i++)
                {
                    Card d = g.NewCard("01088"); d.Zone = Zone.Discard; g.Discard.Add(d);
                }
                g.W99AttachFocus(true);   // 조우 2장·플레이어 5장 버리기 시도
                Check(g.Villain.MaxHp == 17, "E6 표준 뒤집기 장착도 체력 17");
                // 조우 4장 = 재셔플된 덱 3장 + 플레이어 덱 재셔플로 지급된 뒷면 1장.
                // 옛 경로였다면 재셔플 뒤 1장을 더 버려 버린 더미에 1장이 남는다.
                Check(g.EncounterDeck.Count == 3 && g.EncounterDiscard.Count == 0 &&
                      g.Active.FacedownEncounters.Count == 1,
                    "E6 조우 덱 버리기는 1장에서 멈추고 재셔플 뒤 더 버리지 않음",
                    $"덱 {g.EncounterDeck.Count} 버린더미 {g.EncounterDiscard.Count} 뒷면 {g.Active.FacedownEncounters.Count}");
                Check(g.Deck.Count == 5 && g.Discard.Count == 0,
                    "E6 플레이어 덱 버리기는 2장에서 멈추고 재셔플 뒤 더 버리지 않음",
                    $"덱 {g.Deck.Count} 버린더미 {g.Discard.Count}");
            }
        }
    }
}
