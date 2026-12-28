using System;
using System.Collections.Generic;
using System.Linq;
using MarvelChampionsPC.Engine.Cards;

namespace MarvelChampionsPC.Engine
{
    /// <summary>
    /// v2.7 — 갤럭시의 수배자들 시나리오 5종(드랭 · 컬렉터1 · 컬렉터2 · 네뷸라 · 로난)의 준비와 진행 규칙.
    /// 원작 룰북(mc16)의 SETUP·VICTORY 지시를 그대로 옮겼다. 캠페인 전용 카드/기록은 GmwCampaign.cs.
    /// </summary>
    public sealed partial class Game
    {
        /// <summary>GMW 시나리오 5종 준비 — RunScenarioSetup 에서 한 번 부른다.</summary>
        private void RunGmwScenarioSetup()
        {
            if (!IsGmw || Scenario == null) return;
            switch (Scenario.Key)
            {
                case "drang": SetupGmwDrang(); break;
                case "collector1": SetupGmwCollector1(); break;
                case "collector2": SetupGmwCollector2(); break;
                case "nebula": SetupGmwNebula(); break;
                case "ronan": SetupGmwRonan(); break;
            }
            GmwApplyVillainEntryStatus(Villain);
            GmwCampaignSetup();
            Ui.Refresh();
        }

        // ══════════════════════════════════════════════════════ 환경 · 공용

        private Card GmwPutEnvironment(string code, string note)
        {
            Card c = NewCard(code);
            c.Zone = Zone.Play;
            Play.Add(c);
            Say($"{note}: 환경 카드 {Josa.QIga(c.Name)} 플레이에 들어옵니다.");
            Ui.Animate(AnimKind.Banner, null, c.Name + "!");
            return c;
        }

        /// <summary>조우 덱(없으면 버린 더미)에서 카드를 꺼낸다(없으면 null).</summary>
        private Card GmwTakeFromEncounter(string code)
        {
            Card c = EncounterDeck.FirstOrDefault(x => x.Def.Code == code);
            if (c != null) { EncounterDeck.Remove(c); return c; }
            c = EncounterDiscard.FirstOrDefault(x => x.Def.Code == code);
            if (c != null) { EncounterDiscard.Remove(c); return c; }
            c = SetAside.FirstOrDefault(x => x.Def.Code == code);
            if (c != null) { SetAside.Remove(c); return c; }
            return null;
        }

        /// <summary>빌런(없으면 첫 플레이어)에게 장착 카드를 붙인다.</summary>
        private Card GmwAttachToVillain(string code, string note)
        {
            Card c = GmwTakeFromEncounter(code) ?? (CardDatabase.All.ContainsKey(code) ? NewCard(code) : null);
            if (c == null) return null;
            c.Zone = Zone.Play;
            InitEntryCounters(c);
            c.Host = Villain;
            if (Villain != null) Villain.Attachments.Add(c);
            Say($"{note}: {Josa.QEul(c.Name)} {(Villain != null ? Villain.Name : "빌런")}에게 장착합니다.");
            return c;
        }

        /// <summary>드랭의 창(16064)이 플레이에 있는가 — 확고(기절·혼란 불가).</summary>
        public bool GmwDrangWindowInPlay =>
            Villain != null && Villain.Attachments.Any(a => a.Def.Code == "16064");

        /// <summary>빌런이 암약한 뒤 — 드랭 (I)·(II)이면 바둔 함선 충전.</summary>
        public void GmwAfterVillainSchemed()
        {
            if (!IsGmw || Villain == null) return;
            if (GmwScenarioKey == "drang" &&
                (Villain.Def.Code == "16058" || Villain.Def.Code == "16059"))
                GmwChargeUp("드랭이 암약한 뒤");
        }

        /// <summary>
        /// v3.15.11 — 드랭 (III): '드랭이 **활성화한 뒤**'이므로 암약·공격 둘 다에서 충전한다.
        /// (전에는 `GmwAfterVillainSchemed` 에 16060 이 묶여 있어 공격할 때는 포격 카운터가 쌓이지 않았다.)
        /// </summary>
        public void GmwAfterVillainActivated()
        {
            if (!IsGmw || Villain == null) return;
            if (GmwScenarioKey == "drang" && Villain.Def.Code == "16060")
                GmwChargeUp("드랭 (III)이 활성화한 뒤");
        }

        /// <summary>하수인이 활성화한 뒤 — 바둔 공병이면 충전.</summary>
        public void GmwAfterMinionActivates(Card minion)
        {
            if (!IsGmw || minion == null) return;
            if (minion.Def.Code == "16065" && !IsTextBlanked(minion)) GmwChargeUp("바둔 공병 활성화"); // 구간15 재검수 — 본문 무효면 강제 반응 없음
        }

        // ══════════════════════════════════════════════════════ 1. 바둔 형제단

        private void SetupGmwDrang()
        {
            GmwPutEnvironment("16063", "지구 침공 (1A)");
            GmwPlaceMilano("지구 침공 (1A)");
            Say("바둔 형제단: 바둔 함선과 밀라노를 플레이에 놓습니다.");
        }

        // ══════════════════════════════════════════════════════ 2. 박물관 잠입

        private void SetupGmwCollector1()
        {
            Collection.Clear();
            // v3.11 — 컬렉터 1의 1A에는 밀라노가 없다(조우 덱: Infiltrate the Museum·Galactic Artifacts·
            //  Menagerie Medley·Standard). 예전에는 원작에 없는 밀라노를 첫 플레이어에게 지급했다.
            // 각 플레이어의 덱 맨 위 카드를 앞면으로 수집품에 넣는다.
            foreach (PlayerState p in PlayersInPlayerOrder())
            {
                if (p.Defeated || p.Deck.Count == 0) continue;
                Card top = p.Deck[0];
                p.Deck.RemoveAt(0);
                using (As(p))
                {
                    Say($"{p.Label}의 덱 맨 위 카드를 수집품에 넣습니다.");
                    GmwPutIntoCollection(top);
                }
            }
            Say($"수집품: {Collection.Count}장 / {5 * PlayerCount}장에서 패배");
        }

        // ══════════════════════════════════════════════════════ 3. 박물관 탈출

        private void SetupGmwCollector2()
        {
            GmwPutEnvironment("16085a", "사라진 밀라노 (1A)");
            // 구간15 근사 — 셋업 키워드로 먼저 플레이에 놓인 밀라노도 따로 빼 둔다.
            // 2A에서 그 인스턴스를 그대로 첫 번째 플레이어 조종 아래 놓는다.
            Card milanoInPlay = GmwMilano;
            if (milanoInPlay != null)
            {
                foreach (PlayerState p in Players) p.Play.Remove(milanoInPlay);
                milanoInPlay.Zone = Zone.SetAside;
                if (!SetAside.Contains(milanoInPlay)) SetAside.Add(milanoInPlay);
            }
            // 함선 지휘 모듈 조우 세트는 따로 빼 둔다(밀라노·무법 함선·포격·사각·선체 파손·동력 흡수·특급 배송).
            var ship = new[] { "16142", "16143", "16144", "16145", "16146", "16147", "16148" };
            int moved = 0;
            foreach (string code in ship)
            {
                foreach (Card c in EncounterDeck.Where(x => x.Def.Code == code).ToList())
                {
                    EncounterDeck.Remove(c);
                    c.Zone = Zone.SetAside;
                    SetAside.Add(c);
                    moved++;
                }
            }
            // 구간15 근사 — 밀라노는 함선 지휘 모듈 entries에 없어 조우 덱에 들어가지 않는다.
            // 따로 빼 둔 인스턴스가 없으면 만들어 따로 빼 두고, 2A에서 그 카드를 그대로 놓는다.
            if (!SetAside.Any(c => c.Def != null && c.Def.Code == "16142"))
            {
                Card milano = NewCard("16142");
                milano.Zone = Zone.SetAside;
                SetAside.Add(milano);
            }
            Say($"함선 지휘 조우 세트 {moved}장을 따로 빼 둡니다.");
        }

        /// <summary>3A — 따로 빼 둔 함선 지휘 카드를 조우 덱에 섞는다.</summary>
        private void GmwShuffleShipCommandBack()
        {
            var ship = new[] { "16143", "16144", "16145", "16146", "16147", "16148" };
            int n = 0;
            foreach (Card c in SetAside.Where(x => ship.Contains(x.Def.Code)).ToList())
            {
                SetAside.Remove(c);
                c.Zone = Zone.EncounterDeck;
                EncounterDeck.Add(c);
                n++;
            }
            if (n > 0)
            {
                Shuffle(EncounterDeck);
                Say($"따로 빼 둔 함선 지휘 카드 {n}장을 조우 덱에 섞습니다.");
            }
        }

        // ══════════════════════════════════════════════════════ 4. 네뷸라

        private void SetupGmwNebula()
        {
            GmwPutEnvironment("16093", "회피의 기술 (1A)");
            GmwPlaceMilano("회피의 기술 (1A)");
            Card stone = GmwTakeFromEncounter("16149");
            if (stone == null && CardDatabase.All.ContainsKey("16149")) stone = NewCard("16149");
            if (stone != null && Villain != null)
            {
                stone.Zone = Zone.Play;
                stone.Host = Villain;
                Villain.Attachments.Add(stone);
                Say("파워 스톤을 네뷸라에게 장착합니다.");
            }
            // 조우 덱 맨 위 2[per_hero]장을 버리고, 버린 [[테크닉]] 장착을 네뷸라에게 장착한다.
            int count = 2 * PlayerCount;
            var techs = new List<Card>();
            for (int i = 0; i < count; i++)
            {
                Card c = TopEncounter();
                if (c == null) break;
                Say($"조우 덱 맨 위 카드: {c.Name}");
                if (c.Def.Kind == CardType.Attachment && GmwIsTechnique(c.Def.Code))
                {
                    techs.Add(c);
                }
                else
                {
                    ToEncounterDiscard(c);
                }
            }
            foreach (Card t in techs)
            {
                if (Villain == null) break;
                t.Zone = Zone.Play;
                InitEntryCounters(t);
                t.Host = Villain;
                Villain.Attachments.Add(t);
                Say($"[[테크닉]] {Josa.QEul(t.Name)} 네뷸라에게 장착합니다.");
            }
        }

        // ══════════════════════════════════════════════════════ 5. 로난

        private void SetupGmwRonan()
        {
            GmwPutEnvironment("16108", "요격 임박 (1A)");
            GmwPlaceMilano("요격 임박 (1A)");
            GmwAttachToVillain("16109", "요격 임박 (1A)");
            GmwApplyVillainEntryStatus(Villain);
            // 파워 스톤은 첫 번째 플레이어에게 장착한다.
            Card stone = GmwTakeFromEncounter("16149");
            if (stone == null && CardDatabase.All.ContainsKey("16149")) stone = NewCard("16149");
            PlayerState first = Players.Count > 0 ? Players[Math.Max(0, Math.Min(Players.Count - 1, FirstPlayerIndex))] : Active;
            if (stone != null && first != null && first.Identity != null)
            {
                stone.Zone = Zone.Play;
                stone.Host = first.Identity;
                first.Identity.Attachments.Add(stone);
                Say($"파워 스톤을 {first.Label}({first.IdentityName})에게 장착합니다.");
                using (As(first)) RecalcIdentity();
            }
        }

        // ══════════════════════════════════════════════════════ 빌런 '공개될 때'

        private string _gmwVillainRevealUid;

        /// <summary>OnVillainRevealed 끝에서 부른다 — GMW 빌런 단계별 공개 효과.</summary>
        public void GmwOnVillainRevealed(Card villain, List<string> extras)
        {
            if (!IsGmw || villain == null) return;
            // 웨이브3 재검사 — 전문가 셋업은 OnVillainRevealed 를 플레이어마다 부른다.
            //  같은 빌런 카드의 '공개될 때'는 한 번만 해결한다(컬렉터 II가 두 번 터지는 것 방지).
            if (_gmwVillainRevealUid == villain.Uid) return;
            _gmwVillainRevealUid = villain.Uid;
            switch (villain.Def.Code)
            {
                case "16059":   // 드랭 (II)
                    {
                        if (GmwDrangWindowInPlay)
                        {
                            // 웨이브3 재검사 — "give Drang 1 facedown boost card": 버리지 않고
                            //  다음 활성화의 부스트로 쓴다(DrawBoostCards 가 FacedownBoosts 를 가져간다).
                            Card b = TopEncounter();
                            if (b != null)
                            {
                                b.Zone = Zone.SetAside;
                                b.FaceDown = true;
                                Villain.FacedownBoosts.Add(b);
                                Say("드랭 (II): 드랭에게 뒷면 부스트 카드 1장");
                            }
                        }
                        else
                        {
                            Card window = GmwTakeFromEncounter("16064");
                            if (window != null)
                            {
                                window.Zone = Zone.Play;
                                window.Host = Villain;
                                Villain.Attachments.Add(window);
                                Say("드랭의 창을 찾아 공개하고 드랭에게 장착합니다. (조우 덱을 섞습니다)");
                                // 드랭의 창은 공개 창에 같이 보여주지 않는다 — 빌런 카드만(2026-12-27).
                            }
                            Shuffle(EncounterDeck);
                        }
                        break;
                    }
                case "16060":   // 드랭 (III) — v3.11: 조우 덱 위 4[per_hero]장을 버리고, 버린 하수인을
                    {
                        //  하수인이 가장 적은 플레이어와 교전 상태로 놓는다.
                        int n = 4 * PlayerCount;
                        // 웨이브3 재검사 — "Each time a minion is discarded this way, put it into play":
                        //  전부 버린 뒤 몰아서 놓지 않고, 버릴 때마다 그 자리에서 놓는다(교전 효과 순서).
                        for (int i = 0; i < n; i++)
                        {
                            if (GameEnded) break;
                            Card c = TopEncounter();
                            if (c == null) break;
                            Say($"드랭 (III): 조우 덱 맨 위 {Josa.QEul(c.Name)} 버립니다.");
                            if (c.Def.Kind != CardType.Minion) { ToEncounterDiscard(c); continue; }
                            var living = LivingPlayersFromFirst();
                            int minEngaged = living.Count > 0 ? living.Min(p => Minions.Count(x => x.EngagedWith == p)) : 0;
                            var tied = living.Where(p => Minions.Count(x => x.EngagedWith == p) == minEngaged).ToList();
                            PlayerState fewest = tied.FirstOrDefault();
                            if (tied.Count > 1)
                            {
                                // 동률이면 첫 번째 플레이어가 교전 상대를 정한다.
                                var tp = new ChoicePrompt
                                {
                                    Title = "드랭 (III)",
                                    Message = $"{Josa.QEul(c.Name)} 누구와 교전 상태로 놓을까요? (교전 중인 하수인이 가장 적은 플레이어)",
                                    PreviewCode = "16060",
                                    Cancelable = false
                                };
                                foreach (PlayerState p in tied) tp.Add(p.Label, p);
                                int pick = Choose(tp);
                                if (pick >= 0 && pick < tied.Count) fewest = tied[pick];
                            }
                            Say($"드랭 (III): 버린 하수인 {Josa.QEul(c.Name)} {Josa.Wa(fewest?.Label ?? "첫 번째 플레이어")} 교전 상태로 놓습니다.");
                            using (As(fewest ?? FirstPlayer)) PutMinion(c, false);   // v3.15.8 — 버린 하수인을 놓는다
                        }
                        break;
                    }
                case "16071":   // 컬렉터 (II) — v3.15.11: 각 플레이어가 '덱 맨 위를 수집품에' 또는 '피해 3'을 고른다.
                    // 웨이브3 재검사 — 원문 "In player order": 선 플레이어부터.
                    foreach (PlayerState p in LivingPlayersFromFirst())
                    {
                        if (p.Defeated || GameEnded) continue;   // 구간15 P8
                        using (As(p))
                        {
                            bool canDeck = p.Deck.Count > 0 || p.Discard.Count > 0;   // 구간15 P7
                            var cp = new ChoicePrompt
                            {
                                Title = "컬렉터 (II)",
                                Message = "덱 맨 위 카드를 앞면으로 수집품에 넣거나, 피해 3점을 받습니다.",
                                PreviewCode = "16071",
                                Cancelable = false
                            };
                            cp.Add("덱 맨 위 카드를 수집품에 넣는다", "deck", null, canDeck);
                            cp.Add("피해 3점을 받는다", "damage");
                            int cpick = Choose(cp);
                            if (cpick < 0)
                            {
                                cpick = 0;
                                for (int i = 0; i < cp.Options.Count; i++) if (cp.Options[i].Enabled) { cpick = i; break; }
                            }
                            if (cpick == 0 && canDeck)
                            {
                                if (p.Deck.Count == 0) RefillPlayerDeckIfEmpty();   // 구간15 P7
                                if (p.Deck.Count == 0) { DealDamage(p.Identity, 3, false, "컬렉터 (II)"); continue; }
                                Card top = p.Deck[0];
                                p.Deck.RemoveAt(0);
                                GmwPutIntoCollection(top);
                            }
                            else if (p.Identity != null) DealDamage(p.Identity, 3, false, "컬렉터 (II)");
                        }
                    }
                    break;
                case "16072":   // 컬렉터 (III)
                    foreach (PlayerState p in PlayersInPlayerOrder())
                    {
                        if (p.Defeated || GameEnded) continue;   // 구간15 P8
                        using (As(p))
                        {
                            if (p.Deck.Count == 0) RefillPlayerDeckIfEmpty();   // 구간15 P7
                            if (p.Deck.Count == 0) continue;
                            Card top = p.Deck[0];
                            p.Deck.RemoveAt(0);
                            GmwPutIntoCollection(top);
                        }
                    }
                    if (Collection.Count > 0) PlaceThreat(MainScheme, Collection.Count, "컬렉터 (III)");
                    break;
                case "16104":   // 로난 (II) — '전력 차단' 탐색·공개
                    GmwRonanSearchSideScheme("16111", "로난 (II) 공개", extras);
                    break;
                case "16105":   // 로난 (III) — '우월한 전술' 탐색·공개
                    GmwRonanSearchSideScheme("16113", "로난 (III) 공개", extras);
                    break;
            }
        }

        /// <summary>
        /// 시나리오 구성 전수조사 구간4 — 로난 (II)/(III) 탐색은 조우 덱과
        /// 조우 버린 더미만 본다. 유일한 1장이 이미 플레이 중이거나 뒷면
        /// 부스트/조우 카드로 빠져 있으면 찾지 못한 것으로 끝나며, 새 사본을
        /// 만들지 않는다(타노스 투구 탐색과 같은 처리).
        /// </summary>
        private void GmwRonanSearchSideScheme(string code, string reason, List<string> extras)
        {
            Card found = null;
            int idx = EncounterDeck.FindIndex(c => c.Def.Code == code);
            if (idx >= 0) { found = EncounterDeck[idx]; EncounterDeck.RemoveAt(idx); }
            else
            {
                idx = EncounterDiscard.FindIndex(c => c.Def.Code == code);
                if (idx >= 0) { found = EncounterDiscard[idx]; EncounterDiscard.RemoveAt(idx); }
            }
            if (found != null)
            {
                PutSideScheme(found, reason);
                if (extras != null) extras.Add(code);
            }
            else Say($"{reason}: 조우 덱과 버린 더미에서 해당 부가 음모를 찾지 못했습니다.");
            Shuffle(EncounterDeck);
        }

        // ══════════════════════════════════════════════════════ 컬렉터 (A/B) 면 뒤집기

        /// <summary>컬렉터가 격파되려 할 때 — 위협을 제거하고 대신 카드를 뒤집는다(박물관 탈출).</summary>
        public bool GmwTryVillainDefeatIntercept()
        {
            if (!IsGmw || Villain == null) return false;
            if (Villain.Def.Code == "16080b" || Villain.Def.Code == "16081b")
            {
                Say("컬렉터 (뒤집힌 면): 격파될 수 없습니다.");
                return true;
            }
            if (Villain.Def.Code == "16080a" || Villain.Def.Code == "16081a")
            {
                int remove = 3 * PlayerCount;
                string flipTo = Villain.Def.Code == "16080a" ? "16080b" : "16081b";
                Say($"컬렉터: 격파되는 대신, 메인 음모에서 위협 {Josa.Eul(remove)} 제거하고 카드를 뒤집습니다.");
                RemoveThreat(MainScheme, remove, "컬렉터", ThreatRemovalSource.Encounter);
                if (!GameEnded) GmwFlipCollector(flipTo);
                return true;
            }
            return false;
        }

        private void GmwFlipCollector(string code)
        {
            if (Villain == null) return;
            Card old = Villain;
            Card next = NewCard(code);
            next.Zone = Zone.Play;
            // 구간15 근사 — 인쇄 체력 다이얼 ∞. 9999를 쓰지 않고 무한 체력으로 표시한다.
            next.NoHitPoints = true;
            next.MaxHp = 0;
            next.Damage = 0;
            // 웨이브3 재검사 — 같은 카드를 뒤집는 것이라 상태 카드 장수·소진·카운터·뒷면 부스트·임시 보정은 그대로다.
            next.Status = old.Status;
            next.StunCards = old.StunCards;
            next.ConfuseCards = old.ConfuseCards;
            next.ToughCards = old.ToughCards;
            next.Exhausted = old.Exhausted;
            next.Counters = old.Counters;
            next.TempAtk = old.TempAtk;
            next.TempThw = old.TempThw;
            next.FacedownBoosts.AddRange(old.FacedownBoosts);
            old.FacedownBoosts.Clear();
            next.GrantedTraits.AddRange(old.GrantedTraits);
            foreach (Card a in old.Attachments.ToList())
            {
                old.Attachments.Remove(a);
                next.Attachments.Add(a);
                a.Host = next;
            }
            Villain = next;
            GmwInfiniteVillainHp = true;
            Say($"컬렉터가 뒤집힙니다 — '{next.Name}' (격파 불가).");
            Ui.Animate(AnimKind.Banner, null, "뒤집힘!");
            Ui.Refresh();
        }

        private void GmwFlipCollectorBack()
        {
            if (Villain == null) return;
            string code = Villain.Def.Code == "16080b" ? "16080a" : "16081a";
            Card old = Villain;
            Card next = NewCard(code);
            next.Zone = Zone.Play;
            next.MaxHp = next.Def.Hp * PlayerCount;
            next.Damage = 0;
            // 웨이브3 재검사 — 같은 카드를 뒤집는 것이라 상태 카드 장수·소진·카운터·뒷면 부스트·임시 보정은 그대로다.
            next.Status = old.Status;
            next.StunCards = old.StunCards;
            next.ConfuseCards = old.ConfuseCards;
            next.ToughCards = old.ToughCards;
            next.Exhausted = old.Exhausted;
            next.Counters = old.Counters;
            next.TempAtk = old.TempAtk;
            next.TempThw = old.TempThw;
            next.FacedownBoosts.AddRange(old.FacedownBoosts);
            old.FacedownBoosts.Clear();
            next.GrantedTraits.AddRange(old.GrantedTraits);
            foreach (Card a in old.Attachments.ToList())
            {
                old.Attachments.Remove(a);
                next.Attachments.Add(a);
                a.Host = next;
            }
            Villain = next;
            GmwInfiniteVillainHp = false;
            Say($"라운드 종료: 컬렉터가 다시 앞면으로 뒤집히고 체력이 회복됩니다. (HP {next.MaxHp})");
            Ui.Refresh();
        }

        /// <summary>컬렉터 (A) 면의 +X 공격/암약 — X = 메인 음모의 현재 단계 수.</summary>
        public int GmwCollectorStageX()
        {
            if (Villain == null) return 0;
            if (Villain.Def.Code != "16080a" && Villain.Def.Code != "16081a") return 0;
            return MainStageIndex + 1;
        }

        // ══════════════════════════════════════════════════════ 네뷸라 · 크리 지휘함

        /// <summary>돌격(16167) — 조우 카드 공개를 취소한다(손패).</summary>
        public bool GmwTryAssaultCancel(Card revealed)
        {
            if (!IsGmw || revealed == null) return false;
            // 웨이브3 재검사 — 히어로 형태인 어느 플레이어든 낼 수 있다(전에는 공개한 플레이어만).
            foreach (PlayerState holder in LivingPlayersFromFirst())
            {
                if (holder.Form != Form.Hero) continue;
                Card assault = holder.Hand.FirstOrDefault(c => c.Def.Code == "16167");
                if (assault == null) continue;
                using (As(holder))
                {
                    var p = new ChoicePrompt
                    {
                        Title = "돌격",
                        Message = $"{Josa.QIga(revealed.Name)} 공개되었습니다. {Josa.Iga(holder.Label)} 카드를 내서 효과를 취소할까요?",
                        PreviewCode = "16167",
                        CancelLabel = "넘어간다"
                    };
                    p.Add("사용한다 — 효과를 취소하고 버림", assault, assault.Name + " (손패)");
                    if (Choose(p) != 0) continue;
                    if (!PayThenDiscard(assault, "돌격", ComputeCost(assault.Def))) continue;
                    Say($"돌격: '{revealed.Name}'의 효과를 취소하고 버립니다.");
                    ToEncounterDiscard(revealed);
                    Ui.Refresh();
                    return true;
                }
            }
            return false;
        }

        /// <summary>[[테크닉]] 장착이 공개된 직후 — 매 라운드 첫 기법 장착은 쇄도를 얻는다.
        /// 구간15 결정 — 부스트 카드로 뒤집힌 기법은 공개가 아니므로 쇄도가 없고
        /// 라운드 첫 공개 자리도 소모하지 않는다(revealed=false).</summary>
        public void GmwAfterAttachmentEnter(Card c, bool revealed = true)
        {
            if (!IsGmw || c == null) return;
            GmwClearStatusOnStalwartGain(c);   // 구간15 P4 — 등록 핸들러 장착 경로
            if (!revealed) return;
            if (GmwScenarioKey != "nebula") return;
            if (c.Def.Kind != CardType.Attachment || !GmwIsTechnique(c.Def.Code)) return;
            if (_gmwTechniqueSurgeUsed) return;
            _gmwTechniqueSurgeUsed = true;
            Say("네뷸라: 이번 라운드에 처음 공개된 [[테크닉]] 장착 → 쇄도!");
            Surge(c.Name);
        }

        /// <summary>네뷸라가 활성화를 시작할 때 — 기법 처리.
        /// 구간15 E2 — 기절/혼란으로 취소되는 활성화에서는 기법을 처리·버리지 않는다.
        /// kind: 0=빌런 단계(형태로 판정) · 1=카드 효과 공격 · 2=카드 효과 암약.</summary>
        public void GmwBeforeVillainActivation(Card attacker, PlayerState target, int kind = 0)
        {
            if (!IsGmw) return;
            if (attacker != null && ((kind == 1 && attacker.Stunned) || (kind == 2 && attacker.Confused) ||
                (kind == 0 && target != null && ((target.Form == Form.Hero && attacker.Stunned) ||
                (target.Form != Form.Hero && attacker.Confused))))) return;
            _gmwTechniquesResolvedThisActivation = false;
            if (attacker == Villain && GmwScenarioKey == "nebula")
                GmwResolveNebulaTechniques(target);
        }

        /// <summary>로난이 파워 스톤을 조종하는 플레이어를 상대할 때 부스트 카드 1장 추가.</summary>
        public int GmwExtraBoostFor(Card attacker, PlayerState target)
        {
            if (!IsGmw || attacker == null || Villain == null || attacker != Villain) return 0;
            if (GmwScenarioKey != "ronan") return 0;
            if (target == null || target.Identity == null) return 0;
            if (!target.Identity.Attachments.Any(a => a.Def.Code == "16149")) return 0;
            Say("로난: 파워 스톤을 조종하는 플레이어를 상대하므로 부스트 카드 1장을 추가로 받습니다.");
            return 1;
        }

        /// <summary>크리 지휘함(16108) — 첫 번째 플레이어 난입: 배반의 '공개될 때'를 취소할 수 있다.</summary>
        public bool GmwTryKreeShipCancel(Card treachery)
        {
            if (!IsGmw || treachery == null || treachery.Def.Kind != CardType.Treachery) return false;
            Card kreeShip = GmwEnvironment("16108");
            if (kreeShip == null || IsTextBlanked(kreeShip)) return false; // 구간15 재검수 — 본문 무효 검사
            // 웨이브3 GMW 재검사 — 첫 번째 플레이어 난입이라 결제·선택은 첫 번째 플레이어 기준이다.
            PlayerState first = FirstPlayerOrFirst();
            if (first != null && first != Active)
            {
                using (As(first)) return GmwTryKreeShipCancel(treachery);
            }
            Card milano = GmwMilano;
            if (milano == null || milano.Exhausted) return false;
            // 밀라노 소진 자체가 비용이라 밀라노 자원(소진→만능)으로 또 낼 수 없다.
            var options = BuildPaymentOptions(null).Where(o => o.Source != "milano" &&
                (o.Type == "wild" || o.Type == "mental" || o.Type == "physical" || o.Type == "energy")).ToList();
            if (options.Count == 0) return false;
            var p = new ChoicePrompt
            {
                Title = "크리 지휘함",
                Message = $"{Josa.QIga(treachery.Name)} 공개되었습니다. 밀라노를 소진하고 자원 1개를 소비해 '공개될 때' 효과를 취소할까요?",
                PreviewCode = "16108",
                CancelLabel = "넘어간다"
            };
            p.Add("취소한다 — 밀라노 소진 + 자원 1", "cancel");
            if (Choose(p) != 0) return false;
            var req = new PaymentRequest
            {
                Title = "크리 지휘함",
                Card = milano.Def,
                Cost = 1,
                CancelLabel = "취소"
            };
            req.Options.AddRange(options);
            PaymentResult pay = Pay(req);
            if (pay == null || pay.Cancelled) return false;
            if (!PaymentMeets(req, pay)) return false;
            milano.Exhausted = true;
            ApplyPayment(pay, 1);
            Say($"크리 지휘함: '{treachery.Name}'의 공개될 때 효과를 취소하고 버립니다.");
            Ui.Animate(AnimKind.Banner, null, "크리 지휘함!");
            ToEncounterDiscard(treachery);
            Ui.Refresh();
            Ui.Pause(220);
            return true;
        }

        // ══════════════════════════════════════════════════════ 부가 음모 위협(방해) 보정

        /// <summary>
        /// GMW 부가 음모의 '방해 X[per_hero]' 위협(1인 = X, 2인 = 2X).
        /// v3.15.9 — Hinder는 시작 위협에 **더한다**(전에는 fallback을 덮어썼다).
        ///  실제 계산은 `PutSideScheme` 이 `SideSchemeHinderThreat` 로 한 곳에서 한다.
        /// </summary>
        public int GmwSideSchemeThreat(Card c, int fallback)
        {
            if (!IsGmw || c == null) return fallback;
            int per = GmwHinderPerHero(c.Def.Code);
            if (per < 0) return fallback;
            return fallback + per * PlayerCount;
        }

        /// <summary>
        /// GMW 부가 음모의 인쇄된 '방해 X[per_hero]' 값을 돌려준다.
        /// v2.6 데이터의 baseThreat 는 카드마다 1인 기준이 아니게 들어간 것이 있어 표로 바로잡는다.
        /// </summary>
        public static int GmwHinderPerHero(string code)
        {
            // v3.15.9 — 0 은 'Hinder 없음' 표시다. 위협을 0으로 만들지 않는다(시작 위협 + 0).
            switch (code)
            {
                case "16066": return 2;   // 봉쇄
                case "16068": return 3;   // 압제의 함대
                case "16069": return 0;   // 공간 배치
                case "16111": return 0;   // 전력 차단 — 방해 없음(시작 위협 3[per_hero]·위기 1, MarvelCDB 확인)
                case "16112": return 2;   // 협공 기동
                case "16113": return 0;   // 우월한 전술(공개 시 효과로 위협)
                case "16127": return 2;   // 후자다르 군주의 알
                case "16128": return 2;   // 마법 찻주전자
                case "16129": return 2;   // 철학자의 돌
                case "16130": return 2;   // 수정 구슬
                case "16144": return 3;   // 포격
                case "16178a": return 3;  // 바둔의 맹공(표준)
                case "16178b": return 4;
                case "16179a": return 3;
                case "16179b": return 4;
                case "16180a": return 3;
                case "16180b": return 4;
                case "16181a": return 3;
                case "16181b": return 4;
                case "16182a": return 3;
                case "16182b": return 4;
                default: return -1;
            }
        }

        /// <summary>
        /// 웨이브3 GMW 재검사 — 부가 음모의 인당 시작 위협(MarvelCDB base_threat_fixed=false 확인).
        /// 16112·16127~16130·16144는 고정값이라 여기 없다. -1이면 고정값(BaseThreat)을 쓴다.
        /// </summary>
        public static int GmwSideSchemeBasePerHero(string code)
        {
            switch (code)
            {
                case "16026": return 3;   // 맹렬한 화염
                case "16054": return 2;   // 복수극
                case "16067": return 3;   // 폭격
                case "16069": return 3;   // 공간 배치
                case "16099": return 2;   // 살의
                case "16111": return 3;   // 전력 차단
                case "16113": return 2;   // 우월한 전술
                case "16140": return 2;   // 경보를 울려라
                case "19026": return 2;   // 약자를 솎아내다
                case "20024": return 2;   // 클린타르의 광란
                default: return -1;
            }
        }
    }
}
