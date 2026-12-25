using System;
using System.Collections.Generic;
using System.Linq;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>
    /// 정리 2단계 묶음1(2026-12-25) — 공격/저지 라벨 공용 판정.
    /// C1 충격타 05031/41014 · C2 태클 05015/56049 · C3 치고 빠지기 18020/37020 ·
    /// C4 카운터 펀치 01077·21062/19014 · A7 스카이 디스트로이어 27055/50057 ·
    /// A5 팔콘 03011/23014 · 근사5 진동 저항 14027·크리 전투 갑옷 16131.
    /// </summary>
    public static partial class Program
    {
        private static Card S2Minion(Game g, string code, int hp)
        {
            Card m = g.NewCard(code);
            m.Zone = Zone.Play;
            m.MaxHp = hp;
            m.EngagedWith = g.Active;
            g.Minions.Add(m);
            return m;
        }

        private static Card S2Attach(Game g, Card host, string code)
        {
            Card a = g.NewCard(code);
            a.Zone = Zone.Play;
            a.Host = host;
            host.Attachments.Add(a);
            return a;
        }

        // 비용 3 이벤트를 [physical] 자원(힘 01090 = physical 2)으로 낼 수 있게 손패를 채운다.
        private static Card S2EventWithPhysical(Game g, string code)
        {
            g.Hand.Clear();
            Card ev = g.NewCard(code);
            ev.Zone = Zone.Hand;
            ev.Owner = g.Active;
            g.Hand.Add(ev);
            for (int i = 0; i < 2; i++)
            {
                Card res = g.NewCard("01090");
                res.Zone = Zone.Hand;
                res.Owner = g.Active;
                g.Hand.Add(res);
            }
            return ev;
        }

        private static void CleanupStage2Bundle1_20261225(StubUi ui)
        {
            Section("정리 2단계 묶음1 — 공격/저지 라벨 공용 판정 (2026-12-25)");
            ui.MultiChooser = null; ui.PayOverride = null; ui.Chooser = p => 0;

            // ── 라벨 판정 자체
            Check(Game.DefHasAbilityLabel(CardDatabase.Get("01077"), "Attack") &&
                  Game.DefHasAbilityLabel(CardDatabase.Get("18020"), "Attack") &&
                  Game.DefHasAbilityLabel(CardDatabase.Get("18020"), "Thwart") &&
                  !Game.DefHasAbilityLabel(CardDatabase.Get("03011"), "Attack") &&
                  !Game.DefHasAbilityLabel(CardDatabase.Get("27055"), "Attack") &&
                  Game.DefHasAbilityLabel(CardDatabase.Get("08010"), "Attack"),
                "묶음1 라벨 판정 — (attack)/(attack/thwart) 인정, 팔콘·스카이 디스트로이어는 아님");

            // ── C1·C2 충격타/태클: 재판도 원본처럼 공격 피해라 보복이 발생한다
            foreach (var (code, stunned) in new[]
                     { ("05031", false), ("41014", false), ("05015", true), ("56049", true) })
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man", 42);
                g.Form = Form.Hero; g.RecalcIdentity();
                g.Minions.Clear();
                Card whiplash = S2Minion(g, "01172", 10);   // 위플래시 — 보복 1
                int idDmg0 = g.Identity.Damage;
                Card ev = S2EventWithPhysical(g, code);
                ui.Chooser = p =>
                {
                    int i = p.Options.FindIndex(o => ReferenceEquals(o.Tag, whiplash));
                    return i >= 0 ? i : 0;
                };
                g.PlayCard(ev);
                Check(whiplash.Damage == 3 && (stunned ? whiplash.Stunned : whiplash.Confused) &&
                      g.Identity.Damage == idDmg0 + 1,
                    "C1/C2 " + code + " 피해 3은 공격 피해 — 상태 부여 + 보복 1",
                    "minionDmg=" + whiplash.Damage + " idDmg=" + g.Identity.Damage);
            }

            // ── C3 치고 빠지기: 순찰 중이면 메인 음모는 후보에서 빠지고 부가 음모만 고른다
            foreach (string code in new[] { "18020", "37020" })
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man", 42);
                g.Form = Form.Hero; g.RecalcIdentity();
                g.Minions.Clear(); g.SideSchemes.Clear();
                S2Minion(g, "16119", 10);   // 바둔 중위 — 순찰
                Card side = g.NewCard("01109");
                side.Zone = Zone.Play; side.Threat = 5;
                g.SideSchemes.Add(side);
                g.Threat = 5;
                int villainDmg0 = g.Villain.Damage;
                Card ev = S2EventWithPhysical(g, code);
                ui.Prompts.Clear();
                ui.Chooser = p =>
                {
                    int i = p.Options.FindIndex(o => ReferenceEquals(o.Tag, g.Villain));
                    if (i >= 0) return i;
                    int j = p.Options.FindIndex(o => ReferenceEquals(o.Tag, side));
                    return j >= 0 ? j : 0;
                };
                g.PlayCard(ev);
                var schemePrompt = ui.Prompts.LastOrDefault(p => p.Title == "음모 선택");
                Check(g.Villain.Damage == villainDmg0 + 2 && side.Threat == 3 && g.Threat == 5 &&
                      schemePrompt != null &&
                      !schemePrompt.Options.Any(o => ReferenceEquals(o.Tag, g.MainScheme)),
                    "C3 " + code + " 저지 라벨 — 순찰 중 메인 음모 후보 제외, 부가 음모 위협 -2",
                    "side=" + side.Threat + " main=" + g.Threat);
            }

            // ── C3 치고 빠지기: 공격 대상이 없어도 위협 제거는 진행한다
            foreach (string code in new[] { "18020", "37020" })
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man", 42);
                g.Form = Form.Hero; g.RecalcIdentity();
                g.Minions.Clear(); g.SideSchemes.Clear();
                g.Villain = null;   // 유효한 공격 대상 없음
                g.Threat = 5;
                Card ev = S2EventWithPhysical(g, code);
                ui.Chooser = p => 0;
                g.PlayCard(ev);
                Check(g.Threat == 3,
                    "C3 " + code + " 공격 대상 없어도 위협 2 제거 진행",
                    "threat=" + g.Threat);
            }

            // ── C4 카운터 펀치: 세 코드 모두 경호 중 빌런 불가, 하수인에게는 가능
            foreach (string code in new[] { "01077", "21062", "19014" })
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man", 42);
                g.Form = Form.Hero; g.RecalcIdentity();
                g.Hand.Clear(); g.Minions.Clear();
                Card guard = S2Minion(g, "01101", 10);   // 하이드라 용병 — 경호
                Card cp = CaHand(g, g.Active, code);
                var vsVillain = g.CounterPunchOffers(g.Villain);
                var vsGuard = g.CounterPunchOffers(guard);
                Check(vsVillain.Count == 1 && !vsVillain[0].Available() &&
                      vsGuard.Count == 1 && vsGuard[0].Available(),
                    "C4 " + code + " 경호 중 빌런에게는 제시 불가, 경호 하수인에게는 가능");
                int atk = g.HeroAtk;
                ui.Chooser = p => 0;
                bool used = vsGuard[0].Use();
                Check(used && guard.Damage == atk && !g.Hand.Contains(cp) && g.Discard.Contains(cp),
                    "C4 " + code + " 공격력만큼 피해 + 카드 버림",
                    "guardDmg=" + guard.Damage + " atk=" + atk);
            }

            // ── C4 카운터 펀치: 기절 상태면 전체 취소 + 기절만 제거 (세 코드)
            foreach (string code in new[] { "01077", "21062", "19014" })
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man", 42);
                g.Form = Form.Hero; g.RecalcIdentity();
                g.Hand.Clear(); g.Minions.Clear();
                g.Identity.Status |= Status.Stunned;
                int villainDmg0 = g.Villain.Damage;
                Card cp = CaHand(g, g.Active, code);
                var offers = g.CounterPunchOffers(g.Villain);
                ui.Chooser = p => 0;
                bool used = offers.Count == 1 && offers[0].Use();
                Check(used && g.Villain.Damage == villainDmg0 && !g.Identity.Stunned &&
                      g.Discard.Contains(cp),
                    "C4 " + code + " 기절 시 피해 없이 기절만 제거");
            }

            // ── C4 카운터 펀치: 손패 취급 영역(조캐스타 장착)에서도 제시 (세 코드)
            foreach (string code in new[] { "01077", "21062", "19014" })
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man", 42);
                g.Form = Form.Hero; g.RecalcIdentity();
                g.Hand.Clear(); g.Minions.Clear();
                Card jocasta = CaPlay(g, g.Active, "26013");
                Card cp = S2Attach(g, jocasta, code);
                int villainDmg0 = g.Villain.Damage;
                var offers = g.CounterPunchOffers(g.Villain);
                ui.Chooser = p => 0;
                bool used = offers.Count == 1 && offers[0].Available() && offers[0].Use();
                Check(used && g.Villain.Damage == villainDmg0 + g.HeroAtk &&
                      !jocasta.Attachments.Contains(cp) && g.Discard.Contains(cp),
                    "C4 " + code + " 조캐스타 장착 상태에서도 제시·사용",
                    "offers=" + offers.Count);
            }

            // ── A7 스카이 디스트로이어: 사본마다 반응, 경호 무시, 코드 혼합
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man", 42);
                g.Form = Form.Hero; g.RecalcIdentity();
                g.Minions.Clear();
                S2Minion(g, "01101", 10);   // 경호 하수인 교전 중
                Card sky1 = CaPlay(g, g.Active, "50057");
                Card sky2 = CaPlay(g, g.Active, "50057");
                Card sky3 = CaPlay(g, g.Active, "27055");
                int villainDmg0 = g.Villain.Damage;
                ui.Prompts.Clear();
                ui.Chooser = p =>
                {
                    int i = p.Options.FindIndex(o => ReferenceEquals(o.Tag, g.Villain));
                    return i >= 0 ? i : 0;
                };
                g.SmAfterCardPlayed(g.NewCard("01073"));   // 트리스켈리온 [[S.H.I.E.L.D.]]
                int asks = ui.Prompts.Count(p => p.Title == "스카이 디스트로이어");
                Check(asks == 3 && sky1.Exhausted && sky2.Exhausted && sky3.Exhausted &&
                      g.Villain.Damage == villainDmg0 + 6,
                    "A7 스카이 디스트로이어 3장(50057×2+27055) 사본마다 반응, 경호 무시하고 빌런 피해 6",
                    "asks=" + asks + " villainDmg=" + g.Villain.Damage);
            }

            // ── A7 스카이 디스트로이어: 적이 없으면 묻지 않고, 거절하면 소진하지 않는다
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man", 42);
                g.Form = Form.Hero; g.RecalcIdentity();
                g.Minions.Clear();
                Card sky = CaPlay(g, g.Active, "50057");
                g.Villain = null;
                ui.Prompts.Clear(); ui.Chooser = p => 0;
                g.SmAfterCardPlayed(g.NewCard("01073"));
                Check(!ui.Prompts.Any(p => p.Title == "스카이 디스트로이어") && !sky.Exhausted,
                    "A7 50057 적 없으면 사용 여부를 묻지 않는다");
            }
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man", 42);
                g.Form = Form.Hero; g.RecalcIdentity();
                Card sky = CaPlay(g, g.Active, "50057");
                int villainDmg0 = g.Villain.Damage;
                ui.Chooser = p => -1;
                g.SmAfterCardPlayed(g.NewCard("01073"));
                Check(!sky.Exhausted && g.Villain.Damage == villainDmg0,
                    "A7 50057 거절하면 소진·피해 없음");
            }

            // ── A7 스카이 디스트로이어: 실제 플레이 경로에서 한 번만 제시 (이중 제시 없음)
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man", 42);
                g.Form = Form.Hero; g.RecalcIdentity();
                g.Hand.Clear();
                Card sky = CaPlay(g, g.Active, "50057");
                Card shield = CaHand(g, g.Active, "01073");   // 트리스켈리온 비용 1
                CaHand(g, g.Active, "01090");
                int villainDmg0 = g.Villain.Damage;
                ui.Prompts.Clear();
                ui.Chooser = p =>
                {
                    int i = p.Options.FindIndex(o => ReferenceEquals(o.Tag, g.Villain));
                    return i >= 0 ? i : 0;
                };
                g.PlayCard(shield);
                int asks = ui.Prompts.Count(p => p.Title == "스카이 디스트로이어");
                Check(asks == 1 && sky.Exhausted && g.Villain.Damage == villainDmg0 + 2,
                    "A7 50057 SHIELD 카드 플레이 뒤 한 번만 제시·피해 2",
                    "asks=" + asks);
            }

            // ── A5 팔콘: 순찰 우회 직접 제거 + 배반 장수 합산 (두 코드)
            foreach (string code in new[] { "03011", "23014" })
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man", 42);
                g.Form = Form.Hero; g.RecalcIdentity();
                g.Minions.Clear(); g.SideSchemes.Clear();
                S2Minion(g, "16119", 10);   // 순찰 하수인 교전 중
                g.Threat = 5;
                // 조우 덱 맨 위: 배반 2장 + 배반 아닌 카드 1장
                g.EncounterDeck.Insert(0, g.NewCard("01109"));
                g.EncounterDeck.Insert(0, g.NewCard("01106"));
                g.EncounterDeck.Insert(0, g.NewCard("01106"));
                Card ally = CaPlay(g, g.Active, code);
                ui.Prompts.Clear();
                ui.Chooser = p =>
                {
                    int i = p.Options.FindIndex(o => ReferenceEquals(o.Tag, g.MainScheme));
                    return i >= 0 ? i : 0;
                };
                if (code == "03011")
                    new MarvelChampionsPC.Engine.Cards.Handlers.FalconHandler()
                        .OnEnterPlay(MarvelChampionsPC.Engine.Cards.CardSystem.Runtime(g), ally);
                else
                    new MarvelChampionsPC.Engine.Cards.Handlers.W4BFalcon()
                        .OnEnterPlay(MarvelChampionsPC.Engine.Cards.CardSystem.Runtime(g), ally);
                int schemePicks = ui.Prompts.Count(p => p.Title == "음모 선택");
                Check(g.Threat == 3 && schemePicks == 1,
                    "A5 " + code + " 순찰 우회해 메인 음모 위협 합산 2 제거, 음모 선택 1회",
                    "threat=" + g.Threat + " picks=" + schemePicks);
            }

            // ── A5 팔콘: 거절 가능 (23014 — 03011은 구간5A 기존 테스트), 위기면 메인 음모 불가
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man", 42);
                g.Form = Form.Hero; g.RecalcIdentity();
                g.Threat = 5;
                g.EncounterDeck.Insert(0, g.NewCard("01106"));
                Card ally = CaPlay(g, g.Active, "23014");
                ui.Chooser = p =>
                {
                    for (int i = 0; i < p.Options.Count; i++)
                        if (p.Options[i].Label == "넘어간다") return i;
                    return 0;
                };
                new MarvelChampionsPC.Engine.Cards.Handlers.W4BFalcon()
                    .OnEnterPlay(MarvelChampionsPC.Engine.Cards.CardSystem.Runtime(g), ally);
                Check(g.Threat == 5, "A5 23014 반응 거절 시 위협 제거 없음");
            }
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man", 42);
                g.Form = Form.Hero; g.RecalcIdentity();
                g.SideSchemes.Clear();
                Card crisis = g.NewCard("01108");   // 군중 통제 — 위기 아이콘
                crisis.Zone = Zone.Play; crisis.Threat = 4;
                g.SideSchemes.Add(crisis);
                g.Threat = 5;
                g.EncounterDeck.Clear();
                g.EncounterDeck.Add(g.NewCard("01106"));   // 배반 1장
                g.EncounterDeck.Add(g.NewCard("01109"));
                g.EncounterDeck.Add(g.NewCard("01109"));
                Card ally = CaPlay(g, g.Active, "23014");
                ui.Prompts.Clear(); ui.Chooser = p => 0;
                new MarvelChampionsPC.Engine.Cards.Handlers.W4BFalcon()
                    .OnEnterPlay(MarvelChampionsPC.Engine.Cards.CardSystem.Runtime(g), ally);
                var schemePrompt = ui.Prompts.LastOrDefault(p => p.Title == "음모 선택");
                Check(g.Threat == 5 && crisis.Threat == 3 && schemePrompt != null &&
                      !schemePrompt.Options.Any(o => ReferenceEquals(o.Tag, g.MainScheme)),
                    "A5 23014 위기 아이콘이 있으면 메인 음모는 후보에서 제외",
                    "main=" + g.Threat + " crisis=" + crisis.Threat);
            }

            // ── 근사5 진동 저항·크리 전투 갑옷: 공격 라벨 능력의 직접 피해 -1씩
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man", 42);
                g.Form = Form.Hero; g.RecalcIdentity();
                S2Attach(g, g.Villain, "14027");
                S2Attach(g, g.Villain, "16131");
                Card bite = CaPlay(g, g.Active, "08010");   // 위도우의 이빨 (attack)
                int dealt;
                using (g.EffectScope(bite)) dealt = g.DealDamage(g.Villain, 4, false, "위도우의 이빨");
                Check(dealt == 2 && g.Villain.Damage == 2,
                    "근사5 공격 라벨 능력 직접 피해에 진동 저항·크리 전투 갑옷 각 -1",
                    "dealt=" + dealt);
                // 공격 라벨이 아닌 효과 피해는 줄지 않는다
                Card sky = CaPlay(g, g.Active, "27055");
                using (g.EffectScope(sky)) dealt = g.DealDamage(g.Villain, 4, false, "스카이 디스트로이어");
                Check(dealt == 4 && g.Villain.Damage == 6,
                    "근사5 공격이 아닌 피해는 진동 저항·크리 전투 갑옷 감소 없음",
                    "dealt=" + dealt);
                // 범위 없는 직접 피해도 줄지 않는다
                dealt = g.DealDamage(g.Villain, 1, false, "테스트");
                Check(dealt == 1, "근사5 범위 없는 직접 피해는 감소 없음", "dealt=" + dealt);
            }

            // ── 근사5: [[Attack]] 이벤트 직접 피해에도 크리 전투 갑옷 -1 (전에는 진동만)
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man", 42);
                g.Form = Form.Hero; g.RecalcIdentity();
                S2Attach(g, g.Villain, "16131");
                g.ResolvingEventCard = g.NewCard("05031");
                int dealt = g.DealDamage(g.Villain, 3, false, "충격타");
                g.ResolvingEventCard = null;
                Check(dealt == 2, "근사5 공격 이벤트 직접 피해에 크리 전투 갑옷 -1", "dealt=" + dealt);
            }

            // ── 근사5: 준비 카드 (attack) 반응 경로에서도 -1 (위도우의 이빨 실제 발동)
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man", 42);
                g.Form = Form.Hero; g.RecalcIdentity();
                g.Minions.Clear();
                CaPlay(g, g.Active, "08010");
                Card minion = S2Minion(g, "01172", 10);
                S2Attach(g, minion, "14027");
                ui.Chooser = p => 0;
                g.OfferPreparationMinionEnter(minion);
                Check(minion.Damage == 1 && minion.Stunned,
                    "근사5 위도우의 이빨 피해 2가 진동 저항으로 1, 기절은 그대로",
                    "dmg=" + minion.Damage);
            }

            // ── 근사5: Strike 경유 기본 공격은 이중 감소하지 않는다
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man", 42);
                g.Form = Form.Hero; g.RecalcIdentity();
                g.Identity.Exhausted = false;
                S2Attach(g, g.Villain, "14027");
                S2Attach(g, g.Villain, "16131");
                int atk = g.HeroAtk;
                ui.Chooser = p => 0;
                g.HeroAttackTarget(g.Villain);
                Check(g.Villain.Damage == Math.Max(0, atk - 2),
                    "근사5 기본 공격은 진동·크리 각 -1만 (DealDamage 이중 감소 없음)",
                    "dmg=" + g.Villain.Damage + " atk=" + atk);
            }

            // ── 공용 저지 라벨: (저지) 능력 범위 안에서는 기본값 선택·Direct 제거도 저지로 본다
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man", 42);
                g.Form = Form.Hero; g.RecalcIdentity();
                g.Minions.Clear(); g.SideSchemes.Clear();
                S2Minion(g, "16119", 10);   // 순찰
                Card side = g.NewCard("01109");
                side.Zone = Zone.Play; side.Threat = 5;
                g.SideSchemes.Add(side);
                g.Threat = 5;
                Card telepathy = CaPlay(g, g.Active, "41024");   // 텔레파시 (thwart)
                ui.Prompts.Clear(); ui.Chooser = p => 0;
                Card picked;
                using (g.EffectScope(telepathy))
                {
                    picked = g.PickSchemeForThreatRemoval(2);
                    g.RemoveThreat(g.MainScheme, 2, "텔레파시");   // Direct로 넘겨도 저지 판정
                }
                var schemePrompt = ui.Prompts.LastOrDefault(p => p.Title == "음모 선택");
                Check(picked == side && schemePrompt != null &&
                      !schemePrompt.Options.Any(o => ReferenceEquals(o.Tag, g.MainScheme)) &&
                      g.Threat == 5,
                    "공용 저지 라벨 — 텔레파시 범위에서 순찰 중 메인 음모 후보 제외·직접 제거 차단",
                    "threat=" + g.Threat);
            }

            ui.Chooser = p => 0;
        }
    }
}
