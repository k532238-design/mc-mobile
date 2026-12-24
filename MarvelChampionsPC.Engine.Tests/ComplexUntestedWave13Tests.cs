using System;
using System.Collections.Generic;
using System.Linq;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>
    /// 테스트 없는 복잡한 카드 구간 1 — 웨이브 1~3(코드 01~20).
    /// cards.json 코드가 테스트 소스에 없던 카드 중 본문 길이·조건·선택·타이밍
    /// 복잡도가 높은 30장을 골라, 카드 텍스트(textEn) 기준 기대 동작을 검증한다.
    /// 엔진 코드는 고치지 않는다 — 실패하면 버그 목록으로 보고한다.
    /// </summary>
    public static partial class Program
    {
        // 난입/방어 창은 거절(-1), 그 외 선택은 첫 항목. 간접 피해 배분(TargetCharacter)은
        // 취소하면 배분이 중단되므로 반드시 0을 돌려준다.
        private static int Cw13DefaultChooser(ChoicePrompt p)
        {
            if (p.Mode == ChoiceMode.Interrupt || p.Mode == ChoiceMode.Defense) return -1;
            return 0;
        }

        private static Game Cw13Game(StubUi ui, string scenario = "rhino", string hero = "spider-man",
                                     string module = "bomb_scare", Difficulty diff = Difficulty.Normal)
        {
            ui.Chooser = Cw13DefaultChooser;
            ui.MultiChooser = null;
            ui.PayOverride = null;
            Game g = NewSetup(ui, scenario, diff, module, hero);
            ui.Chooser = Cw13DefaultChooser;
            return g;
        }

        private static Card Cw13PutPlay(Game g, string code)
        {
            Card c = g.NewCard(code);
            c.Zone = Zone.Play;
            if (c.Def.Hp > 0) c.MaxHp = c.Def.Hp;
            g.Play.Add(c);
            return c;
        }

        private static void Cw13Hand(Game g, params string[] codes)
        {
            g.Hand.Clear();
            foreach (string code in codes)
            {
                Card c = g.NewCard(code);
                c.Zone = Zone.Hand;
                g.Hand.Add(c);
            }
        }

        // 조우 덱 맨 위를 지정하고, 쇄도 등이 덱을 비우지 않게 뒤에 채움 카드를 둔다.
        private static void Cw13StackEncounter(Game g, params string[] codes)
        {
            g.EncounterDeck.Clear();
            g.EncounterDiscard.Clear();
            foreach (string code in codes)
            {
                Card c = g.NewCard(code);
                c.Zone = Zone.EncounterDeck;
                g.EncounterDeck.Add(c);
            }
            for (int i = 0; i < 8; i++)
            {
                Card f = g.NewCard("01098"); // 부스트 0 채움
                f.Zone = Zone.EncounterDeck;
                g.EncounterDeck.Add(f);
            }
        }

        private static void Cw13StackDeck(Game g, params string[] codes)
        {
            g.Deck.Clear();
            g.Discard.Clear();
            foreach (string code in codes)
            {
                Card c = g.NewCard(code);
                c.Zone = Zone.Deck;
                g.Deck.Add(c);
            }
            for (int i = 0; i < 10; i++)
            {
                Card f = g.NewCard("01090");
                f.Zone = Zone.Deck;
                g.Deck.Add(f);
            }
        }

        private static void Cw13Resolve(Game g, string code)
        {
            Card c = g.NewCard(code);
            c.Zone = Zone.EncounterDeck;
            g.ResolveEncounter(c);
        }

        private static int Cw13Facedown(Game g) => g.Active.FacedownEncounters.Count;

        // 의무 카드의 두 번째 선택지를 고르는 chooser (그 외는 기본).
        private static void Cw13PickSecond(StubUi ui)
        {
            ui.Chooser = p => (p.Options.Count == 2 && p.Message.Contains("다음 중 하나"))
                ? 1 : Cw13DefaultChooser(p);
        }

        private static void ComplexUntestedWave13(StubUi ui)
        {
            Section("복잡 카드 구간 1 — 웨이브 1~3 테스트 없던 30장 (코드 01~20)");

            // ── 01173 전기 채찍 공격: 업그레이드 수만큼 피해 또는 업그레이드 버리기
            {
                Game g = Cw13Game(ui);
                g.Form = Form.Hero;
                Cw13Hand(g, "01090");
                Cw13PutPlay(g, "01007"); Cw13PutPlay(g, "01008");
                Cw13Resolve(g, "01173"); // 첫 선택지 = 피해 2
                Check(g.Identity.Damage == 2 && g.Play.Count(x => x.Def.Kind == CardType.Upgrade) == 2,
                    "01173 전기 채찍 공격: 업그레이드 2장 → 히어로 피해 2 선택",
                    "dmg=" + g.Identity.Damage);

                g = Cw13Game(ui); // 일상 형태: 피해 선택지 불가 → 버리기
                Cw13Hand(g, "01090");
                Cw13PutPlay(g, "01007"); Cw13PutPlay(g, "01008");
                ui.Chooser = p => p.PreviewCode == "01173" ? 1 : Cw13DefaultChooser(p);
                Cw13Resolve(g, "01173");
                Check(g.Identity.Damage == 0 && g.Play.Count(x => x.Def.Kind == CardType.Upgrade) == 1,
                    "01173 전기 채찍 공격: 업그레이드 1장 버리기 선택",
                    "upgrades=" + g.Play.Count(x => x.Def.Kind == CardType.Upgrade));
            }

            // ── 07011 감옥의 혼란: 업그레이드 버리기 또는 활성 빌런 음모에 위협, 없으면 쇄도
            {
                Game g = Cw13Game(ui, "wrecking_crew", "spider-man", "");
                Cw13Hand(g, "01090");
                Cw13PutPlay(g, "01007");
                Card scheme = g.CrewSchemes[g.ActiveCrewIndex];
                int before = scheme.Threat;
                ui.Chooser = p => p.PreviewCode == "07011" ? 1 : Cw13DefaultChooser(p);
                Cw13Resolve(g, "07011");
                Check(scheme.Threat == before + 1 && g.Play.Any(x => x.Def.Code == "01007"),
                    "07011 감옥의 혼란: 업그레이드 1장 → 활성 빌런 부가 음모 위협 +1",
                    before + "→" + scheme.Threat);

                g = Cw13Game(ui, "wrecking_crew", "spider-man", "");
                g.Play.RemoveAll(x => x.Def.Kind == CardType.Upgrade);
                int fd = Cw13Facedown(g);
                Cw13Resolve(g, "07011");
                Check(Cw13Facedown(g) == fd + 1,
                    "07011 감옥의 혼란: 업그레이드 없으면 쇄도", fd + "→" + Cw13Facedown(g));
            }

            // ── 16072 컬렉터 (III): 공개 시 덱 맨 위 수집품 + 수집품 수만큼 위협,
            //    플레이에서 버려지는 카드는 수집품으로 가고 위협 +1
            {
                Game g = Cw13Game(ui, "collector1", "spider-man", "menagerie_medley");
                Cw13Hand(g, "01090");
                g.Collection.Clear();
                Cw13StackDeck(g, "01090");
                int threat = g.Threat;
                g.Villain = g.NewCard("16072");
                g.Villain.Zone = Zone.Play;
                g.Villain.MaxHp = g.Villain.Def.Hp;
                g.OnVillainRevealed(null);
                Check(g.Collection.Count == 1 && g.Threat == threat + 1,
                    "16072 컬렉터 (III): 공개 시 덱 맨 위가 수집품으로, 위협 +1",
                    "collection=" + g.Collection.Count + " threat=" + threat + "→" + g.Threat);
                Card up = Cw13PutPlay(g, "01007");
                g.DiscardFromPlay(up);
                Check(g.Collection.Count == 2 && g.Threat == threat + 2 && !g.Discard.Contains(up),
                    "16072 컬렉터 (III): 플레이에서 버려지는 카드가 수집품으로 + 위협 1",
                    "collection=" + g.Collection.Count + " threat=" + g.Threat);
            }

            // ── 16059 드랭 (II): 창이 없으면 찾아 장착, 있으면 뒷면 부스트 1장
            {
                Game g = Cw13Game(ui, "drang", "spider-man", "band_of_badoon");
                Cw13StackEncounter(g, "01098", "01098", "16064");
                g.Villain = g.NewCard("16059");
                g.Villain.Zone = Zone.Play;
                g.Villain.MaxHp = g.Villain.Def.Hp;
                g.OnVillainRevealed(null);
                Check(g.Villain.Attachments.Any(a => a.Def.Code == "16064"),
                    "16059 드랭 (II): 드랭의 창을 조우 덱에서 찾아 장착");

                g = Cw13Game(ui, "drang", "spider-man", "band_of_badoon");
                Cw13StackEncounter(g);
                g.Villain = g.NewCard("16059");
                g.Villain.Zone = Zone.Play;
                g.Villain.MaxHp = g.Villain.Def.Hp;
                Card spear = g.NewCard("16064");
                spear.Zone = Zone.Play;
                spear.Host = g.Villain;
                g.Villain.Attachments.Add(spear);
                int enc = g.EncounterDeck.Count;
                g.OnVillainRevealed(null);
                Check(g.Villain.FacedownBoosts.Count == 1 && g.EncounterDeck.Count == enc - 1,
                    "16059 드랭 (II): 창이 플레이에 있으면 뒷면 부스트 카드 1장",
                    "boosts=" + g.Villain.FacedownBoosts.Count);
            }

            // ── 16078 잠시 머물러라: 일상 [physical][physical] 또는 수집품,
            //    히어로 공격 +1 후 피해 받으면 수집품
            {
                Game g = Cw13Game(ui, "collector1", "spider-man", "menagerie_medley");
                g.Collection.Clear();
                Cw13Hand(g, "01090", "01090"); // 육체 자원
                int hand = g.Hand.Count;
                Cw13Resolve(g, "16078"); // 첫 선택지 = 자원 소비
                Check(g.Hand.Count < hand && g.Collection.Count == 0,
                    "16078 잠시 머물러라(일상): [physical][physical] 소비로 수집품 회피",
                    "hand=" + hand + "→" + g.Hand.Count);

                g = Cw13Game(ui, "collector1", "spider-man", "menagerie_medley");
                g.Collection.Clear();
                Cw13Hand(g, "01089"); // 정신 자원뿐
                Cw13StackDeck(g, "01090");
                ui.Chooser = p => p.PreviewCode == "16078" ? 1 : Cw13DefaultChooser(p);
                Cw13Resolve(g, "16078");
                Check(g.Collection.Count == 1,
                    "16078 잠시 머물러라(일상): 덱 맨 위 카드가 수집품으로");

                g = Cw13Game(ui, "collector1", "spider-man", "menagerie_medley");
                g.Collection.Clear();
                g.Form = Form.Hero;
                Cw13Hand(g, "01090");
                Cw13StackDeck(g, "01090");
                Cw13StackEncounter(g); // 부스트 0
                int atk = g.Villain.Def.Atk;
                Cw13Resolve(g, "16078");
                Check(g.Identity.Damage == atk + 1 && g.Collection.Count == 1,
                    "16078 잠시 머물러라(히어로): 컬렉터 공격 +1, 피해 받아 수집품",
                    "dmg=" + g.Identity.Damage + " atk=" + atk);
            }

            // ── 04105 모방: 덱 위 5장 버리고 [[저지]]가 있으면 암약 (일상)
            {
                Game g = Cw13Game(ui);
                Cw13Hand(g, "01090");
                Cw13StackDeck(g, "01090", "01090", "01090", "01090", "01090");
                Cw13StackEncounter(g);
                int deck = g.Deck.Count, threat = g.Threat;
                Cw13Resolve(g, "04105");
                Check(g.Deck.Count == deck - 5 && g.Threat == threat,
                    "04105 모방: 저지 카드가 없으면 덱 5장만 버리고 암약 없음",
                    "deck=" + deck + "→" + g.Deck.Count + " threat=" + g.Threat);

                g = Cw13Game(ui);
                Cw13Hand(g, "01090");
                Cw13StackDeck(g, "01090", "01060", "01090", "01090", "01090"); // 01060 [[저지]]
                Cw13StackEncounter(g); // 부스트 0, 라이노 암약 1
                deck = g.Deck.Count; threat = g.Threat;
                Cw13Resolve(g, "04105");
                Check(g.Deck.Count == deck - 5 && g.Threat == threat + 1,
                    "04105 모방: 저지 카드가 버려지면 빌런 암약",
                    "threat=" + threat + "→" + g.Threat);
            }

            // ── 04068 못처럼 단단한: 강인함, 이미 강인하면 대신 치료 3
            {
                Game g = Cw13Game(ui);
                Cw13Hand(g, "01090");
                g.Villain.Damage = 5;
                Cw13Resolve(g, "04068");
                Check(g.Villain.Tough && g.Villain.Damage == 5,
                    "04068 못처럼 단단한: 빌런에게 강인함");
                Cw13Resolve(g, "04068");
                Check(g.Villain.Tough && g.Villain.Damage == 2,
                    "04068 못처럼 단단한: 이미 강인하면 대신 피해 3 치료",
                    "dmg=" + g.Villain.Damage);
            }

            // ── 04087 강철 발차기: 일상 위협 2(금속이면 3) / 히어로 간접 피해 3
            {
                Game g = Cw13Game(ui, "absorbing_man", "spider-man", "hydra_patrol");
                Cw13Hand(g, "01090");
                int threat = g.Threat;
                Cw13Resolve(g, "04087");
                Check(g.Threat == threat + 2, "04087 강철 발차기(일상): 메인 음모 위협 2",
                    threat + "→" + g.Threat);
                g.Villain.GrantedTraits.Add("Metal");
                Cw13Resolve(g, "04087");
                Check(g.Threat == threat + 5, "04087 강철 발차기(일상·금속): 위협 3",
                    "threat=" + g.Threat);

                g = Cw13Game(ui, "absorbing_man", "spider-man", "hydra_patrol");
                g.Form = Form.Hero;
                Cw13Hand(g, "01090");
                Cw13Resolve(g, "04087");
                Check(g.Identity.Damage == 3, "04087 강철 발차기(히어로): 간접 피해 3",
                    "dmg=" + g.Identity.Damage);
            }

            // ── 15023 흔들리는 정신(의무): 조우 덱 5장 버리고 ★ 아이콘 수만큼 위협
            {
                Game g = Cw13Game(ui, "rhino", "scarlet-witch");
                Cw13Hand(g, "01090");
                // 01173·04068은 ★ 부스트 텍스트가 있는 카드, 01098은 없음 → ★ 2개
                Cw13StackEncounter(g, "01173", "01098", "04068", "01098", "01098");
                int threat = g.Threat, enc = g.EncounterDeck.Count;
                Cw13PickSecond(ui);
                g.ResolveObligation(g.NewCard("15023"));
                Check(g.Threat == threat + 2 && g.EncounterDeck.Count == enc - 5,
                    "15023 흔들리는 정신: 조우 5장 중 ★ 2개 → 위협 2",
                    "threat=" + threat + "→" + g.Threat);
            }

            // ── 01145 울트론의 분노: 암약/공격 뒤 놓인 위협·피해만큼 덱 버리기
            {
                Game g = Cw13Game(ui, "ultron", "spider-man", "under_attack");
                Cw13Hand(g, "01090");
                Cw13StackEncounter(g); // 부스트 0, 울트론 암약 1
                int deck = g.Deck.Count, threat = g.Threat;
                Cw13Resolve(g, "01145");
                Check(g.Threat == threat + 1 && g.Deck.Count == deck - 1,
                    "01145 울트론의 분노(일상): 위협 1 놓이고 덱 1장 버리기",
                    "threat=" + threat + "→" + g.Threat + " deck=" + deck + "→" + g.Deck.Count);

                // 스파이더맨이면 스파이더센스 드로우가 덱 수에 섞이므로 아이언맨으로 본다.
                g = Cw13Game(ui, "ultron", "iron-man", "under_attack");
                g.Form = Form.Hero;
                Cw13Hand(g, "01090");
                Cw13StackEncounter(g); // 부스트 0, 울트론 공격 2
                deck = g.Deck.Count;
                Cw13Resolve(g, "01145");
                Check(g.Identity.Damage == 2 && g.Deck.Count == deck - 2,
                    "01145 울트론의 분노(히어로): 피해 2 받고 덱 2장 버리기",
                    "dmg=" + g.Identity.Damage + " deck=" + deck + "→" + g.Deck.Count);
            }

            // ── 20023 지배권 다툼(의무): 소진+피해 2 / 격노한 심비오트 배치
            {
                Game g = Cw13Game(ui, "rhino", "venom");
                Cw13Hand(g, "01090");
                Card ob = g.NewCard("20023");
                g.ResolveObligation(ob); // 첫 선택지
                Check(g.Identity.Exhausted && g.Identity.Damage == 2 && g.EncounterDiscard.Contains(ob),
                    "20023 지배권 다툼: 일상 소진 + 피해 2 → 의무 버리기",
                    "dmg=" + g.Identity.Damage);

                g = Cw13Game(ui, "rhino", "venom");
                Cw13Hand(g, "01090");
                g.SetAside.Clear();
                Card sym = g.NewCard("20025");
                sym.Zone = Zone.SetAside;
                g.SetAside.Add(sym);
                Cw13PickSecond(ui);
                g.ResolveObligation(g.NewCard("20023"));
                Check(g.Minions.Contains(sym),
                    "20023 지배권 다툼: 따로 둔 격노한 심비오트를 교전 상태로 배치");
            }

            // ── 02043 전자기 펄스: 조우 7장 버리고 일렉트로가 있으면 배치, 없으면 쇄도
            {
                Game g = Cw13Game(ui);
                Cw13Hand(g, "01090");
                Cw13StackEncounter(g, "01098", "01098", "02042", "01098", "01098", "01098", "01098");
                int fd = Cw13Facedown(g);
                Cw13Resolve(g, "02043");
                Check(g.Minions.Any(m => m.Def.Code == "02042") && Cw13Facedown(g) == fd,
                    "02043 전자기 펄스: 버린 7장 중 일렉트로를 교전 상태로 배치");

                g = Cw13Game(ui);
                Cw13Hand(g, "01090");
                Cw13StackEncounter(g);
                fd = Cw13Facedown(g);
                Cw13Resolve(g, "02043");
                Check(!g.Minions.Any(m => m.Def.Code == "02042") && Cw13Facedown(g) == fd + 1,
                    "02043 전자기 펄스: 일렉트로가 없으면 쇄도");
            }

            // ── 16148 특급 배송: 밀라노 소진 또는 빌런 암약/공격 +1
            {
                Game g = Cw13Game(ui, "drang", "spider-man", "band_of_badoon");
                Cw13Hand(g, "01090");
                Card milano = g.GmwMilano;
                int threat = g.Threat;
                Cw13Resolve(g, "16148"); // 첫 선택지 = 밀라노 소진
                Check(milano != null && milano.Exhausted && g.Threat == threat,
                    "16148 특급 배송(일상): 밀라노를 소진해 암약 회피");

                g = Cw13Game(ui, "drang", "spider-man", "band_of_badoon");
                Cw13Hand(g, "01090");
                Cw13StackEncounter(g); // 부스트 0, 드랭 암약 1 +1 = 2
                milano = g.GmwMilano;
                threat = g.Threat;
                ui.Chooser = p => p.PreviewCode == "16148" ? 1 : Cw13DefaultChooser(p);
                Cw13Resolve(g, "16148");
                Check(milano != null && !milano.Exhausted && g.Threat == threat + 2,
                    "16148 특급 배송(일상): 소진하지 않으면 빌런 암약 +1",
                    "threat=" + threat + "→" + g.Threat);
            }

            // ── 16053 하프월드의 위기(의무): 가장 비싼 업그레이드 버리기, 없으면 쇄도
            {
                Game g = Cw13Game(ui, "rhino", "rocket");
                Cw13Hand(g, "01090");
                g.Play.RemoveAll(x => x.Def.Kind == CardType.Upgrade);
                Cw13PutPlay(g, "01007"); // 비용 1
                Card pricey = Cw13PutPlay(g, "01036"); // 비용 3
                int fd = Cw13Facedown(g);
                Cw13PickSecond(ui);
                g.ResolveObligation(g.NewCard("16053"));
                Check(!g.Play.Contains(pricey) && g.Play.Any(x => x.Def.Code == "01007")
                      && Cw13Facedown(g) == fd,
                    "16053 하프월드의 위기: 비용이 가장 높은 업그레이드만 버리기");

                g = Cw13Game(ui, "rhino", "rocket");
                Cw13Hand(g, "01090");
                g.Play.RemoveAll(x => x.Def.Kind == CardType.Upgrade);
                fd = Cw13Facedown(g);
                Cw13PickSecond(ui);
                g.ResolveObligation(g.NewCard("16053"));
                Check(Cw13Facedown(g) == fd + 1,
                    "16053 하프월드의 위기: 버릴 업그레이드가 없으면 쇄도");
            }

            // ── 14024 속도에 대한 갈망(의무): 소진→제거 / 소진+다음 턴까지 준비 불가
            {
                Game g = Cw13Game(ui, "rhino", "quicksilver");
                Cw13Hand(g, "01090");
                Card ob = g.NewCard("14024");
                g.ResolveObligation(ob); // 첫 선택지
                Check(g.Identity.Exhausted && ob.Zone == Zone.Removed,
                    "14024 속도에 대한 갈망: 일상 소진 → 게임에서 제거");

                g = Cw13Game(ui, "rhino", "quicksilver");
                Cw13Hand(g, "01090");
                Cw13PickSecond(ui);
                g.ResolveObligation(g.NewCard("14024"));
                Check(g.Identity.Exhausted && g.Identity.CannotReady
                      && g.Active.V192CannotReadyNextTurn,
                    "14024 속도에 대한 갈망: 아이덴티티 소진, 다음 턴까지 준비 불가");
            }

            // ── 09031 사고 전파: 손에서 가장 비싼 카드 버리고 비용만큼 피해/위협
            {
                Game g = Cw13Game(ui);
                g.Form = Form.Hero;
                Cw13Hand(g, "01060", "01007", "01090"); // 비용 2·1·자원
                Cw13Resolve(g, "09031");
                Check(g.Identity.Damage == 2 && !g.Hand.Any(c => c.Def.Code == "01060")
                      && g.Hand.Count == 2,
                    "09031 사고 전파(히어로): 비용 2 카드 버리고 피해 2",
                    "dmg=" + g.Identity.Damage);

                g = Cw13Game(ui);
                Cw13Hand(g, "01060", "01007", "01090");
                int threat = g.Threat;
                Cw13Resolve(g, "09031");
                Check(g.Threat == threat + 2 && g.Hand.Count == 2,
                    "09031 사고 전파(일상): 비용 2 카드 버리고 위협 2",
                    "threat=" + threat + "→" + g.Threat);
            }

            // ── 05025 새벽까지 귀가(의무): [[페르소나]] 서포트 버리기, 없으면 쇄도
            {
                Game g = Cw13Game(ui, "rhino", "ms-marvel");
                Cw13Hand(g, "01090");
                Card persona = Cw13PutPlay(g, "05006");
                int fd = Cw13Facedown(g);
                Cw13PickSecond(ui);
                g.ResolveObligation(g.NewCard("05025"));
                Check(!g.Play.Contains(persona) && Cw13Facedown(g) == fd,
                    "05025 새벽까지 귀가: [[페르소나]] 서포트를 버리고 쇄도 없음");

                g = Cw13Game(ui, "rhino", "ms-marvel");
                Cw13Hand(g, "01090");
                g.Play.RemoveAll(x => x.Def.Kind == CardType.Support
                                      && (x.Def.Traits ?? "").Contains("Persona"));
                fd = Cw13Facedown(g);
                Cw13PickSecond(ui);
                g.ResolveObligation(g.NewCard("05025"));
                Check(Cw13Facedown(g) == fd + 1,
                    "05025 새벽까지 귀가: 버릴 페르소나가 없으면 쇄도");
            }

            // ── 04089 변형 복제: 특성에 따라 소진/강인함+치료/뒷면 부스트/손 버리기
            {
                Game g = Cw13Game(ui, "absorbing_man", "spider-man", "hydra_patrol");
                Cw13Hand(g, "01090", "01090", "01090");
                g.Villain.Damage = 3;
                foreach (string t in new[] { "Ice", "Metal", "Stone", "Wood" })
                    if (!g.HasTrait(g.Villain, t)) g.Villain.GrantedTraits.Add(t);
                int hand = g.Hand.Count;
                Cw13Resolve(g, "04089");
                // 2026-12-24 구간6: 돌 뒷면 부스트는 지금 뽑아 빌런에게 놓는다.
                Check(g.Identity.Exhausted && g.Villain.Tough && g.Villain.Damage == 2
                      && g.Villain.FacedownBoosts.Count == 1 && g.Hand.Count == hand - 1,
                    "04089 변형 복제: 얼음 소진·금속 강인함+치료1·돌 뒷면 부스트·나무 손 1장 버리기",
                    "villainDmg=" + g.Villain.Damage + " facedownBoost=" + g.Villain.FacedownBoosts.Count);
            }

            // ── 01146 수리 절차: 교전 드론 수 ×2 치료, 치료 못 하면 쇄도
            {
                Game g = Cw13Game(ui, "ultron", "spider-man", "under_attack");
                Cw13Hand(g, "01090");
                g.Minions.Clear();
                for (int i = 0; i < 2; i++)
                {
                    Card drone = g.NewCard("01143"); // [[드론]]
                    drone.Zone = Zone.Play;
                    drone.MaxHp = drone.Def.Hp;
                    drone.EngagedWith = g.Active;
                    g.Minions.Add(drone);
                }
                g.Villain.Damage = 6;
                int fd = Cw13Facedown(g);
                Cw13Resolve(g, "01146");
                Check(g.Villain.Damage == 2 && Cw13Facedown(g) == fd,
                    "01146 수리 절차: 드론 2명 → 울트론 피해 4 치료",
                    "dmg=" + g.Villain.Damage);

                g = Cw13Game(ui, "ultron", "spider-man", "under_attack");
                Cw13Hand(g, "01090");
                g.Minions.Clear();
                g.Villain.Damage = 6;
                fd = Cw13Facedown(g);
                Cw13Resolve(g, "01146");
                Check(g.Villain.Damage == 6 && Cw13Facedown(g) == fd + 1,
                    "01146 수리 절차: 드론이 없어 치료 못하면 쇄도");
            }

            // ── 02031 과신: 암약으로 위협 3 이상 / 공격으로 피해 3 이상이면 쇄도
            {
                Game g = Cw13Game(ui, "mutagen_formula", "spider-man", "goblin_gimmicks");
                Cw13Hand(g, "01090");
                Cw13StackEncounter(g, "01102"); // 부스트 2, 고블린 암약 1 → 위협 3
                int threat = g.Threat, fd = Cw13Facedown(g);
                Cw13Resolve(g, "02031");
                Check(g.Threat == threat + 3 && Cw13Facedown(g) == fd + 1,
                    "02031 과신(일상): 위협 3 놓여 쇄도",
                    "threat=" + threat + "→" + g.Threat);

                g = Cw13Game(ui, "mutagen_formula", "spider-man", "goblin_gimmicks");
                g.Form = Form.Hero;
                Cw13Hand(g, "01090");
                Cw13StackEncounter(g, "01106"); // 부스트 1, 고블린 공격 2 → 피해 3
                fd = Cw13Facedown(g);
                Cw13Resolve(g, "02031");
                Check(g.Identity.Damage == 3 && Cw13Facedown(g) == fd + 1,
                    "02031 과신(히어로): 피해 3 받아 쇄도",
                    "dmg=" + g.Identity.Damage);
            }

            // ── 17024 유배(의무): 엘리먼트 건 버리기, 없으면 위협 3
            {
                Game g = Cw13Game(ui, "rhino", "star-lord");
                Cw13Hand(g, "01090");
                g.Play.RemoveAll(x => x.Def.Code == "17007");
                Card gun = Cw13PutPlay(g, "17007");
                int threat = g.Threat;
                Cw13PickSecond(ui);
                g.ResolveObligation(g.NewCard("17024"));
                Check(!g.Play.Contains(gun) && g.Threat == threat,
                    "17024 유배: 엘리먼트 건을 버리고 위협 없음");

                g = Cw13Game(ui, "rhino", "star-lord");
                Cw13Hand(g, "01090");
                g.Play.RemoveAll(x => x.Def.Code == "17007");
                threat = g.Threat;
                Cw13PickSecond(ui);
                g.ResolveObligation(g.NewCard("17024"));
                Check(g.Threat == threat + 3,
                    "17024 유배: 엘리먼트 건이 없으면 메인 음모 위협 3",
                    "threat=" + threat + "→" + g.Threat);
            }

            // ── 04067 완전 자동 사격: 일상 쇄도 / 히어로 공격력만큼 버려 부스트 합 간접 피해
            {
                Game g = Cw13Game(ui, "crossbones", "spider-man", "hydra_assault", Difficulty.Expert);
                Cw13Hand(g, "01090");
                int fd = Cw13Facedown(g);
                Cw13Resolve(g, "04067");
                Check(Cw13Facedown(g) == fd + 1, "04067 완전 자동 사격(일상): 쇄도");

                g = Cw13Game(ui, "crossbones", "spider-man", "hydra_assault", Difficulty.Expert);
                g.Form = Form.Hero;
                Cw13Hand(g, "01090");
                // 크로스본즈 (II) 공격 2 → 조우 2장(부스트 2+1) 버려 간접 피해 3
                Cw13StackEncounter(g, "01102", "01106");
                int atk = g.VillainAtk;
                Cw13Resolve(g, "04067");
                Check(atk == 2 && g.Identity.Damage == 3,
                    "04067 완전 자동 사격(히어로): 조우 2장 부스트 합 3만큼 간접 피해",
                    "atk=" + atk + " dmg=" + g.Identity.Damage);
            }

            // ── 04085 지연 작전: 지연 카운터 2개마다 위협 1, 위협 못 놓으면 쇄도
            {
                Game g = Cw13Game(ui, "absorbing_man", "spider-man", "hydra_patrol");
                Cw13Hand(g, "01090");
                g.MainScheme.Counters = 5;
                int threat = g.Threat, fd = Cw13Facedown(g);
                Cw13Resolve(g, "04085");
                Check(g.Threat == threat + 2 && Cw13Facedown(g) == fd,
                    "04085 지연 작전: 지연 카운터 5개 → 위협 2",
                    "threat=" + threat + "→" + g.Threat);

                g.MainScheme.Counters = 1;
                threat = g.Threat; fd = Cw13Facedown(g);
                Cw13Resolve(g, "04085");
                Check(g.Threat == threat && Cw13Facedown(g) == fd + 1,
                    "04085 지연 작전: 위협을 놓지 못하면 쇄도");
            }

            // ── 04069 무기고 습격: 선동 1 + [[무기]] 장착이 나올 때까지 버려 공개
            {
                Game g = Cw13Game(ui, "crossbones", "spider-man", "hydra_assault");
                Cw13Hand(g, "01090");
                Cw13StackEncounter(g, "01098", "01102", "04064"); // 04064 [[무기]] 장착
                int threat = g.Threat;
                Cw13Resolve(g, "04069");
                Check(g.Threat == threat + 1
                      && g.Villain.Attachments.Any(a => a.Def.Code == "04064")
                      && g.EncounterDiscard.Count(x => x.Def.Code == "01098") == 1,
                    "04069 무기고 습격: 선동 1, 무기 장착까지 버려 공개·장착",
                    "threat=" + threat + "→" + g.Threat);
            }

            // ── 05029 수확: [[페르소나]] 서포트 모두 소진, 새로 소진한 수만큼 치료
            {
                Game g = Cw13Game(ui, "rhino", "ms-marvel");
                Cw13Hand(g, "01090");
                Card p1 = Cw13PutPlay(g, "01006");
                Card p2 = Cw13PutPlay(g, "05006");
                p2.Exhausted = true; // 이미 소진된 서포트는 세지 않는다
                g.Villain.Damage = 5;
                int fd = Cw13Facedown(g);
                Cw13Resolve(g, "05029");
                Check(p1.Exhausted && p2.Exhausted && g.Villain.Damage == 4
                      && Cw13Facedown(g) == fd,
                    "05029 수확: 페르소나 1장 새로 소진 → 빌런 피해 1 치료",
                    "villainDmg=" + g.Villain.Damage);

                g = Cw13Game(ui, "rhino", "ms-marvel");
                Cw13Hand(g, "01090");
                g.Play.RemoveAll(x => x.Def.Kind == CardType.Support
                                      && (x.Def.Traits ?? "").Contains("Persona"));
                g.Villain.Damage = 5;
                fd = Cw13Facedown(g);
                Cw13Resolve(g, "05029");
                Check(g.Villain.Damage == 5 && Cw13Facedown(g) == fd + 1,
                    "05029 수확: 소진할 페르소나가 없으면 쇄도");
            }

            // ── 01159 의식 결투: 조우 위 카드 부스트 +1 = X, 피해 X 또는 위협 X
            {
                Game g = Cw13Game(ui);
                g.Form = Form.Hero;
                Cw13Hand(g, "01090");
                Cw13StackEncounter(g, "01102"); // 부스트 2 → X 3
                Cw13Resolve(g, "01159"); // 첫 선택지 = 피해
                Check(g.Identity.Damage == 3, "01159 의식 결투: 부스트 2 → X=3 피해 선택",
                    "dmg=" + g.Identity.Damage);

                g = Cw13Game(ui);
                Cw13Hand(g, "01090");
                Cw13StackEncounter(g, "01102");
                int threat = g.Threat;
                ui.Chooser = p => p.PreviewCode == "01159" ? 1 : Cw13DefaultChooser(p);
                Cw13Resolve(g, "01159");
                Check(g.Threat == threat + 3 && g.Identity.Damage == 0,
                    "01159 의식 결투: X=3 위협 선택", "threat=" + threat + "→" + g.Threat);
            }

            // ── 16141 도둑의 명예: [[범죄자]] 하수인까지 버려 공개, 강인함 + 빌런 뒷면 부스트
            {
                Game g = Cw13Game(ui, "drang", "spider-man", "band_of_badoon");
                Cw13Hand(g, "01090");
                Cw13StackEncounter(g, "01098", "01103"); // 01103 쇼커 [[범죄자]]
                int boosts = g.Villain.FacedownBoosts.Count;
                Cw13Resolve(g, "16141");
                Card shocker = g.Minions.FirstOrDefault(m => m.Def.Code == "01103");
                Check(shocker != null && shocker.Tough
                      && g.Villain.FacedownBoosts.Count == boosts + 1,
                    "16141 도둑의 명예: 범죄자 하수인 공개·강인함, 빌런 뒷면 부스트 1장",
                    "minions=" + g.Minions.Count);
            }

            // ── 17011 아담 워록(동료): 공격 뒤 무작위 버리고 자원 종류로 분기
            {
                Game g = Cw13Game(ui);
                g.Form = Form.Hero;
                Cw13Hand(g, "01090"); // 육체 자원 → 위협 3 제거
                g.PlaceThreat(g.MainScheme, 5, "테스트");
                Card adam = Cw13PutPlay(g, "17011");
                int threat = g.Threat, villainDmg = g.Villain.Damage;
                g.AllyAttack(adam, g.Villain);
                Check(g.Villain.Damage == villainDmg + 1 && g.Threat == threat - 3
                      && g.Hand.Count == 0,
                    "17011 아담 워록: 공격 뒤 육체 자원 버려 위협 3 제거",
                    "threat=" + threat + "→" + g.Threat + " hand=" + g.Hand.Count);
            }

            // ── 17020 코스모(동료): 종류를 맞히면 결과 피해 없음, 틀리면 받음
            {
                Game g = Cw13Game(ui);
                g.Form = Form.Hero;
                Cw13Hand(g, "01090");
                Cw13StackDeck(g, "01060"); // 이벤트
                Card cosmo = Cw13PutPlay(g, "17020");
                ui.Chooser = p => p.Title == "코스모" && p.Message.Contains("카드 종류") ? 2
                                : Cw13DefaultChooser(p); // 2 = 이벤트, 덱 선택은 첫 항목(내 덱)
                int deck = g.Deck.Count;
                g.AllyAttack(cosmo, g.Villain);
                Check(cosmo.Damage == 0 && g.Deck.Count == deck - 1,
                    "17020 코스모: 이벤트를 맞혀 결과 피해 없음",
                    "cosmoDmg=" + cosmo.Damage);

                g = Cw13Game(ui);
                g.Form = Form.Hero;
                Cw13Hand(g, "01090");
                Cw13StackDeck(g, "01090"); // 자원 카드 — 이벤트 선언과 불일치
                cosmo = Cw13PutPlay(g, "17020");
                ui.Chooser = p => p.Title == "코스모" && p.Message.Contains("카드 종류") ? 2
                                : Cw13DefaultChooser(p);
                g.AllyAttack(cosmo, g.Villain);
                Check(cosmo.Damage == 1,
                    "17020 코스모: 종류가 틀리면 결과 피해 1 받음",
                    "cosmoDmg=" + cosmo.Damage);
            }

            // ── 13012 와스프(동료): [energy] 초과 지불 수만큼 핌 카운터 = 최대 체력
            {
                Game g = Cw13Game(ui);
                g.Form = Form.Hero;
                Cw13Hand(g, "13012", "01088", "01088");
                Card wasp = g.Hand.First(c => c.Def.Code == "13012");
                ui.Chooser = p => Cw13DefaultChooser(p);
                ui.PayOverride = r =>
                {
                    var res = new PaymentResult();
                    var e = r.Options.FirstOrDefault(o => o.Card != null && o.Card.Def.Code == "01088");
                    if (e != null) res.Used.Add(e); // 에너지 아이콘 2개짜리 카드 1장 = 초과 2
                    return res;
                };
                g.PlayCard(wasp);
                ui.PayOverride = null;
                Check(g.Play.Contains(wasp) && wasp.Counters == 2 && wasp.MaxHp == 2,
                    "13012 와스프: [energy] 2개 초과 지불 → 핌 카운터 2, 최대 체력 2",
                    "counters=" + wasp.Counters + " maxHp=" + wasp.MaxHp);
            }
        }
    }
}
