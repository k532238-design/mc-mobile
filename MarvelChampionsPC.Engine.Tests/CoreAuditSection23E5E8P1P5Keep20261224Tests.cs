using System.Linq;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>전수조사 구간23 — 확정 E5-E8 + 판단 P1-P5 결정 킵(2026-12-24).</summary>
    public static partial class Program
    {
        private static void CoreAuditSection23E5E8P1P5Keep20261224(StubUi ui)
        {
            Section("전수조사 구간23 E5-E8·P1-P5 킵 (2026-12-24)");
            ui.MultiChooser = null; ui.PayOverride = null;
            ui.Chooser = p => p.Mode == ChoiceMode.Defense ? p.IndexOfTag("none")
                            : p.Cancelable ? -1 : 0;

            // E5 전면 분쇄(24054) — 부스트 카드를 받고, 압살이 동료 방어 초과분을 아이덴티티에 넘긴다.
            {
                Game g = NewSetup(ui, "the_hood", Difficulty.Normal, null, "spider-man", 23);
                g.Form = Form.Hero;
                foreach (Card c in g.Hand.ToList()) g.DiscardFromHand(c);
                PutPlay(g, "01075");   // 블랙 위도우 동료(체력 2)
                Card ally = g.Play.First(c => c.Def.Code == "01075");
                ally.MaxHp = ally.Def.Hp; ally.Damage = 1;   // 남은 체력 1
                g.EncounterDeck.Clear();
                g.EncounterDeck.Add(g.NewCard("24013"));   // 부스트 +1
                g.EncounterDeck.Add(g.NewCard("24008"));   // 쇄도 공개분(망토 장착, 피해 없음)
                int boostsBefore = ui.BoostDetails.Count;
                int idBefore = g.Identity.Damage;
                ui.Chooser = p =>
                {
                    if (p.Mode == ChoiceMode.Defense) return p.IndexOfTag("ally");
                    int ai = p.Options.FindIndex(o => ReferenceEquals(o.Tag, ally));
                    if (ai >= 0) return ai;
                    return p.Cancelable ? -1 : 0;
                };
                g.ResolveTreachery(g.NewCard("24054"));
                Check(ui.BoostDetails.Count == boostsBefore + 1,
                    "E5 전면 분쇄 — 빌런 공격에 부스트 카드 1장",
                    boostsBefore + "→" + ui.BoostDetails.Count);
                Check(!g.Play.Contains(ally) && g.Identity.Damage == idBefore + 1,
                    "E5 전면 분쇄 — 압살 초과 피해 1점이 아이덴티티로",
                    "id " + idBefore + "→" + g.Identity.Damage);
                ui.Chooser = p => p.Mode == ChoiceMode.Defense ? p.IndexOfTag("none")
                                : p.Cancelable ? -1 : 0;
            }

            // E6 도시 전체의 위기(24059) — 방해 괄호 설명(24011·24064)은 공개될 때 능력이
            // 아니므로, 진짜 능력이 없으면 각 음모에 위협 2 폴백이 적용된다.
            {
                Game g = NewSetup(ui, "the_hood", Difficulty.Normal, null, "spider-man", 23);
                Card ambition = g.NewCard("24011");
                ambition.Zone = Zone.Play; ambition.Threat = 4; g.SideSchemes.Add(ambition);
                Card talent = g.NewCard("24064");
                talent.Zone = Zone.Play; talent.Threat = 7; g.SideSchemes.Add(talent);
                int mainBefore = g.Threat;
                g.ResolveTreachery(g.NewCard("24059"));
                Check(g.Threat == mainBefore + 2 && ambition.Threat == 6 && talent.Threat == 9,
                    "E6 도시 전체의 위기 — 방해 음모만 있으면 각 음모 위협 +2",
                    "main " + mainBefore + "→" + g.Threat + ", 24011=" + ambition.Threat + ", 24064=" + talent.Threat);
            }

            // E7 끊을 수 없는 실(24022) — 아이덴티티에 장착된 업그레이드도 버릴 후보다.
            {
                Game g = NewSetup(ui, "the_hood", Difficulty.Normal, null, "spider-man", 23);
                foreach (Card c in g.Play.Where(c => !c.Def.Permanent &&
                        (c.Def.Kind == CardType.Ally || c.Def.Kind == CardType.Support ||
                         c.Def.Kind == CardType.Upgrade)).ToList())
                    g.Play.Remove(c);
                Card upgrade = g.NewCard("01035");   // 아크 원자로(업그레이드)
                upgrade.Zone = Zone.Play; upgrade.Host = g.Identity;
                g.Identity.Attachments.Add(upgrade);
                Card beetle = g.NewCard("24043");
                beetle.Zone = Zone.Play; beetle.MaxHp = beetle.Def.Hp; beetle.EngagedWith = g.Active;
                g.Minions.Add(beetle);
                Card thread = g.NewCard("24022");
                thread.Zone = Zone.Play; thread.Host = beetle; beetle.Attachments.Add(thread);
                int facedownBefore = g.Active.FacedownEncounters.Count;
                g.HoodAfterEnemyActivated(beetle, false, true);
                Check(!g.Identity.Attachments.Contains(upgrade),
                    "E7 끊을 수 없는 실 — 장착 업그레이드를 골라 버림");
                Check(g.Active.FacedownEncounters.Count == facedownBefore + 1,
                    "E7 끊을 수 없는 실 — 뒷면 조우 카드 1장");
            }

            // E8 확립된 지배력(24007) — 카드 효과로 인한 빌런 공격·암약 뒤에도 반칙이 발동하고,
            // 우위(24013)에서는 24007 반칙 + 우위 반칙으로 정확히 2장만 받는다(이중 발동 없음).
            {
                Game g = NewSetup(ui, "the_hood", Difficulty.Normal, null, "spider-man", 23);
                g.Form = Form.Hero;
                foreach (Card c in g.Hand.ToList()) g.DiscardFromHand(c);
                Card dom = g.NewCard("24007");
                dom.Zone = Zone.Play; dom.Host = g.Identity; g.Identity.Attachments.Add(dom);
                g.EncounterDeck.Clear();
                g.EncounterDeck.Add(g.NewCard("24013"));   // 부스트
                g.EncounterDeck.Add(g.NewCard("01088"));   // 반칙으로 받을 비-후드 카드
                int facedownBefore = g.Active.FacedownEncounters.Count;
                g.VillainAttacks("테스트 공격");
                Check(g.Active.FacedownEncounters.Count == facedownBefore + 1,
                    "E8 확립된 지배력 — 카드 효과 공격 뒤 반칙 발동",
                    facedownBefore + "→" + g.Active.FacedownEncounters.Count);
            }
            {
                Game g = NewSetup(ui, "the_hood", Difficulty.Normal, null, "spider-man", 23);
                g.Form = Form.AlterEgo;
                Card dom = g.NewCard("24007");
                dom.Zone = Zone.Play; dom.Host = g.Identity; g.Identity.Attachments.Add(dom);
                g.EncounterDeck.Clear();
                g.EncounterDeck.Add(g.NewCard("24013"));   // 부스트
                g.EncounterDeck.Add(g.NewCard("01088"));   // 반칙으로 받을 비-후드 카드
                int facedownBefore = g.Active.FacedownEncounters.Count;
                g.VillainScheming("테스트 암약");
                Check(g.Active.FacedownEncounters.Count == facedownBefore + 1,
                    "E8 확립된 지배력 — 카드 효과 암약 뒤 반칙 발동",
                    facedownBefore + "→" + g.Active.FacedownEncounters.Count);
            }
            {
                Game g = NewSetup(ui, "the_hood", Difficulty.Normal, null, "spider-man", 23);
                g.Form = Form.Hero;
                foreach (Card c in g.Hand.ToList()) g.DiscardFromHand(c);
                Card dom = g.NewCard("24007");
                dom.Zone = Zone.Play; dom.Host = g.Identity; g.Identity.Attachments.Add(dom);
                g.EncounterDeck.Clear();
                g.EncounterDeck.Add(g.NewCard("24013"));   // 부스트
                g.EncounterDeck.Add(g.NewCard("01088"));   // 24007 반칙
                g.EncounterDeck.Add(g.NewCard("01088"));   // 우위 반칙
                int facedownBefore = g.Active.FacedownEncounters.Count;
                g.ResolveTreachery(g.NewCard("24013"));
                Check(g.Active.FacedownEncounters.Count == facedownBefore + 2,
                    "E8 우위 — 24007 반칙 1회 + 우위 반칙 1회(이중 발동 없음)",
                    facedownBefore + "→" + g.Active.FacedownEncounters.Count);
            }

            // P1 자가 실험(24033) 결정 — 위협보다 큰 피해는 위협만큼만 대체되고 초과분은 적이 받는다.
            {
                Game g = NewSetup(ui, "the_hood", Difficulty.Normal, null, "spider-man", 23);
                Card scheme = g.NewCard("24033");
                scheme.Zone = Zone.Play; scheme.Threat = 1; g.SideSchemes.Add(scheme);
                Card hyde = g.NewCard("24035");   // [[투사]]
                hyde.Zone = Zone.Play; hyde.MaxHp = hyde.Def.Hp; hyde.EngagedWith = g.Active;
                g.Minions.Add(hyde);
                g.DealDamage(hyde, 3, false, "테스트");
                Check(!g.SideSchemes.Contains(scheme) && hyde.Damage == 2,
                    "P1 자가 실험 — 위협 1 제거·음모 격파, 초과 피해 2점은 하이드가 받음",
                    "hyde=" + hyde.Damage);
            }

            // P2 쇼커(24045) 결정 — 플레이 영역에 남아 있으면 기절, 격파돼 떠났으면 미발동.
            {
                Game g = NewSetup(ui, "the_hood", Difficulty.Normal, null, "spider-man", 23);
                g.Form = Form.Hero;
                Card shocker = g.NewCard("24045");
                shocker.Zone = Zone.Play; shocker.MaxHp = shocker.Def.Hp; shocker.EngagedWith = g.Active;
                g.Minions.Add(shocker);
                g.HoodAfterAttackedMinion(shocker, g.Identity);
                Check(g.Identity.Stunned, "P2 쇼커 — 살아 있으면 공격자 기절");
                g.Identity.Status &= ~Status.Stunned;
                g.Minions.Remove(shocker);
                g.HoodAfterAttackedMinion(shocker, g.Identity);
                Check(!g.Identity.Stunned, "P2 쇼커 — 격파돼 떠났으면 미발동");
            }

            // P3 ★부스트 추가 1장 결정 — 악당 하수인이 공개하면 그 하수인 활성화에 붙는다.
            {
                Game g = NewSetup(ui, "the_hood", Difficulty.Normal, null, "spider-man", 23);
                g.Form = Form.Hero;
                foreach (Card c in g.Hand.ToList()) g.DiscardFromHand(c);
                Card piledriver = g.NewCard("24067");   // 악당(Villainous)
                piledriver.Zone = Zone.Play; piledriver.MaxHp = piledriver.Def.Hp;
                piledriver.EngagedWith = g.Active; g.Minions.Add(piledriver);
                g.EncounterDeck.Clear();
                g.EncounterDeck.Add(g.NewCard("24050"));   // ★부스트: 이번 활성화 부스트 +1장(아이콘 1)
                g.EncounterDeck.Add(g.NewCard("24013"));   // 추가 부스트(아이콘 1)
                int boostsBefore = ui.BoostDetails.Count;
                int idBefore = g.Identity.Damage;
                g.MinionAttack(piledriver);
                Check(ui.BoostDetails.Count == boostsBefore + 2,
                    "P3 추가 부스트 — 활성화 중인 악당 하수인이 2장 받음",
                    boostsBefore + "→" + ui.BoostDetails.Count);
                Check(g.Identity.Damage == idBefore + 4 && g.VillainExtraBoostCards == 0,
                    "P3 추가 부스트 — 공격력 2+아이콘 2=4, 빌런에게 이월 없음",
                    "id " + idBefore + "→" + g.Identity.Damage);
            }

            // P4 캘빈 자보(24034) 결정 — 일상 형태여도 하이드는 암약이 아니라 +2 압살 공격을 유지한다.
            {
                Game g = NewSetup(ui, "the_hood", Difficulty.Normal, null, "spider-man", 23);
                g.Form = Form.AlterEgo;
                foreach (Card c in g.Hand.ToList()) g.DiscardFromHand(c);
                Card hyde = g.NewCard("24035");
                hyde.Zone = Zone.Play; hyde.MaxHp = hyde.Def.Hp; hyde.EngagedWith = g.Active;
                g.Minions.Add(hyde);
                Card calvin = g.NewCard("24034");
                int threatBefore = g.Threat;
                int idBefore = g.Identity.Damage;
                g.ResolveEncounter(calvin);
                Check(g.Identity.Damage == idBefore + 5 && g.Threat == threatBefore,
                    "P4 캘빈 자보 — 일상 형태에서도 하이드 공격 3+2=5, 암약 없음",
                    "id " + idBefore + "→" + g.Identity.Damage + ", threat " + threatBefore + "→" + g.Threat);
                Check(!g.Minions.Contains(calvin), "P4 캘빈 자보 — 이 카드는 버려진다");
            }

            // P5 뒤집힘(2026-12-24) — 군중 심리(24051)에서 소진한 교전 하수인도 공격한다.
            {
                Game g = NewSetup(ui, "the_hood", Difficulty.Normal, null, "spider-man", 23);
                g.Form = Form.Hero;
                foreach (Card c in g.Hand.ToList()) g.DiscardFromHand(c);
                g.Villain.Status |= Status.Stunned;   // 빌런 공격은 기절로 취소시켜 하수인만 본다
                Card beetle = g.NewCard("24043");
                beetle.Zone = Zone.Play; beetle.MaxHp = beetle.Def.Hp;
                beetle.EngagedWith = g.Active; beetle.Exhausted = true;
                g.Minions.Add(beetle);
                g.EncounterDeck.Clear();
                g.EncounterDeck.Add(g.NewCard("24008"));   // 쇄도 공개분(망토 장착, 피해 없음)
                int idBefore = g.Identity.Damage;
                g.ResolveTreachery(g.NewCard("24051"));
                Check(g.Identity.Damage > idBefore && beetle.Exhausted,
                    "P5 군중 심리 — 소진한 하수인도 카드 효과 공격, 소진 유지",
                    "id " + idBefore + "→" + g.Identity.Damage);
            }

            // 번역·데이터 — 24049b textEn 줄바꿈.
            Check(CardDatabase.All["24049b"].TextEn.Contains(
                    "<b><i>Expert Mode Only.</i></b>\nPermanent. Setup.\nEach enemy gains steady."),
                "데이터 24049b — textEn 줄바꿈 복원");
        }
    }
}
