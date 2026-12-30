using System;
using System.Collections.Generic;
using System.Linq;

namespace MarvelChampionsPC.Engine
{
    /// <summary>
    /// v3.16.10 (Wave 8-3) — 에이지 오브 아포칼립스 조우 카드의 효과 본체.
    /// 규칙 상태·셋업은 Wave83.cs, 등록은 Cards/Handlers/Wave83Handlers.cs 가 맡는다.
    /// </summary>
    public sealed partial class Game
    {
        // ══════════════════════════════════════════════════════ 공용 도우미

        /// <summary>덱 맨 위 n장을 버린다(버린 카드 수를 돌려준다).</summary>
        public int W83DiscardTop(int n, string source)
        {
            int done = 0;
            for (int i = 0; i < n; i++)
            {
                if (Deck.Count == 0 && !RefillPlayerDeckIfEmpty()) break;
                if (Deck.Count == 0) break;
                Card c = TopDiscardCandidate();   // 봇 검수(별건) — 공용 덱 위 버리기(거울의 미로·재순환·반응)
                if (c == null) break;
                done++;
            }
            if (done > 0) Say($"{source}: 덱 맨 위 {done}장을 버립니다.");
            return done;
        }

        /// <summary>손에서 카드 1장을 고르게 하고 버린다.</summary>
        public Card W83DiscardOneFromHand(string title)
        {
            if (Hand.Count == 0) { Say($"{title}: 손에 카드가 없습니다."); return null; }
            var p = new ChoicePrompt { Title = title, Message = "손에서 카드 1장을 버립니다.", Cancelable = false };
            foreach (Card c in Hand) p.Add(c.Name + (c.Def != null && c.Def.Kind == CardType.Resource ? " (자원)" : ""), null, null, true);
            int idx = Choose(p);
            if (idx < 0 || idx >= Hand.Count) idx = 0;
            Card pick = Hand[idx];
            DiscardFromHand(pick, title);
            return pick;
        }

        /// <summary>아이덴티티 전용 업그레이드/서포트 1장을 버린다(가능하면).</summary>
        public void W83DiscardUpgradeOrSupport(string title)
        {
            var pool = Play.Where(c => c.Def != null && !c.Def.Permanent &&
                (c.Def.Kind == CardType.Upgrade || c.Def.Kind == CardType.Support) &&
                c.Def.Code != "45171a" && c.Def.Code != "45171b").ToList();   // 임무 팀은 버릴 수 없다 · 영속 제외
            if (pool.Count == 0) { Say($"{title}: 버릴 업그레이드·서포트가 없습니다."); return; }
            Card pick = pool.Count == 1 ? pool[0] : PickCharacter(title + " — 버릴 카드", pool, true);
            if (pick != null) DiscardFromPlay(pick, title);
        }

        /// <summary>
        /// 특정 빌런을 당신에게 활성화시킨다(활성 빌런이 아니어도).
        /// 웨이브8 검수 A — 활성 카운터 위치는 건드리지 않는다. 활성화 뒤 메인 음모 1B
        /// 강제 반응이 현재 활성 위치에서 다음 빌런으로 카운터를 옮긴다.
        /// </summary>
        public void W83ActivateHorsemanAgainstActive(Card v, string source)
        {
            if (v == null || GameEnded) return;
            Card saved = Villain;
            Villain = v;
            Say($"{source}: {Josa.Iga(v.Name)} {Active.Label}에게 활성화합니다.");
            using (As(Active)) VillainActivation();
            Villain = IsFourHorsemen && W83ActiveHorseman != null ? W83ActiveHorseman : saved;
            Ui.Refresh();
        }

        /// <summary>플레이에 있는 네메시스 하수인인가(어느 플레이어의 네메시스든).</summary>
        public bool W83IsNemesisMinion(Card m)
        {
            if (m == null || m.Def == null) return false;
            if (m.Def.Set != null && m.Def.Set.EndsWith("_nemesis", StringComparison.Ordinal)) return true;
            return Players.Any(p => p.HeroDeck != null &&
                CardDatabase.NemesisSet(p.HeroDeck.Key).Contains(m.Def.Code));
        }

        // ══════════════════════════════════════════════════════ 우누스 · 인피니트

        /// <summary>45065 인피니트 사냥꾼 — 동료 1명에게 피해 3.</summary>
        public void W83InfiniteHunter()
        {
            var allies = Play.Where(c => c.Def != null && c.Def.Kind == CardType.Ally).ToList();
            if (allies.Count == 0) { Say("인피니트 사냥꾼: 동료가 없어 피해를 주지 않습니다."); return; }
            Card pick = allies.Count == 1 ? allies[0] : PickCharacter("인피니트 사냥꾼 — 피해 3점을 줄 동료", allies, true);
            if (pick != null) DealDamage(pick, 3, false, "인피니트 사냥꾼");
            Ui.Refresh();
        }

        /// <summary>
        /// 45067 인피니트 프렐레이트 — 유전자 풀 눈금(3 강인함·6 피해 3 치료·9 추가 부스트)을
        /// 이번 활성화에 적용한 뒤 우누스가 당신에게 활성화한다.
        /// 추가 부스트는 활성화 전에 줘야 하므로 눈금 효과를 먼저 해결한다.
        /// </summary>
        public void W83InfinitePrelate()
        {
            if (Villain == null) return;
            int t = GenePoolThreat;
            if (t >= 3) { AddStatus(Villain, Status.Tough, "강인함"); Say("인피니트 프렐레이트: 유전자 풀 3 이상 — 우누스가 강인함을 얻습니다."); }
            if (t >= 6) { Heal(Villain, 3); Say("인피니트 프렐레이트: 유전자 풀 6 이상 — 우누스의 피해 3점을 치료합니다."); }
            if (t >= 9) { VillainExtraBoostCards += 1; Say("인피니트 프렐레이트: 유전자 풀 9 이상 — 이번 활성화에 부스트 카드를 1장 더 줍니다."); }
            W83ActivateHorsemanAgainstActive(Villain, "인피니트 프렐레이트");
            Ui.Refresh();
        }

        /// <summary>45076 어두운 계획 — 추격 카운터 1, 카운터가 있으면 빌런 암약.</summary>
        public void W83DarkDesigns()
        {
            W83AddPursuitCounter(1, "어두운 계획");
            if (GameEnded) return;
            Card env = W83PursuitEnv;
            if (env != null && env.Counters > 0 && Villain != null) VillainScheming("어두운 계획");
            Ui.Refresh();
        }

        /// <summary>45077 시니스터의 일격 — 추격 카운터 1 뒤 일상=쇄도 / 히어로=빌런 공격.</summary>
        public void W83SinisterStrike(Card card)
        {
            W83AddPursuitCounter(1, "시니스터의 일격");
            if (GameEnded) return;
            Card env = W83PursuitEnv;
            if (env == null || env.Counters <= 0) { Ui.Refresh(); return; }
            if (Form == Form.AlterEgo)
            {
                Say("시니스터의 일격 (일상): 이 카드는 쇄도를 얻습니다.");
                Surge(card != null ? card.Name : "시니스터의 일격");
            }
            else
            {
                VillainAttacks("시니스터의 일격");
            }
            Ui.Refresh();
        }

        /// <summary>45078 사악한 동맹 — 네메시스 하수인 활성화, 없으면 추격 카운터 3.</summary>
        public void W83EvilAlliance()
        {
            var nem = Minions.Where(W83IsNemesisMinion).ToList();
            if (nem.Count == 0)
            {
                W83AddPursuitCounter(3, "사악한 동맹");
                Ui.Refresh();
                return;
            }
            foreach (Card m in nem)
            {
                if (GameEnded) return;
                Say($"사악한 동맹: 네메시스 하수인 {Josa.QIga(m.Name)} 활성화합니다.");
                using (As(Active)) MinionActivation(m);
            }
            Ui.Refresh();
        }

        /// <summary>45079 안전한 곳은 없다 — 추격 카운터 1, 카운터가 있으면 업그레이드/서포트 버리기.</summary>
        public void W83NowhereIsSafe()
        {
            W83AddPursuitCounter(1, "안전한 곳은 없다");
            Card env = W83PursuitEnv;
            if (env != null && env.Counters > 0) W83DiscardUpgradeOrSupport("안전한 곳은 없다");
            Ui.Refresh();
        }

        /// <summary>45080 다가오는 것 — 일상 행동: 아이덴티티 전용 카드를 버리고 이 카드를 버린다.</summary>
        public void W83DrawingNearAction(Card card)
        {
            if (Form != Form.AlterEgo) { Say("다가오는 것은 일상 행동입니다."); Ui.Sound(SoundKind.Deny); return; }
            var pool = Hand.Where(c => c != card && c.Def != null && DeckRules.IsIdentitySpecific(c.Def)).ToList();
            if (pool.Count == 0) { Say("버릴 카드가 없습니다. (아이덴티티 전용 카드 1장 필요)"); Ui.Sound(SoundKind.Deny); return; }
            Card pick = pool.Count == 1 ? pool[0] : PickCharacter("다가오는 것 — 버릴 카드", pool);
            if (pick == null) return;
            DiscardFromHand(pick, "다가오는 것");
            DiscardFromPlay(card, "다가오는 것");
            Ui.Refresh();
        }

        // ══════════════════════════════════════════════════════ 아포칼립스의 네 기사

        /// <summary>기사 배반(45092~45095) — 그 기사의 피해 2 치료 + 강인함, 그가 당신에게 활성화.</summary>
        public void W83HorsemanTreachery(string villainName)
        {
            Card v = CrewVillains.FirstOrDefault(x => x != null && x.Def != null && x.Def.En == villainName);
            if (v == null) { Say($"{Josa.Iga(villainName)} 플레이에 없어 효과를 해결하지 못합니다."); return; }
            Heal(v, 2);
            AddStatus(v, Status.Tough, "강인함");
            W83ActivateHorsemanAgainstActive(v, villainName);
            Ui.Refresh();
        }

        /// <summary>45096 러프 라이더스 — 활성 기사와 다음 기사의 강제 반응을 '공격한 것처럼' 해결.</summary>
        public void W83RoughRiders()
        {
            Card first = W83ActiveHorseman;
            if (first == null) return;
            Say($"러프 라이더스: {first.Name}의 강제 반응을 해결합니다.");
            W83HorsemanForcedResponse(first, true);
            if (GameEnded) return;
            W83MoveActiveHorseman("러프 라이더스");
            Card second = W83ActiveHorseman;
            if (second != null)
            {
                Say($"러프 라이더스: {second.Name}의 강제 반응을 해결합니다.");
                W83HorsemanForcedResponse(second, true);
            }
            Ui.Refresh();
        }

        /// <summary>
        /// 45086~45089 네 기사 부가 음모 격파 효과 — 격파한 플레이어에게 적용한다.
        /// (빌런 본문이 무효여도 부가 음모 자체의 효과이므로 발동한다.)
        /// </summary>
        public void W83HorsemanSideSchemeDefeated(Card scheme, PlayerState who)
        {
            if (scheme == null || scheme.Def == null || who == null) return;
            using (As(who))
            {
                switch (scheme.Def.Code)
                {
                    case "45086":   // 전쟁의 참화 — 업그레이드/서포트 1장 버리기
                        W83DiscardUpgradeOrSupport("전쟁의 참화");
                        break;
                    case "45087":   // 기근의 시대 — 덱 맨 위 10장 버리기
                        Say($"기근의 시대: {who.Label}의 덱 맨 위 10장을 버립니다.");
                        for (int i = 0; i < 10; i++)
                        {
                            if (Deck.Count == 0 && !RefillPlayerDeckIfEmpty()) break;
                            if (Deck.Count == 0) break;
                            Card c = TopDiscardCandidate();   // 봇 검수(별건) — 공용 덱 위 버리기(거울의 미로·재순환·반응)
                            if (c == null) break;
                        }
                        break;
                    case "45088":   // 역병과 전염병 — 아이덴티티 본문 무효(특성 제외)
                        who.W83IdentityBlank = true;
                        Say($"역병과 전염병: {who.Label}의 아이덴티티 본문을 없는 것으로 취급합니다. (다음 빌런 페이즈까지)");
                        break;
                    case "45089":   // 죽음의 유령 — 조종하는 각 캐릭터에게 피해 1
                        Say("죽음의 유령: 당신이 조종하는 각 캐릭터에게 피해 1점.");
                        if (Identity != null) DealDamage(Identity, 1, false, "죽음의 유령");
                        foreach (Card a in Play.Where(c => c.Def != null && c.Def.Kind == CardType.Ally).ToList())
                            if (!GameEnded) DealDamage(a, 1, false, "죽음의 유령");
                        break;
                }
            }
            Ui.Refresh();
        }

        private readonly HashSet<int> _w83HoundSurgePhaseKeys = new HashSet<int>();

        /// <summary>45100 하운드를 풀어라 — 각 단계에 처음 공개되는 하운드는 쇄도를 얻는다.</summary>
        public bool W83HoundFirstSurge(Card m)
        {
            if (m == null || m.Def == null || m.Def.Code != "45098") return false;
            Card rel = W83FindSide("45100");
            if (rel == null || IsTextBlanked(rel)) return false;
            // 구간44 P5 — "each phase"는 플레이어 단계와 빌런 단계를 따로 센다
            // (라운드당 1회가 아니다). 셋업 공개가 첫 플레이어 단계를 소모하지
            // 않게 단계 값을 그대로 키에 넣는다.
            int key = Round * 10 + (int)Phase;
            if (!_w83HoundSurgePhaseKeys.Add(key)) return false;
            Say("하운드를 풀어라: 이번 단계에 처음 공개된 하운드가 쇄도를 얻습니다.");
            return true;
        }

        // ══════════════════════════════════════════════════════ 하운드

        /// <summary>45097 아합 — '하운드를 풀어라'가 있으면 위협 3, 없으면 찾아 공개.</summary>
        public void W83AhabEnter()
        {
            Card rel = W83FindSide("45100");
            if (rel != null) { PlaceThreat(rel, 3, "아합"); Ui.Refresh(); return; }
            // Find — 조우 덱과 조우 버린 더미를 검색한다(뒷면 지급 카드는 보지 않는다).
            Card card = EncounterDeck.FirstOrDefault(c => c.Def != null && c.Def.Code == "45100");
            if (card != null) { EncounterDeck.Remove(card); Shuffle(EncounterDeck); }
            else
            {
                card = EncounterDiscard.FirstOrDefault(c => c.Def != null && c.Def.Code == "45100");
                if (card != null) EncounterDiscard.Remove(card);
            }
            if (card == null) { Say("아합: '하운드를 풀어라'를 찾지 못했습니다."); Ui.Refresh(); return; }
            Say("아합: '하운드를 풀어라' 부가 음모를 찾아 공개합니다.");
            ResolveEncounter(card);
            Ui.Refresh();
        }

        /// <summary>45098 하운드 — 히어로면 공격, 아니면 히어로 형태로.</summary>
        public void W83HoundEnter(Card card)
        {
            if (Form == Form.Hero)
            {
                // 빌런이 아니라 이 하운드가 공격한다(활성화가 아니므로 부스트 없음).
                Say("하운드: 히어로 형태라 하운드가 당신을 공격합니다.");
                MinionAttack(card, activation: false);
            }
            else
            {
                Say("하운드: 당신의 아이덴티티를 히어로 형태로 바꿉니다.");
                ChangeFormByEffect();   // 카드 능력 전환 — 기본 전환 소모 안 함(RRG)
            }
            Ui.Refresh();
        }

        // ══════════════════════════════════════════════════════ 아포칼립스 시나리오

        /// <summary>45110 양 떼 속의 늑대 — 프렐레이트 활성화(없으면 아포칼립스).</summary>
        public void W83WolfAmongSheep()
        {
            Card prelate = Minions.FirstOrDefault(m => m != null && m.Def != null && HasTrait(m, "Prelate"));
            if (prelate != null)
            {
                Say($"양 떼 속의 늑대: 프렐레이트 {Josa.QIga(prelate.Name)} 활성화합니다.");
                using (As(Active)) MinionActivation(prelate);
            }
            else if (Villain != null)
            {
                // "아포칼립스가 당신에게 활성화합니다" — 일상 형태면 암약, 히어로 형태면 공격이다.
                Say("양 떼 속의 늑대: 프렐레이트가 없어 아포칼립스가 활성화합니다.");
                VillainActivation();
            }
            Ui.Refresh();
        }

        /// <summary>
        /// 45111 아포칼립스 해결책 — 빌런 인쇄 체력만큼 조우 덱 맨 위를 버린다.
        /// 구간44 E2 — 확정 판정: 버리는 도중 덱이 비면 그 자리에서 멈추고
        /// 재셔플·가속 토큰 없이 끝난다(RRG v1.8 ENCOUNTER DECK — 지정 장수
        /// 버리기는 덱이 비면 충족된 것으로 보고 새 덱에서 이어 버리지 않는다).
        /// TopEncounter는 재섞어 계속 뽑으므로 쓰지 않는다.
        /// </summary>
        public void W83ApocalypseSolution()
        {
            int x = Villain != null && Villain.Def != null ? Villain.Def.Hp : 8;
            int discarded = 0;
            while (discarded < x && EncounterDeck.Count > 0)
            {
                Card c = EncounterDeck[0];
                EncounterDeck.RemoveAt(0);
                ToEncounterDiscard(c);
                discarded++;
            }
            Say($"아포칼립스 해결책: 조우 덱 맨 위 {discarded}장을 버립니다." +
                (discarded < x ? " (조우 덱이 비어 거기서 멈춥니다)" : ""));
            Ui.Refresh();
        }

        // ══════════════════════════════════════════════════════ 다크 비스트 · 환경

        /// <summary>45125 사악한 천재 — 일상이면 암약 + 강인함, 히어로면 공격.</summary>
        public void W83EvilGenius()
        {
            if (Villain == null) return;
            if (Form == Form.AlterEgo)
            {
                VillainScheming("사악한 천재");
                if (!GameEnded) AddStatus(Villain, Status.Tough, "강인함");
            }
            else
            {
                VillainExtraBoostCards += 1;   // 이 공격에 부스트 카드를 1장 더 준다
                VillainAttacks("사악한 천재");
            }
            Ui.Refresh();
        }

        /// <summary>45128 프테로사우르스 — 배경 특수.</summary>
        public void W83Pterosaur() { W83ResolveSettingSpecial("프테로사우르스"); }

        /// <summary>45130 거대 유인원 격파 — 격파한 플레이어가 배경 특수.</summary>
        public void W83GiantApeDefeated()
        {
            PlayerState who = LastMinionDefeatCredit ?? Active;
            using (As(who)) W83ResolveSettingSpecial("거대 유인원");
        }

        /// <summary>45131 시간 밖의 땅 — 세비지 랜드가 있으면 특수 + 간접 피해, 없으면 찾아 공개.</summary>
        public void W83LandOutOfTime()
        {
            Card savage = AllPlay.FirstOrDefault(c => c.Def != null && c.Def.Code == "45127") ??
                          SetAside.FirstOrDefault(c => c.Def != null && c.Def.Code == "45127");
            if (savage != null && savage.Zone == Zone.Play)
            {
                int before = 0;
                var goneCards = new List<Card>();
                for (int i = 0; i < 3; i++)
                {
                    if (Deck.Count == 0 && !RefillPlayerDeckIfEmpty()) break;
                    if (Deck.Count == 0) break;
                    Card c = TopDiscardCandidate();   // 봇 검수(별건) — 공용 덱 위 버리기
                    if (c == null) break;
                    goneCards.Add(c);
                    before += W71ResourceIconCount(c, Active);
                }
                Say($"시간 밖의 땅: 세비지 랜드의 특수(덱 맨 위 3장 버리기) — 자원 아이콘 {before}개{W71WildDoublingNote(goneCards, Active)}.");
                if (before > 0) AssignDamage(before, "시간 밖의 땅");   // 간접 피해는 캐릭터들에게 나눠 배정한다
            }
            else
            {
                if (savage != null && savage.Zone == Zone.SetAside)
                {
                    SetAside.Remove(savage);
                    Say("시간 밖의 땅: 따로 빼 둔 세비지 랜드를 찾아 공개합니다.");
                    ResolveEncounter(savage);
                }
                else
                {
                    Card env = EncounterDeck.FirstOrDefault(c => c.Def != null && c.Def.Code == "45127") ??
                               EncounterDiscard.FirstOrDefault(c => c.Def != null && c.Def.Code == "45127");
                    if (env != null)
                    {
                        EncounterDeck.Remove(env);
                        EncounterDiscard.Remove(env);
                        Say("시간 밖의 땅: 세비지 랜드를 찾아 공개합니다.");
                        ResolveEncounter(env);
                        Shuffle(EncounterDeck);   // 찾아 공개한 뒤 조우 덱을 섞는다
                    }
                    else Say("시간 밖의 땅: 세비지 랜드를 찾을 수 없습니다.");
                }
            }
            Ui.Refresh();
        }

        /// <summary>45132 습격당하는 마을 격파 — 각 플레이어가 배경 특수.</summary>
        public void W83VillageDefeated()
        {
            foreach (PlayerState p in PlayersInPlayerOrder())
            {
                if (p.Defeated || GameEnded) continue;
                using (As(p)) W83ResolveSettingSpecial("습격당하는 마을");
            }
            Ui.Refresh();
        }

        // ── 제노샤

        /// <summary>45134 치안관 격파 — '탈출한 뮤턴트'를 격파한 플레이어에게 장착.</summary>
        public void W83MagistrateDefeated(PlayerState credit)
        {
            PlayerState who = credit ?? Active;
            Card esc = EncounterDeck.FirstOrDefault(c => c.Def != null && c.Def.Code == "45137") ??
                       EncounterDiscard.FirstOrDefault(c => c.Def != null && c.Def.Code == "45137") ??
                       SetAside.FirstOrDefault(c => c.Def != null && c.Def.Code == "45137") ??
                       AllPlay.FirstOrDefault(c => c.Def != null && c.Def.Code == "45137") ??
                       Players.SelectMany(pl => pl.Identity != null ? pl.Identity.Attachments : new List<Card>())
                              .FirstOrDefault(c => c.Def != null && c.Def.Code == "45137");
            if (esc == null) { Say("탈출한 뮤턴트를 찾을 수 없습니다."); Ui.Refresh(); return; }
            EncounterDeck.Remove(esc);
            EncounterDiscard.Remove(esc);
            SetAside.Remove(esc);
            foreach (PlayerState pl in Players) pl.Play.Remove(esc);
            if (esc.Host != null) { esc.Host.Attachments.Remove(esc); esc.Host = null; }
            Shuffle(EncounterDeck);   // 덱에서 찾았으면 섞는다
            using (As(who))
            {
                esc.Zone = Zone.Play;
                esc.Host = who.Identity;
                who.Identity.Attachments.Add(esc);
            }
            Say($"치안관 격파: {who.Label}의 아이덴티티에 '탈출한 뮤턴트'를 장착합니다.");
            Ui.Refresh();
        }

        /// <summary>45138 경찰 국가 격파 — 탈출한 뮤턴트를 찾아 공개.</summary>
        public void W83PoliceStateDefeated(PlayerState credit)
        {
            W83MagistrateDefeated(credit);
        }

        /// <summary>45122 첨단 고글 · 45123 유전자 강화 — 히어로 행동: 히어로 소진 + 배경 특수 → 버린다.</summary>
        public void W83DarkBeastAttachmentAction(Card card)
        {
            if (card == null || card.Def == null) return;
            if (Form != Form.Hero) { Say($"{Josa.Eun(card.Name)} 히어로 행동입니다."); Ui.Sound(SoundKind.Deny); return; }
            if (Identity.Exhausted) { Say("히어로가 이미 소진되었습니다."); Ui.Sound(SoundKind.Deny); return; }
            Identity.Exhausted = true;
            Say($"{card.Name} (히어로 행동): 히어로를 소진하고 배경 특수 능력을 해결합니다.");
            W83ResolveSettingSpecial(card.Name);
            if (card.Host != null) { card.Host.Attachments.Remove(card); card.Host = null; }
            ToEncounterDiscard(card);
            Ui.Refresh();
        }

        /// <summary>45137 탈출한 뮤턴트 — 일상 행동: 배경 특수 → 버린다.</summary>
        public void W83EscapedMutantAction(Card card)
        {
            if (card == null) return;
            // 구간45 A5 — 자기 아이덴티티에 장착된 카드만 그 플레이어가 쓸 수 있다.
            if (card.Host == null || card.Host != Identity)
            { Say("탈출한 뮤턴트는 장착된 플레이어만 사용할 수 있습니다."); Ui.Sound(SoundKind.Deny); return; }
            if (Form != Form.AlterEgo) { Say("탈출한 뮤턴트는 일상 행동입니다."); Ui.Sound(SoundKind.Deny); return; }
            Say("탈출한 뮤턴트 (일상 행동): 배경 특수 능력을 해결합니다.");
            W83ResolveSettingSpecial("탈출한 뮤턴트");
            if (card.Host != null) { card.Host.Attachments.Remove(card); card.Host = null; }
            foreach (PlayerState pl in Players) pl.Play.Remove(card);
            ToEncounterDiscard(card);
            Ui.Refresh();
        }

        // ── 달의 푸른 지대

        public void W83OracleEnter()
        {
            if (!Identity.Confused) { AddStatus(Identity, Status.Confused, "혼란"); Say("오라클: 당신은 혼란 상태가 됩니다."); }
            else W83ResolveSettingSpecial("오라클");
            Ui.Refresh();
        }

        public void W83MantaEnter()
        {
            if (!Identity.Stunned) { AddStatus(Identity, Status.Stunned, "기절"); Say("맨타: 당신은 기절 상태가 됩니다."); }
            else W83ResolveSettingSpecial("맨타");
            Ui.Refresh();
        }

        public void W83EarthquakeEnter()
        {
            if (!Identity.Exhausted) { Identity.Exhausted = true; Say("지진: 당신의 아이덴티티를 소진합니다."); }
            else W83ResolveSettingSpecial("지진");
            Ui.Refresh();
        }

        public void W83WarstarEnter()
        {
            // 조우 덱 맨 위 카드를 버린다. [[임페리얼 가드]] 하수인이면 그 카드를 공개하고,
            // 아니면 배경 특수 능력을 해결한다.
            Card top = TopEncounter();
            if (top != null && top.Def != null && HasTrait(top, "Imperial Guard") && top.Def.Kind == CardType.Minion)
            {
                Say($"워스타: 버린 {Josa.QIga(top.Name)} [[임페리얼 가드]] 하수인이라 공개합니다.");
                ResolveEncounter(top);
            }
            else
            {
                if (top != null) { ToEncounterDiscard(top); Say($"워스타: 조우 덱 맨 위 {Josa.QEul(top.Name)} 버립니다."); }
                W83ResolveSettingSpecial("워스타");
            }
            Ui.Refresh();
        }

        // ── 셀레스티얼 기술 · 아카바 일족

        /// <summary>45158 셀레스티얼 기술 — 장착물 효과를 암약·공격으로 다시 해결.</summary>
        public void W83CelestialTech()
        {
            var atts = Villain != null
                ? Villain.Attachments.Where(a => a.Def != null && HasTrait(a, "Celestial")).ToList()
                : new List<Card>();
            if (atts.Count == 0)
            {
                Card found = EncounterDeck.FirstOrDefault(c => c.Def != null && HasTrait(c, "Celestial") && c.Def.Kind == CardType.Attachment) ??
                             EncounterDiscard.FirstOrDefault(c => c.Def != null && HasTrait(c, "Celestial") && c.Def.Kind == CardType.Attachment);
                if (found != null)
                {
                    EncounterDeck.Remove(found);
                    EncounterDiscard.Remove(found);
                    Say($"셀레스티얼 기술: {Josa.QEul(found.Name)} 찾아 공개합니다.");
                    ResolveEncounter(found);
                    Shuffle(EncounterDeck);
                }
                Ui.Refresh();
                return;
            }
            // 구간45 E4/P3 — "그 효과"는 각 장착물의 강제 난입 효과다.
            // 빌런이 실제로 암약·공격한 것이 아니므로 위협·공격 피해·부스트
            // 카드 뽑기는 일어나지 않는다.
            var doneCodes = new HashSet<string>();   // 같은 장착물 여럿이면 강제 난입 해결이 장착물마다 한 번씩 돈다
            foreach (Card a in atts)
            {
                if (GameEnded) return;
                if (!doneCodes.Add(a.Def.Code)) continue;
                if (a.Def.Code == "45156")
                {
                    Say("셀레스티얼 기술: 빌런이 당신에게 암약한 것처럼 셀레스티얼 갑옷의 효과를 해결합니다.");
                    W83CelestialInterrupt(Villain, true);
                }
                else if (a.Def.Code == "45157")
                {
                    Say("셀레스티얼 기술: 빌런이 당신을 공격한 것처럼 셀레스티얼 무기의 효과를 해결합니다.");
                    W83CelestialInterrupt(Villain, false);
                }
            }
            Ui.Refresh();
        }

        // 45159 오지맨디아스 — 암약 위협 행선지 변경만 있다(W83MinionSchemeRedirect).
        // 활성화 뒤 위협 +1을 놓던 W83OzymandiasSchemed는 원문에 없어 제거했다.

        /// <summary>45162 폭군 숭배 — 고대 의식 위협 5.</summary>
        public void W83TyrantWorship() { W83PlaceRitualThreat(5, "폭군 숭배"); }

        /// <summary>45164 아포칼립스의 요원 — 임무 지역에 두거나 활성화.</summary>
        public void W83AgentOfApocalypse(Card card)
        {
            var p = new ChoicePrompt
            {
                Title = "아포칼립스의 요원",
                Message = "하나를 선택합니다.",
                Cancelable = false
            };
            if (W83MissionInPlay) p.Add("임무 지역에 둔다");
            p.Add("나에게 활성화한다");
            int i = Choose(p);
            if (!W83MissionInPlay) i = 1;
            if (i == 0 && W83MissionInPlay)
            {
                Minions.Remove(card);
                if (card.EngagedWith != null) card.EngagedWith = null;
                card.Zone = Zone.Play;
                W83MissionMinions.Add(card);
                Say("아포칼립스의 요원을 임무 지역에 둡니다.");
            }
            else
            {
                Say("아포칼립스의 요원이 활성화합니다.");
                using (As(Active)) MinionActivation(card);
            }
            Ui.Refresh();
        }

        /// <summary>45165 세계적 위기 — 임무 음모 위협 3 또는 피해 1 + 쇄도.</summary>
        public void W83WorldwideCrisis(Card card)
        {
            Card mission = W83MissionScheme;
            if (mission == null)
            {
                Say("세계적 위기: [[임무]] 부가 음모가 없어 피해 1점을 받고 쇄도를 얻습니다.");
                DealDamage(Identity, 1, false, "세계적 위기");
                if (!GameEnded) Surge(card != null ? card.Name : "세계적 위기");
                Ui.Refresh();
                return;
            }
            var p = new ChoicePrompt
            {
                Title = "세계적 위기",
                Message = "하나를 선택합니다.",
                Cancelable = false
            };
            p.Add("임무 부가 음모에 위협 3을 놓는다");
            p.Add("피해 1점을 받고 이 카드가 쇄도를 얻는다");
            if (Choose(p) == 0) PlaceThreat(mission, 3, "세계적 위기");
            else
            {
                DealDamage(Identity, 1, false, "세계적 위기");
                if (!GameEnded) Surge(card != null ? card.Name : "세계적 위기");
            }
            Ui.Refresh();
        }
    }
}
