using System;
using System.Collections.Generic;
using System.Linq;

namespace MarvelChampionsPC.Engine
{
    /// <summary>
    /// Wave 8 — 아이스맨 영웅 팩(코드 46) 공용 상태·수치·반응 훅.
    /// 카드별 효과는 Wave81Cards.cs, 등록은 Cards/Handlers/Wave81Handlers.cs.
    /// 핵심은 동상(46002) 6장을 따로 빼 두고 적에게 장착/회수하는 수명주기다.
    /// </summary>
    public sealed partial class Game
    {
        // ══════════════════════════════════════════════ 아이덴티티 판정

        public bool W81IsIceman(PlayerState p)
        {
            return p != null && p.HeroDef != null && p.HeroDef.Code == "46001a";
        }

        public PlayerState W81IcemanPlayer()
        {
            return Players.FirstOrDefault(p => p != null && !p.Defeated && W81IsIceman(p));
        }

        /// <summary>46001b 바비 드레이크 — 게임 시작 시 동상 6장을 따로 빼 둔다.</summary>
        public void W81HeroSetup(PlayerState player)
        {
            if (!W81IsIceman(player)) return;
            if (SetAside.Any(c => c.Def != null && c.Def.Code == "46002" && c.Owner == player)) return;
            for (int i = 0; i < 6; i++)
            {
                Card f = NewCard("46002");
                f.Owner = player;
                f.Zone = Zone.SetAside;
                SetAside.Add(f);
            }
            Say("셋업: 동상 업그레이드 6장을 따로 빼 둡니다.");
        }

        // ══════════════════════════════════════════════ 동상(46002)

        public int W81FrostbiteCount(Card enemy)
        {
            if (enemy == null || enemy.Attachments == null) return 0;
            return enemy.Attachments.Count(a => a.Def != null && a.Def.Code == "46002" && !IsTextBlanked(a));
        }

        public bool W81HasFrostbite(Card enemy)
        {
            return enemy != null && enemy.Attachments != null &&
                   enemy.Attachments.Any(a => a.Def != null && a.Def.Code == "46002");
        }

        public int W81FrostbiteInPlay()
        {
            return Enemies.Sum(e => e.Attachments.Count(a => a.Def != null && a.Def.Code == "46002"));
        }

        public int W81SetAsideFrostbite()
        {
            return SetAside.Count(c => c.Def != null && c.Def.Code == "46002");
        }

        /// <summary>
        /// 따로 빼 둔 동상 1장을 적에게 장착한다. 장착에 성공하면 true.
        /// 장착 뒤 46024 다혈질 강제 반응(피해 1)을 처리한다.
        /// </summary>
        public bool W81AttachFrostbite(Card enemy, string source)
        {
            if (enemy == null || GameEnded) return false;
            if (!Enemies.Contains(enemy)) return false;
            Card f = SetAside.FirstOrDefault(c => c.Def != null && c.Def.Code == "46002");
            if (f == null)
            {
                Say($"{source}: 따로 빼 둔 동상이 없어 장착할 수 없습니다.");
                return false;
            }
            SetAside.Remove(f);
            ResetCard(f);
            f.Zone = Zone.Play;
            f.Host = enemy;
            enemy.Attachments.Add(f);
            Say($"{source}: {enemy.Name}에게 동상을 장착합니다. (암약 -1 · 공격 -1)");
            Ui.Refresh();
            // 46024 다혈질 — 강제 반응: 동상을 장착한 뒤 피해 1.
            PlayerState ice = f.Owner ?? W81IcemanPlayer();
            if (ice != null && !GameEnded)
            {
                Card obl = ice.Play.FirstOrDefault(c => c.Def != null && c.Def.Code == "46024" && !IsTextBlanked(c));
                if (obl != null)
                {
                    using (As(ice))
                    {
                        Say("다혈질: 동상을 장착해 피해 1점을 받습니다.");
                        DealDamage(ice.Identity, 1, false, "다혈질");
                    }
                }
            }
            Ui.Refresh();
            return true;
        }

        /// <summary>46002 강제 반응 — 장착된 적이 활성화하거나 플레이를 떠나면 동상을 따로 빼 둔다.</summary>
        public void W81ReturnFrostbites(Card enemy, string reason)
        {
            if (enemy == null || enemy.Attachments == null) return;
            var list = enemy.Attachments.Where(a => a.Def != null && a.Def.Code == "46002").ToList();
            foreach (Card f in list)
            {
                enemy.Attachments.Remove(f);
                ResetCard(f);
                f.Host = null;
                f.Zone = Zone.SetAside;
                if (!SetAside.Contains(f)) SetAside.Add(f);
            }
            if (list.Count > 0)
            {
                Say($"동상: {Josa.Iga(enemy.Name)} {reason} 동상 {list.Count}장을 따로 빼 둡니다.");
                Ui.Refresh();
            }
        }

        /// <summary>동상이 주는 적 공격/암약 감소(장착 수만큼, 본문 무효 제외).</summary>
        public int W81EnemyStatPenalty(Card enemy)
        {
            return W81FrostbiteCount(enemy);
        }

        // ══════════════════════════════════════════════ "얼어붙어라!" · 극저온 지각

        /// <summary>
        /// 46001a "얼어붙어라!" 난입 — 아이스맨이 적에게 기본 공격/방어를 할 때 제시한다.
        /// 난입은 선택이므로 선택 창을 띄운다. 장착하면 46005 극저온 지각 반응을 제시한다.
        /// </summary>
        public void W81OfferFreeze(Card enemy)
        {
            PlayerState ice = W81IcemanPlayer();
            if (ice == null || enemy == null || GameEnded) return;
            if (ice.Form != Form.Hero || ice.Identity == null) return;
            if (IsTextBlanked(ice.Identity)) return;
            if (W81SetAsideFrostbite() <= 0) return;
            if (!Enemies.Contains(enemy)) return;
            using (As(ice))
            {
                var p = new ChoicePrompt
                {
                    Title = "\"얼어붙어라!\"",
                    Message = $"{enemy.Name}에게 따로 빼 둔 동상 1장을 장착하시겠습니까? (암약 -1 · 공격 -1)",
                    CancelLabel = "장착하지 않음"
                };
                p.Add("동상 장착", enemy, "아이스맨 난입");
                int i = Choose(p);
                if (i < 0 || i >= p.Options.Count) return;
                if (W81AttachFrostbite(enemy, "\"얼어붙어라!\""))
                    W81OfferCryokineticPerception(ice);
            }
        }

        /// <summary>46005 극저온 지각 — "얼어붙어라!" 해결 뒤 소진 → 1장 뽑고 [[얼음]]이면 준비.</summary>
        public void W81OfferCryokineticPerception(PlayerState ice)
        {
            if (ice == null || GameEnded) return;
            Card perc = ice.Play.FirstOrDefault(c => c.Def != null && c.Def.Code == "46005" &&
                                                     !c.Exhausted && !IsTextBlanked(c));
            if (perc == null) return;
            using (As(ice))
            {
                var p = new ChoicePrompt
                {
                    Title = "극저온 지각",
                    Message = "극저온 지각을 소진해 카드 1장을 뽑으시겠습니까? [[얼음]] 카드면 아이스맨을 준비시킵니다.",
                    CancelLabel = "사용하지 않음"
                };
                p.Add("소진하고 뽑기", perc, "히어로 반응");
                int i = Choose(p);
                if (i < 0 || i >= p.Options.Count) return;
                perc.Exhausted = true;
                int before = Hand.Count;
                DrawToHand(1);
                Card drawn = Hand.Count > before ? Hand[Hand.Count - 1] : null;
                if (drawn != null && HasTrait(drawn, "Ice"))
                {
                    Say($"극저온 지각: 뽑은 '{drawn.Name}'에 [[얼음]] 특성이 있어 아이스맨을 준비시킵니다.");
                    TryReady(ice.Identity, "극저온 지각", ice);
                }
                Ui.Refresh();
            }
        }

        // ══════════════════════════════════════════════ 형태 전환 반응

        /// <summary>
        /// 형태 전환 뒤 — 46001b 진정하기(일상으로 바꾼 뒤) · 46006 아이스 슬라이드(일상으로 바꾼 뒤 섞기).
        /// </summary>
        public void W81AfterFormChange(PlayerState player, bool toAlterEgo)
        {
            if (player == null || GameEnded || !toAlterEgo) return;
            // 46006 아이스 슬라이드 — 강제 반응: 일상 형태로 바꾼 뒤 덱에 섞는다.
            Card slide = player.Play.FirstOrDefault(c => c.Def != null && c.Def.Code == "46006");
            if (slide != null && !IsTextBlanked(slide))
            {
                player.Play.Remove(slide);
                ResetCard(slide);
                slide.Host = null;
                slide.Zone = Zone.Deck;
                player.Deck.Add(slide);
                Shuffle(player.Deck);
                Say("아이스 슬라이드: 일상 형태로 바꿔 덱에 섞어 넣습니다.");
                RecalcIdentityFor(player);
                Ui.Refresh();
            }
            // 46001b 진정하기 — 반응: 이 형태로 바꾼 뒤 동상 수만큼 [[얼음]] 카드를 버린 더미에서 덱에 섞는다.
            if (!W81IsIceman(player) || player.Identity == null || IsTextBlanked(player.Identity)) return;
            int n = W81FrostbiteInPlay();
            if (n <= 0) return;
            using (As(player))
            {
                var cands = Discard.Where(c => c.Def != null && HasTrait(c, "Ice")).ToList();
                if (cands.Count == 0) return;
                var prompt = new ChoicePrompt
                {
                    Title = "진정하기",
                    Message = $"버린 더미에서 [[얼음]] 카드 최대 {n}장을 덱에 섞어 넣으시겠습니까? (동상 {n}장)",
                    CancelLabel = "섞지 않음"
                };
                prompt.Add("섞어 넣기", player.Identity, "바비 드레이크 반응");
                int i = Choose(prompt);
                if (i < 0 || i >= prompt.Options.Count) return;
                int moved = 0;
                while (moved < n)
                {
                    cands = Discard.Where(c => c.Def != null && HasTrait(c, "Ice")).ToList();
                    if (cands.Count == 0) break;
                    Card pick = cands.Count == 1 ? cands[0] : PickCharacter("진정하기 — 덱에 섞을 [[얼음]] 카드", cands);
                    if (pick == null) break;
                    Discard.Remove(pick);
                    ResetCard(pick);
                    pick.Zone = Zone.Deck;
                    Deck.Add(pick);
                    moved++;
                    Say($"진정하기: {Josa.QEul(pick.Name)} 덱에 섞어 넣습니다.");
                }
                if (moved > 0) Shuffle(Deck);
                Ui.Refresh();
            }
        }

        private void RecalcIdentityFor(PlayerState player)
        {
            using (As(player)) { RecalcIdentity(); }
        }

        // ══════════════════════════════════════════════ 적 활성화 · 이탈

        /// <summary>
        /// 적 활성화 직전 — 46007 완전 동결 강제 난입이면 활성화를 취소하고 true.
        /// 취소 뒤 동상 1장을 그 적에게 장착한다.
        /// </summary>
        public bool W81FrozenSolidCancelsActivation(Card enemy)
        {
            if (enemy == null || enemy.Attachments == null || GameEnded) return false;
            Card solid = enemy.Attachments.FirstOrDefault(a => a.Def != null && a.Def.Code == "46007" && !IsTextBlanked(a));
            if (solid == null) return false;
            enemy.Attachments.Remove(solid);
            DiscardPlayerCard(solid);
            Say($"완전 동결: {enemy.Name}의 활성화를 취소하고 완전 동결을 버립니다.");
            Ui.Refresh();
            W81AttachFrostbite(enemy, "완전 동결");
            return true;
        }

        /// <summary>적 활성화가 끝난 뒤 — 동상을 따로 빼 둔다(46002 강제 반응).</summary>
        public void W81AfterEnemyActivation(Card enemy)
        {
            W81ReturnFrostbites(enemy, "활성화해");
        }

        /// <summary>적이 플레이 영역을 떠날 때 — 동상을 따로 빼 둔다(46002 강제 반응).</summary>
        public void W81EnemyLeavesPlay(Card enemy)
        {
            W81ReturnFrostbites(enemy, "플레이 영역을 떠나");
        }

        // ══════════════════════════════════════════════ 얼음 벽(46008)

        /// <summary>
        /// 46008 얼음 벽 강제 난입 — 아이덴티티가 적 공격으로 받을 피해를 벽에 놓는다.
        /// 벽에 피해가 8점 이상 쌓이면 버리고 공격한 적에게 동상을 장착한다.
        /// 피해를 전부 대신 받았으면 true(원래 피해는 0).
        /// 사용자 결정(2026-12-13) — 강인함이 얼음 벽보다 먼저 소모된다. 아이덴티티가
        /// 강인함 상태면 벽은 받지 않고 false를 돌려, DealDamage의 강인함 처리가
        /// 피해를 전부 방지하게 한다. 강인함이 없을 때만 벽이 대신 받는다.
        /// </summary>
        public bool W81IceWallAbsorbs(PlayerState player, Card attacker, int amount)
        {
            if (player == null || amount <= 0 || GameEnded) return false;
            if (player.Identity != null && player.Identity.Tough) return false;
            Card wall = player.Play.FirstOrDefault(c => c.Def != null && c.Def.Code == "46008" && !IsTextBlanked(c));
            if (wall == null) return false;
            wall.Damage += amount;
            Say($"얼음 벽: {Josa.Iga(player.IdentityName)} 받을 피해 {amount}점을 대신 놓습니다. (벽에 피해 {wall.Damage}점)");
            Ui.Refresh();
            if (wall.Damage >= 8)
            {
                player.Play.Remove(wall);
                DiscardPlayerCard(wall);
                Say("얼음 벽: 피해가 8점 이상 쌓여 얼음 벽을 버립니다.");
                Ui.Refresh();
                if (attacker != null) W81AttachFrostbite(attacker, "얼음 벽");
            }
            return true;
        }

        /// <summary>플레이어 카드를 소유자의 버린 더미로 보낸다(장착 해제 포함).</summary>
        public void DiscardPlayerCard(Card c)
        {
            if (c == null) return;
            // 2026-12-15 의무 감사 — 의무 등 조우 카드는 플레이어 버린 더미가 아니라
            // 조우 버린 더미로 간다(46024·48026·49027·50029가 플레이어 덱에 섞이던 문제).
            if (c.Def != null && c.Def.Faction == Faction.Encounter)
            {
                DiscardAttachmentsOf(c);
                RemoveCardFromAllZones(c);
                ResetCard(c);
                c.FaceDown = false;
                c.Zone = Zone.Play;
                ToEncounterDiscard(c);
                // 봇 검수 — 로버트 켈리가 이 경로로 플레이를 떠나도 패배 판정을 한다.
                if (c.Def.Code == "32066") W6CheckKelly();
                Ui.Refresh();
                return;
            }
            // v3.16.14 — 위장 조직(50028): 조우 효과로 조종 카드가 버려질 때 대신 버린다.
            if (InEncounterEffect && c.Def != null && c.Def.Code != "50028" &&
                Players.Any(p => p != null && p.Play.Contains(c)) &&
                W91FrontOrganizationRedirect(c))
                return;
            PlayerState owner = c.Owner ?? Players.FirstOrDefault(p => p.Play.Contains(c)) ?? Active;
            // 봇 검수 — 닉 퓨리 시니어 라운드 종료 버리기 등에서 장착물이 고아가 됐다.
            DiscardAttachmentsOf(c);
            RemoveCardFromAllZones(c);
            ResetCard(c);
            c.FaceDown = false;
            c.Zone = Zone.Discard;
            if (owner != null && !owner.Discard.Contains(c)) owner.Discard.Add(c);
            Ui.Refresh();
        }

        // ══════════════════════════════════════════════ 자원(46004 · 46023)

        /// <summary>
        /// 46004 파워 벨트 히어로 자원(소진 → [[얼음]] 카드용 [wild])과
        /// 46023/13024 우리 모두의 힘(기본 카드 비용 지불 시 자원 2배).
        /// </summary>
        public void W81AddResourceOptions(List<ResourceOption> opts, Card playing)
        {
            if (opts == null || GameEnded) return;
            // 46023 우리 모두의 힘 — 기본(회색) 카드 비용을 낼 때 이 카드의 자원이 2배.
            if (playing != null && playing.Def != null && playing.Def.Faction == Faction.Basic)
            {
                foreach (ResourceOption o in opts)
                {
                    if (o.Source == "hand" && o.Card != null && o.Card.Def != null &&
                        (o.Card.Def.Code == "46023" || o.Card.Def.Code == "13024") && o.Value > 0)
                        o.Value *= 2;
                }
            }
            // 46004 파워 벨트 — 히어로 자원: 소진 → [[얼음]] 카드에 쓸 [wild] 1.
            if (playing == null || playing.Def == null || !HasTrait(playing, "Ice")) return;
            if (Form != Form.Hero) return;
            Card belt = Play.FirstOrDefault(c => c.Def != null && c.Def.Code == "46004" &&
                                                 !c.Exhausted && !IsTextBlanked(c));
            if (belt == null) return;
            opts.Add(new ResourceOption
            {
                Id = "w81belt:" + belt.Uid,
                Label = "파워 벨트 ([wild] 1 · [[얼음]] 전용)",
                Type = "wild",
                Value = 1,
                Card = belt,
                Source = "w81belt"
            });
        }

        public void W81ResourceUsed(Card c, string source)
        {
            if (c == null) return;
            if (source == "w81belt")
            {
                c.Exhausted = true;
                Say("파워 벨트: 소진해 [wild] 자원 1개를 생성합니다.");
                Ui.Refresh();
            }
        }

        // ══════════════════════════════════════════════ 압박 유지(46018)

        /// <summary>46018 격파 뒤 단계 끝까지 [[공격]] 이벤트 피해 +1이 켜진 단계 번호.</summary>
        public int W81AttackEventBonusPhase = -1;
        public int W81AttackEventBonusCount;

        public void W81PhaseReset()
        {
            W81AttackEventBonusCount = 0;
            W81AttackEventBonusPhase = -1;
        }

        /// <summary>DealDamage에서 [[공격]] 이벤트 피해에 더할 보정.</summary>
        public int W81AttackEventDamageBonus(Card target)
        {
            if (W81AttackEventBonusCount <= 0) return 0;
            if (ResolvingEventCard == null || !HasTrait(ResolvingEventCard, "Attack")) return 0;
            if (target == null || !Enemies.Contains(target)) return 0;
            return W81AttackEventBonusCount;
        }

        // ══════════════════════════════════════════════ 섀도우캣(46019) 아이콘 무효

        /// <summary>라운드 끝까지 아이콘을 잃은 부가 음모와 그 라운드.</summary>
        public readonly Dictionary<Card, int> W81SchemeIconsSuppressed = new Dictionary<Card, int>();

        public bool W81SchemeIconsLost(Card scheme)
        {
            if (scheme == null) return false;
            int round;
            return W81SchemeIconsSuppressed.TryGetValue(scheme, out round) && round == Round;
        }

        // ══════════════════════════════════════════════ 기습 동작(46015)

        /// <summary>이번 기본 공격에 기습 동작을 쓴 대상(격파 시 준비 판정용).</summary>
        public Card W81SurpriseMoveTarget;
        public PlayerState W81SurpriseMovePlayer;

        /// <summary>
        /// 46015 기습 동작 히어로 난입 — 업그레이드가 장착된 적에게 기본 공격할 때
        /// 손에서 제시하고, 쓰면 +2를 돌려준다(카드 비용 지불은 손패 난입 공용 경로가 맡는다).
        /// </summary>
        public int W81OfferSurpriseMove(Card target)
        {
            W81SurpriseMoveTarget = null;
            W81SurpriseMovePlayer = null;
            if (target == null || GameEnded || Form != Form.Hero) return 0;
            if (target.Attachments == null || !target.Attachments.Any(a => a.Def != null &&
                    (a.Def.Kind == CardType.Upgrade))) return 0;
            Card card = Hand.FirstOrDefault(c => c.Def != null && c.Def.Code == "46015");
            if (card == null) return 0;
            // 비용 1을 낼 수 있어야 한다(자원 카드/생성 자원 합계).
            if (BuildPaymentOptions(card).Sum(o => o.Value) < 1) return 0;
            var p = new ChoicePrompt
            {
                Title = "기습 동작",
                Message = $"기습 동작(비용 1)을 플레이해 이번 기본 공격에 공격 +2를 얻으시겠습니까? {Josa.Eul(target.Name)} 격파하면 히어로를 준비시킵니다.",
                CancelLabel = "플레이하지 않음"
            };
            p.Add("기습 동작 플레이", card, "히어로 난입");
            int i = Choose(p);
            if (i < 0 || i >= p.Options.Count) return 0;
            if (!PayThenDiscard(card, "기습 동작", ComputeCost(card.Def))) return 0;
            W81SurpriseMoveTarget = target;
            W81SurpriseMovePlayer = Active;
            Say("기습 동작: 이번 기본 공격에 공격 +2를 얻습니다.");
            Ui.Refresh();
            return 2;
        }

        /// <summary>기본 공격 뒤 — 기습 동작으로 격파했으면 히어로를 준비시킨다.</summary>
        public void W81AfterBasicAttack(Card target)
        {
            if (W81SurpriseMoveTarget == null) return;
            Card t = W81SurpriseMoveTarget;
            PlayerState pl = W81SurpriseMovePlayer;
            W81SurpriseMoveTarget = null;
            W81SurpriseMovePlayer = null;
            if (target != t || pl == null || GameEnded) return;
            bool defeated = !Enemies.Contains(t);
            if (!defeated) return;
            using (As(pl))
            {
                Say("기습 동작: 적을 격파해 히어로를 준비시킵니다.");
                TryReady(pl.Identity, "기습 동작", pl);
            }
            Ui.Refresh();
        }

        // ══════════════════════════════════════════════ 제압 사격(46014)

        /// <summary>하수인이 격파될 때 — 제압 사격이 장착돼 있었으면 소유 히어로를 2 치료(선택).</summary>
        public void W81SuppressingFireOnMinionDefeat(Card minion)
        {
            if (minion == null || minion.Attachments == null || GameEnded) return;
            Card sup = minion.Attachments.FirstOrDefault(a => a.Def != null && a.Def.Code == "46014" && !IsTextBlanked(a));
            if (sup == null) return;
            PlayerState owner = sup.Owner ?? Players.FirstOrDefault(p => p.Play.Contains(sup)) ?? W81IcemanPlayer();
            if (owner == null || owner.Form != Form.Hero || owner.Identity == null) return;
            // "당신이 공격해 격파할 때" — 격파 공로가 소유 플레이어이고 공격 중일 때만(구간46 E8).
            if (GmwCurrentStrikeAttacker == null || GmwCurrentStrikeAttacker != owner.Identity) return;
            PlayerState credit = CurrentDefeatCredit();
            if (credit != null && credit != owner) return;
            using (As(owner))
            {
                var p = new ChoicePrompt
                {
                    Title = "제압 사격",
                    Message = $"{Josa.Eul(minion.Name)} 격파했습니다. 히어로를 피해 2점 치료하시겠습니까?",
                    CancelLabel = "치료하지 않음"
                };
                p.Add("2점 치료", sup, "히어로 난입");
                int i = Choose(p);
                if (i < 0 || i >= p.Options.Count) return;
                Heal(owner.Identity, 2);
                Say("제압 사격: 히어로를 피해 2점 치료합니다.");
                Ui.Refresh();
            }
        }

        // ══════════════════════════════════════════════ 눈 클론(46003) · 샤크걸(46012)

        /// <summary>눈 클론은 업그레이드를 장착할 수 없다.</summary>
        public bool W81CannotHaveUpgrades(Card ally)
        {
            return ally != null && ally.Def != null && ally.Def.Code == "46003" && !IsTextBlanked(ally);
        }

        /// <summary>눈 클론은 저지 수치가 없어(—) 기본 저지를 할 수 없다.</summary>
        public bool W81CannotThwart(Card ally)
        {
            return ally != null && ally.Def != null && ally.Def.Code == "46003";
        }

        /// <summary>샤크걸 공격 보정 — 대상 적의 업그레이드 수만큼 +1.</summary>
        public int W81SharkGirlAtkBonus(Card ally, Card target)
        {
            if (ally == null || ally.Def == null || ally.Def.Code != "46012" || IsTextBlanked(ally)) return 0;
            if (target == null || target.Attachments == null) return 0;
            return target.Attachments.Count(a => a.Def != null && a.Def.Kind == CardType.Upgrade);
        }

        /// <summary>눈 클론 결과 피해 감소 — 동상이 장착된 적을 공격한 뒤 1 덜 받는다.</summary>
        public int W81SnowCloneConsequentialReduction(Card ally, Card target)
        {
            if (ally == null || ally.Def == null || ally.Def.Code != "46003" || IsTextBlanked(ally)) return 0;
            return W81HasFrostbite(target) ? 1 : 0;
        }
    }
}
