using System;
using System.Linq;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>
    /// 전수조사 구간 13 확정 오류 킵 수정(2026-12-24) 회귀 테스트.
    /// 1) 13004 타이니 압살 2) 13013 초과 피해 위협 제거 3) 13019 저지 이중 가산
    /// 4) 13001a 격파 주체 5) 13014 경호·형태 유전·기절 대체
    /// 6) 13003·13001c 분할 저지 순찰·저지 제한 7) 13031 순찰
    /// 8) 13027·14025 인당 시작 위협 9) 13005 급속 성장 반응 창·형태 잠금
    /// 10) 14002 동료 기본 방어 반응 + 번역(14006 괄호 삭제·printed=기본 유지)
    /// </summary>
    public static partial class Program
    {
        private static Card S13Minion(Game g, string code, int hp)
        {
            Card m = g.NewCard(code);
            m.Zone = Zone.Play; m.MaxHp = hp; m.Damage = 0; m.EngagedWith = g.Active;
            g.Minions.Add(m);
            return m;
        }

        private static Card S13Scheme(Game g, string code, int threat)
        {
            Card s = g.NewCard(code);
            s.Zone = Zone.Play; s.Threat = threat;
            g.SideSchemes.Add(s);
            return s;
        }

        private static Card S13Hand(Game g, string code)
        {
            Card c = g.NewCard(code);
            c.Zone = Zone.Hand;
            g.Hand.Add(c);
            return c;
        }

        private static void CoreAuditSection13Keep20261224(StubUi ui)
        {
            Section("전수조사 구간13 확정 오류 킵 (2026-12-24)");
            ui.MultiChooser = null; ui.PayOverride = null;

            // 1) 13004 정밀 타격 — 타이니 압살 초과 피해가 빌런에게 간다
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "wasp");
                g.ChangeHeroForm(false);   // 타이니
                g.Hand.Clear(); g.Minions.Clear();
                Card m = S13Minion(g, "01121", 3);
                Card ev = GiveCard(g, "13004");
                ui.Chooser = p =>
                {
                    if (p.Title == "작지만 강하다") return -1;
                    int i = p.Options.FindIndex(o => o.Tag == m);
                    return i >= 0 ? i : (p.Cancelable ? -1 : 0);
                };
                g.PlayCardFree(ev);
                Check(!g.Minions.Contains(m) && g.Villain.Damage == 5,
                    "13004: 타이니 8피해, 체력 3 하수인 초과 5점이 빌런에게(압살)",
                    "villainDamage=" + g.Villain.Damage);
            }

            // 2) 13013 난전 속으로 — 초과 피해만큼 메인 음모 위협 제거
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "wasp");
                g.ChangeHeroForm(false);
                g.Hand.Clear(); g.Minions.Clear(); g.Threat = 5;
                Card m = S13Minion(g, "01121", 2);
                Card ev = GiveCard(g, "13013");
                ui.Chooser = p =>
                {
                    if (p.Title == "작지만 강하다") return -1;
                    int i = p.Options.FindIndex(o => o.Tag == m);
                    return i >= 0 ? i : (p.Cancelable ? -1 : 0);
                };
                g.PlayCardFree(ev);
                Check(!g.Minions.Contains(m) && g.Threat == 1,
                    "13013: 6피해 체력 2 하수인 초과 4만큼 메인 위협 제거(5→1)",
                    "threat=" + g.Threat);
            }

            // 3) 13019 스파이더맨 동료 — 저지 +2가 +4로 이중 가산되지 않는다
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "wasp");
                g.ChangeHeroForm(false);
                g.Play.Clear();
                Card ally = g.NewCard("13019"); ally.Zone = Zone.Play; ally.MaxHp = ally.Def.Hp;
                g.Play.Add(ally);
                ally.TempThw = 2;
                Check(g.AllyThw(ally) == ally.Def.Thw + 2,
                    "13019: 저지 선택 시 THW +2만(기본 1+2=3)",
                    "allyThw=" + g.AllyThw(ally));
                ally.TempThw = 0; ally.TempAtk = 2;
                Check(g.AllyAtk(ally) == ally.Def.Atk + 2,
                    "13019: 공격 선택 시 ATK +2(기본 2+2=4)",
                    "allyAtk=" + g.AllyAtk(ally));
            }

            // 4) 13001a 작지만 강하다 — 동료 격파에는 발동하지 않고 와스프 격파에만 발동
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "wasp");
                g.ChangeHeroForm(false);
                g.Hand.Clear(); g.Minions.Clear(); g.Play.Clear();
                Card ally = g.NewCard("01011"); ally.Zone = Zone.Play; ally.MaxHp = ally.Def.Hp;
                g.Play.Add(ally);
                Card m = S13Minion(g, "01121", 1);
                ui.Prompts.Clear();
                ui.Chooser = p => 0;   // 제시되면 받아들여 빌런 피해로 드러나게 한다
                g.AllyAttack(ally, m);
                Check(!g.Minions.Contains(m) && g.Villain.Damage == 0 &&
                      !ui.Prompts.Any(p => p.Title == "작지만 강하다"),
                    "13001a: 동료가 하수인을 격파하면 작지만 강하다 미제시",
                    "villainDamage=" + g.Villain.Damage);
                Card m2 = S13Minion(g, "01121", 1);
                g.Identity.Exhausted = false;
                g.HeroAttackTarget(m2);
                Check(!g.Minions.Contains(m2) && g.Villain.Damage == 1,
                    "13001a: 와스프 기본 공격으로 격파하면 빌런 피해 1",
                    "villainDamage=" + g.Villain.Damage);
            }
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "wasp");
                g.Hand.Clear();
                ui.Chooser = p => p.Cancelable ? -1 : 0;
                g.ChangeHeroForm(false);
                g.Play.Clear(); g.SideSchemes.Clear();
                Card ally = g.NewCard("01011"); ally.Zone = Zone.Play; ally.MaxHp = ally.Def.Hp;
                g.Play.Add(ally);
                Card s = S13Scheme(g, "01108", 1);
                ui.Prompts.Clear();
                ui.Chooser = p => 0;
                g.AllyThwart(ally, s);
                Check(!g.SideSchemes.Contains(s) && g.Villain.Damage == 0 &&
                      !ui.Prompts.Any(p => p.Title == "작지만 강하다"),
                    "13001a: 동료가 부가 음모를 격파하면 작지만 강하다 미제시",
                    "villainDamage=" + g.Villain.Damage);
                Card s2 = S13Scheme(g, "01108", 1);
                g.Identity.Exhausted = false;
                g.HeroThwartTarget(s2);
                Check(!g.SideSchemes.Contains(s2) && g.Villain.Damage == 1,
                    "13001a: 와스프 기본 저지로 격파하면 빌런 피해 1",
                    "villainDamage=" + g.Villain.Damage);
            }

            // 5) 13014 기습 — 경호 적용, 기절 대체, 형태 유전
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "wasp");
                g.Hand.Clear(); g.Minions.Clear();
                Card guard = S13Minion(g, "01101", 3);   // 경호 하수인
                GiveCard(g, "13014");
                ui.Prompts.Clear();
                ui.Chooser = p =>
                {
                    if (p.Title == "작지만 강하다") return -1;
                    int i = p.Options.FindIndex(o => o.Tag == guard);
                    if (i >= 0) return i;
                    i = p.Options.FindIndex(o => o.Label.Contains("기습"));
                    return i >= 0 ? i : (p.Cancelable ? -1 : 0);
                };
                g.ChangeHeroForm(false);   // 형태 전환 뒤 기습 제시
                Check(ui.Prompts.Any(p => p.Title.Contains("기습") &&
                        p.Options.All(o => o.Tag != g.Villain)) && g.Villain.Damage == 0,
                    "13014: 경호 하수인이 있으면 빌런은 공격 대상 후보에서 제외",
                    "villainDamage=" + g.Villain.Damage);
            }
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "wasp");
                g.ChangeHeroForm(false);
                g.Hand.Clear(); g.Minions.Clear();
                g.Identity.Status |= Status.Stunned;
                Card ev = GiveCard(g, "13014");
                ui.Chooser = p =>
                {
                    int i = p.Options.FindIndex(o => o.Label.Contains("기습"));
                    return i >= 0 ? i : (p.Cancelable ? -1 : 0);
                };
                g.FormChangedThisRound = false;
                g.ChangeHeroForm(true);   // 자이언트 전환 뒤 기습 제시
                Check(!g.Identity.Stunned && g.Villain.Damage == 0 && g.Discard.Contains(ev),
                    "13014: 기절 상태면 기습은 기절 제거로 대체되고 피해 없음",
                    "stunned=" + g.Identity.Stunned + " villainDamage=" + g.Villain.Damage);
            }
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "ms-marvel");
                g.Hand.Clear(); g.Minions.Clear();
                Card ev = GiveCard(g, "13014");
                ui.Prompts.Clear();
                ui.Chooser = p =>
                {
                    if (p.Title == "형태 유전") return 0;
                    int i = p.Options.FindIndex(o => o.Tag == g.Villain);
                    if (i >= 0) return i;
                    i = p.Options.FindIndex(o => o.Label.Contains("기습"));
                    return i >= 0 ? i : (p.Cancelable ? -1 : 0);
                };
                g.FlipForm();   // 일상 → 히어로 전환 뒤 기습 제시
                Check(ui.Prompts.Any(p => p.Title == "형태 유전") && g.Hand.Contains(ev),
                    "13014: 형태 전환 반응으로 낸 공격 이벤트도 형태 유전 제시·손으로 반환",
                    "morph=" + ui.Prompts.Count(p => p.Title == "형태 유전") + " hand=" + string.Join(",", g.Hand.Select(c => c.Def.Code)) + " discard=" + g.Discard.Contains(ev));
            }

            // 6) 13003 거인의 도움·자이언트 분할 저지 — 순찰·저지 제한 필터
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "wasp");
                g.ChangeHeroForm(true);   // 자이언트
                g.Hand.Clear(); g.Minions.Clear(); g.SideSchemes.Clear(); g.Threat = 5;
                S13Minion(g, "16119", 6);   // 순찰 하수인
                Card side = S13Scheme(g, "01108", 4);
                Card blocked = S13Scheme(g, "27133", 3);   // 자원봉사: 저지 불가
                Card ev = GiveCard(g, "13003");
                ui.Prompts.Clear();
                ui.Chooser = p =>
                {
                    int i = p.Options.FindIndex(o => o.Tag == side);
                    if (i >= 0) return i;
                    return p.Options.Count - 1;   // 분할량 최대
                };
                g.PlayCardFree(ev);
                Check(g.Threat == 5 && side.Threat == 0 && blocked.Threat == 3 &&
                      ui.Prompts.All(p => p.Options.All(o => o.Tag != g.MainScheme && o.Tag != blocked)),
                    "13003: 자이언트 분할 저지는 순찰 중인 메인·저지 제한 음모를 후보에서 제외",
                    "threat=" + g.Threat + " side=" + side.Threat + " blocked=" + blocked.Threat);
            }
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "wasp");
                g.ChangeHeroForm(false);   // 타이니
                g.Hand.Clear(); g.Minions.Clear(); g.SideSchemes.Clear(); g.Threat = 5;
                S13Minion(g, "16119", 6);
                Card side = S13Scheme(g, "01108", 4);
                Card ev = GiveCard(g, "13003");
                ui.Prompts.Clear();
                ui.Chooser = p =>
                {
                    int i = p.Options.FindIndex(o => o.Tag == side);
                    return i >= 0 ? i : (p.Cancelable ? -1 : 0);
                };
                g.PlayCardFree(ev);
                Check(g.Threat == 5 && side.Threat == 1 &&
                      ui.Prompts.All(p => p.Options.All(o => o.Tag != g.MainScheme)),
                    "13003: 타이니 단일 저지도 순찰 중인 메인 음모 후보 제외",
                    "threat=" + g.Threat + " side=" + side.Threat);
            }

            // 7) 13031 방해 공작 — 순찰 중 메인 음모 저지 불가
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "wasp");
                g.ChangeHeroForm(false);
                g.Hand.Clear(); g.Minions.Clear(); g.Threat = 5;
                S13Minion(g, "16119", 6);
                Card ev = GiveCard(g, "13031");
                ui.Chooser = p => p.Cancelable ? -1 : 0;
                g.PlayCardFree(ev);
                Check(g.Threat == 5, "13031: 순찰 하수인과 교전 중에는 메인 위협 제거 불가",
                    "threat=" + g.Threat);
                g.Minions.Clear();
                Card ev2 = GiveCard(g, "13031");
                g.PlayCardFree(ev2);
                Check(g.Threat == 2, "13031: 순찰이 없으면 위협 2+단계 1 제거(5→2)",
                    "threat=" + g.Threat);
            }

            // 8) 13027·14025 인당 시작 위협
            {
                Game g = NewDuo(ui);
                Check(g.SideSchemeBaseThreat(g.NewCard("13027")) == 4 &&
                      g.SideSchemeBaseThreat(g.NewCard("14025")) == 4,
                    "인당 시작 위협: 2인에서 13027·14025 모두 4");
                Game solo = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "wasp");
                Check(solo.SideSchemeBaseThreat(solo.NewCard("13027")) == 2 &&
                      solo.SideSchemeBaseThreat(solo.NewCard("14025")) == 2,
                    "인당 시작 위협: 1인에서는 13027·14025 모두 2");
            }

            // 9) 13005 급속 성장 — 형태 전환 반응 창 + 형태 잠금 검사
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "wasp");
                g.ChangeHeroForm(false);
                g.Hand.Clear(); g.Minions.Clear();
                S13Hand(g, "13005"); S13Hand(g, "13014");
                S13Hand(g, "01088"); S13Hand(g, "01088");
                ui.Prompts.Clear();
                ui.Chooser = p =>
                {
                    if (p.Title == "급속 성장") return 0;
                    if (p.Options.All(o => o.Label.StartsWith("피해 "))) return p.Options.Count - 1;
                    int i = p.Options.FindIndex(o => o.Tag == g.Villain);
                    if (i >= 0) return i;
                    i = p.Options.FindIndex(o => o.Label.Contains("기습"));
                    return i >= 0 ? i : (p.Cancelable ? -1 : 0);
                };
                g.HeroAttackTarget(g.Villain);
                // 기습 3 + 자이언트 기본 공격 2 + 급속 성장 +2 = 7
                Check(g.Size == HeroSize.Giant && g.Villain.Damage == 7,
                    "13005: 자이언트 전환 뒤 기습 반응 창이 열리고 기본 공격 +2",
                    "size=" + g.Size + " villainDamage=" + g.Villain.Damage);
            }
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "wasp");
                g.ChangeHeroForm(false);
                g.Hand.Clear(); g.Minions.Clear();
                GiveCard(g, "13005");
                g.Active.V192FormLockedNextTurn = true;
                ui.Prompts.Clear();
                ui.Chooser = p => 0;
                g.HeroAttackTarget(g.Villain);
                Check(g.Size == HeroSize.Tiny &&
                      !ui.Prompts.Any(p => p.Title == "급속 성장"),
                    "13005: 형태 잠금 중에는 급속 성장이 제시되지 않는다",
                    "size=" + g.Size);
            }

            // 10) 14002 스칼렛 위치 동료 — 기본 방어에서도 반응 제시
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
                g.Form = Form.Hero;
                g.Hand.Clear(); g.Minions.Clear(); g.Play.Clear();
                Card ally = g.NewCard("14002"); ally.Zone = Zone.Play; ally.MaxHp = ally.Def.Hp;
                g.Play.Add(ally);
                Card boost = g.NewCard("01121"); boost.Zone = Zone.EncounterDeck;   // 공격 부스트 0
                Card top = g.NewCard("27133"); top.Zone = Zone.EncounterDeck;       // 부스트 아이콘 2
                g.EncounterDeck.Insert(0, top);
                g.EncounterDeck.Insert(0, boost);
                ui.Prompts.Clear();
                ui.Chooser = p =>
                {
                    if (p.Mode == ChoiceMode.Defense) return p.IndexOfTag("ally");
                    if (p.Title == "스칼렛 위치") return 0;
                    int i = p.Options.FindIndex(o => o.Tag == ally);
                    return i >= 0 ? i : (p.Cancelable ? -1 : 0);
                };
                g.VillainAttacks("테스트");
                Check(ui.Prompts.Any(p => p.Title == "스칼렛 위치") && ally.Exhausted &&
                      ally.Damage == 0 && g.EncounterDiscard.Contains(top),
                    "14002: 동료 방어 시 조우 덱을 버리고 부스트 2만큼 방어 +2(라이노 공격 2 상쇄)",
                    "allyDamage=" + ally.Damage);
            }

            // 번역·데이터
            {
                var cyclone = CardDatabase.Get("14006");
                Check(!cyclone.Text.Contains("비용으로 지불한 자원 수"),
                    "14006: 실물에 없는 괄호 설명 삭제", cyclone.Text);
                var nadia = CardDatabase.Get("13001b");
                var dreams = CardDatabase.Get("13026");
                Check(nadia.Text.Contains("기본 [mental] 자원") && !nadia.Text.Contains("인쇄") &&
                      dreams.Text.Contains("기본 [mental] 자원") && !dreams.Text.Contains("인쇄"),
                    "13001b·13026: printed [mental] resource는 확정 번역 '기본 [mental] 자원' 유지");
            }
        }
    }
}
