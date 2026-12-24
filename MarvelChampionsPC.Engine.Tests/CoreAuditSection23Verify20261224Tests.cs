using System.Linq;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>전수조사 구간23 재검수 (2026-12-24) — 남은 구멍 수정 확인.</summary>
    public static partial class Program
    {
        private static void CoreAuditSection23Verify20261224(StubUi ui)
        {
            Section("전수조사 구간23 재검수 (2026-12-24)");
            ui.MultiChooser = null; ui.PayOverride = null;
            ui.Chooser = p => p.Mode == ChoiceMode.Defense ? p.IndexOfTag("none")
                            : p.Cancelable ? -1 : 0;

            // 군중 심리(24051) 일상 — 지정 7장 버리기는 덱이 도중 비면 멈춘다.
            {
                Game g = NewSetup(ui, "the_hood", Difficulty.Normal, null, "spider-man", 23);
                g.Form = Form.AlterEgo;
                g.Minions.Clear();
                g.EncounterDeck.Clear(); g.EncounterDiscard.Clear();
                Card shocker = g.NewCard("24045");
                g.EncounterDeck.Add(shocker);
                g.EncounterDeck.Add(g.NewCard("01124"));
                g.EncounterDeck.Add(g.NewCard("01124"));
                int accel = g.MainAccel;
                g.ResolveTreachery(g.NewCard("24051"));
                Check(g.Minions.Contains(shocker),
                    "군중 심리 — 버린 첫 하수인이 교전 상태로 등장");
                // 버린 더미 1장은 군중 심리 카드 자체다.
                Check(g.EncounterDeck.Count == 2 && g.EncounterDiscard.Count == 1
                        && g.MainAccel == accel + 1,
                    "군중 심리 — 덱이 비면 멈추고 재섞기+가속만 (이어 버리지 않음)",
                    "deck=" + g.EncounterDeck.Count + " discard=" + g.EncounterDiscard.Count
                        + " accel " + accel + "→" + g.MainAccel);
            }

            // 반칙 — 지정 장수 버리기는 덱이 도중 비면 멈추고, 재섞기로 덱에
            // 돌아간 카드도 뒷면 조우 카드로 받을 수 있다(복제 없음).
            {
                Game g = NewSetup(ui, "the_hood", Difficulty.Normal, null, "spider-man", 23);
                g.EncounterDeck.Clear(); g.EncounterDiscard.Clear();
                Card energy = g.NewCard("01088");   // 더 후드 세트 아님
                g.EncounterDeck.Add(energy);
                g.EncounterDiscard.Add(g.NewCard("01124"));
                int facedown = g.Active.FacedownEncounters.Count;
                int given = g.HoodFoulPlay(g.Active, 2, 2, "시험");
                Check(given == 1 && g.Active.FacedownEncounters.Count == facedown + 1
                        && g.Active.FacedownEncounters.Contains(energy),
                    "반칙 — 1장만 버려지고 그 카드를 뒷면으로 받음");
                Check(!g.EncounterDeck.Contains(energy) && g.EncounterDeck.Count == 1,
                    "반칙 — 받은 카드가 덱에 복제되지 않음",
                    "deck=" + g.EncounterDeck.Count);
            }

            // 그림 형제(24018) — 시작 시 덱이 비어 있으면 재섞기+가속만 하고
            // 탐색은 종료한다(새 덱에서 장착을 찾아 공개하지 않는다).
            {
                Game g = NewSetup(ui, "the_hood", Difficulty.Normal, null, "spider-man", 23);
                g.Form = Form.Hero;
                Card grimm = g.NewCard("24018");
                grimm.Zone = Zone.Play; grimm.MaxHp = grimm.Def.Hp;
                grimm.EngagedWith = g.Active; g.Minions.Add(grimm);
                g.EncounterDeck.Clear(); g.EncounterDiscard.Clear();
                Card pellet = g.NewCard("24019");
                g.EncounterDiscard.Add(pellet);
                g.EncounterDiscard.Add(g.NewCard("01124"));
                int accel = g.MainAccel;
                g.HoodBeforeMinionActivation(grimm);
                Check(g.EncounterDeck.Contains(pellet) && g.MainAccel == accel + 1,
                    "그림 형제 — 빈 덱이면 재섞기+가속만, 장착 공개 없음",
                    "deck=" + g.EncounterDeck.Count + " accel " + accel + "→" + g.MainAccel);
            }

            // 십자포화(24028) — 시작 시 빈 덱이면 크루를 새 덱에서 찾지 않는다.
            {
                Game g = NewSetup(ui, "the_hood", Difficulty.Normal, null, "spider-man", 23);
                g.Minions.Clear();
                g.EncounterDeck.Clear(); g.EncounterDiscard.Clear();
                Card fear = g.NewCard("24027");   // [[크로스파이어 크루]]
                g.EncounterDiscard.Add(fear);
                g.EncounterDiscard.Add(g.NewCard("01124"));
                int accel = g.MainAccel;
                g.ResolveTreachery(g.NewCard("24028"));
                Check(!g.Minions.Contains(fear) && g.EncounterDeck.Contains(fear)
                        && g.MainAccel == accel + 1,
                    "십자포화 — 빈 덱이면 재섞기+가속만, 크루 공개 없음");
            }

            // 파멸(24030) — 시작 시 빈 덱이면 부가 음모를 새 덱에서 찾지 않고
            // 위협 2만 놓는다.
            {
                Game g = NewSetup(ui, "the_hood", Difficulty.Normal, null, "spider-man", 23);
                g.SideSchemes.Clear();
                g.EncounterDeck.Clear(); g.EncounterDiscard.Clear();
                Card ambition = g.NewCard("24011");
                g.EncounterDiscard.Add(ambition);
                g.EncounterDiscard.Add(g.NewCard("01124"));
                int main = g.Threat; int accel = g.MainAccel;
                g.ResolveTreachery(g.NewCard("24030"));
                Check(!g.SideSchemes.Contains(ambition) && g.EncounterDeck.Contains(ambition)
                        && g.Threat == main + 3 && g.MainAccel == accel + 1,
                    "파멸 — 빈 덱이면 재섞기+가속+선동 1+위협 2, 부가 음모 공개 없음",
                    "main " + main + "→" + g.Threat);
            }

            // HoodControlledCards — 내 캐릭터에 붙었어도 조종자가 다른
            // 플레이어면 "you control"이 아니고, 남의 캐릭터에 붙은 내 카드는 포함.
            {
                Game g = NewDuo(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man", "bwid");
                Card theirs = g.NewCard("01035");
                theirs.Zone = Zone.Play; theirs.Host = g.Players[0].Identity;
                theirs.Owner = g.Players[1];
                g.Players[0].Identity.Attachments.Add(theirs);
                Card mine = g.NewCard("01035");
                mine.Zone = Zone.Play; mine.Host = g.Players[1].Identity;
                mine.Owner = g.Players[0];
                g.Players[1].Identity.Attachments.Add(mine);
                var pool = g.HoodControlledCards(CardType.Upgrade);
                Check(!pool.Contains(theirs) && pool.Contains(mine),
                    "조종 카드 — 장착 위치가 아니라 조종자로 판정");
            }

            // 모킹버드 피해 방지 — 확립된 지배력(24007) 반칙은 정상 발동한다.
            // 2026-12-24 사용자 정정으로 옛 기대값(반칙 없음)을 교체했다: 모킹버드는
            // 공격 취소가 아니라 피해 방지라 활성화 뒤 효과까지 전부 진행된다.
            {
                Game g = NewSetup(ui, "the_hood", Difficulty.Normal, null, "spider-man", 23);
                g.Form = Form.Hero;
                Card dom = g.NewCard("24007");
                dom.Zone = Zone.Play; dom.Host = g.Identity;
                g.Identity.Attachments.Add(dom);
                Card mb = g.NewCard("04004");
                mb.Zone = Zone.Play; mb.MaxHp = mb.Def.Hp; g.Play.Add(mb);
                if (g.Hand.Count == 0)
                {
                    Card e = g.NewCard("01088"); e.Zone = Zone.Hand; g.Hand.Add(e);
                }
                g.EncounterDeck.Clear();
                g.EncounterDeck.Add(g.NewCard("01088"));   // 부스트 카드
                g.EncounterDeck.Add(g.NewCard("01088"));   // 반칙으로 받을 카드
                int facedown = g.Active.FacedownEncounters.Count;
                int dmg = g.Identity.Damage;
                ui.Chooser = p => p.Title == "모킹버드" ? 0
                    : p.Mode == ChoiceMode.Defense ? p.IndexOfTag("none")
                    : p.Cancelable ? -1 : 0;
                ui.PayOverride = r =>
                {
                    var res = new PaymentResult();
                    if (r.Options.Count > 0) res.Used.Add(r.Options[0]);
                    return res;
                };
                g.VillainAttacks("시험 공격");
                ui.PayOverride = null;
                ui.Chooser = p => p.Mode == ChoiceMode.Defense ? p.IndexOfTag("none")
                                : p.Cancelable ? -1 : 0;
                Check(g.Hand.Contains(mb) && g.Identity.Damage == dmg,
                    "모킹버드 — 피해만 방지되고 손으로 복귀");
                Check(g.LastVillainAttackMade,
                    "모킹버드 — 공격은 이루어진 것");
                Check(g.Active.FacedownEncounters.Count == facedown + 1,
                    "모킹버드 — 확립된 지배력 반칙 정상 발동",
                    facedown + "→" + g.Active.FacedownEncounters.Count);
            }

            // 창고 지구(24063) 이탈 — 견고함을 잃어 대기 기절 카드가 상태가 된다.
            {
                Game g = NewSetup(ui, "the_hood", Difficulty.Normal, null, "spider-man", 23);
                Card warehouse = g.NewCard("24063");
                warehouse.Zone = Zone.Play; g.Play.Add(warehouse);
                g.Villain.StunCards = 1;
                g.DiscardFromPlay(warehouse, "시험");
                Check(g.Villain.Stunned,
                    "창고 지구 버림 — 견고함 상실로 기절 상태 전환");
            }
            {
                Game g = NewSetup(ui, "the_hood", Difficulty.Normal, null, "spider-man", 23);
                Card warehouse = g.NewCard("24063");
                warehouse.Zone = Zone.Play; g.Play.Add(warehouse);
                g.Villain.StunCards = 1;
                g.PutEnvironment(g.NewCard("24060"));   // 다른 [[배경]]이 밀어냄
                Check(!g.Play.Contains(warehouse) && g.Villain.Stunned,
                    "창고 지구 밀려남 — 견고함 상실로 기절 상태 전환");
            }

            // 억제되지 않은 야망(24011) 본문 무효 — 빌런 페이즈 시작 반칙 없음.
            {
                Game g = NewSetup(ui, "the_hood", Difficulty.Normal, null, "spider-man", 23);
                Card ambition = g.NewCard("24011");
                ambition.Zone = Zone.Play; ambition.Threat = 4;
                g.SideSchemes.Add(ambition);
                g.VivianBlankedCards.Add(ambition);
                int facedown = g.Active.FacedownEncounters.Count;
                g.HoodVillainPhaseBegin();
                Check(g.Active.FacedownEncounters.Count == facedown,
                    "억제되지 않은 야망 — 본문 무효면 반칙 없음");
            }

            // 도시 전체의 위기(24059) — 본문 무효 부가 음모의 공개될 때는
            // 처리하지 않고 위협 2 폴백으로 간다.
            {
                Game g = NewSetup(ui, "the_hood", Difficulty.Normal, null, "spider-man", 23);
                Card scheme = g.NewCard("24033");   // 공개될 때: 미스터 하이드 탐색
                scheme.Zone = Zone.Play; scheme.Threat = 5;
                g.SideSchemes.Add(scheme);
                g.VivianBlankedCards.Add(scheme);
                int main = g.Threat;
                g.ResolveTreachery(g.NewCard("24059"));
                Check(g.Threat == main + 2 && scheme.Threat == 7,
                    "도시 전체의 위기 — 본문 무효 음모는 위협 2 폴백",
                    "main " + main + "→" + g.Threat + ", scheme=" + scheme.Threat);
            }

            // 전면 분쇄(24054) ★부스트 취소 — 압살을 주지 않는다.
            {
                Game g = NewSetup(ui, "the_hood", Difficulty.Normal, null, "spider-man", 23);
                Card boost = g.NewCard("24054");
                g.BoostCards.Clear(); g.BoostCards.Add(boost);
                g.LastBoostKind = BoostKind.Attack;
                Check(g.Wave4BBoostGrantsOverkill(),
                    "전면 분쇄 ★부스트 — 공격이면 압살");
                g.CancelBoostAbilityOf(boost);
                Check(!g.Wave4BBoostGrantsOverkill(),
                    "전면 분쇄 ★부스트 — 취소되면 압살 없음");
                g.BoostCards.Clear();
            }

            // 장착 업그레이드 자연 준비 — Play 목록에 없어도 준비된다.
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man", 23);
                Card upgrade = g.NewCard("01035");
                upgrade.Zone = Zone.Play; upgrade.Host = g.Identity;
                upgrade.Exhausted = true;
                g.Identity.Attachments.Add(upgrade);
                g.EndOfPlayerPhase();
                Check(!upgrade.Exhausted,
                    "자연 준비 — 장착 업그레이드도 준비됨");
            }

            // ★Boost 영문 줄 복원 (17장).
            {
                Game g = NewSetup(ui, "the_hood", Difficulty.Normal, null, "spider-man", 23);
                string[] codes = { "24009", "24012", "24017", "24018", "24023", "24025",
                    "24029", "24032", "24043", "24044", "24045", "24046", "24047",
                    "24052", "24054", "24059", "24069" };
                Check(codes.All(c => (g.NewCard(c).Def.TextEn ?? "").Contains("[star] <b>Boost</b>")),
                    "★Boost 영문 줄 17장 복원");
            }
        }
    }
}
