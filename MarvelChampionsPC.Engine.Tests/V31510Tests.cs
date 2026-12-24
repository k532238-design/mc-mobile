using System;
using System.Linq;
using MarvelChampionsPC.Engine;
using MarvelChampionsPC.Engine.Cards;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>
    /// v3.15.10 — Wave 2 남은 5팩(11 캉 · 12 앤트맨 · 13 와스프 · 14 퀵실버 · 15 스칼렛 위치)
    /// 전수조사(`build/V3159_AUDIT_WAVE2_REST.md`) 결과의 일괄 수정.
    ///  · C1 12030 승리의 순간 — 격파 반응으로 교체(있지도 않은 피해 5 제거)
    ///  · C3 의무 4장 · C4 12017 파워 글러브 · C6 11016 · C7 11024 · C9 11032·11043
    ///  · C10 11003·11036 보복 · C11 거인/타이니 게이트 · C12 13029 · C13 14027
    ///  · C14 15026 · C15 11007 1B · C17 강인함 승계 · C18 12014 · D1~D3 데이터
    /// 실행 검사를 하지 않는 버전이라 이 파일도 **작성만** 하고 돌리지 않았다(오상 님 고정 지시).
    /// </summary>
    public static partial class Program
    {
        private static void V31510(StubUi ui)
        {
            Game g;
            Section("v3.15.10 — Wave 2 남은 5팩: 데이터(D1~D3)");

            // D1 — deckLimit(인쇄된 덱 제한)
            Check(CardDatabase.Get("12020").DeckLimit == 1, "12020 군집 전술 — 덱당 최대 1장",
                CardDatabase.Get("12020").DeckLimit.ToString());
            Check(CardDatabase.Get("12021").DeckLimit == 1, "12021 에너지 — 덱당 최대 1장");
            Check(CardDatabase.Get("13023").DeckLimit == 1, "13023 힘 — 덱당 최대 1장");
            Check(CardDatabase.Get("15022").DeckLimit == 1, "15022 힘 — 덱당 최대 1장");
            Check(CardDatabase.Get("13015").DeckLimit == 2, "13015 공격의 힘 — 덱당 최대 2장",
                CardDatabase.Get("13015").DeckLimit.ToString());
            Check(CardDatabase.Get("13024").DeckLimit == 2, "13024 우리 모두의 힘 — 덱당 최대 2장");
            Check(CardDatabase.Get("15016").DeckLimit == 2, "15016 정의의 힘 — 덱당 최대 2장");

            // D2 — 12024 특성 (웨이브8 검수에서 정정: 실물 12024·30022·46021 모두 특성줄 없음.
            //  MarvelCDB real_traits만 Condition.이라 데이터 특성은 빈 값이다.)
            Check(!CardDatabase.Get("12024").Traits.Contains("Condition") &&
                  !CardDatabase.Get("46021").Traits.Contains("Condition"),
                "12024·46021 팀 빌딩 훈련 — 특성 없음(실물)",
                CardDatabase.Get("12024").Traits);

            // D3 — 한글 본문 자원 표기
            Check(CardDatabase.Get("13015").Text.Contains("[wild]") && CardDatabase.Get("15016").Text.Contains("[wild]"),
                "13015·15016 한글 본문 = [wild](만능)");

            // C10 — 캉 (아이언 래드) 보복 1
            Check(CardDatabase.Get("11003").Retaliate == 1 && CardDatabase.Get("11036").Retaliate == 1,
                "11003·11036 캉 (아이언 래드) — 데이터 보복 1");

            // C12 — 비틀 아머 MK IV 최대 체력 +4 (데이터 hp)
            Check(CardDatabase.Get("13029").Hp == 4, "13029 비틀 아머 MK IV — 데이터 hp 4");

            Section("v3.15.10 — 폼 조건(C11) · 장착 표(C4) · 동료 한도(C18)");

            // C11 — [[거인]]/[[타이니]] 플레이 게이트
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "ant-man");
            Check(g.IsThreeForm, "앤트맨 3면 준비");
            g.Form = Form.Hero;
            g.Size = HeroSize.Tiny;
            g.HeroDef = g.TinyHeroDef;
            Check(g.PlayBlockReason(g.NewCard("12003")) != null, "C11 타이니에서는 거인의 발구르기를 낼 수 없다");
            Check(g.PlayBlockReason(g.NewCard("12004")) == null, "C11 타이니에서는 집단 의식을 낼 수 있다");
            g.Size = HeroSize.Giant;
            g.HeroDef = g.GiantHeroDef;
            Check(g.PlayBlockReason(g.NewCard("12004")) != null, "C11 거인에서는 집단 의식을 낼 수 없다");
            Check(g.PlayBlockReason(g.NewCard("12003")) == null, "C11 거인에서는 거인의 발구르기를 낼 수 있다");

            // C4 — 파워 글러브 장착 표
            Check(CardLookup.HasHostPick("12017"), "C4 12017 파워 글러브가 장착 대상 표에 있다");
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
            Check(g.PlayBlockReason(g.NewCard("12017")) != null, "C4 [[어벤져]] 동료가 없으면 낼 수 없다");
            Card wasp = g.NewCard("12002");   // 와스프 ([[어벤져]] 동료)
            wasp.Zone = Zone.Play;
            g.Play.Add(wasp);
            Check(g.PlayBlockReason(g.NewCard("12017")) == null, "C4 [[어벤져]] 동료가 있으면 낼 수 있다");

            // C18 — 스팅어는 동료 한도에 포함되지 않는다
            Check(g.AllyCount == 1, "C18 동료 1명(와스프)", g.AllyCount.ToString());
            Card stinger = g.NewCard("12014");
            stinger.Zone = Zone.Play;
            g.Play.Add(stinger);
            Check(g.AllyCount == 1, "C18 스팅어는 동료 한도에 세지 않는다", g.AllyCount.ToString());

            Section("v3.15.10 — C1 · C6 · C12 · C13 · C14");

            // C1 — 승리의 순간: 손에서 직접 낼 수 없고, 격파 반응으로만 발동
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
            g.Form = Form.Hero;
            ui.Chooser = p => 0;
            Check(g.PlayBlockReason(g.NewCard("12030")) != null, "C1 승리의 순간은 반응 시점에만 쓸 수 있다");
            Card moment = g.NewCard("12030");
            moment.Zone = Zone.Hand;
            g.Hand.Add(moment);
            Card victim = g.NewCard("01103");   // 쇼커 — 체력 1로 맞춰 둔다
            victim.Zone = Zone.Play;
            g.Minions.Add(victim);
            victim.MaxHp = 1;
            victim.Damage = 0;
            g.Identity.Damage = 2;
            g.Identity.Exhausted = false;
            g.HeroAttackTarget(victim);
            Check(!g.Minions.Contains(victim), "C1 공격으로 하수인 격파");
            Check(g.Identity.Damage == 1, "C1 초과 피해 1만큼 히어로 치료", g.Identity.Damage.ToString());
            Check(!g.Hand.Contains(moment) && g.Discard.Contains(moment), "C1 사용한 카드는 버린 더미로");

            // C6 — 11016 시간 속에 얼어붙다: 준비 대신 카드를 버린다
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
            Card frozen = g.NewCard("11016");
            g.AttachEncounter(frozen);
            Check(g.Identity.Attachments.Contains(frozen), "C6 11016 아이덴티티 장착");
            g.Identity.Exhausted = true;
            Check(!g.TryReady(g.Identity, "테스트"), "C6 준비가 막힌다");
            Check(g.Identity.Exhausted, "C6 소진 상태가 유지된다");
            Check(!g.Identity.Attachments.Contains(frozen) && g.EncounterDiscard.Contains(frozen),
                "C6 대신 이 카드를 버린다");

            // C12 — 비틀 아머: 비틀에게 장착 + 최대 체력 +4
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
            Card beetle = g.NewCard("13028");
            beetle.Zone = Zone.Play;
            g.Minions.Add(beetle);
            beetle.MaxHp = beetle.Def.Hp;
            int beetleHp = beetle.MaxHp;
            Card armor = g.NewCard("13029");
            g.AttachEncounter(armor);
            Check(beetle.Attachments.Contains(armor), "C12 비틀에게 장착된다");
            Check(beetle.MaxHp == beetleHp + 4, "C12 장착된 캐릭터 최대 체력 +4", beetle.MaxHp.ToString());

            // C13 — 진동 저항: 장착된 적이 공격으로 받는 피해 -1
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
            g.Form = Form.Hero;
            g.Identity.Exhausted = false;
            Card shock = g.NewCard("14027");
            g.AttachEncounter(shock);
            Check(g.Villain.Attachments.Contains(shock), "C13 아발란체가 없으면 빌런에게 장착");
            int atk = g.HeroAtk;
            int vDmgBefore = g.Villain.Damage;
            g.HeroAttackTarget(g.Villain);
            Check(g.Villain.Damage - vDmgBefore == Math.Max(0, atk - 1),
                "C13 공격 피해 -1", $"{g.Villain.Damage - vDmgBefore} (공격 {atk})");

            // C14 — 마법적 정지 해제
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
            g.Form = Form.Hero;
            g.Identity.Exhausted = false;
            Card susp = g.NewCard("15026");
            g.AttachEncounter(susp);
            Check(g.Identity.Attachments.Contains(susp), "C14 15026 아이덴티티 장착");
            g.ActivateCard(susp);
            Check(g.Identity.Exhausted, "C14 히어로를 소진한다");
            Check(!g.Identity.Attachments.Contains(susp) && g.EncounterDiscard.Contains(susp),
                "C14 이 카드를 버린다(비용 +1 해제)");

            Section("v3.15.10 — 캉(C5·C7·C9·C15·C17)");

            // C5 — 강제 난입 호출 확인(정의만 있고 호출부가 없던 함수)
            g = NewSetup(ui, "kang", Difficulty.Normal, "temporal", "spider-man");
            Check(g.Villain.Def.Code == "11001", "캉 (I)로 시작", g.Villain.Def.Code);
            int before = g.Threat;
            int bonus = g.V192KangAttackChoice();   // StubUi 첫 선택 = 위협 1
            Check(bonus == 0 && g.Threat == before + 1, "C5 캉 — 위협 1을 놓는 선택지가 동작한다",
                $"bonus={bonus}, threat {before}→{g.Threat}");

            // C7 — 11024 고립: 기본 위협 2 + 의무 1장당 2
            g.Play.RemoveAll(x => x.Def.Kind == CardType.Obligation);   // 셋업 의무가 있으면 0장 기준이 깨진다
            Card iso0 = g.NewCard("11024");
            g.ResolveEncounter(iso0);   // 캉 '공개될 때'는 공개 경로(ResolveV192Encounter)에서 해결된다
            Check(iso0.Threat == 2, "C7 의무 0장 → 위협 2(기본)", iso0.Threat.ToString());
            Card ob = g.NewCard("11018");   // 캉의 의무(플레이 영역)
            ob.Zone = Zone.Play;
            g.Play.Add(ob);
            Card iso1 = g.NewCard("11024");
            g.ResolveEncounter(iso1);
            Check(iso1.Threat == 4, "C7 의무 1장 → 위협 2+2 = 4", iso1.Threat.ToString());

            // C9 — 문장형 관통
            Check(g.AttackHasPiercing(g.NewCard("11032")), "C9 11032 티라노사우루스 렉스 — 공격 관통");
            Check(g.AttackHasPiercing(g.NewCard("11043")), "C9 11043 터미네이트릭스 — 공격 관통");

            // C15 — 11007 캉의 도래 (1B): 셋업에 조우 카드 1장
            Check(g.Log.Any(l => l.Contains("캉의 도래 (1B)")), "C15 1B 공개로 조우 카드 1장을 받는다");

            // C17 — 빌런 단계 전환에서 인쇄된 강인함이 승계된다
            g = NewSetup(ui, "kang", Difficulty.Normal, "temporal", "spider-man");
            Check(g.Villain.Tough, "C17 캉 (I)는 강인함으로 시작");
            g.Villain.Status = Status.None;   // 강인함을 벗긴 상태에서 격파
            g.Villain.Damage = g.Villain.MaxHp;
            g.VillainDefeated();
            g.KangProcessPendingPhaseEnd(); // 구간11 단계 끝 진행
            Check(g.VillainStage == 1, "C17 캉 (II)로 진행", g.VillainStage.ToString());
            Check(g.Villain.Tough, "C17 다음 단계의 인쇄 강인함이 붙는다(old.Status 로 덮이지 않는다)");

            Section("v3.15.10 — 조우 카드 경로(C2·C3)");

            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "ant-man");
            ui.Chooser = p => 0;
            Check(CardSystem.IsRegistered("12029", CardTrigger.Treachery), "C2 12029 등록");
            Check(CardSystem.IsRegistered("13030", CardTrigger.Treachery), "C2 13030 등록");
            Check(CardSystem.IsRegistered("14028", CardTrigger.Treachery), "C2 14028 등록");
            Check(CardSystem.IsRegistered("15027", CardTrigger.Treachery), "C2 15027 등록");

            // 14028 지진 — 손패 2장 버리고 아이덴티티 소진 (선동 1 포함)
            int handBefore = g.Hand.Count;
            int threatBefore = g.Threat;
            Card eq = g.NewCard("14028");
            eq.Zone = Zone.EncounterDeck;
            g.EncounterDeck.Insert(0, eq);
            g.Identity.Exhausted = false;
            g.ResolveEncounter(g.TopEncounter());
            Check(g.Hand.Count <= Math.Max(0, handBefore - 2), "C2 지진 — 손패 2장을 버린다",
                $"{handBefore} → {g.Hand.Count}");
            Check(g.Identity.Exhausted, "C2 지진 — 아이덴티티 소진");
            Check(g.Threat > threatBefore, "C2 지진 — 선동 1", $"{threatBefore} → {g.Threat}");

            // 12025 캐시 돌보기 — 두 번째 선택지(카드 1장 골라 버리기 + 형태 잠금)
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "ant-man");
            Card care = g.NewCard("12025");
            care.Zone = Zone.EncounterDeck;
            g.EncounterDeck.Insert(0, care);
            ui.Chooser = p => p.Options.Count > 1 ? 1 : 0;   // 두 번째 선택지
            g.ResolveEncounter(g.TopEncounter());
            Check(g.Active.V192FormLockedNextTurn && !g.Play.Contains(care),
                "C3 12025 — 형태 잠금 + 의무 버림");

            // 15026 처벌 없음 확인용 정리
            ui.Chooser = p => 0;
        }
    }
}
