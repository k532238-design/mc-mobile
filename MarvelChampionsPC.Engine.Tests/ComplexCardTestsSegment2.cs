using System;
using System.Linq;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>
    /// 테스트 없는 복잡한 카드 구간 2 — 웨이브4~6(코드 21~38).
    /// cards.json 중 테스트 소스에 코드가 없던 카드에서, 메인 음모/빌런 면과
    /// 같은 이름 중복을 빼고 단독 공개·플레이·활성화로 검증할 수 있는 카드를
    /// 효과 본문 길이와 조건·선택·반응 키워드 수로 매긴 복잡도 순으로 30장 골랐다.
    /// 각 카드는 카드 본문의 핵심 결과를 실제 공개/플레이/공격 경로로 확인한다.
    /// Program.cs 등록: ComplexCardTestsSegment2(ui); 한 줄.
    /// </summary>
    public static partial class Program
    {
        /// <summary>키워드가 든 선택지를 먼저 고르고, 없으면 방어 창 '맞기'(none), 그다음 첫 활성 선택지.</summary>
        private static void Cx2Chooser(StubUi ui, params string[] keywords)
        {
            ui.Chooser = p =>
            {
                foreach (string kw in keywords)
                    if (p.Title != null && p.Title.Contains(kw))
                        for (int i = 0; i < p.Options.Count; i++)
                            if (p.Options[i].Enabled && p.Options[i].Tag != "none" &&
                                !p.Options[i].Label.Contains("넘어간다") &&
                                !p.Options[i].Label.Contains("사용하지"))
                                return i;
                foreach (string kw in keywords)
                    for (int i = 0; i < p.Options.Count; i++)
                        if (p.Options[i].Enabled && p.Options[i].Label.Contains(kw)) return i;
                int none = p.IndexOfTag("none");
                if (none >= 0 && p.Options[none].Enabled) return none;
                for (int i = 0; i < p.Options.Count; i++) if (p.Options[i].Enabled) return i;
                return p.Cancelable ? -1 : 0;
            };
        }

        private static Game Cx2Game(StubUi ui, string hero = "spider-man",
            string scenario = "rhino", string module = "bomb_scare")
        {
            Game g = NewSetup(ui, scenario, Difficulty.Normal, module, hero);
            ui.MultiChooser = null;
            ui.PayOverride = null;
            ui.OpenPicks = 1;
            ui.Prompts.Clear();
            Cx2Chooser(ui);
            g.Form = Form.Hero;
            g.Hand.Clear(); // 시작 손패의 난입/취소 카드가 공개 효과를 가로채지 않게 한다
            return g;
        }

        private static Card Cx2Reveal(Game g, string code)
        {
            Card c = g.NewCard(code);
            c.Zone = Zone.EncounterDeck;
            g.EncounterDeck.Insert(0, c);
            g.RevealEncounterCard("복잡 카드 구간2 공개");
            return c;
        }

        private static Card Cx2Play(Game g, string code)
        {
            Card c = g.NewCard(code);
            c.Zone = Zone.Play;
            c.Owner = g.Active;
            if (c.Def.Hp > 0) c.MaxHp = c.Def.Hp;
            c.Counters = c.Def.DefaultCounters;
            g.Play.Add(c);
            return c;
        }

        private static Card Cx2Minion(Game g, string code)
        {
            Card c = g.NewCard(code);
            c.Zone = Zone.Play;
            c.MaxHp = c.Def.Hp;
            c.EngagedWith = g.Active;
            g.Minions.Add(c);
            return c;
        }

        private static Card Cx2Hand(Game g, params string[] codes)
        {
            g.Hand.Clear();
            Card first = null;
            foreach (string code in codes)
            {
                Card c = g.NewCard(code);
                c.Zone = Zone.Hand;
                c.Owner = g.Active;
                g.Hand.Add(c);
                if (first == null) first = c;
            }
            return first;
        }

        private static void Cx2Deck(Game g, params string[] codes)
        {
            g.Deck.Clear();
            g.Discard.Clear();
            foreach (string code in codes)
            {
                Card c = g.NewCard(code);
                c.Zone = Zone.Deck;
                c.Owner = g.Active;
                g.Deck.Add(c);
            }
        }

        /// <summary>부스트 아이콘 0인 카드로 조우 덱을 채워 공격 수치를 고정한다.</summary>
        private static void Cx2BoostDeck(Game g)
        {
            g.EncounterDeck.Clear();
            for (int i = 0; i < 8; i++)
            {
                Card c = g.NewCard("01098"); // 강화 라이노 슈트, 부스트 0
                c.Zone = Zone.EncounterDeck;
                g.EncounterDeck.Add(c);
            }
        }

        private static Card Cx2Attach(Game g, string code, Card host)
        {
            Card c = g.NewCard(code);
            c.Zone = Zone.Play;
            c.Host = host;
            host.Attachments.Add(c);
            return c;
        }

        private static string Cx2Prompts(StubUi ui)
        {
            return string.Join(" / ", ui.Prompts.Select(p =>
                p.Title + ":[" + string.Join(",", p.Options.Select(o => o.Label)) + "]"));
        }

        private static string Cx2Log(Game g)
        {
            return string.Join(" | ", g.Log.Skip(Math.Max(0, g.Log.Count - 3)));
        }

        private static void ComplexCardTestsSegment2(StubUi ui)
        {
            Section("테스트 없는 복잡한 카드 구간 2 — 웨이브4~6(코드 21~38) 상위 30장");
            Game g;
            Card c;

            // ── 21117 타노스의 갑옷 — 받는 피해 -1, 기본 공격 뒤 [energy][physical] 내고 버리기
            g = Cx2Game(ui, "spider-man", "thanos", "black_order");
            g.SideSchemes.Clear(); // 생크추어리(21116)가 있으면 플레이어 피해 자체가 막힌다
            Card armor = Cx2Reveal(g, "21117");
            Check(g.Villain.Attachments.Contains(armor),
                "21117 타노스의 갑옷 — 공개되면 타노스에게 장착", Cx2Log(g));
            int vd0 = g.Villain.Damage;
            g.DealDamage(g.Villain, 3, false, "테스트");
            Check(g.Villain.Damage == vd0 + 2, "21117 타노스의 갑옷 — 빌런이 받는 피해 3→2",
                "빌런 피해 " + vd0 + "→" + g.Villain.Damage);
            Cx2Hand(g, "01088", "01090"); // [energy]2 · [physical]2
            Cx2Chooser(ui, "타노스의 갑옷", "버린다");
            vd0 = g.Villain.Damage;
            g.HeroBasicAttack();
            Check(!g.Villain.Attachments.Contains(armor),
                "21117 타노스의 갑옷 — 기본 공격 뒤 자원 내고 버림", Cx2Prompts(ui));
            Check(g.Villain.Damage == vd0 + 1,
                "21117 타노스의 갑옷 — 기본 공격 피해 2도 1로 감소",
                "빌런 피해 " + vd0 + "→" + g.Villain.Damage);

            // ── 21088 흘려도 될 피 — 교전 하수인 활성화 / 없으면 블랙 오더 하수인 탐색
            g = Cx2Game(ui);
            Cx2BoostDeck(g);
            Cx2Minion(g, "01101"); // 하이드라 용병 공격1
            int id0 = g.Identity.Damage;
            Cx2Reveal(g, "21088");
            Check(g.Identity.Damage == id0 + 1,
                "21088 흘려도 될 피 — 교전 중인 하수인이 공격해 피해 1",
                "아이덴티티 피해 " + id0 + "→" + g.Identity.Damage);
            g = Cx2Game(ui);
            Cx2BoostDeck(g);
            Card bo = g.NewCard("21089"); // 블랙 오더 보병
            bo.Zone = Zone.EncounterDiscard;
            g.EncounterDiscard.Add(bo);
            Cx2Reveal(g, "21088");
            Check(g.Minions.Contains(bo) && bo.EngagedWith == g.Active,
                "21088 흘려도 될 피 — 교전 하수인이 없으면 블랙 오더 하수인을 찾아 교전");

            // ── 22028 가모라(하수인) — 등장 시 가모라 동료 버림, 공격해 피해 주면 업그레이드 버림
            g = Cx2Game(ui);
            Cx2BoostDeck(g);
            Card gamoraAlly = Cx2Play(g, "22002");
            Card gamoraMinion = Cx2Reveal(g, "22028");
            Check(g.Minions.Contains(gamoraMinion) && !g.Play.Contains(gamoraAlly) &&
                  g.Discard.Contains(gamoraAlly),
                "22028 가모라 — 플레이에 들어오며 가모라 동료를 버림", Cx2Log(g));
            g = Cx2Game(ui);
            Cx2BoostDeck(g);
            gamoraMinion = Cx2Reveal(g, "22028");
            Card vest = Cx2Play(g, "01081"); // 방탄조끼(업그레이드)
            Cx2Chooser(ui, "방탄조끼");
            id0 = g.Identity.Damage;
            g.MinionAttack(gamoraMinion);
            Check(g.Identity.Damage == id0 + 2 && !g.Play.Contains(vest) && g.Discard.Contains(vest),
                "22028 가모라 — 공격해 피해 2를 준 뒤 업그레이드 1장을 버림",
                "피해 " + id0 + "→" + g.Identity.Damage + " " + Cx2Prompts(ui));

            // ── 23013 캡틴 마블(동료) — 등장 시 덱 위 4장, 기본 [energy] 있으면 피해 3, 2개 이상이면 기절
            g = Cx2Game(ui);
            Cx2Deck(g, "01088", "01089", "01090", "01088", "01089", "01089", "01089", "01089");
            Card cm = Cx2Hand(g, "23013", "01088", "01088", "01088");
            vd0 = g.Villain.Damage;
            g.PlayCard(cm);
            Check(g.Play.Contains(cm) && g.Deck.Count == 4,
                "23013 캡틴 마블 — 등장하며 덱 맨 위 4장을 버림", "덱 " + g.Deck.Count);
            Check(g.Villain.Damage == vd0 + 3 && g.Villain.Stunned,
                "23013 캡틴 마블 — 기본 [energy] 2개 이상이라 피해 3 + 기절",
                "빌런 피해 " + vd0 + "→" + g.Villain.Damage + " " + Cx2Prompts(ui));

            // ── 25016 영웅의 전당 — 하수인 격파 시 영광 카운터, 일상 행동으로 3개 제거해 3장 드로우
            g = Cx2Game(ui);
            Card hall = Cx2Play(g, "25016");
            Card merc = Cx2Minion(g, "01101");
            merc.Damage = 1; // 남은 체력 2 = 스파이더맨 기본 공격
            Cx2Chooser(ui, "영광", "하이드라 용병");
            g.HeroBasicAttack();
            Check(!g.Minions.Contains(merc) && hall.Counters == 1,
                "25016 영웅의 전당 — 하수인을 격파해 영광 카운터 1개",
                "카운터 " + hall.Counters + " " + Cx2Prompts(ui));
            hall.Counters = 3;
            g.Form = Form.AlterEgo;
            Cx2Deck(g, "01088", "01088", "01088", "01088", "01088");
            int hand0 = g.Hand.Count;
            g.ActivateCard(hall);
            Check(hall.Exhausted && hall.Counters == 0 && g.Hand.Count == hand0 + 3,
                "25016 영웅의 전당 — 일상 행동으로 소진·카운터 3개 제거·3장 드로우",
                "손패 " + hand0 + "→" + g.Hand.Count + " 카운터 " + hall.Counters);

            // ── 21029 동력 흡수 — 아이덴티티 장착, 턴 종료 피해 1, 일상 행동 [energy][energy]로 버림
            g = Cx2Game(ui);
            c = Cx2Reveal(g, "21029");
            Check(g.Identity.Attachments.Contains(c), "21029 동력 흡수 — 아이덴티티에 장착");
            g.Form = Form.AlterEgo;
            Cx2Hand(g, "01088");
            g.ActivateAttachment(c);
            Check(!g.Identity.Attachments.Contains(c) && g.EncounterDiscard.Contains(c),
                "21029 동력 흡수 — 일상 행동으로 [energy][energy] 내고 버림", Cx2Prompts(ui));
            g = Cx2Game(ui);
            Cx2BoostDeck(g);
            c = Cx2Reveal(g, "21029");
            g.Form = Form.AlterEgo;
            g.Villain.Status |= Status.Confused; // 빌런 암약 취소로 턴 종료 피해만 본다
            id0 = g.Identity.Damage;
            g.EndPlayerPhase();
            Check(g.Identity.Damage == id0 + 1 && g.Identity.Attachments.Contains(c),
                "21029 동력 흡수 — 턴이 끝난 뒤 피해 1",
                "피해 " + id0 + "→" + g.Identity.Damage);

            // ── 25031 매혹 — 비용 최고 동료를 본문 없는 하수인으로 바꿔 조종자와 교전
            g = Cx2Game(ui);
            Cx2BoostDeck(g);
            Card maria = Cx2Play(g, "01067");      // 비용 2
            Card mock = Cx2Play(g, "01083");       // 비용 3
            c = Cx2Reveal(g, "25031");
            Check(mock.Attachments.Contains(c) && !maria.Attachments.Contains(c),
                "25031 매혹 — 비용이 가장 높은 동료에게 장착");
            Check(g.Minions.Contains(mock) && !g.Play.Contains(mock) && mock.EngagedWith == g.Active,
                "25031 매혹 — 장착된 동료가 하수인이 되어 조종자와 교전");
            id0 = g.Identity.Damage;
            g.MinionAttack(mock);
            Check(g.Identity.Damage == id0 + 1,
                "25031 매혹 — 매료된 하수인의 공격 1이 그대로 들어감",
                "피해 " + id0 + "→" + g.Identity.Damage);

            // ── 21066 재생 순환 — 덱 위 5장 버리고 서로 다른 성향 수만큼 위협(기본은 성향 아님)
            g = Cx2Game(ui, "adam-warlock");
            g.Form = Form.AlterEgo;
            Cx2Deck(g, "01050", "01051", "01067", "01058", "01088",
                       "01089", "01089", "01089"); // 공격·공격·지휘·정의·기본
            int threat0 = g.Threat;
            Cx2Chooser(ui, "덱 맨 위", "버립니다");
            c = Cx2Reveal(g, "21066");
            Check(g.Deck.Count == 3 && g.Threat == threat0 + 3,
                "21066 재생 순환 — 5장 버리고 서로 다른 성향 3종만큼 위협 +3",
                "덱 " + g.Deck.Count + " 위협 " + threat0 + "→" + g.Threat + " " + Cx2Prompts(ui));
            Check(g.EncounterDiscard.Contains(c), "21066 재생 순환 — 해결 뒤 의무를 버림");

            // ── 27056 비밀 지키기 — 마일스 모랄레스 소진으로 게임에서 제거
            g = Cx2Game(ui, "miles-morales");
            g.Form = Form.AlterEgo;
            Cx2Chooser(ui, "소진", "제거");
            c = Cx2Reveal(g, "27056");
            Check(g.Identity.Exhausted && !g.Play.Contains(c) && !g.EncounterDiscard.Contains(c),
                "27056 비밀 지키기 — 일상 소진으로 의무를 게임에서 제거", Cx2Prompts(ui));

            // ── 27044 현장 요원 — S.H.I.E.L.D. 동료 결과 피해 1 방지(소진+지원 카운터 제거)
            g = Cx2Game(ui);
            Card agent = Cx2Play(g, "27044");
            maria = Cx2Play(g, "01067"); // S.H.I.E.L.D. 동료, 공격 결과 피해 1
            Cx2Chooser(ui, "현장 요원", "방지");
            vd0 = g.Villain.Damage;
            g.AllyAttack(maria, g.Villain);
            Check(g.Villain.Damage == vd0 + 1 && maria.Damage == 0,
                "27044 현장 요원 — 동료 공격은 들어가고 결과 피해 1은 방지",
                "동료 피해 " + maria.Damage + " " + Cx2Prompts(ui));
            Check(agent.Exhausted && agent.Counters == 2,
                "27044 현장 요원 — 소진하고 지원 카운터 3→2",
                "카운터 " + agent.Counters);

            // ── 27133 자원봉사 — 저지 불가 부가 음모, 일상 행동으로 자원 2 내고 회복 수치만큼 위협 제거
            g = Cx2Game(ui);
            c = Cx2Reveal(g, "27133");
            Check(g.SideSchemes.Contains(c) && c.Threat == 3,
                "27133 자원봉사 — 시작 위협 3으로 플레이에 들어옴", "위협 " + c.Threat);
            c.Threat = 5;
            g.Form = Form.AlterEgo; // 피터 파커 회복 3
            Cx2Hand(g, "01088");
            g.ActivateCard(c);
            Check(c.Threat == 2,
                "27133 자원봉사 — 자원 2를 내고 회복 수치 3만큼 위협 제거",
                "위협 5→" + c.Threat + " " + Cx2Log(g));

            g = Cx2Game(ui);
            c = Cx2Reveal(g, "27133");
            c.Threat = 5;
            g.Form = Form.AlterEgo;
            Cx2Hand(g, "01044"); // 비브라늄 — 만능 자원 2
            g.ActivateCard(c);
            Check(c.Threat == 2,
                "27133 자원봉사 — 만능 자원 2를 내면 일상 행동이 발동해 위협 5→2",
                "위협 " + c.Threat + " " + Cx2Log(g));

            // ── 30024 "핫도그가 정말 먹고 싶어!" — 소진+카툰 카운터 제거로 제거 / 기절 선택지
            g = Cx2Game(ui, "spider-ham");
            g.Form = Form.AlterEgo;
            g.Identity.Counters = 2; // 카툰 카운터
            Cx2Chooser(ui, "카툰", "제거");
            c = Cx2Reveal(g, "30024");
            Check(g.Identity.Exhausted && g.Identity.Counters == 1 &&
                  !g.Play.Contains(c) && !g.EncounterDiscard.Contains(c),
                "30024 핫도그 — 소진하고 카툰 카운터 1개를 제거해 의무를 게임에서 제거",
                "카운터 " + g.Identity.Counters + " " + Cx2Prompts(ui));
            g = Cx2Game(ui, "spider-ham");
            g.Form = Form.AlterEgo;
            Cx2Chooser(ui, "기절");
            c = Cx2Reveal(g, "30024");
            Check(g.Identity.Stunned && g.EncounterDiscard.Contains(c),
                "30024 핫도그 — 기절을 골라 의무를 버림", Cx2Prompts(ui));

            // ── 31019 역장 발생기 — 강제 난입으로 에너지 카운터만큼 피해 방지
            g = Cx2Game(ui);
            Card field = Cx2Play(g, "31019");
            Check(field.Counters == 6, "31019 역장 발생기 — 에너지 카운터 6개로 등장",
                "카운터 " + field.Counters);
            id0 = g.Identity.Damage;
            g.AttackPlayer(4, false, false, "테스트 공격", true, g.Villain);
            Check(g.Identity.Damage == id0 && field.Counters == 2,
                "31019 역장 발생기 — 피해 4를 카운터 4개로 전부 방지",
                "피해 " + id0 + "→" + g.Identity.Damage + " 카운터 " + field.Counters);
            g.AttackPlayer(5, false, false, "테스트 공격", true, g.Villain);
            Check(g.Identity.Damage == id0 + 3 && !g.Play.Contains(field),
                "31019 역장 발생기 — 남은 카운터 2개만 막고 3점은 들어가며 카드를 버림",
                "피해 " + id0 + "→" + g.Identity.Damage);

            // ── 32152 전기 충격 — 형태별 분기 + 메인 음모 자석 카운터 수만큼
            g = Cx2Game(ui);
            g.MainScheme.Counters = 2;
            id0 = g.Identity.Damage;
            Cx2Reveal(g, "32152");
            Check(g.Identity.Stunned && g.Identity.Damage == id0 + 2,
                "32152 전기 충격 — 히어로: 기절 + 자석 카운터 2개만큼 피해 2",
                "피해 " + id0 + "→" + g.Identity.Damage);
            g = Cx2Game(ui);
            g.Form = Form.AlterEgo;
            g.MainScheme.Counters = 2;
            threat0 = g.Threat;
            Cx2Reveal(g, "32152");
            Check(g.Identity.Confused && g.Threat == threat0 + 2,
                "32152 전기 충격 — 일상: 혼란 + 자석 카운터 2개만큼 위협 +2",
                "위협 " + threat0 + "→" + g.Threat);

            // ── 32117 마스터 몰드의 아이들 — 교전 하수인 각각 활성화(형태별 공격/암약)
            g = Cx2Game(ui);
            Cx2BoostDeck(g);
            Cx2Minion(g, "01101"); // 공격1
            id0 = g.Identity.Damage;
            Cx2Reveal(g, "32117");
            Check(g.Identity.Damage == id0 + 1,
                "32117 마스터 몰드의 아이들 — 히어로: 교전 하수인이 공격",
                "피해 " + id0 + "→" + g.Identity.Damage);
            g = Cx2Game(ui);
            g.Form = Form.AlterEgo;
            Cx2BoostDeck(g);
            Cx2Minion(g, "01182"); // 하이드라 병사 암약1
            threat0 = g.Threat;
            Cx2Reveal(g, "32117");
            Check(g.Threat == threat0 + 1,
                "32117 마스터 몰드의 아이들 — 일상: 교전 하수인이 암약해 위협 +1",
                "위협 " + threat0 + "→" + g.Threat);

            // ── 38028 의무실 — 결과 피해로 격파된 동료를 올려두고, 일상 행동으로 소진 상태 재플레이
            g = Cx2Game(ui);
            Card medbay = Cx2Play(g, "38028");
            maria = Cx2Play(g, "01067");
            maria.Damage = 1; // 체력 2, 공격 결과 피해 1로 격파
            Cx2Chooser(ui, "의무실");
            g.AllyAttack(maria, g.Villain);
            Check(medbay.Exhausted && !g.Play.Contains(maria) && !g.Discard.Contains(maria) &&
                  (medbay.Attachments.Contains(maria) || maria.Host == medbay),
                "38028 의무실 — 결과 피해로 격파된 동료를 소진해 이 카드 위에 놓음",
                Cx2Prompts(ui));
            g.Form = Form.AlterEgo;
            medbay.Exhausted = false;
            Cx2Hand(g, "01088"); // 동료 비용 2 지불
            g.ActivateCard(medbay);
            Check(g.Play.Contains(maria) && maria.Exhausted && medbay.Exhausted,
                "38028 의무실 — 일상 행동으로 동료를 소진된 채 다시 플레이",
                Cx2Log(g));

            // ── 38027 속아 넘어감 — 덱에 섞어 넣고 쇄도, 손에 들어오면 위협 2
            g = Cx2Game(ui);
            Cx2Deck(g, "01089", "01089", "01089", "01089", "01089", "01089");
            int facedown0 = g.Active.FacedownEncounters.Count;
            c = Cx2Reveal(g, "38027");
            Check(g.Deck.Contains(c) && g.Active.FacedownEncounters.Count == facedown0 + 1,
                "38027 속아 넘어감 — 플레이어 덱에 섞어 넣고 쇄도를 얻음");
            g.Deck.Remove(c);
            g.Deck.Insert(0, c);
            threat0 = g.Threat;
            g.DrawToHand(1);
            Check(g.Hand.Contains(c) && g.Threat == threat0 + 2,
                "38027 속아 넘어감 — 손에 들어온 뒤 메인 음모에 위협 2",
                "위협 " + threat0 + "→" + g.Threat);

            // ── 37011 비숍 — 적이 공격하면 에너지 카운터, 공격할 때 카운터당 공격 +2
            g = Cx2Game(ui);
            Card bishop = Cx2Play(g, "37011");
            Cx2BoostDeck(g);
            Card attacker = Cx2Minion(g, "01182"); // 하이드라 병사 공격2
            Cx2Chooser(ui, "비숍");
            id0 = g.Identity.Damage;
            g.MinionAttack(attacker);
            Check(g.Identity.Damage == id0 + 2 && bishop.Counters == 1,
                "37011 비숍 — 적이 당신을 공격한 뒤 에너지 카운터 1개",
                "카운터 " + bishop.Counters + " " + Cx2Prompts(ui));
            bishop.Counters = 2;
            g.Minions.Remove(attacker); // 경호 하수인이 있으면 빌런을 공격할 수 없다
            Cx2Chooser(ui, "에너지 카운터", "공격 +");
            vd0 = g.Villain.Damage;
            g.AllyAttack(bishop, g.Villain);
            Check(g.Villain.Damage == vd0 + 4 && bishop.Counters == 0 && bishop.Damage == 2,
                "37011 비숍 — 카운터 2개를 제거해 공격 0+4, 결과 피해 2",
                "빌런 피해 " + vd0 + "→" + g.Villain.Damage + " " + Cx2Prompts(ui));

            // ── 32082 잠입 — 덱에 섞어 넣고 쇄도, 손에 들어오면 동료/서포트 1장 버림
            g = Cx2Game(ui);
            Cx2Deck(g, "01089", "01089", "01089", "01089", "01089", "01089");
            Card medTeam = Cx2Play(g, "01080"); // 의료팀(서포트)
            facedown0 = g.Active.FacedownEncounters.Count;
            c = Cx2Reveal(g, "32082");
            Check(g.Deck.Contains(c) && g.Active.FacedownEncounters.Count == facedown0 + 1,
                "32082 잠입 — 플레이어 덱에 섞어 넣고 쇄도를 얻음");
            g.Deck.Remove(c);
            g.Deck.Insert(0, c);
            Cx2Chooser(ui, "의료팀");
            g.DrawToHand(1);
            Check(g.Hand.Contains(c) && !g.Play.Contains(medTeam) && g.Discard.Contains(medTeam),
                "32082 잠입 — 손에 들어온 뒤 서포트 1장을 버림", Cx2Prompts(ui));

            // ── 32107 제거 대상 지정 — 아이덴티티 장착, 센티넬 교전 중 일상 전환 불가, 행동으로 버림
            g = Cx2Game(ui);
            c = Cx2Reveal(g, "32107");
            Check(g.Identity.Attachments.Contains(c), "32107 제거 대상 지정 — 아이덴티티에 장착");
            Card sentinel = Cx2Minion(g, "32101"); // 센티넬 마크 II
            g.FlipForm();
            Check(g.Form == Form.Hero,
                "32107 제거 대상 지정 — 센티넬과 교전 중에는 일상 형태로 전환 불가");
            g.Minions.Remove(sentinel);
            g.Identity.Exhausted = false;
            g.ActivateAttachment(c);
            Check(g.Identity.Exhausted && !g.Identity.Attachments.Contains(c) &&
                  g.EncounterDiscard.Contains(c),
                "32107 제거 대상 지정 — 아이덴티티를 소진하는 행동으로 버림",
                Cx2Prompts(ui));

            // ── 33031 충격파 — 미스터 시니스터가 없으면 형태별 피해 2 / 위협 2
            g = Cx2Game(ui);
            id0 = g.Identity.Damage;
            Cx2Reveal(g, "33031");
            Check(g.Identity.Damage == id0 + 2,
                "33031 충격파 — 히어로이고 시니스터가 없으면 피해 2",
                "피해 " + id0 + "→" + g.Identity.Damage);
            g = Cx2Game(ui);
            g.Form = Form.AlterEgo;
            threat0 = g.Threat;
            Cx2Reveal(g, "33031");
            Check(g.Threat == threat0 + 2,
                "33031 충격파 — 일상이고 시니스터가 없으면 위협 +2",
                "위협 " + threat0 + "→" + g.Threat);

            // ── 32116 기절 광선 — 센티넬 하수인에게 장착, 그 하수인이 피해 주면 기절 / 없으면 쇄도
            g = Cx2Game(ui);
            Cx2BoostDeck(g);
            sentinel = Cx2Minion(g, "32101"); // 센티넬 마크 II 공격2
            c = Cx2Reveal(g, "32116");
            Check(sentinel.Attachments.Contains(c),
                "32116 기절 광선 — 기절 광선이 없는 센티넬 하수인에게 장착");
            id0 = g.Identity.Damage;
            g.MinionAttack(sentinel);
            Check(g.Identity.Damage == id0 + 3 && g.Identity.Stunned,
                "32116 기절 광선 — 장착 하수인 공격 +1(피해 3) 뒤 피해받은 캐릭터 기절",
                "피해 " + id0 + "→" + g.Identity.Damage);
            g = Cx2Game(ui);
            facedown0 = g.Active.FacedownEncounters.Count;
            c = Cx2Reveal(g, "32116");
            Check(g.Active.FacedownEncounters.Count == facedown0 + 1,
                "32116 기절 광선 — 장착할 센티넬이 없으면 쇄도를 얻음", Cx2Log(g));
            Check(g.EncounterDiscard.Contains(c),
                "32116 기절 광선 — 장착하지 못한 카드는 조우 버린 더미로 감", Cx2Log(g));

            // ── 32163 우누스치오네 — 격파될 때 빌런 강인함, 이미 있으면 빌런 피해 4 회복
            g = Cx2Game(ui);
            Card unus = Cx2Reveal(g, "32163");
            Check(g.Minions.Contains(unus) && unus.Tough, "32163 우누스치오네 — 강인함을 가진 채 등장");
            g.Villain.Damage = 5;
            unus.Status &= ~Status.Tough;
            unus.ToughCards = 0;
            g.DealDamage(unus, 4, false, "테스트");
            Check(!g.Minions.Contains(unus) && g.Villain.Tough && g.Villain.Damage == 5,
                "32163 우누스치오네 — 격파될 때 빌런에게 강인함 상태 카드");
            g = Cx2Game(ui);
            unus = Cx2Minion(g, "32163");
            g.Villain.Status |= Status.Tough;
            g.Villain.ToughCards = 1;
            g.Villain.Damage = 5;
            g.DealDamage(unus, 4, false, "테스트");
            Check(!g.Minions.Contains(unus) && g.Villain.Damage == 1,
                "32163 우누스치오네 — 빌런이 이미 강인하면 대신 빌런 피해 4 회복",
                "빌런 피해 5→" + g.Villain.Damage);

            // ── 32103 에너지 배리어 — 센티넬에게 장착+강인함, 공격한 뒤 다시 강인함 / 없으면 쇄도
            g = Cx2Game(ui);
            Cx2BoostDeck(g);
            sentinel = Cx2Minion(g, "32101");
            c = Cx2Reveal(g, "32103");
            Check(sentinel.Attachments.Contains(c) && sentinel.Tough,
                "32103 에너지 배리어 — 센티넬에게 장착하고 강인함 상태 카드를 줌");
            sentinel.Status &= ~Status.Tough;
            sentinel.ToughCards = 0;
            id0 = g.Identity.Damage;
            g.MinionAttack(sentinel);
            Check(g.Identity.Damage == id0 + 4 && sentinel.Tough,
                "32103 에너지 배리어 — 장착 하수인 공격 +2(피해 4) 뒤 강인함 재부여",
                "피해 " + id0 + "→" + g.Identity.Damage);
            g = Cx2Game(ui);
            facedown0 = g.Active.FacedownEncounters.Count;
            c = Cx2Reveal(g, "32103");
            Check(g.Active.FacedownEncounters.Count == facedown0 + 1,
                "32103 에너지 배리어 — 장착할 센티넬이 없으면 쇄도를 얻음", Cx2Log(g));
            Check(g.EncounterDiscard.Contains(c),
                "32103 에너지 배리어 — 장착하지 못한 카드는 조우 버린 더미로 감", Cx2Log(g));

            // ── 37017 프로페서 X — 등장 강제 반응으로 빌런 혼란, 라운드 끝 버림
            g = Cx2Game(ui);
            Cx2BoostDeck(g);
            Card prof = Cx2Hand(g, "37017", "01088", "01088");
            Cx2Chooser(ui, "혼란");
            g.PlayCard(prof);
            Check(g.Play.Contains(prof) && g.Villain.Confused,
                "37017 프로페서 X — 등장한 뒤 빌런을 혼란 상태로 만듦", Cx2Prompts(ui));
            g.Villain.Status |= Status.Stunned; // 빌런 공격 취소로 라운드 종료만 본다
            g.EndPlayerPhase();
            Check(!g.Play.Contains(prof) && g.Discard.Contains(prof),
                "37017 프로페서 X — 라운드가 끝날 때 플레이 영역에 있으면 버림",
                "단계 " + g.Phase + " " + Cx2Log(g));

            // ── 38005 로그답게 — 위협 3 제거, [[비행]] 보유 시 2 추가 제거
            g = Cx2Game(ui, "rogue");
            g.Threat = 10;
            g.AerialTemp = true;
            Card goin = Cx2Hand(g, "38005", "01088");
            g.PlayCard(goin);
            Check(g.Threat == 5,
                "38005 로그답게 — 위협 3 + 비행 보유로 2를 추가로 제거(10→5)",
                "위협 " + g.Threat + " " + Cx2Prompts(ui));
            g = Cx2Game(ui, "rogue");
            g.Threat = 10;
            goin = Cx2Hand(g, "38005", "01088");
            g.PlayCard(goin);
            Check(g.Threat == 7,
                "38005 로그답게 — 비행·보복·완강이 없으면 위협 3만 제거(10→7)",
                "위협 " + g.Threat + " " + Cx2Prompts(ui));

            // ── 32161 세냐카 — 관통 공격, 격파한 플레이어 기절 / 이미 기절이면 피해 3
            g = Cx2Game(ui);
            Cx2BoostDeck(g);
            Card senyaka = Cx2Minion(g, "32161"); // 공격3
            g.Identity.Status |= Status.Tough;
            g.Identity.ToughCards = 1;
            id0 = g.Identity.Damage;
            g.MinionAttack(senyaka);
            Check(g.Identity.Damage == id0 + 3 && !g.Identity.Tough,
                "32161 세냐카 — 관통 공격이 강인함을 벗기고 피해 3",
                "피해 " + id0 + "→" + g.Identity.Damage);
            g.DealDamage(senyaka, 3, false, "테스트");
            Check(!g.Minions.Contains(senyaka) && g.Identity.Stunned,
                "32161 세냐카 — 격파될 때 격파한 플레이어가 기절");
            g = Cx2Game(ui);
            senyaka = Cx2Minion(g, "32161");
            g.Identity.Status |= Status.Stunned;
            id0 = g.Identity.Damage;
            g.DealDamage(senyaka, 3, false, "테스트");
            Check(g.Identity.Damage == id0 + 3,
                "32161 세냐카 — 이미 기절 상태면 대신 피해 3",
                "피해 " + id0 + "→" + g.Identity.Damage);

            // ── 32158 포박! — 덱 위 6장을 뒷면으로 아래에, 격파될 때 아래 카드 버림
            g = Cx2Game(ui);
            Cx2Deck(g, "01089", "01089", "01089", "01089", "01089",
                       "01089", "01089", "01089", "01089", "01089");
            c = Cx2Reveal(g, "32158");
            Check(g.SideSchemes.Contains(c) && g.Deck.Count == 4 && c.Attachments.Count == 6,
                "32158 포박! — 덱 맨 위 6장을 뒷면으로 이 카드 아래에 놓음",
                "덱 " + g.Deck.Count + " 아래 " + c.Attachments.Count);
            int discard0 = g.Discard.Count;
            g.RemoveThreat(c, c.Threat, "테스트");
            Check(!g.SideSchemes.Contains(c) && g.Discard.Count == discard0 + 6,
                "32158 포박! — 격파될 때 아래에 있던 카드 6장을 버림",
                "버린 더미 " + discard0 + "→" + g.Discard.Count);

            // ── 37034 사이오닉 방패 — 장착 하수인이 떠날 때 대신 피해 전부 치료하고 장착물 버림
            g = Cx2Game(ui);
            Card merc2 = Cx2Minion(g, "01101"); // 체력 3
            merc2.Damage = 2;
            c = Cx2Reveal(g, "37034");
            Check(merc2.Attachments.Contains(c), "37034 사이오닉 방패 — 하수인에게 장착");
            g.DealDamage(merc2, 5, false, "테스트");
            Check(g.Minions.Contains(merc2) && merc2.Damage == 0 &&
                  !merc2.Attachments.Contains(c) && g.EncounterDiscard.Contains(c),
                "37034 사이오닉 방패 — 격파 대신 피해를 모두 치료하고 장착물을 버림",
                "하수인 피해 " + merc2.Damage);
            g.DealDamage(merc2, 3, false, "테스트");
            Check(!g.Minions.Contains(merc2),
                "37034 사이오닉 방패 — 방패가 사라진 뒤에는 정상적으로 격파됨");

            // ── 38030 스컬버스터 — 강인함, 교전한 뒤 교전 중인 [[레이버]] 수만큼 위협
            g = Cx2Game(ui);
            threat0 = g.Threat;
            Card skull = Cx2Reveal(g, "38030");
            Check(g.Minions.Contains(skull) && skull.Tough && g.Threat == threat0 + 1,
                "38030 스컬버스터 — 강인함으로 등장하고 교전 뒤 레이버 1명만큼 위협 +1",
                "위협 " + threat0 + "→" + g.Threat + " " + Cx2Log(g));
            g = Cx2Game(ui);
            Cx2BoostDeck(g);
            Cx2Minion(g, "38029"); // 이미 교전 중인 다른 레이버(도널드 피어스)
            threat0 = g.Threat;
            skull = Cx2Reveal(g, "38030");
            Check(g.Minions.Contains(skull) && g.Threat == threat0 + 2,
                "38030 스컬버스터 — 교전 중인 레이버가 2명이면 위협 +2",
                "위협 " + threat0 + "→" + g.Threat);
        }
    }
}
