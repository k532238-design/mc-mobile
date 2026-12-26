using System;
using System.Collections.Generic;
using System.Linq;

namespace MarvelChampionsPC.Engine
{
    /// <summary>
    /// v3.15.12 — Wave 4A(`21` 매드 타이탄의 그림자) 전수조사(`build/V31511_AUDIT_WAVE4A_MTS.md`)
    /// C1~C30 · D1~D2 반영분 가운데 시나리오 규칙 도우미를 모았다. 카드 효과는
    /// `Cards/Handlers/Wave4MtsBoostHandlers.cs`(★부스트 25장)와 기존 `Wave4Mts*Handlers.cs` 가 맡는다.
    /// </summary>
    public sealed partial class Game
    {
        // ══════════════════════════════════════════════════════ C1 — ★부스트 디스패처

        /// <summary>
        /// v3.15.12 — MTS ★부스트 효과 디스패처.
        /// `ResolveBoostEffects` 에 `mts` 갈래가 없어 이 팩 ★부스트 25장이 아이콘만 더하고 문장은
        /// 실행되지 않았다(`V31511_AUDIT_WAVE4A_MTS.md` C1). 카드 등록 시스템으로 배선한다.
        /// </summary>
        public bool ResolveMtsBoost(Card boost, bool attackDealtDamage)
        {
            if (boost == null || boost.Def == null) return false;
            return Cards.CardSystem.TryBoost(this, boost, attackDealtDamage, "mts");
        }

        /// <summary>
        /// v3.15.12 — C3: 빌런 위에 쌓인 **뒷면 부스트 카드**를 이번 활성화의 부스트로 쓴다.
        /// `Card.FacedownBoosts` 는 지금까지 쓰기만 하고 읽는 곳이 없어 타노스·소울 스톤·헬라의 왕관·
        /// "나는 불가피하다"가 모두 로그로만 끝났다. `DrawBoostCards` 가 시작할 때 이 목록을
        /// 부스트 카드 더미로 옮긴다(부스트 아이콘 합산·★해결·버리기가 모두 정상 경로를 탄다).
        /// </summary>
        public int MtsTakeFacedownBoosts(List<Card> into)
        {
            if (Villain == null || Villain.FacedownBoosts.Count == 0 || into == null) return 0;
            int n = 0;
            foreach (Card c in Villain.FacedownBoosts.Where(IsFacedownBoostCard).ToList())
            {
                Villain.FacedownBoosts.Remove(c);
                c.FaceDown = false;
                c.Zone = Zone.EncounterDeck;
                into.Add(c);
                n++;
            }
            if (n > 0) Say($"빌런에게 놓여 있던 뒷면 부스트 카드 {n}장을 부스트로 공개합니다.");
            return n;
        }

        /// <summary>v3.15.12 — 뒷면 부스트 카드 1장을 빌런에게 준다(타노스·소울 스톤·헬라의 왕관·21122 공용).</summary>
        public bool MtsGiveFacedownBoost(string reason)
        {
            if (Villain == null) return false;
            if (W113TryPublicSupportReplace(Villain)) return true;   // Wave 11 중앙 검수 — 대중의 지지(60163b) 대체
            Card c = TopEncounter();
            if (c == null) { NoticeNoEncounterDeck(); return false; }
            c.Zone = Zone.SetAside;
            c.FaceDown = true;
            Villain.FacedownBoosts.Add(c);
            Say($"{reason}: {Villain.Name}에게 뒷면 부스트 카드 1장 (앞 뒷면 부스트 {Villain.FacedownBoosts.Count}장)");
            return true;
        }

        /// <summary>
        /// v3.15.12 — C16: 부가 음모의 **인당 기본 위협**.
        /// 카드 이미지로 확인된 9장은 인쇄가 `N[per_hero]` 인데 엔진은 `BaseThreat` 를 고정값으로 놓았다
        /// (2인전에서 절반). 데이터에는 인당 표기 플래그가 없어 이 표로 가른다.
        /// </summary>
        public static int MtsSideSchemeBasePerHero(string code)
        {
            switch (code)
            {
                case "21028": return 2;   // 원자로 용융
                case "21068": return 2;   // 진리의 보편 교회
                case "21087": return 2;   // 블랙 오더
                case "21091": return 2;   // 상륙정
                case "21124": return 2;   // 타이탄의 왕좌
                case "21128": return 2;   // 공물
                case "21159": return 2;   // 부자연스러운 폭풍
                case "21186a": return 3;  // 노른 스톤 찾기
                case "21189a": return 3;  // 던전을 열어라
                default: return 0;
            }
        }

        /// <summary>v3.15.12 — 부가 음모의 시작 위협(인당 기본 위협 + Hinder X×인원).</summary>
        public int MtsSideSchemeStartThreat(Card c)
        {
            if (c == null || c.Def == null) return 0;
            int per = MtsSideSchemeBasePerHero(c.Def.Code);
            int t = per > 0 ? per * PlayerCount : c.Def.BaseThreat;
            // 코어 검수 B — 01107 등 '공개될 때: 추가 위협 1[per_hero]'는 시작 위협이 아니다.
            // PutSideScheme 이 PlaceThreat 로 분리해 놓으므로 여기서 합산하지 않는다
            // (이 함수는 뒤집기 등 시작 위협 초기화 전용이라 공개 효과도 붙지 않는다).
            return t + SideSchemeHinderThreat(c);
        }

        // ══════════════════════════════════════════════════════ 활성화 · 페이즈 훅

        /// <summary>v3.15.12 — 이번 활성화(공격)에서 아군 동료가 격파되었는가(21109·21123·21149 판정).</summary>
        public bool MtsAllyDefeatedThisActivation;
        public bool MtsInEnemyAttackStrike;   // 구간20 P3

        /// <summary>웨이브4 재검사 C — 이번 활성화에 격발된 스톤의 지배자(21119) 장수.
        /// 2장이 붙어 있으면 각각 격발해 스톤을 2장 놓고, 활성화 끝에 둘 다 버린다.</summary>
        public int MtsMasterTriggeredCount;

        /// <summary>웨이브4 재검사 C — 건틀렛 강제 반응을 부스트 ★ 해결 뒤로 미루는 중인가.
        /// AttackPlayer 안의 즉시 해결을 막고, 활성화 경로가 부스트 해결 뒤에 직접 부른다.</summary>
        public bool MtsDeferGauntlet;

        /// <summary>웨이브4 재검사 C — 죽음의 화신(21120) 공격이 관통을 얻은 상태인가.</summary>
        public bool MtsAvatarPiercingAttack;

        /// <summary>v3.15.12 — C6: 스톤의 지배자(21119) — 타노스가 활성화할 때 스톤 덱 맨 위를 놓는다.
        /// 웨이브4 재검사 C — activationKind(0=형태 기준·1=공격·2=암약)로 기절/혼란 취소를 가른다.</summary>
        public void MtsBeforeThanosActivation(int activationKind = 0)
        {
            if (!IsMts || Villain == null || Villain.Def == null) return;
            if (Villain.Def.Code != "21111" && Villain.Def.Code != "21112" && Villain.Def.Code != "21113") return;
            int masters = Villain.Attachments.Count(a => a.Def != null && a.Def.Code == "21119");
            if (masters == 0) return;
            bool cancelled = activationKind == 1 ? Villain.Stunned
                : activationKind == 2 ? Villain.Confused
                : (Form == Form.Hero && Villain.Stunned) || (Form != Form.Hero && Villain.Confused);
            if (cancelled) return;
            MtsMasterTriggeredCount = masters;
            for (int i = 0; i < masters; i++)
            {
                Say("스톤의 지배자: 타노스가 활성화할 때 [[인피니티 스톤]] 덱 맨 위 카드를 플레이 영역에 놓습니다.");
                MtsDrawStone("스톤의 지배자");
            }
        }

        /// <summary>v3.15.12 — C6: 활성화가 끝나면 스톤의 지배자를 버린다.
        /// 웨이브4 재검사 C — 격발된 장수만큼만 버린다(활성화 중 새로 붙은 사본은 남는다).</summary>
        public void MtsAfterVillainActivationEnd()
        {
            if (!IsMts || Villain == null || GameEnded) return;
            int n = MtsMasterTriggeredCount;
            MtsMasterTriggeredCount = 0;
            for (int i = 0; i < n; i++)
            {
                Card master = Villain.Attachments.FirstOrDefault(a => a.Def != null && a.Def.Code == "21119");
                if (master == null) return;
                Say("스톤의 지배자: 이 활성화가 끝나 이 카드를 버립니다.");
                DiscardFromPlay(master, "스톤의 지배자");
            }
        }

        /// <summary>
        /// v3.15.12 — C11: 방어 프로토콜(21184b)의 충돌 카운터.
        /// 플레이어 단계가 끝날 때 1개를 놓고, 2개가 되면 각 플레이어가 시스템 충격(21185)을 손에 넣은 뒤
        /// 이 카드를 게임에서 제거한다. (전에는 안내문만 출력했다.)
        /// </summary>
        public void MtsPlayerPhaseEndCrashCounters()
        {
            if (!IsMts || GameEnded) return;
            Card prot = SideSchemes.FirstOrDefault(s => s.Def != null && s.Def.Code == "21184b");
            if (prot == null || IsTextBlanked(prot)) return;   // 구간21 재검수
            prot.Counters++;
            Say($"방어 프로토콜: 플레이어 단계 종료 → 충돌 카운터 +1 (총 {prot.Counters})");
            Ui.Animate(AnimKind.Flash, prot.Uid, null);
            if (prot.Counters < 2) return;
            Say("방어 프로토콜: 충돌 카운터 2개 → 각 플레이어가 시스템 충격 의무 카드를 손에 넣습니다.");
            foreach (PlayerState p in PlayersInPlayerOrder())
            {
                if (GameEnded) break;
                if (p.Defeated) continue;
                using (As(p))
                {
                    Card ob = NewCard("21185");
                    ResetCard(ob);
                    ob.Zone = Zone.Hand;
                    EnterHand(Active, ob);
                    Say($"{p.Label}: 시스템 충격을 손에 넣습니다.");
                }
            }
            SideSchemes.Remove(prot);
            ResetCard(prot);
            prot.Zone = Zone.Removed;
            Say("방어 프로토콜을 게임에서 제거합니다.");
            Ui.Refresh();
        }

        /// <summary>
        /// v3.15.12 — C5: 부자연스러운 폭풍(21159) — "히어로와 동료는 **플레이어 카드 효과로** 준비될 수 없다".
        /// 자연 준비(라운드 종료)는 막지 않는다. 플레이어 카드가 준비시키는 경로(`TryReady`)만 막는다.
        /// </summary>
        public bool MtsBlocksPlayerReady(Card c, bool silent = false)
        {
            if (c == null || c.Def == null) return false;   // 구간21 재검수 — 모듈러로 다른 시나리오에 넣어도 적용
            // 구간21 E2 — 21159는 부가 음모라 SideSchemes에 있다(AllPlay만 보면 못 찾는다).
            Card storm = SideSchemes.FirstOrDefault(x => x != null && x.Def != null && x.Def.Code == "21159")
                ?? MtsFindInPlay("21159");
            if (storm == null || IsTextBlanked(storm)) return false;
            // 웨이브4 재검사 D — "히어로와 동료"는 모든 플레이어의 히어로다
            // (전에는 활성 플레이어의 아이덴티티만 막았다).
            // 원문 "Heroes and allies" — 일상 형태 아이덴티티는 히어로가 아니라 막지 않는다.
            bool isHero = Players.Any(p => p.Identity == c && p.Form == Form.Hero);
            if (!isHero && c.Def.Kind != CardType.Ally) return false;
            if (!silent) Say("부자연스러운 폭풍: 플레이어 카드 효과로는 준비될 수 없습니다.");
            return true;
        }

        /// <summary>
        /// v3.15.12 — 오딘(21139a 포로 / 21139b 왕)이 플레이 영역을 떠날 때의 처리.
        /// 포로 면은 "오딘이 플레이 영역을 떠나면 패배", 왕 면은 "게임에서 제거". 처리했으면 true.
        /// </summary>
        public bool MtsOdinLeavesPlay(Card c, bool defeated)
        {
            if (!IsMts || c == null || c.Def == null) return false;
            if (c.Def.Code != "21139a" && c.Def.Code != "21139b") return false;
            if (c != MtsOdin) return false;
            bool captive = c.Def.Code == "21139a";
            MtsOdin = null;
            // 웨이브4 재검사 D — 조종자가 활성 플레이어가 아니어도 영역에서 빼고,
            // 붙어 있던 장착물은 버린다.
            foreach (PlayerState p in Players) p.Play.Remove(c);
            foreach (Card a in c.Attachments.ToList()) DiscardFromPlay(a, "오딘");
            ResetCard(c);
            c.Zone = Zone.Removed;
            Say($"오딘이 플레이 영역을 떠났습니다. ({(defeated ? "격파" : "버림")}) → 게임에서 제거합니다.");
            if (captive)
            {
                Lose("오딘을 잃었습니다.");
                return true;
            }
            Ui.Refresh();
            return true;
        }

        /// <summary>
        /// 웨이브4 재검사 D — 코스모(21180b) 강제 난입: 플레이 영역을 떠날 때
        /// 게임에서 제거한다(전에는 버린 더미로 갔다). 처리했으면 true.
        /// </summary>
        public bool MtsCosmoLeavesPlay(Card c)
        {
            if (c == null || c.Def == null || c.Def.Code != "21180b") return false;
            foreach (PlayerState p in Players) p.Play.Remove(c);
            foreach (Card a in c.Attachments.ToList()) DiscardFromPlay(a, "코스모");
            ResetCard(c);
            c.Zone = Zone.Removed;
            Say("코스모가 플레이 영역을 떠나 게임에서 제거됩니다.");
            Ui.Refresh();
            return true;
        }

        // ══════════════════════════════════════════════════════ 조우 카드 검색 보조

        /// <summary>v3.15.12 — C25: 조우 덱 **과 버린 더미**에서 조건에 맞는 카드를 찾아 낸다.</summary>
        public Card MtsDigEncounterOrDiscard(Func<Card, bool> match, string reason)
        {
            Card found = MtsDigEncounter(match, reason + " (조우 덱)");
            if (found != null) return found;
            Card d = EncounterDiscard.FirstOrDefault(x => x != null && x.Def != null && match(x));
            if (d != null) { EncounterDiscard.Remove(d); Say($"{reason}: 버린 카드 더미에서 {Josa.QEul(d.Name)} 찾습니다."); }
            return d;
        }

        /// <summary>
        /// v3.15.12 — C13: 플레이어의 덱 맨 위에서 조건에 맞는 카드가 나올 때까지 버리고 그 카드를 돌려준다.
        /// (전사한 전사 21153 이 조우 덱을 뒤져 항상 실패하던 것을 고친다.)
        /// </summary>
        public Card MtsPlayerDeckDig(Func<Card, bool> match, string reason, int limit = 120)
        {
            // 웨이브4 재검사 D — 덱이 바닥나면 버린 더미 재섞기 + 뒷면 조우 카드까지
            // 공용 경로(TopDiscardCandidate)로 처리한다. 찾을 카드가 덱+버린 더미에
            // 아예 없으면 덱만 버리고 멈춘다(재섞기 반복 방지).
            // 구간21 재검수 — 덱 버리기 판정: 지금 덱에서만 찾는다.
            //   시작 시 비면 재섞기+뒷면 조우 카드만 받고 종료, 도중 비면 멈추고 재섞는다.
            if (Deck.Count == 0) { RefillPlayerDeckIfEmpty(); return null; }
            for (int i = 0; i < limit && !GameEnded && Deck.Count > 0; i++)
            {
                Card c = TopDiscardCandidate();
                if (c == null) break;
                Say($"{reason}: {c.Name}");
                if (match(c)) { RemoveCardFromAllZones(c); return c; } // 봇 전 조합 — 버리기 훅이 다른 보관소로 옮겼을 수 있다
            }
            if (Deck.Count == 0) RefillPlayerDeckIfEmpty();
            return null;
        }

        /// <summary>v3.15.12 — C12: 노른 스톤(21187a·21187b) 보유 여부(영속 — 플레이 영역).</summary>
        internal bool MtsHasNornStone()
        {
            return Play.Any(c => c != null && c.Def != null &&
                                 (c.Def.Code == "21187a" || c.Def.Code == "21187b") && !IsTextBlanked(c));
        }
    }
}
