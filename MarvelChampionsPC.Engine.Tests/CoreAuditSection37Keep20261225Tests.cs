using System;
using System.Collections.Generic;
using System.Linq;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.EngineTests
{
    public static partial class Program
    {
        private static Card S37Side(Game g, string code, int threat)
        {
            Card c = g.NewCard(code);
            c.Zone = Zone.Play;
            c.Threat = threat;
            g.SideSchemes.Add(c);
            return c;
        }

        private static Card S37Ally(Game g, string code)
        {
            Card c = g.NewCard(code);
            c.Zone = Zone.Play;
            c.MaxHp = c.Def.Hp;
            g.Play.Add(c);
            return c;
        }

        private static Card S37Minion(Game g, string code)
        {
            Card c = g.NewCard(code);
            c.Zone = Zone.Play;
            c.MaxHp = c.Def.Hp;
            c.EngagedWith = g.Active;
            g.Minions.Add(c);
            return c;
        }

        private static void CoreAuditSection37Keep20261225(StubUi ui)
        {
            Section("전수조사 구간37 확정·판단·근사 킵 (2026-12-25)");
            ui.MultiChooser = null; ui.PayOverride = null; ui.Chooser = p => p.Cancelable ? -1 : 0;

            // 번역·데이터 T1~T3
            Check(CardDatabase.Get("40022").Text.Contains("[[팀]]"),
                "T1 40022 한글 본문 [[팀]] 제한");
            Check(CardDatabase.Get("39045").TextEn.Contains("play that card for free"),
                "T2 39045 textEn 실물 문구 for free");
            Check(CardDatabase.Get("40037a").Text.Contains("당신의 덱"),
                "T3 40037a 한글 소유격");

            // E1·E2·A6 과거로 되돌리기 40033 (2인 케이블+도미노)
            {
                var g = new Game(ui, 37);
                g.NewGame(new GameSetup("rhino", Difficulty.Normal, "bomb_scare", "cable")
                    { PlayerCount = 2, HeroKey2 = "domino" });
                g.SideSchemes.Clear(); g.Minions.Clear();
                Card bt = S37Side(g, "40033", 4);
                PlayerState cable = g.Players[0], other = g.Players[1];
                using (g.As(other)) g.RemoveThreat(bt, 1, "테스트");
                Check(bt.Threat == 4, "E1 40033 — 다른 플레이어는 이 음모 위협 제거 불가", bt.Threat.ToString());
                using (g.As(cable)) g.RemoveThreat(bt, 1, "테스트");
                Check(bt.Threat == 3, "E1 40033 — 케이블은 이 음모 위협 제거 가능", bt.Threat.ToString());
                int v0 = g.Villain.Damage;
                using (g.As(cable)) g.DealDamage(g.Villain, 2, false, "테스트");
                Check(g.Villain.Damage == v0, "E2 40033 — 케이블은 빌런(교전 아님)에게 피해 불가",
                    g.Villain.Damage + "/" + v0 + " kind=" + g.Villain.Def.Kind + " / " + string.Join(" | ", g.Log.TakeLast(6)));
                g.W115UnpreventableGuard = true;
                try { using (g.As(cable)) g.DealDamage(g.Villain, 2, false, "테스트"); }
                finally { g.W115UnpreventableGuard = false; }
                Check(g.Villain.Damage == v0, "E2 40033 — 방지 불가 피해도 제한 적용");
                using (g.As(other)) g.DealDamage(g.Villain, 2, false, "테스트");
                Check(g.Villain.Damage == v0 + 2, "E2 40033 — 다른 플레이어는 빌런 피해 가능");
                // A6 출처 카드 조종자 기준: 활성은 케이블이지만 도미노 카드 효과면 도미노 기준
                using (g.As(cable)) using (g.EffectScope(other.Identity)) g.RemoveThreat(bt, 1, "테스트");
                Check(bt.Threat == 3, "A6 40033 — 출처 조종자가 다른 플레이어면 제거 불가", bt.Threat.ToString());
                using (g.As(other)) using (g.EffectScope(cable.Identity)) g.RemoveThreat(bt, 1, "테스트");
                Check(bt.Threat == 2, "A6 40033 — 출처 조종자가 케이블이면 제거 가능", bt.Threat.ToString());
            }

            // E3 데스록 40025 장착 후보
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "cable", 37);
                g.Form = Form.Hero; g.Minions.Clear();
                Card dl = S37Ally(g, "40025");
                foreach (string code in new[] { "03032", "04015", "40030", "45014" })
                {
                    Card u = g.NewCard(code); u.Zone = Zone.Discard; g.Discard.Add(u);
                }
                ui.Prompts.Clear();
                ui.Chooser = p => 0;
                g.W71DeathlokEnter(dl);
                var pickPrompt = ui.Prompts.LastOrDefault(p => p.Title.Contains("장착할 업그레이드"));
                Check(pickPrompt != null && pickPrompt.Options.Count == 2,
                    "E3 40025 — 음모 장착(03032)·[[어벤져]] 제한(04015) 후보 제외, 보조 무기·첨단 슈트만",
                    pickPrompt == null ? "프롬프트 없음" : pickPrompt.Options.Count.ToString());
                Check(dl.Attachments.Count == 1, "E3 40025 — 고른 업그레이드 장착");
            }

            // E4 사이미타 40029 — 스트라이프 취소·장착 플레이
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "cable", 37);
                g.Form = Form.Hero; g.Minions.Clear();
                Card ps = g.NewCard("40029"); ps.Zone = Zone.Play; g.Play.Add(ps);
                Card stryfe = S37Minion(g, "40032");
                Card ev = GiveCard(g, "40003");   // 사이오닉 이벤트
                ui.Chooser = p => 0;
                int v0 = g.Villain.Damage;
                g.PlayCardFree(ev);
                Check(ps.Exhausted && g.Villain.Damage == v0 + 2,
                    "E4 40029 — 스트라이프가 취소해도 사이미타 반응 발동");
            }
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "cable", 37);
                g.Form = Form.Hero; g.Minions.Clear();
                Card ps = g.NewCard("40029"); ps.Zone = Zone.Play; g.Play.Add(ps);
                Card shield = GiveCard(g, "34007");   // 사이오닉 장착 업그레이드
                ui.Chooser = p => 0;
                int v0 = g.Villain.Damage;
                g.PlayCard(shield);
                Check(ps.Exhausted && g.Villain.Damage == v0 + 2,
                    "E4 40029 — 장착하는 사이오닉 업그레이드 플레이에도 반응 발동",
                    "exhausted=" + ps.Exhausted + " villain=" + g.Villain.Damage);
            }

            // E5 트롤 39044 동료 한도
            {
                Game g = NewSetup(ui, "mojo", Difficulty.Normal, "crime", "spider-man", 37);
                g.Minions.Clear();
                S37Ally(g, "01002"); S37Ally(g, "40039"); S37Ally(g, "40024");
                Card inDiscard = g.NewCard("40039"); inDiscard.Zone = Zone.Discard; g.Discard.Add(inDiscard);
                ui.Chooser = p => 0;
                g.W66TrollDefeat(g.NewCard("39044"));
                Check(g.AllyCount <= g.AllyLimit, "E5 39044 — 한도 초과 동료 즉시 정리",
                    g.AllyCount + "/" + g.AllyLimit);
            }

            // E6 늑대인간 무리 39052 격파 훅
            {
                Game g = NewSetup(ui, "mojo", Difficulty.Normal, "crime", "spider-man", 37);
                g.Minions.Clear(); g.Play.RemoveAll(c => c.Def != null && c.Def.Code == "39066");
                Card dog = S37Ally(g, "44013");   // 격파될 때 적 하나에게 피해 1
                Card wolf = S37Minion(g, "39052");
                ui.Chooser = p => 0;
                int v0 = g.Villain.Damage;
                g.W66WerewolfEnter(wolf);
                Check(g.Villain.Damage == v0 + 1, "E6 39052 — 동료의 격파될 때 능력 발동",
                    g.Villain.Damage + " / " + string.Join(" | ", g.Log.TakeLast(10)));
                Check(wolf.Attachments.Contains(dog) && dog.FaceDown,
                    "E6 39052 — 격파된 동료는 아래에 뒷면으로");
            }

            // E7 심부름 퀘스트 39045 — 덱에서 플레이는 손에서 플레이 아님
            {
                Game g = NewSetup(ui, "mojo", Difficulty.Normal, "crime", "spider-man", 37);
                g.Form = Form.Hero; g.Minions.Clear();
                Card karma = g.NewCard("38011"); karma.Zone = Zone.Deck;
                g.Deck.Clear(); g.Deck.Add(karma);
                Card minion = S37Minion(g, "39068");
                ui.Prompts.Clear();
                ui.Chooser = p => 0;
                g.W66FetchQuestDefeat(g.NewCard("39045"));
                Check(g.Play.Contains(karma), "E7 39045 — 덱에서 찾아 플레이됨");
                Check(!ui.Prompts.Any(p => p.Title.Contains("카르마")),
                    "E7 39045 — 카르마 손에서 플레이 반응 미발동");
                Check(g.Minions.Contains(minion), "E7 39045 — 하수인 조종 없음");
            }

            // P1 와일드 와일드 모조 39066 간접 피해 — 사용자 결정(점마다 +1) 고정
            {
                Game g = NewSetup(ui, "mojo", Difficulty.Normal, "crime", "spider-man", 37);
                g.Minions.Clear();
                Card env = g.NewCard("39066"); env.Zone = Zone.Play; g.Play.Add(env);
                int d0 = g.Identity.Damage;
                ui.Chooser = p => 0;
                g.AssignDamage(2, "테스트");
                Check(g.Identity.Damage == d0 + 4,
                    "P1 39066 — 간접 피해 2점은 점마다 +1로 4점 (2026-12-12 결정)",
                    g.Identity.Damage.ToString());
            }

            // P2 행운의 여신 40041 치료 대상에 적 캐릭터 포함
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "domino", 37);
                g.Form = Form.Hero; g.Minions.Clear();
                g.Villain.Damage = 5;   // [energy] 2개라 치료 2회
                Card top = g.NewCard("01088");   // [energy] 자원 카드
                g.Deck.Clear(); g.Deck.Add(top);
                ui.Chooser = p =>
                {
                    for (int i = 0; i < p.Options.Count; i++)
                        if (p.Options[i].Label != null && p.Options[i].Label.Contains(g.Villain.Name)) return i;
                    return 0;
                };
                g.W71LuckBeALady();
                Check(g.Villain.Damage == 1, "P2 40041 — 빌런도 치료 대상", g.Villain.Damage.ToString());
            }

            // P3 데드풀 40024 — 결과 피해 적용 뒤 치료, 서부극 +1 포함 판정
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "cable", 37);
                g.Minions.Clear();
                Card dp = S37Ally(g, "40024"); dp.MaxHp = 3; dp.Damage = 2;
                g.ConsequentialDamage(dp, 3, "공격");
                Check(g.Play.Contains(dp) && dp.Damage == 2,
                    "P3 40024 — 결과 피해 3을 받고 치료 3 (피해 2 남음)", dp.Damage.ToString());
            }
            {
                Game g = NewSetup(ui, "mojo", Difficulty.Normal, "crime", "spider-man", 37);
                g.Minions.Clear();
                Card env = g.NewCard("39066"); env.Zone = Zone.Play; g.Play.Add(env);
                Card dp = S37Ally(g, "40024"); dp.MaxHp = 3; dp.Damage = 1;
                g.ConsequentialDamage(dp, 1, "공격");   // 서부극 +1로 2점 → 격파 상황
                Check(g.Play.Contains(dp) && dp.Damage == 0,
                    "P3 40024 — 서부극 +1까지 포함해 격파 판정·치료", dp.Damage.ToString());
            }

            // A1 인쇄 자원 출처 — 업그레이드 능력(효과 출처 범위) 피해
            {
                Game g = NewSetup(ui, "mojo", Difficulty.Normal, "crime", "spider-man", 37);
                g.Minions.Clear(); g.Play.RemoveAll(c => c.Def != null && c.Def.Code == "39066");
                Card dragon = S37Minion(g, "39042"); dragon.MaxHp = 20;
                Card up = g.NewCard("01007");   // [energy] 인쇄 자원 업그레이드
                ui.Chooser = p => p.Cancelable ? -1 : 0;
                using (g.EffectScope(up)) g.DealDamage(dragon, 3, false, "테스트");
                Check(dragon.Damage == 6, "A1 39042 — [energy] 업그레이드 능력 피해 2배",
                    dragon.Damage + " / " + string.Join(" | ", g.Log.TakeLast(10)));
            }

            // A2 고블린 39043 방지 불가 피해에도 면역 (구간36 A4 확인)
            {
                Game g = NewSetup(ui, "mojo", Difficulty.Normal, "crime", "spider-man", 37);
                g.Minions.Clear();
                Card goblin = S37Minion(g, "39043"); goblin.MaxHp = 5;
                g.W115UnpreventableGuard = true;
                try { g.DealDamage(goblin, 2, false, "테스트"); }
                finally { g.W115UnpreventableGuard = false; }
                Check(goblin.Damage == 0, "A2 39043 — 방지 불가 피해도 [physical] 아니면 받지 않음");
            }

            // A4 아이스-테로이드 M 39059 본문 무효면 라운드 끝 소환 없음
            {
                Game g = NewSetup(ui, "mojo", Difficulty.Normal, "crime", "spider-man", 37);
                g.Minions.Clear(); g.SideSchemes.Clear();
                Card ice = S37Side(g, "39059", 2);
                Card minion = g.NewCard("39068"); minion.Zone = Zone.EncounterDeck;
                g.EncounterDeck.Clear(); g.EncounterDeck.Add(minion);
                // 본문 무효 부여 (가족 문제 39061 방식의 공용 검사에 걸리는 상태)
                g.VivianBlankedCards.Add(ice);
                ui.Chooser = p => 0;
                g.W66IceTeroidEndOfRound();
                Check(g.Minions.Count == 0, "A4 39059 — 본문 무효면 라운드 끝 소환 없음");
            }

            // A5 별난 커플 39063 — 한도 제외 동료는 버릴 후보 아님
            {
                Game g = NewSetup(ui, "mojo", Difficulty.Normal, "crime", "spider-man", 37);
                g.Minions.Clear();
                Card longshot = S37Ally(g, "39071");   // 한도 제외
                S37Ally(g, "01002"); S37Ally(g, "40039");
                Card obligation = g.NewCard("39063");
                ui.Chooser = p => 0;
                g.W66ResolveObligation(obligation);
                Check(g.Play.Contains(longshot), "A5 39063 — 롱샷(한도 제외)은 버려지지 않음");
                Check(g.AllyCount <= g.AllyLimit, "A5 39063 — 한도 안으로 정리",
                    g.AllyCount + "/" + g.AllyLimit);
            }

            // A8 모조 파일 39047 — 휴대전화 경유 동료 공격 결과 피해 -1
            {
                Game g = NewSetup(ui, "mojo", Difficulty.Normal, "crime", "spider-man", 37);
                g.Form = Form.Hero; g.Minions.Clear();
                Card env = g.NewCard("39047"); env.Zone = Zone.Play; g.Play.Add(env);
                Card ally = S37Ally(g, "01002"); ally.MaxHp = 5;
                Card minion = S37Minion(g, "39068"); minion.MaxHp = 10;
                Card phone = g.NewCard("47019"); phone.Zone = Zone.Play; phone.Counters = 1;
                g.Play.Add(phone);
                g.Identity.Exhausted = true;   // 동료만 후보
                ui.Chooser = p =>
                {
                    for (int i = 0; i < p.Options.Count; i++)
                        if (p.Options[i].Label != null && p.Options[i].Label.Contains(minion.Name)) return i;
                    return 0;
                };
                g.W84CellPhoneAction(phone);
                Check(minion.Damage > 0 && ally.Damage == 0,
                    "A8 39047 — 휴대전화 경유 동료 공격도 결과 피해 -1",
                    "minion=" + minion.Damage + " ally=" + ally.Damage);
            }
        }
    }
}
