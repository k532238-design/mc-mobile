using System;
using System.Collections.Generic;
using System.Linq;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>
    /// 전수조사 구간 16 일부 킵 수정(2026-12-24) 회귀 테스트.
    /// P3 지불 취소 제3선택지 낙하(16145·16146·16147) · P4 치료·준비 창 생략
    /// (16128·16127·16170) · P5 복종의 물약·독 2인 상대 턴 해제 · P6 독 턴 시작
    /// 처리 시점 · P12 위기 후보 필터(16155·16164·16173·16175) ·
    /// P14 도둑의 명예 탐색 상한 제거·덱 버리기 멈춤 통일 ·
    /// P15 강제 버리기 취소 불가(16154·16178b) · 번역·데이터 표.
    /// </summary>
    public static partial class Program
    {
        private static void CoreAuditSection16BKeep20261224(StubUi ui)
        {
            Section("전수조사 구간16 일부(P3·P4·P5·P6·P12·P14·P15·번역) 킵 (2026-12-24)");
            ui.MultiChooser = null; ui.PayOverride = null;
            ui.Chooser = p => { for (int i = 0; i < p.Options.Count; i++) if (p.Options[i].Enabled) return i; return 0; };

            // ── P3 — 지불 취소 시 선택 다시 묻기 (16145·16146·16147)
            foreach (var tc in new[]
            {
                new { Code = "16145", Res = "01090" },   // 육체
                new { Code = "16146", Res = "01089" },   // 정신
                new { Code = "16147", Res = "01088" },   // 에너지
            })
            {
                Game g = GmwGame(ui, "drang", "groot");
                g.Form = Form.Hero;
                foreach (Card c in g.Hand.ToList()) g.DiscardFromHand(c);
                for (int i = 0; i < 2; i++)
                {
                    Card r = g.NewCard(tc.Res); r.Zone = Zone.Hand; g.Hand.Add(r);
                }
                int handBefore = g.Hand.Count;
                int dmgBefore = g.Identity.Damage;
                int asks = 0, pays = 0;
                ui.Chooser = p => { asks++; return asks == 1 ? 1 : 0; };   // 지불 → (취소) → 밀라노
                ui.PayOverride = r => { pays++; return pays == 1 ? new PaymentResult { Cancelled = true } : null; };
                g.ResolveEncounter(g.NewCard(tc.Code));
                ui.PayOverride = null;
                Check(asks == 2 && g.GmwMilano != null && g.GmwMilano.Exhausted
                      && !g.Identity.Stunned && g.Identity.Damage == dmgBefore && g.Hand.Count == handBefore,
                    "P3 " + tc.Code + " — 지불 취소 시 다시 묻고 제3선택지로 안 떨어짐",
                    "asks=" + asks + " hand=" + handBefore + "→" + g.Hand.Count);
            }

            // ── P4 — 피해 0·준비 상태여도 치료·준비 창 제시
            {
                Game g = GmwGame(ui, "drang", "groot");
                g.Identity.Damage = 0;
                bool offered = false;
                ui.Chooser = p => { if (p.Title == "마법 찻주전자") offered = true; return 0; };
                MarvelChampionsPC.Engine.Cards.CardSystem.TrySideSchemeDefeat(g, g.NewCard("16128"));
                Check(offered, "P4 16128 마법 찻주전자 — 피해 0이어도 치료 창 제시");
            }
            {
                Game g = GmwGame(ui, "drang", "groot");
                g.Identity.Exhausted = false;
                bool offered = false;
                ui.Chooser = p => { if (p.Title == "후자다르 군주의 알") offered = true; return 0; };
                MarvelChampionsPC.Engine.Cards.CardSystem.TrySideSchemeDefeat(g, g.NewCard("16127"));
                Check(offered && !g.Identity.Exhausted, "P4 16127 후자다르 군주의 알 — 이미 준비여도 준비 창 제시");
            }
            {
                Game g = GmwGame(ui, "drang", "groot");
                g.Form = Form.Hero;
                g.Identity.Damage = 0;
                PutPlay(g, "16170");
                Card hold = g.Play.First(c => c.Def.Code == "16170");
                bool offered = false;
                ui.Chooser = p => { if (p.Title.StartsWith("화물칸")) offered = true; return p.Cancelable ? -1 : 0; };
                // 화물칸 대상 선택은 취소하면 발동 롤백이라, 그 창에서는 첫 후보를 고른다.
                ui.Chooser = p => { if (p.Title.StartsWith("화물칸")) { offered = true; return 0; } return p.Cancelable ? -1 : 0; };
                g.ActivateCard(hold);
                Check(offered && hold.Exhausted, "P4 16170 화물칸 — 피해 0이어도 치료 대상 창 제시");
            }

            // ── P5 — 복종의 물약·독: 상대 턴에 다른 플레이어가 해제
            {
                Game g = NewDuo(ui, "drang", Difficulty.Normal, null, "groot", "rocket");
                BothHeroes(g);
                Card potion = g.NewCard("16123");
                potion.Zone = Zone.Play; potion.Host = g.Players[0].Identity;
                g.Players[0].Identity.Attachments.Add(potion);
                g.ActiveIndex = 1;   // 로켓 턴 — 그루트에게 붙은 물약을 로켓이 해제
                foreach (Card c in g.Players[1].Hand.ToList()) { g.Players[1].Hand.Remove(c); }
                Card mental = g.NewCard("01089"); mental.Zone = Zone.Hand; mental.Owner = g.Players[1];
                g.Players[1].Hand.Add(mental);
                int d1 = g.Players[0].Identity.Damage, d2 = g.Players[1].Identity.Damage;
                bool can = g.CanActivate(potion) && g.IsAnyPlayerRemovableAttachment(potion);
                ui.Chooser = p => p.Cancelable ? -1 : 0;
                g.ActivateAttachment(potion);
                Check(can && !g.Players[0].Identity.Attachments.Contains(potion)
                      && g.Players[1].Identity.Damage == d2 + 1 && g.Players[0].Identity.Damage == d1,
                    "P5 16123 복종의 물약 — 상대 턴 해제, 피해는 해제하는 쪽이 받음",
                    "p1 " + d1 + "→" + g.Players[0].Identity.Damage + " p2 " + d2 + "→" + g.Players[1].Identity.Damage);
            }
            {
                Game g = NewDuo(ui, "drang", Difficulty.Normal, null, "groot", "rocket");
                BothHeroes(g);
                Card poison = g.NewCard("16125");
                poison.Zone = Zone.Play; poison.Host = g.Players[0].Identity;
                g.Players[0].Identity.Attachments.Add(poison);
                g.ActiveIndex = 1;
                foreach (Card c in g.Players[1].Hand.ToList()) { g.Players[1].Hand.Remove(c); }
                foreach (string code in new[] { "01088", "01089", "01090" })
                {
                    Card r = g.NewCard(code); r.Zone = Zone.Hand; r.Owner = g.Players[1];
                    g.Players[1].Hand.Add(r);
                }
                bool can = g.CanActivate(poison) && g.IsAnyPlayerRemovableAttachment(poison);
                ui.Chooser = p => p.Cancelable ? -1 : 0;
                g.ActivateAttachment(poison);
                Check(can && !g.Players[0].Identity.Attachments.Contains(poison),
                    "P5 16125 독 — 상대 턴에 서로 다른 종류 3개로 해제");
            }

            // ── P6 — 독은 각자 턴 시작에 처리 (빌런 페이즈 끝 일괄 아님)
            {
                Game g = NewDuo(ui);
                g.Threat = 0;
                var poisons = new Card[2];
                for (int i = 0; i < 2; i++)
                {
                    poisons[i] = g.NewCard("16125");
                    poisons[i].Zone = Zone.Play; poisons[i].Host = g.Players[i].Identity;
                    g.Players[i].Identity.Attachments.Add(poisons[i]);
                }
                ui.Chooser = DefaultDuoChoice;
                g.EndPlayerPhase();   // P1 턴 종료 → P2 턴 시작: P2 독만
                Check(poisons[0].Counters == 0 && poisons[1].Counters == 1,
                    "P6 독 — P2 턴 시작에 P2 독만 처리",
                    poisons[0].Counters + "/" + poisons[1].Counters);
                g.EndPlayerPhase();   // P2 턴 종료 → 빌런 페이즈 → 라운드2 선 플레이어 P2 턴 시작
                Check(poisons[0].Counters == 0 && poisons[1].Counters == 2,
                    "P6 독 — 빌런 페이즈 끝 일괄 처리 없음, 첫 턴 플레이어만",
                    poisons[0].Counters + "/" + poisons[1].Counters);
                g.EndPlayerPhase();   // P2 턴 종료 → P1 턴 시작: P1 독
                Check(poisons[0].Counters == 1 && poisons[1].Counters == 2,
                    "P6 독 — P1 턴 시작에 P1 독 처리",
                    poisons[0].Counters + "/" + poisons[1].Counters);
            }

            // ── P12 — 위기 중 메인 음모 후보·직접 제거 제외
            {
                Game g = GmwGame(ui, "drang", "groot");
                g.Form = Form.Hero;
                g.Threat = 5;
                Card crisis = g.NewCard("01108");   // 군중 통제 — 위기
                g.PutSideScheme(crisis, "테스트");
                crisis.Threat = 5;   // 밀라노 조종 중이라 제거량 3
                PutPlay(g, "16173");
                Card screen = g.Play.First(c => c.Def.Code == "16173");
                bool mainOffered = false;
                ui.Chooser = p =>
                {
                    if (p.Mode == ChoiceMode.TargetScheme)
                    {
                        mainOffered = p.Options.Any(o => (o.Tag as Card) == g.MainScheme);
                        for (int i = 0; i < p.Options.Count; i++)
                            if ((p.Options[i].Tag as Card) == crisis) return i;
                    }
                    return p.Cancelable ? -1 : 0;
                };
                g.ActivateCard(screen);
                Check(g.CrisisInPlay && !mainOffered && g.Threat == 5 && crisis.Threat == 2,
                    "P12 16173 조준 화면 — 위기 중 메인 음모 후보 제외",
                    "threat=" + g.Threat + " crisis=" + crisis.Threat);
            }
            {
                Game g = GmwGame(ui, "drang", "groot");
                g.Form = Form.Hero;
                g.Threat = 5;
                Card crisis = g.NewCard("01108");
                g.PutSideScheme(crisis, "테스트");
                crisis.Threat = 3;
                g.AddStatus(g.Identity, Status.Stunned, "기절");
                Card card = GiveCard(g, "16155");
                bool mainOffered = false;
                ui.Chooser = p =>
                {
                    if (p.Mode == ChoiceMode.TargetScheme)
                    {
                        mainOffered = p.Options.Any(o => (o.Tag as Card) == g.MainScheme);
                        for (int i = 0; i < p.Options.Count; i++)
                            if ((p.Options[i].Tag as Card) == crisis) return i;
                        return 0;
                    }
                    if (p.Title == "창의적 해결책")
                        for (int i = 0; i < p.Options.Count; i++)
                            if (p.Options[i].Label.Contains("기절")) return i;
                    return 0;
                };
                g.PlayCard(card);
                Check(!mainOffered && g.Threat == 5 && crisis.Threat == 0,
                    "P12 16155 창의적 해결책(기절 분기) — 위기 중 메인 음모 후보 제외",
                    "threat=" + g.Threat + " crisis=" + crisis.Threat);
            }
            {
                Game g = GmwGame(ui, "drang", "groot");
                g.Form = Form.Hero;
                g.Threat = 5;
                Card crisis = g.NewCard("01108");
                g.PutSideScheme(crisis, "테스트");
                crisis.Threat = 3;
                PutPlay(g, "16164");
                Card thrusters = g.Play.First(c => c.Def.Code == "16164");
                ui.Chooser = p => p.Cancelable ? -1 : 0;
                g.ActivateCard(thrusters);
                Check(g.Threat == 5 && crisis.Threat == 2,
                    "P12 16164 초추진 장치 — 위기 중 메인만 건너뛰고 부가 음모 제거",
                    "threat=" + g.Threat + " crisis=" + crisis.Threat);
            }
            {
                Game g = GmwGame(ui, "drang", "groot");
                g.Form = Form.Hero;
                g.Threat = 5;
                Card crisis = g.NewCard("01108");
                g.PutSideScheme(crisis, "테스트");
                crisis.Threat = 3;
                int vdmg = g.Villain.Damage;
                Card card = GiveCard(g, "16175");
                ui.Chooser = p => p.Cancelable ? -1 : 0;
                g.PlayCard(card);
                Check(g.Villain.Damage == vdmg + 5 && g.Threat == 5,
                    "P12 16175 해방된 힘 — 위기 중 메인 위협 제거만 건너뜀",
                    "villain " + vdmg + "→" + g.Villain.Damage + " threat=" + g.Threat);
            }

            // ── P14 — 도둑의 명예: 탐색 상한 없음 + 덱 버리기 멈춤 통일
            {
                Game g = GmwGame(ui, "drang", "groot");
                g.EncounterDeck.Clear(); g.EncounterDiscard.Clear();
                Card shocker = g.NewCard("01103"); shocker.Zone = Zone.EncounterDeck;
                g.EncounterDeck.Add(shocker);
                for (int i = 0; i < 45; i++)
                {
                    Card c = g.NewCard("01098"); c.Zone = Zone.EncounterDeck;
                    g.EncounterDeck.Insert(0, c);
                }
                ui.Chooser = p => p.Cancelable ? -1 : 0;
                g.ResolveEncounter(g.NewCard("16141"));
                Check(g.Minions.Contains(shocker) && shocker.Tough,
                    "P14 16141 도둑의 명예 — 46장째 범죄자 하수인도 찾음(상한 없음)");
            }
            {
                Game g = GmwGame(ui, "drang", "groot");
                g.EncounterDeck.Clear(); g.EncounterDiscard.Clear();
                for (int i = 0; i < 3; i++)
                {
                    Card c = g.NewCard("01098"); c.Zone = Zone.EncounterDeck;
                    g.EncounterDeck.Add(c);
                }
                Card shocker = g.NewCard("01103"); shocker.Zone = Zone.EncounterDiscard;
                g.EncounterDiscard.Add(shocker);
                int accel = g.MainAccel;
                ui.Chooser = p => p.Cancelable ? -1 : 0;
                g.ResolveEncounter(g.NewCard("16141"));
                Check(!g.Minions.Contains(shocker) && g.EncounterDeck.Contains(shocker)
                      && g.MainAccel == accel + 1,
                    "P14 16141 도둑의 명예 — 덱이 비면 멈추고 재섞기+가속, 이어서 안 뒤짐",
                    "accel " + accel + "→" + g.MainAccel);
            }

            // ── P15 — 강제 버리기 취소 불가
            {
                Game g = GmwGame(ui, "drang", "groot");
                g.Form = Form.Hero;
                Card card = GiveCard(g, "16154");
                int handBefore = g.Hand.Count;
                bool discardCancelable = true;
                ui.Chooser = p =>
                {
                    if (p.Title.Contains("버릴 카드")) { discardCancelable = p.Cancelable; return -1; }
                    return 0;
                };
                g.PlayCard(card);
                // 플레이(-1) + 뽑기1 + may 뽑기1 - 버리기1 = 손패 장수 동일.
                // 버리기를 건너뛰면 +1장이 남는다.
                Check(!discardCancelable && g.Hand.Count == handBefore,
                    "P15 16154 승산 계산 — 강제 버리기 취소 불가",
                    "hand " + handBefore + "→" + g.Hand.Count);
            }
            {
                Game g = GmwGame(ui, "drang", "groot");
                int handBefore = g.Hand.Count;
                bool discardCancelable = true;
                ui.Chooser = p =>
                {
                    if (p.Title.Contains("버릴 카드")) { discardCancelable = p.Cancelable; return -1; }
                    return p.Cancelable ? -1 : 0;
                };
                MarvelChampionsPC.Engine.Cards.CardSystem.TrySideSchemeDefeat(g, g.NewCard("16178b"));
                Check(!discardCancelable && g.Hand.Count == handBefore - 1,
                    "P15 16178b 바둔의 맹공(전문가) — 강제 버리기 취소 불가",
                    "hand " + handBefore + "→" + g.Hand.Count);
            }

            // ── 번역·데이터 표
            {
                var all = CardDatabase.All;
                Check(!all["16174"].Text.Contains("카드 1장"), "번역 16174 대전략 — 카드 1장 오역 삭제");
                Check(all["16124"].Text.Contains("같은 종류의 자원 2개")
                      && all["16124"].TextEn.Contains("2 resources of the same type"),
                    "번역 16124 비욘더의 블레이저 — 같은 종류 복원");
                Check(!all["16159"].TextEn.Contains("encounter deck?"), "데이터 16159 — 물음표 오타 수정");
                Check(all["16125"].TextEn.Contains("then take 1 damage"), "데이터 16125 — then 오타 수정");
                Check(all["16135"].BoostText.StartsWith("사이오닉 유령"), "번역 16135 — boostText 이름 통일");
                Check(all["16154"].Text.Contains("뽑을 수 있으며"), "번역 16154 — may 복원");
                Check(new[] { "16178b", "16179b", "16180b", "16181b", "16182b" }
                        .All(code => all[code].TextEn.StartsWith("<b>Expert Mode Only.</b>\nHinder 4")),
                    "데이터 전문가 챌린지 5장 — 영문 줄바꿈");
                Check(all["16144"].TextEn.StartsWith("Hinder 3[per_hero]. <i>"), "데이터 16144 — 마침표 위치");
            }

            ui.Chooser = p => 0;
            ui.PayOverride = null;
        }
    }
}
