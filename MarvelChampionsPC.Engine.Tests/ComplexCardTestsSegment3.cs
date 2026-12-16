using System;
using System.Linq;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>
    /// 테스트 없는 복잡한 카드 구간 3 — 코드 39~55.
    /// cards.json 중 테스트 소스에 코드가 없던 카드에서, 단독으로 공개·플레이·활성화해
    /// 검증할 수 있는 카드(메인 음모/빌런/환경/임무 뒷면 제외)를 효과 본문 길이와
    /// 조건·선택·반응 키워드 수로 매긴 복잡도 순으로 30장 골랐다.
    /// 각 카드는 카드 본문의 핵심 결과를 실제 공개/플레이/공격 경로로 확인한다.
    /// </summary>
    public static partial class Program
    {
        private static Game C3Game(StubUi ui, string scenario = "rhino", string module = "bomb_scare",
            string hero = "spider-man")
        {
            // 방어 창에서는 맞기(none)를 고르고, 난입·반응 창에서는 손패 카드로
            // 효과를 취소하지 않도록 기본적으로 넘긴다(말뚝 탄띠·뜻밖의 행운은 사용).
            // 그 밖의 선택은 첫 선택지를 고른다.
            ui.Chooser = p =>
            {
                int none = p.IndexOfTag("none");
                if (none >= 0) return none;
                if (p.Title.Contains("난입!") || p.Title.Contains("반응!"))
                {
                    for (int i = 0; i < p.Options.Count; i++)
                        if (p.Options[i].Label.Contains("말뚝 탄띠") ||
                            p.Options[i].Label.Contains("뜻밖의 행운")) return i;
                    return -1;
                }
                for (int i = 0; i < p.Options.Count; i++)
                    if (p.Options[i].Label.Contains("하이드라 용병")) return i;
                return 0;
            };
            ui.MultiChooser = null;
            Game g = NewSetup(ui, scenario, Difficulty.Normal, module, hero);
            g.Form = Form.Hero;
            return g;
        }

        private static Card C3Reveal(Game g, string code)
        {
            Card c = g.NewCard(code);
            c.Zone = Zone.EncounterDeck;
            g.EncounterDeck.Insert(0, c);
            g.RevealEncounterCard("복잡 카드 테스트 공개");
            return c;
        }

        private static void C3Hand(Game g, params string[] codes)
        {
            g.Hand.Clear();
            foreach (string code in codes)
            {
                Card c = g.NewCard(code);
                c.Zone = Zone.Hand;
                c.Owner = g.Active;
                g.Hand.Add(c);
            }
        }

        private static Card C3Play(Game g, string code)
        {
            Card c = g.NewCard(code);
            c.Zone = Zone.Play;
            c.Owner = g.Active;
            if (c.Def.Hp > 0) c.MaxHp = c.Def.Hp;
            g.Play.Add(c);
            return c;
        }

        private static Card C3Minion(Game g, string code, int maxHp = -1)
        {
            Card c = g.NewCard(code);
            c.Zone = Zone.Play;
            c.MaxHp = maxHp > 0 ? maxHp : c.Def.Hp;
            c.EngagedWith = g.Active;
            g.Minions.Add(c);
            return c;
        }

        private static void C3Deck(Game g, params string[] codes)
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

        private static void ComplexCardTestsSegment3(StubUi ui)
        {
            Section("테스트 없는 복잡한 카드 구간 3 — 코드 39~55 상위 30장");
            Game g;
            Card c;

            // 40178 사이킥 지배 — 동료를 고르면 동료만 남기고 손패 크기까지 뽑은 뒤,
            // 손에 있는 동료 수(1장)만큼 메인 음모에 위협을 놓는다.
            g = C3Game(ui);
            C3Hand(g, "01002", "01005", "01088"); // 동료·이벤트·자원
            C3Deck(g, "01088", "01088", "01088", "01088", "01088", "01088");
            int threat0 = g.Threat;
            C3Reveal(g, "40178");
            Check(g.Hand.Count == g.MaxHandSize && g.Hand.Count(x => x.Def.Kind == CardType.Ally) == 1,
                "40178 사이킥 지배 — 고른 종류만 남기고 손패 크기까지 드로우",
                "손패 " + g.Hand.Count + "/" + g.MaxHandSize);
            Check(g.Threat == threat0 + 1, "40178 사이킥 지배 — 남은 동료 1장만큼 위협 +1",
                g.Threat.ToString());

            // 40160 꾸며낸 드라마 — 공개될 때 서포트를 소진하고, 일상 행동으로
            // 아이덴티티 소진 + 서포트 수만큼 덱 위를 버려 의무를 버린다.
            g = C3Game(ui);
            Card support = C3Play(g, "01080"); // 의료팀(서포트)
            c = C3Reveal(g, "40160");
            Check(support.Exhausted && g.Play.Contains(c),
                "40160 꾸며낸 드라마 — 공개될 때 서포트 소진·플레이 영역에 남음");
            g.Form = Form.AlterEgo;
            int deck0 = g.Deck.Count;
            g.ActivateCard(c);
            Check(g.Identity.Exhausted && g.Deck.Count == deck0 - 1 && !g.Play.Contains(c),
                "40160 꾸며낸 드라마 — 일상 행동으로 소진·덱 위 1장 버리고 의무 제거",
                "덱 " + deck0 + "→" + g.Deck.Count);

            // 39021 완전 무장 — 스파이럴의 검이 없으면 조우 덱/버린 더미에서 찾아 장착한다.
            g = C3Game(ui, "spiral", "horror");
            g.Villain.Attachments.RemoveAll(a => a.Def.Code == "39018");
            g.EncounterDiscard.RemoveAll(x => x.Def.Code == "39018");
            g.EncounterDeck.RemoveAll(x => x.Def.Code == "39018");
            Card sword = g.NewCard("39018");
            sword.Zone = Zone.EncounterDiscard;
            g.EncounterDiscard.Add(sword);
            C3Hand(g); // 손패 난입으로 효과가 취소되지 않게 비운다
            C3Reveal(g, "39021");
            Check(g.Villain.Attachments.Any(a => a.Def.Code == "39018"),
                "39021 완전 무장 — 버린 더미의 스파이럴의 검을 찾아 장착");

            // 39048 말뚝 탄띠 — 자원 1개를 내고 장착(말뚝 3개), 기본 공격 때
            // 말뚝 1개를 제거해 공격 +1·관통(강인함 무시)을 얻는다.
            g = C3Game(ui, "spiral", "horror");
            C3Hand(g, "01088");
            c = C3Reveal(g, "39048");
            // 쇄도가 붙어 있어 다음 조우 카드가 이어서 공개될 수 있다. 장착 여부만 본다.
            Card bandolier = g.Identity.Attachments.FirstOrDefault(a => a.Def.Code == "39048");
            Check(bandolier != null && bandolier.Counters == 3,
                "39048 말뚝 탄띠 — 자원 지불 후 장착·말뚝 카운터 3",
                bandolier == null ? "장착 안 됨" : bandolier.Counters.ToString());
            if (bandolier != null)
            {
                g = C3Game(ui);
                bandolier = g.NewCard("39048");
                bandolier.Zone = Zone.Play;
                bandolier.Counters = 3;
                bandolier.Host = g.Identity;
                g.Identity.Attachments.Add(bandolier);
                g.Villain.Status |= Status.Tough;
                int villainHp0 = g.Villain.Damage;
                g.HeroBasicAttack(); // 대상 선택 첫째 = 빌런, 말뚝 사용 제안 첫째 = 사용
                Check(bandolier.Counters == 2 && g.Villain.Damage == villainHp0 + g.HeroAtk + 1,
                    "39048 말뚝 탄띠 — 기본 공격 +1·관통으로 강인함을 뚫음",
                    "카운터 " + bandolier.Counters + ", 빌런 피해 " + g.Villain.Damage);
            }

            // 39009 행운을 빌어! — 기절 + 피해 2(평점을 놓지 않는 선택).
            g = C3Game(ui, "magog", "crime");
            int dmg0 = g.Identity.Damage;
            C3Hand(g); // 손패 난입으로 효과가 취소되지 않게 비운다
            C3Reveal(g, "39009");
            Check(g.Identity.Stunned && g.Identity.Damage == dmg0 + 2,
                "39009 행운을 빌어! — 기절하고 피해 2",
                "피해 " + g.Identity.Damage);

            // 39067 생사 불문 — 인쇄 체력이 가장 높은 하수인에게 장착돼 체력 +3[per_hero],
            // 그 하수인이 격파되면 각 플레이어가 버린 더미에서 카드 1장을 손에 넣는다.
            g = C3Game(ui, "mojo", "western");
            Card weak = C3Minion(g, "01101");       // 하이드라 용병 HP2
            Card strong = C3Minion(g, "39056");     // 매그니토 2.6 HP7
            int strongMax0 = strong.MaxHp;
            Card bounty = C3Reveal(g, "39067");
            Check(strong.Attachments.Contains(bounty) && !weak.Attachments.Contains(bounty) &&
                  strong.MaxHp == strongMax0 + 3,
                "39067 생사 불문 — 체력 최고 하수인에게 장착·최대 체력 +3",
                "MaxHp " + strongMax0 + "→" + strong.MaxHp);
            Card inDiscard = g.NewCard("01088");
            inDiscard.Zone = Zone.Discard;
            g.Discard.Add(inDiscard);
            int hand0 = g.Hand.Count;
            g.DealDamage(strong, strong.MaxHp, false, "테스트");
            Check(!g.Minions.Contains(strong) && g.Hand.Count == hand0 + 1 && g.Hand.Contains(inDiscard),
                "39067 생사 불문 — 장착 하수인 격파 시 버린 더미 카드 1장을 손으로",
                "손패 " + hand0 + "→" + g.Hand.Count);

            // 40106 잡동사니 속에 숨은 — 남은 체력이 가장 적은 적에게 장착되고,
            // 그 적에게 갈 피해를 대신 받아 쌓는다(3점 미만이면 공격하지 않는다).
            g = C3Game(ui);
            Card minion = C3Minion(g, "01101");
            c = C3Reveal(g, "40106");
            Check(minion.Attachments.Contains(c), "40106 잡동사니 속에 숨은 — 남은 체력 최소 적에게 장착");
            g.DealDamage(minion, 2, false, "테스트");
            Check(minion.Damage == 0 && c.Counters == 2,
                "40106 잡동사니 속에 숨은 — 피해 2를 대신 받아 쌓음",
                "하수인 " + minion.Damage + ", 쌓인 피해 " + c.Counters);

            // 39030 파파라치 — 방해 10으로 위협 10을 갖고 들어오고, 행동으로
            // 캐릭터를 소진해 위협 2를 제거한다(히어로 형태).
            g = C3Game(ui, "mojo", "sitcom");
            c = C3Reveal(g, "39030");
            Check(g.Play.Contains(c) && c.Threat == 10,
                "39030 파파라치 — 방해 10으로 위협 10을 갖고 플레이에 들어옴",
                c.Threat.ToString());
            g.ActivateCard(c); // 첫 선택 = 캐릭터 소진, 소진할 캐릭터 첫째 = 아이덴티티
            Check(c.Threat == 8 && g.Identity.Exhausted,
                "39030 파파라치 — 캐릭터 소진으로 위협 2 제거",
                "위협 " + c.Threat);

            // 40034 염동 역장 — 스트라이프가 없으면 빌런에게 장착되고, 피해 1은 막되
            // 남고, 한 번에 2점 이상 막으면 버려진다.
            g = C3Game(ui);
            c = C3Reveal(g, "40034");
            Check(g.Villain.Attachments.Contains(c), "40034 염동 역장 — 스트라이프가 없으면 빌런에게 장착");
            g.DealDamage(g.Villain, 1, false, "테스트");
            Check(g.Villain.Damage == 0 && g.Villain.Attachments.Contains(c),
                "40034 염동 역장 — 피해 1 방지 후에도 남음");
            g.DealDamage(g.Villain, 2, false, "테스트");
            Check(g.Villain.Damage == 0 && !g.Villain.Attachments.Contains(c),
                "40034 염동 역장 — 피해 2를 막으면 버려짐");

            // 39046 마나 흡수 — 고른 자원 종류(첫 선택지)의 카드를, 2장 뽑은 뒤 모두 버린다.
            // 손패를 비우고 덱 위를 에너지 자원 카드로 채워 결과를 확정한다.
            g = C3Game(ui, "mojo", "fantasy");
            C3Hand(g);
            C3Deck(g, "01088", "01088", "01088"); // 에너지 자원
            C3Reveal(g, "39046");
            Check(g.Hand.Count(x => x.Def.Res != null && x.Def.Res.Contains("energy")) == 0,
                "39046 마나 흡수 — 뽑은 뒤 고른 종류(에너지) 카드를 모두 버림",
                "손패 " + g.Hand.Count);

            // 40091 티타늄 외골격 — 남은 체력 최소 적에게 장착, 한 번의 공격으로
            // 2점 넘게 받지 않는다.
            g = C3Game(ui);
            minion = C3Minion(g, "01101", 10);
            c = C3Reveal(g, "40091");
            Check(minion.Attachments.Contains(c), "40091 티타늄 외골격 — 남은 체력 최소 적에게 장착");
            C3Play(g, "01057"); // 격투 훈련 — 히어로 공격 +1 (기본 공격 3)
            g.HeroBasicAttack(); // 대상 선택에서 하수인을 고르도록 아래 Chooser가 돕는다
            Check(minion.Damage == 2, "40091 티타늄 외골격 — 한 번의 공격 피해 상한 2",
                minion.Damage.ToString());

            // 39020 쇼는 계속돼야 한다 — 현재 [[쇼]] 환경과 같은 세트의 카드를
            // 조우 덱/버린 더미에서 찾아 뒷면 조우 카드로 받는다.
            g = C3Game(ui, "spiral", "horror");
            Card show = g.Play.FirstOrDefault(x => x.Def != null && x.Def.Traits != null &&
                x.Def.Traits.IndexOf("Show", StringComparison.OrdinalIgnoreCase) >= 0)
                ?? g.SideSchemes.FirstOrDefault(x => x.Def != null && x.Def.Traits != null &&
                x.Def.Traits.IndexOf("Show", StringComparison.OrdinalIgnoreCase) >= 0);
            string showSet = show != null ? show.Def.Set : "";
            // 같은 세트 카드를 버린 더미에 한 장만 남겨 선택을 확정한다.
            g.EncounterDeck.RemoveAll(x => x.Def.Set == showSet);
            g.EncounterDiscard.RemoveAll(x => x.Def.Set == showSet);
            Card sameSet = g.NewCard("39049"); // 공포 세트 광신도 — 쇼 세트가 다르면 아래에서 교체
            if (sameSet.Def.Set != showSet)
            {
                CardDef any = CardDatabase.All.Values.FirstOrDefault(d => d.Set == showSet && d.Code != "39020");
                sameSet = any != null ? g.NewCard(any.Code) : sameSet;
            }
            sameSet.Zone = Zone.EncounterDiscard;
            g.EncounterDiscard.Add(sameSet);
            int facedown0 = g.Active.FacedownEncounters.Count;
            C3Hand(g);
            C3Reveal(g, "39020");
            Check(show != null && g.Active.FacedownEncounters.Count == facedown0 + 1 &&
                  g.Active.FacedownEncounters.Contains(sameSet),
                "39020 쇼는 계속돼야 한다 — 같은 세트 카드를 뒷면 조우 카드로 받음",
                "쇼 세트 " + showSet + ", 뒷면 " + g.Active.FacedownEncounters.Count);

            // 39070 카드 한 판 — 5장 뽑고 5장 버리며, 버린 자원 종류 수만큼
            // 업그레이드/서포트를 버린다. 덱·손패를 에너지 자원으로 채우면 종류는 1가지다.
            g = C3Game(ui, "mojo", "western");
            Card upg = C3Play(g, "01081"); // 방탄조끼(업그레이드)
            C3Hand(g, "01088", "01088", "01088", "01088", "01088");
            C3Deck(g, "01088", "01088", "01088", "01088", "01088", "01088");
            C3Reveal(g, "39070");
            Check(g.Hand.Count == 5 && !g.Play.Contains(upg),
                "39070 카드 한 판 — 5장 뽑고 5장 버린 뒤 자원 종류 1가지로 업그레이드 1장 버림",
                "손패 " + g.Hand.Count);

            // 40107 애용 무기 — 약탈자 적이 없으면... 본문상 그레이크로우/하푼, 아니면
            // 공격력이 가장 낮은 [[약탈자]] 적에게 장착된다. 약탈자 하수인을 세워 확인한다.
            g = C3Game(ui);
            Card marauder = C3Minion(g, "40094"); // 아크라이트 — [[약탈자]] 하수인
            c = C3Reveal(g, "40107");
            Check(marauder.Attachments.Contains(c),
                "40107 애용 무기 — [[약탈자]] 적에게 장착",
                marauder.Def.Code + " " + marauder.Def.Traits);

            // 40199 맬리스 — 격파되면 [[사이오닉]]이 아닌 가장 비용 높은 동료에게 장착돼
            // 그 동료를 [[빙의된]] 하수인으로 취급한다.
            g = C3Game(ui);
            Card ally = C3Play(g, "01002"); // 블랙 캣 비용 2
            Card malice = C3Minion(g, "40199");
            g.DealDamage(malice, malice.MaxHp, false, "테스트");
            Check(ally.Attachments.Any(a => a.Def.Code == "40199") && ally.AsMinion,
                "40199 맬리스 — 격파 시 동료에게 장착돼 하수인으로 취급",
                "AsMinion " + ally.AsMinion);

            // 39052 늑대인간 무리 — 공개될 때 동료 1명을 격파해 아래에 뒷면으로 놓고,
            // 격파될 때 그 동료를 대신 버리고 피해를 모두 치료한다.
            g = C3Game(ui, "spiral", "horror");
            ally = C3Play(g, "01002");
            Card pack = C3Reveal(g, "39052");
            Check(g.Minions.Contains(pack) && !g.Play.Contains(ally),
                "39052 늑대인간 무리 — 공개될 때 동료를 격파해 아래에 놓음");
            pack.Damage = pack.MaxHp - 1;
            g.DealDamage(pack, 5, false, "테스트");
            Check(g.Minions.Contains(pack) && pack.Damage == 0,
                "39052 늑대인간 무리 — 격파 대신 아래 동료를 버리고 모두 치료",
                "피해 " + pack.Damage);

            // 40188 사무라이 — 공격한 뒤 충전 카운터 1개를 놓고, 피해(카운터 수)를
            // 받는 선택지를 고르면 그만큼 피해를 받는다.
            g = C3Game(ui);
            Card samurai = C3Minion(g, "40188");
            dmg0 = g.Identity.Damage;
            g.MinionAttack(samurai);
            Check(samurai.Counters == 1 && g.Identity.Damage >= dmg0 + samurai.Def.Atk + 1,
                "40188 사무라이 — 공격 뒤 충전 카운터 1개·추가 피해 1",
                "카운터 " + samurai.Counters + ", 피해 " + g.Identity.Damage);

            // 39017 궁지에 몰리다! — 스파이럴을 [[궁지]] 면으로 뒤집고 쇼 덱 맨 위를
            // 공개한 뒤, 이 카드는 쇼 덱에 섞어 넣는다.
            g = C3Game(ui, "spiral", "horror");
            Check(g.W66SpiralEscaped, "39017 궁지에 몰리다! — 전제: 스파이럴 도주 면에서 시작");
            C3Hand(g); // 손패 난입으로 효과가 취소되지 않게 비운다
            c = C3Reveal(g, "39017");
            Check(g.W66SpiralCornered && g.W66ShowDeck.Contains(c) &&
                  !g.EncounterDiscard.Contains(c),
                "39017 궁지에 몰리다! — 궁지 면으로 뒤집히고 이 카드는 쇼 덱으로",
                "궁지 " + g.W66SpiralCornered + ", 쇼 덱 " + g.W66ShowDeck.Count +
                "장 중 이 카드 " + g.W66ShowDeck.Contains(c) +
                ", 조우 버린 더미 " + g.EncounterDiscard.Contains(c) +
                ", 빌런 " + g.Villain.Def.Code);

            // 40041 행운의 여신 — 덱 맨 위를 버리고 자원 종류대로 효과를 적용한다.
            // 덱 맨 위를 육체 자원 2개짜리로 두면 적에게 피해 3×2를 준다.
            g = C3Game(ui, "rhino", "bomb_scare", "domino");
            Card lady = GiveCard(g, "40041");
            Card top = g.NewCard("01090"); // 힘 — 육체 2 (없으면 아래 단언에서 드러난다)
            top.Zone = Zone.Deck;
            g.Deck.Insert(0, top);
            int villainDmg0 = g.Villain.Damage;
            g.PlayCard(lady);
            int physical = top.Def.Res == null ? 0 : top.Def.Res.Count(r => r == "physical");
            Check(physical > 0 && g.Villain.Damage == villainDmg0 + 3 * physical,
                "40041 행운의 여신 — 육체 자원마다 적에게 피해 3",
                "육체 " + physical + ", 빌런 피해 " + g.Villain.Damage);

            // 39056 매그니토 2.6 — 활성화한 뒤 자기 카운터 1개를 놓고,
            // 카운터 수만큼 손에서 카드를 버린다.
            g = C3Game(ui, "mojo", "sci_fi");
            Card magneto26 = C3Minion(g, "39056");
            C3Hand(g, "01088", "01088", "01088");
            g.MinionAttack(magneto26);
            Check(magneto26.Counters == 1 && g.Hand.Count == 2,
                "39056 매그니토 2.6 — 활성화 뒤 자기 카운터 1개·손패 1장 버림",
                "카운터 " + magneto26.Counters + ", 손패 " + g.Hand.Count);

            // 39027 메이저 도모 — 모조에게 장착되고, 모조가 공격한 뒤 공격으로 준
            // 피해만큼 조우 덱 위 카드를 버린다.
            g = C3Game(ui, "mojo", "sitcom");
            c = C3Reveal(g, "39027");
            Check(g.Villain.Attachments.Contains(c), "39027 메이저 도모 — 모조에게 장착");
            int encDeck0 = g.EncounterDeck.Count;
            int encDiscard0 = g.EncounterDiscard.Count;
            int playerDiscard0 = g.Discard.Count;
            dmg0 = g.Identity.Damage;
            g.VillainAttacks("테스트");
            int dealt = g.Identity.Damage - dmg0;
            Check(dealt > 0 && g.EncounterDiscard.Count >= encDiscard0 + dealt &&
                  g.EncounterDeck.Count <= encDeck0 - dealt,
                "39027 메이저 도모 — 모조 공격 피해만큼 조우 덱 위를 버림",
                "피해 " + dealt + ", 조우 버린 더미 " + encDiscard0 + "→" + g.EncounterDiscard.Count +
                ", 플레이어 버린 더미 " + playerDiscard0 + "→" + g.Discard.Count);

            // 39062 성장통 — 업그레이드 플레이 비용 +2, 일상 행동으로 업그레이드를 버려
            // 버린 더미의 업그레이드가 플레이 영역보다 많아지면 의무도 버려진다.
            g = C3Game(ui, "mojo", "sitcom");
            c = C3Reveal(g, "39062");
            Check(g.Play.Contains(c) && g.W66UpgradeCostIncrease(CardDatabase.Get("01081")) == 2,
                "39062 성장통 — 업그레이드 비용 +2");
            g.Form = Form.AlterEgo;
            C3Hand(g, "01081"); // 손의 업그레이드를 버린다
            g.Discard.Clear();
            g.ActivateCard(c);
            Check(!g.Play.Contains(c), "39062 성장통 — 업그레이드를 버려 의무 제거");

            // 39010 타이틀 방어 — 일상 형태면 챔피언에 평점 2개.
            g = C3Game(ui, "magog", "crime");
            g.Form = Form.AlterEgo;
            int champ0 = g.W66Champion != null ? g.W66Champion.Counters : -1;
            C3Reveal(g, "39010");
            Check(champ0 >= 0 && g.W66Champion.Counters == champ0 + 2,
                "39010 타이틀 방어 — 일상 형태에서 챔피언 평점 +2",
                "평점 " + champ0 + "→" + (g.W66Champion != null ? g.W66Champion.Counters : -1));

            // 40177 사이오닉 파동 — 손에서 가장 많은 종류의 장수(X)만큼 조우 덱 위를
            // 버리고, 그중 [[사이오닉]] 카드는 뒷면 조우 카드로 받는다.
            g = C3Game(ui);
            C3Hand(g, "01088", "01088", "01005"); // 자원 2장이 최다 → X=2
            Card psionic = g.NewCard("40178");    // 사이킥 지배 — [[사이오닉]] 배반
            psionic.Zone = Zone.EncounterDeck;
            Card filler = g.NewCard("01186");
            filler.Zone = Zone.EncounterDeck;
            g.EncounterDeck.Insert(0, filler);
            g.EncounterDeck.Insert(0, psionic);
            facedown0 = g.Active.FacedownEncounters.Count;
            // 맨 위에 40177을 얹어 공개하면, 그다음 두 장(사이오닉·일반)이 버려진다.
            C3Reveal(g, "40177");
            Check(g.Active.FacedownEncounters.Count == facedown0 + 1 &&
                  g.Active.FacedownEncounters.Contains(psionic) &&
                  g.EncounterDiscard.Contains(filler),
                "40177 사이오닉 파동 — X장 버리고 사이오닉 카드는 뒷면 조우 카드로",
                "뒷면 " + g.Active.FacedownEncounters.Count);

            // 39011 무대 공포증 — 혼란 + 메인 음모 위협 2(평점 열세가 아닐 때).
            g = C3Game(ui, "magog", "crime");
            threat0 = g.Threat;
            C3Hand(g); // 손패 난입으로 효과가 취소되지 않게 비운다
            C3Reveal(g, "39011");
            Check(g.Identity.Confused && g.Threat == threat0 + 2,
                "39011 무대 공포증 — 혼란·메인 음모 위협 +2",
                "위협 " + threat0 + "→" + g.Threat);

            // 40083 한계까지 몰린 — 빌런에게 장착되고, 히어로 행동으로 빌런이
            // 공격하게 한 뒤 이 카드를 버린다.
            g = C3Game(ui, "morlock_siege", "military_grade", "cable");
            c = C3Reveal(g, "40083");
            Check(g.Villain.Attachments.Contains(c), "40083 한계까지 몰린 — 빌런에게 장착");
            dmg0 = g.Identity.Damage;
            g.ActivateAttachment(c);
            Check(!g.Villain.Attachments.Contains(c) && g.Identity.Damage > dmg0,
                "40083 한계까지 몰린 — 빌런이 공격한 뒤 버려짐",
                "피해 " + dmg0 + "→" + g.Identity.Damage);

            // 40048 뜻밖의 행운 — 조우 카드를 공개할 때 버려 그 효과를 취소하고
            // 대신 다른 조우 카드를 공개한다.
            g = C3Game(ui, "rhino", "bomb_scare", "domino");
            Card lucky = C3Play(g, "40048");
            threat0 = g.Threat;
            Card second = g.NewCard("01101"); // 대신 공개될 하수인
            second.Zone = Zone.EncounterDeck;
            g.EncounterDeck.Insert(0, second);
            Card cancelled = C3Reveal(g, "01186"); // 전진 — 위협을 놓는 배반(취소 대상)
            Check(!g.Play.Contains(lucky) && g.EncounterDiscard.Contains(cancelled) &&
                  g.Minions.Contains(second) && g.Threat == threat0,
                "40048 뜻밖의 행운 — 조우 카드 효과 취소·대신 다른 카드 공개",
                "위협 " + threat0 + "→" + g.Threat);

            // 39049 광신도 — 활성화한 뒤 조우 덱/버린 더미에서 크라켄을 찾아
            // 교전 상태로 놓고, 광신도 자신은 버려진다.
            g = C3Game(ui, "spiral", "horror");
            g.EncounterDeck.RemoveAll(x => x.Def.Code == "39050");
            g.EncounterDiscard.RemoveAll(x => x.Def.Code == "39050");
            Card kraken = g.NewCard("39050");
            kraken.Zone = Zone.EncounterDiscard;
            g.EncounterDiscard.Add(kraken);
            Card cultist = C3Minion(g, "39049");
            g.MinionAttack(cultist);
            Check(g.Minions.Contains(kraken) && !g.Minions.Contains(cultist),
                "39049 광신도 — 활성화 뒤 크라켄을 놓고 자신은 버려짐",
                "하수인 " + string.Join(",", g.Minions.Select(m => m.Def.Code)));

            // 40066 토파즈 — 공개될 때 초능력 반동을 찾아 아이덴티티에 장착한다.
            g = C3Game(ui, "rhino", "bomb_scare", "domino");
            g.EncounterDeck.RemoveAll(x => x.Def.Code == "40069");
            g.EncounterDiscard.RemoveAll(x => x.Def.Code == "40069");
            Card feedback = g.NewCard("40069");
            feedback.Zone = Zone.EncounterDiscard;
            g.EncounterDiscard.Add(feedback);
            Card topaz = C3Reveal(g, "40066");
            Check(g.Minions.Contains(topaz) &&
                  g.Identity.Attachments.Any(a => a.Def.Code == "40069"),
                "40066 토파즈 — 공개될 때 초능력 반동을 아이덴티티에 장착");

            // 39005 아드레날린 폭발 — 마고그에게 장착돼 보복 1·완강함을 얻고,
            // 체력이 되돌려지면 도전자들에 평점 1[per_hero]를 놓고 버려진다.
            g = C3Game(ui, "magog", "crime");
            c = C3Reveal(g, "39005");
            Check(g.Villain.Attachments.Contains(c), "39005 아드레날린 폭발 — 마고그에게 장착");
            int challengers0 = g.W66Challengers != null ? g.W66Challengers.Counters : -1;
            g.Villain.Damage = g.Villain.MaxHp;
            g.VillainDefeated();
            Check(challengers0 >= 0 && g.W66Challengers.Counters >= challengers0 + 1 &&
                  !g.Villain.Attachments.Contains(c),
                "39005 아드레날린 폭발 — 체력 되돌림 뒤 도전자들 평점 +1·버려짐",
                "평점 " + challengers0 + "→" +
                (g.W66Challengers != null ? g.W66Challengers.Counters : -1));
        }
    }
}
