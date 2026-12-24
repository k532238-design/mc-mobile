using System;
using System.Collections.Generic;
using System.Linq;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>
    /// 2026-12-24 사용자 결정 — 취소하면 다른 강제 선택지·기본값으로 떨어지는
    /// 후보 목록 2번 분류 26개 창은 취소 자체가 없고 선택지 중에서만 고른다.
    /// 각 창을 실제로 띄워 취소 버튼이 없는지 확인한다. 소비 분기를 고른 뒤의
    /// 결제 창(감독의 지시·무고한 행인들·개구쟁이 로키)도 취소 불가인지 본다.
    /// </summary>
    public static partial class Program
    {
        private static void ForcedChoiceNoCancelKeep20261224(StubUi ui)
        {
            Section("강제 선택 취소 불가 킵 (2026-12-24)");

            void Reset(Func<ChoicePrompt, int> chooser)
            {
                ui.Prompts.Clear(); ui.Pays.Clear(); ui.PayOverride = null;
                ui.Chooser = chooser;
            }
            void PromptNoCancel(string name, Func<ChoicePrompt, bool> match)
            {
                ChoicePrompt p = ui.Prompts.LastOrDefault(match);
                Check(p != null && !p.Cancelable && p.CancelLabel == null,
                    name + ": 취소 버튼 없음",
                    p == null ? "창 없음" : "cancelable=" + p.Cancelable);
            }
            void PayNoCancel(string name, string title)
            {
                PaymentRequest r = ui.Pays.LastOrDefault(x => x.Title == title);
                Check(r != null && !r.Cancelable, name + ": 결제 취소 없음",
                    r == null ? "결제 창 없음" : "cancelable=" + r.Cancelable);
            }

            // 06020 헤임달 — 버릴 카드 선택
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
                g.Form = Form.Hero; g.Minions.Clear();
                g.EncounterDeck.Insert(0, g.NewCard("01165"));
                g.EncounterDeck.Insert(0, g.NewCard("01166"));
                g.EncounterDeck.Insert(0, g.NewCard("01167"));
                Card heimdall = GiveCard(g, "06020");
                Reset(p => p.Title == "헤임달" ? 0 : p.Title == "카드 확인!" ? 1 : 0);
                g.PlayCard(heimdall);
                PromptNoCancel("06020 헤임달", p => p.PreviewCode == "06020" && p.Title == "카드 확인!");
            }

            // 29011 토니 스타크 A.I. — 가져갈 카드 선택
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "ironheart");
                PutPlay(g, "29011");
                Card ai = g.Play.First(c => c.Def.Code == "29011");
                Reset(p => 1);
                g.ActivateCard(ai);
                PromptNoCancel("29011 토니 스타크 A.I.", p => p.PreviewCode == "29011");
            }

            // 01029b 퓨처리스트 — 가져갈 카드 + 버릴 순서 두 창
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "iron-man");
                g.Form = Form.AlterEgo;
                Reset(p => 1);
                g.Futurist();
                PromptNoCancel("01029b 퓨처리스트 가져갈 카드",
                    p => p.PreviewCode == "01029b" && p.Title == "카드 확인!");
                PromptNoCancel("01029b 퓨처리스트 버릴 순서",
                    p => p.PreviewCode == "01029b" && p.Title.Contains("버릴 순서"));
            }

            // 27071 모래 폭풍 — 간접 피해 분배 (2인)
            {
                Game g = NewDuo(ui);
                Reset(p => 1);
                g.SmDealIndirectToPlayers(2, "모래 폭풍");
                Check(ui.Prompts.Count(p => p.Title == "모래 폭풍" && p.Message.Contains("나눕니다")) == 2 &&
                      ui.Prompts.Where(p => p.Title == "모래 폭풍" && p.Message.Contains("나눕니다"))
                        .All(p => !p.Cancelable && p.CancelLabel == null),
                    "27071 모래 폭풍: 분배 창 취소 없음");
            }

            // 16150 브레인스토밍 — 맨 위/맨 아래
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
                Reset(p => p.Title == "브레인스토밍" && p.Options.Any(o => o.Label == "맨 아래") ? 1 : 0);
                new MarvelChampionsPC.Engine.Cards.Handlers.GmwMarket_16150()
                    .ResolveEvent(MarvelChampionsPC.Engine.Cards.CardSystem.Runtime(g), g.NewCard("16150"), null);
                PromptNoCancel("16150 브레인스토밍",
                    p => p.Title == "브레인스토밍" && p.Options.Any(o => o.Label == "맨 아래"));
            }

            // 16148 특급 배송 — 밀라노 소진/그대로 둔다
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
                g.Form = Form.AlterEgo; g.Hand.Clear();
                Reset(p => p.PreviewCode == "16148" ? 1 : 0);
                g.ResolveEncounter(g.NewCard("16148"));
                PromptNoCancel("16148 특급 배송", p => p.PreviewCode == "16148");
            }

            // 07011 감옥의 혼란 — 업그레이드 버리기/위협
            {
                Game g = NewSetup(ui, "wrecking_crew", Difficulty.Normal, "", "spider-man");
                PutPlay(g, "01007");
                Reset(p => p.PreviewCode == "07011" ? 1 : 0);
                g.ResolveEncounter(g.NewCard("07011"));
                PromptNoCancel("07011 감옥의 혼란", p => p.PreviewCode == "07011");
            }

            // 02032 사악한 야망 — 피해 3/하수인 배치
            {
                Game g = NewSetup(ui, "mutagen_formula", Difficulty.Normal, "goblin_gimmicks", "spider-man");
                g.Form = Form.Hero; g.Hand.Clear(); g.Minions.Clear();
                g.EncounterDeck.Insert(0, g.NewCard("02023"));   // 고블린 병사
                Reset(p => p.Title == "사악한 야망" ? 1 : 0);
                g.ResolveEncounter(g.NewCard("02032"));
                PromptNoCancel("02032 사악한 야망", p => p.Title == "사악한 야망");
            }

            // 02007 청부업자 — 부스트/악명 (악명 비활성이어도 취소 우회 없음)
            {
                Game g = NewSetup(ui, "risky_business", Difficulty.Normal, "goblin_gimmicks", "spider-man");
                g.Form = Form.Hero; g.Hand.Clear();
                Reset(p => 0);
                g.ResolveEncounter(g.NewCard("02007"));
                PromptNoCancel("02007 청부업자", p => p.PreviewCode == "02007");
            }

            // 07015 신비한 연결 부스트 — 위협 2/공격 +3
            {
                Game g = NewSetup(ui, "wrecking_crew", Difficulty.Normal, "", "spider-man");
                g.Form = Form.Hero; g.Hand.Clear();
                g.EncounterDeck.Insert(0, g.NewCard("07015"));
                Reset(p => p.PreviewCode == "07015" ? 1 : 0);
                g.DrawBoostCards(1, "테스트", BoostKind.Attack, 0, g.Villain);
                PromptNoCancel("07015 신비한 연결", p => p.PreviewCode == "07015");
            }

            // 35012 재생 치료 — 치료/상태 제거
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
                g.Identity.Damage = 3;
                Reset(p => 0);
                g.W64RegenerativeHealing();
                PromptNoCancel("35012 재생 치료", p => p.PreviewCode == "35012");
            }

            // 39033 감독의 지시 — 3지선다 + 소비 결제
            {
                Game g = NewSetup(ui, "mojo", Difficulty.Normal, "sitcom", "spider-man");
                g.Hand.Clear();
                foreach (string code in new[] { "01089", "01090" })
                {
                    Card r = g.NewCard(code); r.Zone = Zone.Hand; g.Hand.Add(r);
                }
                Reset(p => p.PreviewCode == "39033" ? 0 : 0);
                g.W66DirectorsDirections(g.NewCard("39033"));
                PromptNoCancel("39033 감독의 지시", p => p.PreviewCode == "39033");
                PayNoCancel("39033 감독의 지시", "감독의 지시");
            }

            // 39040 모조는 기본이지 — 위협 이동/덱 파기
            {
                Game g = NewSetup(ui, "mojo", Difficulty.Normal, "sitcom", "spider-man");
                Reset(p => p.PreviewCode == "39040" ? 1 : 0);
                g.W66Elementary(g.NewCard("39040"));
                PromptNoCancel("39040 모조는 기본이지", p => p.PreviewCode == "39040");
            }

            // 40041 행운의 여신 — 만능 자원 효과 + 대상
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "domino");
                g.Form = Form.Hero; g.Hand.Clear();
                Card top = g.NewCard("01055"); top.Zone = Zone.Deck; g.Deck.Insert(0, top);   // 만능 1
                Reset(p => p.PreviewCode == "40041" ? 2 : 0);
                g.W71LuckBeALady();
                PromptNoCancel("40041 행운의 여신", p => p.PreviewCode == "40041");
                PromptNoCancel("40041 행운의 여신 대상", p => p.Title == "행운의 여신 — 피해 3");
            }

            // 40067 운 없는 날 — 피해 1/위협 2
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
                Card scheme = g.NewCard("40067"); scheme.Zone = Zone.Play; scheme.Threat = 1;
                g.SideSchemes.Add(scheme);
                Reset(p => 1);
                g.W71NotMyLuckyDay(scheme);
                PromptNoCancel("40067 운 없는 날", p => p.PreviewCode == "40067");
            }

            // 50134 무고한 행인들 — 자원 소비/위협 + 소비 결제
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
                g.Form = Form.Hero; g.Hand.Clear();
                Card r = g.NewCard("01088"); r.Zone = Zone.Hand; g.Hand.Add(r);
                Card ob = g.NewCard("50134"); ob.Zone = Zone.Play; ob.Counters = 1; g.Play.Add(ob);
                Reset(p => p.PreviewCode == "50134" ? 0 : 0);
                g.W93AfterEnemyAttack(g.Villain, null);
                PromptNoCancel("50134 무고한 행인들", p => p.PreviewCode == "50134");
                PayNoCancel("50134 무고한 행인들", "무고한 행인들");
            }

            // 55029a 개구쟁이 로키 — 뒷면 조우/만능 소비 + 소비 결제
            {
                Game g = null;
                for (int seed = 1; seed < 200 && (g == null || g.Villain.Def.Code != "55029a"); seed++)
                    g = NewSetup(ui, "god_of_lies", Difficulty.Normal, "trickster_magic", "spider-man", seed);
                g.Form = Form.Hero; g.Hand.Clear();
                Card wild = g.NewCard("01055"); wild.Zone = Zone.Hand; g.Hand.Add(wild);
                g.BoostCards.Clear();
                Card treachery = g.NewCard("01104");   // 배반 treachery.Zone = Zone.EncounterDeck;
                g.BoostCards.Add(treachery);
                Reset(p => p.PreviewCode == "55029a" ? 1 : 0);
                g.W99RascalBoostCheck();
                PromptNoCancel("55029a 개구쟁이 로키", p => p.PreviewCode == "55029a");
                PayNoCancel("55029a 개구쟁이 로키", "개구쟁이 로키");
            }

            // 31016 용도 변경 — 능력 선택
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
                g.Form = Form.Hero;
                PutPlay(g, "31011");   // 정신 연결 [[테크]]
                Card card = GiveCard(g, "31016");
                Reset(p => p.Title == "용도 변경 — 능력" ? 1 : 0);
                g.PlayCard(card);
                PromptNoCancel("31016 용도 변경", p => p.Title == "용도 변경 — 능력");
            }

            // 39019 불규칙 순간이동 — 쇼 덱 맨 위/맨 아래
            {
                Game g = NewSetup(ui, "spiral", Difficulty.Normal, "horror", "spider-man");
                g.Hand.Clear();
                Card mental = g.NewCard("01089"); mental.Zone = Zone.Hand; g.Hand.Add(mental);
                if (g.W66ShowDeck.Count == 0)
                {
                    Card show = g.NewCard("39020"); show.Zone = Zone.SetAside; g.W66ShowDeck.Add(show);
                }
                Reset(p => p.Title == "쇼 덱 맨 위" ? 1 : 0);
                g.W66ErraticTeleportation(g.NewCard("39019"));
                PromptNoCancel("39019 불규칙 순간이동", p => p.Title == "쇼 덱 맨 위");
            }

            // 45159 오지맨디아스 부스트 — 위협 3/아이콘 3
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
                Reset(p => 1);
                int icons = g.W83RitualBoostChoice(g.NewCard("45159"));
                Check(icons == 3, "45159 오지맨디아스: 아이콘 선택 적용", icons.ToString());
                PromptNoCancel("45159 오지맨디아스", p => p.PreviewCode == "45159");
            }

            // 45065 인피니트 사냥꾼 부스트 — 위협 2/활성화 +2
            {
                Game g = NewSetup(ui, "unus", Difficulty.Normal, "", "spider-man");
                g.BoostCards.Clear();
                Card boost = g.NewCard("45065"); boost.Zone = Zone.EncounterDeck;
                g.BoostCards.Add(boost);
                Reset(p => p.PreviewCode == "45065" ? 1 : 0);
                g.W83DrawBoostPreResolve(BoostKind.Attack);
                PromptNoCancel("45065 인피니트 사냥꾼", p => p.PreviewCode == "45065");
            }

            // 19028 도전 수락 — 동률 최고 공격 적
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
                g.Form = Form.Hero; g.Hand.Clear(); g.Minions.Clear();
                PutMinionForTest(g, "01131");   // 공격 3 — 빌런보다 높고 서로 동률
                PutMinionForTest(g, "01131");
                Reset(p => p.Title.Contains("도전 수락") ? 1 : 0);
                new MarvelChampionsPC.Engine.Cards.Handlers.DraxAttach_19028()
                    .Attach(MarvelChampionsPC.Engine.Cards.CardSystem.Runtime(g), g.NewCard("19028"));
                PromptNoCancel("19028 도전 수락", p => p.Title.Contains("도전 수락"));
            }

            // 18024 이루지 못한 운명 — 버릴 이벤트 2장
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "gamora");
                g.Form = Form.Hero; g.Hand.Clear();
                foreach (string code in new[] { "01005", "01024", "01031" })
                {
                    Card e = g.NewCard(code); e.Zone = Zone.Hand; g.Hand.Add(e);
                }
                Reset(p => p.Title.Contains("이루지 못한 운명") && p.Options.Count > 1 ? 1 : 0);
                g.ResolveObligation(g.NewCard("18024"));
                Check(ui.Prompts.Where(p => p.Title.Contains("버릴 이벤트"))
                        .All(p => !p.Cancelable && p.CancelLabel == null) &&
                      ui.Prompts.Any(p => p.Title.Contains("버릴 이벤트")),
                    "18024 이루지 못한 운명: 버릴 이벤트 창 취소 없음");
            }

            // 40013 시간 도약 — 놓을 부가 음모
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
                g.Form = Form.Hero; g.Hand.Clear();
                PutPlay(g, "40013");
                foreach (string code in new[] { "01107", "02009" })
                {
                    Card s = g.NewCard(code); s.Zone = Zone.Victory; g.VictoryDisplay.Add(s);
                }
                g.Threat = Math.Max(4, g.Threat);
                Reset(p => p.Title == "시간 도약" ? 0 : p.Title.Contains("놓을 부가 음모") ? 1 : 0);
                g.W71TemporalLeapInterrupt();
                PromptNoCancel("40013 시간 도약", p => p.Title.Contains("놓을 부가 음모"));
            }

            // 44016 레이디 데드풀 — 격파할 하수인
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
                g.Form = Form.Hero; g.Hand.Clear(); g.Minions.Clear();
                PutMinionForTest(g, "02023");
                PutMinionForTest(g, "02023");
                Reset(p => p.Title.Contains("레이디 데드풀") ? 1 : 0);
                g.W74LadyDeadpoolDefeat();
                PromptNoCancel("44016 레이디 데드풀", p => p.Title.Contains("레이디 데드풀"));
            }

            // 58031 카메오 — '데려오지 않는다'도 명시 선택지, 취소 없음
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
                Card cameo = g.NewCard("58031"); cameo.Zone = Zone.Hand; g.Hand.Add(cameo);
                Reset(p => p.PreviewCode == "58031"
                    ? p.Options.FindIndex(o => o.Label == "데려오지 않는다") : 0);
                g.W105CameoSetup(g.Active);
                ChoicePrompt prompt = ui.Prompts.LastOrDefault(p => p.PreviewCode == "58031");
                Check(prompt != null && !prompt.Cancelable && prompt.CancelLabel == null &&
                      prompt.Options.Any(o => o.Label == "데려오지 않는다"),
                    "58031 카메오: 명시 선택지로 고르고 취소 없음");
            }
        }
    }
}
