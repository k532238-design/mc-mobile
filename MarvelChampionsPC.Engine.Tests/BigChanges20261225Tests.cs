using System;
using System.Collections.Generic;
using System.Linq;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>
    /// 큰 변경 3건(2026-12-25) — ① 교전 변경 공용 훅 전수 확장
    /// ② 진입 반응 후크 연기 큐 범위 확장+위칸 손패 한정
    /// ③ 사이오닉 환영 선택 피해 보정 제시·기본 공격 보정 순서.
    /// </summary>
    public static partial class Program
    {
        /// <summary>하수인을 p와 교전 중인 상태로 배열한다(배열 자체는 반응 없음).</summary>
        private static Card BcMinionEngaged(Game g, PlayerState p, string code)
        {
            Card m = g.NewCard(code);
            m.MaxHp = Math.Max(1, m.Def.Hp);
            m.EngagedWith = p;      // 아직 플레이 영역 밖 — 훅 가드로 발동하지 않는다
            m.Zone = Zone.Play;
            g.Minions.Add(m);
            return m;
        }

        private static void BigChange1Engagement20261225(StubUi ui)
        {
            Section("큰 변경 1 — 교전 변경 공용 훅 전수 확장 (2026-12-25)");
            ui.MultiChooser = null; ui.PayOverride = null; ui.Chooser = p => 0;

            // 바트록 50161 — 교전 상대 변경 시 새 상대가 손에서 1장 버림(강제 난입)
            {
                Game g = CaDuo(ui);
                PlayerState p0 = g.Players[0], p1 = g.Players[1];
                CaHand(g, p1, "01088"); CaHand(g, p1, "01088");
                Card m = BcMinionEngaged(g, p0, "50161");
                m.EngagedWith = p1;
                Check(p1.Hand.Count == 1, "큰변경1 바트록 — 교전 변경 시 새 상대 손패 1장 버림",
                    "p1=" + p1.Hand.Count);
            }

            // 블랙 오더 포위병 21102 — 교전 변경 시 선택(아이덴티티 피해 2)
            {
                Game g = CaDuo(ui);
                PlayerState p0 = g.Players[0], p1 = g.Players[1];
                ui.Chooser = p => p.Title == "블랙 오더 포위병" ? 1 : 0;
                Card m = BcMinionEngaged(g, p0, "21102");
                int before = p1.Identity.Damage;
                m.EngagedWith = p1;
                Check(p1.Identity.Damage == before + 2,
                    "큰변경1 포위병 — 교전 변경 시 새 상대 아이덴티티 피해 2",
                    "damage=" + p1.Identity.Damage);
                ui.Chooser = p => 0;
            }

            // 바둔 공병 16065 — 교전 변경 시 바둔 함선 충전
            {
                Game g = CaDuo(ui);
                PlayerState p0 = g.Players[0], p1 = g.Players[1];
                Card ship = CaPlay(g, p0, "16063");
                Card m = BcMinionEngaged(g, p0, "16065");
                m.EngagedWith = p1;
                Check(ship.Counters == 1, "큰변경1 바둔 공병 — 교전 변경 시 함선 충전 1",
                    "counters=" + ship.Counters);
            }

            // 바둔 병졸 16118 — 다른 하수인 없으면 새 상대가 뒷면 조우 카드 1장
            {
                Game g = CaDuo(ui);
                PlayerState p0 = g.Players[0], p1 = g.Players[1];
                Card m = BcMinionEngaged(g, p0, "16118");
                int before = p1.FacedownEncounters.Count;
                m.EngagedWith = p1;
                Check(p1.FacedownEncounters.Count == before + 1,
                    "큰변경1 바둔 병졸 — 교전 변경 시 뒷면 조우 카드 1장",
                    "facedown=" + p1.FacedownEncounters.Count);
            }

            // 일렉트로 31032 — 교전 변경 시 새 상대 손의 [energy] 카드 장착
            {
                Game g = CaDuo(ui);
                PlayerState p0 = g.Players[0], p1 = g.Players[1];
                Card energy = CaHand(g, p1, "01088");   // 에너지 자원
                Card m = BcMinionEngaged(g, p0, "31032");
                m.EngagedWith = p1;
                Check(m.Attachments.Contains(energy) && !p1.Hand.Contains(energy),
                    "큰변경1 일렉트로31032 — 교전 변경 시 새 상대 [energy] 카드 장착");
            }

            // 그린 고블러 30026 — 교전 변경 시 새 상대 조종 카드 카운터 전부 제거
            {
                Game g = CaDuo(ui);
                PlayerState p0 = g.Players[0], p1 = g.Players[1];
                Card up = CaPlay(g, p1, "01065");
                up.Counters = 3;
                Card m = BcMinionEngaged(g, p0, "30026");
                m.EngagedWith = p1;
                Check(up.Counters == 0, "큰변경1 그린 고블러 — 교전 변경 시 카운터 제거");
            }

            // 스컬버스터 38030 — 교전 변경 시 교전 중 레이버 수만큼 위협
            {
                Game g = CaDuo(ui);
                PlayerState p0 = g.Players[0], p1 = g.Players[1];
                Card m = BcMinionEngaged(g, p0, "38030");
                int before = g.Threat;
                m.EngagedWith = p1;
                Check(g.Threat == before + 1, "큰변경1 스컬버스터 — 교전 변경 시 위협 +1",
                    "threat=" + g.Threat + "/" + before);
            }

            // 미스티크 38025 — 교전 변경 시 현혹을 새 상대 덱에 섞음
            {
                Game g = CaDuo(ui);
                PlayerState p0 = g.Players[0], p1 = g.Players[1];
                Card misled = g.NewCard("38027");
                misled.Zone = Zone.EncounterDiscard;
                g.EncounterDiscard.Add(misled);
                Card m = BcMinionEngaged(g, p0, "38025");
                m.EngagedWith = p1;
                Check(p1.Deck.Contains(misled), "큰변경1 미스티크 — 교전 변경 시 현혹을 새 상대 덱에");
            }

            // 아발란체 9.0 39054 — 교전 변경 시 새 상대 캐릭터 소진+피해 1
            {
                Game g = CaDuo(ui);
                PlayerState p0 = g.Players[0], p1 = g.Players[1];
                Card m = BcMinionEngaged(g, p0, "39054");
                int before = p1.Identity.Damage;
                m.EngagedWith = p1;
                Check(p1.Identity.Exhausted && p1.Identity.Damage == before + 1,
                    "큰변경1 아발란체 — 교전 변경 시 새 상대 소진+피해 1");
            }

            // 토드 2.0 39058 — 교전 변경 시 새 상대 업그레이드 1장을 아래에
            {
                Game g = CaDuo(ui);
                PlayerState p0 = g.Players[0], p1 = g.Players[1];
                Card up = CaPlay(g, p1, "01065");
                Card m = BcMinionEngaged(g, p0, "39058");
                m.EngagedWith = p1;
                Check(m.Attachments.Contains(up) && up.FaceDown && !p1.Play.Contains(up),
                    "큰변경1 토드 — 교전 변경 시 새 상대 업그레이드를 뒷면으로 아래에");
            }

            // 센티넬 마크 VIII 32114 — 교전 변경 시 버린 더미 센티넬 장착물 부착
            {
                Game g = CaDuo(ui);
                PlayerState p0 = g.Players[0], p1 = g.Players[1];
                Card att = g.NewCard("32103");
                att.Zone = Zone.EncounterDiscard;
                g.EncounterDiscard.Add(att);
                Card m = BcMinionEngaged(g, p0, "32114");
                m.EngagedWith = p1;
                Check(m.Attachments.Contains(att),
                    "큰변경1 센티넬 마크 VIII — 교전 변경 시 센티넬 장착물 부착");
            }

            // 짜릿한 사랑 50162 — 어느 하수인이든 교전 변경하면 덱 위 X장 버림
            {
                Game g = CaDuo(ui);
                PlayerState p0 = g.Players[0], p1 = g.Players[1];
                Card scheme = g.NewCard("50162");
                scheme.Zone = Zone.Play;
                scheme.Threat = 2;
                g.SideSchemes.Add(scheme);
                Card m = BcMinionEngaged(g, p0, "01167");   // 벌처(부스트 아이콘 있음·신속)
                int boost = Math.Max(0, m.Def.Boost);
                int deckBefore = p1.Deck.Count;
                p1.Form = Form.AlterEgo;   // 신속 공격은 막고 짜릿한 사랑만 본다
                m.EngagedWith = p1;
                Check(boost == 0 || p1.Deck.Count == deckBefore - boost,
                    "큰변경1 짜릿한 사랑 — 교전 변경 시 덱 위 부스트 아이콘 수만큼 버림",
                    "boost=" + boost + " deck=" + p1.Deck.Count + "/" + deckBefore);
            }

            // 신속 — 교전 상대가 바뀌면 새 상대(히어로 형태)를 공격한다
            {
                Game g = CaDuo(ui);
                PlayerState p0 = g.Players[0], p1 = g.Players[1];
                Card m = BcMinionEngaged(g, p0, "01167");   // 벌처 신속
                int before = p1.Identity.Damage;
                m.EngagedWith = p1;
                Check(p1.Identity.Damage > before,
                    "큰변경1 신속 — 교전 변경 시 새 상대를 공격",
                    "damage=" + p1.Identity.Damage + "/" + before);
                // 일상 형태면 공격하지 않는다
                Game g2 = CaDuo(ui);
                PlayerState q0 = g2.Players[0], q1 = g2.Players[1];
                q1.Form = Form.AlterEgo;
                Card m2 = BcMinionEngaged(g2, q0, "01167");
                int before2 = q1.Identity.Damage;
                m2.EngagedWith = q1;
                Check(q1.Identity.Damage == before2,
                    "큰변경1 신속 — 일상 형태 상대에게는 공격하지 않음");
            }

            // 매복 13017 — 교전 변경 시 새 상대의 매복 제시(버리고 피해 3)
            {
                Game g = CaDuo(ui);
                PlayerState p0 = g.Players[0], p1 = g.Players[1];
                Card lie = CaPlay(g, p1, "13017");
                Card m = BcMinionEngaged(g, p0, "01121");
                m.MaxHp = 10;
                m.EngagedWith = p1;
                Check(!p1.Play.Contains(lie) && m.Damage == 3,
                    "큰변경1 매복 — 교전 변경 시 제시돼 피해 3",
                    "damage=" + m.Damage);
            }

            // 예비 동작 25035 — 교전 변경 시 새 상대에게 제시(버리고 준비)
            {
                Game g = CaDuo(ui);
                PlayerState p0 = g.Players[0], p1 = g.Players[1];
                Card prep = CaPlay(g, p1, "25035");
                p1.Identity.Exhausted = true;
                Card m = BcMinionEngaged(g, p0, "01121");
                m.EngagedWith = p1;
                Check(!p1.Play.Contains(prep) && !p1.Identity.Exhausted,
                    "큰변경1 예비 동작 — 교전 변경 시 제시돼 히어로 준비");
            }

            // 등장 경로 이중 발동 없음 — 바트록 등장 시 버리기는 한 번만
            {
                Game g = CaDuo(ui);
                PlayerState p0 = g.Players[0];
                CaHand(g, p0, "01088"); CaHand(g, p0, "01088"); CaHand(g, p0, "01088");
                Card m = g.NewCard("50161");
                g.PutMinion(m, false);
                Check(p0.Hand.Count == 2, "큰변경1 바트록 등장 — 버리기 한 번만(이중 발동 없음)",
                    "hand=" + p0.Hand.Count);
            }

            // 등장 경로 이중 발동 없음 — 신속 하수인 등장 시 공격 한 번만
            {
                Game g = CaDuo(ui);
                PlayerState p0 = g.Players[0];
                Card m = g.NewCard("01167");   // 벌처 신속, 공격력 확인용
                int atk = m.Def.Atk;
                int before = p0.Identity.Damage;
                g.PutMinion(m, false);
                Check(p0.Identity.Damage == before + atk,
                    "큰변경1 신속 등장 — 공격 한 번만(이중 발동 없음)",
                    "damage=" + p0.Identity.Damage + " atk=" + atk);
            }

            // 본문 무효 — 교전 변경에도 발동하지 않음(바트록)
            {
                Game g = CaDuo(ui);
                PlayerState p0 = g.Players[0], p1 = g.Players[1];
                CaHand(g, p1, "01088"); CaHand(g, p1, "01088");
                Card m = BcMinionEngaged(g, p0, "50161");
                g.VivianBlankedCards.Add(m);
                m.EngagedWith = p1;
                Check(p1.Hand.Count == 2, "큰변경1 본문 무효 — 교전 변경에도 발동하지 않음");
            }
        }

        private static void BigChange2AllyEnterHooks20261225(StubUi ui)
        {
            Section("큰 변경 2 — 진입 반응 후크 연기 큐 범위 확장·위칸 손패 한정 (2026-12-25)");
            ui.MultiChooser = null; ui.PayOverride = null; ui.Chooser = p => 0;

            // 유토피아 33020 — 공개 중 X-Men 동료 진입 시 즉시 묻지 않고 공개 뒤 해결
            {
                Game g = CaDuo(ui);
                PlayerState p0 = g.Players[0];
                Card utopia = CaPlay(g, p0, "33020");
                Card ally = CaPlay(g, p0, "32002");   // 섀도우캣 [[X-Men]]
                ally.Exhausted = true;
                int prompts0 = ui.Prompts.Count;
                g.BeginRevealScope();
                g.OnAllyEnter(ally);
                Check(ui.Prompts.Count == prompts0 && !utopia.Exhausted && ally.Exhausted,
                    "큰변경2 유토피아 — 공개 중 진입 반응 대기(질문 없음)");
                g.EndRevealScope();
                Check(utopia.Exhausted && !ally.Exhausted,
                    "큰변경2 유토피아 — 공개 종료 뒤 소진해 X-Men 캐릭터 준비");
            }

            // 미끄러운 지면 54036 — 강제 반응도 공개 뒤에 동료 소진
            {
                Game g = CaDuo(ui);
                PlayerState p0 = g.Players[0];
                Card scheme = g.NewCard("54036");
                scheme.Zone = Zone.Play; scheme.Threat = 2;
                g.SideSchemes.Add(scheme);
                Card ally = CaPlay(g, p0, "01083");
                g.BeginRevealScope();
                g.OnAllyEnter(ally);
                Check(!ally.Exhausted, "큰변경2 미끄러운 지면 — 공개 중에는 아직 소진 안 됨");
                g.EndRevealScope();
                Check(ally.Exhausted, "큰변경2 미끄러운 지면 — 공개 종료 뒤 강제 소진");
            }

            // 노웨어 22021 — 공개 중 가디언 동료 플레이 반응 대기, 맥락(플레이 여부) 복원
            {
                Game g = CaDuo(ui);
                PlayerState p0 = g.Players[0];
                Card know = CaPlay(g, p0, "22021");
                Card ally = CaPlay(g, p0, "16012");   // 스타호크 [[Guardian]]
                g.AllyEnteringByPlay = true;
                g.AllyEnteringPlayedBy = p0;
                int hand0 = p0.Hand.Count;
                int prompts0 = ui.Prompts.Count;
                g.BeginRevealScope();
                g.OnAllyEnter(ally);
                Check(ui.Prompts.Count == prompts0 && !know.Exhausted && p0.Hand.Count == hand0,
                    "큰변경2 노웨어 — 공개 중 진입 반응 대기");
                g.AllyEnteringByPlay = false;   // 플러시 때 캡처한 맥락으로 복원돼야 한다
                g.EndRevealScope();
                Check(know.Exhausted && p0.Hand.Count == hand0 + 1,
                    "큰변경2 노웨어 — 공개 종료 뒤 소진해 플레이한 플레이어 1장 뽑음");
                g.AllyEnteringPlayedBy = null;
            }

            // 스파이더우먼 52033 — 공개 중 웹 워리어 동료 진입 반응 대기
            {
                Game g = CaDuo(ui);
                PlayerState p0 = g.Players[0];
                CaPlay(g, p0, "52033");
                Card ally = CaPlay(g, p0, "27010");   // 실크 [[Web-Warrior]]
                int villainBefore = g.Villain.Damage;
                int prompts0 = ui.Prompts.Count;
                g.BeginRevealScope();
                g.OnAllyEnter(ally);
                Check(ui.Prompts.Count == prompts0 && g.Villain.Damage == villainBefore,
                    "큰변경2 스파이더우먼 — 공개 중 진입 반응 대기");
                g.EndRevealScope();
                Check(g.Villain.Damage == villainBefore + 1,
                    "큰변경2 스파이더우먼 — 공개 종료 뒤 적에게 피해 1");
            }

            // 진입 상태는 연기하지 않음 — 돌이킬 수 없다(56124b) 소진 상태로 들어옴은 즉시
            {
                Game g = CaDuo(ui);
                PlayerState p0 = g.Players[0];
                // 메인 음모를 56124b로 교체해 진입 상태 훅만 본다
                Card main = g.NewCard("56124b");
                main.Zone = Zone.Play;
                g.MainScheme = main;
                Card ally = CaPlay(g, p0, "01083");
                g.BeginRevealScope();
                g.OnAllyEnter(ally);
                Check(ally.Exhausted, "큰변경2 진입 상태 — 소진 상태로 들어옴은 공개 중에도 즉시");
                g.EndRevealScope();
            }

            // 위칸 56030 — 손에서 플레이한 뒤만 탐색(놓기로는 발동하지 않음)
            {
                Game g = CaDuo(ui);
                PlayerState p0 = g.Players[0];
                Card ally = CaPlay(g, p0, "56030");
                int prompts0 = ui.Prompts.Count;
                g.AllyEnteringFromHand = false;
                g.OnAllyEnter(ally);
                Check(ui.Prompts.Count == prompts0,
                    "큰변경2 위칸 — 손패 플레이가 아니면 탐색 질문 없음");
                g.AllyEnteringFromHand = true;
                g.OnAllyEnter(ally);
                Check(ui.Prompts.Count > prompts0,
                    "큰변경2 위칸 — 손에서 플레이하면 탐색 질문 제시");
                g.AllyEnteringFromHand = false;
            }

            // 노웨어 재판 17022 — 공개 중 가디언 동료 플레이 반응 대기
            {
                Game g = CaDuo(ui);
                PlayerState p0 = g.Players[0];
                Card know = CaPlay(g, p0, "17022");
                Card ally = CaPlay(g, p0, "16012");   // 스타호크 [[Guardian]]
                int hand0 = p0.Hand.Count;
                int prompts0 = ui.Prompts.Count;
                g.BeginRevealScope();
                g.Wave3AfterAllyPlayed(ally);
                Check(ui.Prompts.Count == prompts0 && !know.Exhausted && p0.Hand.Count == hand0,
                    "큰변경2 노웨어 17022 — 공개 중 진입 반응 대기");
                g.EndRevealScope();
                Check(know.Exhausted && p0.Hand.Count == hand0 + 1,
                    "큰변경2 노웨어 17022 — 공개 종료 뒤 소진해 1장 뽑음");
            }

            // 극단적 조치 40184 — 강제 반응이라 공개 뒤에 간접 피해
            {
                Game g = CaDuo(ui);
                PlayerState p0 = g.Players[0];
                Card scheme = g.NewCard("40184");
                scheme.Zone = Zone.Play; scheme.Threat = 4;
                g.SideSchemes.Add(scheme);
                Card ally = CaPlay(g, p0, "01083");   // 모킹버드 인쇄 비용 3
                int dmg0 = p0.Identity.Damage + ally.Damage;
                g.BeginRevealScope();
                g.W72AfterCardEntersPlay(ally, p0);
                Check(p0.Identity.Damage + ally.Damage == dmg0,
                    "큰변경2 극단적 조치 — 공개 중에는 아직 간접 피해 없음");
                g.EndRevealScope();
                Check(p0.Identity.Damage + ally.Damage == dmg0 + 3,
                    "큰변경2 극단적 조치 — 공개 종료 뒤 인쇄 비용만큼 간접 피해",
                    (p0.Identity.Damage + ally.Damage).ToString());
            }

            // 데인저 룸 33021 — 일상 뮤턴트 반응도 공개 뒤에 탐색·장착
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "shadowcat", 61231);
                g.Form = Form.AlterEgo; g.Hand.Clear(); g.Minions.Clear();
                Card room = CaPlay(g, g.Active, "33021");
                Card training = g.NewCard("32043");   // 공격 훈련 [[훈련]]
                training.Zone = Zone.Deck;
                g.Deck.Insert(0, training);
                Card ally = CaPlay(g, g.Active, "32002");   // 섀도우캣 [[X-Men]]
                int prompts0 = ui.Prompts.Count;
                g.BeginRevealScope();
                g.OnAllyEnter(ally);
                Check(ui.Prompts.Count == prompts0 && !room.Exhausted && ally.Attachments.Count == 0,
                    "큰변경2 데인저 룸 — 공개 중 진입 반응 대기");
                g.EndRevealScope();
                Check(room.Exhausted && ally.Attachments.Contains(training),
                    "큰변경2 데인저 룸 — 공개 종료 뒤 소진해 훈련 장착");
            }

            // 공개 밖에서는 종전대로 즉시 해결(유토피아)
            {
                Game g = CaDuo(ui);
                PlayerState p0 = g.Players[0];
                Card utopia = CaPlay(g, p0, "33020");
                Card ally = CaPlay(g, p0, "32002");
                ally.Exhausted = true;
                g.OnAllyEnter(ally);
                Check(utopia.Exhausted && !ally.Exhausted,
                    "큰변경2 유토피아 — 공개 밖에서는 즉시 해결");
            }
        }

        private static void BigChange3PsionicIllusion20261225(StubUi ui)
        {
            Section("큰 변경 3 — 사이오닉 환영 선택 보정 제시·기본 공격 보정 순서 (2026-12-25)");
            ui.MultiChooser = null; ui.PayOverride = null; ui.Chooser = p => 0;

            // 선택 피해 보정 제시 — 환영으로 아군이 대상이어도 전사의 기술을 묻고, 쓰면 +1
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man", 61221);
                g.Form = Form.Hero; g.Hand.Clear(); g.Minions.Clear();
                I12Attach(g, g.Identity, "41028");
                Card skill = I12PutPlay(g, g.Active, "35016");   // 전사의 기술
                skill.Counters = 3;
                Card ally = I12PutPlay(g, g.Active, "04014");
                ally.MaxHp = 10;
                I12StackDeck(g, "01015");   // 정신 자원 — 육체 선언과 불일치
                ui.Prompts.Clear();
                ui.Chooser = p =>
                {
                    if (p.Title == "사이오닉 환영") return 0;
                    if (p.Title.Contains("공격 대상이 될 아군"))
                        return p.Options.FindIndex(o => o.Tag == ally);
                    if (p.Title.Contains("전사의 기술")) return 0;   // 사용한다
                    return Decline(p);
                };
                int dealt = g.StrikeAndRetaliate(g.Identity, g.Villain, 3, "기본 공격", false);
                Check(ui.Prompts.Any(p => p.Title.Contains("전사의 기술")),
                    "큰변경3 전사의 기술 — 아군 대상이어도 선택 보정 제시");
                Check(dealt == 4 && ally.Damage == 4 && skill.Counters == 2,
                    "큰변경3 전사의 기술 — 사용하면 아군 피해 +1·카운터 소모",
                    dealt + "/" + ally.Damage + "/" + skill.Counters);
            }

            // 선택 피해 보정 거절 — 제시되지만 거절하면 피해·카운터 그대로
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man", 61222);
                g.Form = Form.Hero; g.Hand.Clear(); g.Minions.Clear();
                I12Attach(g, g.Identity, "41028");
                Card skill = I12PutPlay(g, g.Active, "35016");
                skill.Counters = 3;
                Card ally = I12PutPlay(g, g.Active, "04014");
                ally.MaxHp = 10;
                I12StackDeck(g, "01015");
                ui.Prompts.Clear();
                ui.Chooser = p =>
                {
                    if (p.Title == "사이오닉 환영") return 0;
                    if (p.Title.Contains("공격 대상이 될 아군"))
                        return p.Options.FindIndex(o => o.Tag == ally);
                    return Decline(p);
                };
                int dealt = g.StrikeAndRetaliate(g.Identity, g.Villain, 3, "기본 공격", false);
                Check(ui.Prompts.Any(p => p.Title.Contains("전사의 기술")) &&
                      dealt == 3 && ally.Damage == 3 && skill.Counters == 3,
                    "큰변경3 전사의 기술 — 거절하면 피해·카운터 그대로",
                    dealt + "/" + ally.Damage + "/" + skill.Counters);
            }

            // 기본 공격 보정 순서 — 환영 강제 난입이 묵직한 일격 선택보다 먼저
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man", 61223);
                g.Form = Form.Hero; g.Hand.Clear(); g.Minions.Clear();
                I12Attach(g, g.Identity, "41028");
                Card weapon = I12Attach(g, g.Identity, "06009");   // 묠니르 [[무기]]
                Card meanSwing = I12GiveHand(g, g.Active, "35019");
                CaHand(g, g.Active, "01088");   // 비용 지불용 자원
                Card ally = I12PutPlay(g, g.Active, "04014");
                ally.MaxHp = 20;
                I12StackDeck(g, "01015");
                ui.Prompts.Clear();
                ui.Chooser = p =>
                {
                    if (p.Title == "사이오닉 환영") return 0;
                    if (p.Title.Contains("공격 대상이 될 아군"))
                        return p.Options.FindIndex(o => o.Tag == ally);
                    return Decline(p);   // 묵직한 일격은 거절(대상이 아군인 것을 알고)
                };
                g.HeroAttackTarget(g.Villain);
                int illIdx = ui.Prompts.FindIndex(p => p.Title == "사이오닉 환영");
                int meanIdx = ui.Prompts.FindIndex(p => p.Title.Contains("묵직한 일격"));
                Check(illIdx >= 0 && meanIdx > illIdx,
                    "큰변경3 기본 공격 순서 — 환영 해결 뒤에 묵직한 일격 제시",
                    "ill=" + illIdx + " mean=" + meanIdx);
                Check(g.Hand.Contains(meanSwing) && !weapon.Exhausted && ally.Damage == g.HeroAtk,
                    "큰변경3 기본 공격 순서 — 거절한 묵직한 일격은 손에 남고 무기 미소진·기본 피해만",
                    ally.Damage + "/" + g.HeroAtk);
                Check(g.Villain.Damage == 0 && g.LastStrikeRedirectedTo == ally,
                    "큰변경3 기본 공격 순서 — 대상 교체 기록 유지·빌런 무피해");
            }

            // 기본 공격에서 환영 자원 일치 — 보정은 종전대로 제시·적용, 환영 재해결 없음
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man", 61224);
                g.Form = Form.Hero; g.Hand.Clear(); g.Minions.Clear();
                Card ill = I12Attach(g, g.Identity, "41028");
                I12Attach(g, g.Identity, "06009");
                I12GiveHand(g, g.Active, "35019");
                CaHand(g, g.Active, "01088");
                I12StackDeck(g, "01013");   // 육체 자원 — 선언과 일치
                ui.Prompts.Clear();
                ui.Chooser = p =>
                {
                    if (p.Title == "사이오닉 환영") return 0;
                    if (p.Title.Contains("묵직한 일격")) return 0;   // 사용한다
                    return Decline(p);
                };
                int atk = g.HeroAtk;
                g.HeroAttackTarget(g.Villain);
                Check(ui.Prompts.Count(p => p.Title == "사이오닉 환영") == 1,
                    "큰변경3 환영 일치 — 기본 공격에서 환영은 한 번만 해결(재해결 없음)",
                    ui.Prompts.Count(p => p.Title == "사이오닉 환영").ToString());
                Check(g.Villain.Damage == atk + 3 && g.Identity.Attachments.Contains(ill),
                    "큰변경3 환영 일치 — 묵직한 일격 +3 적용·환영 유지",
                    g.Villain.Damage + "/" + (atk + 3));
            }
        }
    }
}
