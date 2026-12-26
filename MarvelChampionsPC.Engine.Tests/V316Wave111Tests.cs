using System;
using System.Linq;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>
    /// Wave 11 구간 A — Fear No Evil 영웅부(60001~60064, 데어데블·에코, 양면 포함 68면).
    /// 실행은 중앙 병합 담당 몫(빌드/테스트 미실행 규칙).
    /// Program 등록: V316Wave111(ui); 한 줄 추가 필요(중앙 병합 담당).
    /// 전제: tools/wave11_60a_fragment.json이 cards.json에 병합되고
    /// Wave111.cs 상단의 공유 파일 훅이 연결된 상태.
    /// </summary>
    public static partial class Program
    {
        private static Card W111Play(Game g, string code)
        {
            Card c = g.NewCard(code);
            c.Zone = Zone.Play;
            c.Owner = g.Active;
            c.MaxHp = c.Def.Hp;
            g.Play.Add(c);
            return c;
        }

        private static Card W111Minion(Game g, string code)
        {
            Card m = g.NewCard(code);
            m.Zone = Zone.Play;
            m.MaxHp = m.Def.Hp;
            m.EngagedWith = g.Active;
            g.Minions.Add(m);
            return m;
        }

        private static void V316Wave111(StubUi ui)
        {
            Section("Wave 11 구간 A — Fear No Evil 영웅부 (데어데블·에코)");

            string[] must =
            {
                "60001a", "60001b", "60002", "60003", "60004", "60005", "60006", "60007",
                "60008", "60009", "60010", "60011", "60012", "60013", "60014", "60015",
                "60016", "60017", "60018", "60019", "60020", "60021", "60022", "60023",
                "60024", "60025", "60026", "60027", "60028", "60029", "60030", "60031",
                "60032", "60033", "60034", "60035", "60036",
                "60037a", "60037b", "60038", "60039", "60040a", "60040b", "60040c", "60041",
                "60042", "60043", "60044", "60045", "60046", "60047", "60048", "60049",
                "60050", "60051", "60052", "60053", "60054", "60055", "60056", "60057",
                "60058", "60059", "60060", "60061", "60062", "60063", "60064",
            };
            int missing = must.Count(c => !CardDatabase.All.ContainsKey(c));
            Check(missing == 0 && must.Length == 68, "Fear No Evil 영웅부 68면 등록", "없는 코드 " + missing);

            // 확정 번역명
            Check(CardDatabase.Get("60001a").Ko == "데어데블" &&
                  CardDatabase.Get("60001b").Ko == "맷 머독" &&
                  CardDatabase.Get("60011").Ko == "난장판" &&
                  CardDatabase.Get("60018").Ko == "두려움을 모르는 사나이" &&
                  CardDatabase.Get("60037a").Ko == "에코" &&
                  CardDatabase.Get("60042").Ko == "레즈" &&
                  CardDatabase.Get("60055").Ko == "악을 보지도 듣지도 말라",
                "확정 번역명 (데어데블·맷 머독·난장판·에코·레즈)");
            Check(CardDatabase.Get("60007").Subname == "Elektra Natchios" &&
                  CardDatabase.Get("60019").Subname == "Sam Chung" &&
                  CardDatabase.Get("60039").Subname == "Matt Murdock",
                "부제 분리 (엘렉트라 나치오스·샘 청·맷 머독)");

            // 히어로 수치
            var dd = CardDatabase.Get("60001a");
            Check(dd.Thw == 2 && dd.Atk == 2 && dd.Def == 2 && dd.Hp == 10 && dd.Hand == 5,
                "데어데블 저지2/공격2/방어2 · HP 10 · 손패 5 (구간61 E9 실물 2 THW)");
            Check(CardDatabase.Get("60001b").Hand == 6 && CardDatabase.Get("60001b").Rec == 3,
                "맷 머독 손패 6 · 회복 3");
            var echo = CardDatabase.Get("60037a");
            Check(echo.Thw == 2 && echo.Atk == 2 && echo.Def == 2 && echo.Hp == 9 && echo.Hand == 5,
                "에코 저지2/공격2/방어2 · HP 9 · 손패 5");
            Check(CardDatabase.Get("60037b").Hand == 6 && CardDatabase.Get("60037b").Rec == 3,
                "마야 로페즈 손패 6 · 회복 3");

            // 동료 결과 피해 (이미지·MarvelCDB attack_cost/thwart_cost 대조)
            Check(CardDatabase.Get("60007").AtkConseq == 1 && CardDatabase.Get("60007").ThwConseq == 1,
                "엘렉트라 결과 피해 공격1/저지1");
            Check(CardDatabase.Get("60020").AtkConseq == 0 && CardDatabase.Get("60020").ThwConseq == 0 &&
                  CardDatabase.Get("60020").Accel == 1,
                "클록 결과 피해 0/0 · 가속 아이콘 1 (실물 이미지)");
            Check(CardDatabase.Get("60021").AtkConseq == 2 && CardDatabase.Get("60021").ThwConseq == 2,
                "대거 결과 피해 공격2/저지2");
            Check(CardDatabase.Get("60019").ThwConseq == 1 && CardDatabase.Get("60039").AtkConseq == 1,
                "블라인드스팟 저지 결과 1 · 데어데블 동료 공격 결과 1");

            // 음모 시작 위협 — 고정 vs 인당 (실물 이미지 대조)
            Check(CardDatabase.Get("60012").BaseThreat == 4 && CardDatabase.Get("60012").BaseThreatFixed,
                "감각 집중 시작 위협 4 고정");
            Check(CardDatabase.Get("60024").BaseThreat == 4 && CardDatabase.Get("60024").BaseThreatFixed,
                "긴장 완화 시작 위협 4 고정");
            Check(CardDatabase.Get("60034").BaseThreat == 5 && CardDatabase.Get("60034").BaseThreatFixed &&
                  CardDatabase.Get("60034").Amplify == 1 && CardDatabase.Get("60034").Boost == 2,
                "세상에서 가장 치명적인 사나이 시작 위협 5 고정 · 증폭 1 · 부스트 2");
            Check(CardDatabase.Get("60056").BaseThreat == 3 && !CardDatabase.Get("60056").BaseThreatFixed,
                "초능력 훈련 시작 위협 3[per_hero] (인당 표 60056→3)");
            Check(CardDatabase.Get("60062").BaseThreat == 2 && !CardDatabase.Get("60062").BaseThreatFixed &&
                  CardDatabase.Get("60062").Boost == 0,
                "배후 조종자 시작 위협 2[per_hero] (인당 표 60062→2) · ★부스트");
            Check(CardDatabase.Get("60031").Amplify == 1, "악마와의 춤 증폭 아이콘 1 (실물 이미지)");
            Check(CardDatabase.Get("60035").Atk == 1 && CardDatabase.Get("60035").Boost == 1,
                "도난당한 사이 공격+1 · ★부스트 1");
            Check(CardDatabase.Get("60063").Guard && CardDatabase.Get("60063").Hp == 4,
                "킹핀의 부하 경호 · HP 4");
            Check(CardDatabase.Get("60038").Res.Count == 0 && CardDatabase.Get("60038").Cost == 1,
                "타고난 반사신경 자원 아이콘 없음 (실물 이미지) · 비용 1");
            Check(CardDatabase.Get("60040a").Cost == -1 && CardDatabase.Get("60040b").Cost == -1 &&
                  CardDatabase.Get("60040c").Cost == -1,
                "사진 기억 반사 3종 비용 ★");

            // 프리콘·영웅 덱
            Check(CardDatabase.DeckCards("daredevil-justice").Count == 40,
                "데어데블 프리콘(정의) 40장", CardDatabase.DeckCards("daredevil-justice").Count.ToString());
            Check(CardDatabase.DeckCards("echo-protection").Count == 40,
                "에코 프리콘(보호) 40장", CardDatabase.DeckCards("echo-protection").Count.ToString());
            HeroDeckInfo dh = CardDatabase.HeroDeck("daredevil");
            Check(dh != null && dh.Obligation == "60032" && dh.NemesisMinion == "60033" &&
                  dh.NemesisScheme == "60034", "데어데블 영웅 덱 = 의무 60032 · 네메시스 60033/60034");
            HeroDeckInfo eh = CardDatabase.HeroDeck("echo");
            Check(eh != null && eh.Obligation == "60060" && eh.NemesisMinion == "60061" &&
                  eh.NemesisScheme == "60062", "에코 영웅 덱 = 의무 60060 · 네메시스 60061/60062");
            Check(CardDatabase.NemesisSet("daredevil").Count == 4 &&
                  CardDatabase.NemesisSet("echo").Count == 4,
                "네메시스 세트 데어데블 4종 · 에코 4종 (set 필드 자동 수집)");

            // ── 데어데블 셋업·감각 덱
            Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "daredevil");
            ui.Chooser = p => 0;
            Check(g.Deck.Count + g.Hand.Count == 40, "데어데블 셋업 덱+손패 40장",
                (g.Deck.Count + g.Hand.Count).ToString());
            g.W111HeroSetup(g.Active);
            Check(g.W111SenseDeckCount(g.Active) == 5, "감각 덱 5장 생성",
                g.W111SenseDeckCount(g.Active).ToString());
            g.Form = Form.Hero;

            // 감각 업그레이드 플레이 → 이탈 시 감각 덱 맨 아래로
            Card sense = g.W111SenseDeck(g.Active)[0];
            bool played = g.W111PlaySenseUpgrade(g.Active, sense, true, "테스트");
            Check(played && g.W111SenseDeckCount(g.Active) == 4, "감각 업그레이드 무료 플레이",
                "남은 " + g.W111SenseDeckCount(g.Active));
            g.W111SenseLeavesPlay(sense, "테스트");
            Check(g.W111SenseDeckCount(g.Active) == 5 &&
                  g.W111SenseDeck(g.Active)[4] == sense,
                "감각 업그레이드 이탈 시 감각 덱 맨 아래로");

            // 할인 1 — 무술가 특성(데어데블 히어로 면)
            Check(g.W111CostDelta(CardDatabase.Get("60023")) == -1,
                "적을 알라 할인 1 ([[무술가]])");
            Check(g.W111CostDelta(CardDatabase.Get("60027")) == -1,
                "그림자 속 이동 할인 1 ([[무술가]])");

            // 엘렉트라 결과 피해 대신 받기
            Card elektra = W111Play(g, "60007");
            int dmgBefore = g.Identity.Damage;
            bool redirected = g.W111ConsequentialRedirect(elektra, 1);
            Check(redirected && g.Identity.Damage == dmgBefore + 1,
                "엘렉트라 결과 피해 1점을 데어데블이 대신 받음");

            // 킹핀 피해 불가 — 배후 조종자
            Card kingpin = W111Minion(g, "60061");
            Check(!g.W111CannotTakeDamage(kingpin), "배후 조종자 없으면 킹핀 피해 가능");
            Card scheme = g.NewCard("60062");
            scheme.Zone = Zone.Play;
            scheme.Threat = 2;
            g.SideSchemes.Add(scheme);
            Check(g.W111CannotTakeDamage(kingpin), "배후 조종자: 킹핀 피해 불가");

            // ── 에코 셋업·끼워진 이벤트
            Game g2 = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "echo");
            ui.Chooser = p => 0;
            Check(g2.Deck.Count + g2.Hand.Count == 40, "에코 셋업 덱+손패 40장",
                (g2.Deck.Count + g2.Hand.Count).ToString());
            g2.Form = Form.Hero;

            // 타고난 반사신경·로닌 방어 보정
            W111Play(g2, "60038");
            Check(g2.W111HeroDefBonus(g2.Active) == 1, "타고난 반사신경 방어 +1");
            W111Play(g2, "60053");
            Check(g2.W111HeroDefBonus(g2.Active) == 2 && g2.W111HeroRetaliateBonus() == 1,
                "로닌(동료 없음) 방어 +1 · 보복 1");
            W111Play(g2, "60039");
            Check(g2.W111HeroDefBonus(g2.Active) == 1 && g2.W111HeroRetaliateBonus() == 0,
                "동료가 있으면 로닌 보정 없음");

            // 보고 배운다 — 성향 이벤트 끼우기 (최대 3장)
            for (int i = 0; i < 4; i++)
            {
                Card ev = g2.NewCard("60048");
                ev.Owner = g2.Active;
                g2.Discard.Add(ev);
                g2.W111AfterCardPlayed(ev, g2.Active);
            }
            Check(g2.W111EchoTuckedCount(g2.Active) == 3, "보고 배운다 끼워진 카드 최대 3장",
                g2.W111EchoTuckedCount(g2.Active).ToString());

            // 동료 1명마다 비용 +1 (데어데블 동료 1명)
            Check(g2.W111CostDelta(CardDatabase.Get("60048")) == 1,
                "1인 군대 비용 +1 (동료 1명)");

            // 킹핀 강제 난입 — 에코를 공격하려 하면 암약
            Card kp2 = W111Minion(g2, "60061");
            Check(g2.W111KingpinSchemesInstead(kp2, g2.Active),
                "킹핀은 마야 로페즈 플레이어를 공격하는 대신 암약");

            // 의무 — 플레이 영역에 남고 킹핀 등장
            Card obligation = g2.NewCard("60060");
            bool resolved = g2.W111ResolveObligation(obligation);
            Check(resolved && g2.Play.Contains(obligation),
                "킹핀 밑에서 자람: 플레이 영역에 남는 의무");
            ui.Chooser = p => 0;
        }
    }
}
