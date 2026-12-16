using System.Collections.Generic;
using System.Linq;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>
    /// 강화 봇 이상 수정 구간 C — anomaly 12건(+실크 에너지 방패) 회귀.
    /// ① 드론 장착물 유실(숙련된 방어·게이트키퍼·법적 문제)
    /// ② 동상(46002) 영속 거부로 유실
    /// ③ 츄리닝 브로(60203) 권력 공고화(60094)와 중복
    /// ④ 온갖 술수(60175)가 네메시스 세트 밖 과업·닌자 카드를 가져감(파토스·닌자 일격 중복)
    /// ⑤ 렉킹 크루 비활성 덱 보관소 오탐(리빙 트리뷰널·잠복·닌자 일격·에너지 방패)
    ///    + 격파된 크루 빌런 장착물/덱 속 플레이어 카드 라우팅
    /// </summary>
    public static partial class Program
    {
        private static Card AnomalyCAttach(Game g, string code, Card host)
        {
            Card a = g.NewCard(code);
            a.Zone = Zone.Play;
            a.Owner = g.Active;
            a.Host = host;
            host.Attachments.Add(a);
            return a;
        }

        private static void BotSimStrongAnomalyC(StubUi ui)
        {
            Game g;
            ui.Chooser = p => 0;

            // ── ① 드론에 붙은 플레이어 장착물은 격파 시 소유자 버린 더미로
            Section("강화봇 C ① 드론 장착물 — 격파 시 유실 없음");
            g = NewSetup(ui, "ultron", Difficulty.Normal, "under_attack", "cyclops");
            g.Form = Form.Hero;
            g.Minions.Clear();
            Card drone = g.PutDroneIntoPlay("테스트");
            Card origin = drone.Origin;
            Card skilled = AnomalyCAttach(g, "33006", drone);   // 숙련된 방어
            g.DefeatMinion(drone);
            Check(g.Active.Discard.Count(c => ReferenceEquals(c, skilled)) == 1,
                "① 숙련된 방어: 드론 격파 후 소유자 버린 더미에 정확히 1장");
            Check(origin == null || g.Active.Discard.Contains(origin),
                "① 드론 원본 카드도 버린 더미로");

            // ── ② 동상은 호스트가 플레이를 떠나면 따로 빼 둔다(영속 거부로 증발 금지)
            Section("강화봇 C ② 동상 — 호스트 이탈 시 따로 빼 둠");
            g = NewSetup(ui, "protection_racket", Difficulty.Normal, "disasters", "iceman");
            g.Form = Form.Hero;
            Card shark = g.NewCard("46012");   // 샤크걸(동료가 하수인으로 조종되던 사례)
            shark.Zone = Zone.Play;
            shark.Owner = g.Active;
            shark.MaxHp = shark.Def.Hp;
            g.Play.Add(shark);
            Card frost = g.SetAside.First(c => c.Def.Code == "46002");
            g.SetAside.Remove(frost);
            frost.Zone = Zone.Play;
            frost.Host = shark;
            shark.Attachments.Add(frost);
            g.DefeatAlly(shark);
            Check(g.SetAside.Count(c => ReferenceEquals(c, frost)) == 1 && frost.Zone == Zone.SetAside,
                "② 동상: 동료 격파 후 따로 빼 둔 영역에 정확히 1장");

            // ── ③ 츄리닝 브로 "격파될 때"가 권력 공고화 "격파된 뒤"보다 먼저
            Section("강화봇 C ③ 츄리닝 브로 × 권력 공고화 — 중복 없음");
            g = NewSetup(ui, "protection_racket", Difficulty.Expert, "disasters", "angel");
            g.Form = Form.Hero;
            Card power = g.NewCard("60094");   // 권력 공고화
            power.Zone = Zone.Play;
            g.SideSchemes.Add(power);
            Card bro = g.NewCard("60203");     // 츄리닝 브로
            bro.Zone = Zone.Play;
            bro.MaxHp = bro.Def.Hp;
            bro.EngagedWith = g.Active;
            g.Minions.Add(bro);
            g.DefeatMinion(bro);
            Check(g.EncounterDeck.Count(c => ReferenceEquals(c, bro)) == 1 &&
                  !g.EncounterDiscard.Contains(bro) &&
                  (g.Villain == null || !g.Villain.FacedownBoosts.Contains(bro)),
                "③ 츄리닝 브로: 조우 덱에만 1장, 빌런 뒷면 부스트와 중복 없음");

            // 끼울 음모가 있으면 끼우고, 역시 뒷면 부스트와 중복되지 않는다.
            Card mafiaScheme = g.NewCard("60204");   // 츄리닝 마피아 부가 음모
            mafiaScheme.Zone = Zone.Play;
            g.SideSchemes.Add(mafiaScheme);
            Card bro2 = g.NewCard("60203");
            bro2.Zone = Zone.Play;
            bro2.MaxHp = bro2.Def.Hp;
            bro2.EngagedWith = g.Active;
            g.Minions.Add(bro2);
            g.DefeatMinion(bro2);
            Check(mafiaScheme.Attachments.Count(c => ReferenceEquals(c, bro2)) == 1 &&
                  !g.EncounterDeck.Contains(bro2) &&
                  (g.Villain == null || !g.Villain.FacedownBoosts.Contains(bro2)),
                "③ 츄리닝 브로: 음모 아래 끼운 1장만, 중복 없음");

            // ── ④ 온갖 술수는 네메시스 세트에서만 뽑는다
            Section("강화봇 C ④ 온갖 술수 — 과업·닌자 카드 미침범");
            g = NewSetup(ui, "kingpin", Difficulty.Expert, "tracksuit_mafia", "hercules");
            g.Form = Form.Hero;
            List<Card> nemesis = g.W113NemesisSetAside(g.Active);
            Check(nemesis.Count > 0 && nemesis.All(c => c.Def.Set == "hercules_nemesis"),
                "④ 네메시스 목록: 헤라클레스 네메시스 세트만");
            Check(!nemesis.Any(c => c.Def.Code == "59003"),
                "④ 네메시스 목록: 파토스를 구현하라(과업) 제외");
            Card clown = g.NewCard("60193");   // 임의 하수인(활성화 적 대역)
            clown.Zone = Zone.Play;
            clown.MaxHp = clown.Def.Hp;
            clown.EngagedWith = g.Active;
            g.Minions.Add(clown);
            g.BoostActivatingEnemy = clown;
            Card trickery = g.NewCard("60175");   // 온갖 술수
            g.W113Boost(trickery, false);
            Check(clown.FacedownBoosts.Count == 1 &&
                  clown.FacedownBoosts[0].Def.Set == "hercules_nemesis",
                "④ 온갖 술수 부스트: 추가 부스트는 네메시스 세트 카드");
            Check(g.W106LaborDeck(g.Active).Any(c => c.Def.Code == "59003"),
                "④ 파토스를 구현하라: 과업 덱에 그대로 남아 있음");

            g = NewSetup(ui, "kingpin", Difficulty.Expert, "tracksuit_mafia", "elektra");
            g.Form = Form.Hero;
            Check(!g.W113NemesisSetAside(g.Active).Any(c => c.Def.Code == "63003"),
                "④ 네메시스 목록: 닌자 일격(닌자 덱) 제외");
            Check(g.W116NinjaDeck(g.Active).Count(c => c.Def.Code == "63003") == 2,
                "④ 닌자 일격: 닌자 덱에 2장 그대로");

            // ── ⑤ 렉킹 크루 비활성 덱 보관소 + 격파 라우팅
            Section("강화봇 C ⑤ 렉킹 크루 덱 교체·격파 — 플레이어 카드 유실 없음");
            g = NewSetup(ui, "wrecking_crew", Difficulty.Normal, "", "jessica-jones");
            g.Form = Form.Hero;
            Card cosmic = g.NewCard("21048");   // 리빙 트리뷰널(조우 덱에 섞인 플레이어 카드)
            cosmic.Zone = Zone.EncounterDeck;
            cosmic.Owner = g.Active;
            g.EncounterDeck.Add(cosmic);
            g.SetActiveCrew(1, "테스트");
            Check(g.CrewInactiveDeckCards().Count(c => ReferenceEquals(c, cosmic)) == 1 &&
                  !g.EncounterDeck.Contains(cosmic),
                "⑤ 활성 교체: 코스믹 카드는 비활성 덱 보관소에 정확히 1장");
            g.SetActiveCrew(0, "테스트");
            Check(g.EncounterDeck.Count(c => ReferenceEquals(c, cosmic)) == 1 &&
                  !g.CrewInactiveDeckCards().Contains(cosmic),
                "⑤ 활성 복귀: 코스믹 카드가 조우 덱으로 돌아옴");

            // 격파된 빌런/음모의 플레이어 장착물은 소유자 버린 더미로,
            // 덱 속 플레이어 카드는 게임에서 제거로 명시된다.
            Card crewVillain = g.CrewVillains[0];
            Card crewScheme = g.CrewSchemes[0];
            Card stakeout = AnomalyCAttach(g, "61014", crewScheme);    // 잠복
            Card shield = AnomalyCAttach(g, "52018", crewVillain);     // 에너지 방패
            g.CrewVillainDefeated(crewVillain);
            Check(g.Active.Discard.Count(c => ReferenceEquals(c, stakeout)) == 1,
                "⑤ 잠복: 크루 음모 제거 후 소유자 버린 더미에 1장");
            Check(g.Active.Discard.Count(c => ReferenceEquals(c, shield)) == 1,
                "⑤ 에너지 방패: 크루 빌런 격파 후 소유자 버린 더미에 1장");
            Check(cosmic.Zone == Zone.Removed && g.RemovedFromGame.Contains(cosmic),
                "⑤ 리빙 트리뷰널: 격파된 빌런 덱과 함께 게임에서 제거로 표시");
            Check(!g.EncounterDeck.Contains(cosmic) && !g.EncounterDiscard.Contains(cosmic) &&
                  !g.CrewInactiveDeckCards().Contains(cosmic),
                "⑤ 리빙 트리뷰널: 다른 덱에 섞여 남지 않음");
        }
    }
}
