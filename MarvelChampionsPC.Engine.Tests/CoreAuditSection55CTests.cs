using System.Collections.Generic;
using System.Linq;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>
    /// 전수조사 구간55 묶음3 — 확정 E9~E11 + 판단 P1~P4 (2026-12-25).
    /// E9 56071 관통 플래그는 공격 취소 시에도 해제 · E10 PC 일상 행동 버튼 ·
    /// E11 모바일 사용 완료 표시(LimitRegistry 공용 한도) ·
    /// P1 방어 라벨 창/동료 대상 defended 처리(RRG p.15 확정, 현행 유지) ·
    /// P2 "a Hulkling card" = 헐클링 세트 소속(현행 유지) ·
    /// P3 형태 변환 1장 제한은 일상 형태 PlayBlock + 히어로 교체 허용 ·
    /// P4 56057 슈퍼 스크럴 없으면 빌런 장착 폴백 없이 아무 일 없음.
    /// </summary>
    public static partial class Program
    {
        private static Card S55CPlay(Game g, string code)
        {
            Card c = g.NewCard(code);
            c.Zone = Zone.Play;
            c.Owner = g.Active;
            c.MaxHp = c.Def.Hp;
            if (c.Def.DefaultCounters > 0) c.Counters = c.Def.DefaultCounters;
            g.Play.Add(c);
            return c;
        }

        private static Card S55CHand(Game g, string code)
        {
            Card c = g.NewCard(code);
            c.Zone = Zone.Hand;
            c.Owner = g.Active;
            g.Hand.Add(c);
            return c;
        }

        private static void CoreAuditSection55C20261225(StubUi ui)
        {
            Section("전수조사 구간55 묶음3 E9~E11+P1~P4 (2026-12-25)");
            ui.MultiChooser = null; ui.PayOverride = null;
            ui.Chooser = p =>
            {
                int none = p.Options.FindIndex(o => (o.Tag as string) == "none");
                if (none >= 0 && p.Title.Contains("방어")) return none;
                return 0;
            };

            // ── E9 — 56071 초음속 펀치: 기절로 공격이 취소돼도 관통 플래그 해제.
            {
                Game g = NewSetup(ui, "iron_man_leader", Difficulty.Normal, "mighty_avengers", "spider-man", 55);
                g.Form = Form.Hero;
                g.Hand.Clear();
                if (g.W102VillainSchBonus() == 0)
                {
                    Card tech = g.NewCard("56065");
                    tech.Zone = Zone.Play;
                    tech.Host = g.Villain;
                    g.Villain.Attachments.Add(tech);
                }
                g.Villain.Status |= Status.Stunned;
                g.W102Treachery(g.NewCard("56071"));
                Check(!g.W102PiercingNextVillainAttack,
                    "E9 기절로 공격 취소 시 관통 플래그 해제(다음 공격으로 안 샘)");
                Check(g.Identity.Damage == 0 && !g.Villain.Stunned,
                    "E9 취소된 공격은 피해 없음·기절 제거",
                    "dmg=" + g.Identity.Damage + " stunned=" + g.Villain.Stunned);
            }
            // ── E9 — 정상 공격 뒤에도 플래그 해제(기존 경로 유지).
            {
                Game g = NewSetup(ui, "iron_man_leader", Difficulty.Normal, "mighty_avengers", "spider-man", 55);
                g.Form = Form.Hero;
                g.Hand.Clear();
                if (g.W102VillainSchBonus() == 0)
                {
                    Card tech = g.NewCard("56065");
                    tech.Zone = Zone.Play;
                    tech.Host = g.Villain;
                    g.Villain.Attachments.Add(tech);
                }
                g.W102Treachery(g.NewCard("56071"));
                Check(!g.W102PiercingNextVillainAttack,
                    "E9 정상 공격이 끝난 뒤 관통 플래그 해제");
            }

            // ── E10/E11 — PC 버튼·모바일 사용 표시 정적 확인 + 공용 한도 동작.
            {
                string mainWindow = System.IO.File.Exists("MarvelChampionsPC/Ui/MainWindow.cs")
                    ? System.IO.File.ReadAllText("MarvelChampionsPC/Ui/MainWindow.cs") : "";
                Check(mainWindow.Contains("case \"56001b\"") && mainWindow.Contains("case \"56029b\""),
                    "E10 PC AbilityButtons에 56001b·56029b 일상 행동 버튼 존재");
                string snapshot = System.IO.File.Exists("MarvelChampionsPC.Mobile/Bridge/BoardSnapshot.cs")
                    ? System.IO.File.ReadAllText("MarvelChampionsPC.Mobile/Bridge/BoardSnapshot.cs") : "";
                Check(snapshot.Contains("case \"56001b\"") && snapshot.Contains("case \"56029b\""),
                    "E11 모바일 PowerUsedOf에 56001b·56029b 사용 표시 존재");
                Check(MarvelChampionsPC.Engine.Cards.LimitRegistry.ForAbility("56001b", "undercover-work") != null &&
                      MarvelChampionsPC.Engine.Cards.LimitRegistry.ForAbility("56029b", "shape-changer") != null,
                    "E11 LimitRegistry에 56001b·56029b 라운드당 1회 등록");
            }
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "tigra", 55);
                g.Form = Form.AlterEgo;
                g.Hand.Clear();
                var rule = MarvelChampionsPC.Engine.Cards.LimitRegistry.ForAbility("56001b", "undercover-work");
                Check(g.LimitUsage.CanUse(rule, g.Identity, g.Active),
                    "E11 잠복 근무 사용 전에는 한도 여유");
                g.AlterEgoSpecial();
                Check(g.Hand.Any(c => c.Def.Code == "56007"),
                    "E10 잠복 근무: 사냥당함을 찾아 손에 넣음");
                Check(!g.LimitUsage.CanUse(rule, g.Identity, g.Active),
                    "E11 잠복 근무 사용 뒤 공용 한도 소진(모바일 사용 완료 표시 근거)");
                int handBefore = g.Hand.Count;
                g.AlterEgoSpecial();
                Check(g.Hand.Count == handBefore,
                    "E11 같은 라운드 잠복 근무 재사용 불가");
            }
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "hulkling", 55);
                g.Form = Form.AlterEgo;
                g.Hand.Clear();
                var rule = MarvelChampionsPC.Engine.Cards.LimitRegistry.ForAbility("56029b", "shape-changer");
                g.AlterEgoSpecial();
                Check(g.Hand.Any(c => g.HasTrait(c, "Shapeshift")),
                    "E10 형태 변환자: 형태 변환 업그레이드를 찾아 손에 넣음");
                Check(!g.LimitUsage.CanUse(rule, g.Identity, g.Active),
                    "E11 형태 변환자 사용 뒤 공용 한도 소진");
            }

            // ── P1 — 동료가 직접 대상인 공격에서도 방어 라벨 제시·defended 기록.
            //    원문 "When an enemy attacks"(attacks you 아님) + RRG p.15:
            //    방어자가 없던 공격에서 방어 라벨을 쓰면 아이덴티티가 방어한 것이다.
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "hulkling", 55);
                g.Form = Form.Hero;
                g.Hand.Clear();
                Card ally = S55CPlay(g, "56030");   // 위칸(동료 대상)
                ally.MaxHp = 10;
                S55CHand(g, "56038");
                S55CHand(g, "01088");
                int villainDmgBefore = g.Villain.Damage;
                ui.Chooser = p =>
                {
                    int pick = p.Options.FindIndex(o => o.Label.Contains("중장갑 방어"));
                    if (pick >= 0) return pick;
                    int none = p.Options.FindIndex(o => (o.Tag as string) == "none");
                    return none >= 0 ? none : 0;
                };
                g.AttackPlayer(3, false, false, "테스트 공격", true, g.Villain, ally);
                Check(g.Villain.Damage > villainDmgBefore,
                    "P1 동료 대상 공격에서도 중장갑 방어 제시·사용(적에게 방어만큼 피해)",
                    "villainDmg " + villainDmgBefore + "→" + g.Villain.Damage);
                Check(!g.LastAttackUndefended,
                    "P1 방어 라벨 사용 시 방어한 공격으로 기록(defended)");
                Check(g.Identity.Tough,
                    "P1 동료 대상 공격 뒤에도 중장갑 방어 강인함 부여");
                ui.Chooser = p =>
                {
                    int none = p.Options.FindIndex(o => (o.Tag as string) == "none");
                    if (none >= 0 && p.Title.Contains("방어")) return none;
                    return 0;
                };
            }

            // ── P2 — "a Hulkling card"는 헐클링 세트 소속 카드다.
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "hulkling", 55);
                g.Form = Form.AlterEgo;
                g.Hand.Clear();
                Card residence = S55CPlay(g, "56031");
                Card hulklingCard = g.NewCard("56037");   // 형태 변환 일격(헐클링 세트)
                hulklingCard.Zone = Zone.Discard;
                hulklingCard.Owner = g.Active;
                g.Discard.Add(hulklingCard);
                Card tigraCard = g.NewCard("56008");      // 이빨과 발톱(티그라 세트)
                tigraCard.Zone = Zone.Discard;
                tigraCard.Owner = g.Active;
                g.Discard.Add(tigraCard);
                g.Identity.Damage = 2;
                g.W101Activate(residence);
                Check(g.Deck.Contains(hulklingCard) && g.Discard.Contains(tigraCard),
                    "P2 알트먼 거주지: 헐클링 세트 카드만 덱에 섞음");
                Check(g.Identity.Damage == 0,
                    "P2 알트먼 거주지: 테디 알트먼 피해 2 치료");
            }
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "hulkling", 55);
                g.Form = Form.Hero;
                g.Hand.Clear();
                S55CPlay(g, "56036");   // 외계 신체
                var opts = new List<ResourceOption>();
                g.W101AddResourceOptions(opts, g.NewCard("56037"));
                Check(opts.Any(o => o.Source == "w101alien" && o.Value == 2),
                    "P2 외계 신체: 헐클링 카드 지불이면 [wild] 2개");
                opts.Clear();
                g.W101AddResourceOptions(opts, g.NewCard("56008"));
                Check(opts.Any(o => o.Source == "w101alien" && o.Value == 1),
                    "P2 외계 신체: 다른 세트 카드 지불이면 [wild] 1개");
            }

            // ── P3 — 형태 변환 1장 제한: 일상 형태에서는 두 번째 형태 차단,
            //    히어로 형태에서는 교체(강제 반응이 다른 형태를 버림) 허용.
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "hulkling", 55);
                g.Hand.Clear();
                Card winged = S55CPlay(g, "56032");
                Card hulkShape = S55CHand(g, "56033");
                g.Form = Form.AlterEgo;
                Check(g.W101PlayBlock(hulkShape) != null,
                    "P3 일상 형태에서 두 번째 형태 변환 업그레이드 플레이 차단");
                g.Form = Form.Hero;
                Check(g.W101PlayBlock(hulkShape) == null,
                    "P3 히어로 형태에서는 형태 교체 플레이 허용(강제 반응이 정리)");
                g.Form = Form.AlterEgo;
                g.VivianBlankedCards.Add(g.Identity);
                Check(g.W101PlayBlock(hulkShape) == null,
                    "P3 아이덴티티 본문이 무효면 1장 제한도 꺼짐");
                g.VivianBlankedCards.Remove(g.Identity);

                // 효과로 들어온 경우에도 1장만 남는다. 준비는 히어로 면만.
                Card entered = S55CPlay(g, "56033");
                g.Identity.Exhausted = true;
                g.W101OnShapeshiftEntered(entered, g.Active);
                Check(!g.Play.Contains(winged) && g.Play.Contains(entered),
                    "P3 형태가 들어오면 다른 형태를 버려 1장만 유지");
                Check(g.Identity.Exhausted,
                    "P3 일상 형태에서는 선택한 형태 준비가 일어나지 않음");
                Card armored = S55CPlay(g, "56034");
                g.Form = Form.Hero;
                g.W101OnShapeshiftEntered(armored, g.Active);
                Check(!g.Play.Contains(entered) && !g.Identity.Exhausted,
                    "P3 히어로 형태에서는 다른 형태 버림 + 헐클링 준비");
            }

            // ── P4 — 56057 슈퍼 스크럴을 못 찾으면 아무 일 없음(빌런 장착 없음).
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "hulkling", 55);
                g.Form = Form.AlterEgo;
                g.Hand.Clear();
                g.EncounterDeck.RemoveAll(c => c.Def.Code == "56055");
                g.EncounterDiscard.RemoveAll(c => c.Def.Code == "56055");
                Card attach = g.NewCard("56057");
                g.AttachEncounter(attach);
                Check(!g.Villain.Attachments.Contains(attach),
                    "P4 슈퍼 스크럴 없으면 빌런에게 장착하지 않음");
                Check(g.EncounterDiscard.Contains(attach) && g.Identity.Damage == 0,
                    "P4 판타스틱 파워는 조우 버린 더미로 가고 아무 일 없음");
            }
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "hulkling", 55);
                g.Form = Form.AlterEgo;
                g.Hand.Clear();
                Card skrull = g.NewCard("56055");
                skrull.Zone = Zone.EncounterDiscard;
                g.EncounterDiscard.Add(skrull);
                Card attach = g.NewCard("56057");
                g.AttachEncounter(attach);
                Check(g.Minions.Contains(skrull) && skrull.Attachments.Contains(attach),
                    "P4 슈퍼 스크럴을 찾으면 교전으로 놓고 장착(정상 경로 유지)");
            }
        }
    }
}
