using System;
using System.Collections.Generic;
using System.Linq;

namespace MarvelChampionsPC.Engine
{
    /// <summary>
    /// v1.9.0 — 레드 스컬의 부상: 플레이어 카드·조우 카드 처리기.
    /// </summary>
    public sealed partial class Game
    {
        // ══════════════════════════════════════════════════════════ 영웅 고유 능력

        /// <summary>
        /// 일상 면 고유 행동 — 호크아이 '애착 무기' · 스파이더우먼 '이중 요원' ·
        /// 와스프 'G.I.R.L.' · 퀵실버/스칼렛 위치 '초능력 남매'. (히어로 면은 <see cref="Wave2HeroSpecial"/>.)
        /// </summary>
        public bool Wave2AlterEgoSpecial()
        {
            if (AlterDef == null) return false;

            // ── v3.13.8 — 스파이더우먼(제시카 드류) '이중 요원'(04031b).
            //  "Action: Look at the top card of any deck. (Limit once per round.)"
            //  v3.13.7까지는 히어로 쪽 처리기에 잘못 들어 있어 일상에서 쓸 수 없었고, 자기 덱만 볼 수 있었다.
            if (AlterDef.Code == "04031b")
            {
                if (Form != Form.AlterEgo) { Say("이중 요원은 일상 형태에서만 사용할 수 있습니다."); Ui.Sound(SoundKind.Deny); return true; }
                if (Identity != null && IsTextBlanked(Identity)) { Say("이중 요원: 본문이 무효입니다."); Ui.Sound(SoundKind.Deny); return true; }   // 구간6 재검수
                // v3.15.18 — Limit once per 공용 게이트로 이관(RRG p.26-27). Wave2PhaseUsed 쓰기는 골든·테스트 호환용으로만 남긴다.
                if (!LimitUsage.CanUse(Cards.LimitRegistry.ForAbility("04031b", "double-agent"), Identity, Active)) { Say("이중 요원은 라운드당 1회만 사용할 수 있습니다."); Ui.Sound(SoundKind.Deny); return true; }
                // 아무 덱 — 2026-12-12 사용자 결정: "덱이란 덱은 전부".
                // 플레이어 덱 전원 · 조우 덱 · 부가 음모 덱(레드 스컬) · 실험용 무기 덱(크로스본즈) ·
                // 인보케이션 덱(닥터 스트레인지) · 날씨 덱(스톰) · 인피니티 스톤 덱 · 쇼 덱(모조)까지,
                // 게임에 존재하는 덱은 빠짐없이 고를 수 있다. 각 덱의 맨 위는 목록 [0]이다.
                // 정리1C 근사16 — 보기(look)는 덱이 비어도 버린 더미를 재섞어 보지 않는다.
                //   (2026-12-15의 재섞어 보기 결정은 덱 확인 판정으로 되돌려졌다.)
                //   비어 있는 덱은 고를 수 없다.
                var decks = new List<Tuple<string, List<Card>, PlayerState>>();
                if (Deck.Count > 0) decks.Add(Tuple.Create("내 덱", Deck, Active));
                if (EncounterDeck.Count > 0) decks.Add(Tuple.Create<string, List<Card>, PlayerState>("조우 덱", EncounterDeck, null));
                if (PlayerCount > 1)
                {
                    foreach (PlayerState pl in PlayersInPlayerOrder())
                        if (pl.Index != ActiveIndex && !pl.Defeated && pl.Deck.Count > 0)
                            decks.Add(Tuple.Create(pl.Label + "의 덱", pl.Deck, pl));
                }
                if (_sideSchemeDeck.Count > 0) decks.Add(Tuple.Create<string, List<Card>, PlayerState>("부가 음모 덱", _sideSchemeDeck, null));
                if (_experimentalWeapons.Count > 0) decks.Add(Tuple.Create<string, List<Card>, PlayerState>("실험용 무기 덱", _experimentalWeapons, null));
                foreach (PlayerState pl in PlayersInPlayerOrder())
                {
                    if (pl.Defeated) continue;
                    string who = pl.Index == ActiveIndex ? "내 " : pl.Label + "의 ";
                    if (pl.InvocationDeck.Count > 0)
                        decks.Add(Tuple.Create<string, List<Card>, PlayerState>(who + "인보케이션 덱", pl.InvocationDeck, null));
                    if (pl.W64WeatherDeck.Count > 0)
                        decks.Add(Tuple.Create<string, List<Card>, PlayerState>(who + "날씨 덱", pl.W64WeatherDeck, null));
                }
                if (MtsStoneDeck.Count > 0) decks.Add(Tuple.Create<string, List<Card>, PlayerState>("인피니티 스톤 덱", MtsStoneDeck, null));
                if (W66ShowDeck.Count > 0) decks.Add(Tuple.Create<string, List<Card>, PlayerState>("쇼 덱", W66ShowDeck, null));
                if (decks.Count == 0) { Say("이중 요원: 볼 덱이 없습니다."); Ui.Sound(SoundKind.Bad); return true; }
                string deckLabel = decks[0].Item1;
                List<Card> target = decks[0].Item2;
                PlayerState targetOwner = decks[0].Item3;
                if (decks.Count > 1)
                {
                    var dp = new ChoicePrompt
                    {
                        Title = "이중 요원",
                        Message = "맨 위 카드를 볼 덱을 고르세요.",
                        PreviewCode = "04031b",
                        CancelLabel = "취소"
                    };
                    foreach (var d in decks) dp.Add(d.Item1, d.Item2);
                    int di = Choose(dp);
                    if (di < 0 || di >= decks.Count) return true;
                    deckLabel = decks[di].Item1;
                    target = decks[di].Item2;
                    targetOwner = decks[di].Item3;
                }
                Card top = target.FirstOrDefault();
                if (top == null) { Say("이중 요원: 그 덱은 비어 있습니다."); Ui.Sound(SoundKind.Bad); return true; }
                LimitUsage.TryConsume(Cards.LimitRegistry.ForAbility("04031b", "double-agent"), Identity, Active);
                Wave2PhaseUsed = true;
                Ui.RevealTaken(new List<Card> { top }, $"이중 요원 — {deckLabel} 맨 위 '{top.Name}' (보기만 하고 그대로 둠)");
                Say($"이중 요원: {deckLabel} 맨 위는 '{top.Name}'입니다.");
                return true;
            }

            // ── v3.13.8 — 와스프(나디아 반 다인) 'G.I.R.L.'(13001b).
            //  "Action: Shuffle up to 2 cards with a printed [mental] resource from your discard pile
            //   into your deck. (Limit once per round.)"
            if (AlterDef.Code == "13001b")
            {
                if (Form != Form.AlterEgo) { Say("G.I.R.L.은 일상 형태에서만 사용할 수 있습니다."); Ui.Sound(SoundKind.Deny); return true; }
                if (Identity != null && IsTextBlanked(Identity)) { Say("G.I.R.L.: 본문이 무효입니다."); Ui.Sound(SoundKind.Deny); return true; }   // 구간13 재검수
                // v3.15.18 — Limit once per 공용 게이트로 이관(RRG p.26-27). WspGirlUsed 쓰기는 골든·테스트 호환용으로만 남긴다.
                if (!LimitUsage.CanUse(Cards.LimitRegistry.ForAbility("13001b", "girl"), Identity, Active)) { Say("G.I.R.L.은 라운드당 1회만 사용할 수 있습니다."); Ui.Sound(SoundKind.Deny); return true; }
                var candidates = Discard.Where(c => c.Def != null && c.Def.Res != null && c.Def.Res.Contains("mental")).ToList();
                if (candidates.Count == 0) { Say("G.I.R.L.: 버린 더미에 인쇄 [mental] 자원 카드가 없습니다."); Ui.Sound(SoundKind.Bad); return true; }
                int max = Math.Min(2, candidates.Count);
                int taken = 0;
                while (taken < max)
                {
                    var gp = new ChoicePrompt
                    {
                        Title = "G.I.R.L.",
                        Message = $"덱에 섞어 넣을 카드를 고르세요. ({taken}/{max})",
                        PreviewCode = "13001b",
                        CancelLabel = "그만 고른다"
                    };
                    foreach (Card c in candidates) gp.Add(c.Name, c);
                    int gi = Choose(gp);
                    if (gi < 0 || gi >= candidates.Count) break;
                    Card chosen = candidates[gi];
                    candidates.RemoveAt(gi);
                    Discard.Remove(chosen);
                    ResetCard(chosen);
                    chosen.Zone = Zone.Deck;
                    Deck.Add(chosen);
                    taken++;
                    Say($"G.I.R.L.: {Josa.Eul(chosen.Name)} 덱에 섞습니다.");
                }
                if (taken == 0) { Say("G.I.R.L.: 카드를 고르지 않아 사용하지 않습니다."); return true; }
                Shuffle(Deck);
                LimitUsage.TryConsume(Cards.LimitRegistry.ForAbility("13001b", "girl"), Identity, Active);
                WspGirlUsed = true;
                Ui.Refresh();
                return true;
            }

            // ── v3.13.8 — 퀵실버(피에트로 막시모프, 14001b) · 스칼렛 위치(완다 막시모프, 15001b)
            //  일상 고유 행동 '초능력 남매'.
            //  "Action: Discard 2 cards from your hand → draw 2 cards (3 cards instead if
            //   Wanda/Pietro Maximoff is in play). (Limit once per round.)"
            if (AlterDef.Code == "14001b" || AlterDef.Code == "15001b")
            {
                bool pietro = AlterDef.Code == "14001b";
                string siblingKo = pietro ? "완다 막시모프" : "피에트로 막시모프";
                if (Form != Form.AlterEgo) { Say("초능력 남매는 일상 형태에서만 사용할 수 있습니다."); Ui.Sound(SoundKind.Deny); return true; }
                if (Identity != null && IsTextBlanked(Identity)) { Say("초능력 남매: 본문이 무효입니다."); Ui.Sound(SoundKind.Deny); return true; }   // 구간13 재검수
                // v3.15.18 — Limit once per 공용 게이트로 이관(RRG p.26-27). 피에트로(14001b)·완다(15001b) 각자의
                //   능력이라 코드별로 따로 센다(2인에서 둘 다 참전하면 각자 라운드당 1회). W2SiblingsUsed 쓰기는 호환용으로만 남긴다.
                if (!LimitUsage.CanUse(Cards.LimitRegistry.ForAbility(AlterDef.Code, "superpowered-siblings"), Identity, Active)) { Say("초능력 남매는 라운드당 1회만 사용할 수 있습니다."); Ui.Sound(SoundKind.Deny); return true; }
                if (Hand.Count < 2) { Say("초능력 남매: 손패에서 카드 2장을 버려야 합니다."); Ui.Sound(SoundKind.Deny); return true; }
                var pool = new List<Card>(Hand);
                var picks = new List<Card>();
                while (picks.Count < 2)
                {
                    var sp = new ChoicePrompt
                    {
                        Title = "초능력 남매",
                        Message = $"버릴 카드를 고르세요. ({picks.Count}/2)",
                        PreviewCode = AlterDef.Code,
                        Mode = ChoiceMode.TargetHand
                    };
                    foreach (Card c in pool) sp.Add(c.Name, c);
                    int si = Choose(sp);
                    if (si < 0 || si >= pool.Count) { Say("초능력 남매: 카드를 버리지 않아 취소합니다."); return true; }
                    Card drop = pool[si];
                    pool.RemoveAt(si);
                    picks.Add(drop);
                }
                foreach (Card c in picks)
                {
                    DiscardFromHand(c, "초능력 남매");
                    Say($"초능력 남매: {Josa.Eul(c.Name)} 버립니다.");
                }
                bool sibling = W2SiblingMaximoffInPlay(pietro);
                int n = sibling ? 3 : 2;
                Say($"초능력 남매: 카드 {n}장을 뽑습니다." + (sibling ? $" ({siblingKo}가 플레이 영역에 있음)" : ""));
                DrawToHand(n);
                LimitUsage.TryConsume(Cards.LimitRegistry.ForAbility(AlterDef.Code, "superpowered-siblings"), Identity, Active);
                W2SiblingsUsed = true;
                Ui.Refresh();
                return true;
            }

            // ── 호크아이(클린트 바튼) 일상 고유 행동 04001b '애착 무기'.
            //  "<b>Action</b>: 아무 자원 1개를 소비 → 덱과 버린 카드 더미에서 '호크아이의 활'을 찾아 손에 넣는다.
            //   덱을 섞는다. (단계당 1회 제한)"
            if (AlterDef.Code != "04001b") return false;
            if (Form != Form.AlterEgo) { Say("애착 무기는 일상 형태에서만 사용할 수 있습니다."); Ui.Sound(SoundKind.Deny); return true; }
            // v3.15.18 — Limit once per 공용 게이트로 이관(RRG p.26-27). 원문은 단계당 1회인데
            //   옛 WeaponOfChoiceUsed 는 라운드 끝에서만 풀려 사실상 라운드당 1회였다. 쓰기는 골든·테스트 호환용으로만 남긴다.
            if (!LimitUsage.CanUse(Cards.LimitRegistry.ForAbility("04001b", "weapon-of-choice"), Identity, Active)) { Say("애착 무기는 단계당 1회만 사용할 수 있습니다."); Ui.Sound(SoundKind.Deny); return true; }
            if (!CanAfford(1)) { Say("애착 무기: 아무 자원 1개를 내야 합니다."); Ui.Sound(SoundKind.Deny); return true; }
            var req = new PaymentRequest
            {
                Title = "애착 무기",
                CardKo = AlterDef.Ko,
                Message = "아무 자원 1개를 소비합니다.",
                Card = AlterDef,
                Cost = 1
            };
            req.Options.AddRange(BuildPaymentOptions(null));
            PaymentResult pay = Pay(req);
            if (pay == null || pay.Cancelled || pay.Total < 1) { Say("애착 무기: 비용을 내지 않아 취소합니다."); return true; }
            ApplyPayment(pay, 1);
            // 웨이브2 재검사 — 비용을 낸 시점에 능력이 개시된 것이므로, 활을 찾지 못해도
            //  단계당 1회 한도는 소모된다(전에는 실패하면 같은 단계에 반복할 수 있었다).
            LimitUsage.TryConsume(Cards.LimitRegistry.ForAbility("04001b", "weapon-of-choice"), Identity, Active);
            WeaponOfChoiceUsed = true;
            var bows = Deck.Where(c => c.Def.Code == "04002").Concat(Discard.Where(c => c.Def.Code == "04002")).ToList();
            if (bows.Count == 0) { Say("애착 무기: 덱과 버린 카드 더미에 '호크아이의 활'이 없습니다."); Shuffle(Deck); Ui.Sound(SoundKind.Bad); return true; }   // v3.15.18 — 04001b 탐색(RRG p.39)
            Card bow = bows.Count == 1 ? bows[0] : PickCharacter("애착 무기 — 호크아이의 활", bows);
            if (bow == null) { Shuffle(Deck); return true; }   // v3.15.18 — 04001b 탐색(RRG p.39)
            Deck.Remove(bow); Discard.Remove(bow);
            ResetCard(bow);
            bow.Zone = Zone.Hand;
            EnterHand(Active, bow);
            Shuffle(Deck);
            Say($"애착 무기: 덱/버린 더미에서 {Josa.QEul(bow.Name)} 손에 넣고 덱을 섞습니다.");
            Ui.Refresh();
            return true;
        }

        public bool Wave2HeroSpecial()
        {
            if (HeroDef == null) return false;
            if (HeroDef.Code == "04001a")
            {
                // "쾌속 사격" — 호크아이를 소진 → 호크아이의 활을 준비.
                if (Form != Form.Hero) { Say("쾌속 사격은 히어로 형태에서만 사용할 수 있습니다."); Ui.Sound(SoundKind.Deny); return true; }
                Card bow = HawkeyeBowCard;
                if (bow == null) { Say("호크아이의 활이 플레이 영역에 없습니다."); Ui.Sound(SoundKind.Bad); return true; }
                if (Identity.Exhausted) { Say("호크아이가 이미 소진되었습니다."); Ui.Sound(SoundKind.Deny); return true; }
                if (!bow.Exhausted) { Say("호크아이의 활이 이미 준비되어 있습니다."); Ui.Sound(SoundKind.Deny); return true; }
                Identity.Exhausted = true;
                bow.Exhausted = false;
                Say("쾌속 사격: 호크아이를 소진해 활을 준비합니다.");
                Ui.Animate(AnimKind.Banner, null, "활 준비!");
                Ui.Sound(SoundKind.Thwart);
                return true;
            }
            if (AlterDef != null && AlterDef.Code == "04031b")
            {
                // v3.13.8 — '이중 요원'은 일상 면 행동이라 Wave2AlterEgoSpecial 로 옮겼다.
                //  (여기서 잡으면 히어로 쪽 경로로 들어올 때만 동작해 일상 버튼에서 쓸 수 없었다.)
                return false;
            }
            return false;
        }

        /// <summary>
        /// v3.13.8 — '초능력 남매'의 "남매가 플레이 영역에 있으면" 판정.
        /// 어떤 플레이어든 플레이 영역에 해당 동료(완다=14002 · 피에트로=15002)가 있거나,
        /// 2인에서 다른 플레이어가 그 영웅(15001a/b · 14001a/b)으로 참전 중이면 참.
        /// </summary>
        private bool W2SiblingMaximoffInPlay(bool pietroAsking)
        {
            string allyCode = pietroAsking ? "14002" : "15002";        // 완다 동료 · 피에트로 동료
            string heroCode = pietroAsking ? "15001a" : "14001a";      // 완다 히어로 · 피에트로 히어로
            string alterCode = pietroAsking ? "15001b" : "14001b";      // 완다 일상 · 피에트로 일상
            foreach (PlayerState pl in PlayersInPlayerOrder())
            {
                if (pl.Defeated) continue;
                // 웨이브2 확인 필요 38 — 본문이 무효여도 이름은 그대로라 "플레이 영역에 있음"으로 센다.
                if (pl.Play.Any(c => c.Def != null && c.Def.Code == allyCode)) return true;
                if (pl.HeroDef != null && pl.HeroDef.Code == heroCode) return true;
                if (pl.AlterDef != null && pl.AlterDef.Code == alterCode) return true;
                if (pl.Identity != null && pl.Identity.Def != null && pl.Identity.Def.Code == alterCode) return true;
            }
            return false;
        }


        /// <summary>형태를 바꾼 뒤 — 태스크마스터의 강제 반응.</summary>
        public void Wave2OnFormChanged()
        {
            if (GameEnded || Form != Form.Hero) return;
            if (Villain == null) return;
            if (Villain.Def.Code != "04093" && Villain.Def.Code != "04094" && Villain.Def.Code != "04095") return;
            Card top;
            int icons = V192DiscardTopBoost(out top);   // 구간14 재검수 A
            if (top == null) return;
            Say($"태스크마스터: 히어로 형태로 전환 → 조우 덱 맨 위 '{top.Name}' ({icons} 부스트 아이콘)만큼 피해");
            // 강제 반응 알림창 — 내용과 결과를 보여 주고 확인을 받은 뒤 피해를 적용한다.
            var alert = new ChoicePrompt
            {
                Title = "태스크마스터 — 강제 반응",
                Message = "플레이어가 히어로 형태로 전환한 뒤, 그 플레이어는 조우 덱 맨 위 카드를 버리고 " +
                          "그 카드의 부스트 아이콘 수만큼 피해를 받습니다.\n\n" +
                          $"버린 카드: '{top.Name}' (부스트 아이콘 {icons}개)\n" +
                          (icons > 0 ? $"→ {Identity.Name}에게 피해 {icons}점" : "→ 피해 없음"),
                PreviewCode = top.Def.Code,
                Cancelable = false
            };
            alert.Add("확인");
            Choose(alert);
            if (icons > 0) HitIdentity(icons, "태스크마스터");
        }

        /// <summary>자원 옵션 — 저격 전문가(화살 전용) · 멋진 기교(성향 전용) · 캠페인 카드.</summary>
        public void AddWave2ResourceOptions(List<ResourceOption> opts, Card playing = null)
        {
            foreach (Card c in Play)
            {
                if (c.Exhausted || IsTextBlanked(c)) continue;
                // v3.13.3 — 두 카드 모두 '어떤 카드에 지불할 때'인지 인쇄문에 있다.
                //  · 저격 전문가(04010): [[화살]] 이벤트에만
                //  · 멋진 기교(04033): [[성향]] 카드에만, 그리고 <b>히어로 자원</b>이라 히어로 형태에서만
                if (c.Def.Code == "04010")
                {
                    if (playing == null || playing.Def == null || !IsArrowCard(playing.Def)) continue;
                    opts.Add(new ResourceOption
                    {
                        Id = "exp:" + c.Uid, Label = "저격 전문가 (만능 1, 화살)", Type = "wild", Value = 1,
                        Card = c, Source = "wave2"
                    });
                }
                if (c.Def.Code == "04033")
                {
                    if (Form != Form.Hero) continue;
                    if (playing == null || playing.Def == null || !IsAspectCard(playing.Def)) continue;
                    opts.Add(new ResourceOption
                    {
                        Id = "fin:" + c.Uid, Label = "멋진 기교 (만능 1, 성향)", Type = "wild", Value = 1,
                        Card = c, Source = "wave2"
                    });
                }
            }
        }

        /// <summary>v3.13.3 — [[성향]](정의·지휘·공격·보호) 카드인가.</summary>
        public static bool IsAspectCard(CardDef d)
        {
            return d != null && (d.Faction == Faction.Justice || d.Faction == Faction.Leadership ||
                                 d.Faction == Faction.Aggression || d.Faction == Faction.Protection);
        }

        // ══════════════════════════════════════════════════════════ 업그레이드 · 서포트 · 동료

        public bool ActivateWave2(Card c)
        {
            if (c != null && IsTextBlanked(c))
            {
                Say(TextBlankBlock(c));
                Ui.Sound(SoundKind.Deny);
                return true;
            }
            if (c == null) return false;
            return Cards.CardSystem.TryActivate(this, c, "wave2");
        }


        /// <summary>v1.9.1 — '캠페인 기록에서 제거' 비용. 다음 시나리오에 다시 나오지 않게 저장한다.</summary>
        internal void RemoveCampaignUpgrade(Card c)
        {
            if (c == null) return;
            CampaignSave save = CampaignSlot;
            if (save != null)
            {
                // 그 카드를 조종하던 플레이어의 기록에서만 지운다.
                PlayerState holder = Players.FirstOrDefault(pl => pl.Play.Contains(c));
                CampaignPlayerRecord rec = holder != null
                    ? save.FindRecord(CampaignPlayerKey(holder.Index)) : null;
                if (rec != null) rec.Upgrades.Remove(c.Def.Code);
                else foreach (CampaignPlayerRecord r in save.Players.Values) r.Upgrades.Remove(c.Def.Code);
                if (Setup != null) save.SyncLegacy(Setup.HeroKey);
            }
            if (Progress != null && Progress.AutoSave)
            {
                try { ProgressStore.Save(Progress); }
                catch (Exception ex) { Say("캠페인 저장 실패: " + ex.Message); }
            }
            // 캠페인 기록에서 제거한 카드는 이번 게임에서도 제외된다 — 버린 더미로
            // 가면 재섞기로 다시 드로우되므로 게임 제거 영역으로 보낸다.
            DiscardAttachmentsOf(c);
            RemoveCardFromAllZones(c);
            ResetCard(c);
            c.Zone = Zone.Removed;
            if (!RemovedFromGame.Contains(c)) RemovedFromGame.Add(c);
            Ui.Refresh();
        }

        /// <summary>화살통 — 장착된 화살을 플레이하거나, 덱 맨 위 5장에서 화살을 찾아 장착한다.</summary>
        internal bool ActivateQuiver(Card quiver)
        {
            // v3.15.7 — "장착된 [[화살]] 이벤트는 손에 있는 것처럼 플레이할 수 있다"는 화살통을 소진하는
            //  행동이 아니다. 그래서 소진 중에도 장착 화살 플레이는 고를 수 있다(소진은 "화살 찾기"만 막는다).
            var attached = quiver.Attachments.ToList();
            if (attached.Count == 0 && quiver.Exhausted)
            {
                Say("화살통이 소진되어 있고 장착된 화살도 없습니다. 다음 라운드에 다시 사용하세요.");
                Ui.Sound(SoundKind.Deny);
                return true;
            }
            var p = new ChoicePrompt
            {
                Title = "호크아이의 화살통",
                Message = attached.Count > 0 ? "장착된 화살을 플레이하거나, 덱에서 화살을 찾을 수 있습니다." : "덱 맨 위 5장에서 화살을 찾아 장착합니다.",
                Cancelable = true
            };
            if (attached.Count > 0) p.Add(quiver.Exhausted ? "장착된 화살 플레이 (화살통 소진과 무관)" : "장착된 화살 플레이");
            p.Add("덱 맨 위 5장에서 화살 찾기", null, null, !quiver.Exhausted);
            int i = Choose(p);
            if (i < 0) return true;
            if (attached.Count > 0 && i == 0)
            {
                Card arrow = attached.Count == 1 ? attached[0] : PickCharacter("플레이할 화살", attached);
                if (arrow == null) return true;
                if (!PayAndPlayQuiverArrow(quiver, arrow)) return true;
                return true;
            }
            if (quiver.Exhausted) { Say("화살통이 이미 소진되어 화살을 찾을 수 없습니다."); Ui.Sound(SoundKind.Deny); return true; }
            quiver.Exhausted = true;
            Card found = SearchTopFor(quiver, 5, d => IsArrowCard(d));
            if (found == null) { Say("화살통: 화살 이벤트를 찾지 못했습니다."); Shuffle(Deck); return true; }
            Deck.Remove(found);
            found.Zone = Zone.Play;
            found.Host = quiver;
            quiver.Attachments.Add(found);
            Say($"화살통: {Josa.QEul(found.Name)} 화살통에 장착합니다.");
            Ui.Notify("화살 장착", Josa.Eul(found.Name) + " 화살통에 장착했습니다.", found.Def.Code);
            Shuffle(Deck);
            return true;
        }

        /// <summary>
        /// 화살통에 장착된 화살을 비용을 내고 플레이한다.
        /// 구간5B — 손패 플레이와 같은 후처리를 전부 거치도록 손으로 옮겨 PlayCard로
        /// 플레이한다(조지 스테이시 27007과 같은 방식). 전에는 ResolveWave2Event만 직접
        /// 불러 Wave3OnCardPlayed 등 이벤트 플레이 후처리가 빠졌다.
        /// 결제 취소 등으로 화살이 손에 남으면 화살통으로 되돌린다.
        /// 2026-12-24 결정1 — 장착된 화살은 평상시 손패가 아니다(Hand 목록에 없어
        /// 손패 장수·버리기 후보·HandLikeCards 어디에도 안 들어간다). 손패 취급은
        /// 이 플레이 순간뿐이라, 여기서만 손으로 옮기고 취소 시 되돌린다.
        /// </summary>
        internal bool PayAndPlayQuiverArrow(Card quiver, Card arrow)
        {
            string block = PlayBlockReason(arrow);
            if (block != null) { Say(block); Ui.Sound(SoundKind.Deny); return false; }
            quiver.Attachments.Remove(arrow);
            arrow.Host = null;
            arrow.Zone = Zone.Hand;
            EnterHand(Active, arrow);
            Say($"화살통: {Josa.QEul(arrow.Name)} 손에 있는 것처럼 플레이합니다.");
            PlayCard(arrow);
            if (Hand.Contains(arrow))
            {
                // 취소되어 손에 남았다 — 화살통으로 되돌린다.
                Hand.Remove(arrow);
                arrow.Zone = Zone.Play;
                arrow.Host = quiver;
                quiver.Attachments.Add(arrow);
                Say($"화살통: '{arrow.Name}' 플레이가 취소되어 화살통으로 돌아갑니다.");
                Ui.Refresh();
                return false;
            }
            Ui.Refresh();
            return true;
        }

        /// <summary>
        /// 덱 맨 위 N장을 확인하고 조건에 맞는 카드 중 1장을 플레이어가 직접 고른다(나머지는 덱에 섞어 넣는다).
        /// v3.12.1 — 원작 재정: "탐색(search)"을 하면 찾지 않은 카드는 버린 더미가 아니라 덱에 섞는다.
        /// v3.13.9 — 확인한 N장을 플레이어에게 보여 주고 직접 선택하게 한다.
        /// </summary>
        internal Card SearchTopFor(Card source, int count, Func<CardDef, bool> match)
        {
            // 정리1C 근사16 — 덱 확인은 있는 만큼만 본다(재섞어 마저 보지 않음).
            var looked = TakeTopPlayerCards(count);
            Card found = null;
            if (looked.Count > 0)
            {
                bool anyMatch = looked.Any(c => match(c.Def));
                string title = source != null ? source.Name : "덱 탐색";
                var p = new ChoicePrompt
                {
                    Title = title,
                    Message = anyMatch
                        ? $"덱 맨 위 {looked.Count}장을 확인했습니다. 가져올 카드를 고르세요."
                        : $"덱 맨 위 {looked.Count}장을 확인했지만 조건에 맞는 카드가 없습니다.",
                    PreviewCode = source != null && source.Def != null ? source.Def.Code : null,
                    // 조건에 맞는 카드가 없어 전 옵션이 비활성이어도 본 카드는 보여 준다.
                    ForceCardChoice = true,
                    CancelLabel = anyMatch ? "선택하지 않는다" : "확인"
                };
                foreach (Card c in looked)
                {
                    bool ok = match(c.Def);
                    string label = ok ? c.Name : $"{c.Name} (선택 불가)";
                    p.Add(label, c, c.Def.Code, ok);
                }
                int pick = Choose(p);
                if (pick >= 0 && pick < p.Options.Count)
                {
                    Card chosen = p.Options[pick].Tag as Card;
                    if (chosen != null && match(chosen.Def)) found = chosen;
                }
            }
            var returned = new List<Card>();
            foreach (Card c in looked)
            {
                if (c == found) continue;
                c.Zone = Zone.Deck;
                Deck.Add(c);
                returned.Add(c);
            }
            // 찾지 않은 카드는 덱에 섞는다(버리지 않는다).
            // v3.15.18 — RRG v1.8 p.39 SEARCH: 맨 위 일부만 탐색해도 덱 전체를 섞는다.
            //   본 카드가 전부 선택돼 돌려줄 카드가 없어도(덱이 N장 이하) 섞는다.
            if (looked.Count > 0) Shuffle(Deck);
            if (returned.Count > 0)
            {
                // v1.9.12 — 여러 장일 때는 한 줄로 모아 적는다(장마다 로그·알림을 띄우지 않는다).
                if (returned.Count == 1) Say($"{(source != null ? source.Name : "탐색")}: 선택하지 않은 {Josa.Eul(returned[0].Name)} 덱에 섞습니다.");
                else Say($"{(source != null ? source.Name : "탐색")}: 선택하지 않은 {returned.Count}장을 덱에 섞습니다 — {string.Join(", ", returned.Select(c => c.Name))}");
            }
            return found;
        }

        // ══════════════════════════════════════════════════════════ 동료 반응

        /// <summary>동료가 플레이에 들어온 뒤의 반응(스파이더걸 · 스파이더맨 · 문 나이트 등).</summary>
        public void OnWave2AllyEnter(Card ally)
        {
            if (ally == null || GameEnded) return;
            Cards.CardSystem.TryAllyEnter(this, ally, "wave2");
        }

        /// <summary>v3.13.3 — 스카이 사이클(04015) 장착 대상 — [[어벤져]] 동료.</summary>
        public bool SkyCycleCanAttach(Card ally)
        {
            return ally != null && ally.Def != null && ally.Def.Kind == CardType.Ally && HasTrait(ally, "Avenger") &&
                   !ally.Attachments.Any(a => a.Def != null && a.Def.Code == "04015");
        }

        /// <summary>동료의 '자원을 소비해 효과' 반응 — 원하는 자원 1개를 낸다.</summary>
        internal void OfferAllyResourceResponse(Card ally, string type, string effect, Action run)
        {
            var opts = BuildPaymentOptions(null).Where(o => o.Type == type || o.Type == "wild").ToList();
            if (opts.Count == 0) return;
            string res = ResName(type);
            var p = new ChoicePrompt
            {
                Title = ally.Def.Ko,
                Message = $"{res} 자원 1개를 소비 → {effect}",
                PreviewCode = ally.Def.Code,
                CancelLabel = "넘어간다"
            };
            p.Add("사용한다", null, effect);
            if (Choose(p) != 0) return;
            var req = new PaymentRequest
            {
                Title = ally.Def.Ko,
                Message = $"{res} 자원 1개를 소비합니다.",
                Card = ally.Def,
                Cost = 1,
                RequireMix = type == "energy" ? "e" : type == "mental" ? "m" : "p",
                CancelLabel = "취소"
            };
            req.Options.AddRange(opts);
            PaymentResult pay = Pay(req);
            if (pay == null || pay.Cancelled) return;
            if (!PaymentMeets(req, pay)) { Ui.Sound(SoundKind.Deny); return; }
            ApplyPayment(pay, 1);
            run();
            Ui.Refresh();
        }

        /// <summary>동료가 기본 능력을 쓴 뒤 — 캡틴 마블(04032) 1장.</summary>
        public void Wave2AfterAllyAction(Card ally, string kind, Card target)
        {
            if (ally == null || GameEnded) return;
            // v3.15.16 — 보복으로 격파돼도 "기본 능력을 사용한 뒤" 반응은 해결된다(사용자 결정 2026-12-12,
            //   RRG p.13: 공격 해결 순서 7 강제 반응(보복) → 8 일반 반응 → 9 결과 피해).
            //   이 함수는 동료 기본 공격/저지 경로에서만 불리므로, 호출 자체가 기본 능력 사용의 증거다.
            //   예전 Play.Contains(ally) 게이트는 보복으로 쓰러진 캡틴 마블의 카드 뽑기를 스킵했다.
            if (ally.Def.Code == "04032" && !IsTextBlanked(ally))
            {
                // 웨이브2 재검사 — 선택 반응("Response")이라 거절할 수 있게 묻는다
                //  (덱이 비어 조우 카드가 늘어나는 등 뽑지 않는 편이 나을 수 있다).
                var offer = new ChoicePrompt
                {
                    Title = "캡틴 마블",
                    Message = "캡틴 마블이 기본 능력을 사용했습니다. 반응으로 카드 1장을 뽑을까요?",
                    PreviewCode = "04032",
                    CancelLabel = "넘어간다"
                };
                offer.Add("반응 사용 — 카드 1장 뽑기");
                if (Choose(offer) != 0) return;
                Say("캡틴 마블: 기본 능력 사용 뒤 카드 1장을 뽑습니다.");
                DrawToHand(1);
            }
        }

        /// <summary>동료 격파 뒤 반응(심문실 04048).</summary>
        public void Wave2AfterMinionDefeatByHero()
        {
            if (GameEnded) return;
            // 웨이브2 재검사 — 원문은 "After <b>you</b> defeat a minion"이다. 격파한
            //  플레이어(LastMinionDefeatCredit)가 조종하는 심문실만 반응할 수 있고,
            //  조우 효과로 격파된 경우(credit null)에는 발동하지 않는다.
            PlayerState credit = LastMinionDefeatCredit;
            if (credit == null || credit.Defeated) return;
            using (As(credit))
            {
                Card room = Play.FirstOrDefault(c => c.Def.Code == "04048" && !c.Exhausted && !IsTextBlanked(c));
                if (room == null) return;
                var p = new ChoicePrompt
                {
                    Title = "심문실",
                    Message = "하수인을 격파했습니다. 심문실을 소진해 위협 1을 제거할까요?",
                    PreviewCode = "04048",
                    CancelLabel = "넘어간다"
                };
                p.Add("사용한다 — 위협 1 제거");
                if (Choose(p) != 0) return;
                room.Exhausted = true;
                Card sch = PickSchemeForThreatRemoval(1);
                if (sch != null) RemoveThreat(sch, 1, "심문실");
            }
        }

        // ══════════════════════════════════════════════════════════ 의무

        /// <summary>레드 스컬의 부상 의무 — 영웅 의무 2종과 캠페인 의무 4종.</summary>
        public bool ResolveWave2Obligation(Card c)
        {
            if (c == null) return false;
            return Cards.CardSystem.TryObligation(this, c, "wave2");
        }

        // ══════════════════════════════════════════════════════════ 조우 카드

        /// <summary>배반 카드 — 레드 스컬의 부상.</summary>
        public bool ResolveWave2Treachery(Card c)
        {
            if (c == null) return false;
            return Cards.CardSystem.TryTreachery(this, c, "wave2");
        }

        /// <summary>하수인이 플레이에 들어온 뒤 — 레드 스컬의 부상.</summary>
        /// <remarks>v3.15.8 — `isRevealed` 는 이번 배치가 공개인가. 강인함·장착 같은 'fields에 놓일 때' 효과는
        /// 그대로 두고, 선동(Incite — "공개될 때" 키워드)만 공개 배치에서 발동한다.</remarks>
        public void OnWave2MinionEnter(Card m, bool isRevealed = true)
        {
            if (m == null || GameEnded) return;
            // 웨이브2 확인 필요 15 — 훈련 캠프(04108)·졸라의 실험(04124)은 둘 다
            // "하수인이 플레이에 들어온 뒤" 강제 반응이라 같은 순간에 격발한다.
            // 텍스트 원칙(RRG 동시 격발): 선 플레이어가 해결 순서를 정한다.
            bool campApplies = SideSchemes.Any(x => x.Def.Code == "04108" && !IsTextBlanked(x)) && !m.Tough;
            bool experimentsApplies = SideSchemes.Any(x => x.Def.Code == "04124" && !IsTextBlanked(x))
                && EncounterDiscard.Any(x => x.Def.Kind == CardType.Attachment && HasTrait(x, "Tech"));
            bool campFirst = true;
            if (campApplies && experimentsApplies)
            {
                var orderPrompt = new ChoicePrompt
                {
                    Title = "동시 강제 반응 순서",
                    Message = $"{Josa.Iga(m.Name)} 플레이에 들어왔습니다. 선 플레이어가 정합니다 — 어느 강제 반응을 먼저 해결할까요?",
                    PreviewCode = "04108",
                    Cancelable = false
                };
                orderPrompt.Add("태스크마스터의 훈련 캠프 먼저 — 강인함");
                orderPrompt.Add("졸라의 실험 먼저 — [[테크]] 장착");
                campFirst = Choose(orderPrompt) != 1;
            }
            void ResolveCamp()
            {
                // 태스크마스터의 훈련 캠프 — 새 하수인에게 강인함.
                if (SideSchemes.Any(x => x.Def.Code == "04108" && !IsTextBlanked(x)) && !m.Tough)
                    AddStatus(m, Status.Tough, "강인함");
            }
            void ResolveExperiments()
            {
            // 졸라의 실험 — 조우 버린 더미의 기술 장착을 붙인다.
            if (SideSchemes.Any(x => x.Def.Code == "04124" && !IsTextBlanked(x)))
            {
                Card tech = EncounterDiscard.LastOrDefault(x => x.Def.Kind == CardType.Attachment && HasTrait(x, "Tech"));
                if (tech != null)
                {
                    EncounterDiscard.Remove(tech);
                    tech.Zone = Zone.Play;
                    tech.Host = m;
                    m.Attachments.Add(tech);
                    // 결정 13 — 졸라 세트만이 아니라 모든 [[테크]] 장착이 대상이다.
                    //   사용 카운터 등 인쇄 지속 효과가 붙도록 진입 카운터를 초기화한다
                    //   (공격/암약/보복 보정은 장착물 합산 경로가 이미 적용한다).
                    InitEntryCounters(tech);
                    // 웨이브2 재검사 — 졸라 기술 장착(04117~04119)의 "체력 +2" 지속 효과 적용.
                    // 잔존 근사 11 — 04117~04119 +2는 MaxHp 게터 동적 보정
                    Say($"졸라의 실험: {m.Name}에게 {Josa.QEul(tech.Name)} 장착합니다.");
                }
            }
            }
            if (campFirst) { ResolveCamp(); ResolveExperiments(); }
            else { ResolveExperiments(); ResolveCamp(); }
            // v3.15.8 — 쇄도와 같은 '공개될 때' 키워드다. 찾아서 놓기(put into play)에는 발동하지 않는다.
            if (isRevealed) ApplyIncite(m);
        }

        /// <summary>하수인이 격파된 뒤 — 레드 스컬의 부상.</summary>
        public void OnWave2MinionDefeated(Card m)
        {
            if (m == null) return;
            if (m.Def.Code == "04153")
            {
                // 웨이브2 재검사 — "Deal the engaged player an encounter card"는
                //  뒷면 지급이다(RRG DEAL, 01182·03029와 같은 처리). 전에는 활성
                //  플레이어에게 즉시 공개해 해결했다.
                Say("하이드라 병사: 격파되어 교전 중인 플레이어가 뒷면 조우 카드 1장을 받습니다.");
                Wave3GiveFacedownEncounter(m.EngagedWith ?? Active, "하이드라 병사");
            }
            if (m.Def.Code == "04130")
            {
                Say("잠자는 자: 게임에서 제거합니다.");
                EncounterDiscard.Remove(m);
                m.Zone = Zone.Removed;
                // v3.15.7 — 깨어난 잠자는 자(04140): '잠자는 자'가 격파되면 이 카드도 게임에서 제거한다.
                Card awakened = SideSchemes.FirstOrDefault(s => s.Def != null && s.Def.Code == "04140");
                if (awakened != null)
                {
                    SideSchemes.Remove(awakened);
                    EncounterDiscard.Remove(awakened);
                    ToSideSchemeDiscardRemove(awakened);
                    awakened.Zone = Zone.Removed;
                    Say("깨어난 잠자는 자: '잠자는 자'가 격파되어 이 카드도 게임에서 제거합니다.");
                }
            }
        }

        /// <summary>부가 음모가 플레이에 들어온 뒤 — 레드 스컬의 부상.</summary>
        /// <remarks>v3.15.8 — 선동은 "공개될 때" 키워드이므로 공개 배치에서만 적용한다.</remarks>
        public void OnWave2SideSchemeEnter(Card s, bool isRevealed = true)
        {
            if (s == null || GameEnded) return;
            Cards.CardSystem.TrySideSchemeEnter(this, s, "wave2", isRevealed);
            if (isRevealed) ApplyIncite(s);
        }

        /// <summary>모킹버드(04004) — 빌런이 공격을 개시할 때 난입: 자원 1개 + 손으로 되돌려
        /// <b>이 공격의 모든 피해를 방지</b>한다(2026-12-24 사용자 정정).
        /// 원문 "prevent all damage from this attack" — 공격을 취소하거나 활성화를
        /// 막는 효과가 아니다. 공격은 개시·진행되고(부스트 공개·해결, 방어자 선언,
        /// 방어되지 않은 공격 판정, 공격 뒤 반응, 활성화 뒤 정리 전부 정상),
        /// 이 공격으로 인한 피해만 0이 된다. 옛 "공격 개시 자체 없음" 모델
        /// (구간5B·21·23 재검수)은 이 정정으로 폐기됐다.</summary>
        /// <summary>구간5 재검수 — 이번 공격에서 모킹버드를 이미 제시했는가(개시 시점 선제시 뒤 AttackPlayer 중복 제시 방지).</summary>
        public bool MockingbirdOfferedThisAttack;

        // ── 모킹버드 피해 방지 예약 ──────────────────────────────────
        // 개시 시점에 사용하면 곧바로 공격을 끝내지 않고 "이 공격의 피해 전부
        // 방지"를 예약해 둔다. 예약은 그 공격의 피해 적용 지점(AttackPlayer의
        // StrikeTarget·간접 배정 등)에서만 소비되고, 중첩 공격(부스트 ★ 등으로
        // 끼어든 별개 공격)의 피해는 막지 않는다.
        /// <summary>공격 한 번의 피해 적용 범위. AttackPlayer 진입마다 쌓고,
        /// 중첩 공격은 자기 프레임을 위에 쌓아 바깥 공격의 방지를 가린다.</summary>
        public sealed class AttackDamageFrame
        {
            public Card Attacker;
            /// <summary>모킹버드(04004)로 이 공격의 모든 피해가 방지되는가.</summary>
            public bool PreventAllDamage;
            /// <summary>구간41 E2 — 공중 민첩성(42004) 엔젤 면: 부스트 아이콘·능력 무시.</summary>
            public bool IgnoreBoostIconsAndAbilities;
            /// <summary>구간41 E4 — 공중 개입(42014) 방지 예약(부스트 공개 뒤 최종 피해에 적용).</summary>
            public int AerialInterventionPrevent;
            /// <summary>구간42 E2 — 긁힌 것도 아님(44017) 방지 예약(부스트 공개 뒤 최종 피해에 적용).</summary>
            public int BarelyScratchPrevent;
            /// <summary>구간43 E1 — 마법 장벽(45040) 방지 예약(부스트 공개 뒤 최종 피해에 적용).</summary>
            public int MagicBarrierPrevent;
            /// <summary>구간42 E5 — 재생 방지 광선(44040)을 장착한 공격자.</summary>
            public Card AntiRegenAttacker;
            /// <summary>구간42 E5 — 이 공격 동안 본문이 무효인 피격 캐릭터.</summary>
            public Card AntiRegenTarget;
            /// <summary>개시 시점 예약을 이 프레임이 이어받았는가(예약 정리용).</summary>
            public bool ClaimedPending;
        }
        private readonly Stack<AttackDamageFrame> _attackDamageFrames = new Stack<AttackDamageFrame>();
        /// <summary>개시 시점에 예약된 모킹버드 방지 — 그 공격의 피해 범위에서 이어받는다.</summary>
        private Card _mockingbirdPreventPendingAttacker;
        // 구간41 E2/E4 — 공격 프레임 밖에서 먼저 쓴 경우의 대기 예약(프레임이 열리면 옮긴다).
        private Card _pendingIgnoreBoostAttacker;
        private Card _pendingAerialInterventionAttacker;
        private int _pendingAerialInterventionPrevent;
        private Card _pendingBarelyScratchAttacker;
        private int _pendingBarelyScratchPrevent;
        private Card _pendingMagicBarrierAttacker;
        private int _pendingMagicBarrierPrevent;
        /// <summary>지금이 예약한 바로 그 공격의 피해 적용 범위인가.
        /// 개시 지점(VillainAttacks·VillainActivation)이 피해 분기를 감쌀 때만 켠다 —
        /// 그 사이 끼어든 중첩 공격이 예약을 가로채지 않게 한다.</summary>
        private bool _mockingbirdPreventClaimable;

        /// <summary>예약 상태 스냅샷 — 공격 진입 래퍼가 중첩·누수를 막는 데 쓴다.
        /// 제시 여부(MockingbirdOfferedThisAttack)도 함께 담아, AttackPlayer를 거치지
        /// 않는 간접 공격 뒤에 제시 기록이 다음 공격으로 새지 않게 한다.</summary>
        public (Card Pending, bool Claimable, bool Offered) MockingbirdPreventSnapshot()
            => (_mockingbirdPreventPendingAttacker, _mockingbirdPreventClaimable, MockingbirdOfferedThisAttack);

        /// <summary>예약 상태를 스냅샷으로 되돌린다(바깥 공격의 예약 복원·이 공격 예약 폐기).</summary>
        public void MockingbirdPreventRestore((Card Pending, bool Claimable, bool Offered) snap)
        {
            _mockingbirdPreventPendingAttacker = snap.Pending;
            _mockingbirdPreventClaimable = snap.Claimable;
            MockingbirdOfferedThisAttack = snap.Offered;
        }

        /// <summary>예약한 공격의 피해 분기 시작 — 이 범위 안에서만 예약을 이어받을 수 있다.</summary>
        public void BeginMockingbirdClaimScope() => _mockingbirdPreventClaimable = true;
        /// <summary>예약한 공격의 피해 분기 끝.</summary>
        public void EndMockingbirdClaimScope() => _mockingbirdPreventClaimable = false;

        /// <summary>AttackPlayer 진입 — 이 공격의 피해 프레임을 쌓는다.</summary>
        public AttackDamageFrame PushAttackDamageFrame(Card attacker)
        {
            var frame = new AttackDamageFrame { Attacker = attacker };
            if (attacker != null && ReferenceEquals(_pendingIgnoreBoostAttacker, attacker))
            {
                frame.IgnoreBoostIconsAndAbilities = true;
                _pendingIgnoreBoostAttacker = null;
            }
            if (attacker != null && ReferenceEquals(_pendingAerialInterventionAttacker, attacker))
            {
                frame.AerialInterventionPrevent += _pendingAerialInterventionPrevent;
                _pendingAerialInterventionAttacker = null;
                _pendingAerialInterventionPrevent = 0;
            }
            if (attacker != null && ReferenceEquals(_pendingBarelyScratchAttacker, attacker))
            {
                frame.BarelyScratchPrevent += _pendingBarelyScratchPrevent;
                _pendingBarelyScratchAttacker = null;
                _pendingBarelyScratchPrevent = 0;
            }
            if (attacker != null && ReferenceEquals(_pendingMagicBarrierAttacker, attacker))
            {
                frame.MagicBarrierPrevent += _pendingMagicBarrierPrevent;
                _pendingMagicBarrierAttacker = null;
                _pendingMagicBarrierPrevent = 0;
            }
            if (attacker != null && attacker.Attachments.Any(a => a != null && a.Def != null &&
                    a.Def.Code == "44040" && !IsTextBlanked(a)))
                frame.AntiRegenAttacker = attacker;
            _attackDamageFrames.Push(frame);
            return frame;
        }

        /// <summary>AttackPlayer 종료 — 프레임을 거둔다.</summary>
        public void PopAttackDamageFrame(AttackDamageFrame frame)
        {
            if (_attackDamageFrames.Count > 0 && _attackDamageFrames.Peek() == frame)
                _attackDamageFrames.Pop();
        }

        /// <summary>구간62 E12 — 지금 해결 중인 공격 프레임의 공격자(없으면 null).</summary>
        public Card CurrentAttackFrameAttacker =>
            _attackDamageFrames.Count > 0 ? _attackDamageFrames.Peek().Attacker : null;

        /// <summary>지금 해결 중인 공격의 피해가 모킹버드로 전부 방지되는가.</summary>
        public bool CurrentAttackDamagePrevented(Card attacker)
        {
            return _attackDamageFrames.Count > 0
                && _attackDamageFrames.Peek().PreventAllDamage
                && (attacker == null || _attackDamageFrames.Peek().Attacker == attacker);
        }

        /// <summary>
        /// 개시 시점 예약을 지금 공격 프레임으로 이어받는다. 예약한 바로 그 공격의
        /// 피해 범위(claimable)이고 공격자가 일치할 때만 성공한다.
        /// </summary>
        public bool ClaimMockingbirdPending(Card attacker)
        {
            if (!_mockingbirdPreventClaimable || attacker == null
                || _mockingbirdPreventPendingAttacker != attacker
                || _attackDamageFrames.Count == 0)
                return false;
            _mockingbirdPreventPendingAttacker = null;
            AttackDamageFrame frame = _attackDamageFrames.Peek();
            frame.PreventAllDamage = true;
            frame.ClaimedPending = true;
            return true;
        }

        /// <summary>
        /// AttackPlayer를 거치지 않는 간접 공격 분기(샌드맨 모래 폭격·★부스트 간접 등)에서
        /// 개시 시점 예약을 직접 소비한다. 소비했으면 그 간접 피해는 전부 방지된다.
        /// </summary>
        public bool ConsumeMockingbirdPendingForIndirect(Card attacker)
        {
            if (CurrentAttackDamagePrevented(attacker)) return true;
            if (!_mockingbirdPreventClaimable || attacker == null
                || _mockingbirdPreventPendingAttacker != attacker)
                return false;
            _mockingbirdPreventPendingAttacker = null;
            return true;
        }

        /// <summary>구간41 E2 — 공중 민첩성(42004)의 부스트 무시를 이번 공격에 예약한다.</summary>
        public void ReserveIgnoreBoostForCurrentAttack(Card attacker)
        {
            if (_attackDamageFrames.Count > 0)
            {
                AttackDamageFrame f = _attackDamageFrames.Peek();
                if (attacker == null || f.Attacker == null || ReferenceEquals(f.Attacker, attacker))
                {
                    f.IgnoreBoostIconsAndAbilities = true;
                    return;
                }
            }
            _pendingIgnoreBoostAttacker = attacker;
        }

        /// <summary>구간41 E2 — 이번 공격이 부스트 아이콘·능력을 무시하는가.</summary>
        public bool CurrentAttackIgnoresBoost(Card attacker)
        {
            if (_attackDamageFrames.Count > 0)
            {
                AttackDamageFrame f = _attackDamageFrames.Peek();
                if (f.IgnoreBoostIconsAndAbilities &&
                    (attacker == null || f.Attacker == null || ReferenceEquals(f.Attacker, attacker))) return true;
            }
            return attacker != null && ReferenceEquals(_pendingIgnoreBoostAttacker, attacker);
        }

        /// <summary>구간41 E4 — 공중 개입(42014) 방지량을 부스트 공개 뒤 최종 공격 피해에 예약한다.</summary>
        public void ReserveAerialInterventionForCurrentAttack(Card attacker, int amount)
        {
            if (amount <= 0) return;
            if (_attackDamageFrames.Count > 0)
            {
                AttackDamageFrame f = _attackDamageFrames.Peek();
                if (attacker == null || f.Attacker == null || ReferenceEquals(f.Attacker, attacker))
                {
                    f.AerialInterventionPrevent += amount;
                    return;
                }
            }
            _pendingAerialInterventionAttacker = attacker;
            _pendingAerialInterventionPrevent += amount;
        }

        /// <summary>구간41 E4 — 예약된 공중 개입 방지량을 꺼내 비운다.</summary>
        public int ConsumeAerialInterventionForCurrentAttack(Card attacker)
        {
            int total = 0;
            if (_attackDamageFrames.Count > 0)
            {
                AttackDamageFrame f = _attackDamageFrames.Peek();
                if (attacker == null || f.Attacker == null || ReferenceEquals(f.Attacker, attacker))
                {
                    total += f.AerialInterventionPrevent;
                    f.AerialInterventionPrevent = 0;
                }
            }
            if (attacker != null && ReferenceEquals(_pendingAerialInterventionAttacker, attacker))
            {
                total += _pendingAerialInterventionPrevent;
                _pendingAerialInterventionAttacker = null;
                _pendingAerialInterventionPrevent = 0;
            }
            return total;
        }

        /// <summary>구간41 E4 — 방어 창 표시용 예약 방지량.</summary>
        public int CurrentAerialInterventionPrevent(Card attacker)
        {
            int total = 0;
            if (_attackDamageFrames.Count > 0)
            {
                AttackDamageFrame f = _attackDamageFrames.Peek();
                if (attacker == null || f.Attacker == null || ReferenceEquals(f.Attacker, attacker))
                    total += f.AerialInterventionPrevent;
            }
            if (attacker != null && ReferenceEquals(_pendingAerialInterventionAttacker, attacker))
                total += _pendingAerialInterventionPrevent;
            return total;
        }

        /// <summary>구간42 E2 — 긁힌 것도 아님 방지량을 부스트 공개 뒤 최종 공격 피해에 예약한다.</summary>
        public void ReserveBarelyScratchForCurrentAttack(Card attacker, int amount)
        {
            if (amount <= 0) return;
            if (_attackDamageFrames.Count > 0)
            {
                AttackDamageFrame f = _attackDamageFrames.Peek();
                if (attacker == null || f.Attacker == null || ReferenceEquals(f.Attacker, attacker))
                {
                    f.BarelyScratchPrevent += amount;
                    return;
                }
            }
            _pendingBarelyScratchAttacker = attacker;
            _pendingBarelyScratchPrevent += amount;
        }

        /// <summary>구간42 E2 — 예약된 긁힌 것도 아님 방지량을 꺼내 비운다.</summary>
        public int ConsumeBarelyScratchForCurrentAttack(Card attacker)
        {
            int total = 0;
            if (_attackDamageFrames.Count > 0)
            {
                AttackDamageFrame f = _attackDamageFrames.Peek();
                if (attacker == null || f.Attacker == null || ReferenceEquals(f.Attacker, attacker))
                {
                    total += f.BarelyScratchPrevent;
                    f.BarelyScratchPrevent = 0;
                }
            }
            if (attacker != null && ReferenceEquals(_pendingBarelyScratchAttacker, attacker))
            {
                total += _pendingBarelyScratchPrevent;
                _pendingBarelyScratchAttacker = null;
                _pendingBarelyScratchPrevent = 0;
            }
            return total;
        }

        /// <summary>구간43 E1 — 마법 장벽 방지량을 부스트 공개 뒤 최종 공격 피해에 예약한다.</summary>
        public void ReserveMagicBarrierForCurrentAttack(Card attacker, int amount)
        {
            if (amount <= 0) return;
            if (_attackDamageFrames.Count > 0)
            {
                AttackDamageFrame f = _attackDamageFrames.Peek();
                if (attacker == null || f.Attacker == null || ReferenceEquals(f.Attacker, attacker))
                {
                    f.MagicBarrierPrevent += amount;
                    return;
                }
            }
            _pendingMagicBarrierAttacker = attacker;
            _pendingMagicBarrierPrevent += amount;
        }

        /// <summary>구간43 E1 — 예약된 마법 장벽 방지량을 꺼내 비운다.</summary>
        public int ConsumeMagicBarrierForCurrentAttack(Card attacker)
        {
            int total = 0;
            if (_attackDamageFrames.Count > 0)
            {
                AttackDamageFrame f = _attackDamageFrames.Peek();
                if (attacker == null || f.Attacker == null || ReferenceEquals(f.Attacker, attacker))
                {
                    total += f.MagicBarrierPrevent;
                    f.MagicBarrierPrevent = 0;
                }
            }
            if (attacker != null && ReferenceEquals(_pendingMagicBarrierAttacker, attacker))
            {
                total += _pendingMagicBarrierPrevent;
                _pendingMagicBarrierAttacker = null;
                _pendingMagicBarrierPrevent = 0;
            }
            return total;
        }

        /// <summary>구간42 E5 — 현재 공격 프레임의 피격 캐릭터를 기록한다(리다이렉트 뒤 갱신 가능).</summary>
        public void MarkAntiRegenTarget(Card target)
        {
            if (_attackDamageFrames.Count == 0) return;
            AttackDamageFrame f = _attackDamageFrames.Peek();
            if (f.AntiRegenAttacker == null) return;
            f.AntiRegenTarget = target != null && target.Def != null &&
                target.Def.Kind != CardType.Villain ? target : null;
        }

        /// <summary>구간42 E5 — 재생 방지 광선으로 이 캐릭터의 본문이 지금 무효인가.
        /// 방어자가 선언되면 원래 대상 대신 방어자가 피격 캐릭터다.</summary>
        public bool W74AntiRegenBlanked(Card c)
        {
            if (c == null) return false;
            foreach (AttackDamageFrame f in _attackDamageFrames)
            {
                if (f.AntiRegenAttacker == null) continue;
                if (f.AntiRegenTarget == c) return true;
                if (LastDefendingCharacter == c && _attackDamageFrames.Peek() == f) return true;
            }
            return false;
        }

        /// <summary>AttackPlayer 안에서 직접 제시해 사용한 모킹버드 — 이 프레임의 피해를 전부 방지한다.</summary>
        public void PreventCurrentAttackDamage(Card attacker)
        {
            if (_attackDamageFrames.Count == 0) return;
            AttackDamageFrame frame = _attackDamageFrames.Peek();
            if (frame.Attacker == null) frame.Attacker = attacker;
            frame.PreventAllDamage = true;
        }

        /// <summary>
        /// 구간5 재검수 — 공격 개시 시점(스파이더센스와 같은 시점, 드론 배치·캉 선택·
        /// 약탈자 난입·선제타보다 먼저)에 모킹버드를 제시한다. 사용하면 이 공격의
        /// 피해 전부 방지를 예약하고 true를 돌려주되, <b>공격은 그대로 진행된다</b>
        /// (2026-12-24 정정 — 호출부가 공격을 끝내면 안 된다).
        /// 제시했으면(사용·거절 모두) MockingbirdOfferedThisAttack을 세워
        /// AttackPlayer에서 다시 묻지 않는다.
        /// </summary>
        public bool OfferMockingbirdAtInitiation(Card attacker)
        {
            bool used = OfferMockingbird();
            MockingbirdOfferedThisAttack = true;
            if (used) _mockingbirdPreventPendingAttacker = attacker;
            return used;
        }

        public bool OfferMockingbird()
        {
            if (GameEnded) return false;
            Card mb = Play.FirstOrDefault(c => c.Def.Code == "04004" && !IsTextBlanked(c));
            if (mb == null) return false;
            var opts = BuildPaymentOptions(null).Where(o => o.Value > 0).ToList();
            if (opts.Count == 0) return false;
            var p = new ChoicePrompt
            {
                Title = "모킹버드",
                // 2026-12-24 정정 — 공격 취소가 아니라 이 공격의 모든 피해 방지다.
                // 공격 자체는 그대로 진행된다(부스트·방어 선언·공격 뒤 반응 포함).
                Message = "빌런이 공격을 개시합니다. 자원 1개를 소비하고 모킹버드를 손으로 되돌려 이 공격의 모든 피해를 방지할까요? (공격은 그대로 진행됩니다)",
                PreviewCode = "04004",
                Mode = ChoiceMode.Interrupt,
                CancelLabel = "넘어간다"
            };
            p.Add("사용한다 — 이 공격의 모든 피해 방지", null, "모킹버드 (필드)");
            if (Choose(p) != 0) return false;
            var req = new PaymentRequest
            {
                Title = "모킹버드",
                Message = "아무 자원 1개를 소비합니다.",
                Card = mb.Def,
                Cost = 1,
                CancelLabel = "취소"
            };
            req.Options.AddRange(opts);
            PaymentResult pay = Pay(req);
            if (pay == null || pay.Cancelled) return false;
            if (!PaymentMeets(req, pay)) { Ui.Sound(SoundKind.Deny); return false; }
            ApplyPayment(pay, 1);
            // 웨이브2 재검사 — 손으로 돌아가면 장착물은 버려진다. ResetCard 의
            //  Attachments.Clear()만으로는 장착 카드가 게임에서 사라졌다.
            foreach (Card a in mb.Attachments.ToList()) DiscardAnyInPlay(a, "모킹버드 복귀");
            Play.Remove(mb);
            ResetCard(mb);
            mb.Zone = Zone.Hand;
            EnterHand(Active, mb);
            Say("모킹버드: 손으로 되돌립니다. 이 공격의 모든 피해를 방지합니다. (공격은 그대로 진행됩니다)");
            W92TryAbductReturnedAlly(mb);   // 잔존 근사 19 — 손행도 플레이 이탈이다
            Ui.Animate(AnimKind.Banner, null, "모킹버드!");
            Ui.Sound(SoundKind.Thwart);
            Ui.Refresh();
            Ui.Pause(320);
            return true;
        }

        /// <summary>플레이어 페이즈가 끝날 때 — 골리앗(04013)는 버린다.</summary>
        public void Wave2EndOfPlayerPhase()
        {
            if (GoliathBoosted != null && Play.Contains(GoliathBoosted))
            {
                Card g = GoliathBoosted;
                GoliathBoosted = null;
                DiscardFromPlay(g, "골리앗 (페이즈 끝)");
                Say("골리앗: 페이즈가 끝나 버려집니다.");
            }
            // v3.15.7 — 의료 응급 상환(04164): "턴이 끝날 때 히어로 형태라면 피해 1".
            int medical = Play.Count(c => c.Def != null && c.Def.Code == "04164");
            for (int i = 0; i < medical && Form == Form.Hero && !GameEnded; i++)
            {
                Say("의료 응급 상황: 턴이 끝나 히어로 형태라 피해 1점을 받습니다.");
                HitIdentity(1, "의료 응급 상황");
            }
            // v3.15.17 — 04013 한도는 공용 게이트가 맡는다(Wave2GoliathUsed 제거).
        }

        /// <summary>부가 음모가 격파된 뒤 — 레드 스컬의 부상.</summary>
        public void OnWave2SideSchemeDefeated(Card s)
        {
            if (s == null) return;
            if (!s.Def.Permanent && Scenario != null && Scenario.Setup == "red_skull")
            {
                // 레드 스컬의 부가 음모 덱에서 온 카드는 그 덱의 버린 더미로 돌려둔다.
                if (EncounterDiscard.Contains(s)) EncounterDiscard.Remove(s);
                ToSideSchemeDiscard(s);
            }
        }

        /// <summary>장착 카드 — 레드 스컬의 부상(하수인·빌런 대상).</summary>
        public bool AttachWave2(Card c)
        {
            return false;
        }
    }
}
