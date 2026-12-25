using System;
using System.Collections.Generic;
using System.Linq;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.EngineTests
{
    public static partial class Program
    {
        private static Card S43Hand(Game g, PlayerState owner, string code)
        {
            Card c = g.NewCard(code);
            c.Zone = Zone.Hand;
            c.Owner = owner;
            owner.Hand.Add(c);
            return c;
        }

        private static Card S43Play(Game g, PlayerState owner, string code)
        {
            Card c = g.NewCard(code);
            c.Zone = Zone.Play;
            c.Owner = owner;
            if (c.Def.Kind == CardType.Ally) c.MaxHp = Math.Max(1, c.Def.Hp);
            owner.Play.Add(c);
            return c;
        }

        private static Card S43Attach(Game g, Card host, string code, PlayerState owner = null)
        {
            Card c = g.NewCard(code);
            c.Zone = Zone.Play;
            c.Host = host;
            c.Owner = owner ?? g.Active;
            host.Attachments.Add(c);
            return c;
        }

        private static Card S43Minion(Game g, string code)
        {
            Card c = g.NewCard(code);
            c.Zone = Zone.Play;
            c.MaxHp = Math.Max(1, c.Def.Hp);
            c.EngagedWith = g.Active;
            g.Minions.Add(c);
            return c;
        }

        private static Game S43Duo(StubUi ui)
        {
            var g = new Game(ui, 43);
            g.NewGame(new GameSetup("rhino", Difficulty.Normal, "bomb_scare", "bishop")
                { PlayerCount = 2, HeroKey2 = "magik" });
            foreach (PlayerState p in g.Players)
            {
                p.Form = Form.Hero;
                p.Identity.Exhausted = false;
                p.Hand.Clear();
            }
            g.ActiveIndex = 0;
            g.RecalcIdentity();
            return g;
        }

        private static void S43FillResources(Game g, PlayerState owner, int count)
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

        private static void CoreAuditSection43Keep20261225(StubUi ui)
        {
            Section("전수조사 구간43 확정·판단 킵 (2026-12-25)");
            ui.MultiChooser = null; ui.PayOverride = null; ui.Chooser = p => 0;

            // E1 마법 장벽 지연 부스트 최종 피해 방지
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "magik", 43);
                g.Form = Form.Hero; g.RecalcIdentity();
                g.Hand.Clear();
                S43Hand(g, g.Active, "45040");
                for (int i = 0; i < 3; i++) S43Hand(g, g.Active, "45022");
                Card top = g.NewCard("45036"); // [mental] — 적 피해 없음
                top.Zone = Zone.Deck; top.Owner = g.Active;
                g.Deck.Insert(0, top);
                Card boost = g.NewCard("45028"); // 부스트 2
                boost.Zone = Zone.EncounterDeck;
                g.EncounterDeck.Insert(0, boost);
                g.DeferAttackBoost(g.Villain, 1, () => g.DrawBoostCards(1, "테스트", BoostKind.Attack, 2));
                ui.Chooser = p => p.Options.FindIndex(o => o.Label.Contains("마법 장벽"));
                int amount = g.OfferAttackInterrupts(2, g.Villain);
                bool overkill = false;
                g.RevealPendingAttackBoost(ref amount, ref overkill, g.Villain);
                Check(amount == 1, "E1 공격2+부스트2 중 마법 장벽 3 방지해 최종1",
                    amount + " boostIcons=" + g.BoostIcons);
                ui.Chooser = p => 0;
            }

            // E3 다른 플레이어 공격에 매직 손패 마법 장벽 제시·결제
            {
                Game g = S43Duo(ui);
                PlayerState magik = g.Players[1];
                Card barrier = S43Hand(g, magik, "45040");
                S43FillResources(g, magik, 6);
                Card top = g.NewCard("45036");
                top.Zone = Zone.Deck; top.Owner = magik;
                magik.Deck.Insert(0, top);
                ui.Chooser = p => p.Options.FindIndex(o => o.Label.Contains("마법 장벽"));
                int amount = g.OfferAttackInterrupts(2, g.Villain);
                Check(amount == 0 && !magik.Hand.Contains(barrier) && magik.Discard.Contains(barrier),
                    "E3 타 플레이어 공격에도 마법 장벽 제시·매직이 결제해 방지",
                    "amount=" + amount + " inHand=" + magik.Hand.Contains(barrier));
                ui.Chooser = p => 0;
            }

            // E3 본문 무효 매직은 마법 장벽 미제시
            {
                Game g = S43Duo(ui);
                PlayerState magik = g.Players[1];
                S43Hand(g, magik, "45040");
                S43FillResources(g, magik, 6);
                g.VivianBlankedCards.Add(magik.Identity);
                var offers = g.W82AttackInterruptOffers(new int[] { 2 }, g.Villain);
                Check(!offers.Any(o => o.Code == "45040"),
                    "E3 매직 본문 무효면 마법 장벽 미제시");
                g.VivianBlankedCards.Clear();
            }

            // E2 기본 회복한 플레이어의 사이드킥만 반응
            {
                Game g = S43Duo(ui);
                Card malcolm = S43Play(g, g.Players[0], "45002");
                S43Attach(g, malcolm, "45015", g.Players[0]);
                malcolm.Damage = 2;
                Card colossus = S43Play(g, g.Players[1], "45031");
                S43Attach(g, colossus, "45015", g.Players[1]);
                colossus.Damage = 2;
                int prompts0 = ui.Prompts.Count;
                ui.Chooser = p => 0;
                g.W82AfterBasicRecovery();
                Check(malcolm.Damage == 0 && colossus.Damage == 2 &&
                      ui.Prompts.Skip(prompts0).Count(p => p.Title == "사이드킥") == 1,
                    "E2 P1 기본 회복에 P2 사이드킥은 제시·치료되지 않음",
                    malcolm.Damage + "/" + colossus.Damage);
            }

            // E4 비숍의 소총은 경호를 무시하지 않음 + 본문 무효
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "bishop", 43);
                g.Form = Form.Hero; g.RecalcIdentity();
                g.Hand.Clear();
                for (int i = 0; i < 3; i++) S43Hand(g, g.Active, "45010");
                Card rifle = S43Play(g, g.Active, "45004");
                Card guard = S43Minion(g, "01101");
                guard.MaxHp = 10;
                List<Card> targets = null;
                ui.Chooser = p =>
                {
                    targets = p.Options.Select(o => o.Tag as Card).Where(c => c != null).ToList();
                    int i = p.Options.FindIndex(o => ReferenceEquals(o.Tag, guard));
                    return i >= 0 ? i : 0;
                };
                g.W82BishopRifle(rifle);
                Check(targets != null && !targets.Contains(g.Villain) && targets.Contains(guard) &&
                      guard.Damage == 3 && g.Villain.Damage == 0,
                    "E4 경호 하수인 교전 중 소총 대상에 빌런 없음",
                    "targets=" + (targets == null ? "-" : string.Join(",", targets.Select(c => c.Def.Code))) +
                    " guard=" + guard.Damage + " villain=" + g.Villain.Damage);

                rifle.Exhausted = false;
                g.VivianBlankedCards.Add(rifle);
                int prompts0 = ui.Prompts.Count;
                g.W82BishopRifle(rifle);
                Check(!rifle.Exhausted && ui.Prompts.Count == prompts0,
                    "E4 소총 본문 무효면 발동하지 않음");
                g.VivianBlankedCards.Clear();
                ui.Chooser = p => 0;
            }

            // P1 도움 결제의 자원 카드는 "you paid"가 아님
            {
                Game g = S43Duo(ui);
                Card res = g.NewCard("45022");
                var own = new PaymentResult();
                own.Used.Add(new ResourceOption { Card = res, Source = "hand" });
                var help = new PaymentResult();
                help.Used.Add(new ResourceOption
                    { Card = res, Source = "help", HelpFrom = g.Players[1], HelpFromIndex = 1 });
                Check(Game.W82PaidWithResourceCard(own) && !Game.W82PaidWithResourceCard(help),
                    "P1 자기 자원 카드만 충격 폭발·지휘 권한 조건 충족");
            }

            // P2 find는 플레이 영역의 림보도 찾아 뒷면 장착, 격파 시 복귀
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "magik", 43);
                Card limbo = S43Play(g, g.Active, "45032");
                Card scheme = g.NewCard("45055");
                scheme.Zone = Zone.Play; scheme.Threat = 3;
                g.SideSchemes.Add(scheme);
                g.W82RulerOfLimboRevealed();
                Check(scheme.Attachments.Contains(limbo) && limbo.FaceDown && !g.Play.Contains(limbo),
                    "P2 이미 플레이 중인 림보도 find로 뒷면 장착");
                g.W82RulerOfLimboDefeated(scheme);
                Check(g.Play.Contains(limbo) && !limbo.FaceDown,
                    "P2 음모 격파 시 림보 소유자 플레이로 복귀");
            }

            // P3 리전 만능 아이콘 단독은 추가 효과 없음
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "bishop", 43);
                g.Form = Form.Hero; g.RecalcIdentity();
                Card legion = S43Play(g, g.Active, "45020");
                legion.Damage = 2;
                g.Threat = 3;
                Card top = g.NewCard("45019"); // [wild] 단독
                top.Zone = Zone.Deck; top.Owner = g.Active;
                g.Deck.Insert(0, top);
                int villain0 = g.Villain.Damage;
                ui.Chooser = p => 0;
                g.W82AfterAllyBasicPower(legion);
                Check(g.Villain.Damage == villain0 && g.Threat == 3 && legion.Damage == 2 &&
                      g.Discard.Contains(top),
                    "P3 리전은 만능 인쇄 아이콘만으로 피해·위협·치료 없음");
            }

            // P4 출동 준비 — [[Aerial]] 전용 업그레이드는 비비행 동료 후보에서 제외
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "bishop", 43);
                g.Form = Form.AlterEgo; g.RecalcIdentity();
                g.Deck.Clear(); g.Discard.Clear(); g.Hand.Clear();
                Card cable = g.NewCard("45011");
                cable.Zone = Zone.Deck; cable.Owner = g.Active;
                g.Deck.Add(cable);
                Card wingman = g.NewCard("53024");
                wingman.Zone = Zone.Discard; wingman.Owner = g.Active;
                g.Discard.Add(wingman);
                Card suit = g.NewCard("45014");
                suit.Zone = Zone.Discard; suit.Owner = g.Active;
                g.Discard.Add(suit);
                List<string> upgradeOptions = null;
                ui.Chooser = p =>
                {
                    if (p.Title.Contains("업그레이드"))
                    {
                        upgradeOptions = p.Options.Select(o => o.Label).ToList();
                        int i = p.Options.FindIndex(o => ReferenceEquals(o.Tag, suit));
                        return i >= 0 ? i : 0;
                    }
                    return 0;
                };
                g.W82SuitUp();
                Check(g.Hand.Contains(cable) && g.Hand.Contains(suit) && !g.Hand.Contains(wingman) &&
                      (upgradeOptions == null || !upgradeOptions.Any(l => l.Contains("윙맨"))),
                    "P4 출동 준비 후보에서 특성 불일치 업그레이드 제외",
                    upgradeOptions == null ? "no prompt" : string.Join(",", upgradeOptions));
                ui.Chooser = p => 0;
            }

            // P5 결정(2026-12-25) — 남은 체력 2 이하·비강인함이어도 자기 격파 감수하고 제시
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "magik", 43);
                g.Form = Form.Hero; g.RecalcIdentity();
                S43Play(g, g.Active, "45050");
                g.Identity.Damage = g.Identity.MaxHp - 2;
                var opts = new List<ResourceOption>();
                g.W82AddResourceOptions(opts, null);
                bool absent = opts.Any(o => o.Source == "w82gem");
                g.AddStatus(g.Identity, Status.Tough, "강인함");
                opts.Clear();
                g.W82AddResourceOptions(opts, null);
                Check(absent && opts.Any(o => o.Source == "w82gem"),
                    "P5 블러드젬 체력2 이하·비강인함이어도 제시(결정)");
            }

            // 덱 버리기 멈춤 — 에너지 흡수·골드볼즈·벨라스코
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "bishop", 43);
                g.Form = Form.Hero; g.RecalcIdentity();
                g.Hand.Clear();
                g.Deck.Clear(); g.Discard.Clear();
                for (int i = 0; i < 2; i++)
                {
                    Card c = g.NewCard("45007"); c.Zone = Zone.Deck; c.Owner = g.Active; g.Deck.Add(c);
                    Card d = g.NewCard("45008"); d.Zone = Zone.Discard; d.Owner = g.Active; g.Discard.Add(d);
                }
                int facedown0 = g.Active.FacedownEncounters.Count;
                g.W82ResolveEnergyAbsorption(g.Active, 4);
                Check(g.Hand.Count == 0 && g.Deck.Count == 4 &&
                      g.Active.FacedownEncounters.Count == facedown0 + 1,
                    "덱 버리기: 에너지 흡수는 덱이 비면 재셔플 뒤 멈춤",
                    "hand=" + g.Hand.Count + " deck=" + g.Deck.Count);
            }
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "magik", 43);
                Card gold = S43Play(g, g.Active, "45041");
                g.Deck.Clear(); g.Discard.Clear();
                Card c = g.NewCard("45046"); c.Zone = Zone.Deck; c.Owner = g.Active; g.Deck.Add(c);
                for (int i = 0; i < 2; i++)
                {
                    Card d = g.NewCard("45045"); d.Zone = Zone.Discard; d.Owner = g.Active; g.Discard.Add(d);
                }
                ui.Chooser = p => 2; // 3장 버리기 선택
                int n = g.W82OfferGoldballs(gold);
                Check(n == 1 && g.Deck.Count == 3,
                    "덱 버리기: 골드볼즈는 덱이 비면 재셔플 뒤 멈춤", "n=" + n + " deck=" + g.Deck.Count);
                ui.Chooser = p => 0;
            }
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "magik", 43);
                Card belasco = S43Minion(g, "45054");
                g.Deck.Clear(); g.Discard.Clear();
                for (int i = 0; i < 2; i++)
                {
                    Card c = g.NewCard("45046"); c.Zone = Zone.Deck; c.Owner = g.Active; g.Deck.Add(c);
                    Card d = g.NewCard("45045"); d.Zone = Zone.Discard; d.Owner = g.Active; g.Discard.Add(d);
                }
                g.W82BelascoAfterActivation(belasco, g.Active);
                Check(g.Deck.Count == 4,
                    "덱 버리기: 벨라스코는 덱이 비면 재셔플 뒤 멈춤", "deck=" + g.Deck.Count);
            }

            // 강제 반응 취소 불가 — 위치파이어 강제 반응은 선택 없이 해결
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "magik", 43);
                Card witch = S43Minion(g, "45057");
                Card ally = S43Play(g, g.Active, "45031");
                g.Threat = 3;
                if (g.MainScheme != null) g.MainScheme.Threat = 3;
                g.W82CurrentAttacker = witch;
                int prompts0 = ui.Prompts.Count;
                ui.Chooser = p => -1;
                g.W82AfterAllyDefeated(ally);
                Check(g.Threat == 4 && ui.Prompts.Count == prompts0,
                    "강제 반응: 위치파이어는 취소 선택 없이 위협 +1",
                    "threat=" + g.Threat + " prompts=" + (ui.Prompts.Count - prompts0));
                g.W82CurrentAttacker = null;
                ui.Chooser = p => 0;
            }

            // 조우 덱 버리기 멈춤 현행 확인
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "magik", 43);
                Card only = g.NewCard("01101"); only.Zone = Zone.EncounterDeck;
                g.EncounterDeck.Clear(); g.EncounterDeck.Add(only);
                g.EncounterDiscard.Clear();
                var discarded = g.DiscardTopEncounterCards(3, "테스트");
                Check(discarded.Count == 1, "조우 덱 버리기: 도중 비면 멈춤", discarded.Count.ToString());
            }

            // ── 구간43 근사·번역·모바일 패리티 (2026-12-25) ──
            // A1 카드 효과 암약(VillainScheming)도 템퍼스로 취소
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "magik", 43);
                g.Form = Form.Hero; g.RecalcIdentity();
                Card tempus = S43Play(g, g.Active, "45042");
                g.Threat = 3; if (g.MainScheme != null) g.MainScheme.Threat = 3;
                int fd0 = g.Active.FacedownEncounters.Count;
                ui.Chooser = p => p.Title == "템퍼스" ? 0 : 0;
                g.VillainScheming("테스트 전진");
                Check(g.Threat == 3 && !g.Play.Contains(tempus) && g.Discard.Contains(tempus) &&
                      g.Active.FacedownEncounters.Count == fd0 + 1,
                    "A1 카드 효과 암약도 템퍼스 취소·버림·뒷면 조우 1장",
                    "threat=" + g.Threat + " fd=" + g.Active.FacedownEncounters.Count);
            }
            // A1 거절하면 카드 효과 암약 진행
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "magik", 43);
                g.Form = Form.Hero; g.RecalcIdentity();
                Card tempus = S43Play(g, g.Active, "45042");
                g.Threat = 3; if (g.MainScheme != null) g.MainScheme.Threat = 3;
                Card boost = g.NewCard("01101"); boost.Zone = Zone.EncounterDeck;
                g.EncounterDeck.Insert(0, boost);
                ui.Chooser = p => p.Title == "템퍼스" ? -1 : 0;
                g.VillainScheming("테스트 전진");
                Check(g.Threat > 3 && g.Play.Contains(tempus),
                    "A1 템퍼스 거절 시 카드 효과 암약 진행", "threat=" + g.Threat);
                ui.Chooser = p => 0;
            }
            // A1 W6 경로(세이버투스·마스터 몰드류)도 템퍼스 취소
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "magik", 43);
                g.Form = Form.Hero; g.RecalcIdentity();
                Card tempus = S43Play(g, g.Active, "45042");
                g.Threat = 3; if (g.MainScheme != null) g.MainScheme.Threat = 3;
                ui.Chooser = p => 0;
                g.W6VillainSchemesByEffect("테스트", 0);
                Check(g.Threat == 3 && g.Discard.Contains(tempus),
                    "A1 W6 카드 효과 암약도 템퍼스 취소", "threat=" + g.Threat);
            }
            // A1 본문 무효 템퍼스는 미제시
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "magik", 43);
                Card tempus = S43Play(g, g.Active, "45042");
                g.VivianBlankedCards.Add(tempus);
                int prompts0 = ui.Prompts.Count;
                bool cancelled = g.W82TempusCancelsVillainScheme();
                Check(!cancelled && ui.Prompts.Skip(prompts0).All(p => p.Title != "템퍼스"),
                    "A1 본문 무효 템퍼스 미제시");
                g.VivianBlankedCards.Clear();
            }
            // A5 대납한 ○○의 힘도 같은 성향 카드 비용이면 2배
            {
                Game g = S43Duo(ui);
                S43Hand(g, g.Players[1], "45047"); // 공격의 힘
                Card playing = g.NewCard("45045"); // 공격 성향
                var opts = new List<ResourceOption>();
                g.AddHelpPaymentOptions(opts, playing);
                Check(opts.Any(o => o.Source == "help" && o.Card.Def.Code == "45047" && o.Value == 2),
                    "A5 대납 공격의 힘도 공격 카드 비용에서 2배",
                    string.Join(",", opts.Select(o => o.Card.Def.Code + "=" + o.Value)));
                Card other = g.NewCard("45013"); // 지휘 성향
                opts.Clear();
                g.AddHelpPaymentOptions(opts, other);
                Check(opts.Any(o => o.Source == "help" && o.Card.Def.Code == "45047" && o.Value == 1),
                    "A5 대납 공격의 힘은 다른 성향 비용에서 1배");
            }
            // 모바일 패리티 전제 — 매직 앞면 판정(히어로만·본문 무효 시 꺼짐)
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "magik", 43);
                g.Form = Form.Hero; g.RecalcIdentity();
                bool heroOn = g.W82MagikTopFaceup(g.Active);
                g.Form = Form.AlterEgo; g.RecalcIdentity();
                bool alterOff = !g.W82MagikTopFaceup(g.Active);
                g.Form = Form.Hero; g.RecalcIdentity();
                g.VivianBlankedCards.Add(g.Identity);
                bool blankOff = !g.W82MagikTopFaceup(g.Active);
                g.VivianBlankedCards.Clear();
                Check(heroOn && alterOff && blankOff,
                    "모바일 패리티: 매직 덱 맨 위 앞면은 히어로·본문 유효일 때만");
            }
        }
    }
}
