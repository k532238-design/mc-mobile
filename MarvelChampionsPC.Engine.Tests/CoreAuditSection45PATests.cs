using System;
using System.Collections.Generic;
using System.Linq;
using MarvelChampionsPC.Engine;
using MarvelChampionsPC.Engine.Cards;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>
    /// 전수조사 구간45 확정 오류 E5~E8 · 판단 P4·P5 · 근사 A1~A9 · 데이터 D1 (2026-12-25).
    /// 보고서 v3.17.11 기준을 현재 코드에 대조해 맞는 것만 고친 회귀 테스트.
    /// E6(45145 쇄도 폴백)·A2(45145 +4 동적)는 구간44에서 이미 수정돼 있어 확인만 한다.
    /// </summary>
    public static partial class Program
    {
        private static Card S45PAMinion(Game g, string code)
        {
            Card c = g.NewCard(code);
            c.Zone = Zone.Play;
            c.MaxHp = Math.Max(1, c.Def.Hp);
            c.EngagedWith = g.Active;
            g.Minions.Add(c);
            return c;
        }

        private static Card S45PAAlly(Game g, int hp)
        {
            Card ally = g.NewCard("01083");   // 모킹버드
            ally.Zone = Zone.Play;
            ally.Owner = g.Active;
            ally.MaxHp = hp;
            g.Play.Add(ally);
            return ally;
        }

        private static void S45PAAllyDefends(StubUi ui, Card ally)
        {
            ui.Chooser = p =>
            {
                if (p.Mode == ChoiceMode.Defense)
                {
                    int i = p.Options.FindIndex(o => (o.Tag as string) == "ally" && o.Enabled);
                    if (i >= 0) { p.PickedCard = ally; return i; }
                }
                return 0;
            };
        }

        private static void S45PAStackBoost(Game g, string code)
        {
            g.EncounterDeck.Clear();
            Card b = g.NewCard(code);
            b.Zone = Zone.EncounterDeck;
            g.EncounterDeck.Add(b);
            for (int i = 0; i < 5; i++)
            {
                Card filler = g.NewCard("45125");   // 배반(부스트 0~)
                filler.Zone = Zone.EncounterDeck;
                g.EncounterDeck.Add(filler);
            }
        }

        private static Game S45PACampaignGame(StubUi ui, int seed)
        {
            var g = new Game(ui, seed);
            Progress progress = Progress.CreateNew();
            progress.AutoSave = false;
            if (!progress.Data.UnlockedScenarios.Contains("unus"))
                progress.Data.UnlockedScenarios.Add("unus");
            if (!progress.Data.UnlockedHeroes.Contains("bishop"))
                progress.Data.UnlockedHeroes.Add("bishop");
            g.Progress = progress;
            g.NewGame(new GameSetup("unus", Difficulty.Normal,
                CardDatabase.Scenario("unus").Recommend, "bishop"));
            return g;
        }

        private static Card S45PAMissionAlly(Game g, string name, int atk, int thw, string res)
        {
            var def = new CardDef
            {
                Code = "s45pa_" + name, Ko = name, En = name,
                Kind = CardType.Ally, Hp = 5, Atk = atk, Thw = thw,
                Res = new List<string> { res }
            };
            Card c = new Card(def) { Uid = "s45pa_" + name, Zone = Zone.Play, Owner = g.Active };
            c.MaxHp = 5;
            g.W83MissionAllies.Add(c);
            return c;
        }

        private static void S45PASetDeckTop(Game g, params string[] codes)
        {
            g.Deck.Clear();
            foreach (string code in codes)
            {
                Card c = g.NewCard(code);
                c.Zone = Zone.Deck;
                c.Owner = g.Active;
                g.Deck.Add(c);
            }
            for (int i = 0; i < 10; i++)
            {
                Card c = g.NewCard("01088");
                c.Zone = Zone.Deck;
                c.Owner = g.Active;
                g.Deck.Add(c);
            }
        }

        private static void CoreAuditSection45PA20261225(StubUi ui)
        {
            Section("전수조사 구간45 E5~E8·P4·P5·A1~A9·D1 (2026-12-25)");
            ui.MultiChooser = null; ui.PayOverride = null; ui.Chooser = p => 0;

            // E5 45160 — 공격이 동료를 격파하면 고대 의식 위협 3
            {
                Game g = NewSetup(ui, "en_sabah_nur", Difficulty.Normal,
                    CardDatabase.Scenario("en_sabah_nur").Recommend, "bishop", 45);
                g.Form = Form.Hero; g.RecalcIdentity();
                g.Minions.Clear();
                Card ritual = g.W83Ritual;
                Check(ritual != null, "E5 셋업: 고대 의식 플레이에 있음");
                ritual.Threat = 5;
                Card scarab = S45PAMinion(g, "45160");   // 공격 3
                Card ally = S45PAAlly(g, 2);
                S45PAStackBoost(g, "45125");
                S45PAAllyDefends(ui, ally);
                g.MinionActivation(scarab);
                Check(!g.Play.Contains(ally) && ritual.Threat == 8,
                    "E5 45160 동료 격파: 고대 의식 위협 5+3=8",
                    "allyInPlay=" + g.Play.Contains(ally) + " threat=" + ritual.Threat);
                ui.Chooser = p => 0;
            }

            // E5 45182b — 공격이 캐릭터를 격파하면 피해 5 치료
            {
                Game g = NewSetup(ui, "en_sabah_nur", Difficulty.Normal,
                    CardDatabase.Scenario("en_sabah_nur").Recommend, "bishop", 45);
                g.Form = Form.Hero; g.RecalcIdentity();
                g.Minions.Clear();
                Card sugar = S45PAMinion(g, "45182b");   // 공격 3
                sugar.Damage = 4;
                Card ally = S45PAAlly(g, 2);
                S45PAStackBoost(g, "45125");
                S45PAAllyDefends(ui, ally);
                g.MinionActivation(sugar);
                Check(!g.Play.Contains(ally) && sugar.Damage == 0,
                    "E5 45182b 동료 격파: 피해 4→0 치료",
                    "allyInPlay=" + g.Play.Contains(ally) + " dmg=" + sugar.Damage);
                ui.Chooser = p => 0;
            }

            // E5 45136 — 공격이 동료를 격파하면 배경 특수 2번(제노샤: 위협 +2)
            {
                Game g = NewSetup(ui, "dark_beast", Difficulty.Normal,
                    CardDatabase.Scenario("dark_beast").Recommend, "bishop", 45);
                g.Form = Form.Hero; g.RecalcIdentity();
                foreach (Card env in g.AllPlay.Where(c => c.Def != null &&
                             c.Def.Kind == CardType.Environment).ToList())
                {
                    foreach (PlayerState p in g.Players) p.Play.Remove(env);
                    g.Play.Remove(env);
                }
                Card genosha = g.NewCard("45133");
                genosha.Zone = Zone.Play;
                g.Play.Add(genosha);
                g.Minions.Clear();
                Card mech = S45PAMinion(g, "45136");   // 공격 3
                Card ally = S45PAAlly(g, 2);
                int threat0 = g.Threat;
                S45PAStackBoost(g, "45125");
                S45PAAllyDefends(ui, ally);
                g.MinionActivation(mech);
                Check(!g.Play.Contains(ally) && g.Threat == threat0 + 2,
                    "E5 45136 동료 격파: 제노샤 특수 2번으로 메인 위협 +2",
                    "allyInPlay=" + g.Play.Contains(ally) + " threat=" + g.Threat + "/" + threat0);
                ui.Chooser = p => 0;
            }

            // E6·A2 45145 — 하수인 없으면 쇄도 후 버림(빌런 미장착), +4는 동적
            {
                Game g = NewSetup(ui, "dark_beast", Difficulty.Normal,
                    CardDatabase.Scenario("dark_beast").Recommend, "bishop", 45);
                g.Minions.Clear();
                int fd0 = g.Active.FacedownEncounters.Count;
                Card guard = g.NewCard("45145");
                g.ResolveEncounter(guard);
                Check(!g.Villain.Attachments.Contains(guard) &&
                      g.EncounterDiscard.Contains(guard) &&
                      g.Active.FacedownEncounters.Count == fd0 + 1 &&
                      !g.HasTrait(g.Villain, "Imperial Guard"),
                    "E6 45145 하수인 없음: 쇄도 후 버림, 빌런 장착·특성 없음");

                Card minion = S45PAMinion(g, "45134");   // 체력 3
                Card guard2 = g.NewCard("45145");
                g.ResolveEncounter(guard2);
                Check(minion.Attachments.Contains(guard2) && minion.MaxHp == 7,
                    "A2 45145 장착: 체력 3+4=7", "maxHp=" + minion.MaxHp);
                g.VivianBlankedCards.Add(guard2);
                Check(minion.MaxHp == 3, "A2 45145 본문 무효: +4 해제", "maxHp=" + minion.MaxHp);
                g.VivianBlankedCards.Remove(guard2);
                minion.Attachments.Remove(guard2);
                Check(minion.MaxHp == 3, "A2 45145 이탈: +4 환원", "maxHp=" + minion.MaxHp);
            }

            // E7 45181a — 임무 반응 뒷면 장착 FaceDown, 체력 +2 없음(결정 2026-12-25)
            {
                Game g = S45PACampaignGame(ui, 45);
                g.W83MissionAllies.Clear();
                g.W83MissionMinions.Clear();
                Card abyss = g.NewCard("45181a");
                abyss.Zone = Zone.Play;
                abyss.MaxHp = 5;
                g.W83MissionMinions.Add(abyss);
                S45PAMissionAlly(g, "임무동료", 0, 0, "energy");
                g.W83MissionScheme.Threat = 10;
                S45PASetDeckTop(g, "01011");   // 와일드 자원
                g.W83MissionAttempt(g.W83MissionTeam);
                Check(abyss.Attachments.Count == 1 && abyss.Attachments[0].FaceDown &&
                      abyss.MaxHp == 5,
                    "E7 45181a 와일드 뒷면 장착: FaceDown·체력 +2 없음",
                    "att=" + abyss.Attachments.Count + " maxHp=" + abyss.MaxHp);
                abyss.Attachments.Clear();
                Check(abyss.MaxHp == 5, "45181a 장착물 이탈 후에도 체력 5",
                    "maxHp=" + abyss.MaxHp);
            }

            // A3 45181b — 활성화 뒤 뒷면 장착, 체력 동적·본문 무효 해제
            {
                Game g = NewSetup(ui, "en_sabah_nur", Difficulty.Normal,
                    CardDatabase.Scenario("en_sabah_nur").Recommend, "bishop", 45);
                g.Form = Form.Hero; g.RecalcIdentity();
                g.Minions.Clear();
                Card abyss = S45PAMinion(g, "45181b");   // 체력 5·공격 2
                S45PAStackBoost(g, "45125");
                ui.Chooser = p => p.Mode == ChoiceMode.Defense
                    ? p.Options.FindIndex(o => (o.Tag as string) == "none" && o.Enabled) : 0;
                g.MinionActivation(abyss);
                Check(abyss.Attachments.Count == 1 && abyss.Attachments[0].FaceDown &&
                      abyss.MaxHp == 7,
                    "A3 45181b 활성화 뒤 뒷면 장착: 체력 5+2=7",
                    "att=" + abyss.Attachments.Count + " maxHp=" + abyss.MaxHp);
                g.VivianBlankedCards.Add(abyss);
                Check(abyss.MaxHp == 5, "A3 45181b 본문 무효: +2 해제", "maxHp=" + abyss.MaxHp);
                g.VivianBlankedCards.Remove(abyss);
                abyss.Attachments.Clear();
                Check(abyss.MaxHp == 5, "A3 45181b 장착물 이탈: 체력 5로 환원",
                    "maxHp=" + abyss.MaxHp);
                ui.Chooser = p => 0;
            }

            // E8 45149 ★부스트 — 구간45 P2 수정으로 뒷면 대기 없이 활성화 뒤
            // 그 자리에서 공개되므로 FaceDown 표시 불일치 자체가 사라졌다.
            {
                Game g = NewSetup(ui, "en_sabah_nur", Difficulty.Normal,
                    CardDatabase.Scenario("en_sabah_nur").Recommend, "bishop", 45);
                g.Form = Form.Hero; g.RecalcIdentity();
                S45PAStackBoost(g, "45149");
                ui.Chooser = p => p.Mode == ChoiceMode.Defense
                    ? p.Options.FindIndex(o => (o.Tag as string) == "none" && o.Enabled) : 0;
                g.VillainActivation();
                Card attached = g.Villain.Attachments
                    .FirstOrDefault(c => c.Def != null && c.Def.Code == "45149");
                Check(attached != null && !attached.FaceDown &&
                      !g.Active.FacedownEncounters.Any(c => c.Def != null && c.Def.Code == "45149"),
                    "E8 45149 ★부스트: 활성화 뒤 공개·장착, 뒷면 대기 없음",
                    "attached=" + (attached != null));
                ui.Chooser = p => 0;
            }

            // P4 45167b 미격파 — 조우 덱·버린 더미가 비면 복제 생성 없이 지급 없음
            {
                Game g = S45PACampaignGame(ui, 46);
                g.W83MissionScheme.Def = CardDatabase.Get("45167a");
                g.EncounterDeck.Clear();
                g.EncounterDiscard.Clear();
                int fd0 = g.Active.FacedownEncounters.Count;
                g.W83FlipMission(false);
                Check(g.Active.FacedownEncounters.Count == fd0 &&
                      !g.EncounterDeck.Any(c => c.Def.Code == "45165") &&
                      !g.Active.FacedownEncounters.Any(c => c.Def.Code == "45165"),
                    "P4 45167b 덱 없음: 45165 복제 생성 없이 지급 없음",
                    "fd=" + g.Active.FacedownEncounters.Count + "/" + fd0);
            }

            // P5 45179a — 같은 아이콘 카드는 동료 1명까지, 다른 아이콘이면 2명
            {
                Game g = S45PACampaignGame(ui, 47);
                g.W83MissionAllies.Clear();
                g.W83MissionMinions.Clear();
                Card sinister = g.NewCard("45179a");
                sinister.Zone = Zone.Play; sinister.MaxHp = 5;
                g.W83MissionMinions.Add(sinister);
                S45PAMissionAlly(g, "동료A", 0, 2, "energy");
                S45PAMissionAlly(g, "동료B", 0, 2, "energy");
                g.W83MissionScheme.Threat = 10;
                S45PASetDeckTop(g, "01088", "01088");   // 에너지·에너지
                g.W83MissionAttempt(g.W83MissionTeam);
                Check(g.W83MissionScheme.Threat == 8,
                    "P5 시니스터: 같은 에너지 2장이면 참가 1명(저지 2)",
                    "threat=" + g.W83MissionScheme.Threat);

                Game g2 = S45PACampaignGame(ui, 48);
                g2.W83MissionAllies.Clear();
                g2.W83MissionMinions.Clear();
                Card sinister2 = g2.NewCard("45179a");
                sinister2.Zone = Zone.Play; sinister2.MaxHp = 5;
                g2.W83MissionMinions.Add(sinister2);
                S45PAMissionAlly(g2, "동료A", 0, 2, "energy");
                S45PAMissionAlly(g2, "동료B", 0, 2, "mental");
                g2.W83MissionScheme.Threat = 10;
                S45PASetDeckTop(g2, "01088", "01089");   // 에너지·정신
                g2.W83MissionAttempt(g2.W83MissionTeam);
                Check(g2.W83MissionScheme.Threat == 6,
                    "P5 시니스터: 에너지+정신이면 참가 2명(저지 4)",
                    "threat=" + g2.W83MissionScheme.Threat);
            }

            // A4 — 같은 인원수에서 공격/저지 합이 갈리면 플레이어가 고른다
            {
                Game g = S45PACampaignGame(ui, 49);
                g.W83MissionAllies.Clear();
                g.W83MissionMinions.Clear();
                S45PAMissionAlly(g, "공격동료", 5, 0, "energy");
                S45PAMissionAlly(g, "저지동료", 0, 5, "energy");
                g.W83MissionScheme.Threat = 10;
                S45PASetDeckTop(g, "01088", "01089");   // 버림 2장 중 에너지만 둘 다와 맞음
                bool prompted = false;
                ui.Chooser = p =>
                {
                    if (p.Title.Contains("참가 동료 배정"))
                    {
                        prompted = true;
                        int i = p.Options.FindIndex(o => o.Label.Contains("저지동료"));
                        return i >= 0 ? i : 0;
                    }
                    return 0;
                };
                g.W83MissionAttempt(g.W83MissionTeam);
                Check(prompted && g.W83MissionScheme.Threat == 5,
                    "A4 임무 배정: 저지 동료를 골라 위협 10-5=5",
                    "prompted=" + prompted + " threat=" + g.W83MissionScheme.Threat);
                ui.Chooser = p => 0;
            }

            // A1 45141 — 비공개 진입·본문 무효면 When Revealed 없음, 공개면 혼란
            {
                Game g = NewSetup(ui, "dark_beast", Difficulty.Normal,
                    CardDatabase.Scenario("dark_beast").Recommend, "bishop", 45);
                g.Identity.Status &= ~Status.Confused;
                Card oracle = S45PAMinion(g, "45141");
                CardSystem.TryMinionEnter(g, oracle, null, null, false);
                Check(!g.Identity.Confused, "A1 45141 비공개 진입: 혼란 없음");
                g.VivianBlankedCards.Add(oracle);
                CardSystem.TryMinionEnter(g, oracle, null, null, true);
                Check(!g.Identity.Confused, "A1 45141 본문 무효 공개: 혼란 없음");
                g.VivianBlankedCards.Remove(oracle);
                CardSystem.TryMinionEnter(g, oracle, null, null, true);
                Check(g.Identity.Confused, "A1 45141 공개: 혼란");
            }

            // A5 45137 — 자기 아이덴티티 장착물만 일상 행동 사용 가능
            {
                Game g = NewSetup(ui, "dark_beast", Difficulty.Normal,
                    CardDatabase.Scenario("dark_beast").Recommend, "bishop", 45);
                g.Form = Form.AlterEgo; g.RecalcIdentity();
                Card mutant = g.NewCard("45137");
                mutant.Zone = Zone.Play;
                mutant.Host = g.Villain;
                g.Villain.Attachments.Add(mutant);
                g.W83EscapedMutantAction(mutant);
                Check(g.Villain.Attachments.Contains(mutant),
                    "A5 45137 남의 장착물: 행동 거부·카드 유지");
                g.Villain.Attachments.Remove(mutant);
                mutant.Host = g.Identity;
                g.Identity.Attachments.Add(mutant);
                g.W83EscapedMutantAction(mutant);
                Check(!g.Identity.Attachments.Contains(mutant) &&
                      g.EncounterDiscard.Contains(mutant),
                    "A5 45137 자기 장착물: 특수 해결 후 버림");
            }

            // A6 45153 — 격파 시 공용 활성화(히어로=공격, 일상=암약)
            {
                Game g = NewSetup(ui, "en_sabah_nur", Difficulty.Normal,
                    CardDatabase.Scenario("en_sabah_nur").Recommend, "bishop", 45);
                g.Form = Form.Hero; g.RecalcIdentity();
                Card scheme = g.NewCard("45153");
                scheme.Zone = Zone.Play; scheme.Threat = 1;
                g.SideSchemes.Add(scheme);
                int dmg0 = g.Identity.Damage;
                S45PAStackBoost(g, "45125");
                ui.Chooser = p => p.Mode == ChoiceMode.Defense
                    ? p.Options.FindIndex(o => (o.Tag as string) == "none" && o.Enabled) : 0;
                g.RemoveThreat(scheme, 1, "테스트");
                Check(g.Identity.Damage > dmg0, "A6 45153 히어로 형태: 빌런 공격 활성화",
                    "dmg=" + g.Identity.Damage + "/" + dmg0);

                Game g2 = NewSetup(ui, "en_sabah_nur", Difficulty.Normal,
                    CardDatabase.Scenario("en_sabah_nur").Recommend, "bishop", 45);
                g2.Form = Form.AlterEgo; g2.RecalcIdentity();
                Card scheme2 = g2.NewCard("45153");
                scheme2.Zone = Zone.Play; scheme2.Threat = 1;
                g2.SideSchemes.Add(scheme2);
                int threat0 = g2.Threat;
                int dmg02 = g2.Identity.Damage;
                S45PAStackBoost(g2, "45125");
                ui.Chooser = p => 0;
                g2.RemoveThreat(scheme2, 1, "테스트");
                Check(g2.Threat > threat0 && g2.Identity.Damage == dmg02,
                    "A6 45153 일상 형태: 빌런 암약 활성화(위협 증가·피해 없음)",
                    "threat=" + g2.Threat + "/" + threat0 + " dmg=" + g2.Identity.Damage);
            }

            // A7·A8 45178 — 조우 공개도 손 경유로 공개+드로우, 드로우 진입도 같은 반응
            {
                Game g = NewSetup(ui, "dark_beast", Difficulty.Normal,
                    CardDatabase.Scenario("dark_beast").Recommend, "bishop", 45);
                int hand0 = g.Hand.Count;
                Card refugees = g.NewCard("45178");
                g.ResolveEncounter(refugees);
                Check(g.Play.Contains(refugees) && !g.Hand.Contains(refugees) &&
                      g.Hand.Count == hand0 + 1,
                    "A7 45178 조우 공개: 손 경유 공개+1장 드로우",
                    "hand=" + g.Hand.Count + "/" + hand0);

                Game g2 = NewSetup(ui, "dark_beast", Difficulty.Normal,
                    CardDatabase.Scenario("dark_beast").Recommend, "bishop", 45);
                g2.Deck.Clear();
                Card refugees2 = g2.NewCard("45178");
                refugees2.Zone = Zone.Deck; refugees2.Owner = g2.Active;
                g2.Deck.Add(refugees2);
                for (int i = 0; i < 5; i++)
                {
                    Card c = g2.NewCard("01088");
                    c.Zone = Zone.Deck; c.Owner = g2.Active;
                    g2.Deck.Add(c);
                }
                int hand02 = g2.Hand.Count;
                g2.DrawCard();
                Check(g2.Play.Contains(refugees2) && g2.Hand.Count == hand02 + 1,
                    "A8 45178 드로우 진입: 공개+1장 드로우",
                    "hand=" + g2.Hand.Count + "/" + hand02);
            }

            // A9 45165 — 임무가 없으면 고를 수 있는 쪽(피해+쇄도)만
            {
                Game g = NewSetup(ui, "dark_beast", Difficulty.Normal,
                    CardDatabase.Scenario("dark_beast").Recommend, "bishop", 45);
                g.Form = Form.Hero; g.RecalcIdentity();
                int dmg0 = g.Identity.Damage;
                int fd0 = g.Active.FacedownEncounters.Count;
                Card crisis = g.NewCard("45165");
                g.ResolveEncounter(crisis);
                Check(g.Identity.Damage == dmg0 + 1 &&
                      g.Active.FacedownEncounters.Count == fd0 + 1,
                    "A9 45165 임무 없음: 피해 1+쇄도 강제",
                    "dmg=" + g.Identity.Damage + " fd=" + g.Active.FacedownEncounters.Count);
            }

            // D1 — baseThreatFixed 데이터 플래그
            {
                bool missionsPerHero = new[] { "45166a", "45167a", "45168a", "45169a", "45170a" }
                    .All(c => CardDatabase.Get(c).BaseThreat == 5 &&
                              !CardDatabase.Get(c).BaseThreatFixed);
                Check(missionsPerHero, "D1 임무 음모 5종: 시작 위협 5[per_hero](fixed 아님)");
                Check(CardDatabase.Get("45177").BaseThreat == 2 &&
                      CardDatabase.Get("45177").BaseThreatFixed,
                    "D1 45177 북미 방파제: 시작 위협 고정 2(+Hinder 2[per_hero])");
            }
        }
    }
}
