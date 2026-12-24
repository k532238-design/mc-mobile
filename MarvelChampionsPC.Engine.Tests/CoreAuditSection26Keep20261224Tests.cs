using System.Linq;
using MarvelChampionsPC.Engine;
using MarvelChampionsPC.Engine.Cards;
using MarvelChampionsPC.Engine.Cards.Handlers;

namespace MarvelChampionsPC.EngineTests
{
    public static partial class Program
    {
        private static void CoreAuditSection26Keep20261224(StubUi ui)
        {
            Section("전수조사 구간26 확정 E1-E8+번역데이터 킵 (2026-12-24)");
            ui.MultiChooser = null; ui.PayOverride = null; ui.Chooser = p => 0;

            // E1 덱당 1장 자원 재판 (27051-53 + 같은 값 27020-22)
            Check(new[] { "27051", "27052", "27053", "27020", "27021", "27022" }
                    .All(c => DeckRules.LimitOf(c) == 1),
                "E1 에너지·천재·힘 재판 6종 deckLimit 1");

            // E2 종탑 난입은 베놈에게 줄 피해만
            {
                Game g = NewSetup(ui, "venom", Difficulty.Normal, "down_to_earth", "ghost-spider", 26);
                g.Form = Form.Hero;
                Card minion = g.NewCard("27123"); g.PutMinion(minion);
                int counters = g.SmBellTower.Counters;
                int amount = 2;
                Check(!g.SmBellTowerIntercept(minion, ref amount) && g.SmBellTower.Counters == counters,
                    "E2 하수인 피해는 종소리 카운터로 바꾸지 않음");
                g.StrikeAndRetaliate(g.Identity, minion, 2, "기본 공격", false);
                Check(minion.Damage == 2 && g.SmBellTower.Counters == counters,
                    "E2 하수인 공격 피해 정상 적용");
                g.Villain.Status &= ~Status.Tough;
                amount = 2;
                Check(g.SmBellTowerIntercept(g.Villain, ref amount) && g.SmBellTower.Counters == counters + 2,
                    "E2 베놈 피해는 종소리 카운터로 전환");
            }

            // E3 다른 플레이어 웹 워리어 후보 / E4 TryReady(준비 금지)
            {
                Game g = NewDuo(ui, "rhino", Difficulty.Normal, "bomb_scare", "ghost-spider", "miles-morales", 26);
                g.Form = Form.Hero;
                Card spidey = g.NewCard("27049"); spidey.Zone = Zone.Play; g.Players[0].Play.Add(spidey);
                Card other = g.NewCard("27048"); other.Zone = Zone.Play; other.Exhausted = true;
                g.Players[1].Play.Add(other);
                g.Players[0].Identity.Exhausted = true;
                g.Players[1].Identity.Exhausted = true;
                ui.Chooser = p =>
                {
                    for (int i = 0; i < p.Options.Count; i++)
                        if (p.Options[i].Tag == other) return i;
                    return 0;
                };
                g.SmAfterAllyAction(spidey, "attack", g.Villain);
                Check(!other.Exhausted, "E3 다른 플레이어 웹 워리어 동료 준비");
                // E4 — 대상 조종자에게 공모의 망상(27170)이 있으면 준비 불가
                Card block = g.NewCard("27170"); block.Zone = Zone.Play; block.Host = g.Players[1].Identity;
                g.Players[1].Identity.Attachments.Add(block);
                other.Exhausted = true;
                g.SmAfterAllyAction(spidey, "attack", g.Villain);
                Check(other.Exhausted, "E4 TryReady 경유 — 공모의 망상 중 준비 불가");
                ui.Chooser = p => 0;
            }

            // E5 27130 가속 카운터 → 27064 강제 반응(선 플레이어 간접 3)
            {
                Game g = NewSetup(ui, "sandman", Difficulty.Normal, "down_to_earth", "ghost-spider", 26);
                Check(g.MainScheme != null && g.MainScheme.Def.Code == "27064", "E5 샌드맨 메인 음모 27064");
                int accel = g.MainAccel;
                int dmgBefore = g.Identity.Damage + g.Play.Where(c => c.Def.Kind == CardType.Ally).Sum(c => c.Damage);
                new NowOrNeverHandler().ResolveWhenRevealed(CardSystem.Runtime(g), g.NewCard("27130"));
                int dmgAfter = g.Identity.Damage + g.Play.Where(c => c.Def.Kind == CardType.Ally).Sum(c => c.Damage);
                Check(g.MainAccel == accel + 1 && dmgAfter >= dmgBefore + 3,
                    "E5 지금 아니면 영원히 가속 → 간접 피해 3", dmgBefore + "->" + dmgAfter);
            }

            // E5 검수 후속 — 가속 토큰을 놓는 나머지 5경로도 27064 강제 반응이 발동한다
            {
                // 동료 데드풀(40024) 결과 피해 격파 대체 (Game.ConsequentialDamage)
                Game g = NewSetup(ui, "sandman", Difficulty.Normal, "down_to_earth", "ghost-spider", 26);
                g.TestFreePlay = true; g.Form = Form.Hero;
                Card dp = g.NewCard("40024"); dp.Zone = Zone.Play; g.Play.Add(dp);
                dp.Damage = dp.MaxHp - 1;
                int accel = g.MainAccel;
                int logs = g.Log.Count(l => l.Contains("가여운 보행자들 (1B): 가속 토큰"));
                g.ConsequentialDamage(dp, 1, "attack");
                Check(g.MainAccel == accel + 1 &&
                      g.Log.Count(l => l.Contains("가여운 보행자들 (1B): 가속 토큰")) == logs + 1,
                    "E5 동료 데드풀 결과 피해 대체 가속 → 27064 강제 반응");
            }
            {
                // 동료 데드풀(40024) 다른 격파 대체 경로 (W71DeadpoolSurvives)
                Game g = NewSetup(ui, "sandman", Difficulty.Normal, "down_to_earth", "ghost-spider", 26);
                g.TestFreePlay = true; g.Form = Form.Hero;
                Card dp = g.NewCard("40024"); dp.Zone = Zone.Play; g.Play.Add(dp);
                dp.Damage = dp.MaxHp;
                int accel = g.MainAccel;
                int logs = g.Log.Count(l => l.Contains("가여운 보행자들 (1B): 가속 토큰"));
                Check(g.W71DeadpoolSurvives(dp) && g.MainAccel == accel + 1 &&
                      g.Log.Count(l => l.Contains("가여운 보행자들 (1B): 가속 토큰")) == logs + 1,
                    "E5 동료 데드풀 격파 대체 가속 → 27064 강제 반응");
            }
            {
                // 데드풀 히어로 패배 대체 (재생하는 타락한 놈)
                Game g = NewSetup(ui, "sandman", Difficulty.Normal, "down_to_earth", "deadpool", 26);
                g.TestFreePlay = true; g.Form = Form.Hero; g.RecalcIdentity();
                g.Identity.Damage = g.Identity.MaxHp;
                int accel = g.MainAccel;
                int logs = g.Log.Count(l => l.Contains("가여운 보행자들 (1B): 가속 토큰"));
                g.W74TrySurviveDefeat();
                Check(g.MainAccel == accel + 1 &&
                      g.Log.Count(l => l.Contains("가여운 보행자들 (1B): 가속 토큰")) == logs + 1,
                    "E5 데드풀 히어로 패배 대체 가속 → 27064 강제 반응");
            }
            {
                // 44003 기 빨리는 성격 가속 선택지
                Game g = NewSetup(ui, "sandman", Difficulty.Normal, "down_to_earth", "ghost-spider", 26);
                g.TestFreePlay = true; g.Form = Form.Hero;
                int accel = g.MainAccel;
                int logs = g.Log.Count(l => l.Contains("가여운 보행자들 (1B): 가속 토큰"));
                g.W74ExhaustingPersonality();
                Check(g.MainAccel == accel + 1 &&
                      g.Log.Count(l => l.Contains("가여운 보행자들 (1B): 가속 토큰")) == logs + 1,
                    "E5 기 빨리는 성격 가속 → 27064 강제 반응");
            }
            {
                // 44042 메타 살의 — 피해가 안 들어가면 가속
                Game g = NewSetup(ui, "sandman", Difficulty.Normal, "down_to_earth", "ghost-spider", 26);
                g.TestFreePlay = true; g.Form = Form.Hero;
                int accel = g.MainAccel;
                int logs = g.Log.Count(l => l.Contains("가여운 보행자들 (1B): 가속 토큰"));
                g.W74MetacidalTendencies();
                Check(g.MainAccel == accel + 1 &&
                      g.Log.Count(l => l.Contains("가여운 보행자들 (1B): 가속 토큰")) == logs + 1,
                    "E5 메타 살의 가속 → 27064 강제 반응");
            }

            // E6 시니스터 식스 비활성 빌런 격파 (DealDamage · MoveDamage)
            {
                Game g = NewSetup(ui, "sinister_six", Difficulty.Normal, "", "spider-man", 26);
                Card active = g.Villain;
                Card inactive = g.CrewVillains.First(v => v != active);
                int count = g.CrewVillains.Count;
                g.DealDamage(inactive, 99, false, "테스트", true);
                Check(!g.CrewVillains.Contains(inactive) && g.SetAside.Contains(inactive)
                      && g.CrewVillains.Count == count - 1 && g.Villain == active,
                    "E6 비활성 빌런 격파 — 따로 놓고 활성 유지");
                Card extra = g.NewCard("27099"); extra.Zone = Zone.Play; extra.MaxHp = extra.Def.Hp;
                g.CrewVillains.Add(extra);
                Card inactive2 = extra;
                g.MoveDamage(inactive2, 99, "테스트");
                Check(!g.CrewVillains.Contains(inactive2) && g.SetAside.Contains(inactive2),
                    "E6 피해 이동으로도 비활성 빌런 격파");
            }

            // E7 플레이어 순서(선 플레이어부터) / E8 덱에 섞는 조우 카드 뒷면
            {
                Game g = NewDuo(ui, "mysterio", Difficulty.Normal, "down_to_earth", "ghost-spider", "miles-morales", 26);
                g.FirstPlayerIndex = 1;
                Card topA = g.NewCard("27154"); topA.Zone = Zone.EncounterDeck;
                Card topB = g.NewCard("27155"); topB.Zone = Zone.EncounterDeck;
                g.EncounterDeck.Insert(0, topB);
                g.EncounterDeck.Insert(0, topA);
                new MysterioIIRevealHandler().OnVillainRevealed(CardSystem.Runtime(g), g.Villain, null);
                Check(g.Players[1].Deck.Contains(topA) && g.Players[0].Deck.Contains(topB),
                    "E7 선 플레이어(P2)가 조우 덱 맨 위 카드를 받음");
                Check(topA.FaceDown && topB.FaceDown, "E8 27085 덱에 섞인 조우 카드 뒷면");
            }
            {
                Game g = NewSetup(ui, "mysterio", Difficulty.Normal, "down_to_earth", "ghost-spider", 26);
                g.Form = Form.Hero;
                Card hall = g.NewCard("27089"); hall.Zone = Zone.Play; hall.Host = g.Villain;
                g.Villain.Attachments.Add(hall);
                Card topA = g.NewCard("27154"); topA.Zone = Zone.EncounterDeck;
                Card topB = g.NewCard("27155"); topB.Zone = Zone.EncounterDeck;
                g.EncounterDeck.Insert(0, topB);
                g.EncounterDeck.Insert(0, topA);
                g.Hand.Clear(); g.TestAddToHand("27051");
                g.SmAttachmentHeroAction(hall);
                Check(g.Deck.Contains(topA) && g.Deck.Contains(topB) && topA.FaceDown && topB.FaceDown,
                    "E8 27089 히어로 행동으로 섞인 조우 카드 뒷면");
            }

            // 번역·데이터 4절
            Check(CardDatabase.Get("27104").Text.Contains("끝의 빛에서는 위협을 제거할 수 없습니다")
                  && CardDatabase.Get("27104").TextEn.Contains("Threat cannot be removed from Light at the End"),
                "번역 27104 끝의 빛 문단 text·textEn");
            Check(CardDatabase.Get("27076b").TextEn.Contains("to Venom.\n<b>If this stage"),
                "번역 27076b textEn 줄바꿈");
            Check(CardDatabase.Get("27116b").TextEn.Contains("any main scheme.\nEncounter cards")
                  && CardDatabase.Get("27116b").TextEn.TrimEnd().EndsWith("that scheme."),
                "번역 27116b textEn 문장 구분");
            ui.Chooser = p => 0;
        }
    }
}
