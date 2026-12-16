using System;
using System.Linq;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>
    /// Wave 10 구간 A — 시빌 워 영웅부(56001~56058, 티그라·헐클링, 양면 포함 60면).
    /// 실행은 중앙 병합 담당 몫(빌드/테스트 미실행 규칙).
    /// Program 등록: V31629Wave101(ui); 한 줄 추가 필요(중앙 병합 담당).
    /// 전제: tools/wave10_56a_fragment.json이 cards.json에 병합되고
    /// Wave101.cs 상단의 공유 파일 훅이 연결된 상태.
    /// </summary>
    public static partial class Program
    {
        private static Card W101Play(Game g, string code)
        {
            Card c = g.NewCard(code);
            c.Zone = Zone.Play;
            c.Owner = g.Active;
            c.MaxHp = c.Def.Hp;
            g.Play.Add(c);
            return c;
        }

        private static Card W101Minion(Game g, string code)
        {
            Card m = g.NewCard(code);
            m.Zone = Zone.Play;
            m.MaxHp = m.Def.Hp;
            m.EngagedWith = g.Active;
            g.Minions.Add(m);
            return m;
        }

        private static void V31629Wave101(StubUi ui)
        {
            Section("Wave 10 구간 A — 시빌 워 영웅부 (티그라·헐클링)");

            string[] must =
            {
                "56001a", "56001b", "56002", "56003", "56004", "56005", "56006", "56007",
                "56008", "56009", "56010", "56011", "56012", "56013", "56014", "56015",
                "56016", "56017", "56018", "56019", "56020", "56021", "56022", "56023",
                "56024", "56025", "56026", "56027", "56028",
                "56029a", "56029b", "56030", "56031", "56032", "56033", "56034", "56035",
                "56036", "56037", "56038", "56039", "56040", "56041", "56042", "56043",
                "56044", "56045", "56046", "56047", "56048", "56049", "56050", "56051",
                "56052", "56053", "56054", "56055", "56056", "56057", "56058",
            };
            int missing = must.Count(c => !CardDatabase.All.ContainsKey(c));
            Check(missing == 0 && must.Length == 60, "시빌 워 영웅부 60면 등록", "없는 코드 " + missing);

            // 확정 번역명
            Check(CardDatabase.Get("56001a").Ko == "티그라" &&
                  CardDatabase.Get("56001b").Ko == "그리어 넬슨" &&
                  CardDatabase.Get("56029a").Ko == "헐클링" &&
                  CardDatabase.Get("56047").Ko == "\"하루 종일 할 수도 있어\"",
                "확정 번역명 (티그라·그리어 넬슨·헐클링·하루 종일 할 수도 있어)");
            Check(CardDatabase.Get("56002").Subname == "Marc Spector" &&
                  CardDatabase.Get("56041").Subname == "Elijah Bradley",
                "부제 분리 (마크 스펙터·일라이자 브래들리)");

            // 히어로 수치
            var tigra = CardDatabase.Get("56001a");
            Check(tigra.Thw == 1 && tigra.Atk == 2 && tigra.Def == 3 && tigra.Hp == 10 && tigra.Hand == 5,
                "티그라 저지1/공격2/방어3 · HP 10 · 손패 5");
            Check(CardDatabase.Get("56001b").Hand == 6 && CardDatabase.Get("56001b").Rec == 3,
                "그리어 넬슨 손패 6 · 회복 3");
            var hulkling = CardDatabase.Get("56029a");
            Check(hulkling.Thw == 1 && hulkling.Atk == 1 && hulkling.Def == 1 && hulkling.Hp == 13,
                "헐클링 저지1/공격1/방어1 · HP 13");
            Check(CardDatabase.Get("56029b").Hand == 5 && CardDatabase.Get("56029b").Rec == 4,
                "테디 알트먼 손패 5 · 회복 4");

            // 동료 결과 피해 (이미지·MarvelCDB attack_cost/thwart_cost 대조)
            Check(CardDatabase.Get("56019").AtkConseq == 2 && CardDatabase.Get("56019").ThwConseq == 2,
                "옐로재킷 결과 피해 공격2/저지2");
            Check(CardDatabase.Get("56042").ThwConseq == 2 && CardDatabase.Get("56042").AtkConseq == 1,
                "브라더 부두 결과 피해 저지2/공격1");
            Check(CardDatabase.Get("56002").Cost == 1 && CardDatabase.Get("56002").Hp == 3,
                "문 나이트 비용1 · HP 3");

            // 네메시스 음모 — 고정 시작 위협 + 가속 (인당 아님, 실물 이미지 대조)
            Check(CardDatabase.Get("56025").BaseThreat == 4 && CardDatabase.Get("56025").BaseThreatFixed &&
                  CardDatabase.Get("56025").Accel == 1 && CardDatabase.Get("56025").Boost == 3,
                "범죄 지하세계 시작 위협 4 고정 · 가속 1 · 부스트 3");
            Check(CardDatabase.Get("56056").BaseThreat == 5 && CardDatabase.Get("56056").BaseThreatFixed &&
                  CardDatabase.Get("56056").Accel == 1 && CardDatabase.Get("56056").Boost == 3,
                "스크럴 비즈니스 시작 위협 5 고정 · 가속 1 · 부스트 3");
            Check(CardDatabase.Get("56026").Atk == 1 && CardDatabase.Get("56026").Sch == 1 &&
                  CardDatabase.Get("56026").Boost == 0,
                "더 후드의 망토 공격+1/암약+1 · ★부스트");
            Check(CardDatabase.Get("56057").Hp == 3 && CardDatabase.Get("56057").Retaliate == 1,
                "판타스틱 파워 체력+3 · 보복 1");
            Check(CardDatabase.Get("56012").DefaultCounters == 2 &&
                  CardDatabase.Get("56043").DefaultCounters == 3 &&
                  CardDatabase.Get("56044").DefaultCounters == 3,
                "항공 엄호 연료 2 · 비밀 기지 요새 3 · 야간 간호사 의료 3");
            Check(CardDatabase.Get("56045").Restricted, "엑셀시어 = 제한");

            // 프리콘·영웅 덱
            Check(CardDatabase.DeckCards("tigra-aggression").Count == 40,
                "티그라 프리콘(공격) 40장", CardDatabase.DeckCards("tigra-aggression").Count.ToString());
            Check(CardDatabase.DeckCards("hulkling-protection").Count == 40,
                "헐클링 프리콘(보호) 40장", CardDatabase.DeckCards("hulkling-protection").Count.ToString());
            HeroDeckInfo th = CardDatabase.HeroDeck("tigra");
            Check(th != null && th.Obligation == "56023" && th.NemesisMinion == "56024" &&
                  th.NemesisScheme == "56025", "티그라 영웅 덱 = 의무 56023 · 네메시스 56024/56025");
            HeroDeckInfo hh = CardDatabase.HeroDeck("hulkling");
            Check(hh != null && hh.Obligation == "56054" && hh.NemesisMinion == "56055" &&
                  hh.NemesisScheme == "56056", "헐클링 영웅 덱 = 의무 56054 · 네메시스 56055/56056");
            Check(CardDatabase.NemesisSet("tigra").Count == 5 &&
                  CardDatabase.NemesisSet("hulkling").Count == 4,
                "네메시스 세트 티그라 5종 · 헐클링 4종 (set 필드 자동 수집)");

            // ── 티그라 셋업·핵심 효과
            Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "tigra");
            ui.Chooser = p => 0;
            Check(g.Deck.Count + g.Hand.Count == 40, "티그라 셋업 덱+손패 40장",
                (g.Deck.Count + g.Hand.Count).ToString());
            g.Form = Form.Hero;

            Card minion = W101Minion(g, "56028");   // 직소 (경호 없음 — 판정용)
            Card hunted = g.NewCard("56007");
            hunted.Zone = Zone.Play;
            hunted.Owner = g.Active;
            hunted.Host = minion;
            minion.Attachments.Add(hunted);
            Check(g.W101LosesGuard(minion), "사냥당함 장착 하수인은 경호 상실");
            Check(g.W101EngagedCount(g.Active) >= 1, "교전 하수인 수 계산");
            Check(g.W101CostReduction(CardDatabase.Get("56008")) == g.W101EngagedCount(g.Active),
                "이빨과 발톱 비용 감소 = 교전 하수인 수");

            int handBefore = g.Hand.Count;
            g.W101PlayerPhaseBegin();
            Check(g.Hand.Count == handBefore + Math.Min(3, g.W101EngagedCount(g.Active)),
                "사냥 중: 플레이어 단계 시작 시 교전 하수인 수만큼 드로우");

            // 범죄 지하세계 — 범죄자 하수인 피해 불가 판정
            Card scheme = g.NewCard("56025");
            scheme.Zone = Zone.Play;
            scheme.Threat = 4;
            g.SideSchemes.Add(scheme);
            Check(g.W101CannotTakeDamage(minion), "범죄 지하세계: [[범죄자]] 하수인 피해 불가");
            g.W101AfterMinionAttack(minion, g.Identity);
            Check(scheme.Threat == 6, "직소 공격해 피해 준 뒤 범죄 지하세계 위협 +2",
                "위협=" + scheme.Threat);

            // 문 나이트 등장 — 하수인을 불러 기절·혼란
            int minionsBefore = g.Minions.Count;
            Card moonKnight = W101Play(g, "56002");
            g.W101AllyEnter(moonKnight);
            Check(g.Minions.Count == minionsBefore + 1, "문 나이트: 조우 덱/버린 더미에서 하수인 등장");
            Check(g.Minions.Any(m => m.Stunned && m.Confused), "문 나이트: 불러온 하수인 기절·혼란");

            // ── 헐클링 셋업·핵심 효과
            Game g2 = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "hulkling");
            ui.Chooser = p => 0;
            Check(g2.Deck.Count + g2.Hand.Count == 40, "헐클링 셋업 덱+손패 40장",
                (g2.Deck.Count + g2.Hand.Count).ToString());
            g2.Form = Form.Hero;
            g2.Identity.Exhausted = true;

            Card winged = W101Play(g2, "56032");    // 날개 형태
            Card hulkShape = W101Play(g2, "56033"); // 헐크 형태
            g2.W101OnShapeshiftEntered(hulkShape, g2.Active);
            Check(!g2.Play.Contains(winged) && g2.Play.Contains(hulkShape),
                "선택한 형태: 다른 [[형태 변환]] 업그레이드 버림");
            Check(!g2.Identity.Exhausted, "선택한 형태: 헐클링 준비");
            Check(g2.W101HeroStatBonus(g2.Active, "atk") == 2 &&
                  g2.W101HeroStatBonus(g2.Active, "def") == 1,
                "헐크 형태 공격+2/방어+1 보정");

            Card armored = W101Play(g2, "56034");   // 중장갑 형태
            g2.W101OnShapeshiftEntered(armored, g2.Active);
            Check(g2.W101HeroRetaliateBonus() == 1, "중장갑 형태 보복 1");
            Check(g2.W101ImitationSchemesInstead(g2.Villain, g2.Active) == false,
                "모방 형태 없으면 암약 대체 없음");
            Card imitation = W101Play(g2, "56035");
            g2.W101OnShapeshiftEntered(imitation, g2.Active);
            Check(g2.W101ImitationSchemesInstead(g2.Villain, g2.Active),
                "모방 형태: 적이 공격 대신 암약");
            Check(g2.W101HeroStatBonus(g2.Active, "thw") == 2, "모방 형태 저지+2 보정");

            // 아이언 래드 — 다른 어벤져 동료 소진해 능력 합산
            Card ironLad = W101Play(g2, "56052");
            Card patriot = W101Play(g2, "56041");   // 패트리어트 (어벤져, 공격2)
            int bonus = g2.W101IronLadBonus(ironLad, "atk");
            Check(bonus == 2 && patriot.Exhausted, "아이언 래드: 패트리어트 소진해 공격 +2 합산",
                "보너스=" + bonus);

            // 슈퍼 스크럴 강제 난입 — 덱 맨 위 [energy]면 공격 +2
            Card skrull = W101Minion(g2, "56055");
            Card energy = g2.NewCard("56020");      // 에너지 (energy 자원 2)
            energy.Owner = g2.Active;
            g2.Deck.Insert(0, energy);
            int atkBonus = g2.W101MinionAtkBonus(skrull);
            Check(atkBonus == 2, "슈퍼 스크럴: [energy] 버리면 이번 공격 +2", "보정=" + atkBonus);

            // 스크럴 비즈니스 — 덱 맨 위에서 버려진 카드가 아래로
            Card biz = g2.NewCard("56056");
            biz.Zone = Zone.Play;
            biz.Threat = 5;
            g2.SideSchemes.Add(biz);
            Card top = g2.TopDiscardCandidate();
            Check(top != null && g2.W101UnderSkrullBusiness.Contains(top) && top.FaceDown,
                "스크럴 비즈니스: 버려진 카드가 음모 아래 뒷면으로");
            g2.W101SideSchemeDefeat(biz);
            Check(g2.W101UnderSkrullBusiness.Count == 0 && g2.Discard.Contains(top),
                "스크럴 비즈니스 격파: 아래 카드 버린 더미로 반환");

            // 복잡한 혈통 — 두 번째 선택지로 형태 업그레이드 전부 버림
            ui.Chooser = p => p.Options.Count - 1;   // 히어로 유지 → 두 번째 선택지
            Card obligation = g2.NewCard("56054");
            bool resolved = g2.W101ResolveObligation(obligation);
            Check(resolved && !g2.Play.Any(c => g2.HasTrait(c, "Shapeshift")),
                "복잡한 혈통: [[형태 변환]] 업그레이드 전부 버림");
            ui.Chooser = p => 0;
        }
    }
}
