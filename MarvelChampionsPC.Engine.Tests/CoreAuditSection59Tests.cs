using System;
using System.Linq;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>
    /// 전수조사 구간59 — 비전 리더 나머지·원더맨 (2026-12-25).
    /// E1 태양 보석·비전의 망토 반응은 아이덴티티 기본 공격에만,
    /// E2 밀도 제어는 카드 효과 활성화에도, E3 문 나이트·콘슈의 화신은
    /// 표준 세트 배반도 해결, P2 십대 슈퍼히어로들은 다른 세트 하수인도,
    /// A8 ★부스트 피해 전 해결.
    /// </summary>
    public static partial class Program
    {
        private static Card AttachToVillain59(Game g, string code)
        {
            Card att = g.NewCard(code);
            att.Zone = Zone.Play;
            att.Host = g.Villain;
            att.Owner = g.Active;
            g.Villain.Attachments.Add(att);
            return att;
        }

        private static void CoreAuditSection59_20261225(StubUi ui)
        {
            Section("전수조사 구간59 (2026-12-25)");
            ui.MultiChooser = null; ui.PayOverride = null;
            ui.Chooser = p => -1;

            // E1 — 동료 기본 공격에는 태양 보석 반응이 제시되지 않는다.
            {
                Game g = NewSetup(ui, "vision_leader", Difficulty.Normal,
                    "young_avengers", "spider-man", 59);
                g.Form = Form.Hero;
                g.Minions.Clear();
                Card gem = AttachToVillain59(g, "57047");
                Card ally = g.NewCard("01020");
                ally.Zone = Zone.Play;
                g.Play.Add(ally);
                int promptsBefore = ui.Prompts.Count(p => p.Title == "태양 보석");
                g.W104AfterBasicAttack(ally, g.Villain, 1);
                Check(ui.Prompts.Count(p => p.Title == "태양 보석") == promptsBefore,
                    "E1 동료 기본 공격에는 태양 보석 반응 창이 뜨지 않음");
                Check(g.Villain.Attachments.Contains(gem),
                    "E1 동료 기본 공격 뒤에도 태양 보석이 장착 상태로 남음");
                g.W104AfterBasicAttack(g.Identity, g.Villain, 1);
                Check(ui.Prompts.Count(p => p.Title == "태양 보석") == promptsBefore + 1,
                    "E1 아이덴티티 기본 공격에는 태양 보석 반응 창이 뜸");
            }

            // E2 — 카드 효과 암약·공격도 활성화라 밀도 제어가 뒤집는다.
            {
                Game g = NewSetup(ui, "vision_leader", Difficulty.Normal,
                    "young_avengers", "spider-man", 59);
                g.Minions.Clear();
                g.Villain.Status = Status.None;
                Card control = AttachToVillain59(g, "57050");
                g.Form = Form.AlterEgo;
                g.EncounterDeck.Insert(0, g.NewCard("57062"));   // 부스트 0
                g.VillainScheming("구간59 테스트");
                Check(g.Villain.Attachments.Any(a => a.Def.Code == "57046b"),
                    "E2 카드 효과 암약 전 질량 형태가 비실체로 뒤집힘");
                Check(!g.Villain.Attachments.Contains(control),
                    "E2 뒤집힌 뒤 밀도 제어가 버려짐");

                Card control2 = AttachToVillain59(g, "57050");
                g.Form = Form.Hero;
                g.Hand.Clear();
                g.Identity.Status = Status.None;
                g.EncounterDeck.Insert(0, g.NewCard("57062"));   // 부스트 0
                g.VillainAttacks("구간59 테스트");
                Check(g.Villain.Attachments.Any(a => a.Def.Code == "57046a"),
                    "E2 카드 효과 공격 전 질량 형태가 밀집으로 뒤집힘");
                Check(!g.Villain.Attachments.Contains(control2),
                    "E2 공격 쪽에서도 뒤집힌 뒤 밀도 제어가 버려짐");
            }

            // E3 — 문 나이트·콘슈의 화신은 표준 세트 배반(전진)도 해결한다.
            {
                Game g = NewSetup(ui, "vision_leader", Difficulty.Normal,
                    "moon_knight_modular", "spider-man", 59);
                g.Minions.Clear();
                g.Villain.Status = Status.None;
                g.Form = Form.AlterEgo;
                Card advance = g.NewCard("01186");
                advance.Zone = Zone.Discard;
                g.EncounterDiscard.Add(advance);
                int threatBefore = g.Threat;
                g.EncounterDeck.Insert(0, g.NewCard("57062"));   // 부스트 0
                g.W104ResolveTopTreachery("문 나이트");
                Check(g.Threat > threatBefore,
                    "E3 문 나이트가 표준 세트 배반 전진의 공개될 때를 해결(암약)",
                    $"threat {threatBefore}->{g.Threat}");

                int threatBefore2 = g.Threat;
                g.EncounterDeck.Insert(0, g.NewCard("57062"));   // 암약 부스트 0
                g.EncounterDeck.Insert(0, g.NewCard("01186"));   // 맨 위 배반
                Card scheme = g.NewCard("57068");
                g.W104SideSchemeDefeated(scheme);
                Check(g.Threat > threatBefore2,
                    "E3 콘슈의 화신이 표준 세트 배반 전진의 공개될 때를 해결(암약)",
                    $"threat {threatBefore2}->{g.Threat}");
            }

            // P2 — 십대 슈퍼히어로들은 다른 세트 하수인(쇼커)의 공개될 때도 해결한다.
            {
                Game g = NewSetup(ui, "vision_leader", Difficulty.Normal,
                    "young_avengers", "spider-man", 59);
                g.Form = Form.Hero;
                g.Minions.Clear();
                Card shocker = g.NewCard("01103");
                shocker.Zone = Zone.Play;
                shocker.EngagedWith = g.Active;
                g.Minions.Add(shocker);
                int damageBefore = g.Identity.Damage;
                int facedownBefore = g.Active.FacedownEncounters.Count;
                g.W104Treachery(g.NewCard("57058"));
                Check(g.Identity.Damage == damageBefore + 1,
                    "P2 쇼커의 공개될 때(각 히어로 피해 1)가 해결됨");
                Check(g.Active.FacedownEncounters.Count == facedownBefore,
                    "P2 해결한 능력이 있어 쇄도가 붙지 않음");
            }

            // A8 — 비전의 망토 ★부스트는 피해 계산 전에 장착돼 그 공격에 +1 ATK가 붙는다.
            {
                Game g = NewSetup(ui, "vision_leader", Difficulty.Normal,
                    "young_avengers", "spider-man", 59);
                g.Form = Form.Hero;
                g.Hand.Clear();
                g.Minions.Clear();
                g.Villain.Status = Status.None;
                g.Identity.Status = Status.None;
                int atkBefore = g.VillainAtk;
                int damageBefore = g.Identity.Damage;
                g.EncounterDeck.Insert(0, g.NewCard("57048"));   // ★ 공개→장착, 부스트 0
                g.VillainAttacks("구간59 테스트");
                Check(g.Villain.Attachments.Any(a => a.Def.Code == "57048"),
                    "A8 비전의 망토가 부스트로 장착됨");
                Check(g.Identity.Damage == damageBefore + atkBefore + 1,
                    "A8 그 공격 피해에 망토 +1 ATK가 포함됨",
                    $"damage {damageBefore}->{g.Identity.Damage}, atkBefore {atkBefore}");
            }
        }
    }
}
