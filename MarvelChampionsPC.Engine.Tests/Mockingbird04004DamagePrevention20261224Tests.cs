using System;
using System.Linq;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>
    /// 모킹버드(04004) 정정 회귀 테스트(2026-12-24 사용자 정정).
    /// 원문: "Interrupt: When the villain initiates an attack against you, spend 1
    /// resource and return Mockingbird to hand → prevent all damage from this attack."
    /// 공격 취소·활성화 취소가 아니라 피해 방지다. 공격은 개시·진행되고
    /// (부스트 공개·해결, 방어자 선언, 방어되지 않은 공격 판정, 공격 뒤 반응,
    /// 활성화 뒤 정리 전부 정상), 이 공격으로 인한 피해만 전부 0이 된다
    /// (방어자·동료 대신 받기·간접 배정·관통 포함).
    /// 옛 "공격 개시 자체 없음" 모델을 고정한 기존 테스트 3곳
    /// (구간5B·구간5 재검수·구간23 재검수)은 같은 정정으로 기대값을 교체했다.
    /// </summary>
    public static partial class Program
    {
        /// <summary>모킹버드를 필드에, 자원 1장을 손에 둔 기본 셋업.</summary>
        private static Card Mb04004Setup(Game g)
        {
            g.Form = Form.Hero;
            g.Play.Clear(); g.Minions.Clear(); g.Hand.Clear();
            Card mb = g.NewCard("04004"); mb.Zone = Zone.Play; mb.MaxHp = mb.Def.Hp; g.Play.Add(mb);
            Card res = g.NewCard("01088"); res.Zone = Zone.Hand; g.Hand.Add(res);
            return mb;
        }

        /// <summary>모킹버드 사용 + 지정한 방어 선택, 그 밖의 선택 창은 거절/넘어가기.</summary>
        private static Func<ChoicePrompt, int> Mb04004Chooser(string defenseTag, Card ally = null)
        {
            return p =>
            {
                if (p.Title == "모킹버드") return 0;
                if (p.Title != null && p.Title.Contains("드랙스")) return 0;
                if (p.Mode == ChoiceMode.Defense) return p.IndexOfTag(defenseTag);
                if (ally != null)
                {
                    int i = p.Options.FindIndex(o => o.Tag == ally);
                    if (i >= 0) return i;
                }
                return p.Cancelable ? -1 : 0;
            };
        }

        private static void Mockingbird04004DamagePrevention20261224(StubUi ui)
        {
            Section("모킹버드 04004 — 공격 진행·피해 전부 방지 (2026-12-24 정정)");

            // 1) 빌런 활성화: 부스트 ★ 해결 + 방어 선언 창 + 방어되지 않은 공격 판정.
            //    부스트 ★(충격 폭발 01154)의 피해는 공격 피해가 아니라 별개 효과라
            //    그대로 받지만, 공격 피해(라이노 2 + 부스트 0)는 전부 방지된다.
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "hawkeye", 40401);
                Card mb = Mb04004Setup(g);
                Card charge = g.NewCard("01099");   // 돌진 — 압살, 공격 뒤 버려진다
                charge.Zone = Zone.Play; charge.Host = g.Villain; g.Villain.Attachments.Add(charge);
                Card boost = g.NewCard("01154"); boost.Zone = Zone.EncounterDeck;
                g.EncounterDeck.Insert(0, boost);
                int dmg0 = g.Identity.Damage;
                ui.Prompts.Clear(); ui.Events.Clear();
                ui.Chooser = Mb04004Chooser("none");
                g.VillainActivation();
                Check(g.Hand.Contains(mb) && !g.Play.Contains(mb),
                    "04004 활성화: 손으로 복귀");
                Check(g.Identity.Damage == dmg0 + 1,
                    "04004 활성화: 공격 피해는 방지, 부스트 ★ 피해 1점만 받는다",
                    "damage=" + g.Identity.Damage);
                Check(ui.Prompts.Any(p => p.Mode == ChoiceMode.Defense),
                    "04004 활성화: 방어자 선언 창이 뜬다");
                Check(g.LastAttackUndefended,
                    "04004 활성화: 선언하지 않으면 방어되지 않은 공격");
                Check(g.EncounterDiscard.Contains(boost),
                    "04004 활성화: 부스트 카드 공개·해결 후 버려진다");
                Check(!g.Villain.Attachments.Contains(charge),
                    "04004 활성화: 돌진은 공격 뒤 정상적으로 버려진다");
            }

            // 2) 히어로 방어 선언: 소진되고 방어한 것으로 남되 피해는 0.
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "hawkeye", 40402);
                Card mb = Mb04004Setup(g);
                Card boost = g.NewCard("01153"); boost.Zone = Zone.EncounterDeck;   // 부스트 1
                g.EncounterDeck.Insert(0, boost);
                int dmg0 = g.Identity.Damage;
                ui.Prompts.Clear();
                ui.Chooser = Mb04004Chooser("hero");
                g.VillainAttacks("테스트");
                Check(g.Hand.Contains(mb) && g.Identity.Damage == dmg0,
                    "04004 히어로 방어: 피해 0");
                Check(g.Identity.Exhausted && !g.LastAttackUndefended
                        && g.LastDefendingCharacter == g.Identity,
                    "04004 히어로 방어: 방어자로 선언·소진되고 방어된 공격이다");
                ChoicePrompt def = ui.Prompts.FirstOrDefault(p => p.Mode == ChoiceMode.Defense);
                Check(def != null && def.Message != null && def.Message.Contains("모킹버드"),
                    "04004 히어로 방어: 방어 창에 피해 방지 안내가 보인다",
                    def != null ? def.Message : "no prompt");
            }

            // 3) 동료 방어 + 관통 + 압살: 대신 받는 동료 피해도 전부 방지되고
            //    강인함은 벗겨지지 않으며 초과 피해도 이전되지 않는다.
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "hawkeye", 40403);
                Card mb = Mb04004Setup(g);
                Card ally = g.NewCard("04014");   // U.S. 에이전트, 체력 5
                ally.Zone = Zone.Play; ally.MaxHp = ally.Def.Hp; g.Play.Add(ally);
                ally.Damage = ally.MaxHp - 1;     // 체력 1 — 압살이면 격파+초과 이전 상황
                g.AddStatus(ally, Status.Tough, "테스트");
                Card unstoppable = g.NewCard("32028");   // 멈출 수 없는 힘 — 관통·압살
                unstoppable.Zone = Zone.Play; unstoppable.Host = g.Villain;
                g.Villain.Attachments.Add(unstoppable);
                Card boost = g.NewCard("01153"); boost.Zone = Zone.EncounterDeck;
                g.EncounterDeck.Insert(0, boost);
                int dmg0 = g.Identity.Damage;
                ui.Chooser = Mb04004Chooser("ally", ally);
                g.VillainAttacks("테스트");
                Check(g.Play.Contains(ally) && ally.Damage == ally.MaxHp - 1,
                    "04004 동료 방어: 대신 받는 동료 피해 전부 방지·격파 없음",
                    "allyDamage=" + ally.Damage);
                Check(ally.Tough,
                    "04004 동료 방어: 관통이어도 피해가 0이라 강인함을 벗기지 않는다");
                Check(g.Identity.Damage == dmg0,
                    "04004 동료 방어: 압살 초과 피해 이전 없음");
                Check(ally.Exhausted && !g.LastAttackUndefended && g.LastDefender == ally,
                    "04004 동료 방어: 방어자로 선언·소진되고 방어된 공격이다");
            }

            // 4) 간접 공격(샌드맨 모래 폭격): 배정 없이 전부 방지, 밀려드는 모래 없음.
            {
                Game g = NewSetup(ui, "sandman", Difficulty.Normal, "down_to_earth", "hawkeye", 40404);
                Card mb = Mb04004Setup(g);
                Card boost = g.NewCard("01153"); boost.Zone = Zone.EncounterDeck;
                g.EncounterDeck.Insert(0, boost);
                int dmg0 = g.Identity.Damage;
                int counters0 = g.SmSandCounters;
                ui.Prompts.Clear();
                ui.Chooser = Mb04004Chooser("none");
                g.VillainActivation();
                Check(g.Hand.Contains(mb) && g.Identity.Damage == dmg0,
                    "04004 간접: 모래 폭격 간접 피해 전부 방지");
                Check(!ui.Prompts.Any(p => p.Mode == ChoiceMode.TargetCharacter),
                    "04004 간접: 간접 피해 배정 창이 뜨지 않는다");
                Check(g.SmSandCounters == counters0,
                    "04004 간접: 피해를 받지 않아 밀려드는 모래 없음");
                Check(g.EncounterDiscard.Contains(boost),
                    "04004 간접: 부스트 카드는 공개·해결된다");
            }

            // 5) 인피니티 건틀렛: 활성화 뒤 스톤 '특수'가 정상 처리된다.
            {
                Game g = NewSetup(ui, "thanos", Difficulty.Normal, "black_order", "iron-man", 40405);
                Card mb = Mb04004Setup(g);
                Card mind = g.NewCard("21130");   // 마인드 스톤
                mind.Zone = Zone.Play; g.Play.Add(mind);
                g.MtsGauntlet = g.Villain.Attachments.FirstOrDefault(a => a.Def.Code == "21129");
                if (g.MtsGauntlet == null)
                {
                    Card gauntlet = g.NewCard("21129");
                    gauntlet.Zone = Zone.Play; gauntlet.Host = g.Villain;
                    g.Villain.Attachments.Add(gauntlet);
                    g.MtsGauntlet = gauntlet;
                }
                Card boost = g.NewCard("01153"); boost.Zone = Zone.EncounterDeck;
                g.EncounterDeck.Insert(0, boost);
                int dmg0 = g.Identity.Damage;
                ui.Chooser = Mb04004Chooser("none");
                g.VillainActivation();
                Check(g.Hand.Contains(mb) && g.Identity.Damage == dmg0,
                    "04004 건틀렛: 공격 피해 전부 방지");
                Check(!g.Play.Contains(mind) && g.MtsStoneDiscard.Any(c => c.Def.Code == "21130"),
                    "04004 건틀렛: 활성화 뒤 스톤 '특수' 정상 처리");
                Check(g.Identity.Confused,
                    "04004 건틀렛: 마인드 스톤 혼란 적용");
            }

            // 6) 타이탄들의 충돌(10028): 히어로 대상 공격이 이루어진 것이라 쇄도 없음.
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "hulk", 40406);
                Card mb = Mb04004Setup(g);   // 헐크 공격 3 > 모킹버드 2라 히어로가 대상
                Card boost = g.NewCard("01153"); boost.Zone = Zone.EncounterDeck;
                g.EncounterDeck.Insert(0, boost);
                int facedown0 = g.Active.FacedownEncounters.Count;
                int dmg0 = g.Identity.Damage;
                ui.Chooser = Mb04004Chooser("none");
                Card clash = g.NewCard("10028"); clash.Zone = Zone.Play;
                new MarvelChampionsPC.Engine.Cards.Handlers.Wave1BTreachery_10028()
                    .ResolveWhenRevealed(MarvelChampionsPC.Engine.Cards.CardSystem.Runtime(g), clash);
                Check(g.Hand.Contains(mb) && g.Identity.Damage == dmg0,
                    "04004 타이탄들의 충돌: 피해 전부 방지");
                Check(g.LastVillainAttackMade
                        && g.Active.FacedownEncounters.Count == facedown0,
                    "04004 타이탄들의 충돌: 공격이 이루어져 쇄도하지 않는다",
                    facedown0 + "→" + g.Active.FacedownEncounters.Count);
            }

            // 7) 공격 뒤 반응(드랙스 복수): 피해가 방지돼도 공격받은 뒤 반응은 발동.
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "drax", 40407);
                Card mb = Mb04004Setup(g);
                Card boost = g.NewCard("01153"); boost.Zone = Zone.EncounterDeck;
                g.EncounterDeck.Insert(0, boost);
                int dmg0 = g.Identity.Damage;
                ui.Chooser = Mb04004Chooser("none");
                g.VillainAttacks("테스트");
                Check(g.Hand.Contains(mb) && g.Identity.Damage == dmg0,
                    "04004 드랙스: 피해 전부 방지");
                Check(g.VengeanceCounters == 1,
                    "04004 드랙스: 공격 뒤 복수 반응 정상 발동",
                    "counters=" + g.VengeanceCounters);
            }

            // 8) 직접 AttackPlayer 경로(렉킹 크루 등): 여기서 제시·사용해도
            //    공격은 이루어진 것으로 남고 피해만 0.
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "hawkeye", 40408);
                Card mb = Mb04004Setup(g);
                int dmg0 = g.Identity.Damage;
                ui.Chooser = Mb04004Chooser("none");
                g.AttackPlayer(3, false, false, "테스트", true, g.Villain);
                Check(g.Hand.Contains(mb) && g.Identity.Damage == dmg0,
                    "04004 직접 공격: 피해 전부 방지");
                Check(g.LastAttackPlayerMade && g.LastAttackUndefended,
                    "04004 직접 공격: 공격 진행·방어되지 않은 공격 판정 유지");
            }

            // 9) 거절하면 평소대로 피해를 받는다(예약이 새지 않는다).
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "hawkeye", 40409);
                Card mb = Mb04004Setup(g);
                Card boost = g.NewCard("01153"); boost.Zone = Zone.EncounterDeck;   // 부스트 1
                g.EncounterDeck.Insert(0, boost);
                int dmg0 = g.Identity.Damage;
                ui.Chooser = p => p.Title == "모킹버드" ? -1
                    : p.Mode == ChoiceMode.Defense ? p.IndexOfTag("none")
                    : p.Cancelable ? -1 : 0;
                g.VillainAttacks("테스트");
                Check(g.Play.Contains(mb) && g.Identity.Damage == dmg0 + 3,
                    "04004 거절: 라이노 2 + 부스트 1 = 피해 3 그대로",
                    "damage=" + g.Identity.Damage);
            }

            // 10) 동료가 직접 공격 대상이면 "당신을 공격"이 아니라 제시하지 않는다.
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "hawkeye", 40410);
                Card mb = Mb04004Setup(g);
                Card ally = g.NewCard("04014");
                ally.Zone = Zone.Play; ally.MaxHp = ally.Def.Hp; g.Play.Add(ally);
                ui.Prompts.Clear();
                ui.Chooser = Mb04004Chooser("none", ally);
                g.AttackPlayer(2, false, false, "테스트", true, g.Villain, ally);
                Check(!ui.Prompts.Any(p => p.Title == "모킹버드"),
                    "04004 동료 대상: 제시하지 않는다");
                Check(g.Play.Contains(mb) && ally.Damage == 2,
                    "04004 동료 대상: 동료가 피해 2를 그대로 받는다",
                    "allyDamage=" + ally.Damage);
            }
        }
    }
}
