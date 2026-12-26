using System;
using System.Linq;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>
    /// 봇 전 조합 재실행(2026-12-26) 수정분.
    /// 1) 문 나이트(57065)×십대 슈퍼히어로들(57058) 무한 고리 — 스택 오버플로 방지.
    /// 2) 시간의 문(11033) 이중 격파 — 조우 덱에 같은 인스턴스 2장 방지.
    /// 3) 구역 열거(ZoneRootsForAudit)가 전용 덱·보관소를 포함 — 봇 유실 오탐 방지.
    /// 4) RemoveCardFromAllZones가 전용 보관소 잔재까지 제거.
    /// 취소 롤백 스냅샷 확장(감각 덱 중복·쇼 덱 환경 유실)은 봇 재현 판
    /// (daredevil vs sinister_six seed 6012747, jubilee vs spiral seed 20623302)으로 확인.
    /// </summary>
    public static partial class Program
    {
        private static void BotSim20261226(StubUi ui)
        {
            Section("봇 전 조합 2026-12-26 — 무한 고리·이중 격파·구역 열거");
            ui.MultiChooser = null; ui.PayOverride = null; ui.OptionalDiscardChooser = null;
            ui.Chooser = p => p.Cancelable ? -1 : 0;

            // ── 1) 문 나이트가 버린 더미 맨 위 십대 슈퍼히어로들을 해결해도
            //       같은 배반을 다시 해결하지 않고 끝난다.
            {
                Game g = NewSetup(ui, "vision_leader", Difficulty.Normal,
                    "young_avengers", "spider-man", 62610);
                g.Form = Form.Hero;
                g.Minions.Clear();
                Card moonKnight = g.NewCard("57065");
                moonKnight.Zone = Zone.Play;
                moonKnight.EngagedWith = g.Active;
                g.Minions.Add(moonKnight);
                Card teen = g.NewCard("57058");
                teen.Zone = Zone.EncounterDiscard;
                g.EncounterDiscard.Add(teen);
                g.W104ResolveTopTreachery("문 나이트");
                Check(g.Log.Any(l => l.Contains("무한 반복을 끊습니다")),
                    "문 나이트×십대 슈퍼히어로들 — 무한 고리를 끊고 종료");
            }

            // ── 2) 시간의 문 격파 뒤 같은 위협 제거가 다시 적용돼도 덱에 1장만.
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "", "spider-man", 62611);
                Card door = g.NewCard("11033");
                door.Zone = Zone.Play;
                door.Threat = 2;
                g.SideSchemes.Add(door);
                g.RemoveThreat(door, 2, "테스트");
                Check(g.EncounterDeck.Count(c => c == door) == 1 && !g.SideSchemes.Contains(door),
                    "시간의 문 — 격파되면 조우 덱에 섞임",
                    $"deck={g.EncounterDeck.Count(c => c == door)}");
                g.RemoveThreat(door, 0, "테스트");
                Check(g.EncounterDeck.Count(c => c == door) == 1,
                    "시간의 문 — 떠난 뒤 재적용돼도 복제되지 않음",
                    $"deck={g.EncounterDeck.Count(c => c == door)}");
            }

            // ── 3a) 레드 하우스 격파 후 부가 음모 버린 더미가 구역 열거에 잡힌다.
            {
                Game g = NewSetup(ui, "red_skull", Difficulty.Normal, "", "spider-man", 62612);
                Card house = g.SideSchemes.FirstOrDefault(c => c.Def.Code == "04139");
                Check(house != null, "레드 스컬 셋업 — 레드 하우스 등장");
                if (house != null)
                {
                    g.RemoveThreat(house, house.Threat, "테스트");
                    Check(g.ZoneRootsForAudit().Any(x => x.card == house &&
                            x.zone == "부가음모버린더미"),
                        "구역 열거 — 격파된 레드 하우스는 부가 음모 버린 더미에 있음");
                }
            }

            // ── 3b) 스파이럴 쇼 덱 환경이 구역 열거에 잡힌다.
            {
                Game g = NewSetup(ui, "spiral", Difficulty.Normal, "", "jubilee", 62613);
                Check(g.W66ShowDeck.Count > 0 &&
                      g.W66ShowDeck.All(c => g.ZoneRootsForAudit().Any(x => x.card == c)),
                    "구역 열거 — 쇼 덱 카드 전부 포함",
                    $"showDeck={g.W66ShowDeck.Count}");
            }

            // ── 4) 공용 구역 제거가 쇼 덱·감각 덱 잔재까지 걷어낸다.
            {
                Game g = NewSetup(ui, "spiral", Difficulty.Normal, "", "jubilee", 62614);
                Card env = g.W66ShowDeck.FirstOrDefault();
                Check(env != null, "쇼 덱 카드 존재");
                if (env != null)
                {
                    g.RemoveCardFromAllZones(env);
                    Check(!g.W66ShowDeck.Contains(env),
                        "RemoveCardFromAllZones — 쇼 덱 잔재 제거");
                }
            }
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "", "daredevil", 62615);
                var deck = g.W111SenseDeck(g.Active);
                Card sense = deck.FirstOrDefault();
                Check(sense != null, "감각 덱 카드 존재", $"deck={deck.Count}");
                if (sense != null)
                {
                    g.RemoveCardFromAllZones(sense);
                    Check(!g.W111SenseDeck(g.Active).Contains(sense),
                        "RemoveCardFromAllZones — 감각 덱 잔재 제거");
                }
            }
            // ── 5) 빌런이 없는 상태(시니스터 식스 전원 격파 후) 습격/전진 공개 — 크래시 없이 무효.
            {
                Game g = NewSetup(ui, "sinister_six", Difficulty.Normal, "", "echo", 62616);
                g.Form = Form.Hero;
                g.Villain = null;
                Card assault = g.NewCard("01187");
                g.ResolveEncounter(assault);
                Card advance = g.NewCard("01186");
                g.ResolveEncounter(advance);
                Check(!g.GameEnded, "빌런 없음 — 습격·전진 공개해도 크래시 없음");
            }

            // ── 6) 강제 기억상실 — 목적지 처리 뒤 승리 영역으로 옮길 때 잔재 제거.
            {
                Game g = NewSetup(ui, "red_skull", Difficulty.Normal, "", "cable", 62617);
                ui.Chooser = p => 0;
                g.Form = Form.Hero;
                Card house = g.SideSchemes.FirstOrDefault(c => c.Def.Code == "04139");
                Check(house != null, "강제 기억상실 테스트 — 레드 하우스 존재");
                if (house != null)
                {
                    Card fa = g.NewCard("40010");
                    fa.Zone = Zone.Play;
                    fa.Owner = g.Active;
                    g.Play.Add(fa);
                    g.RemoveThreat(house, house.Threat, "테스트");
                    int zones = g.ZoneRootsForAudit().Count(x => x.card == house && !x.alias);
                    Check(zones == 1 && g.VictoryDisplay.Contains(house),
                        "강제 기억상실 — 음모는 승리 영역 한 곳에만 있음", $"zones={zones}");
                }
                ui.Chooser = p => p.Cancelable ? -1 : 0;
            }

            // ── 7) 하수인 취급 동료/플레이어 동료는 조우 버린 더미로 가지 않는다.
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "", "spider-man", 62618);
                Card ally = g.NewCard("01002");
                ally.Owner = g.Active;
                ally.AsMinion = true;
                ally.Zone = Zone.Play;
                g.Minions.Add(ally);
                g.ToEncounterDiscard(ally);
                Check(!g.EncounterDiscard.Contains(ally) && g.Active.Discard.Contains(ally) && !ally.AsMinion,
                    "하수인 취급 동료 — 소유자 버린 더미로 복귀");
            }

            // ── 8) 배분된 조우 카드 보관소가 구역 열거에 잡힌다.
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "", "spider-man", 62619);
                Card dealt = g.EncounterDeck[0];
                g.EncounterDeck.RemoveAt(0);
                g.DealtEncounterCards.Add(dealt);
                Check(g.ZoneRootsForAudit().Any(x => x.card == dealt && x.zone == "나눠진조우카드"),
                    "구역 열거 — 나눠진 조우 카드 포함");
                g.RemoveCardFromAllZones(dealt);
                Check(!g.DealtEncounterCards.Contains(dealt),
                    "RemoveCardFromAllZones — 나눠진 조우 카드 잔재 제거");
            }
        }
    }
}
