using System.Linq;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>전수조사 구간 22 — E7-E11·P2-P4·번역/데이터 킵 (2026-12-24).</summary>
    public static partial class Program
    {
        private static void CoreAuditSection22EKeep20261224(StubUi ui)
        {
            Section("전수조사 구간22 E7-E11·P2-P4 킵 (2026-12-24)");
            ui.MultiChooser = null; ui.PayOverride = null;

            // E7 — 동료가 직접 공격 대상/방어: 피해 시점에 한 번만 제시(구간22 재검수)
            foreach (bool allyDefends in new[] { false, true })
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man", 22);
                g.TestFreePlay = true; g.Form = Form.Hero;
                Card avenger = g.NewCard("04020"); avenger.Zone = Zone.Play; avenger.MaxHp = avenger.Def.Hp; g.Play.Add(avenger);
                Card guardian = g.NewCard("21053"); guardian.Zone = Zone.Play; guardian.MaxHp = guardian.Def.Hp; g.Play.Add(guardian);
                Card defender = g.NewCard("01020"); defender.Zone = Zone.Play; defender.MaxHp = defender.Def.Hp; g.Play.Add(defender);
                g.TestAddToHand("23034");
                int standPrompts = 0;
                ui.Chooser = p =>
                {
                    int si = p.Options.FindIndex(o => (o.Data as ReactionOffer)?.Code == "23034" ||
                                                     (o.Tag as ReactionOffer)?.Code == "23034");
                    if (si >= 0) { standPrompts++; return si; }
                    if (p.Mode == ChoiceMode.Defense)
                    {
                        string want = allyDefends ? "ally" : "none";
                        int i = p.Options.FindIndex(o => (o.Tag as string) == want && o.Enabled);
                        if (i >= 0) return i;
                    }
                    if (p.Title != null && p.Title.Contains("함께 맞선다 —")) return 0;
                    int di = p.Options.FindIndex(o => ReferenceEquals(o.Tag, defender));
                    if (di >= 0) return di;
                    return p.Cancelable ? -1 : 0;
                };
                int vhp = g.Villain.Damage;
                if (allyDefends) g.AttackPlayer(3, false, false, "테스트", true, g.Villain);
                else g.AttackPlayer(3, false, false, "테스트", true, g.Villain, defender);
                Check(standPrompts == 1 && defender.Damage == 0 && g.Villain.Damage == vhp + 3,
                    allyDefends ? "E7 동료 방어 피해에도 함께 맞선다 제시·방지·반사"
                                : "E7 동료 직접 대상 피해에도 함께 맞선다 제시·방지·반사",
                    "prompts=" + standPrompts + " defenderDmg=" + defender.Damage + " villainDmg=" + g.Villain.Damage + " | " + string.Join(" / ", g.Log.Skip(System.Math.Max(0, g.Log.Count - 6))));
            }

            // E8 — 노웨어: 놓기(put into play)로는 뽑지 않고, 플레이하면 뽑는다
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "nebula", 22);
                g.Form = Form.Hero;
                Card know = g.NewCard("22021"); know.Zone = Zone.Play; g.Play.Add(know);
                Card cosmo = g.NewCard("22020"); cosmo.Zone = Zone.Play; cosmo.MaxHp = cosmo.Def.Hp; g.Play.Add(cosmo);
                ui.Chooser = p => 0;
                int hand = g.Hand.Count;
                g.AllyEnteringByPlay = false;
                g.Wave4BOnAllyPlayedFor(g.Active, cosmo);
                Check(!know.Exhausted && g.Hand.Count == hand, "E8 노웨어 — 놓기로는 반응 없음");
                g.AllyEnteringByPlay = true;
                g.Wave4BOnAllyPlayedFor(g.Active, cosmo);
                g.AllyEnteringByPlay = false;
                Check(know.Exhausted && g.Hand.Count == hand + 1, "E8 노웨어 — 플레이하면 1장 뽑음");
            }

            // E9 — 완력보다 지혜: 대상 선택 취소 시 카드·자원 유지
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "nebula", 22);
                g.Form = Form.Hero;
                Card ev = GiveCard(g, "22018");
                int hand = g.Hand.Count;
                int prompts = 0;
                ui.Chooser = p => { prompts++; return prompts == 1 ? 0 : -1; };
                g.V38OfferWisdomOverStrength();
                Check(g.Hand.Contains(ev) && g.Hand.Count == hand, "E9 완력보다 지혜 취소 시 지불 없음",
                    "hand " + hand + "→" + g.Hand.Count);
            }

            // E10 — 의무는 공개한 플레이어가 아니라 그 영웅 플레이어가 해결
            {
                Game g = NewDuo(ui, "rhino", Difficulty.Normal, "bomb_scare", "nebula", "war-machine", 22);
                ui.Chooser = p => 0;   // 일상 전환 → 소진해 제거
                Card ob = g.NewCard("23028");
                g.ResolveObligation(ob);   // 활성은 네뷸라(P1)
                Check(g.Players[1].Identity.Exhausted && !g.Players[0].Identity.Exhausted,
                    "E10 장비 고장 — 제임스 로즈가 소진해 제거");
                g.ActiveIndex = 1;
                g.Players[0].Identity.Exhausted = false;
                Card ob2 = g.NewCard("22027");
                g.ResolveObligation(ob2);   // 활성은 워 머신(P2)
                Check(g.Players[0].Identity.Exhausted, "E10 열등감 — 네뷸라가 소진해 제거");
            }

            // E11 — 장착 업그레이드도 버릴 후보
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "nebula", 22);
                g.Form = Form.Hero;
                Card ally = g.NewCard("01020"); ally.Zone = Zone.Play; ally.MaxHp = ally.Def.Hp; g.Play.Add(ally);
                Card up = g.NewCard("22035"); up.Zone = Zone.Play; up.Host = ally; ally.Attachments.Add(up);
                ui.Chooser = p => 0;
                g.V311DiscardOwnUpgrade("가모라");
                Check(!ally.Attachments.Contains(up) && g.Discard.Contains(up),
                    "E11 가모라 ★ — 장착 업그레이드 버림 가능");
                Card up2 = g.NewCard("22035"); up2.Zone = Zone.Play; up2.Host = g.Identity; g.Identity.Attachments.Add(up2);
                Card weapon = g.NewCard("22030"); weapon.Zone = Zone.Play; weapon.Host = g.Villain; g.Villain.Attachments.Add(weapon);
                g.ActivateAttachment(weapon);
                Check(!g.Identity.Attachments.Contains(up2) && !g.Villain.Attachments.Contains(weapon),
                    "E11 치명적인 무기 — 장착 업그레이드를 버려 해제");
            }

            // P2 — 어벤져+가디언은 서로 다른 2명
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "war-machine", 22);
                g.Form = Form.Hero; g.TestFreePlay = true;
                Card honorary = g.NewCard("22035"); honorary.Zone = Zone.Play; honorary.Host = g.Identity;
                g.Identity.Attachments.Add(honorary);   // 워 머신 = 어벤져+가디언 한 명뿐
                Card united = GiveCard(g, "23032");
                Check(g.PlayBlockReason(united) != null, "P2 하나되어 — 한 캐릭터로는 차단");
                Card cosmic = g.NewCard("25036"); cosmic.Zone = Zone.Hand; g.Hand.Add(cosmic);
                Check(g.PlayBlockReason(cosmic) != null, "P2 코스믹 동맹 — 한 캐릭터로는 차단");
                g.TestAddToHand("23034");
                var box = new[] { 3 };
                var offer = g.V38AttackInterruptOffers(box, g.Villain).First(o => o.Code == "23034");
                Check(!offer.IsAvailable(), "P2 함께 맞선다 — 한 캐릭터로는 제시 안 함");
                Card guardian = g.NewCard("21053"); guardian.Zone = Zone.Play; guardian.MaxHp = guardian.Def.Hp; g.Play.Add(guardian);
                Check(g.PlayBlockReason(united) == null && offer.IsAvailable(),
                    "P2 서로 다른 가디언이 있으면 사용 가능");
            }

            // P3 — 지휘 팀은 TryReady를 거친다(준비 차단 존중)
            {
                Game g = NewSetup(ui, "hela", Difficulty.Normal, "frost_giants", "war-machine", 22);
                g.Form = Form.Hero;
                Card team = g.NewCard("23016"); team.Zone = Zone.Play; team.Counters = 3; g.Play.Add(team);
                Card ally = g.NewCard("01020"); ally.Zone = Zone.Play; ally.MaxHp = ally.Def.Hp; ally.Exhausted = true; g.Play.Add(ally);
                Card storm = g.NewCard("21159"); storm.Zone = Zone.Play; storm.Threat = 2; g.SideSchemes.Add(storm);
                ui.Chooser = p => 0;
                g.ActivateCard(team);
                // 정리1A C6 — 준비 금지 동료는 유효 대상이 아니라 후보에서 빠지고 카운터도 잃지 않는다
                Check(ally.Exhausted && team.Counters == 3, "P3 지휘 팀 — 준비 차단이면 준비되지 않음");
                g.SideSchemes.Remove(storm);
                team.Exhausted = false;
                g.ActivateCard(team);
                Check(!ally.Exhausted && team.Counters == 2, "P3 지휘 팀 — 차단 없으면 준비");
            }

            // P4 — 전투 프로토콜은 네뷸라 자기 턴 시작에
            {
                Game g = NewDuo(ui, "rhino", Difficulty.Normal, "bomb_scare", "war-machine", "nebula", 22);
                PlayerState nebula = g.Players[1];
                nebula.Form = Form.Hero;
                Card tech = g.NewCard("22006"); tech.Zone = Zone.Play; nebula.Play.Add(tech);
                ui.Chooser = p => p.Cancelable ? -1 : 0;
                g.NebulaTurnBegin(g.Players[0]);
                Check(nebula.Play.Contains(tech), "P4 다른 플레이어 턴 시작에는 전투 프로토콜 없음");
                g.EndPlayerPhase();   // P1 턴 종료 → 네뷸라 턴 시작
                Check(!nebula.Play.Contains(tech) && nebula.Identity.Tough,
                    "P4 네뷸라 턴이 시작될 때 전투 프로토콜 해결");
            }

            // 번역·데이터 — 23031 textEn ★Boost 줄
            {
                var def = CardDatabase.Get("23031");
                Check(def != null && def.TextEn != null && def.TextEn.Contains("[star] <b>Boost</b>"),
                    "데이터 23031 textEn에 Boost 줄 존재");
            }
        }
    }
}
