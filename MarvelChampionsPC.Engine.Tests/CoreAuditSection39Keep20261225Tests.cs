using System;
using System.Collections.Generic;
using System.Linq;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.EngineTests
{
    public static partial class Program
    {
        private static Card S39Attach(Game g, Card host, string code)
        {
            Card a = g.NewCard(code);
            a.Zone = Zone.Play;
            a.Host = host;
            host.Attachments.Add(a);
            return a;
        }

        private static Card S39Minion(Game g, string code)
        {
            Card m = g.NewCard(code);
            m.Zone = Zone.Play;
            m.MaxHp = m.Def.Hp;
            m.EngagedWith = g.Active;
            g.Minions.Add(m);
            return m;
        }

        private static void CoreAuditSection39Keep20261225(StubUi ui)
        {
            Section("전수조사 구간39 확정·판단·근사 킵 (2026-12-25)");
            ui.MultiChooser = null; ui.PayOverride = null; ui.Chooser = p => 0;

            // E2 기세 공개 장착+모멘텀 / E1 공격 뒤 반응으로 자원 내고 버리기
            {
                Game g = NewSetup(ui, "juggernaut", Difficulty.Normal, "black_tom_cassidy", "domino", 39);
                int mom0 = g.W72Momentum;
                Card steam = g.NewCard("40123");
                Check(g.W72Attach(steam) && steam.Host == g.Villain, "E2 40123 저거너트에게 장착");
                Check(g.W72Momentum == mom0 + 1, "E2 40123 공개 모멘텀 +1", g.W72Momentum + "/" + mom0);
                g.Form = Form.Hero;
                while (g.Hand.Count < 5 && g.Deck.Count > 0)
                {
                    Card c = g.Deck[0]; g.Deck.RemoveAt(0); c.Zone = Zone.Hand; g.Hand.Add(c);
                }
                int hand0 = g.Hand.Count;
                ui.Chooser = p =>
                {
                    int none = p.Options.FindIndex(o => o.Label.Contains("그냥 맞는다"));
                    if (none >= 0) return none;
                    if (p.Title == "기세") return 0;
                    return p.Options.Count - 1;
                };
                g.AttackPlayer(3, false, false, "저거너트", true, g.Villain);
                ui.Chooser = p => 0;
                Check(g.Identity.Damage >= 3, "E1 저거너트 공격 피해 3", g.Identity.Damage.ToString());
                Check(!g.Villain.Attachments.Contains(steam), "E1 40123 자원 내고 버려짐");
                Check(g.Hand.Count < hand0, "E1 자원 지불로 손패 감소(2자원 카드 포함)", g.Hand.Count + "/" + hand0);
            }

            // E3 노출된 저거너트 — 카드 효과 암약 뒤에도 모멘텀+뒤집기
            {
                Game g = NewSetup(ui, "juggernaut", Difficulty.Normal, "black_tom_cassidy", "domino", 39);
                g.W72FlipHelmet(true);
                int mom0 = g.W72Momentum;
                g.VillainScheming("전진");
                Check(g.W72Momentum == mom0 + 1, "E3 40122b 카드 효과 암약 뒤 모멘텀 +1",
                    g.W72Momentum + "/" + mom0);
                Check(g.Villain.Attachments.Any(a => a.Def.Code == "40122a"),
                    "E3 40122b 암약 뒤 투구로 뒤집힘");
            }

            // E4 단계 전환 모멘텀 승계 (+공개 모멘텀)
            {
                Game g = NewSetup(ui, "juggernaut", Difficulty.Normal, "black_tom_cassidy", "domino", 39);
                g.Villain.Counters = 3;
                g.AdvanceVillain();
                Check(g.Villain.Def.Code == "40119", "E4 저거너트 (II) 등장", g.Villain.Def.Code);
                Check(g.W72Momentum == 4, "E4 모멘텀 3 승계 + 공개 1 = 4", g.W72Momentum.ToString());
            }

            // E5 2P 다른 플레이어 동료가 공격 대상이면 그 동료가 맞는다
            {
                var g = new Game(ui, 39);
                g.NewGame(new GameSetup("rhino", Difficulty.Normal, "bomb_scare", "domino")
                    { PlayerCount = 2, HeroKey2 = "cable" });
                Card ally = g.NewCard("40130");
                ally.Zone = Zone.Play; ally.MaxHp = 3; ally.Owner = g.Players[0];
                g.Players[0].Play.Add(ally);
                ui.Chooser = p =>
                {
                    int none = p.Options.FindIndex(o => o.Label.Contains("그냥 맞는다"));
                    return none >= 0 ? none : p.Options.Count - 1;
                };
                using (g.As(g.Players[1]))
                {
                    g.Form = Form.Hero;
                    g.AttackPlayer(2, false, false, "미스터 시니스터", true, g.Villain, ally);
                }
                ui.Chooser = p => 0;
                Check(ally.Damage == 2, "E5 타 플레이어 동료가 피해 2", ally.Damage.ToString());
                Check(g.Players[1].Identity.Damage == 0, "E5 활성 플레이어 아이덴티티는 안 맞음",
                    g.Players[1].Identity.Damage.ToString());
            }

            // E6 침착 보관 카드도 놓인 상태 카드 / 중복은 놓이지 않아 반응 없음
            {
                Game g = NewSetup(ui, "mister_sinister", Difficulty.Normal, "nasty_boys", "domino", 39);
                S39Attach(g, g.Villain, "40155");   // 괴력 침착
                int t0 = g.Threat;
                g.AddStatus(g.Villain, Status.Stunned, "기절");
                Check(g.Villain.StunCards == 1 && !g.Villain.Stunned, "E6 침착 기절 카드 1장 보관");
                Check(g.Threat == t0 + 1, "E6 보관 카드에도 시니스터 위협 +1", g.Threat + "/" + t0);
                g.AddStatus(g.Villain, Status.Stunned, "기절");
                Check(g.Villain.Stunned && g.Threat == t0 + 2, "E6 두 번째 기절 카드에도 위협 +1",
                    g.Threat + "/" + t0);
                g.AddStatus(g.Villain, Status.Stunned, "기절");
                Check(g.Threat == t0 + 2, "E6 이미 기절이면 더 놓이지 않아 위협 없음",
                    g.Threat + "/" + t0);
            }

            // E7 사이토락의 화신 전문가 선동 1
            {
                Game g = NewSetup(ui, "juggernaut", Difficulty.Expert, "black_tom_cassidy", "domino", 39);
                int t0 = g.Threat;
                int atk = g.VillainAtk;
                g.ResolveEncounter(g.NewCard("40129"));
                Check(g.Threat == t0 + atk + 1, "E7 40129 전문가 위협 = ATK + 선동 1",
                    g.Threat + "/" + t0 + "+" + atk);
            }

            // E8 시니스터 전문가 셋업 — 2B 시작 위협 + 공개 위협, 2P 중복 없음
            {
                Game g = NewSetup(ui, "mister_sinister", Difficulty.Expert, "nasty_boys", "domino", 39);
                Check(g.Villain.Def.Code == "40137", "E8 전문가 시작 빌런 (II)", g.Villain.Def.Code);
                Check(g.Threat == 3, "E8 1P 시작 위협 3 (2B 1 + 공개 2)", g.Threat.ToString());
                var g2 = new Game(ui, 39);
                g2.NewGame(new GameSetup("mister_sinister", Difficulty.Expert, "nasty_boys", "domino")
                    { PlayerCount = 2, HeroKey2 = "cable" });
                Check(g2.Threat == 6, "E8 2P 시작 위협 6 (중복 실행 없음)", g2.Threat.ToString());
            }

            // E9 스트라이프 전문가 2P 셋업 — 각자 사이오닉 장착 1장
            {
                var g = new Game(ui, 39);
                g.NewGame(new GameSetup("stryfe", Difficulty.Expert, "extreme_measures", "domino")
                    { PlayerCount = 2, HeroKey2 = "cable" });
                foreach (PlayerState p in g.Players)
                {
                    int n = p.Identity.Attachments.Count(a => a.Def != null &&
                        new[] { "40169", "40170", "40171", "40172", "40173" }.Contains(a.Def.Code));
                    Check(n == 1, "E9 " + p.Label + " 사이오닉 장착 1장", n.ToString());
                }
            }

            // E10 ★부스트 취소 뒤 관통·압살 잔존 없음
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider_man", 39);
                g.BoostCards.Clear(); g.LastBoostKind = BoostKind.Attack;
                Card ramrod = g.NewCard("40114"); g.BoostCards.Add(ramrod);
                Check(g.W72AttackPiercing(g.Villain), "E10 40114 ★부스트 관통");
                g.CancelBoostAbilityOf(ramrod);
                Check(!g.W72AttackPiercing(g.Villain), "E10 40114 취소 뒤 관통 없음");
                g.BoostCards.Clear();
                Card high = g.NewCard("40154"); g.BoostCards.Add(high);
                Check(g.W72AttackPiercing(g.Villain), "E10 40154 ★부스트 관통");
                g.CancelBoostAbilityOf(high);
                Check(!g.W72AttackPiercing(g.Villain), "E10 40154 취소 뒤 관통 없음");
                g.BoostCards.Clear();
                Card ahead = g.NewCard("40162"); g.BoostCards.Add(ahead);
                Check(g.EnemyAttackHasOverkill(g.Villain), "E10 40162 ★부스트 압살");
                g.CancelBoostAbilityOf(ahead);
                Check(!g.EnemyAttackHasOverkill(g.Villain), "E10 40162 취소 뒤 압살 없음");
                g.BoostCards.Clear();
            }

            // P1 피해 불가·상수 감소는 강인함보다 먼저 (강인함 유지)
            {
                Game g = NewSetup(ui, "mister_sinister", Difficulty.Normal, "nasty_boys", "domino", 39);
                Card away = g.NewCard("40146");
                away.Zone = Zone.Play; away.Threat = 3; g.SideSchemes.Add(away);
                g.Villain.Status |= Status.Tough; g.Villain.ToughCards = 1;
                int d0 = g.Villain.Damage;
                g.DealDamage(g.Villain, 3, false, "테스트");
                Check(g.Villain.Damage == d0 && g.Villain.Tough, "P1 40146 피해 불가면 강인함 유지");
                g.SideSchemes.Remove(away);
                S39Attach(g, g.Villain, "40156");
                g.DealDamage(g.Villain, 1, false, "기본 공격");
                Check(g.Villain.Damage == d0 && g.Villain.Tough, "P1 40156 감소로 0이면 강인함 유지");
                // 40106 강제 난입은 강인함이 먼저 막는다(얼음 벽 결정과 동일)
                Card clutter = S39Attach(g, g.Villain, "40106");
                g.DealDamage(g.Villain, 2, false, "테스트");
                Check(!g.Villain.Tough && clutter.Counters == 0,
                    "P1 40106보다 강인함이 먼저 막음", clutter.Counters.ToString());
            }

            // P2 기절한 시니스터는 암약 대체가 아니라 기절 제거가 먼저
            {
                Game g = NewSetup(ui, "mister_sinister", Difficulty.Normal, "nasty_boys", "domino", 39);
                Card away = g.NewCard("40146");
                away.Zone = Zone.Play; away.Threat = 3; g.SideSchemes.Add(away);
                g.Form = Form.Hero;
                g.Villain.Status |= Status.Stunned; g.Villain.StunCards = 1;
                int t0 = g.Threat;
                g.VillainActivation();
                Check(!g.Villain.Stunned, "P2 40146 있어도 기절 먼저 제거");
                Check(g.Threat == t0, "P2 암약으로 대체되지 않아 위협 없음", g.Threat + "/" + t0);
            }

            // A1 40106 동률 선택 / A2 40107 현재 ATK·대상 없음 / A3 40128 동률 선택
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider_man", 39);
                g.Minions.Clear();
                Card minion = S39Minion(g, "40094");
                g.Villain.MaxHp = 5; g.Villain.Damage = 0; minion.Damage = 0;
                ui.Chooser = p => p.Options.Count > 1 ? 1 : 0;
                Card clutter = g.NewCard("40106");
                g.W72Attach(clutter);
                Check(clutter.Host == minion, "A1 40106 동률이면 고른 적에게 장착",
                    clutter.Host != null ? clutter.Host.Name : "null");
                ui.Chooser = p => 0;
            }
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider_man", 39);
                g.Minions.Clear();
                Card weapon = g.NewCard("40107");
                g.W72Attach(weapon);
                Check(weapon.Host == null && g.EncounterDiscard.Contains(weapon),
                    "A2 40107 장착 대상 없으면 버려짐");
                Card arclight = S39Minion(g, "40094");   // 인쇄 ATK 1
                Card vertigo = S39Minion(g, "40100");    // 인쇄 ATK 0
                Card weapon2 = g.NewCard("40107");
                g.W72Attach(weapon2);
                Check(weapon2.Host == vertigo, "A2 40107 가장 낮은 ATK 약탈자에게 장착",
                    weapon2.Host != null ? weapon2.Host.Name : "null");
            }

            // A5 본문 무효 검사 (40123 보복 · 40117 하수인 ATK)
            {
                Game g = NewSetup(ui, "juggernaut", Difficulty.Normal, "black_tom_cassidy", "domino", 39);
                Card steam = S39Attach(g, g.Villain, "40123");
                Check(g.RetaliateOf(g.Villain) >= g.W72Momentum, "A5 40123 보복 = 모멘텀");
                g.VivianBlankedCards.Add(steam);
                Check(g.W72RetaliateBonus(g.Villain) == 0, "A5 40123 본문 무효면 보복 없음");
                g.VivianBlankedCards.Remove(steam);
            }

            // T1·T2·T3 데이터
            Check(CardDatabase.Get("40154").Kind == CardType.Treachery, "T2 40154 종류 = 배반");
            Check(CardDatabase.Get("40146").Crisis, "T3 40146 위기 아이콘 데이터");
            Check(!CardDatabase.Get("40144").TextEn.Contains("Minister") &&
                  !CardDatabase.Get("40145").TextEn.Contains("Minister"),
                "T1 40144·40145 Mister Sinister 표기");
        }
    }
}
