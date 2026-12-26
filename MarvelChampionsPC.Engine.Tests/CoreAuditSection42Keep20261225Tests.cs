using System;
using System.Collections.Generic;
using System.Linq;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.EngineTests
{
    public static partial class Program
    {
        private static Card S42Hand(Game g, PlayerState owner, string code)
        {
            Card c = g.NewCard(code);
            c.Zone = Zone.Hand;
            c.Owner = owner;
            owner.Hand.Add(c);
            return c;
        }

        private static Card S42Play(Game g, PlayerState owner, string code)
        {
            Card c = g.NewCard(code);
            c.Zone = Zone.Play;
            c.Owner = owner;
            if (c.Def.Kind == CardType.Ally) c.MaxHp = Math.Max(1, c.Def.Hp);
            owner.Play.Add(c);
            return c;
        }

        private static Card S42Attach(Game g, Card host, string code, PlayerState owner = null)
        {
            Card c = g.NewCard(code);
            c.Zone = Zone.Play;
            c.Host = host;
            c.Owner = owner ?? g.Active;
            host.Attachments.Add(c);
            return c;
        }

        private static Card S42Minion(Game g, string code)
        {
            Card c = g.NewCard(code);
            c.Zone = Zone.Play;
            c.MaxHp = Math.Max(1, c.Def.Hp);
            c.EngagedWith = g.Active;
            g.Minions.Add(c);
            return c;
        }

        private static Game S42Duo(StubUi ui)
        {
            var g = new Game(ui, 42);
            g.NewGame(new GameSetup("rhino", Difficulty.Normal, "bomb_scare", "deadpool")
                { PlayerCount = 2, HeroKey2 = "captain-marvel" });
            foreach (PlayerState p in g.Players)
            {
                p.Form = Form.Hero;
                p.Identity.Exhausted = false;
            }
            g.ActiveIndex = 0;
            g.RecalcIdentity();
            return g;
        }

        private static void S42FillResources(Game g, PlayerState owner, int count)
        {
            while (owner.Hand.Count < count && owner.Deck.Count > 0)
            {
                Card c = owner.Deck[0];
                owner.Deck.RemoveAt(0);
                c.Zone = Zone.Hand;
                c.Owner = owner;
                owner.Hand.Add(c);
            }
        }

        private static void CoreAuditSection42Keep20261225(StubUi ui)
        {
            Section("전수조사 구간42 확정·판단·근사 킵 (2026-12-25)");
            ui.MultiChooser = null; ui.PayOverride = null; ui.Chooser = p => 0;

            // E1 '풀' 점검 위기 무시 / E13 무서운 짓 플레이어 부가 음모 / E9 피해 선택 범위
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "deadpool", 42);
                g.Form = Form.Hero; g.RecalcIdentity();
                Card living = g.NewCard("44024");
                living.Zone = Zone.Play; living.Owner = g.Active; living.Threat = 10;
                g.SideSchemes.Add(living);
                g.Threat = 5;
                ui.Chooser = p =>
                {
                    int i = p.Options.FindIndex(o => ReferenceEquals(o.Tag, g.MainScheme));
                    return i >= 0 ? i : 0;
                };
                g.W74PoolInspection();
                Check(g.Threat == 0, "E1 '풀' 점검은 위기 있어도 메인 위협 5 제거", g.Threat.ToString());

                Card deeds = g.NewCard("44039");
                deeds.Zone = Zone.Play; deeds.Threat = 0;
                g.SideSchemes.Add(deeds);
                g.W74DreadfulDeeds(deeds);
                Check(deeds.Threat == 2, "E13 위험하게 살아라만 조종해도 무서운 짓 위협 +2", deeds.Threat.ToString());

                g.Identity.MaxHp = 12; g.Identity.Damage = 0;
                int optionCount = -1;
                ui.Chooser = p =>
                {
                    if (p.Title == "최대한의 노력") { optionCount = p.Options.Count; return -1; }
                    return 0;
                };
                g.W74TradeLife(false);
                Check(optionCount == 12, "E9 남은 체력 12면 피해 선택지 12개", optionCount.ToString());
                ui.Chooser = p => 0;
            }

            // E2 긁힌 것도 아님 지연 부스트 최종 피해 방지
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "deadpool", 42);
                g.Form = Form.Hero; g.RecalcIdentity();
                Card living = g.NewCard("44024");
                living.Zone = Zone.Play; living.Owner = g.Active; living.Threat = 3;
                g.SideSchemes.Add(living);
                S42Hand(g, g.Active, "44017");
                S42FillResources(g, g.Active, 6);
                Card boost = g.NewCard("01119"); // 부스트 3, ★ 없음
                boost.Zone = Zone.EncounterDeck;
                g.EncounterDeck.Insert(0, boost);
                Check(g.W74IconCount == 4, "E2 위험하게 살아라 아이콘 4개", g.W74IconCount.ToString());
                g.DeferAttackBoost(g.Villain, 1, () => g.DrawBoostCards(1, "테스트", BoostKind.Attack, 1));
                ui.Chooser = p => p.Options.FindIndex(o => o.Label.Contains("긁힌 것도 아님"));
                int amount = g.OfferAttackInterrupts(1, g.Villain);
                bool overkill = false;
                g.RevealPendingAttackBoost(ref amount, ref overkill, g.Villain);
                Check(amount == 1, "E2 기본2+부스트3 중 아이콘4만큼 방지해 최종1", amount + " boostIcons=" + g.BoostIcons + " cards=" + string.Join(",", g.BoostCards.Select(c => c.Def.Code + ":" + c.Def.Boost)));
                ui.Chooser = p => 0;
            }

            // E3 내 앞에 서! 종류 제한·동료 방어 드로우
            {
                Game g = S42Duo(ui);
                S42Hand(g, g.Players[0], "44047");
                S42FillResources(g, g.Players[0], 7);
                Card minion = S42Minion(g, "01101");
                int prompts0 = ui.Prompts.Count;
                bool suppressed = g.W74OfferRevealCancel(minion);
                Check(!suppressed && !ui.Prompts.Skip(prompts0).Any(p => p.Title == "내 앞에 서!"),
                    "E3 내 앞에 서!는 하수인 공개에 제시되지 않음");

                Card ally = S42Play(g, g.Players[0], "44045");
                ally.MaxHp = 10;
                int deck0 = g.Players[0].Deck.Count;
                ui.Chooser = p =>
                {
                    if (p.Title == "내 앞에 서!") return 0;
                    if (p.Title == "방어 선택")
                    {
                        int i = p.Options.FindIndex(o => o.Label.Contains(ally.Name) || o.Label.Contains("동료"));
                        return i >= 0 ? i : 0;
                    }
                    if (p.Title.Contains("방어할 동료")) return 0;
                    return -1;
                };
                Card treachery = g.NewCard("01104");
                suppressed = g.W74OfferRevealCancel(treachery);
                Check(suppressed && g.Players[0].Deck.Count == deck0 - 1,
                    "E3 동료가 방어하면 내 앞에 서! 소유자 1장 뽑음",
                    suppressed + " deck " + deck0 + "->" + g.Players[0].Deck.Count + " defender=" +
                    (g.LastDefendingCharacter != null ? g.LastDefendingCharacter.Name : "-"));
                ui.Chooser = p => 0;
            }

            // E4 타불라 라사 중 메타 지식 / E11 다른 플레이어 메타 지식 / E12 다른 플레이어 네가소닉
            {
                Game g = S42Duo(ui);
                S42Attach(g, g.Players[0].Identity, "44035", g.Players[0]);
                S42Hand(g, g.Players[0], "44005");
                S42FillResources(g, g.Players[0], 7);
                ui.Chooser = p => p.Title == "메타 지식" ? 0 : -1;
                Check(g.W74OfferRevealCancel(g.NewCard("01104")),
                    "E4 타불라 라사 장착 중에도 메타 지식 제시·사용");
            }
            {
                Game g = S42Duo(ui);
                S42Hand(g, g.Players[1], "44005");
                S42FillResources(g, g.Players[1], 7);
                ui.Chooser = p => p.Title == "메타 지식" ? 0 : -1;
                Check(g.W74OfferRevealCancel(g.NewCard("01104")),
                    "E11 다른 플레이어 손패 메타 지식 제시·사용");
            }
            {
                Game g = S42Duo(ui);
                Card ntw = S42Play(g, g.Players[1], "44044");
                ui.Chooser = p => p.Title == "네가소닉 틴에이지 워헤드" ? 0 : -1;
                bool suppressed = g.W74OfferRevealCancel(g.NewCard("01104"));
                Check(suppressed && ntw.Damage == 2,
                    "E12 다른 플레이어 네가소닉 제시·자체 피해2", suppressed + "/" + ntw.Damage);
            }
            ui.Chooser = p => 0;

            // E5 재생 방지 광선: 빌런 장착 공격 본문 무효 + 아이덴티티 장착 공격력
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "deadpool", 42);
                g.Form = Form.Hero; g.RecalcIdentity();
                int atk0 = g.HeroAtk;
                Card identityGun = S42Attach(g, g.Identity, "44040");
                g.RecalcIdentity();
                Check(g.HeroAtk == atk0 + 1, "E5 아이덴티티 장착 재생 방지 광선 공격 +1",
                    g.HeroAtk + "/" + atk0);
                g.Identity.Attachments.Remove(identityGun);
                S42Attach(g, g.Villain, "44040");
                g.Identity.Damage = g.Identity.MaxHp - 1;
                ui.Chooser = p =>
                {
                    if (p.Title == "방어 선택")
                    {
                        int i = p.Options.FindIndex(o => o.Label.Contains("그냥") || o.Label.Contains("맞"));
                        return i >= 0 ? i : 0;
                    }
                    return -1;
                };
                g.AttackPlayer(3, false, false, "라이노", true, g.Villain);
                Check(g.GameEnded && !g.PlayerWon,
                    "E5 재생 방지 광선 공격에서는 데드풀 패배 대체가 발동하지 않음",
                    "ended=" + g.GameEnded + " won=" + g.PlayerWon + " form=" + g.Form + " dmg=" + g.Identity.Damage);
                ui.Chooser = p => 0;
            }

            // E6 동료 없는 '풀'화 / P7 '풀'화 동료 격파 소유자 버린 더미
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "deadpool", 42);
                foreach (Card ally in g.Play.Where(c => c.Def.Kind == CardType.Ally).ToList()) g.Play.Remove(ally);
                Card poolized = g.NewCard("44041");
                int surge0 = g.Active.FacedownEncounters.Count;
                Check(g.W74AttachPoolIzed(poolized) && g.EncounterDiscard.Contains(poolized) &&
                      !g.Villain.Attachments.Contains(poolized) && g.Active.FacedownEncounters.Count == surge0 + 1,
                    "E6 동료 없으면 '풀'화 쇄도 후 버려지고 빌런에게 붙지 않음",
                    "surge " + surge0 + "->" + g.Active.FacedownEncounters.Count);
            }
            {
                Game g = S42Duo(ui);
                Card ally = S42Play(g, g.Players[1], "44045");
                Card poolized = g.NewCard("44041");
                Check(g.W74AttachPoolIzed(poolized) && ally.AsMinion, "P7 '풀'화 동료 하수인 전환");
                ally.Damage = ally.MaxHp;
                g.DefeatMinion(ally);
                Check(g.Players[1].Discard.Contains(ally),
                    "P7 '풀'화된 동료 격파 시 소유자 버린 더미로 돌아감");
            }

            // E7 함선 진입 키워드·밥 반응 1회 / E8 빈틈없는 무장 목록 제한
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "deadpool", 42);
                g.Form = Form.Hero; g.RecalcIdentity();
                g.Phase = Phase.Player;
                Card ship = S42Play(g, g.Active, "44049");
                g.Hand.Clear();
                Card panda = S42Hand(g, g.Active, "44045");
                g.W74CorpsShip(ship);
                Check(g.Play.Contains(panda) && panda.Tough, "E7 함선으로 꺼낸 판다풀 강인함", "phase=" + g.Phase + " shipExh=" + ship.Exhausted + " pandaZone=" + panda.Zone + " inPlay=" + g.Play.Contains(panda) + " tough=" + panda.Tough + " toughOnEntry=" + panda.Def.ToughOnEntry + " hand=" + string.Join(",", g.Hand.Select(c => c.Def.Code)));

                ship.Exhausted = false;
                g.Hand.Clear();
                Card bob = S42Hand(g, g.Active, "44043");
                int prompts0 = ui.Prompts.Count;
                ui.Chooser = p => p.Title == "밥, 하이드라의 요원" ? -1 : 0;
                g.W74CorpsShip(ship);
                Check(ui.Prompts.Skip(prompts0).Count(p => p.Title == "밥, 하이드라의 요원") == 1,
                    "E7 함선으로 꺼낸 밥 등장 반응 1회");
                ui.Chooser = p => 0;
            }
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "deadpool", 42);
                Card armed = S42Play(g, g.Active, "44009");
                List<string> labels = null;
                ui.Chooser = p =>
                {
                    if (p.Title == "빈틈없는 무장" && p.Options.Count > 1)
                    {
                        labels = p.Options.Select(o => o.Label).ToList();
                        return -1;
                    }
                    return 0;
                };
                g.W74AfterArmedPlayed(armed);
                Check(labels != null && labels.Count > 0 &&
                      !labels.Any(l => l.Contains("데드풀의 카타나") || l.Contains("인피니티 건틀렛")),
                    "E8 빈틈없는 무장 목록에 영웅 전용·영속 무기 없음",
                    labels == null ? "no prompt" : labels.Count + " options");
                ui.Chooser = p => 0;
            }

            // E10 입담 좋은 용병 소유자 기준 단계 종료 / A6 반응 창 내부 차단
            {
                Game g = S42Duo(ui);
                Card merc = S42Play(g, g.Players[0], "44032");
                g.ActiveIndex = 1;
                int prompts0 = ui.Prompts.Count;
                ui.Chooser = p => p.Title == "입담 좋은 용병" ? 1 : 0;
                g.W74EndOfPlayerPhase();
                Check(ui.Prompts.Skip(prompts0).Any(p => p.Title == "입담 좋은 용병") &&
                      !g.Players[0].Play.Contains(merc) && g.EncounterDiscard.Contains(merc),
                    "E10 웨이드가 마지막 활성 플레이어가 아니어도 입담 좋은 용병 질문·버림");

                Card merc2 = S42Play(g, g.Players[0], "44032");
                g.ActiveIndex = 0;
                Card other = S42Hand(g, g.Players[1], "44005");
                bool used = false;
                var offer = new ReactionOffer
                {
                    Name = "메타 지식",
                    Label = "사용",
                    Code = "44005",
                    Card = other,
                    Available = () => true,
                    Use = () => { used = true; return true; }
                };
                bool ran = g.RunReactions("테스트", new List<ReactionOffer> { offer });
                Check(!ran && !used, "A6 입담 좋은 용병이 반응 창 내부 다른 플레이어 능력도 막음");
                ui.Chooser = p => 0;
            }

            // P4 기 빨리는 성격 선택지 / A3 쉬는 시간 분 수 치료
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "deadpool", 42);
                g.Identity.Exhausted = true;
                int options = -1;
                ui.Chooser = p => { options = p.Options.Count; return 0; };
                g.W74ExhaustingPersonality();
                Check(options == 1, "P4 소진시킬 아이덴티티 없으면 두 번째 선택지 없음", options.ToString());

                g.Form = Form.AlterEgo; g.Identity.Damage = 5;
                // 잔존 근사 14 — 분 수 선택이 아니라 타이머 창(경과 3분)이다.
                ui.Chooser = p => { p.TimerElapsedSeconds = 180; return 0; };
                g.W74BreakTime();
                Check(g.Identity.Damage == 2, "A3 쉬는 시간 타이머 3분 경과 시 피해3 치료", g.Identity.Damage.ToString());
                ui.Chooser = p => 0;
            }

            // A1 블랙아웃 칸 종류 / A2 틱택토 실제 한 줄 / A4 헤드풀 보복 / A12 끝내주는 폭탄 새 빌런
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "deadpool", 42);
                g.Phase = Phase.Player;
                Card blackout = S42Play(g, g.Active, "44053");
                blackout.BlackoutSlots = (1 << 0) | (1 << 1); // 에너지 두 칸 완료
                blackout.Counters = 2;
                g.Hand.Clear();
                g.SideSchemes.Clear();
                CardDef energyDef = CardDatabase.All.Values.First(d =>
                    d.Kind == CardType.Event && d.Res != null && d.Res.Contains("energy"));
                S42Hand(g, g.Active, energyDef.Code);
                CardDef mentalDef = CardDatabase.All.Values.First(d =>
                    d.Kind == CardType.Event && d.Res != null && d.Res.Contains("mental"));
                S42Hand(g, g.Active, mentalDef.Code);
                g.Threat = 3;
                if (g.MainScheme != null) g.MainScheme.Threat = 3;
                PaymentRequest captured = null;
                ui.PayOverride = r => { captured = r; return new PaymentResult { Cancelled = true }; };
                g.W74Blackout(blackout);
                ui.PayOverride = null;
                Check(captured != null && !captured.Options.Any(o => o.Type == "energy"),
                    "A1 블랙아웃 에너지 칸이 차면 에너지 자원 제시 없음",
                    captured == null ? "no pay phase=" + g.Phase + " threat=" + g.Threat + " hand=" + string.Join(",", g.Hand.Select(c => c.Def.Code + ":" + string.Join("/", c.Def.Res))) + " payOpts=" + string.Join(",", g.BuildPaymentOptions(null).Select(o => o.Type + o.Value)) + " slots=" + blackout.BlackoutSlots + " main=" + (g.MainScheme != null ? g.MainScheme.Name + ":" + g.MainScheme.Threat : "-") : string.Join(",", captured.Options.Select(o => o.Type)));
            }
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "deadpool", 42);
                g.Phase = Phase.Player;
                Card tic = S42Play(g, g.Active, "44057");
                tic.TicTacToeSlots = (1 << 0) | (1 << 1);
                tic.Counters = 2;
                g.Identity.Damage = 3;
                g.Hand.Clear();
                CardDef energyDef = CardDatabase.All.Values.First(d =>
                    d.Kind == CardType.Event && d.Res != null && d.Res.Contains("energy"));
                S42Hand(g, g.Active, energyDef.Code);
                int villain0 = g.Villain.Damage;
                ui.Chooser = p => 0;
                g.W74TicTacToe(tic);
                Check(g.Villain.Damage == villain0 + 3 && g.Discard.Contains(tic),
                    "A2 틱택토 윗줄 완성 시 토큰3 피해·버림",
                    g.Villain.Damage + "/" + villain0);
            }
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "deadpool", 42);
                Card vengeance = g.NewCard("43030");
                vengeance.Zone = Zone.Play; vengeance.Threat = 3;
                g.SideSchemes.Add(vengeance);
                Card headpool = S42Play(g, g.Active, "44014");
                Card minion = S42Minion(g, "01101");
                minion.MaxHp = 10;
                int villain0 = g.Villain.Damage;
                ui.Chooser = p => p.Options.FindIndex(o => ReferenceEquals(o.Tag, g.Villain));
                g.W74HeadpoolAfterAttack(headpool, minion);
                Check(g.Villain.Damage > villain0 && minion.Damage == 1,
                    "A4 헤드풀 피격 적 보복이 공격한 하수인에게 돌아감",
                    "villain " + villain0 + "->" + g.Villain.Damage + " minion=" + minion.Damage);
                ui.Chooser = p => 0;
            }
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "deadpool", 42);
                g.Form = Form.Hero; g.RecalcIdentity();
                Card minion = S42Minion(g, "01101");
                minion.MaxHp = 20;
                g.Villain.Damage = g.Villain.MaxHp - 1;
                ui.Chooser = p => -1;
                g.W74DaBomb();
                Check(g.VillainStage == 1 && g.Villain.Damage >= 1 && minion.Damage >= 1,
                    "A12 끝내주는 폭탄 단계 전환 뒤 새 빌런도 각 적 피해",
                    "stage=" + g.VillainStage + " villain=" + g.Villain.Damage + " minion=" + minion.Damage + " zone=" + minion.Zone + " inMinions=" + g.Minions.Contains(minion) + " icons=" + g.W74IconCount);
                ui.Chooser = p => 0;
            }

            // 강제 반응 취소 불가·덱 버리기 현행 확인
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "deadpool", 42);
                Card only = g.NewCard("01101"); only.Zone = Zone.EncounterDeck;
                g.EncounterDeck.Clear(); g.EncounterDeck.Add(only);
                g.EncounterDiscard.Clear();
                var discarded = g.DiscardTopEncounterCards(3, "테스트");
                Check(discarded.Count == 1, "덱 버리기: 도중 비면 멈춤", discarded.Count.ToString());
            }
        }
    }
}
