using System.Collections.Generic;
using System.Linq;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>2026-12-24 결정 8건 회귀 테스트.</summary>
    public static partial class Program
    {
        private static Card D8Put(Game g, string code)
        {
            Card c = g.NewCard(code);
            c.Zone = Zone.Play;
            c.MaxHp = c.Def.Hp;
            c.Owner = g.Active;
            g.Play.Add(c);
            return c;
        }

        private static Card D8Minion(Game g, string code)
        {
            Card m = g.NewCard(code);
            m.Zone = Zone.Play;
            m.MaxHp = m.Def.Hp;
            m.EngagedWith = g.Active;
            g.Minions.Add(m);
            return m;
        }

        private static void Decisions8_20261224(StubUi ui)
        {
            Section("결정8건 (2026-12-24)");
            ui.MultiChooser = null; ui.PayOverride = null; ui.OptionalDiscardChooser = null;
            ui.Chooser = p => 0;

            // 1 하나씩 28014·재판 54015: 두 번째 피해도 보복을 받는다.
            foreach (string code in new[] { "28014", "54015" })
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man", 881);
                g.Form = Form.Hero; g.Minions.Clear(); g.Play.Clear();
                Card first = D8Minion(g, "11017"); first.Damage = 2;       // HP4, 보복1
                Card second = D8Minion(g, "11017");
                Card ev = GiveCard(g, code);
                int dmg0 = g.Identity.Damage;
                ui.Chooser = p =>
                {
                    for (int i = 0; i < p.Options.Count; i++)
                        if (p.Options[i].Label != null && p.Options[i].Label.Contains("매크로봇")) return i;
                    return 0;
                };
                g.PlayCard(ev);
                Check(!g.Minions.Contains(first) && second.Damage == 2,
                    "결정8-1 " + code + " 첫 적 격파 뒤 두 번째 적 피해 2",
                    "second=" + second.Damage);
                Check(g.Identity.Damage == dmg0 + 1,
                    "결정8-1 " + code + " 두 번째 피해에 보복 1 받음(격파된 첫 적 보복 없음)",
                    "identityDamage=" + g.Identity.Damage);
            }
            ui.Chooser = p => 0;

            // 2 비저지 위협 제거는 순찰 중에도 메인 음모에서 제거된다(변장 47013).
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man", 882);
                g.Form = Form.Hero; g.Minions.Clear();
                D8Minion(g, "16119"); // 순찰
                Card disguise = D8Put(g, "47013");
                g.Threat = 3;
                g.W84DisguiseAction(disguise);
                Check(g.Threat == 1, "결정8-2 변장 47013 비저지라 순찰 중에도 메인 위협 제거",
                    "threat=" + g.Threat);
                foreach (string c in new[] { "47008a", "47008b", "47008c", "47015", "48009", "49008" })
                    Check(CardDatabase.Get(c).TextEn.Contains("(thwart)"),
                        "결정8-2 데이터 " + c + " textEn (thwart) 복원");
                foreach (string c in new[] { "47021", "48032" })
                    Check(CardDatabase.Get(c).TextEn.Contains("(attack/thwart)"),
                        "결정8-2 데이터 " + c + " textEn (attack/thwart) 복원");
            }

            // 3 상태 최대 1장, 침착만 2장.
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man", 883);
                g.AddStatus(g.Identity, Status.Stunned, "기절");
                g.AddStatus(g.Identity, Status.Stunned, "기절");
                g.AddStatus(g.Identity, Status.Confused, "혼란");
                g.AddStatus(g.Identity, Status.Confused, "혼란");
                Check(g.Identity.StunCards == 1 && g.Identity.ConfuseCards == 1,
                    "결정8-3 비침착 상태 카드 종류마다 최대 1장",
                    g.Identity.StunCards + "/" + g.Identity.ConfuseCards);
                Card steady = D8Minion(g, "27122"); // 침착 하수인
                g.AddStatus(steady, Status.Stunned, "기절");
                Check(!steady.Stunned && steady.StunCards == 1, "결정8-3 침착 1장 대기");
                g.AddStatus(steady, Status.Stunned, "기절");
                Check(steady.Stunned && steady.StunCards == 2, "결정8-3 침착 2장에서 기절 확정");
                g.AddStatus(steady, Status.Stunned, "기절");
                Check(steady.StunCards == 2, "결정8-3 침착도 2장 초과 없음");
            }

            // 4 위협 이동도 큰 책임 난입 대상(모조 계열 공용 이동).
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man", 884);
                g.Form = Form.Hero;
                foreach (Card c in g.Hand.ToList()) g.DiscardFromHand(c);
                Card big = g.NewCard("30015"); big.Zone = Zone.Hand; g.Hand.Add(big);
                g.Threat = 1;
                int dmg0 = g.Identity.Damage;
                ui.Chooser = p => 0;
                g.W66MoveThreatToMainScheme(2, "테스트 위협 이동");
                Check(g.Threat == 1 && g.Identity.Damage == dmg0 + 2 && !g.Hand.Contains(big),
                    "결정8-4 위협 이동 시 30015 난입으로 대신 피해",
                    "threat=" + g.Threat + " dmg=" + g.Identity.Damage);
            }

            // 5 가속 아이콘은 텍스트박스 글리프, 왼쪽 스트립은 부스트.
            Check(CardDatabase.Get("32027").Accel == 0 && CardDatabase.Get("32027").Boost == 3,
                "결정8-5 32027 accel0/boost3 현행 유지");
            Check(CardDatabase.Get("32057").Accel == 1 && CardDatabase.Get("32057").Boost == 3,
                "결정8-5 32057 accel1/boost3 현행 유지");
            Check(CardDatabase.Get("01107").Accel == 0 && CardDatabase.Get("01107").Boost == 2,
                "결정8-5 01107 accel0/boost2 현행 유지");
            Check(CardDatabase.Get("01109").Accel == 1 && CardDatabase.Get("01109").Boost == 2,
                "결정8-5 01109 accel1/boost2 현행 유지");
            Check(CardDatabase.Get("01128").Accel == 1 && CardDatabase.Get("01128").Boost == 2,
                "결정8-5 01128 accel1/boost2 현행 유지");

            // 6 블롭 전원 기절(동료+히어로).
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man", 886);
                g.Form = Form.Hero; g.Minions.Clear(); g.Play.Clear();
                Card blob = D8Minion(g, "32074");
                Card ally = D8Put(g, "01083");
                g.LastAttackDamagedCharacters = new List<Card> { ally, g.Identity };
                g.LastAttackDamagedCharacter = g.Identity;
                g.W6AfterMinionAttackedResponse(blob, true);
                Check(ally.Stunned && g.Identity.Stunned,
                    "결정8-6 블롭 32074 피해 입은 동료와 히어로 전원 기절");
            }

            // 7 센티넬 마크 VIII는 [[Sentinel]] 특성 장착 카드만 붙인다(특성 필터).
            // 실물·데이터 확인: 32094·32095·32096 모두 특성이 "Sentinel. Tech."라 후보에 든다.
            {
                Check(CardDatabase.Get("32094").Traits.Contains("Sentinel") &&
                      CardDatabase.Get("32095").Traits.Contains("Sentinel") &&
                      CardDatabase.Get("32096").Traits.Contains("Sentinel"),
                    "결정8-7 32094·32095·32096 실물 특성 Sentinel. Tech.");
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man", 887);
                g.Minions.Clear();
                Card sentinelAtt = g.NewCard("32103"); sentinelAtt.Zone = Zone.EncounterDiscard;
                g.EncounterDiscard.Add(sentinelAtt);
                Card nonSentinel = g.NewCard("32077"); nonSentinel.Zone = Zone.EncounterDiscard;
                g.EncounterDiscard.Add(nonSentinel);   // 맨 위지만 Condition 특성이라 건너뛴다
                Card mark = g.NewCard("32114");
                g.ResolveEncounter(mark);
                Check(mark.Attachments.Any(a => a.Def.Code == "32103") &&
                      !mark.Attachments.Any(a => a.Def.Code == "32077") &&
                      g.EncounterDiscard.Contains(nonSentinel),
                    "결정8-7 32114는 비센티넬 장착물을 건너뛰고 센티넬 장착물 32103을 붙임",
                    string.Join(",", mark.Attachments.Select(a => a.Def.Code)));
            }
            {
                // 센티넬 특성이 있으면 "Attach to the villain" 문구가 있어도 후보에서 제외하지 않는다.
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man", 889);
                g.Minions.Clear();
                Card gauntlet = g.NewCard("32094"); gauntlet.Zone = Zone.EncounterDiscard;
                g.EncounterDiscard.Add(gauntlet);
                Card mark = g.NewCard("32114");
                g.ResolveEncounter(mark);
                Check(mark.Attachments.Any(a => a.Def.Code == "32094"),
                    "결정8-7 32114는 센티넬 특성 32094를 빌런 장착 문구만으로 제외하지 않음",
                    string.Join(",", mark.Attachments.Select(a => a.Def.Code)));
            }

            // 8 금속에 휘감기다 라벨 이벤트/능력 차단.
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man", 888);
                g.Form = Form.Hero;
                Card wrapped = g.NewCard("32150"); wrapped.Zone = Zone.Play; wrapped.Host = g.Identity;
                g.Identity.Attachments.Add(wrapped);
                Card backflip = g.NewCard("01003"); backflip.Zone = Zone.Hand;
                Check(g.PlayBlockReason(backflip) != null && g.PlayBlockReason(backflip).Contains("금속"),
                    "결정8-8 공중제비 01003 방어 라벨 이벤트 플레이 차단");
                Card attackEv = g.NewCard("28014"); attackEv.Zone = Zone.Hand;
                Check(g.PlayBlockReason(attackEv) != null,
                    "결정8-8 공격 특성 이벤트 플레이 차단");
                Card coat = D8Put(g, "47004"); // 라벨 없는 업그레이드는 차단 대상 아님
                Check(!g.W6WrappedBlocksLabel(coat.Def),
                    "결정8-8 라벨 없는 카드는 금속 차단 대상 아님");
                Check(g.W6WrappedBlocksLabel(CardDatabase.Get("32178")),
                    "결정8-8 뻔뻔한 방어 32178 복합 라벨 차단 판정");
                var offer = new ReactionOffer { Code = "01003", Name = "공중제비" };
                Check(g.W6WrappedBlocksOffer(offer),
                    "결정8-8 방어 라벨 난입 제안 차단 판정");
            }
            ui.Chooser = p => 0;
        }
    }
}
