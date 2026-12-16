using System;
using System.Linq;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>
    /// Wave 9 코드 55 — 트릭스터 테이크오버(인챈트리스·거짓의 신·트릭스터 마법).
    /// 실행은 사용자 몫(빌드/테스트 미실행 규칙) — 등록·수치·셋업·핵심 헬퍼만 확인한다.
    /// Program 등록: V31615Wave99(ui); 한 줄 추가 필요(중앙 병합 담당).
    /// 전제: tools/wave9_55_fragment.json이 cards.json에 병합된 상태.
    /// </summary>
    public static partial class Program
    {
        private static void V31615Wave99(StubUi ui)
        {
            Section("Wave 9 코드 55 — 트릭스터 테이크오버");

            // 81면 등록(55001~55066 + 연결면)
            string[] must =
            {
                "55001", "55002", "55003", "55004a", "55004b", "55005a", "55005b", "55006",
                "55007a", "55007b", "55008a", "55008b", "55009a", "55009b", "55010a", "55010b",
                "55011a", "55011b", "55012", "55013", "55014", "55015", "55016", "55017",
                "55018", "55019", "55020", "55021", "55022", "55023", "55024", "55025", "55026",
                "55027a", "55027b", "55028a", "55028b", "55029a", "55029b", "55030a", "55030b",
                "55031a", "55031b", "55032a", "55032b", "55033a", "55033b", "55034a", "55034b",
                "55035", "55036", "55037", "55038", "55039", "55040", "55041", "55042",
                "55043", "55044", "55045", "55046",
                "55047", "55048", "55049", "55050", "55051", "55052", "55053", "55054", "55055",
                "55056", "55057", "55058", "55059", "55060", "55061", "55062",
                "55063", "55064", "55065", "55066",
            };
            int missing = must.Count(c => !CardDatabase.All.ContainsKey(c));
            Check(missing == 0 && must.Length == 81, "트릭스터 테이크오버 81면 등록", "없는 코드 " + missing);

            // 빌런·메인 음모 수치
            Check(CardDatabase.Get("55001").Sch == 2 && CardDatabase.Get("55001").Atk == 1 &&
                  CardDatabase.Get("55001").Hp == 15, "인챈트리스 (I) 암약2·공격1·HP15");
            Check(CardDatabase.Get("55003").Sch == 3 && CardDatabase.Get("55003").Hp == 18,
                "인챈트리스 (III) 암약3·HP18");
            Check(CardDatabase.Get("55004b").Threat == 6 && CardDatabase.Get("55004b").Esc == 1,
                "알짜 부동산 목표 위협6·에스컬레이션1");
            Check(CardDatabase.Get("55005b").Threat == 9, "마녀 군주 목표 위협9");
            Check(CardDatabase.Get("55033b").Threat == 8, "장난과 소동 목표 위협8");
            Check(CardDatabase.Get("55029a").Hp == 15 && CardDatabase.Get("55032a").Sch == 1,
                "아바타 HP15[per_hero]");

            // 연결 동료 결과 피해(이미지 대조)
            Check(CardDatabase.Get("55064").AtkConseq == 2, "타이타니아 공격 결과 피해2");
            Check(CardDatabase.Get("55063").Ko == "업소빙 맨" && CardDatabase.Get("55060").Ko == "트릭스터 탱고",
                "연결 동료·트릭스터 탱고 명칭");
            Check(CardDatabase.Get("55042").Ko == "펜리르", "펜리르 명칭");

            // 인챈트리스 셋업: 최면의 눈빛이 아이덴티티에 장착되고 절망의 미래는 따로 빼 둔다
            Game g = NewSetup(ui, "enchantress_villain", Difficulty.Normal, "trickster_magic", "spider-man");
            ui.Chooser = p => 0;
            Check(g.Villain != null && g.Villain.Def.Code == "55001", "인챈트리스 (I) 시작");
            Check(g.Identity.Attachments.Any(a => a.Def.Code == "55010a" || a.Def.Code == "55011a"),
                "최면의 눈빛 장착");
            Check(g.W99SetAsideFuture != null, "절망의 미래 따로 빼 둠");
            Check(g.W99LinkedAllies.Count == 4, "연결 동료 4명 따로 빼 둠");

            // 매력 카운터 5개 → 뒤집혀 무아경
            g.W99PlaceCharm(g.Active, 5, "테스트");
            Check(g.Identity.Attachments.Any(a => a.Def.Code.EndsWith("b")), "매력 5개로 무아경 뒤집힘");
            Check(g.W99IsEnthralled(g.Active), "무아경 = 매료된");

            // 절망의 미래가 있으면 인챈트리스는 피해를 받지 않는다
            Card future = g.NewCard("55006");
            g.SideSchemes.Add(future);
            int before = g.Villain.Damage;
            g.DealDamage(g.Villain, 3, false, "테스트");
            Check(g.Villain.Damage == before, "절망의 미래: 인챈트리스 피해 불가");
            g.SideSchemes.Remove(future);

            // 거짓의 신 셋업: 무작위 아바타 + 시너지 환경 4장
            Game g2 = NewSetup(ui, "god_of_lies", Difficulty.Normal, "trickster_magic", "spider-man");
            ui.Chooser = p => 0;
            Check(g2.Villain != null && Game.W99IsAvatar(g2.Villain), "거짓의 신 아바타 시작");
            Check(g2.Villain.MaxHp == 15, "아바타 체력 15(1인)", "MaxHp=" + g2.Villain.MaxHp);
            Check(g2.Play.Count(c => c.Def.Code == "55052" || c.Def.Code == "55053" ||
                                     c.Def.Code == "55054" || c.Def.Code == "55055") == 4,
                "시너지 환경 4장 플레이");

            // 아바타 격파 → 분쇄 카운터만큼 거짓의 신 로키 피해 + 아바타 교체
            string avatarBefore = g2.Villain.Def.Code;
            g2.Villain.Damage = g2.Villain.MaxHp;
            bool intercepted = g2.W99AvatarDefeatIntercept();
            Check(intercepted && !g2.GameEnded, "아바타 격파 가로채기(게임 계속)");
            Check(g2.W99LokiDamage == 5, "분쇄 5개 → 로키 피해 5", "피해=" + g2.W99LokiDamage);
            Check(g2.Villain.Def.Code != avatarBefore || g2.Villain.Damage == 0, "새 아바타로 교체·체력 회복");

            // 장난과 소동 완료 난입: 위협 전부 제거 + 세계들의 충돌 위협 1
            g2.Threat = 8;   // 메인 음모 위협의 권위값은 Game.Threat 다(MainScheme.Threat 카드 필드가 아님)
            bool mischief = g2.W99MischiefCompletedInterrupt();
            Check(mischief && g2.Threat == 0 && g2.W99WorldsThreat == 1,
                "장난과 소동 완료 → 위협 제거·세계들의 충돌 1");

            // 아이덴티티 격파 대체: 일상 전환·체력 1·세계들의 충돌 위협 1
            g2.Identity.Damage = g2.Identity.MaxHp;
            bool idIntercept = g2.W99IdentityDefeatIntercept(g2.Active);
            Check(idIntercept && g2.Identity.Damage == g2.Identity.MaxHp - 1 && g2.W99WorldsThreat == 2,
                "아이덴티티 격파 대체 → 체력1·세계들의 충돌 2");
            Check(g2.GameEnded, "세계들의 충돌 목표 도달 → 패배");
        }
    }
}
