using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace MarvelChampionsPC.Engine
{
    public sealed partial class Game
    {
        // ────────────────────────────────── 카드 사용 취소 → 완전 롤백 (v1.8.3)

        /// <summary>카드 사용 도중 사용자가 취소했을 때 던진다 — 비용·토큰·카드 위치를 모두 되돌린다.</summary>
        internal sealed class PlayCanceledException : Exception { }

        public sealed class CardSnap
        {
            public Card Card;
            public Zone Zone;
            public bool Exhausted;
            public int Damage, Counters, MaxHp;
            public int Threat;   // 부가 음모 위협 — 취소 롤백 복원(2026-12-28)
            public Status Status;
            public Card Host;
            public PlayerState EngagedWith;   // 봇 전 조합(2026-12-26) — 취소 롤백 시 교전 상대도 복원
            public PlayerState Owner;   // 큰 변경 — 플레이 취소 롤백 시 소유자도 복원
            public Card Origin;   // 봇 검수 — 뒷면 드론 원본 카드 연결(취소 롤백 시 복원)
            public List<Card> Attachments;
            public List<Card> FacedownBoosts;   // 봇 전 조합(2026-12-26) — 뒷면 부스트 롤백 복원
            public int TempAtk, TempThw, TempDef;
            public bool FaceDown;
            public bool AsMinion;   // 봇 전 조합(2026-12-26) — 하수인 취급 동료 롤백 복원
        }

        /// <summary>한 플레이어의 롤백 스냅샷 — v2.0 Phase 1 에서 플레이어별로 나눴다.</summary>
        public sealed class PlayerSnap
        {
            public List<Card> Hand, Discard, Deck, Play;
            public Card Identity;
            public int IdentityDamage;
            public bool ScientistUsed, HeroAbilityUsed, FuturistUsed, ObjectUsed, AerialTemp, AerialRoundTemp;
            public int LeadFromTheFront;
            public int HelicarrierBonus, EventDamageBonus, EventThreatBonus, AttackEnergyBonusPending;
            public string BonusSource;
            // v2.8 — 스타로드·가모라·드랙스·베놈 1회 플래그와 뒷면 조우 카드
            public List<Card> Facedown;
            public bool StarLordDiscountUsed, VenomBondUsed, GamoraTechniqueUsed, GamoraPrecisionUsed;
            public int CardsPlayedThisRound;
            public bool AttackEventPlayedThisTurn, ThwartEventPlayedThisTurn;
            public int NextAllyDiscount;
            // 봇 검수 — 구역 밖 보관 목록(에코/실크 끼워진 카드·날씨 덱·인보케이션 등).
            // 취소 롤백이 이걸 안 되돌리면 카드가 손패와 보관 목록에 동시에 남는다
            // (에코 1인 군대 60048, 스톰 날씨 덱 중복).
            public List<Card> EchoTucked, SilkTucked, WeatherDeck;
            // 구간19 재검수 — 스펙트럼 형태 문자열은 FaceDown 복원만으로 안 돌아온다
            public string SpectrumForm;
            public bool SpectrumLocked;
            public List<string> SpectrumFormsSeen;
            public List<Card> InvocationDeck, InvocationDiscard, IdentityBoosts;
        }

        /// <summary>
        /// 카드 사용 취소 → 완전 롤백용 스냅샷. 공유 상태(하수인·부가 음모·조우·빌런·음모·로그)와
        /// 플레이어별 상태(카드 구역·1회 플래그)를 함께 담는다.
        /// v2.0 Phase 1 — 플레이어가 여럿이어도 모두 되돌아가도록 PlayerSnaps 로 나눴다
        /// (1인에서는 예전과 정확히 같은 범위를 되돌린다).
        /// </summary>
        public sealed class PlayTxn
        {
            public List<Card> Minions, SideSchemes, EncounterDeck, EncounterDiscard;
            // 봇 검수 — 공유 보관 구역도 함께 되돌린다(수집품·승리 영역·따로 빼 두기·
            // 의무 아래 끼워진 카드·감각/과업/선물/닌자 덱).
            public List<Card> CollectionSnap, VictorySnap, SetAsideSnap;
            public Dictionary<Card, List<Card>> ObligationTuckedSnap;
            public Dictionary<PlayerState, List<Card>> SenseDecksSnap, LaborDecksSnap, GiftDecksSnap, NinjaDecksSnap;
            // 구간51 A4 — 슈리·실크 팩 상태(오코예 보정·표적 관측수 차단·라운드당 1회 플래그).
            public Dictionary<Card, int> OkoyeBonusSnap;
            public HashSet<Card> CannotActivateSnap;
            public int InventorRoundSnap;
            public Dictionary<PlayerState, int> CindyActionRoundSnap, AerialRoundSnap;
            public Dictionary<PlayerState, int> DeftFocusSnap;   // 큰 변경 — 결제 시작 소모의 취소 롤백 복원
            public DiscountSnapshot DiscountSnap;   // 잔존 근사 29 — 일회성 할인 전체 취소 롤백 복원
            public HashSet<PlayerState> ReflexPendingSnap;
            public readonly List<PlayerSnap> PlayerSnaps = new List<PlayerSnap>();
            public List<CardSnap> Cards = new List<CardSnap>();
            // 봇 전 조합(2026-12-26) — 전용 덱·보관소·크루 빌런 등 공유 목록도
            // 롤백 대상이다. 안 담으면 취소 시 카드가 보관 목록과 플레이에 동시에
            // 남거나(감각 덱 중복) 어느 구역에도 없이 증발한다(쇼 덱 환경 유실).
            public List<(List<Card> target, List<Card> snap)> SharedListsSnap;
            public Dictionary<string, List<Card>> CrewDecksSnap, CrewDiscardsSnap;
            public string LoadedCrewSetSnap;
            public List<(Card Attacker, Func<int> Draw, List<Card> PreDealt, bool Forbidden)> PendingBoostsSnap;
            public int Threat, Round, MainStageIndex, VillainStage, MainAccel, Kang2BAccel, VillainExtraBoostCards;
            public int TdAccel0, TdAccel1;   // 타워 디펜스 음모별 가속 토큰
            public bool Kang2BInPlay;
            public Phase Phase;
            public Card Villain, MainScheme;
            // 봇 전 조합(2026-12-26) — 썬더볼트 지원대/장착 하수인 포인터도 롤백 대상.
            // 안 담으면 취소된 공격이 지원대 하수인을 교전시켜 포인터만 지운 뒤
            // 장착물 목록만 되돌아와, 하수인이면서 지원대 부착물인 중복 상태가 된다.
            public Card W93SupportSnap, W93SupportMinionSnap;
            public int LogCount;
        }

        private PlayTxn SnapshotPlay()
        {
            var t = new PlayTxn
            {
                Minions = new List<Card>(Minions), SideSchemes = new List<Card>(SideSchemes),
                EncounterDeck = new List<Card>(EncounterDeck), EncounterDiscard = new List<Card>(EncounterDiscard),
                Threat = Threat, Round = Round, MainStageIndex = MainStageIndex, VillainStage = VillainStage,
                MainAccel = MainAccel, Kang2BAccel = Kang2BAccel, Kang2BInPlay = Kang2BInPlay, VillainExtraBoostCards = VillainExtraBoostCards,
                TdAccel0 = TdAccel[0], TdAccel1 = TdAccel[1],
                Phase = Phase, Villain = Villain, MainScheme = MainScheme,
                W93SupportSnap = W93Support, W93SupportMinionSnap = W93SupportMinion,
                LogCount = Log.Count,
                CollectionSnap = new List<Card>(Collection),
                VictorySnap = new List<Card>(VictoryDisplay),
                SetAsideSnap = new List<Card>(SetAside),
                ObligationTuckedSnap = W96ObligationTucked.ToDictionary(kv => kv.Key, kv => new List<Card>(kv.Value)),
                SenseDecksSnap = _w111SenseDecks.ToDictionary(kv => kv.Key, kv => new List<Card>(kv.Value)),
                LaborDecksSnap = _w106LaborDecks.ToDictionary(kv => kv.Key, kv => new List<Card>(kv.Value)),
                GiftDecksSnap = _w106GiftDecks.ToDictionary(kv => kv.Key, kv => new List<Card>(kv.Value)),
                NinjaDecksSnap = _w116NinjaDecks.ToDictionary(kv => kv.Key, kv => new List<Card>(kv.Value)),
                OkoyeBonusSnap = new Dictionary<Card, int>(W95OkoyeBonus),
                CannotActivateSnap = new HashSet<Card>(W95CannotActivateSet),
                InventorRoundSnap = W95InventorRound,
                CindyActionRoundSnap = new Dictionary<PlayerState, int>(W96CindyActionRound),
                AerialRoundSnap = new Dictionary<PlayerState, int>(W96AerialRound),
                ReflexPendingSnap = new HashSet<PlayerState>(W96ReflexPending),
                DeftFocusSnap = new Dictionary<PlayerState, int>(DeftFocusDiscounts),
                DiscountSnap = CaptureDiscounts()
            };
            foreach (PlayerState p in Players)
            {
                t.PlayerSnaps.Add(new PlayerSnap
                {
                    Hand = new List<Card>(p.Hand), Discard = new List<Card>(p.Discard),
                    Deck = new List<Card>(p.Deck), Play = new List<Card>(p.Play),
                    Identity = p.Identity,
                    IdentityDamage = p.Identity != null ? p.Identity.Damage : 0,
                    ScientistUsed = p.ScientistUsed, HeroAbilityUsed = p.HeroAbilityUsed,
                    FuturistUsed = p.FuturistUsed, ObjectUsed = p.ObjectUsed,
                    AerialTemp = p.AerialTemp, AerialRoundTemp = p.AerialRoundTemp, LeadFromTheFront = p.LeadFromTheFront,
                    HelicarrierBonus = p.HelicarrierBonus,
                    EventDamageBonus = p.EventDamageBonus, EventThreatBonus = p.EventThreatBonus,
                    AttackEnergyBonusPending = p.AttackEnergyBonusPending,
                    BonusSource = p._bonusSource,
                    Facedown = new List<Card>(p.FacedownEncounters),
                    StarLordDiscountUsed = p.StarLordDiscountUsed, VenomBondUsed = p.VenomBondUsed,
                    GamoraTechniqueUsed = p.GamoraTechniqueUsed, GamoraPrecisionUsed = p.GamoraPrecisionUsed,
                    CardsPlayedThisRound = p.CardsPlayedThisRound,
                    AttackEventPlayedThisTurn = p.AttackEventPlayedThisTurn,
                    ThwartEventPlayedThisTurn = p.ThwartEventPlayedThisTurn,
                    NextAllyDiscount = p.NextAllyDiscount,
                    EchoTucked = new List<Card>(W111EchoTucked(p)),
                    SilkTucked = new List<Card>(W96TuckedOf(p)),
                    WeatherDeck = new List<Card>(p.W64WeatherDeck),
                    InvocationDeck = new List<Card>(p.InvocationDeck),
                    InvocationDiscard = new List<Card>(p.InvocationDiscard),
                    IdentityBoosts = new List<Card>(p.SmIdentityBoosts),
                    SpectrumForm = p.SpectrumForm, SpectrumLocked = p.SpectrumLocked,
                    SpectrumFormsSeen = new List<string>(p.SpectrumFormsSeen)
                });
            }
            t.SharedListsSnap = new List<(List<Card>, List<Card>)>();
            foreach (List<Card> target in new[]
            {
                CrewVillains, CrewSchemes, CrewUnderVillains, SmMains, TdSchemes,
                W66ShowDeck, _sideSchemeDeck, _sideSchemeDiscard, _experimentalWeapons,
                MtsStoneDeck, MtsStoneDiscard, MtsLokiSetAside, W94BoardCards,
                W101UnderSkrullBusiness, W102SetAsidePlayerCards, W102NegativeZonePrisoners,
                W103SetAsidePlayerCards, W104SetAsidePlayerCards, W92SetAsideCaptives,
                W93HoldingDeck, W93SetAsideAdaptoidEnvs, W93SetAsideThunderbolts,
                W99SetAsideGazes, W113SetAsideSchemes, W113CampaignEnvs,
                W113ProtectionSchemes, W83MissionAllies, W83MissionMinions,
                Wave4BPhaseEndDiscard, BoostCards, RemovedFromGame, DealtEncounterCards
            })
                t.SharedListsSnap.Add((target, new List<Card>(target)));
            t.CrewDecksSnap = _crewDecks.ToDictionary(kv => kv.Key, kv => new List<Card>(kv.Value));
            t.CrewDiscardsSnap = _crewDiscards.ToDictionary(kv => kv.Key, kv => new List<Card>(kv.Value));
            t.LoadedCrewSetSnap = _loadedCrewSet;
            t.PendingBoostsSnap = SnapshotPendingAttackBoosts();
            var seen = new HashSet<string>();
            foreach (PlayerSnap s in t.PlayerSnaps)
                foreach (List<Card> list in new[] { s.Hand, s.Discard, s.Deck, s.Play,
                             s.EchoTucked, s.SilkTucked, s.WeatherDeck,
                             s.InvocationDeck, s.InvocationDiscard, s.IdentityBoosts, s.Facedown })
                    if (list != null)
                        foreach (Card c in list) AddSnap(t, c, seen);
            foreach (List<Card> list in new[] { t.Minions, t.SideSchemes, t.EncounterDeck, t.EncounterDiscard,
                         t.CollectionSnap, t.VictorySnap, t.SetAsideSnap })
                if (list != null)
                    foreach (Card c in list) AddSnap(t, c, seen);
            if (Villain != null) AddSnap(t, Villain, seen);
            if (MainScheme != null) AddSnap(t, MainScheme, seen);
            foreach (PlayerSnap s in t.PlayerSnaps) AddSnap(t, s.Identity, seen);
            // 전 구역 카드의 상태·장착물도 스냅샷한다 — 크루 빌런(시니스터 식스)
            // 장착물이나 쇼 덱 환경처럼 위 목록에 없던 카드가 취소 롤백에서
            // 제자리를 못 찾던 문제(봇 전 조합 2026-12-26).
            foreach (var (card, zone, alias) in ZoneRootsForAudit()) AddSnap(t, card, seen);
            return t;
        }

        private static void AddSnap(PlayTxn t, Card c, HashSet<string> seen)
        {
            if (c == null || !seen.Add(c.Uid)) return;
            t.Cards.Add(new CardSnap
            {
                Card = c, Zone = c.Zone, Exhausted = c.Exhausted, Damage = c.Damage, Counters = c.Counters, Threat = c.Threat,
                MaxHp = c.MaxHpBase, Status = c.Status, Host = c.Host, EngagedWith = c.EngagedWith, Owner = c.Owner, Origin = c.Origin, Attachments = new List<Card>(c.Attachments),
                FacedownBoosts = new List<Card>(c.FacedownBoosts),
                TempAtk = c.TempAtk, TempThw = c.TempThw, TempDef = c.TempDef, FaceDown = c.FaceDown,
                AsMinion = c.AsMinion
            });
            foreach (Card a in c.Attachments) AddSnap(t, a, seen);
            foreach (Card f in c.FacedownBoosts) AddSnap(t, f, seen);
            // 봇 검수 — 드론 원본 카드는 어느 구역 목록에도 없어 스냅샷에서 빠졌다.
            // 격파 후 취소 롤백이 드론만 되돌리고 원본을 버린 더미에서 지워 유실됐다.
            if (c.Origin != null) AddSnap(t, c.Origin, seen);
        }

        private void RestorePlay(PlayTxn t)
        {
            if (t == null) return;
            for (int i = 0; i < Players.Count && i < t.PlayerSnaps.Count; i++)
            {
                PlayerState p = Players[i];
                PlayerSnap s = t.PlayerSnaps[i];
                p.Hand.Clear(); foreach (Card hc in s.Hand) EnterHand(p, hc, false);   // 잔존 근사 17 — 스냅샷 복원은 진입이 아니다
                p.Discard.Clear(); p.Discard.AddRange(s.Discard);
                p.Deck.Clear(); p.Deck.AddRange(s.Deck);
                p.Play.Clear(); p.Play.AddRange(s.Play);
                if (s.Identity != null) s.Identity.Damage = s.IdentityDamage;
                p.ScientistUsed = s.ScientistUsed; p.HeroAbilityUsed = s.HeroAbilityUsed;
                p.FuturistUsed = s.FuturistUsed; p.ObjectUsed = s.ObjectUsed;
                p.AerialTemp = s.AerialTemp; p.AerialRoundTemp = s.AerialRoundTemp; p.LeadFromTheFront = s.LeadFromTheFront;
                if (s.Facedown != null)
                {
                    p.FacedownEncounters.Clear();
                    p.FacedownEncounters.AddRange(s.Facedown);
                }
                p.StarLordDiscountUsed = s.StarLordDiscountUsed; p.VenomBondUsed = s.VenomBondUsed;
                p.GamoraTechniqueUsed = s.GamoraTechniqueUsed; p.GamoraPrecisionUsed = s.GamoraPrecisionUsed;
                p.CardsPlayedThisRound = s.CardsPlayedThisRound;
                p.AttackEventPlayedThisTurn = s.AttackEventPlayedThisTurn;
                p.ThwartEventPlayedThisTurn = s.ThwartEventPlayedThisTurn;
                p.NextAllyDiscount = s.NextAllyDiscount;
                p.HelicarrierBonus = s.HelicarrierBonus;
                p.EventDamageBonus = s.EventDamageBonus; p.EventThreatBonus = s.EventThreatBonus;
                p.AttackEnergyBonusPending = s.AttackEnergyBonusPending;
                p._bonusSource = s.BonusSource;
                // 봇 검수 — 보관 목록 복원(에코 60048 취소 시 끼워진 목록 잔재 제거).
                if (s.EchoTucked != null) { var l = W111EchoTucked(p); l.Clear(); l.AddRange(s.EchoTucked); }
                if (s.SilkTucked != null) { var l = W96TuckedOf(p); l.Clear(); l.AddRange(s.SilkTucked); }
                if (s.WeatherDeck != null) { p.W64WeatherDeck.Clear(); p.W64WeatherDeck.AddRange(s.WeatherDeck); }
                if (s.InvocationDeck != null) { p.InvocationDeck.Clear(); p.InvocationDeck.AddRange(s.InvocationDeck); }
                if (s.InvocationDiscard != null) { p.InvocationDiscard.Clear(); p.InvocationDiscard.AddRange(s.InvocationDiscard); }
                if (s.IdentityBoosts != null) { p.SmIdentityBoosts.Clear(); p.SmIdentityBoosts.AddRange(s.IdentityBoosts); }
                p.SpectrumForm = s.SpectrumForm ?? ""; p.SpectrumLocked = s.SpectrumLocked;
                if (s.SpectrumFormsSeen != null) { p.SpectrumFormsSeen.Clear(); p.SpectrumFormsSeen.AddRange(s.SpectrumFormsSeen); }
            }
            Minions.Clear(); Minions.AddRange(t.Minions);
            SideSchemes.Clear(); SideSchemes.AddRange(t.SideSchemes);
            EncounterDeck.Clear(); EncounterDeck.AddRange(t.EncounterDeck);
            EncounterDiscard.Clear(); EncounterDiscard.AddRange(t.EncounterDiscard);
            if (t.CollectionSnap != null) { Collection.Clear(); Collection.AddRange(t.CollectionSnap); }
            if (t.VictorySnap != null) { VictoryDisplay.Clear(); VictoryDisplay.AddRange(t.VictorySnap); }
            if (t.SetAsideSnap != null) { SetAside.Clear(); SetAside.AddRange(t.SetAsideSnap); }
            RestoreDictSnap(W96ObligationTucked, t.ObligationTuckedSnap);
            RestoreDictSnap(_w111SenseDecks, t.SenseDecksSnap);
            RestoreDictSnap(_w106LaborDecks, t.LaborDecksSnap);
            RestoreDictSnap(_w106GiftDecks, t.GiftDecksSnap);
            RestoreDictSnap(_w116NinjaDecks, t.NinjaDecksSnap);
            // 구간51 A4 — 취소 롤백 시 슈리·실크 팩 상태도 함께 되돌린다.
            if (t.OkoyeBonusSnap != null) { W95OkoyeBonus.Clear(); foreach (var kv in t.OkoyeBonusSnap) W95OkoyeBonus[kv.Key] = kv.Value; }
            if (t.CannotActivateSnap != null) { W95CannotActivateSet.Clear(); W95CannotActivateSet.UnionWith(t.CannotActivateSnap); }
            W95InventorRound = t.InventorRoundSnap;
            if (t.CindyActionRoundSnap != null) { W96CindyActionRound.Clear(); foreach (var kv in t.CindyActionRoundSnap) W96CindyActionRound[kv.Key] = kv.Value; }
            if (t.AerialRoundSnap != null) { W96AerialRound.Clear(); foreach (var kv in t.AerialRoundSnap) W96AerialRound[kv.Key] = kv.Value; }
            if (t.ReflexPendingSnap != null) { W96ReflexPending.Clear(); W96ReflexPending.UnionWith(t.ReflexPendingSnap); }
            if (t.DeftFocusSnap != null) { DeftFocusDiscounts.Clear(); foreach (var kv in t.DeftFocusSnap) DeftFocusDiscounts[kv.Key] = kv.Value; }
            RestoreDiscounts(t.DiscountSnap);   // 잔존 근사 29 — 소모된 일회성 할인 복원
            if (t.SharedListsSnap != null)
                foreach (var (target, snap) in t.SharedListsSnap)
                {
                    target.Clear();
                    target.AddRange(snap);
                }
            if (t.CrewDecksSnap != null)
            {
                _crewDecks.Clear();
                foreach (var kv in t.CrewDecksSnap) _crewDecks[kv.Key] = new List<Card>(kv.Value);
            }
            if (t.CrewDiscardsSnap != null)
            {
                _crewDiscards.Clear();
                foreach (var kv in t.CrewDiscardsSnap) _crewDiscards[kv.Key] = new List<Card>(kv.Value);
            }
            _loadedCrewSet = t.LoadedCrewSetSnap ?? _loadedCrewSet;
            RestorePendingAttackBoosts(t.PendingBoostsSnap);
            W93Support = t.W93SupportSnap;
            W93SupportMinion = t.W93SupportMinionSnap;
            foreach (CardSnap s in t.Cards)
            {
                Card c = s.Card;
                c.Zone = s.Zone; c.Exhausted = s.Exhausted; c.Damage = s.Damage; c.Counters = s.Counters; c.Threat = s.Threat;
                // v3.15.10 — 장착물 체력 보정은 기저값만 되돌려야 두 번 더해지지 않는다(MaxHpBase).
                c.MaxHpBase = s.MaxHp; c.Status = s.Status; c.Host = s.Host; c.Owner = s.Owner; c.Origin = s.Origin;
                c.SetEngagedWithSilent(s.EngagedWith);   // 취소된 교전 반응 재격발 방지
                c.Attachments.Clear(); c.Attachments.AddRange(s.Attachments);
                if (s.FacedownBoosts != null) { c.FacedownBoosts.Clear(); c.FacedownBoosts.AddRange(s.FacedownBoosts); }
                c.TempAtk = s.TempAtk; c.TempThw = s.TempThw; c.TempDef = s.TempDef;
                c.FaceDown = s.FaceDown;
                c.AsMinion = s.AsMinion;
            }
            Threat = t.Threat; Round = t.Round; MainStageIndex = t.MainStageIndex; VillainStage = t.VillainStage;
            MainAccel = t.MainAccel; Kang2BAccel = t.Kang2BAccel; Kang2BInPlay = t.Kang2BInPlay; VillainExtraBoostCards = t.VillainExtraBoostCards;
            TdAccel[0] = t.TdAccel0; TdAccel[1] = t.TdAccel1;
            Phase = t.Phase; Villain = t.Villain; MainScheme = t.MainScheme;
            while (Log.Count > t.LogCount && Log.Count > 0) Log.RemoveAt(Log.Count - 1);
        }

        private static void RestoreDictSnap<TKey>(Dictionary<TKey, List<Card>> target,
            Dictionary<TKey, List<Card>> snap)
        {
            if (target == null || snap == null) return;
            target.Clear();
            foreach (var kv in snap) target[kv.Key] = new List<Card>(kv.Value);
        }

        /// <summary>선택이 취소되었고 카드 사용 중이면 → 사용 자체를 되돌린다.</summary>
        /// <summary>2026-12-24 — 이 깊이가 0보다 크면 선택 취소가 플레이 전체 롤백으로
        /// 이어지지 않는다. 쉬헐크 반응(01019a)처럼 선택 반응의 거절은 그 효과만
        /// 취소하고, 진행 중인 카드 플레이(이중 인격 등)는 그대로 유지한다.</summary>
        internal int SuppressPlayCancelDepth;

        public void AbortPlayIfCanceled(int pick)
        {
            if (pick < 0 && _playTxn != null && SuppressPlayCancelDepth == 0) throw new PlayCanceledException();
        }

        /// <summary>
        /// v3.15.11 — '라운드당/단계당 최대 1장' 이벤트 코드 → 안내 문구에 쓸 기간 이름.
        /// (전에는 이 문구를 읽는 곳이 없어 같은 이벤트를 여러 장 쓸 수 있었다.)
        /// </summary>
        private static readonly Dictionary<string, string> Wave3OncePerPeriod = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            { "17015", "라운드" },   // 영광의 불꽃
            { "20027", "라운드" },   // "어서 타"
            { "19030", "단계" },    // "덤벼!"
            { "56015", "단계" },    // Wave 10 — "덤벼!"(56015) 단계당 1장(W101PlayBlock도 자체 차단)
        };

        private static readonly HashSet<string> InterruptOnly = new HashSet<string>
        {
            "01003", // 공중제비
            "01004", // 향상된 스파이더센스
            "01061", // 큰 힘에는 큰 책임이 따른다
            "01085", // 비상사태
            "01052", // 적을 추적하다 — 히어로가 적을 격파한 뒤의 반응
            "01077", // 카운터 펀치 — 히어로가 방어한 뒤의 반응
            "01078", // 내 뒤로! — 배반 카드 공개 시의 난입
            "01024", // 원투 펀치 — 기본 공격 뒤의 반응
            "03005", // 방패 방어 — 피해를 받으려 할 때의 난입
            "05005", // 여유 공간 — 피해를 받으려 할 때의 난입
            "05013", // 내 뒤로! — 배반 카드 공개 시의 난입
            "05014", // 선제 공격 — 부스트 카드 공개 시의 난입
            // v1.8.0
            "06015", // 묵직한 일격
            "06032", // 팀워크
            "09007", // 보호의 결계
            "09015", // 필사의 방어
            "09021", // 경고
            "09037", // 능숙한 일격
            "09038", // 무산!
            "10003", // 헐크 스매시
            "10016", // "그 값 치를 거야!"
            // v3.14.3 — 반응 전용(공격해 적을 격파한 뒤 위협 2). 조건 없이 손에서 0비용으로 쓰는 것을 막는다.
            "06013", // 적을 추적하다
            // v3.15.11 — 은하의 수배자들: 조건 없이 손에서 쓰면 안 되는 반응 카드 3장.
            "16041", // 적을 추적하다 — 격파 직후 반응
            // 웨이브5 검수 — 노바 팩 반응 이벤트도 조건 없이 손에서 쓸 수 없다.
            "28011", // 적을 추적하다 — 공격으로 격파한 뒤 반응
            "28012", // 되치기 — 히어로가 공격한 뒤 히어로 반응
            "28026", // 요 앤 롤 — 히어로가 저지한 뒤 히어로 반응
            "16030", // 계획이 있어 — 기본 저지 직후 반응
            "16013", // 필사의 방어 — 방어할 때의 히어로 난입(웨이브3 재검사)
            "18031", // 진정한 투지 — 방어한 뒤 반응
            "22018", // 완력보다 지혜 — 기본 저지 뒤 히어로 반응(웨이브4 재검사)
            // v3.7 (5-1) — 고스트 스파이더의 '기본 능력을 사용한 뒤' 반응 이벤트.
            //  기본 공격/저지 뒤에만 창이 뜬다(손에서 직접 쓰는 카드가 아니다).
            "27002", // 고스트 킥 — 기본 능력 사용 뒤
            "27004", // 환상적인 공중제비 — 기본 능력 사용 뒤
            "27005", // 피루엣 앤 펀치 — 조우 카드 공개 시 히어로 난입
            "27006", // 거미줄 결박 — 적 활성화 시 히어로 난입
            "27014", // 공중제비 — 피해를 받으려 할 때 히어로 난입
            // v3.9 — 뮤턴트 제네시스 난입 이벤트(공격·방어 시점에만 쓴다).
            "32007", // 분노의 화신 — 기본 공격 난입 (웨이브6 검수 A)
            "32010", // 아머 업 — 빌런 활성화 난입 (웨이브6 검수 A)
            "32014", // 강력한 펀치
            "32016", // 인내 — 형태 변경 뒤 반응 (웨이브6 검수 A)
            "32017", // 뮤턴트 수호자들
            "32021", // 그림자와 강철
            "54004", // Wave 9 — 팔 방어(공격 난입 전용)
            "32040", // 퀵 시프트
            "32050", // 그림자와 강철(섀도우캣 팩)
            // v3.12 — 사이클롭스·피닉스 난입 이벤트.
            "33008", // 풀 블래스트
            "33017", // 팀워크
            "34017", // 사이킥 조작
            "34033", // 사이킥 주의 돌리기
            // v3.13 — 울버린·스톰의 난입·방어 이벤트(공격·방어 시점에만 쓴다).
            "35019", // 묵직한 일격
            "36012", // 급속 냉동
            // v3.15.10 — 승리의 순간(12030): 공격으로 적을 격파한 뒤의 히어로 반응.
            "12030",
            // 웨이브2 재검사 — 형태를 바꾼 뒤의 히어로 반응(조건 없이 손에서 쓰면 안 됨).
            "13014", // 기습
            // 웨이브2 재검사(퀵실버) — 방어·피해·배반 공개 시점의 히어로 난입 전용.
            "14014", // 물러서지 않는다
            "14015", // 사이드 스텝
            "14018", // 질서와 혼돈
            "13033", // 인내
            // 웨이브4 재검사(MTS 구간 A) — 난입/반응 전용 이벤트(조건 없이 손에서 쓰면 안 됨).
            "21009", // 펄서 실드 — 방어할 때의 히어로 난입
            "21017", // 투지 — 형태를 바꾼 뒤의 히어로 반응
            "21061", // 수호 주문 — 공격 피해를 받으려 할 때의 히어로 난입
            "21062", // 카운터 펀치 — 방어한 뒤의 반응(공격)
            // v3.16.9 — 에이지 오브 아포칼립스 난입 전용(방어 시점).
            "45009", // 에너지 전환
            "45040", // 마법 장벽
            // 나이트크롤러 검수 — 반응·난입 전용이라 플레이 단계에서 직접 낼 수 없다.
            "48011", // 탤리 호! — 밤프! 방어 뒤 반응
            "48017", // 강력한 펀치 — 공격 개시 난입
            "48018", // 되받아치기 — 방어 난입
            // Wave 10 — 난입 전용 이벤트(직접 플레이 차단).
            "56017", "56038", "56047", "56050",   // 거침없는 일격·중장갑 방어·"하루 종일 할 수도 있어"·양날의 검
            "58019", "58020", "58033",            // 뭉치면 강하다·합동 공격·무력화 방어
            "59021",                              // 팀워크
            "60049", "60051",                     // Wave 11 — 주목 끌기·강력한 펀치(적 공격 개시 난입)
            "61005", "61018",                     // Wave 11 구간 D — 돌파·법을 집행하다(반응 전용)
            "64015",                              // Wave 11 구간 G — 반항(부스트 공개 난입 전용)
            // 2026-12-16 히어로 반응 전수조사 — 아래 반응 이벤트는 차단 목록에 없어 트리거 없이 직접 낼 수 있었다.
            "12016", "12031", "15015", "19007", "19014", "20028", "41015", "41032", "43016", "43017",
            "47014", "49019", "52016", "53005", "62015",
            // 전수 검사(review/timing) — 난입/반응/특수 전용인데 목록에 없어 직접 내면
            // 효과 없이 버려지던 카드. 원문 대조로 전용 능력만 있는 것만 추가한다.
            "03033", // 전문 방어 — 히어로 난입(방어)
            "09032", "09033", "09034", "09035", "09036", // 인보케이션 특수(손에서 플레이 불가)
            "13005", // 급속 성장 — 기본 능력 사용 난입
            "15006", // 현실 왜곡 — 조우 공개 난입
            "15018", // 질서와 혼돈 재판(14018과 같은 팀업 난입)
            "15029", // 최후의 저항 — 동료 공격 난입
            "16153", "16158", "16167", // 캠페인 시장 난입 3장
            "26012", // 질량 증가 — 히어로 난입(방어)
            "26018", // 반항 — 부스트 공개 난입
            "28003", // 역장 투사 — 공격 피해 난입
            "30005", // "그렇게는 안 돼!" — 조우 공개 난입
            "30015", // 큰 힘에는 큰 책임이 따른다 재판(01061과 같은 난입)
            "30016", // 화려한 등장 — 기본 저지 난입
            "38015", // 선제 공격 재판(05014와 같은 부스트 난입)
            "41006", "41007", // 사이오닉 전환·텔레파시 암시 난입
            "42014", // 공중 개입 — 공격 피해 난입
            "44005", "44017", "44022", "44047", // 메타 지식·긁힌 것도 아님·내 책임 아냐·내 앞에 서!
            "47029", // 봉사와 보호 — 메인 음모 위협 난입
            "57032", // 질서를 어겼어! — 메인 음모 위협 난입
        };

        /// <summary>일상 형태에서만 플레이할 수 있는 카드.</summary>
        private static readonly HashSet<string> RequiresAlterEgo = new HashSet<string>
        {
            "37009", "37021", "37031",   // v3.14 갬빗 · 로그 (일상 행동 카드)
            "01023", // 법률 실무
            "01042", // 선조의 지혜
            "06004", // 아스가르드를 위하여!
            "09006", // 신비학 연구
            "15031", // 회복 (v1.9.2)
            "46022", // Wave 8 — 회복 재판
            // v2.9 — 매드 타이탄의 그림자(Wave 4) 이벤트. 첫 줄이 '<b>일상 행동</b>'이다.
            "22009", // 전투 준비
            "25009", // 발할라를 찾아
            "26036", // 명상
            // v3.2 — 사악한 동기(Wave 5) 이벤트. 첫 줄이 '<b>일상 행동</b>'이다.
            "27003", // 부모의 조언
            "27019", // 어린 사랑
            "27050", // 어린 사랑 (재판)
            // v3.16.9 — 에이지 오브 아포칼립스 일상 행동.
            "45017", // 출동 준비
            "44046", // 쉬는 시간 (일상 행동)
        };

        private static readonly HashSet<string> RequiresHero = new HashSet<string>
        {
            // 코어 재검사 — 01003 공중제비는 <b>Interrupt</b> (defense)라 일상 형태에서도 쓸 수 있고,
            // 01017 코스믹 플라이트·01093 불굴의 의지는 업그레이드라 일상 형태에서 플레이할 수 있다
            // (히어로 제한은 그 카드의 능력 쪽에만 있다). 그래서 이 목록에 넣지 않는다.
            "01004", "01005", "01009", "01060", "01061", "01087",
            "01012", "01013", "01052", "01053", "01054", "01077", "01078",
            "01021", "01022", "01031", "01032", "01043a", "01043b", "01043c", "01043d",
            "03003", "03004", "03005", "03006", "05003", "05004", "05005", "05013",
            "05014", "05015", "05030", "05031", "05032",
            "06003", "06005", "06006", "06021", "08004", "08013",
            // v3.14 — 갬빗 · 로그 (히어로 행동 카드)
            "37006", "37007", "37008", "37014", "37019", "37020",
            "38005", "38006", "38007", "38008", "38009", "38016", "38020",
            // v3.13.3 — 08003 비밀 작전은 원문이 <b>Action</b> <i>(thwart)</i> 라 일상 형태에서도 쓸 수 있다(히어로 행동 아님).
            "09003", "09004", "09005", "10002", "10004", "10005", "10006",
            "10014", "10015", "10019",
            // v3.14.3 — 무한한 분노(10009)는 '히어로 형태 전용'이다.
            "10009",
            // v1.9.1 — 첫 줄이 '<b>히어로 행동</b>'인데 목록에 없어 일상 형태에서도 플레이되던 이벤트.
            // (원칙 3: 폼 조건을 빠짐없이 검사한다 — CardRulesValidationTests 가 전수 대조한다.)
            "01070", // 선두 지휘
            "03015", // 어벤져스 집결!
            "06014", // 이리 와!
            "09016", // 국면 전환
            "10030", // 고무적인 존재감
            "04005", "04006", "04007", "04008", "04009",   // 호크아이 화살
            "04017", "04018", "04022", "04035", "04036", "04037", "04038", "04039",
            "04043", "04044", "04049",                     // 스파이더우먼·성향
            // v1.9.2 — 앤트맨·와스프·퀵실버·스칼렛 위치
            "12003", "12004", "12005", "12015", "12020", "12032",
            "13003", "13004", "13006", "13013", "13014", "13020", "13031", "13032", "13033", "13034",
            "14003", "14004", "14005", "14006", "14031", "14032",
            "15003", "15004", "15005", "15012", "15013", "15014", "15028", "15030",
            // v2.6 — 갤럭시의 수배자들(Wave 3) 이벤트. 첫 줄이 '<b>히어로 행동</b>'이다.
            "16003", "16004", "16005", "16006", "16014", "16020", "16031", "16032",
            "16042", "16043", "16044", "16048",
            // 시장(캠페인 전용)
            "16150", "16151", "16152", "16154", "16155", "16156", "16157", "16159",
            "16160", "16161", "16166", "16168", "16169", "16174", "16175", "16176", "16177",
            "17003", "17004", "17005", "17014", "17015", "17028", "17029", "17030",
            "18003", "18005", "18006", "18007", "18012", "18014", "18015", "18016", "18020", "18029",
            "19003", "19004", "19016", "19021", "19030", "19031",
            "20002", "20005", "20006", "20012", "20026", "20027",
            // v2.9 — 매드 타이탄의 그림자(Wave 4) 이벤트. 첫 줄이 '<b>히어로 행동</b>'이다.
            "21007", "21008", "21010", "21016", "21038", "21039", "21043", "21044",
            "21049", "21050", "21055",
            "22010", "22015", "22022",
            "23008", "23009", "23010", "23011", "23018", "23019", "23024", "23032",
            "25010", "25012", "25018", "25019", "25033", "25036",
            "26008", "26009", "26010", "26011", "26035",
            // v3.2 — 사악한 동기(Wave 5) 이벤트. 첫 줄이 '<b>히어로 행동</b>'이다.
            "27013", "27015", "27016", "27018", "27031", "27033", "27034",
            "28004", "28005", "28006", "28013", "28014",
            "29005", "29006", "29007", "29008", "29017", "29018", "29019", "29025",
            "30003", "30004", "30006", "30007", "30014", "30017",
            "31004", "31005", "31006", "31016", "31017", "31023",
            // v3.9 — 뮤턴트 제네시스( Wave 6 ) 첫 줄이 '<b>히어로 행동</b>'인 이벤트.
            "32008", "32009", "32015", "32037", "32038", "32039", "32046",
            // v3.13.3 — 본문이 '<b>히어로 행동</b>'인데 목록에 빠져 일상에서도 플레이되던 이벤트.
            "32045", // 팀 스트라이크
            "34032", // 사이킥 강타
            // v3.12 — 사이클롭스·피닉스 첫 줄이 '<b>히어로 행동</b>'인 이벤트.
            "33009", "33010", "33022", "33023", "34010", "34011", "34012", "34013",
            "34018", "34019", "34023", "34034", "34035",
            // v3.13 — 울버린·스톰 첫 줄이 '<b>히어로 행동</b>'인 이벤트.
            "35008", "35009", "35010", "35011", "35017", "35018", "35023",
            "36009", "36010", "36011", "36012", "36013", "36020",
            // v3.16.2 — 사일록·엔젤(웨이브7-3) 첫 줄이 '<b>히어로 행동</b>'인 이벤트.
            "41004", "41005", "41020", "41030", "42003", "42006", "42007",
            "42015", "42016", "42021", "42029", "42031",
            // 웨이브7 검수(40001~40070) — 케이블·도미노 히어로 행동/히어로 형태 전용.
            "40003", "40004", "40005", "40012", "40017", "40026",
            "40040", "40041", "40042", "40052", "40053", "40058",
            // Wave 8 — 아이스맨 히어로 행동 이벤트.
            "46009", "46010", "46011", "46016", "46017",
            // v3.16.9 — 에이지 오브 아포칼립스(플레이어) 히어로 행동 이벤트.
            "45007", "45008", "45016", "45018", "45037", "45038", "45039", "45045", "45046", "45051",
            // Wave 9 — 실크 팩 히어로 행동/히어로 난입·반응 이벤트.
            "52002", "52003", "52004", "52015", "52016", "52023", "52034",
            // 테스트 실패 수정 B — 본문이 <b>히어로 행동</b>인데 목록에 빠져 일상 형태에서 플레이되던 이벤트 56장
            // (cards.json 전수 대조: 웨이브7 후반~웨이브9 히어로 행동 이벤트).
            "41014", "43005", "44003", "44004", "44006", "44012", "44018", "44019",
            "44021", "44023", "44031", "47006", "47007a", "47007b", "47007c", "47008a",
            "47008b", "47008c", "47009", "47015", "47021", "47022", "47028", "48007",
            "48008", "48009", "48016", "48031", "48032", "49008", "49009", "49010",
            "49017", "49018", "49022", "50003", "50006", "50024", "50037", "50038",
            "50039", "51003", "51004", "51005", "51015", "51025", "53003", "53004",
            "53019", "54005", "54006", "54014", "54015", "54016", "54022", "54023",
            // Wave 10 — 히어로 행동/히어로 형태 전용.
            "56008", "56009", "56015", "56016", "56017", "56037", "56038", "56039",
            "56040", "56047", "56048", "56049", "56050",
            "58003", "58004", "58005", "58016", "58017", "58018",
            // Wave 11 — 데어데블·에코 히어로 행동/히어로 형태 전용.
            "60008", "60011", "60017", "60018", "60023", "60031", "60048", "60050", "60055",
            // Wave 11 구간 D·E — 히어로 행동/히어로 형태 전용.
            "61004", "61027",
            "62003", "62004", "62005", "62006", "62015", "62023", "62024", "62034", "62035",
            // Wave 11 구간 G — 히어로 행동/히어로 형태 전용.
            "64002", "64003", "64004", "64005", "64016", "64023", "64024",
        };

        /// <summary>v3.13.3 — 폼 조건 표(테스트·전수 감사용).</summary>
        public static bool RequiresHeroFormForTest(string code) { return code != null && RequiresHero.Contains(code); }
        public static bool RequiresAlterEgoFormForTest(string code) { return code != null && RequiresAlterEgo.Contains(code); }

        /// <summary>
        /// 카드의 실제 비용.
        /// v3.14.4 — 장착형 카드는 <b>대상을 고른 뒤</b> 비용을 계산하므로, 고른 대상을 넘길 수 있다.
        /// (예: 09039 아이언맨 — '아이언맨에게 장착하는' 업그레이드일 때만 -1)
        /// hostTarget 을 넘기지 않으면(CanPlay·PlayBlockReason·비용 미리보기 등 사전 판정 경로)
        /// 아이언맨이 필드에 있으면 붙일 수 있는 가능성을 남겨 두는 판정을 쓴다.
        /// </summary>
        public int ComputeCost(CardDef def, Card hostTarget = null, PlayerState payer = null, Card instance = null)
        {
            // 2026-12-24 전수조사 구간2: 헬리캐리어(01092) 할인은 고른 플레이어에게 저장되므로,
            // 그 플레이어가 카드를 낼 때(활성 플레이어가 아니어도) 그쪽 기준으로 비용을 계산한다.
            if (payer != null && !ReferenceEquals(payer, Active))
                using (As(payer)) return ComputeCost(def, hostTarget, null, instance);
            if (TestFreePlay) return 0;
            int c = def == null ? 0 : Math.Max(0, def.Cost);
            // v3.16.3 — 플레이어당 비용(3[per_hero]): 게임을 시작한 플레이어 수를 곱한다(44046).
            if (def != null && def.CostPerHero) c = Math.Max(0, def.Cost) * Math.Max(1, PlayerCount);
            if (HelicarrierBonus > 0 && c > 0) c -= HelicarrierBonus;   // 코어 확인 필요 정리 — 헬리캐리어 할인 누적
            if (def != null) c -= Wave1CostReduction(def);
            if (def != null && def.Code == "37002") c = W65RogueAllyCost(c);   // v3.14 갬빗 로그 동료 — 전하 카운터만큼 -1
            if (def != null) c -= Wave1BCostReduction(def, hostTarget);
            if (def != null) c -= GmwCostReduction(def);   // v2.7 — 확실한 승부수 · 능숙한 집중
            if (def != null) c -= Wave3CostReduction(def); // v2.8 — 드랙스 단검 도약
            if (def != null) c -= MtsCostReduction(def);   // v3.0 — 생틴 아메리카 · 마티네스
            if (def != null) c -= SmCostReduction(def);    // v3.3 — 생명과 운명의 거미줄 · 스파이더우먼
            if (def != null) c -= W5FCostReduction(def);   // v3.4 — 구역 스캔(버전 수)
            if (def != null) c -= W6CostReduction(def);    // v3.9 — 콜로서스 동료
            if (def != null) c -= W64CostReduction(def);   // v3.13 — 언캐니 엑스맨
            if (def != null) c -= W63CostReduction(def);   // v3.12 — 엔젤 · 스톰
            if (def != null) c -= W71MissionLeaderDiscount(def);   // v3.16 — 임무 지휘관([[군인]] -1)
            if (def != null) c -= W72CampaignEventDiscount(def);   // v3.16.1 — 기동 훈련 완료(이벤트 -1)
            if (def != null) c -= W82MagikTopPlayDiscount(def);    // v3.16.9 — 매직 덱 맨 위 플레이 -1
            if (def != null) c -= W73AerialEventDiscountFor(def);   // v3.16.2 — 테크노 오가닉 날개(다음 [[비행]] 이벤트 -2)
            if (def != null && def.Code == "44028" && W74GitGudDiscount) c -= 2;   // v3.16.3 Git Gud — 지난 게임에서 못 이겼으면 -2
            // 정리2 묶음2 C12 — 능숙한 집중(16024·49023) 할인은 GmwCostReduction에서
            // 플레이어별 공용 저장소로 한 번만 차감한다.
            if (def != null) c -= W91CostReduction(def);   // v3.16.14 — 젬마 시먼스·레오 피츠([[S.H.I.E.L.D.]] 아이덴티티 -2)
            if (def != null) c -= W98CostReduction(def);   // Wave 9 — 벽 위의 사나이(54019) 다음 카드 할인
            if (def != null) c -= W96CostReduction(def);   // Wave 9 — 스파이더 바이트(52014) [[테크]]마다 -1
            if (def != null) c -= W97CostReduction(def);   // Wave 9 — 급식소(53007) 다음 동료/서포트 -2
            if (def != null) c -= W101CostReduction(def);  // Wave 10 — 이빨과 발톱(56008)
            if (def != null) c -= W106CostReduction(def, instance);  // Wave 10 — 전투의 선물·아테나의 지혜·신병 모집·위협 평가
            if (def != null) c += W111CostDelta(def);      // Wave 11 — 무술가/변호사 할인·다음 카드 할인·동료당 +1
            if (def != null) c += W113CostDelta(def);      // Wave 11 구간 C — 전당포 대결(60137b) 라운드 첫 업그레이드 -1
            if (def != null) c -= W114CostReduction(def);  // Wave 11 구간 D — 우리 도시를 지켜라 팀업 할인
            if (def != null) c -= W115CostReduction(def);  // Wave 11 구간 E — "스위트 크리스마스!"(62006) 강인함마다 -1
            if (def != null) c -= W116CostReduction(def);  // Wave 11 구간 F — 할인 1(63019·63021)·사이(63012) 다음 이벤트 -1
            if (def != null) c += W117CostDelta(def);      // Wave 11 구간 G — 할인 키워드(무술가/군인)
            if (def != null && PendingCostReduction > 0) c -= PendingCostReduction;   // v3.3 정부 연락관
            if (def != null && Wave4BNextCardDiscount > 0) c -= Wave4BNextCardDiscount;   // v3.15.12 명상(26036)
            if (def != null && def.Kind == CardType.Ally && NextAllyDiscount > 0) c -= NextAllyDiscount;   // v2.8 "어서 타"
            if (def != null) c -= W83AllyMissionDiscount(def);   // 웨이브8 검수 — 임무 팀 할인(임무 지역 동료만)
            if (def != null && def.Kind == CardType.Event && EventCostPenalty > 0)
            {
                c += EventCostPenalty;
            }
            // v3.3 — 27132 친구와 가족: 히어로 형태인 동안 이벤트 비용 +1.
            if (def != null && def.Kind == CardType.Event && Form == Form.Hero &&
                Play.Any(x => x.Def.Code == "27132")) c += 1;
            if (def != null && V192MagicSuspension) c += 1;   // v1.9.2 마법적 정지
            if (def != null) c += W72CostIncrease(def);   // 웨이브7 검수 C — 운명에 맡겨라 +1 · 기억상실 +2
            if (def != null) c += W66UpgradeCostIncrease(def);   // 39062 성장통 — 업그레이드 비용 +2
            if (def != null) c += W94DisavowedCostIncrease(def);   // v3.16.14 — 버림받음(50180) 성향 카드 +1
            if (def != null) { c += W95CostIncrease(def); c -= W95CostReduction(def); }   // Wave 9 — 티찰라의 그림자 +1 · 도라 밀라제 비용 무시
            return Math.Max(0, c);
        }

        // ────────────────────────────────────────── 플레이 제한

        public bool InPlayByCode(string code)
        {
            foreach (Card c in Play)
            {
                if (c.Def.Code == code) return true;
                if (c.Attachments.Any(a => a.Def.Code == code)) return true;
            }
            // v2.0 Phase 2 — 아이덴티티에 장착된 카드(01057 격투 훈련 등)도 플레이 영역으로 본다.
            // ('플레이어당 최대 1장' 판정이 장착 카드를 빠뜨리면 두 장이 붙는다.)
            if (Identity != null && Identity.Attachments.Any(a => a.Def.Code == code)) return true;
            return false;
        }

        /// <summary>
        /// 웨이브2 재검사(퀵실버) — 그 플레이어가 같은 제목의 '플레이어당 최대 1장' 카드를
        /// 이미 조종 중인가(장착 포함). 아무 플레이어 아래 플레이하는 카드(14016·14017·14030 등)는
        /// 내 플레이 영역이 아니라 놓일 플레이어 기준으로 판정해야 한다.
        /// </summary>
        internal bool PlayerHasMaxOneTitle(PlayerState p, CardDef def)   // 잔존 근사 15 — 장착 판정도 재사용
        {
            if (p == null || def == null) return false;
            Func<Card, bool> same = c => c != null && c.Def != null && c.Def.MaxOnePerPlayer &&
                string.Equals(c.Def.En, def.En, StringComparison.OrdinalIgnoreCase);
            if (p.Play.Any(c => same(c) || c.Attachments.Any(same))) return true;
            return p.Identity != null && p.Identity.Attachments.Any(same);
        }

        /// <summary>지금 카드를 낼 수 없는 이유(낼 수 있으면 null).</summary>
        public string PlayBlockReason(Card card)
        {
            if (card == null) return "카드가 없습니다.";
            // 결정8-8 — 금속에 휘감기다: 공격·저지·방어·회복 라벨 이벤트는 비용 지불 전에 막는다.
            if (card.Def != null && card.Def.Kind == CardType.Event && W6WrappedBlocksLabel(card.Def))
                return "금속에 휘감기다: 공격·저지·방어·회복 라벨 이벤트를 플레이할 수 없습니다.";
            // v2.1 — 새 카드 등록 시스템이 선언한 플레이 제한(있으면).
            string systemBlock = Cards.CardSystem.PlayBlock(this, card);
            if (systemBlock != null) return systemBlock;
            string w98Block = W98PlayBlock(card);   // Wave 9 — 얼음에 갇히다(54035)
            if (w98Block != null) return w98Block;
            string w101Block = W101PlayBlock(card);   // Wave 10 — 사냥당함·옐로재킷·일격 필살·난입 전용 등
            if (w101Block != null) return w101Block;
            string w104Block = W104PlayBlock(card);   // Wave 10 — 위상 이탈(57076) 대상 없음
            if (w104Block != null) return w104Block;
            string w105Block = W105PlayBlock(card);   // Wave 10 — 평화주의·특성·장착 대상 없음 등
            if (w105Block != null) return w105Block;
            string w111Block = W111PlayBlock(card);   // Wave 11 — 사진 기억 반사(비용 ★) 직접 플레이 차단 등
            string w113Block = W113PlayBlock(card);   // 투옥됨(60150) 공격/저지 이벤트 차단(베어 허그는 항목25로 비용 뒤 강제 난입)
            if (w113Block != null) return w113Block;
            if (w111Block != null) return w111Block;
            string w116Block = W116PlayBlock(card);   // Wave 11 구간 F — 히어로 행동·전제 조건·팀업 제한
            if (w116Block != null) return w116Block;
            string w117Block = W117PlayBlock(card);   // Wave 11 구간 G — 히어로 행동·난입 전용·팀업·전제 조건 제한
            if (w117Block != null) return w117Block;
            string smBlock = SmPlayBlock(card);   // v3.3 — 웹 워리어 · 팀업
            if (smBlock != null) return smBlock;
            string w5Block = W5FPlayBlock(card);  // v3.4 — 영웅 팩 4종의 특성·체력 조건
            if (w5Block != null) return w5Block;
            string w63Team = W63TeamUpPlayBlock(card.Def);   // v3.12 팀업
            if (w63Team != null) return w63Team;
            string w64Team = W64TeamCardPlayBlock(card.Def);   // v3.13 [[팀]] 카드(플레이어당 1장)
            // 웨이브4 재검사 — "아무 플레이어 조종으로"인 팀 카드는 팀이 없는 다른 플레이어 아래 낼 수 있다.
            if (w64Team != null && !(PlayerCount > 1 && AnyPlayerControlCodes.Contains(card.Def.Code) &&
                Players.Any(pl => !pl.Defeated && !pl.Play.Any(c => c.Def != null && IsTeamCard(c.Def)))))
                return w64Team;
            // v3.13.6 — 화살 이벤트는 호크아이의 활이 준비 상태일 때만 플레이 가능.
            if (card.Def != null && card.Def.Kind == CardType.Event && IsArrowCard(card.Def))
            {
                Card bow = HawkeyeBowCard;
                if (bow == null) return $"{card.Name}: 호크아이의 활이 플레이 영역에 없습니다.";
                if (bow.Exhausted) return $"{card.Name}: 호크아이의 활이 이미 소진되었습니다.";
            }
            // v3.13.7 — 감시 아래(06031): 메인 음모에 최대 1장만 장착.
            if (card.Def != null && (card.Def.Code == "06031" || card.Def.Code == "50053") && MainScheme != null &&
                MainScheme.Attachments.Any(a => a.Def != null && (a.Def.Code == "06031" || a.Def.Code == "50053")))
                return "감시 아래: 메인 음모에는 최대 1장만 장착할 수 있습니다.";
            // v3.12 — 하수인에게만 장착하는 카드: 하수인이 없으면 비용을 내기 전에 막는다.
            if ((card.Def.Code == "33016" || card.Def.Code == "33032" || card.Def.Code == "33033" || card.Def.Code == "33034") && Minions.Count == 0)
                return $"{card.Def.Ko}: 장착할 하수인이 없습니다.";
            CardDef def = card.Def;
            if (def.Kind == CardType.Resource) return "자원 카드는 다른 카드의 비용을 지불할 때만 사용할 수 있습니다.";
            // 웨이브5 검수 A — 기본 능력 사용 뒤 반응 창에서 내는 27002·27004는 그 시점이 맞으므로 통과시킨다.
            if (InterruptOnly.Contains(def.Code) && !(SmBasicResponsePlay && (def.Code == "27002" || def.Code == "27004")) &&
                !(HeroResponseWindowPlay && (def.Code == "28012" || def.Code == "28026")))
                return $"{Josa.Eun(def.Ko)} 특정 시점(난입)에만 사용할 수 있습니다.";
            // 웨이브4 재검사 — 집단 공격(21016): 히어로와 특성을 공유하는 준비된 동료 3명을 소진하는 것이 비용이다.
            if (def.Code == "21016" && Play.Count(c => c.Def.Kind == CardType.Ally && !c.Exhausted && MtsSharesTraitWithHero(c)) < 3)
                return "집단 공격: 히어로와 같은 [[특성]]을 가진 준비된 동료 3명이 필요합니다.";
            // v3.15.11 — 라운드·단계당 최대 1장 이벤트.
            // v3.15.16 — 공용 한도(LimitUsage)로 판정한다(표는 기간 이름만 제공한다).
            //   Wave3OnceUsed 는 구 표라서 핸들러가 더 이상 채우지 않는다 — 여기서도 읽지 않는다.
            string oncePeriod;
            if (Wave3OncePerPeriod.TryGetValue(def.Code, out oncePeriod) && !Cards.LimitUsage.CanUseEvent(this, def.Code))
                return $"{Josa.Eun(def.Ko)} {oncePeriod}당 1장만 사용할 수 있습니다.";
            if (RequiresHero.Contains(def.Code) && Form != Form.Hero) return $"{Josa.Eun(def.Ko)} 히어로 형태에서만 사용할 수 있습니다.";
            if (RequiresAlterEgo.Contains(def.Code) && Form != Form.AlterEgo) return $"{Josa.Eun(def.Ko)} 일상 형태에서만 사용할 수 있습니다.";
            // v3.15.10 — 3면 영웅([[거인]]/[[타이니]]) 형태에서만 플레이하는 카드.
            string sizeNeed = Cards.CardLookup.RequiredPlaySize(def.Code);
            if (sizeNeed == "Giant" && !IsGiant)
                return $"{Josa.Eun(def.Ko)} [[거인]] 히어로 형태에서만 플레이할 수 있습니다.";
            if (sizeNeed == "Tiny" && !IsTiny)
                return $"{Josa.Eun(def.Ko)} [[타이니]] 히어로 형태에서만 플레이할 수 있습니다.";
            // v1.9.1 (원칙 3) — 카드에 인쇄된 '특성일 때만 플레이' 조건을 빠짐없이 검사한다.
            // (예전에는 첩보술·퀀캐리어·최고 마법사·고무적인 존재감이 아무 영웅이나 플레이할 수 있었다.)
            string traitBlock = PlayTraitConditionBlock(def);
            if (traitBlock != null) return traitBlock;
            // v1.9.2 — 능력 상실(11020): 히어로 전용 카드를 플레이할 수 없다.
            // 성향만 보면 스파이더우먼 고유 성향 이벤트(04035~04038)가 빠져나간다 — 공용 판정 사용.
            if (DeckRules.IsHeroSpecific(def) && Play.Any(c => c.Def.Code == "11020"))
                return $"{def.Ko}: '능력 상실' 때문에 히어로 전용 카드를 플레이할 수 없습니다.";
            // 전수 재검사 — 최대 1장은 카드 제목 기준이라 재판본(09025/10023 어벤져스 맨션 등)도 막는다.
            // 웨이브2 재검사(퀵실버) — 아무 플레이어 아래 플레이하는 카드는 아직 없는 플레이어가
            // 하나라도 있으면 낼 수 있다(조종 플레이어 선택에서 이미 있는 플레이어를 제외한다).
            if (def.MaxOnePerPlayer && PlayerCount > 1 && AnyPlayerControlCodes.Contains(def.Code))
            {
                if (Players.Where(p => !p.Defeated).All(p => PlayerHasMaxOneTitle(p, def)))
                    return $"{Josa.Eun(def.Ko)} 플레이어마다 최대 1장입니다. 모든 플레이어가 이미 가지고 있습니다.";
            }
            else if (def.MaxOnePerPlayer && (InPlayByCode(def.Code) ||
                Play.Any(c => c.Def != null && c.Def.MaxOnePerPlayer &&
                    string.Equals(c.Def.En, def.En, StringComparison.OrdinalIgnoreCase))))
                return $"{Josa.Eun(def.Ko)} 플레이어마다 최대 1장입니다. 이미 플레이 영역에 있습니다.";
            // 전수 재검사 — 09016 국면 전환: "Heal 2 damage from your hero →"는 화살표 비용이라
            //   히어로 피해가 2 미만이면 낼 수 없다.
            if (def.Code == "09016" && (Identity == null || Identity.Damage < 2))
                return $"{Josa.Eun(def.Ko)} 히어로 피해 2점을 치료해야 사용할 수 있습니다.";
            // 웨이브5 검수 A — 27016 나를 죽이지 못하는 것: "Heal 2 damage → ready"도
            //   치료가 화살표 비용이라 09016과 같은 기준으로 피해 2 미만이면 막는다.
            if (def.Code == "27016" && (Identity == null || Identity.Damage < 2))
                return $"{Josa.Eun(def.Ko)} 히어로 피해 2점을 치료해야 사용할 수 있습니다.";
            // 구간25 A1 — 화살표 비용(소진) 사전 검사: 소진할 카드가 없으면 플레이를 막는다.
            if ((def.Code == "27018" || def.Code == "52023") &&
                !((Identity != null && !Identity.Exhausted && HasTrait(Identity, "Web-Warrior")) ||
                  Play.Any(c => HasTrait(c, "Web-Warrior") && !c.Exhausted)) ||
                (def.Code == "27018" || def.Code == "52023") &&
                !Discard.Any(c => c.Def.Kind == CardType.Ally && HasTrait(c, "Web-Warrior") &&
                                  !(c.Def.Unique && DuplicateUniqueInPlay(c))))
                return $"{def.Ko}: 소진할 [[웹 워리어]]나 버린 더미의 [[웹 워리어]] 동료가 없습니다.";
            if ((def.Code == "27042" || def.Code == "27043" || def.Code == "50049") &&
                !((Identity != null && !Identity.Exhausted && HasTrait(Identity, "S.H.I.E.L.D.")) ||
                  Play.Any(c => HasTrait(c, "S.H.I.E.L.D.") && !c.Exhausted)))
                return $"{def.Ko}: 소진할 [[S.H.I.E.L.D.]] 카드가 없습니다.";
            // 구간25 재검수 — 본토 개입은 위협을 제거할 음모 후보가 없으면 이벤트만 낭비되므로 막는다.
            if (def.Code == "27042" && ThreatRemovalCandidates(false).Count == 0)
                return $"{def.Ko}: 위협을 제거할 음모가 없습니다.";
            // 웨이브5 검수 A — 27029 냉혈하게: 리저드 공격이 끝날 때까지 이벤트 사용 불가.
            if (def.Kind == CardType.Event && Active != null && Active.SmEventLocked)
                return $"{def.Ko}: 냉혈하게 때문에 지금은 이벤트를 사용할 수 없습니다.";
            if (def.Unique && DuplicateUniqueInPlay(card))
                return $"{Josa.Eun(def.Ko)} 고유 카드입니다. 이미 같은 카드가 플레이 영역에 있습니다.";
            // v3.12.1 — 원작 FAQ: 동료 한도에 걸려도 동료를 낼 수 있다.
            //   새 동료의 진입 능력 전에 한도 초과 동료 하나를 버린다(ExecuteCard 가 처리, RRG p.7).
            // v1.8.7 — 방패 던지기: 캡티인 아메리카의 방패(03009)가 플레이 영역에 있을 때만 쓸 수 있다.
            // (예전에는 비용을 내고 효과를 해결하는 도중에야 막혔다.)
            if (def.Code == "03006" && !Play.Any(c => c.Def.Code == "03009"))
                return "방패 던지기: 캡티인 아메리카의 방패가 플레이 영역에 있어야 사용할 수 있습니다.";
            // v3.14.3 — 망치 던지기(06005): 묠니르를 소진해 8점. 묠니르가 없거나 이미 소진되었으면
            //   비용을 내기 전에 막는다(예전에는 비용을 내고 나서야 발동하지 않았다).
            if (def.Code == "06005")
            {
                Card mj = Play.FirstOrDefault(c => c.Def != null && c.Def.Code == "06009");
                if (mj == null) return "망치 던지기: 묠니르가 플레이 영역에 없습니다.";
                if (mj.Exhausted) return "망치 던지기: 묠니르가 이미 소진되었습니다.";
            }
            // v3.13.3 — 스카이 사이클(04015): 장착할 [[어벤져]] 동료가 없으면 비용을 내기 전에 막는다.
            if (def.Code == "04015" && !AllPlay.Any(SkyCycleCanAttach))
                return "스카이 사이클: 장착할 [[어벤져]] 동료가 없습니다. (동료당 최대 1장)";
            // v3.15.10 — 파워 글러브(12017): 장착할 [[어벤져]] 동료가 없으면 비용을 내기 전에 막는다.
            if (def.Code == "12017" && (IsTextBlanked(card) || !AllPlay.Any(V192PowerGlovesCanAttach)))
                return "파워 글러브: 장착할 [[어벤져]] 동료가 없습니다. (동료당 최대 1장)";
            // v2.7 — 동식물(팀업): 그루트와 로켓 라쿤이 모두 플레이에 있어야 한다.
            if (def.Code == "16020" || def.Code == "16048")
            {
                // 웨이브3 재검사 — 동료는 어느 플레이어가 조종하든 플레이에 있는 것이다.
                bool groot = AllPlay.Any(c => c.Def.Code == "16047") || GmwGrootPlayer != null;
                bool rocket = AllPlay.Any(c => c.Def.Code == "16019") || GmwRocketPlayer != null;
                if (!groot || !rocket)
                    return $"{def.Ko}: 팀업 — 그루트와 로켓 라쿤이 모두 플레이에 있어야 합니다.";
            }
            // v1.8.7 — 어벤져스 집결!은 라운드당 1장. 비용을 내기 전에 막고 카드를 손에 남긴다.
            if (def.Code == "03015" && AvengersAssembleUsed)
                return "어벤져스 집결!은 라운드당 1장만 사용할 수 있습니다. (이번 라운드에 이미 사용)";
            // v3.15.19 — 바론 제모(03028)와 교전 중이면 기본 저지뿐 아니라 [[저지]] 이벤트도
            //  플레이할 수 없다("you cannot thwart").
            if (ThwartBlockedByZemo && def.Kind == CardType.Event && HasTraitForDef(def, "Thwart"))   // 한글 특성 별칭 포함(01012)
                return "바론 제모와 교전 중이라 저지할 수 없습니다.";
            // v1.9.4 — 강화 슈트(12018): 붙일 수 있는 동료가 없으면(동료 없음·이미 붙음) 플레이할 수 없다.
            if (def.Code == "12018" && !V194CanHostReinforcedSuit)
                return "강화 슈트: 장착할 수 있는 동료가 없습니다. (동료당 최대 1장)";
            // v3.16.2 — 봉쇄 전략(42019): 영속이 아닌 부가 음모가 없으면 낼 수 없다.
            if (def.Code == "42019" &&
                !VisibleSideSchemes().Any(x => x.Def != null && !x.Def.Permanent && // 구간11 재검수 B: 3B 제외
                                      !x.Attachments.Any(a => a.Def != null && a.Def.Code == "42019")))
                return "봉쇄 전략: 장착할 부가 음모가 없습니다. (부가 음모당 최대 1장)";
            // 구간11 판단1 — 고무적인 존재감(10030): 동료가 대상이라 동료가 없으면
            // 유효한 선택이 없어 능력을 개시할 수 없다(RRG CHOOSE). 비용 지불 전에 막는다.
            // 구간11 재검수 C — 다른 시간대 동료만 있으면 대상이 없는 것과 같다.
            if (def.Code == "10030" &&
                !Players.Where(p => !p.Defeated && KangSameZone(p, Active)).SelectMany(p => p.Play)
                    .Any(c => c.Def != null && c.Def.Kind == CardType.Ally))
                return "고무적인 존재감: 대상 동료가 없습니다.";
            return null;
        }

        /// <summary>인쇄된 플레이 조건(특성)을 만족하는가 — 아니면 안내 문구.</summary>
        internal string PlayTraitConditionBlock(CardDef def)   // 잔존 근사 15 — 장착 판정(AttachRules)도 재사용
        {
            if (def == null) return null;
            // v2.4 — 카드별 목록은 표(Cards/CardLookupTables.cs)에 모았다.
            string required = Cards.CardLookup.RequiredPlayTrait(def.Code);
            if (required == null) return null;
            switch (required)
            {
                case "Avenger":
                    return HasTrait(Identity, "Avenger") ? null : $"{def.Ko}: 아이덴티티가 [[어벤져]] 특성을 가졌을 때만 플레이할 수 있습니다.";
                case "Spy":
                    return HasTrait(Identity, "Spy") || Play.Any(c => HasTrait(c, "Spy"))
                        ? null : $"{def.Ko}: 조종 중인 [[스파이]] 캐릭터가 있을 때만 플레이할 수 있습니다.";
                case "Guardian":
                    return HasTrait(Identity, "Guardian")
                        ? null : $"{def.Ko}: 아이덴티티가 [[가디언]] 특성을 가졌을 때만 플레이할 수 있습니다.";
                case "Aerial":
                    // 웨이브5 검수 — 카드로 얻은 [[비행]](Active.Aerial)도 특성 보유로 센다.
                    return HasTrait(Identity, "Aerial") || Active.Aerial
                        ? null : $"{def.Ko}: 아이덴티티가 [[비행]] 특성을 가졌을 때만 플레이할 수 있습니다.";
                case "Asgard":
                    return HasTrait(Identity, "Asgard")
                        ? null : $"{def.Ko}: 아이덴티티가 [[아스가르드]] 특성을 가졌을 때만 플레이할 수 있습니다.";
                case "X-Men":
                    return HasTrait(Identity, "X-Men")
                        ? null : $"{def.Ko}: 아이덴티티가 [[엑스맨]] 특성을 가졌을 때만 플레이할 수 있습니다.";
                case "X-Force":
                    return HasTrait(Identity, "X-Force")
                        ? null : $"{def.Ko}: 아이덴티티가 [[엑스포스]] 특성을 가졌을 때만 플레이할 수 있습니다.";
                case "X-ForceOrXMen":
                    return HasTrait(Identity, "X-Force") || HasTrait(Identity, "X-Men")
                        ? null : $"{def.Ko}: 아이덴티티가 [[엑스포스]] 또는 [[엑스맨]] 특성을 가졌을 때만 플레이할 수 있습니다.";
                case "Mutant":
                    return HasTrait(Identity, "Mutant")
                        ? null : $"{def.Ko}: 아이덴티티가 [[뮤턴트]] 특성을 가졌을 때만 플레이할 수 있습니다.";
                case "Psionic":
                    return HasTrait(Identity, "Psionic")
                        ? null : $"{def.Ko}: 아이덴티티가 [[사이오닉]] 특성을 가졌을 때만 플레이할 수 있습니다.";
                case "Champion":
                    return HasTrait(Identity, "Champion") ? null : $"{def.Ko}: 아이덴티티가 [[챔피언]] 특성을 가졌을 때만 플레이할 수 있습니다.";
                case "Genius":
                    return HasTrait(Identity, "Genius") ? null : $"{def.Ko}: 아이덴티티가 [[천재]] 특성을 가졌을 때만 플레이할 수 있습니다.";
                case "ChampionOrGenius":
                    return HasTrait(Identity, "Champion") || HasTrait(Identity, "Genius")
                        ? null : $"{def.Ko}: 아이덴티티가 [[챔피언]] 또는 [[천재]] 특성을 가졌을 때만 플레이할 수 있습니다.";
                case "WebWarrior":
                    // 원문은 "Play only if you control a [[Web-Warrior]] card" — 아이덴티티·플레이 영역 모두 센다.
                    return HasTrait(Identity, "Web-Warrior") || Play.Any(c => HasTrait(c, "Web-Warrior"))
                        ? null : $"{def.Ko}: 조종 중인 [[웹 워리어]] 카드가 있을 때만 플레이할 수 있습니다.";
                case "Mystic":
                    return HasTrait(Identity, "Mystic") ? null : $"{def.Ko}: 아이덴티티가 [[신비]] 특성을 가졌을 때만 플레이할 수 있습니다.";
                case "Shield":
                    return HasTrait(Identity, "S.H.I.E.L.D.") ? null : $"{def.Ko}: 아이덴티티가 [[S.H.I.E.L.D.]] 특성을 가졌을 때만 플레이할 수 있습니다.";
                case "MartialArtistAny":
                    // 검은 띠(62037) — 어느 플레이어든 [[무술가]] 카드를 조종하면 된다.
                    return Players.Where(pl => pl != null && !pl.Defeated).Any(pl =>
                        (pl.Identity != null && HasTrait(pl.Identity, "Martial Artist")) ||
                        pl.Play.Any(c => HasTrait(c, "Martial Artist")))
                        ? null : $"{def.Ko}: 어느 플레이어든 [[무술가]] 카드를 조종할 때만 플레이할 수 있습니다.";
                default:
                    // 구간28 확정1 — 모르는 요구값을 [[신비]]로 오인해 막지 않는다(표에 새 값이 들어오면 case를 추가할 것).
                    return null;
            }
        }

        // ────────────────────────────────────── 제한(Restricted)

        /// <summary>플레이 영역(장착 포함)의 제한 카드 목록.</summary>
        public List<Card> RestrictedCardsInPlay()
        {
            var list = new List<Card>();
            foreach (Card c in Play)
            {
                if (c.Def.Restricted) list.Add(c);
                foreach (Card a in c.Attachments) if (a.Def.Restricted || W98IsRestrictedBambino(a)) list.Add(a);   // Wave 9 — 밤비노(54018)
            }
            if (Identity != null)
                foreach (Card a in Identity.Attachments) if (a.Def.Restricted || W98IsRestrictedBambino(a)) list.Add(a);
            return list;
        }

        /// <summary>플레이 영역의 제한 카드 수.</summary>
        public int RestrictedInPlayCount
        {
            // 웨이브7 검수(44) — 레이저 검(44055)은 제한 카드 2장으로 센다.
            get { return RestrictedCardsInPlay().Sum(c => c.Def.Code == "44055" || c.Def.Code == "48004" ? 2 : 1); }   // v3.16.11 — 커트의 커틀러스는 제한 2장
        }

        /// <summary>플레이 영역(장착 포함)의 카드를 버린다.</summary>
        public void DiscardAnyInPlay(Card c, string reason = null)
        {
            if (c == null) return;
            if (Wave4BBlocksAttachmentDiscard(c)) return;   // 25030 강력한 마법
            // 장착물은 Play 목록에 없어도 공용 경로로 버린다 — 붙은 대상이 아니라
            // 원 소유주의 버린 더미로 가야 한다(아이덴티티에 붙은 조우 장착물은
            // 조우 버린 더미로, 적에게 붙은 플레이어 장착물은 소유자 버린 더미로).
            // 전에는 장착물을 무조건 Active 플레이어 버린 더미에 넣어, 조우 카드가
            // 플레이어 덱에 섞여 들어갈 수 있었다. 중첩 부착물·옛 구역 잔재 정리도
            // DiscardFromPlay 가 함께 맡는다.
            DiscardFromPlay(c, reason);
        }

        /// <summary>플레이 영역의 카드 중 하나를 골라 버린다(제한 초과 등). 취소하면 null.</summary>
        public Card ChooseCardToDiscard(string title, string message, IList<Card> candidates, bool mandatory = false)
        {
            if (candidates == null || candidates.Count == 0) return null;
            var p = new ChoicePrompt
            {
                Title = title,
                Mode = ChoiceMode.TargetCharacter,
                Cancelable = !mandatory,   // 구간3 — 강제 버리기면 취소 금지
                CancelLabel = "취소"
            };
            foreach (Card c in candidates)
                p.Add(c.Name, c, c.Def.TypeName + (c.Def.Restricted ? " · 제한" : ""));
            int i = Choose(p);
            AbortPlayIfCanceled(i);
            if (i < 0 || i >= p.Options.Count) return null;
            return p.Options[i].Tag as Card;
        }

        public bool DuplicateUniqueInPlay(Card card)
        {
            if (card == null || !card.Def.Unique) return false;
            // 웨이브4 재검사 — 타워 디펜스 어벤져스 타워 요새 면(21100a)은 고유 규칙이
            //   적용되지 않아 각 플레이어가 어벤져스 타워 서포트를 낼 수 있고,
            //   손상 면(21100)에서는 타워 환경이 플레이에 있어 서포트를 낼 수 없다.
            // 정리1A C15 — 고유 규칙 예외는 전 재판 사본(03024·04021·21020)에 적용한다.
            if ((card.Def.Code == "21020" || card.Def.Code == "03024" || card.Def.Code == "04021") && IsTowerDefense && TdTower != null)
                return TdTower.Def.Code != "21100a";
            // v2.0 Phase 2 — 고유 카드는 **두 플레이어를 합쳐 1장**이다(3.9 · 3.7).
            // 1인에서는 Play 와 AllPlay 가 같으므로 동작이 바뀌지 않는다.
            foreach (Card c in AllPlay)
            {
                // 구간11: 시간대 분리 중에는 다른 시간대 고유 카드와 중복되지 않는다.
                PlayerState owner = ControllerOf(c);
                if (KangTimeSplit && owner != null && !KangSameZone(owner, Active)) continue;
                if (c != card && !c.FaceDown && c.Def.Unique && SameUniqueCard(c.Def, card.Def)) return true;
                foreach (Card a in c.Attachments)
                {
                    // 자기 자신은 중복이 아니다 — 38028 의무실 위에 놓인 고유 동료를
                    // 다시 플레이할 때 그 동료 자신이 부착물로 세어져 막히던 버그.
                    if (a == card || a.FaceDown) continue;   // 뒷면으로 숨긴 카드는 플레이 중이 아니다
                    if (a.Def.Unique && SameUniqueCard(a.Def, card.Def)) return true;
                }
            }
            // 봇 검수(2026-12-15) — RRG v1.8 Unique: 빌런 아닌 카드는 같은 제목의 플레이 중
            // 카드와 매칭되면 들어올 수 없다. 전에는 플레이어 플레이 영역만 봐서 네뷸라/가모라
            // 하수인이 먼저 있으면 같은 이름 동료를 낼 수 있었다. 하수인·부가 음모와 그
            // 부착물, 빌런 부착물까지 본다. 빌런 본체는 예외라 보지 않는다(빌런과 같은 이름의
            // 동료는 허용 — 조우 카드 진입 쪽 EncounterUniqueInPlay 가 빌런 매칭을 따로 본다).
            // 뒷면 카드(음모 아래 포로 등)는 플레이 중이 아니므로 제외한다.
            // 구간11 재검수 C — 조우 쪽 고유도 같은 시간대만 중복으로 본다.
            // Owner 없는 부가 음모·교전 상대 없는 하수인은 진입 기록(KangZoneTag)으로 귀속을 가린다.
            foreach (Card m in Minions)
            {
                if (m == null || m == card) continue;
                if (!KangCardInActiveZone(m)) continue;
                if (!m.FaceDown && m.Def != null && SameUniqueCard(m.Def, card.Def)) return true;
                foreach (Card a in m.Attachments)
                    if (a != null && a != card && !a.FaceDown && a.Def != null && SameUniqueCard(a.Def, card.Def)) return true;
            }
            foreach (Card s in SideSchemes)
            {
                if (s == null || s == card) continue;
                if (!KangCardInActiveZone(s)) continue;
                if (!s.FaceDown && s.Def != null && SameUniqueCard(s.Def, card.Def)) return true;
                foreach (Card a in s.Attachments)
                    if (a != null && a != card && !a.FaceDown && a.Def != null && SameUniqueCard(a.Def, card.Def)) return true;
            }
            if (Villain != null)
                foreach (Card a in Villain.Attachments)
                    if (a != null && a != card && !a.FaceDown && a.Def != null && SameUniqueCard(a.Def, card.Def)) return true;
            foreach (Card v in CrewVillains)   // 렉킹 크루 등 복수 빌런의 부착물(본체는 빌런 예외)
            {
                if (v == null || v == Villain) continue;
                if (!KangCardInActiveZone(v)) continue;   // 구간11 재검수 C
                foreach (Card a in v.Attachments)
                    if (a != null && a != card && !a.FaceDown && a.Def != null && SameUniqueCard(a.Def, card.Def)) return true;
            }
            // v3.7 (0-7) — 아이덴티티도 고유 인물이다. 로켓 라쿤 영웅으로 플레이하면서
            //  같은 이름의 동료(16019)를 낼 수 없다. (1인·2인 모두 — 두 플레이어의 영웅·일상 이름을 본다.)
            // v3.13.3 — 이름만으로 비교하지 않고 부제(subname)까지 본다. 호크아이(Kate Bishop, 04011)는
            //  호크아이 영웅(Clint Barton)과 다른 인물이다. 영웅 카드에는 부제가 없으므로,
            //  영웅과 비교할 때는 그 영웅의 일상 면 이름(Clint Barton)을 부제로 쓴다.
            foreach (PlayerState p in Players)
            {
                if (p == null || p.Identity == null) continue;
                if (KangTimeSplit && !KangSameZone(p, Active)) continue;
                if (UniqueMatchesPlayerCharacter(card.Def, p)) return true;
            }
            return false;
        }

        /// <summary>v3.13.3 — 같은 고유 카드/인물인가(이름 + 부제).</summary>
        private static bool SameUniqueCard(CardDef a, CardDef b)
        {
            if (a == null || b == null) return false;
            if (!string.IsNullOrEmpty(a.Code) && a.Code == b.Code) return true;
            if (!UniqueNameMatches(a, b)) return false;
            string asub = (a.Subname ?? "").Trim();
            string bsub = (b.Subname ?? "").Trim();
            if (asub.Length > 0 && bsub.Length > 0 && !string.Equals(asub, bsub, StringComparison.OrdinalIgnoreCase)) return false;
            return true;
        }

        /// <summary>v3.13.3 — 이 카드가 그 플레이어의 영웅/일상 인물과 같은 고유 인물인가.</summary>
        private static bool UniqueMatchesPlayerCharacter(CardDef card, PlayerState p)
        {
            if (card == null || p == null) return false;
            string sub = (card.Subname ?? "").Trim();
            // 영웅 이름과 같은가 — 영웅 카드의 부제는 그 영웅의 일상 면 이름이다.
            if (UniqueNameMatches(card, p.HeroDef))
            {
                if (sub.Length == 0) return true;
                if (p.HeroDef != null && string.Equals(sub, (p.HeroDef.Subname ?? "").Trim(), StringComparison.OrdinalIgnoreCase)) return true;
                if (p.AlterDef != null &&
                    (string.Equals(sub, (p.AlterDef.En ?? "").Trim(), StringComparison.OrdinalIgnoreCase) ||
                     string.Equals(sub, (p.AlterDef.Ko ?? "").Trim(), StringComparison.Ordinal))) return true;
                return false;
            }
            // 일상 면 이름과 같은가(피터 파커 같은 인물 이름).
            if (UniqueNameMatches(card, p.AlterDef))
            {
                if (sub.Length == 0 || p.AlterDef == null || string.IsNullOrEmpty(p.AlterDef.Subname)) return true;
                return string.Equals(sub, (p.AlterDef.Subname ?? "").Trim(), StringComparison.OrdinalIgnoreCase);
            }
            return false;
        }

        /// <summary>고유 판정 — 영어 이름이 같거나 한글 이름이 같으면 같은 인물로 본다(괄호 부제 제거).</summary>
        private static bool UniqueNameMatches(CardDef card, CardDef other)
        {
            if (card == null || other == null) return false;
            if (!string.IsNullOrEmpty(card.Code) && card.Code == other.Code) return true;
            string a = NormalizeUniqueName(card.Ko);
            string b = NormalizeUniqueName(other.Ko);
            if (a.Length > 0 && a == b) return true;
            string ae = NormalizeUniqueName(card.En);
            string be = NormalizeUniqueName(other.En);
            return ae.Length > 0 && ae == be;
        }

        /// <summary>고유 카드의 코드 — 테스트·검증용.</summary>
        public static bool SameUniqueCardForTest(CardDef a, CardDef b) { return SameUniqueCard(a, b); }

        /// <summary>이름 비교용 정규화 — 괄호 부제·공백·쉼표 문자 제거.
        /// 구간48 E6 — 쉼표 뒤를 잘라 버리면 "Nick Fury, Sr."(50054·54021)가 "Nick Fury"와
        /// 같은 제목이 돼 서로 다른 고유 인물이 중복으로 막혔다. 쉼표 뒤도 제목의 일부다
        /// ("Bob, Agent of Hydra"·"Loki, God of Lies"도 마찬가지 — 제목이 다르면 고유 중복 아님).</summary>
        private static string NormalizeUniqueName(string name)
        {
            if (string.IsNullOrEmpty(name)) return "";
            string s = name;
            int cut = s.IndexOfAny(new[] { '(', '（', '·' });
            if (cut > 0) s = s.Substring(0, cut);
            var sb = new System.Text.StringBuilder();
            foreach (char ch in s) if (!char.IsWhiteSpace(ch) && ch != ',') sb.Append(char.ToLowerInvariant(ch));
            return sb.ToString();
        }

        /// <summary>
        /// v2.0 Phase 2 — 어느 플레이어든 플레이 영역에 이 코드의 카드를 가지고 있는가(3.9).
        /// '고유'·'모든 캐릭터' 판정에 쓴다. 카드 소유자 기준 판정은 <see cref="InPlayByCode"/>.
        /// </summary>
        public bool InPlayByCodeAnyPlayer(string code)
        {
            foreach (PlayerState p in Players)
            {
                foreach (Card c in p.Play)
                {
                    if (c.Def.Code == code) return true;
                    if (c.Attachments.Any(a => a.Def.Code == code)) return true;
                }
            }
            return false;
        }

        /// <summary>
        /// 클릭해서 능력을 쓸 수 있는 카드(업그레이드·서포트) 전수 목록 — v1.8.3.
        /// UI 화이트리스트가 새 카드를 놓쳐 "발동 불가"가 되던 문제를 없앤다.
        /// </summary>
        private static readonly HashSet<string> ActivatableCodes = new HashSet<string>
        {
            // 코어
            "01006", "01008", "01064", "01091", "01092", "01093", "01015", "01018", "01068",   // 01008 웹슈터: 정리1A C11 클릭 조작 27039와 통일
            "01056", "01080", "01035", "01037", "01038", "01039", "01026", "01027", "01045", "01034",
            // 동료의 '행동' 능력(v1.8.9 — 예전엔 UI 목록에만 있어 엔진 쪽에서 빠져 있었다)
            "01020", "01030", "09002",
            // Wave 1 (캡틴 아메리카 · 미즈 마블 · 그린 고블린 · 모듈러)
            "03007", "03019", "03024", "03034", "05024", "03010", "05006", "05007", "05008",
            "05022", "05009", "02048", "02049",
            // Wave 1B (토르 · 닥터 스트레인지 · 블랙 위도우 · 헐크)
            "06008", "09011", "08007", "10007", "10008", "06034", "10018", "08023", "09009",
            "09008", "08005", "06017", "09025", "06025", "10023", "06007", "09018", "09019",
            "08016", "10024", "06010", "06009", "08009", "09010", "10009", "10010",
            "09026", "10032", "10029", "06002", "06012", "06020", "09012", "10012", "08011",
            "08019", "10011",
            // v1.9.0 — 레드 스컬의 부상
            "04002", "04003", "04010", "04033", "04034", "04015", "04016", "04021", "04041",
            "04042", "04046", "04047", "04048", "04011", "04013",
            // v1.9.2 — 앤트맨·와스프·퀵실버·스칼렛 위치 · 캉의 의무
            "12007", "12010", "12024", "14007", "14009", "14013", "14017", "14022", "14023",
            "14030", "15002", "15007", "15009", "13025",
            "11018", "11019", "11020", "11021",
            // v1.9.3 — 캠페인 기술 업그레이드(1번 클리어 보상). CanActivate 에 없어 클릭이 막히던 것을 연결.
            "04155", "04156", "04157", "04158",
            // v2.8 — 스타로드·가모라·드랙스·베놈 팩의 발동 카드
            "17007", "17021", "17023", "18008", "18027",
            "19002", "19013", "20007", "20008", "20011", "20015", "20022", "20029",
            // v3.16.2 — 사일록·엔젤(웨이브7-3)의 발동 카드 · 일상 행동이 있는 의무.
            "41008", "41022", "41023", "41024", "41033", "41025",
            "42009", "42010", "42018", "42024",
            // v3.16.3 — X-23·데드풀(웨이브7-4)의 발동 카드 · 일상 행동이 있는 의무.
            "43002", "43008", "43013", "43025", "43026", "43028",
            "44009", "44010", "44030", "44040", "44049", "44050", "44052", "44053", "44056", "44057", "44058",
            // 2026-12-15 의무 감사 — 꾸며낸 드라마·불화의 씨앗 일상 행동 클릭 연결.
            "40160", "40161"
        };

        /// <summary>이 카드를 클릭하면 능력이 발동하는가(업그레이드·서포트).</summary>
        public bool CanActivate(Card c)
        {
            if (c == null || c.Def == null) return false;
            // 봇 검수 — 뒷면 카드(음모 아래 포로·끼워진 동료 등)는 본문이 없어
            // 능력을 사용할 수 없다. 헬캣이 하이드라 감옥 아래에서 손으로 돌아오던 문제.
            if (c.FaceDown) return false;
            if (c.Zone != Zone.Play && c.Host == null && (Identity == null || !Identity.Attachments.Contains(c))) return false;
            // v3.7 (0-10) — 새 카드 등록 시스템에 발동(Activate) 처리기가 있으면 화이트리스트 없이도 클릭으로 쓸 수 있다.
            //  (로켓의 권총 16038 · 배터리 팩 16034 · 입자 포 16036 처럼 목록에 빠져 '발동 불가'가 되던 카드를 전수로 막는다.)
            return Cards.CardSystem.IsRegistered(c.Def.Code, Cards.CardTrigger.Activate)
                || IsRemovableAttachment(c)   // 빌런·아이덴티티 장착물 히어로/일상 행동 해제(2026-12-18 — 모바일 탭 연결)
                || GmwIsFirstPlayerActionCard(c)   // GMW — 행동이 적힌 음모·환경 카드 자체 클릭
                || (c.Def.Code == "16073b" && c == MainScheme)   // 위대한 수집품 (1B) 히어로 행동 — 메인 음모 자체 클릭(2026-12-18)
                || W72IsActivatable(c)   // 웨이브7 — 의무·장착·환경·메인 음모(뮤턴트 대학살) 클릭 행동
                || W99IsActivatable(c)   // Wave 9 코드 55
                || W97IsActivatable(c)   // Wave 9 코드 53 — 테크 팩·할렘의 수호자 클릭 행동
                || W98IsActivatable(c)   // Wave 9 — 첨단 무장·얼음에 갇히다 클릭 행동
                || W102IsActivatable(c) || W103IsActivatable(c) || W104IsActivatable(c)   // Wave 10 — 리더부 클릭 행동
                || W111IsActivatable(c) || W112IsActivatable(c) || W113IsActivatable(c)
                || c.Def.Code == "50181a" || c.Def.Code == "50182a" || c.Def.Code == "50183a" || c.Def.Code == "50170" || c.Def.Code == "50179" // 구간50 E9 이사 환경·검·체포 영장   // Wave 11 — 감각/의무·부하 빌런·구간 C 클릭 행동
                || ActivatableCodes.Contains(c.Def.Code) || MtsIsActivatable(c.Def.Code) || Wave4IsActivatable(c.Def.Code) || SmIsActivatable(c.Def.Code) || W5FIsActivatable(c.Def.Code)
                || c.Def.Code == "27131";   // v3.5 — 흔한 범죄자(하수인 클릭 일상 행동)
        }

        // v3.3 — 27127 거리의 공황: [[장소]]·[[페르소나]] 서포트의 본문이 무효다.

        /// <summary>v3.1 (Wave 4 3/3) — 클릭해서 능력을 쓰는 영웅 팩 카드.</summary>
        public static bool Wave4IsActivatable(string code)
        {
            switch (code)
            {
                case "23003":   // 탄약고
                case "23006":   // 미사일 발사대
                case "23007":   // 어깨 캐논
                case "25003":   // 애너벨 릭스
                case "26004":   // 616 히코리 브랜치 레인
                case "24007":   // 확립된 지배력(일상 행동)
                case "24008":   // 더 후드의 망토(히어로 행동)
                case "24009":   // 더 후드의 권총(히어로 행동)
                    return true;
                default: return false;
            }
        }

        // ────────────────────────────────────── 화살표(→) 비용 선불 검사 (v1.9.1 · 원칙 1)        //
        // 카드 본문의 '→' 왼쪽은 전부 비용이다. 지금 치를 수 없으면 효과를 시작조차 하지 않는다.
        // (예전에는 자원이 없어도 결제 창을 열고, 결제를 취소하면 카드만 소진되는 경우가 있었다.)

        private static readonly Regex ArrowToken = new Regex(@"\[(mental|physical|energy|wild)\]", RegexOptions.Compiled);

        /// <summary>본문에서 '→' 왼쪽(비용) 부분만 뽑는다. 화살표가 여러 개면 null(카드별 처리기에 맡긴다).</summary>
        private static string ArrowCostText(string text)
        {
            if (string.IsNullOrEmpty(text)) return null;
            string[] lines = text.Replace("\r\n", "\n").Split('\n');
            string cost = null;
            int arrows = 0;
            foreach (string line in lines)
            {
                int i = line.IndexOf('→');
                if (i < 0) continue;
                arrows++;
                cost = (cost == null ? "" : cost + " ") + line.Substring(0, i);
            }
            return arrows == 1 ? cost : null;
        }

        /// <summary>'이 카드(카드명)를 소진'이 비용에 들어 있는가.</summary>
        private static bool NeedsSelfExhaust(Card c, string cost)
        {
            if (string.IsNullOrEmpty(cost) || cost.IndexOf("소진", StringComparison.Ordinal) < 0) return false;
            return cost.IndexOf("이 카드를", StringComparison.Ordinal) >= 0 ||
                   (!string.IsNullOrEmpty(c.Def.Ko) && cost.IndexOf(c.Def.Ko, StringComparison.Ordinal) >= 0);
        }

        /// <summary>
        /// 구간22 E1 — 화살표 비용의 "카운터 제거"가 이 카드 자신의 카운터인가.
        /// "X에서 … 카운터"·"X의 … 카운터"로 출처가 명시되면 X가 이 카드(또는
        /// "이 카드"·"이곳")일 때만 자기 카운터다. 출처 표기가 없으면 자기 카운터로 본다
        /// (웹슈터의 "웹 카운터를 1개 제거" 등).
        /// </summary>
        private static bool CounterCostIsSelf(Card c, string cost)
        {
            int counterAt = cost.IndexOf("카운터", StringComparison.Ordinal);
            if (counterAt < 0) return true;
            string before = cost.Substring(0, counterAt);
            string source = null;
            // 구간65 E2 — "아이언 피스트에게서 기 카운터"(64010·64011)처럼
            // 출처가 "에게서"로 적힌 경우도 출처 이름만 남긴다. "그에게서"는
            // 아래 자기 지칭 검사("그에게")로 이어져 자기 카운터로 남는다.
            int fromAt = before.LastIndexOf("에게서", StringComparison.Ordinal);
            if (fromAt >= 0) source = before.Substring(0, fromAt);
            else
            {
                fromAt = before.LastIndexOf("에서", StringComparison.Ordinal);
                if (fromAt >= 0) source = before.Substring(0, fromAt);
            }
            if (source == null)
            {
                int possAt = before.LastIndexOf("의 ", StringComparison.Ordinal);
                if (possAt >= 0) source = before.Substring(0, possAt);
            }
            if (source == null) return true;
            // "미사일 발사대를 소진하고 워 머신"처럼 앞 절을 떼고 출처 이름만 남긴다.
            foreach (string sep in new[] { "하고 ", ": ", "• ", ", ", "— " })
            {
                int i = source.LastIndexOf(sep, StringComparison.Ordinal);
                if (i >= 0) source = source.Substring(i + sep.Length);
            }
            source = source.Trim().Trim('<', '>', 'b', '/');
            if (source.Length == 0) return true;
            if (source == "이 카드" || source == "이곳" || source == "여기" ||
                source == "그에게" || source == "그녀에게" ||
                source == "그" || source == "그녀") return true;
            string ko = c.Def != null ? c.Def.Ko : null;
            if (string.IsNullOrEmpty(ko)) return true;
            return source == ko || ko.StartsWith(source + " ", StringComparison.Ordinal);
        }

        /// <summary>비용의 자원 요구를 지금 지불할 수 있는지 — 부족하면 '정신 2개가' 같은 문구, 충분하면 null.</summary>
        /// <param name="playing">지금 내려는 카드 — [[준비]] 카드에만 쓰는 건틀릿(08007) 같은 조건부 자원을 합산하려면 필요하다.</param>
        private string ResourceShortfall(string cost, Card playing = null)
        {
            if (string.IsNullOrEmpty(cost)) return null;
            if (cost.IndexOf("자원", StringComparison.Ordinal) < 0) return null;
            // "자원 X개"처럼 가변 비용은 카드별 처리기가 판정한다.
            if (Regex.IsMatch(cost, @"자원\s*[XxＸ]")) return null;

            int needM = 0, needP = 0, needE = 0, needAny = 0, tokens = 0;
            foreach (Match m in ArrowToken.Matches(cost))
            {
                tokens++;
                switch (m.Groups[1].Value)
                {
                    case "mental": needM++; break;
                    case "physical": needP++; break;
                    case "energy": needE++; break;
                    default: needAny++; break;
                }
            }
            Match num = Regex.Match(cost, @"자원\s*(\d+)\s*개");
            if (num.Success && tokens == 0) needAny = int.Parse(num.Groups[1].Value);
            if (tokens == 0 && needAny == 0) return null;

            int aM = 0, aP = 0, aE = 0, aW = 0;
            foreach (ResourceOption o in BuildPaymentOptions(playing))
            {
                if (o.Value <= 0) continue;
                switch (o.Type)
                {
                    case "mental":
                    case "metal": aM += o.Value; break;   // PaymentRules와 같은 취급
                    case "physical": aP += o.Value; break;
                    case "energy": aE += o.Value; break;
                    case "wild": aW += o.Value; break;
                }
            }
            // 만능은 한 칸에만 쓰인다 — 고정 요구의 부족분을 먼저 만능으로 메운다.
            int wildLeft = aW;
            int mNeed = Math.Max(0, needM - aM); int mUse = Math.Min(mNeed, wildLeft); wildLeft -= mUse;
            int pNeed = Math.Max(0, needP - aP); int pUse = Math.Min(pNeed, wildLeft); wildLeft -= pUse;
            int eNeed = Math.Max(0, needE - aE); int eUse = Math.Min(eNeed, wildLeft); wildLeft -= eUse;
            int mShort = mNeed - mUse;
            int pShort = pNeed - pUse;
            int eShort = eNeed - eUse;
            // '아무 자원 N개'(27133 자원봉사 "원하는 종류의 자원 2개")는 종류를 가리지
            // 않으므로, 고정 요구를 채우고 남은 정신·육체·에너지와 남은 만능을 모두 센다.
            // 전에는 남은 만능만 세어 일반 자원만으로는 발동이 막혔다.
            int anyLeft = Math.Max(0, aM - needM) + Math.Max(0, aP - needP) +
                          Math.Max(0, aE - needE) + wildLeft;
            int anyShort = Math.Max(0, needAny - anyLeft);
            if (mShort <= 0 && pShort <= 0 && eShort <= 0 && anyShort <= 0) return null;

            var parts = new List<string>();
            if (mShort > 0) parts.Add("정신 " + mShort);
            if (pShort > 0) parts.Add("육체 " + pShort);
            if (eShort > 0) parts.Add("에너지 " + eShort);
            if (anyShort > 0) parts.Add("아무 자원 " + anyShort);
            return string.Join("·", parts) + "개가";
        }

        /// <summary>
        /// 발동 전에 화살표 왼쪽 비용을 치를 수 있는지 본다(원칙 1).
        /// null 이면 발동 가능, 문자열이면 막는 이유. 클릭 발동 카드가 아니면 null(반응·난입은 각자 판정).
        /// </summary>
        public string AbilityBlockReason(Card c)
        {
            if (c == null || c.Def == null) return "카드가 없습니다.";
            if (!CanActivate(c)) return null;
            // 결정8-8 — 금속에 휘감기다: 필드의 공격·저지·방어·회복 라벨 능력도 막는다.
            if (W6WrappedBlocksLabel(c.Def))
                return "금속에 휘감기다: 공격·저지·방어·회복 라벨 능력을 발동할 수 없습니다.";
            // GMW 첫 번째 플레이어 행동은 밀라노 소진이 비용이다 — 밀라노가 없거나
            // 이미 소진됐으면 눌러도 아무 일이 없으므로 이유를 먼저 알려 준다(2026-12-18).
            if (GmwIsFirstPlayerActionCard(c))
            {
                Card milano = GmwMilano;
                if (milano == null) return $"{c.Def.Ko}: 밀라노가 플레이에 없어 첫 번째 플레이어 행동을 쓸 수 없습니다.";
                if (milano.Exhausted) return "밀라노는 이미 소진되었습니다.";
            }
            // 위대한 수집품 (1B) 히어로 행동 — 비용이 '히어로 소진 또는 자원 2개'라
            // 아래 자원 부족 판정만으로는 소진으로 낼 수 있는 경우까지 막는다(2026-12-18).
            if (c.Def.Code == "16073b")
            {
                if (GmwCollectionActionAvailable) return null;
                if (Collection.Count == 0) return "수집품에 버릴 카드가 없습니다.";
                if (Form != Form.Hero) return "위대한 수집품은 히어로 형태에서만 발동할 수 있습니다.";
                return "위대한 수집품: 히어로가 소진됐고 자원 2개도 낼 수 없거나 이번 라운드에 이미 사용했습니다.";
            }
            // 뮤턴트 대학살 (2B) 행동 — 준비된 몰록 동료와 조우 버린 더미의 '숨어!'가 있어야 한다.
            if (c.Def.Code == "40078" || c.Def.Code == "40078b")
            {
                if (!EncounterDiscard.Any(x => x.Def != null && x.Def.Code == "40080"))
                    return "조우 버린 더미에 '숨어!'가 없습니다.";
                if (!AllPlay.Any(x => x.Def != null && x.Def.Code == "40079" && !x.Exhausted))
                    return "소진할 수 있는 몰록 동료가 없습니다.";
                return null;
            }
            // v1.9.3 — 기술 절도(12026): [[기술]] 플레이어 카드의 본문은 없는 것으로 친다.
            string blanked = TextBlankBlock(c);
            if (blanked != null) return blanked;
            // 2026-12-19 — 호크아이의 화살통(04003)·조지 스테이시(27007): 장착된 카드를
            // "손에 있는 것처럼 플레이"하는 것은 소진 행동이 아니다. 소진은 화살 찾기/
            // 이벤트 장착만 막으므로, 밑에 카드가 있으면 소진 중에도 클릭 발동을 연다
            // (선택 창에서 소진 행동 쪽은 비활성으로 표시된다). 화살은 전부 히어로
            // 행동 이벤트라 일상 형태에서는 아래 폼 검사가 그대로 막는다.
            if ((c.Def.Code == "04003" || c.Def.Code == "27007") && c.Attachments.Count > 0 &&
                (c.Def.Code != "04003" || Form == Form.Hero))
                return null;
            string text = c.Def.Text ?? "";
            // 구간5B — 바론 제모(03028): 저지 분류 능력((thwart))은 비용을 내기 전에 막는다.
            // 저지가 아닌 위협 제거 능력은 막지 않는다.
            if (ThwartBlockedByZemo && c.Def.TextEn != null &&
                (c.Def.TextEn.IndexOf("(thwart)", StringComparison.OrdinalIgnoreCase) >= 0 ||
                 c.Def.TextEn.IndexOf("/thwart)", StringComparison.OrdinalIgnoreCase) >= 0))
                return "바론 제모와 교전 중이라 저지할 수 없습니다.";
            string cost = ArrowCostText(text);

            // 정리1D — 39065 내가 하는 거 봐: 강제 난입 수동 선언은 형태와 무관하게
            // 가능해야 하므로 일상 행동 폼 검사로 클릭 자체를 막지 않는다.
            // 일상 행동 조건(일상 형태·혼란·미소진)은 선택창에서 비활성으로 가른다.
            if (c.Def.Code == "39065") return null;

            // 폼 조건 — 능력 머리말이 한쪽 폼뿐이면 그 폼에서만 발동한다.
            bool heroOnly = text.IndexOf("<b>히어로 행동</b>", StringComparison.Ordinal) >= 0;
            bool alterOnly = text.IndexOf("<b>일상 행동</b>", StringComparison.Ordinal) >= 0;
            bool plain = text.IndexOf("<b>행동</b>", StringComparison.Ordinal) >= 0;
            if (heroOnly && !alterOnly && !plain && Form != Form.Hero)
                return $"{Josa.Eun(c.Def.Ko)} 히어로 형태에서만 발동할 수 있습니다.";
            if (alterOnly && !heroOnly && !plain && Form != Form.AlterEgo)
                return $"{Josa.Eun(c.Def.Ko)} 일상 형태에서만 발동할 수 있습니다.";

            // v3.16.14 — 구금실 비용은 선택지(종류 자원 또는 아무 자원 3개)라 핸들러가 검사한다.
            if (c.Def.Code == "50105a" || c.Def.Code == "50106a" || c.Def.Code == "50107a" || c.Def.Code == "50108a") return null;
            // 구간62 P6 — 전기 충전(60079): 첫 화살표 비용이 강제 난입 쪽이라
            // 아래 자원 부족 판정이 닿지 않는다. 충전 카운터와 결제 가능 여부를 본다.
            if (c.Def.Code == "60079")
            {
                if (c.Counters <= 0) return "전기 충전에 충전 카운터가 없습니다.";
                var opts60079 = BuildPaymentOptions(c).Where(o => o.Value > 0).ToList();
                bool canPay60079 = opts60079.Any(o => o.Type == "energy" || o.Type == "wild") ||
                                   opts60079.Sum(o => o.Value) >= 2;
                return canPay60079 ? null
                    : "전기 충전: [energy] 자원 1개 또는 종류 무관 자원 2개가 부족해 발동할 수 없습니다.";
            }
            // 구간62 P6 — 미술품(60122~60125): 자원 1개 또는 히어로 소진이라
            // 히어로가 소진됐고 자원도 없으면 눌러도 아무 일이 없다.
            if (c.Def.Code == "60122" || c.Def.Code == "60123" ||
                c.Def.Code == "60124" || c.Def.Code == "60125")
            {
                if (Identity != null && !Identity.Exhausted) return null;
                string needType = c.Def.Code == "60122" ? "mental"
                    : c.Def.Code == "60124" ? "physical"
                    : c.Def.Code == "60125" ? "energy" : "wild";
                bool canPayArt = BuildPaymentOptions(c).Any(o => o.Value > 0 &&
                    (o.Type == needType || o.Type == "wild"));
                return canPayArt ? null
                    : $"{Josa.Eun(c.Def.Ko)} 히어로가 소진됐고 낼 자원도 없어 발동할 수 없습니다.";
            }
            if (cost == null) return null;
            if (c.Exhausted && NeedsSelfExhaust(c, cost))
                return $"{Josa.Iga(c.Name)} 이미 소진되었습니다.";
            // 구간22 E1 — 제거할 카운터가 이 카드의 것이 아닐 수 있다(미사일 발사대 23006은
            //   워 머신의 탄약 카운터, 레이 쿵 64006은 아이덴티티의 기 카운터). 출처가
            //   다른 카드로 명시된 비용은 이 카드의 카운터 수로 막지 않는다(핸들러가 검사).
            if (W91UsableCounters(c) <= 0 && cost.IndexOf("카운터", StringComparison.Ordinal) >= 0 &&   // 정리1A Uses — 다목적 카운터도 활성화 비용
                cost.IndexOf("제거", StringComparison.Ordinal) >= 0 && CounterCostIsSelf(c, cost))
                return $"{c.Name}에 제거할 카운터가 없습니다.";

            // 구간38 E10 — 티타늄 외골격(40091)은 상태 카드 제거가 대체 비용이라 자원 부족으로 막지 않는다.
            if (c.Def.Code == "40091" && c.Host != null &&
                (c.Host.StunCards > 0 || c.Host.ConfuseCards > 0 || c.Host.Stunned || c.Host.Confused))
                return null;
            string shortBy = ResourceShortfall(cost, c);
            if (shortBy != null) return $"{c.Def.Ko}: {shortBy} 부족해 발동할 수 없습니다.";
            return null;
        }

        // ────────────────────────────────────────── 결제

        public List<ResourceOption> BuildPaymentOptions(Card playing)
        {
            var opts = new List<ResourceOption>();

            foreach (Card c in Hand)
            {
                if (playing != null && ReferenceEquals(c, playing)) continue;
                // 웨이브4 재검사 — 단결(21018): 인쇄 자원이 없고 조종하는 동료 수만큼 만능을 생성한다.
                if (c.Def.Code == "21018")
                {
                    int allies = Play.Count(x => x.Def.Kind == CardType.Ally);
                    int value = Math.Min(3, allies);
                    opts.Add(new ResourceOption
                    {
                        Id = "hand:" + c.Uid + ":wild",
                        Label = c.Name + " (" + CardText.IconsKo("wild", value) + ")",
                        Type = "wild",
                        Value = value,
                        Card = c,
                        Source = "hand"
                    });
                    continue;
                }
                // 전수 재검사 — 10007 한계 없는 힘: "Spend this card only in hero form."
                if (c.Def.Code == "10007" && Form != Form.Hero) continue;
                // 성향의 힘(정의·지휘·공격·보호의 힘) — 같은 성향 카드의 비용을 낼 때 자원 2배.
                // v1.8.5 — 코드 목록 대신 카드의 성향으로 판단해 코어/재판본(01079·05016·09017 등)을 모두 같은 규칙으로 처리한다.
                if (c.Def.Code == "40028")
                {
                    // v3.16 — 정신의 힘(40028): [[사이오닉]] 카드의 비용을 낼 때 자원 2배.
                    bool doubled = playing != null && playing.Def.Faction != Faction.Encounter && HasTrait(playing, "Psionic");
                    opts.Add(new ResourceOption
                    {
                        Id = "hand:" + c.Uid,
                        Label = c.Name + " (" + CardText.IconsKo("mental", doubled ? 2 : 1) + ")",
                        Type = "mental",
                        Value = doubled ? 2 : 1,
                        Card = c,
                        Source = "hand"
                    });
                    continue;
                }
                if (c.Def.Code == "41021")
                {
                    // v3.16.2 — 정신의 힘(사일록 재판): [[사이오닉]] 카드의 비용을 낼 때 자원 2배.
                    bool doubled = playing != null && playing.Def.Faction != Faction.Encounter && HasTrait(playing, "Psionic");
                    opts.Add(new ResourceOption
                    {
                        Id = "hand:" + c.Uid,
                        Label = c.Name + " (" + CardText.IconsKo("mental", doubled ? 2 : 1) + ")",
                        Type = "mental",
                        Value = doubled ? 2 : 1,
                        Card = c,
                        Source = "hand"
                    });
                    continue;
                }
                if (c.Def.Code == "42022" || c.Def.Code == "53028")
                {
                    // v3.16.2 — 비행의 힘(42022): [[비행]] 카드의 비용을 낼 때 자원 2배. (53028 재판)
                    bool doubled = playing != null && playing.Def.Faction != Faction.Encounter && HasTrait(playing, "Aerial");
                    opts.Add(new ResourceOption
                    {
                        Id = "hand:" + c.Uid,
                        Label = c.Name + " (" + CardText.IconsKo("energy", doubled ? 2 : 1) + ")",
                        Type = "energy",
                        Value = doubled ? 2 : 1,
                        Card = c,
                        Source = "hand"
                    });
                    continue;
                }
                if (c.Def.Kind == CardType.Resource && IsPowerResource(c.Def))
                {
                    bool doubled = playing != null && playing.Def.Faction == c.Def.Faction;
                    opts.Add(new ResourceOption
                    {
                        Id = "hand:" + c.Uid,
                        Label = c.Name + " (" + CardText.IconsKo("wild", doubled ? 2 : 1) + ")",
                        Type = "wild",
                        Value = doubled ? 2 : 1,
                        Card = c,
                        Source = "hand"
                    });
                    continue;
                }
                // 웨이브7 검수(44) — Self 자원(44025~44027): 피해 5 미만이면 2배, 없으면 3배.
                if (c.Def.Code == "44025" || c.Def.Code == "44026" || c.Def.Code == "44027")
                {
                    int dmg = Identity != null ? Identity.Damage : 0;
                    int mult = dmg == 0 ? 3 : dmg < 5 ? 2 : 1;
                    string type = c.Def.Res.Count > 0 ? c.Def.Res[0] : "wild";
                    opts.Add(new ResourceOption
                    {
                        Id = "hand:" + c.Uid,
                        Label = c.Name + " (" + CardText.IconsKo(type, mult) + ")",
                        Type = type,
                        Value = mult,
                        Card = c,
                        Source = "hand"
                    });
                    continue;
                }
                // v3.16.3 — 44007 몽타주: 가속 토큰 1개당 [wild] 1개 추가(최대 3개 추가).
                if (c.Def.Code == "44007")
                {
                    int extra = W74MontageExtra;
                    opts.Add(new ResourceOption
                    {
                        Id = "hand:" + c.Uid,
                        Label = c.Name + " (" + CardText.IconsKo("wild", 1 + extra) + ")",
                        Type = "wild",
                        Value = 1 + extra,
                        Card = c,
                        Source = "hand"
                    });
                    continue;
                }
                if (c.Def.Res.Count == 0)
                {
                    opts.Add(new ResourceOption
                    {
                        Id = "hand:" + c.Uid,
                        Label = c.Name + " (자원 없음)",
                        Type = "none",
                        Value = 0,
                        Card = c,
                        Source = "hand"
                    });
                    continue;
                }
                var byType = new Dictionary<string, int>();
                foreach (string r in c.Def.Res)
                {
                    if (!byType.ContainsKey(r)) byType[r] = 0;
                    byType[r]++;
                }
                foreach (KeyValuePair<string, int> kv in byType)
                {
                    opts.Add(new ResourceOption
                    {
                        Id = "hand:" + c.Uid + ":" + kv.Key,
                        Label = c.Name + " (" + CardText.IconsKo(kv.Key, kv.Value) + ")",
                        Type = kv.Key,
                        Value = kv.Value,
                        Card = c,
                        Source = "hand"
                    });
                }
            }

            // 구간28 확정4 — 통제 불능(29038): 손 카드의 인쇄 자원을 전부 [energy]로 취급한다.
            //   수치 세기(W5FHandEnergyCount)만 반영되고 실제 결제 선택지는 원래 종류였다.
            //   2배·배수 계산은 그대로 두고 종류만 바꾼다. 인쇄 자원이 없는 카드(단결 21018)는 제외.
            if (Identity != null && Identity.Attachments.Any(a => a.Def.Code == "29038" && !IsTextBlanked(a)))
            {
                var merged = new List<ResourceOption>();
                foreach (ResourceOption o in opts)
                {
                    if (o.Source != "hand" || o.Card == null || o.Card.Def.Res.Count == 0 || o.Type == "none")
                    { merged.Add(o); continue; }
                    ResourceOption same = merged.FirstOrDefault(x => x.Source == "hand" && x.Card == o.Card && x.Type == "energy");
                    if (same != null) { same.Value += o.Value; same.Label = same.Card.Name + " (" + CardText.IconsKo("energy", same.Value) + ")"; }
                    else
                    {
                        o.Type = "energy";
                        o.Id = "hand:" + o.Card.Uid + ":energy";
                        o.Label = o.Card.Name + " (" + CardText.IconsKo("energy", o.Value) + ")";
                        merged.Add(o);
                    }
                }
                opts.Clear(); opts.AddRange(merged);
            }

            foreach (Card c in Play)
            {
                // v1.9.3 — 기술 절도(12026): [[기술]] 카드의 본문이 무효면 자원 생성도 없다.
                if (c.Def.Code == "01008" && !c.FaceDown && !IsTextBlanked(c) && !c.Exhausted && c.Counters > 0 && Form == Form.Hero)
                {
                    opts.Add(new ResourceOption
                    {
                        Id = "web:" + c.Uid,
                        Label = "웹슈터 (만능 1, 카운터 " + c.Counters + ")",
                        Type = "wild",
                        Value = 1,
                        Card = c,
                        Source = "webshooter"
                    });
                }
            }

            // 페퍼 포츠 — 버린 더미 맨 위 카드의 자원을 생성
            Card pepper = Play.FirstOrDefault(c => c.Def.Code == "01033" && !c.Exhausted && !IsTextBlanked(c));   // 구간1 재검수 — 본문 무효면 자원 생성 없음
            if (pepper != null && Discard.Count > 0)
            {
                // 해결 중인 이벤트 카드는 효과가 끝난 뒤 버린 더미로 가는 것이 원작 순서인데
                // 엔진은 해결 전에 버린 더미 맨 위에 올려 둔다. 메이크 더 콜(01071)처럼
                // 효과 안에서 비용을 지불할 때 그 카드(정신 1)가 맨 위를 덮어, 원래 맨 위의
                // 2자원 카드 대신 1개만 생성되던 문제(2026-12-26 보고) — 해결 중인 이벤트는
                // 건너뛰고 그 아래 카드를 맨 위로 본다.
                int topIdx = Discard.Count - 1;
                if (ResolvingEventCard != null && Discard[topIdx] == ResolvingEventCard) topIdx--;
                Card top = topIdx >= 0 ? Discard[topIdx] : null;
                if (top != null) {
                var counts = new Dictionary<string, int>();
                foreach (string r in top.Def.Res)
                {
                    if (!counts.ContainsKey(r)) counts[r] = 0;
                    counts[r]++;
                }
                foreach (KeyValuePair<string, int> kv in counts)
                {
                    opts.Add(new ResourceOption
                    {
                        Id = "pepper:" + pepper.Uid + ":" + kv.Key,
                        Label = "페퍼 포츠 (" + top.Name + " → " + CardText.IconsKo(kv.Key, kv.Value) + ")",
                        Type = kv.Key,
                        Value = kv.Value,
                        Card = pepper,
                        Source = "pepper"
                    });
                }
                }
            }

            if (ScientistAvailable)
            {
                opts.Add(new ResourceOption
                {
                    Id = "scientist",
                    Label = "과학자 (정신 1, 라운드 1회)",
                    Type = "mental",
                    Value = 1,
                    Card = Identity,
                    Source = "scientist"
                });
            }
            AddWave1ResourceOptions(opts, playing);
            AddWave1BResourceOptions(opts, playing);
            AddWave2ResourceOptions(opts, playing);
            // v2.8 — 팩 미지정 자원 핸들러(스타로드·가모라·베놈 자원 카드).
            foreach (Card c in Play) Cards.CardSystem.TryResourceOption(this, c, playing, opts, Cards.CardSystem.CoreOnly);
            // 구간28 확정10 — ironheart·spdr 팩 자원 핸들러(브론 29004·독창성 29027·목적의
            //   명확성 31029)가 등록만 되고 호출이 없어 선택지가 뜨지 않았다. 장착물도 훑는다.
            foreach (Card c in Play)
            {
                Cards.CardSystem.TryResourceOption(this, c, playing, opts, "ironheart");
                Cards.CardSystem.TryResourceOption(this, c, playing, opts, "spdr");
                foreach (Card a in c.Attachments)
                {
                    Cards.CardSystem.TryResourceOption(this, a, playing, opts, "ironheart");
                    Cards.CardSystem.TryResourceOption(this, a, playing, opts, "spdr");
                }
            }
            if (Identity != null)
                foreach (Card a in Identity.Attachments)
                {
                    Cards.CardSystem.TryResourceOption(this, a, playing, opts, "ironheart");
                    Cards.CardSystem.TryResourceOption(this, a, playing, opts, "spdr");
                }
            // 웨이브6 검수 A — 엑스젯(32020)은 [[엑스맨]] 아이덴티티 플레이어를 위해 자원을 생성하므로
            // 다른 플레이어가 조종해도 지금 지불하는 플레이어가 [[엑스맨]]이면 쓸 수 있다.
            if (PlayerCount > 1)
                foreach (PlayerState pl in PlayersInPlayerOrder())
                {
                    if (pl == Active || pl.Defeated) continue;
                    foreach (Card c in pl.Play.Where(x => x.Def != null && (x.Def.Code == "32020" || x.Def.Code == "36023")).ToList())
                        Cards.CardSystem.TryResourceOption(this, c, playing, opts, Cards.CardSystem.CoreOnly);
                }
            // v2.7 — 밀라노(소진 → 만능 1).
            GmwAddMilanoResource(opts);
            // v2.8 — 베놈 공생체 유대(피해 1 → 만능 1, 페이즈 1회).
            Wave3AddVenomBondOption(opts);
            W5FAddResourceOptions(opts, playing);   // v3.4 슈퍼노바 헬멧 · 카툰 카운터 · 동기화율
            W63AddResourceOptions(opts);            // v3.12 사이오닉 유대
            W5FDoubleWildForPlaying(opts, playing);  // v3.4 광속 비행 · 막 쏘기 · 성향의 힘
            AddHelpPaymentOptions(opts, playing);    // v3.6 — 2인 대납(다른 플레이어의 자원 카드, 위험 중 제외)
            W73AddResourceOptions(opts, playing);    // v3.16.2 — 사일록 [[사이 에너지]] 업그레이드(소진 → 자원)
            W74AddResourceOptions(opts, playing);    // v3.16.3 — 굳은 결의 · Self 자원(피해에 따라 2·3배)
            W81AddResourceOptions(opts, playing);    // Wave 8 — 파워 벨트 · 우리 모두의 힘
            W82AddResourceOptions(opts, playing);    // v3.16.9 — 블러드젬(소진 + 피해 2 → [wild])
            W84AddResourceOptions(opts, playing);    // v3.16.11 — 주빌리 · X-유전자 · 꼬리 · 투구
            W91AddResourceOptions(opts, playing);   // v3.16.14 — 지원 인력 · 퓨리의 시계 · 조직 지원 · 젬마 시먼스
            W98AddResourceOptions(opts, playing);   // Wave 9 — 사이버네틱 팔(54002)
            W99AddResourceOptions(opts, playing);   // Wave 9 — 통합 전선 [wild][wild]
            W97AddResourceOptions(opts, playing);   // Wave 9 — 팔콘의 무리 · 자원 비축
            W101AddResourceOptions(opts, playing);  // Wave 10 — 캣츠 헤드 아뮬릿·외계 신체
            W105AddResourceOptions(opts, playing);  // Wave 10 — 에너지 흡수(58006) 등
            W106AddResourceOptions(opts, playing);  // Wave 10 — 올림푸스·퀀캐리어
            W111AddResourceOptions(opts, playing);  // Wave 11 — 미국 수어(60043) 히어로 자원(이벤트 결제만)
            W117AddResourceOptions(opts, playing);  // Wave 11 구간 G — 디펜더스(64033) 손패 자원
            return opts;
        }

        /// <summary>피터 파커의 '과학자'를 아직 안 썼고 지금 일상 형태일 때만 참.</summary>
        public bool ScientistAvailable
        {
            // v3.15.17 — Limit once per 공용 게이트로 이관(RRG p.26-27). ScientistUsed 쓰기는 골든·테스트 호환용으로만 남긴다.
            get { return Form == Form.AlterEgo && AlterDef.Code == "01001b" && LimitUsage.CanUse(Cards.LimitRegistry.ForAbility("01001b", "scientist"), Identity, Active); }
        }

        /// <summary>성향의 힘 카드인가(정의·지휘·공격·보호의 힘) — 같은 성향 카드의 비용을 낼 때 자원 2배.</summary>
        public static bool IsPowerResource(CardDef d)
        {
            if (d == null || d.Kind != CardType.Resource) return false;
            // 웨이브4 재검사 — 성향 자원 카드가 전부 '힘' 카드는 아니다(결의 22016 등은 2배가 아님).
            // 본문에 2배 문구가 있는 카드만 해당한다.
            string t = d.TextEn ?? "";
            if (t.IndexOf("Double the number of resources", StringComparison.OrdinalIgnoreCase) < 0) return false;
            return d.Faction == Faction.Justice || d.Faction == Faction.Leadership ||
                   d.Faction == Faction.Aggression || d.Faction == Faction.Protection;
        }

        public static string ResName(string type)
        {
            switch (type)
            {
                case "mental": return "정신";
                case "physical": return "육체";
                case "energy": return "에너지";
                case "wild": return "만능";
                default: return "없음";
            }
        }

        // 구간12 판단15 — 핌 카운터 동료(12011 앤트맨·13012 와스프)의 초과 지불 캡처.
        //   플레이 결제에서 실제로 생성한 자원 아이콘 수에서 유효비용(할인·증가 반영)을
        //   뺀 값이 초과 지불이다. 2아이콘 카드로 비용보다 많이 내면 그만큼 센다.
        //   PlayingOverpayEnergy는 와스프용 [energy](만능 포함) 초과분만 따로 센 값이다.
        //   등장 핸들러가 등장 시점에 넘겨받아 지우므로 이전 플레이 값이 새지 않는다.
        public Card PlayingOverpayCard;
        public int PlayingOverpay;
        public int PlayingOverpayEnergy;

        /// <summary>비용을 지불하고 카드를 플레이한다.
        /// 구간22 재검수 E4 — 실제로 플레이가 성사됐으면 true, 차단·비용 부족·취소로
        /// 플레이하지 못했으면 false. 블랙 팬서(23012)처럼 손패 잔류 여부로 성패를
        /// 가리면 효과가 자기 자신을 손으로 되돌린 경우까지 실패로 오인하므로,
        /// 호출처가 이 반환값으로 구분한다. 기존 호출처는 반환값을 무시해도 된다.</summary>
        public bool PlayCard(Card card)
        {
            LogAction("play", card);
            if (GameEnded || card == null || !Hand.Contains(card)) return PlayCardCore(card);
            PlayTxn txn = SnapshotPlay();
            _playTxn = txn;
            try
            {
                using (EffectScope(card)) return PlayCardCore(card);
            }
            catch (PlayCanceledException)
            {
                RestorePlay(txn);
                Say($"{card.Name}: 사용을 취소했습니다. 비용과 카드가 되돌아갑니다.");
                Ui.Sound(SoundKind.Deny);
                Ui.Refresh();
                return false;
            }
            finally
            {
                _playTxn = null;
            }
        }

        private bool PlayCardCore(Card card)
        {
            if (GameEnded) return false;
            if (Phase != Phase.Player && !W73WarpathEventWindow)
            {
                Say("지금은 플레이어 페이즈가 아닙니다.");
                return false;
            }
            if (card == null || !Hand.Contains(card)) return false;
            if (W74MercBlocks(card))
            {
                Say("입담 좋은 용병: 다른 플레이어는 웨이드의 턴 동안 카드 능력을 해결할 수 없습니다.");
                Ui.Sound(SoundKind.Deny);
                return false;
            }
            if (W91TrySlingshotPlay(card)) return true;   // v3.16.14 — 슬링샷(50013) 행동으로 놓기
            // UI 버튼 전수 점검(2026-12-26) — 시스템 충격(21185)은 손에 있는 동안 일상 행동으로만
            // 쓰는 의무인데, PC 손패 클릭만 ActivateCard로 돌리고 모바일 손패 탭은 PlayCard로 와서
            // 효과 없이 카드만 소모됐다. 공용 진입에서 일상 행동으로 돌린다.
            if (card.Def != null && card.Def.Code == "21185")
            {
                V35SystemShockAction(card);
                return !Hand.Contains(card);
            }
            // 웨이브11 외부감사 §1-3 — 사진 기억 반사(60040a/b/c): 비용 ★이라 PlayBlock이 직접
            // 플레이를 막으므로, 그 검사보다 앞에서 손에서 버려 끼워진 이벤트를 플레이하는 훅을 태운다.
            if (W111TryPhotographic(card)) return true;
            CardDef def = card.Def;

            // v3.11 — 유혹(25032): 장착된 동안 [[공격]] 이벤트를 플레이할 수 없다.
            // 웨이브4 재검사 D — 인챈트리스 유혹(21179)도 같은 문구다.
            // [[공격]] 특성이 있는 이벤트만 막는다(본문에서 공격 이벤트를 언급만 하는 카드는 아니다).
            if (Identity != null && Identity.Attachments.Any(a => a.Def != null && (a.Def.Code == "25032" || a.Def.Code == "21179" || a.Def.Code == "55015") && !IsTextBlanked(a)) &&
                def.Kind == CardType.Event &&
                HasTraitForDef(def, "Attack"))
            {
                Say("유혹: 공격 이벤트를 플레이할 수 없습니다.");
                Ui.Sound(SoundKind.Deny);
                return false;
            }
            // 웨이브4 재검사(26) — 비실체: 비전은 공격할 수 없으므로 공격 이벤트도 낼 수 없다
            //   (태양 광선은 비실체에서 저지 모드라 예외).
            if (VisionCannotAttack && def.Kind == CardType.Event && HasTrait(card, "Attack") && def.Code != "26008")
            {
                Say("비실체: 비전은 공격할 수 없습니다.");
                Ui.Sound(SoundKind.Deny);
                return false;
            }
            // 2026-12-15 의무 감사 — 평화주의(58025): 원더맨은 공격 이벤트를 낼 수 없다.
            if (W105CannotAttack() && def.Kind == CardType.Event && HasTrait(card, "Attack"))
            {
                Say("평화주의: 원더맨은 공격할 수 없습니다.");
                Ui.Sound(SoundKind.Deny);
                return false;
            }
            // 웨이브6 검수 A — 영구 위상 상태(32055): 섀도우캣은 공격할 수 없어 공격 이벤트도 낼 수 없다.
            if (W6CannotAttack && def.Kind == CardType.Event && HasTrait(card, "Attack"))
            {
                Say("영구 위상 상태: 섀도우캣은 공격할 수 없습니다.");
                Ui.Sound(SoundKind.Deny);
                return false;
            }
            // 웨이브6 검수 — 잃어버린 바이저: 사이클롭스는 공격할 수 없어 공격 이벤트도 낼 수 없다.
            if (W63CannotAttack && def.Kind == CardType.Event && HasTrait(card, "Attack"))
            {
                Say("잃어버린 바이저: 사이클롭스는 공격할 수 없습니다.");
                Ui.Sound(SoundKind.Deny);
                return false;
            }
            // 웨이브8 검수 — 교수님 보호: 프로페서 X는 비용을 내기 전에 막는다.
            if (W83ProfessorXBlocked(card))
            {
                Say("교수님 보호: 프로페서 X는 이번 판에 플레이 영역에 들어올 수 없습니다.");
                Ui.Sound(SoundKind.Deny);
                return false;
            }
            string block = PlayBlockReason(card);
            if (block != null)
            {
                Say(block);
                Ui.Sound(block.Contains("최대 1장") || block.Contains("고유") ? SoundKind.Deny : SoundKind.Bad);
                return false;
            }
            if (W114TryHellcatFreePlay(card)) return true;   // Wave 11 구간 D — 헬캣(61025) 무료 놓기(디펜더 아이덴티티)
            // 구간55 A6 — 사냥당함(56007) 추가 비용은 자원 비용보다 먼저 낸다.
            // 하수인을 고르지 않으면 카드가 손에 남고 비용도 나가지 않는다.
            if (!W101PayHuntedAdditionalCost(card)) return false;

            // v1.8.2 — 카드 사용 순서. v3.14.4 — 장착형 카드는 '대상 먼저 → 비용 계산/지불' 순서로 바꿨다.
            //  (제한 초과 버리기와 비용 계산은 대상 선택 **뒤**에 한다 — 아래.)
            Card hostTarget = null;
            // v2.0 Phase 3 — 01057 격투 훈련은 아이덴티티에 '장착'하는 카드가 아니라
            // "아무 플레이어의 조종으로" 플레이 영역에 놓는 업그레이드다(01065·01081 과 같은 규칙).
            // 예전에는 Identity 에 붙어 HeroAtk(Play 만 스캔)의 +1 이 적용되지 않았다.
            // 2026-12-16 기습(44051) 작동 안 함 — 장착 대상 표(HostPicks)에 등록만 하고
            // needsHost 목록에 빠진 카드(기습·봉쇄 전략·정면 돌파·주의 분산·완전 동결 등)는
            // 호스트 없이 플레이 영역에 놓여 장착 효과가 전혀 발동하지 않았다.
            // 표에 있는 카드는 전부 비용 전에 대상을 고르게 한다.
            // 예외: 사냥당함(56007)은 추가 비용으로 불러온 하수인에게 따로 장착한다.
            bool needsHost = (Cards.CardLookup.HasHostPick(def.Code) && def.Code != "56007") ||
                             def.Code == "01007" || def.Code == "01009" || def.Code == "01074" ||
                             def.Code == "03031" || def.Code == "03032" || def.Code == "03025" ||
                             def.Code == "12018" || def.Code == "04015" ||   // v3.13.3 스카이 사이클
                             def.Code == "12017" ||   // v3.15.10 파워 글러브([[어벤져]] 동료 장착)
                             // v3.16 — 보조 무기(40030, 동료) · 감시(40055, 음모)
                             def.Code == "40030" || def.Code == "40055" ||
                             // v3.12 — 사이클롭스·피닉스 장착 카드(대상 고르기 표)
                             def.Code == "33005" || def.Code == "33006" || def.Code == "33007" ||
                             def.Code == "33016" || def.Code == "33032" || def.Code == "33033" ||
                             def.Code == "33034" || def.Code == "33035" ||
                             // 사용자 결정(2026-12-12) — 장착 대상 표에는 있으나 needsHost 에 빠져
                             // 호스트 없이 놓이던 카드들도 비용 전에 대상을 고른다.
                             def.Code == "30029" || def.Code == "31029" || def.Code == "22032" ||
                             def.Code == "23035" || def.Code == "22035" || def.Code == "21057" ||
                             def.Code == "33015" || def.Code == "34016" ||
                             // v3.16.9 — 에이지 오브 아포칼립스 동료 장착 카드.
                             def.Code == "45014" || def.Code == "45015" || def.Code == "45176" ||   // 웨이브8 검수 — 필사의 수단(동료 장착)
                             def.Code == "53024" ||   // Wave 9 — 윙맨([[비행]] 동료 장착)
                             def.Code == "52018" ||   // Wave 9 — 에너지 방패(캐릭터 장착)
                             def.Code == "54018" || def.Code == "54020" || def.Code == "54033" ||   // Wave 9 — 밤비노·보조 무기·부국장(캐릭터 장착)
                             def.Code == "59024" ||   // Wave 10 — "내 복수를 해줘!"(동료 장착). 사냥당함(56007)은 추가 비용 하수인에게 W101AfterCardPlayed가 장착하므로 넣지 않는다
                             def.Code == "60025" || def.Code == "60026" || def.Code == "60031" ||   // Wave 11 — 우연한 만남(음모)·법적 문제(하수인)·엘렉트라 팀업(적)
                             def.Code == "63027";   // Wave 11 구간 F — 악마와의 춤 재판(적 장착)
            if (def.Code == "01053" && Minions.Count == 0)
            {
                Say("거침없는 돌진: 공격할 하수인이 없습니다.");
                Ui.Sound(SoundKind.Deny);
                return false;
            }
            if (def.Code == "01007" && Minions.Count == 0)
            {
                Say("스파이더 추적기: 장착할 하수인이 없습니다.");
                Ui.Sound(SoundKind.Deny);
                return false;
            }
            if (def.Code == "03032" && VisibleSideSchemes().Count == 0) // 구간11 재검수 B: 3B 제외
            {
                Say("미행: 장착할 부가 음모가 없습니다.");
                Ui.Sound(SoundKind.Deny);
                return false;
            }
            if ((def.Code == "01074" || def.Code == "03031") && !AllPlay.Any(c => c.Def.Kind == CardType.Ally))
            {
                Say($"{def.Ko}: 장착할 동료가 없습니다.");
                Ui.Sound(SoundKind.Deny);
                return false;
            }
            // v1.9.4 — 강화 슈트(12018)의 '동료당 최대 1장' 차단은 PlayBlockReason 이 먼저 한다.
            // 이미 같은 카드가 붙은 대상을 뺀 후보가 없으면, 비용을 내기 전에 막는다.
            // 코어 재검사 — 스파이더 추적기(01007) 원문에는 '적마다 최대 1장'이 없다.
            // 같은 하수인에게 여러 장을 장착할 수 있다(01009 거미줄 포획·01074 영감과 다름).
            if (def.Code == "01009" && !Enemies.Any(e => !e.Attachments.Any(a => a.Def.Code == "01009")))
            {
                Say("거미줄 포획: 장착할 수 있는 적이 없습니다. (적마다 최대 1장)");
                Ui.Sound(SoundKind.Deny);
                return false;
            }
            if (def.Code == "01074" && !AllPlay.Any(c => c.Def.Kind == CardType.Ally && !c.Attachments.Any(a => a.Def.Code == "01074")))
            {
                Say("영감: 장착할 수 있는 동료가 없습니다.");
                Ui.Sound(SoundKind.Deny);
                return false;
            }

            // 웨이브8 검수 — 임무 지역이 있으면 동료 목적지를 비용 계산 전에 정한다
            // (임무 팀 할인은 임무 지역에 내는 동료에게만 적용되므로).
            if (def.Kind == CardType.Ally && W83MissionInPlay && !W83MissionAllies.Contains(card))
                W83AskAllyDestination(card);

            // ══ v3.14.4 — 장착형(needsHost) 카드는 비용을 내기 전에 대상을 고른다.
            //  예전에는 비용을 먼저 내고 대상을 골라서, 대상을 고르지 않고 취소하면 자원만 사라졌다.
            //  (원작 순서: 대상을 정하고 → 그 대상에 붙는 카드의 비용을 계산·지불한다.
            //   그래서 09039 아이언맨 할인도 '실제로 고른 대상' 기준으로 계산된다.)
            //  PickHostForCard 는 게임 상태를 바꾸지 않고 hostTarget 만 고른다.
            if (needsHost)
            {
                hostTarget = PickHostForCard(def);
                if (hostTarget == null && def.Code != "01057")
                {
                    Say("플레이 취소");
                    Ui.Sound(SoundKind.Deny);
                    return false;   // 아직 아무 상태도 바뀌지 않았다 — 되돌릴 것도 없다.
                }
            }

            // 제한 — 플레이어당 플레이 영역에 최대 2장. 3장째를 내려면 먼저 하나를 버린다.
            //  v3.14.4 — 대상 선택 뒤로 옮겼다. 여기서 카드를 버렸다면 이후 취소는 트랜잭션으로 되돌린다.
            bool restrictedDropped = false;
            // 웨이브3 재검사 — 사이드 홀스터(20021)은 [[무기]] 제한 업그레이드만 1장 추가다.
            // 비무기 제한은 2+베놈 보너스까지, 전체는 거기에 허리집 보너스를 더한 만큼.
            int restrictedLimit = 2 + Wave3RestrictedLimitBonus() + Wave3WeaponRestrictedLimitBonus() + (W84ExtraRestricted ? 1 : 0);   // v3.16.11 — 붙잡는 꼬리
            int nonWeaponRestricted = RestrictedCardsInPlay().Count(c => !HasTrait(c, "Weapon"));
            // 나이트크롤러 검수 — 들어오는 카드의 제한 가중치(커틀러스·레이저 검은 2장)까지 더해 판정한다.
            int incomingRestricted = (def.Code == "44055" || def.Code == "48004") ? 2 : 1;
            bool restrictedOver = (def.Restricted ||
                (def.Code == "54018" && hostTarget != null && Players.Any(p => p != null && p.Identity == hostTarget))) &&   // Wave 9 — 밤비노
                
                (RestrictedInPlayCount + incomingRestricted > restrictedLimit ||
                 (!HasTraitForDef(def, "Weapon") &&
                  nonWeaponRestricted + incomingRestricted > 2 + Wave3RestrictedLimitBonus()));
            if (restrictedOver)
            {
                var existing = RestrictedCardsInPlay().Where(c => c.Def == null || !c.Def.Permanent).ToList(); // 영속 제한 카드는 버림 후보가 될 수 없다
                Card drop = ChooseCardToDiscard("제한 초과",
                    $"제한 카드는 플레이 영역에 최대 {restrictedLimit}장까지만 유지할 수 있습니다.\n내놓을 제한 카드를 고르면 새 카드를 플레이합니다.", existing);
                if (drop == null)
                {
                    Say("제한: 내놓을 카드를 고르지 않아 플레이를 취소합니다.");
                    Ui.Sound(SoundKind.Deny);
                    return false;
                }
                DiscardAnyInPlay(drop, "제한 초과");
                restrictedDropped = true;
            }

            int cost = ComputeCost(def, hostTarget, null, card);   // 구간60 E13 — 개체 할인
            // v3.15.18 — 스타로드 '무모한 계획'(17001a) Limit once per 공용 게이트로 이관(RRG p.26-27).
            //   본문(Wave3OfferStarLordDiscount)은 Wave3Hero.cs 라 호출부에서 게이트를 건다: 게이트가 찼으면
            //   제안 자체를 건너뛰고, 할인이 실제로 적용됐을 때만 차감한다. 결제 취소로 스냅샷이 되돌아가도
            //   (StarLordDiscountUsed 복원) 게이트 차감은 남아 취소된 개시도 한도에 산다. 본문 안의 옛 플래그
            //   읽기는 그대로라, 플래그만 선 경우(직접 호출 등)에는 할인이 막힐 뿐 한도를 넘기지는 않는다.
            if (LimitUsage.CanUse(Cards.LimitRegistry.ForAbility("17001a", "what-could-go-wrong"), Identity, Active))
            {
                int discounted = Wave3OfferStarLordDiscount(card, cost);   // v2.8 스타로드 '무모한 계획'
                if (discounted < cost)
                    LimitUsage.TryConsume(Cards.LimitRegistry.ForAbility("17001a", "what-could-go-wrong"), Identity, Active);
                cost = discounted;
            }
            if (!CanAfford(cost, card))
            {
                Say($"{def.Ko}: 비용 {cost}를 지불할 자원이 부족합니다.");
                Ui.Sound(SoundKind.Bad);
                // v3.14.4 — 제한 초과로 이미 카드를 버렸다면 그 카드까지 되돌린다.
                if (restrictedDropped) throw new PlayCanceledException();
                return false;
            }
            // v3.14.3 — 분쇄 타격(10002): 이 카드의 비용은 [physical] 자원(만능 포함)으로만 지불한다.
            //   다른 자원밖에 없으면 비용을 내기 전에 막아, 카드가 사라지는 일이 없게 한다.
            if (def.Code == "10002")
            {
                var physOnly = BuildPaymentOptions(card).Where(o => o.Type == "physical" || o.Type == "wild").ToList();
                if (physOnly.Sum(o => o.Value) < cost)
                {
                    Say("분쇄 타격은 [physical] 자원으로만 지불할 수 있습니다. (만능 자원은 가능)");
                    Ui.Sound(SoundKind.Bad);
                    if (restrictedDropped) throw new PlayCanceledException();
                    return false;
                }
            }

            // v3.15.15 — 요구(Requirement, RRG p.37): 표시된 자원을 비용을 내는 동안 소비해야 한다.
            string reqMix = RequirementMixOf(def.Code);
            if (!string.IsNullOrEmpty(reqMix) && cost <= 0)
            {
                // 비용을 무시하고 내는 플레이는 요구를 채울 수 없어 원작에서도 낼 수 없다(RRG p.37).
                Say($"{def.Ko}: 요구 자원({PaymentRules.Describe(reqMix)})을 내야 하므로 비용 없이 낼 수 없습니다.");
                Ui.Sound(SoundKind.Bad);
                if (restrictedDropped) throw new PlayCanceledException();
                return false;
            }
            if (!string.IsNullOrEmpty(reqMix) && !PaymentRules.Satisfied(reqMix, BuildPaymentOptions(card)))
            {
                Say($"{def.Ko}: 요구 자원({PaymentRules.Describe(reqMix)})이 부족합니다.");
                Ui.Sound(SoundKind.Bad);
                if (restrictedDropped) throw new PlayCanceledException();
                return false;
            }

            PaymentResult pay = null;
            // 구간12 판단15 — 핌 카운터 동료는 인쇄 비용 0이라 초과 지불이 곧
            //   플레이 결제 자체다. 유효비용이 0이어도 결제창을 열어 실제로 낸
            //   아이콘 수를 캡처한다(아무것도 안 고르고 확정하면 초과 지불 0).
            bool pymAlly = def.Code == "12011" || def.Code == "13012" || def.Code == "58012";   // 구간60 A4 — 파이어버드 초과 지불 캡처
            int overpay = 0, overpayEnergy = 0;
            if (cost > 0 || pymAlly)
            {
                var req = new PaymentRequest
                {
                    Title = def.Ko + " 플레이",
                    // PC 결제창은 Message를 안 보여 주므로 CardKo 줄에 안내를 붙인다.
                    CardKo = !pymAlly ? def.Ko : def.Code == "58012"
                        ? def.Ko + " — 초과 지불하면 부활 카운터 1개"
                        : def.Code == "13012"
                        ? def.Ko + " — [energy] 초과 지불마다 핌 카운터 +1 (최대 3)"
                        : def.Ko + " — 초과 지불마다 핌 카운터 +1 (최대 4)",
                    Card = def,
                    PlayingCard = card,
                    Cost = cost,
                    Message = !pymAlly ? "" : def.Code == "58012"
                        ? "비용보다 많이 내면 부활 카운터 1개를 놓고 들어옵니다. 초과분으로 낼 자원을 함께 고르세요."
                        : def.Code == "13012"
                        ? "비용보다 많이 낸 [energy] 자원 1개마다 핌 카운터 1개 (최대 3개). 초과분으로 낼 자원을 함께 고르세요."
                        : "비용보다 많이 낸 자원 1개마다 핌 카운터 1개 (최대 4개). 초과분으로 낼 자원을 함께 고르세요.",
                    RequireMix = reqMix,
                    // UX 2차 섹션 5 — Cost(ComputeCost)에 헬리캐리어 할인이 이미 반영돼 있다.
                    // Discount 에 할인액을 실으면 모바일 결제창이 한 번 더 빼서 이중 할인이 되므로
                    // 표시 전용 DiscountInfo 에만 싣는다(Discount 는 항상 0).
                    DiscountInfo = HelicarrierBonus,
                    DiscountAllowed = true      // v1.8.7 — 행동 타이밍(카드 플레이)에서만 할인
                };
                if (def.Code == "10002")
                {
                    req.RequirePhysical = true;
                    req.PhysicalNeeded = cost;
                    req.Options.AddRange(BuildPaymentOptions(card).Where(o => o.Type == "physical" || o.Type == "wild"));
                }
                else req.Options.AddRange(BuildPaymentOptions(card));
                pay = Pay(req);
                if (pay == null || pay.Cancelled)
                {
                    // v3.14.4 — 결제창에서 취소. 이 시점에는 제한 초과로 카드를 버렸을 수 있으므로
                    //  PlayCard 의 SnapshotPlay / RestorePlay 트랜잭션 롤백을 반드시 태운다.
                    throw new PlayCanceledException();
                }
                // v3.15.15 — 요구: 결제 창은 RequireMix만 채워도 확인을 허용하므로(혼합 분기는 비용 총액을
                //  보지 않는다), 요구 자원과 비용 총액을 여기서 다시 확인한다. PaymentMeets 가 아니라
                //  PaymentRules.Satisfied 를 쓰는 이유: PaymentMeets 는 만능 자원 1개를 e·m·p 칸에
                //  동시에 세어, 요구 칸 수보다 적게 내고도 통과하는 경우가 있다(예: "emp"에 만능 1개+에너지 1개).
                if (!string.IsNullOrEmpty(reqMix) &&
                    (pay == null || !PaymentRules.Satisfied(reqMix, pay.Used) || pay.Total < cost))
                {
                    Say($"{def.Ko}: 요구 자원({PaymentRules.Describe(reqMix)})을 포함해 비용 {Josa.Eul(cost)} 내야 합니다.");
                    Ui.Sound(SoundKind.Bad);
                    throw new PlayCanceledException();
                }
                if (pymAlly && pay.Total < cost)
                {
                    Say($"{def.Ko}: 비용 {Josa.Eul(cost)} 내야 합니다.");
                    Ui.Sound(SoundKind.Bad);
                    throw new PlayCanceledException();
                }
                if (pymAlly)
                {
                    // 실제 생성 아이콘 수 - 유효비용 = 초과 지불. 와스프는 그중
                    // [energy](만능 포함) 몫만 센다: 비에너지 자원을 비용에 먼저
                    // 배분한 것으로 봐, 에너지 카드로 비용을 넘겨 낸 경우와
                    // 비용은 다른 자원으로 내고 에너지를 초과로 낸 경우를 모두 잡는다.
                    overpay = Math.Max(0, pay.Total - cost);
                    int energyPool = pay.Used
                        .Where(o => o.Type == "energy" || o.Type == "wild")
                        .Sum(o => o.Value);
                    int nonEnergy = pay.Total - energyPool;
                    overpayEnergy = Math.Min(overpay,
                        Math.Max(0, energyPool - Math.Max(0, cost - nonEnergy)));
                }
                // 구간22 근사 A2 — 건틀릿 건으로 메울 것을 전제로 플레이를 허용했으므로,
                //   실제 결제에서 건틀릿 건을 쓰지 않아 탄약이 모자라면 비용·카드를 되돌린다.
                if (def.Code == "23008" || def.Code == "23009" || def.Code == "23010" || def.Code == "23011")
                {
                    int ammoNeed = def.Code == "23010" ? 3 : def.Code == "23011" ? 4 : 1;
                    int gauntletsUsed = pay.Used.Count(o => o.Card != null && o.Card.Def != null && o.Card.Def.Code == "23005");
                    if (WmAmmo + gauntletsUsed < ammoNeed)
                    {
                        Say($"{def.Ko}: 탄약 카운터가 {ammoNeed}개 필요합니다. 건틀릿 건으로 지불하거나 탄약을 먼저 확보하세요.");
                        Ui.Sound(SoundKind.Bad);
                        throw new PlayCanceledException();
                    }
                }
                // v2.0.1 — pay.Discount 는 요청에 적힌 값(헬리캐리어 행동 효과)이라 ComputeCost 가 이미 반영했다.
                //  여기서 또 빼면 지불한 자원이 모자란 것처럼 경고가 뜬다.
                ApplyPayment(pay, cost, card);
            }
            else
            {
                // 구간22 근사 A2 — 비용이 0으로 줄면 건틀릿 건을 쓸 수 없어 탄약만으로 내야 한다.
                if (def.Code == "23008" || def.Code == "23009" || def.Code == "23010" || def.Code == "23011")
                {
                    int ammoNeed = def.Code == "23010" ? 3 : def.Code == "23011" ? 4 : 1;
                    if (WmAmmo < ammoNeed)
                    {
                        Say($"{def.Ko}: 탄약 카운터가 {ammoNeed}개 필요합니다. (지금 {WmAmmo}개)");
                        Ui.Sound(SoundKind.Bad);
                        throw new PlayCanceledException();
                    }
                }
                pay = new PaymentResult();
                ConsumeOneShotDiscounts(card);   // 잔존 근사 29 — 비용 0 일반 플레이도 일회성 할인 소모
            }
            // 캡처는 결제 반응(ApplyPayment 안) 뒤에 세워, 반응으로 끼어든 다른
            // 플레이의 캡처를 덮지 않는다. 등장 핸들러가 읽고 지운다.
            PlayingOverpayCard = pymAlly ? card : null;
            PlayingOverpay = overpay;
            PlayingOverpayEnergy = overpayEnergy;

            // v3.14.4 — 대상은 이미 비용을 내기 전에 골랐다(위).

            // v2.0 Phase 3 — "아무 플레이어의 조종으로" 카드는 2인에서 조종할 플레이어를 고른다(4.3 D).
            // 1인에서는 지금 플레이어 그대로이므로 동작이 바뀌지 않는다(프롬프트 없음).
            PlayerState controller = Active;
            if (PlayerCount > 1 && AnyPlayerControlCodes.Contains(def.Code))
                controller = ChooseOnePlayer(def.Ko + " — 조종할 플레이어",
                    "이 카드는 아무 플레이어의 조종으로 플레이할 수 있습니다. 누구의 플레이 영역에 둘까요?",
                    // 웨이브2 재검사(퀵실버) — 플레이어당 최대 1장이면 이미 가진 플레이어는 제외.
                    // 웨이브4 재검사 — [[팀]] 카드도 이미 팀을 조종 중인 플레이어는 제외.
                    p => (!def.MaxOnePerPlayer || !PlayerHasMaxOneTitle(p, def)) &&
                         (!IsTeamCard(def) || !p.Play.Any(c => c.Def != null && IsTeamCard(c.Def))));
            // v3.6 — 조종 플레이어가 다르면 원래 플레이어의 손패에서 카드가 빠지지 않던 문제 수정
            //        (카드가 손패와 다른 플레이어의 플레이 영역에 동시에 존재했다).
            if (controller != null && !ReferenceEquals(controller, Active) && Hand.Contains(card)) Hand.Remove(card);
            // 구간22 재검수 E8 — 플레이한 플레이어는 조종자 전환 전의 Active다.
            PlayerState prevPlayedBy = AllyEnteringPlayedBy;
            AllyEnteringPlayedBy = Active;
            // 큰 변경(2026-12-25) 소유/조종 분리 — 소유자는 조종자로 덮지 않는다.
            // 아무 플레이어 조종으로 다른 플레이어 영역에 놓아도, 빌린 카드(어벤져스
            // 본부 끼운 동료 등)를 내도 소유자는 원래 소유자 그대로고, 떠날 때
            // 소유자 버린 더미로 간다. 소유자가 비어 있는 카드(덱 카드 등)만
            // 낸 플레이어로 채운다(조종자가 아니다 — 구간24 E8 장착물 포함).
            if (card.Owner == null) card.Owner = Active;
            try
            {
            using (As(controller))
            {
                W84HeroThwartClearedPending = false;   // 구간46 E7 — 이전 저지의 격파 기록이 다음 저지 이벤트로 새지 않게
                ExecuteCard(card, pay, hostTarget);
                // Wave 11 구간 C — 전당포 대결(60137b) 장착물/업그레이드 진입·할인 소모.
                // 빨래널기(60136b)는 구간62 E10으로 OnAllyEnter 공용 훅에서 발동한다.
                if (card.Def != null && (card.Def.Kind == CardType.Upgrade || card.Def.Kind == CardType.Attachment) &&
                    (controller.Play.Contains(card) || card.Host != null))
                {
                    if (card.Def.Kind == CardType.Upgrade && W113CostDelta(card.Def) < 0)
                        W113PawnDiscountUsedThisRound = true;
                    W113AfterAttachmentOrUpgradeEntersPlay(card);
                }
                W72AfterCardPlayed(card, controller);   // 웨이브7 검수 C — 정신 개조/덫/기억상실·극단적 조치
                W82AfterCardPlayed(card);               // v3.16.9 — 방어 시험(공격 이벤트 뒤 시험 카운터)
                W84AfterCardPlayed(card, pay);          // v3.16.11 — 주빌리의 코트·선글라스 · 외출 금지
                W91AfterCardPlayed(card, pay);          // v3.16.14 — 특별 예산 · 스카이 디스트로이어
                W98AfterCardPlayed(card, pay);          // Wave 9 — 팔 보너스 해제 · 벽 위의 사나이 할인 소모
                W97ConsumeSoupDiscount(card, controller);   // Wave 9 — 급식소 할인 소모
                W97AfterCardPlayed(card, pay, controller);  // Wave 9 — 매의 눈 · 비행 편대
                W101AfterCardPlayed(card, pay, controller); // Wave 10 — 사냥당함 장착·형태 변환 강제 반응
                W103UpgradePlayed(card);                    // Wave 10 — 맞히기 힘든 상대(56213) 장착
                W104PlayerEvent(card, pay);                 // Wave 10 — 리더 플레이어 이벤트
                W104UpgradePlayed(card);                    // Wave 10 — 리더 업그레이드 장착
                W105AfterCardPlayed(card, controller);      // Wave 10 — 이온 신체 구조 반응
                W106AfterCardPlayed(card, controller);      // Wave 10 — 신병 모집 할인 소모·길가메시 혼란 비용
                W111AfterCardPlayed(card, controller);      // Wave 11 — 에코 끼우기·그림자 속 이동·할인 소모·감각 과부하
                W116AfterCardPlayed(card, controller);      // Wave 11 구간 F — 사이(63012) 할인 소모
                W117AfterCardPlayed(card, controller);      // Wave 11 구간 G — 무술의 달인 기 카운터·치료·공격 반응
                W84AfterCardPlayedTraits(card);         // v3.16.11 — 원자의 아이들(특성 부여)
                // 정리2 묶음2 C12 — 능숙한 집중 소모는 ExecuteCard의 GmwConsumeDiscounts 공용.
                // 큰 변경 — 소유자는 위에서 보존했다(조종자로 덮지 않는다).
                W74AfterX23CardPlayed(card);
                W74AfterArmedPlayed(card);   // 웨이브7 검수(44) — 44009 플레이한 뒤 반응   // v3.16.3 통증 내성 — X-23 카드를 플레이한 뒤 피해 1 치료
                // v3.15.15 — 동료 한도는 진입 능력 전에 ExecuteCard 안에서 이미 처리했다(RRG p.7).
                //   진입 능력으로 동료가 추가로 들어온 경우를 대비한 안전망으로 한 번 더 확인한다.
                EnforceAllyLimitAfterPlay(card);
            }
            }
            finally { AllyEnteringPlayedBy = prevPlayedBy; }
            ConsumeWave1Discount(def);
            Ui.Refresh();
            return true;
        }

        /// <summary>
        /// v3.12.1 — 동료를 낸 뒤 한도를 넘겼을 때(한도에서 냈을 때) 동료 하나를 즉시 버린다.
        /// 어벤져스 타워(03024)처럼 동료 구성에 따라 한도가 다시 줄어드는 경우도 함께 처리된다.
        /// </summary>
        /// <remarks>v3.15.6 — 퀸젯(03019)처럼 손에서 동료를 '플레이'할 때도 같은 처리가 필요해 공개로 바꿨다.</remarks>
        public void EnforceAllyLimitAfterPlay(Card played)
        {
            if (GameEnded || played == null || played.Def == null || played.Def.Kind != CardType.Ally) return;
            if (!Play.Contains(played)) return;   // 등장 효과로 곧바로 떠났으면 교체할 것이 없다
            if (AllyCount <= AllyLimit) return;
            // 웨이브6 검수 D — 매그니토(32172b)는 한도에 포함되지 않으므로 버릴 후보도 아니다.
            var allies = Play.Where(c => CountsTowardAllyLimit(Active, c)).ToList();   // 구간37 A5 — 한도에 세는 동료만 후보
            if (allies.Count == 0) return;
            Card drop = null;
            var prompt = new ChoicePrompt
            {
                Title = "동료 한도",
                Message = $"동료 한도({AllyLimit})를 넘었습니다. 동료 하나를 골라 즉시 버립니다. (새 동료의 진입과 동시에 처리)",
                Mode = ChoiceMode.TargetCharacter,
                Cancelable = false,
                CancelLabel = null
            };
            foreach (Card c in allies) prompt.Add(c.Name, c, "동료");
            int idx = Choose(prompt);
            if (idx >= 0 && idx < prompt.Options.Count) drop = prompt.Options[idx].Tag as Card;
            if (drop == null) drop = played;   // 고르지 않으면 새 동료를 버린다
            Say($"동료 한도: {Josa.Eul(drop.Name)} 버립니다. (동료 {AllyCount}명)");
            DiscardFromPlay(drop, "동료 한도 초과");
            Ui.Refresh();
        }

        /// <summary>
        /// 장착형 카드의 대상을 고른다 (v3.14.4 — <b>비용을 내기 전에</b> 호출).
        /// 게임 상태를 바꾸지 않고 고른 대상만 돌려준다 — 취소하면 null.
        /// </summary>
        /// <remarks>v2.4 — 카드별 규칙(제목·대상 종류·중복 안내)은 표(Cards/CardLookupTables.cs)에 모았다.</remarks>
        internal Card PickHostForCard(CardDef def)   // 웨이브7 검수 — 탐색으로 놓는 업그레이드도 같은 장착 대상 선택을 쓴다
        {
            Cards.CardLookup.HostPickRule rule = Cards.CardLookup.HostPick(def.Code);
            if (rule == null) return null;
            Card host;
            switch (rule.Kind)
            {
                case Cards.CardLookup.HostPickKind.Enemy:
                    if (def.Code == "43012")
                    {
                        // 찔린 상처 — 이번 턴 X-23·허니 배저가 공격한 적에게만 장착한다.
                        var woundCands = Enemies.Where(e => e.Def != null && W74AttackedThisTurn(e) &&
                            !W113CannotAttachUpgrade(e) &&
                            !e.Attachments.Any(a => a.Def != null && a.Def.Code == "43012")).ToList();
                        host = woundCands.Count == 0 ? null
                             : woundCands.Count == 1 ? woundCands[0]
                             : PickCharacter(rule.Title, woundCands);
                        break;
                    }
                    // 구간63 E3 — 킹핀 1면은 업그레이드 장착 불가.
                    host = PickEnemy(rule.Title, false, true, false,
                        def.Kind == CardType.Upgrade && Villain != null && W113CannotAttachUpgrade(Villain)
                            ? new List<Card> { Villain } : null);
                    break;
                case Cards.CardLookup.HostPickKind.Minion:
                    if (def.Code == "49007" || def.Code == "44054")
                    {
                        // 금속에 휘감기다·주의 분산 — 정예가 아닌 하수인에게만 장착한다(경호 무관).
                        var wrapCands = Minions.Where(m => m.Def != null && !HasTrait(m, "Elite") &&
                            !m.Attachments.Any(a => a.Def != null && a.Def.Code == def.Code)).ToList();
                        host = wrapCands.Count == 0 ? null
                             : wrapCands.Count == 1 ? wrapCands[0]
                             : PickCharacter(rule.Title, wrapCands);
                        break;
                    }
                    host = PickEnemy(rule.Title, false, true, true);
                    if (host != null && host.Def != null && host.Def.Kind != CardType.Minion) host = null;
                    if (host == null)
                    {
                        var mins = Minions.Where(m => m.Def != null).ToList();
                        if (mins.Count > 0) host = mins.Count == 1 ? mins[0] : PickCharacter(rule.Title, mins);
                    }
                    break;
                case Cards.CardLookup.HostPickKind.EnemyIgnoreGuard:
                    host = PickEnemy(rule.Title, true, true, true,   // 장착+기절은 공격이 아니다(경호 무시)
                        def.Kind == CardType.Upgrade && Villain != null && W113CannotAttachUpgrade(Villain)
                            ? new List<Card> { Villain } : null);
                    break;
                case Cards.CardLookup.HostPickKind.Ally:
                    // Wave 8 — 눈 클론(46003)은 업그레이드를 장착할 수 없다.
                    // 웨이브8 검수 — 임무 지역 동료에게도 업그레이드를 장착할 수 있다.
                    if (W83MissionAllies.Count > 0)
                    {
                        var allyCands = AllPlay.Where(c => c.Def != null && c.Def.Kind == CardType.Ally &&
                            !MtsCannotHaveCardsAttached(c) &&   // 구간21 P2 — 오딘(21139a)
                            !(def.Kind == CardType.Upgrade && W81CannotHaveUpgrades(c)) &&
                            (def.Code != "53024" || HasTrait(c, "Aerial"))).ToList();   // Wave 9 윙맨
                        allyCands.AddRange(W83MissionAllies.Where(c =>
                            !MtsCannotHaveCardsAttached(c) &&
                            !(def.Kind == CardType.Upgrade && W81CannotHaveUpgrades(c)) &&
                            (def.Code != "53024" || HasTrait(c, "Aerial"))));
                        host = allyCands.Count == 0 ? null
                             : allyCands.Count == 1 ? allyCands[0]
                             : PickCharacter(rule.Title, allyCands);
                    }
                    else if (def.Code == "53024")
                        // Wave 9 — 윙맨: [[비행]] 동료에게만, 동료당 최대 1장(다른 플레이어 동료 가능).
                        host = PickAlly(rule.Title, false, true,
                            c => HasTrait(c, "Aerial") && !W81CannotHaveUpgrades(c) &&
                                 !c.Attachments.Any(a => a.Def != null && a.Def.Code == "53024"), true);
                    else
                        host = PickAlly(rule.Title, false, true,
                            c => !MtsCannotHaveCardsAttached(c) &&   // 구간21 P2 — 오딘(21139a)은 카드 장착 불가
                                 (def.Kind != CardType.Upgrade || !W81CannotHaveUpgrades(c)), true);
                    break;
                case Cards.CardLookup.HostPickKind.Scheme:
                {
                    // 웨이브5 재검사 — 감시(30019)는 "음모 하나"라 메인 음모에도 장착할 수 있다.
                    //   미행(30018)은 부가 음모 전용이다.
                    var schemeCands = new List<Card>();
                    // 웨이브7 검수(40055) — 감시(재판)도 "음모 하나"라 메인 음모에 장착할 수 있다.
                    if ((def.Code == "30019" || def.Code == "40055") && MainScheme != null) schemeCands.Add(MainScheme);
                    // v3.16.2 — 봉쇄 전략(42019)은 영속이 아닌 부가 음모에만.
                    // v3.16.3 — 정면 돌파(43020)는 영속이 아닌 부가 음모, 아직 안 끝났어...(44011)는 메인 음모 전용.
                    if (def.Code == "44011") schemeCands.Add(MainScheme);
                    else schemeCands.AddRange(def.Code == "42019" || def.Code == "43020"
                        ? SideSchemes.Where(x => x.Def != null && !x.Def.Permanent)
                        : SideSchemes);
                    // 음모당 최대 1장인 카드는 이미 붙은 음모를 후보에서 뺀다(기습 44051 등).
                    if (rule.NullOnDuplicate)
                        schemeCands = schemeCands.Where(x => x != null &&
                            !x.Attachments.Any(a => a.Def != null && a.Def.Code == def.Code)).ToList();
                    host = PickSchemeList(rule.Title, schemeCands);
                    break;
                }
                case Cards.CardLookup.HostPickKind.Character:
                {
                    // "friendly character" — 제한 문구가 없으므로 다른 플레이어의 히어로·동료도 대상이다.
                    var chars = new List<Card>();
                    foreach (PlayerState p in PlayersInPlayerOrder())
                        if (!p.Defeated && p.Identity != null) chars.Add(p.Identity);
                    chars.AddRange(AllPlay.Where(c => c.Def.Kind == CardType.Ally &&
                        !MtsCannotHaveCardsAttached(c) &&   // 구간21 P2 — 오딘(21139a)
                        !(def.Kind == CardType.Upgrade && W81CannotHaveUpgrades(c))).ToList());   // Wave 8 — 눈 클론
                    // 웨이브5 재검사 — 위대한 거미줄의 전사(30029)는 이름에 "스파이더"가
                    //   들어간 캐릭터에게만 장착할 수 있다.
                    if (def.Code == "30029")
                        chars = chars.Where(c => c.Def != null &&
                            ((c.Def.En ?? "").Contains("Spider") || (c.Def.Ko ?? "").Contains("스파이더"))).ToList();
                    // 구간29 A4 — "character"라 일상 형태 아이덴티티는 장착 후보가 아니다.
                    if (def.Code == "30029" || def.Code == "31029")
                        chars = chars.Where(c => c.Def.Kind == CardType.Ally ||
                            Players.Any(p => p.Identity == c && p.Form == Form.Hero)).ToList();
                    // Wave 9 — 에너지 방패(52018)는 "캐릭터 하나"라 적에게도 장착할 수 있다.
                    if (def.Code == "52018") chars.AddRange(Enemies.Where(e => !W113CannotAttachUpgrade(e)));
                    // Wave 9 — 밤비노(54018)·보조 무기(54020)는 [[S.H.I.E.L.D.]] 캐릭터에게만 장착한다.
                    if (def.Code == "54018" || def.Code == "54020")
                        chars = chars.Where(c => HasTrait(c, "S.H.I.E.L.D.")).ToList();
                    // 구간53 A4 — 캐릭터당 최대 1장(NullOnDuplicate)인 카드는 이미
                    // 같은 카드가 장착된 캐릭터를 후보에서 뺀다. 고르면 플레이가
                    // 취소되던 보조 무기(54020)가 대표 사례이고, 밤비노(54018)는
                    // 원문에 캐릭터당 제한이 없고 고유라 중복 플레이 자체가 막히지만
                    // 호스트 후보에서도 같은 기준으로 제외한다. 부국장(54033)처럼
                    // 겹쳐 붙일 수 있는 카드는 그대로 후보에 남는다.
                    if (rule.NullOnDuplicate || def.Code == "54018")
                        chars = chars.Where(c => !c.Attachments.Any(a => a.Def != null &&
                            a.Def.Code == def.Code)).ToList();
                    host = chars.Count == 0 ? null : PickCharacter(rule.Title, chars);
                    if (host == null && def.Code != "30029" && def.Code != "54018" && def.Code != "54020") host = Identity;
                    break;
                }
                case Cards.CardLookup.HostPickKind.AvengerAlly:
                    // v3.13.3 — 스카이 사이클(04015): [[어벤져]] 동료에게만, 동료당 최대 1장.
                    // v3.15.10 — 파워 글러브(12017)도 같은 종류(카드별 조건 함수로 가른다).
                    host = PickAlly(rule.Title, false, true,
                        def.Code == "12017" ? (Func<Card, bool>)V192PowerGlovesCanAttach : (Func<Card, bool>)SkyCycleCanAttach,
                        true);
                    if (host == null) return null;
                    break;
                case Cards.CardLookup.HostPickKind.GuardianAlly:
                    // v3.15.12 — 에너지 창(22032): [[가디언]] 동료에게만, 동료당 최대 1장.
                    host = PickAlly(rule.Title, false, true,
                        c => c.Def != null && c.Def.Kind == CardType.Ally && HasTrait(c, "Guardian") &&
                             !c.Attachments.Any(a => a.Def != null && a.Def.Code == def.Code), true);
                    if (host == null) return null;
                    break;
                case Cards.CardLookup.HostPickKind.SuitAlly:
                    // v1.9.4 — 강화 슈트: 동료에게 장착(동료당 최대 1장, 소진 여부 무관).
                    host = PickAlly(rule.Title, false, true,
                        c => c.Def.Kind == CardType.Ally && !c.Attachments.Any(a => a.Def != null && a.Def.Code == def.Code && !IsTextBlanked(a)), true);
                    if (host == null) return null;
                    break;
                case Cards.CardLookup.HostPickKind.XMenTrainingAlly:
                    // 데인저 룸 훈련(33015)·임무 훈련(34016): [[엑스맨]] 동료, 동료당 [[훈련]] 1장.
                    host = PickAlly(rule.Title, false, true,
                        c => c.Def != null && c.Def.Kind == CardType.Ally && HasTrait(c, "X-Men") &&
                             !c.Attachments.Any(a => a.Def != null && HasTrait(a, "Training")), true);
                    if (host == null) return null;
                    break;
                case Cards.CardLookup.HostPickKind.XForceAlly:
                    // v3.16.9 — 45014 첨단 슈트: [[엑스포스]] 또는 [[엑스맨]] 동료, 동료당 최대 1장.
                    host = PickAlly(rule.Title, false, true, W82CanAttachAdvancedSuit, true);
                    if (host == null) return null;
                    break;
                case Cards.CardLookup.HostPickKind.IdentityAlly:
                    // v3.16.9 — 45015 사이드킥: "you control"이라 자기 동료만, 덱마다 1장.
                    host = PickAlly(rule.Title, false, true, W82CanAttachSidekick, false);
                    if (host == null) return null;
                    break;
                default:
                    return null;
            }
            // 구간21 P2 — 오딘(21139a, 메인 음모 밖)은 어떤 카드도 장착할 수 없다.
            // 후보 필터가 없는 장착 종류(강화 슈트·사이드킥 등)까지 여기서 막는다.
            if (host != null && MtsCannotHaveCardsAttached(host))
            {
                Say(host.Def != null && host.Def.Code == "32066"
                    ? "로버트 켈리에게는 플레이어 카드를 장착할 수 없습니다."
                    : "오딘에게는 카드를 장착할 수 없습니다.");
                Ui.Sound(SoundKind.Deny);
                return null;
            }
            // 나이트크롤러 검수 — 아자젤(48027)은 업그레이드를 장착할 수 없다.
            if (host != null && def.Kind == CardType.Upgrade &&
                host.Def != null && host.Def.Code == "48027" && !IsTextBlanked(host))
            {
                Say("아자젤에게는 업그레이드를 장착할 수 없습니다.");
                Ui.Sound(SoundKind.Deny);
                return null;
            }
            if (host != null && host.Attachments.Any(a => a.Def != null && a.Def.Code == def.Code))
            {
                // 중복 안내 문구가 없는 카드는 겹쳐 붙일 수 있는 카드다(예: 01007 스파이더 추적기).
                if (!string.IsNullOrEmpty(rule.DuplicateMessage))
                {
                    Say(string.Format(rule.DuplicateMessage, host.Name));
                    Ui.Sound(SoundKind.Deny);
                }
                if (rule.NullOnDuplicate) return null;
            }
            return host;
        }

        public bool CanAfford(int cost) { return CanAfford(cost, null); }

        /// <summary>
        /// v3.13.3 — 지금 내려는 카드(playing)를 넘기면 그 카드에만 쓰는 조건부 자원까지 합산한다.
        /// (예전에는 건틀릿 08007 처럼 '[[준비]] 카드에 지불할 때만' 자원을 내는 카드가
        ///  플레이 가능 판정에서 빠져, 손패에 그 카드 1장과 건틀릿만 있으면 낼 수 없었다.)
        /// </summary>
        public bool CanAfford(int cost, Card playing)
        {
            if (cost <= 0) return true;
            int total = 0;
            foreach (ResourceOption o in BuildPaymentOptions(playing)) total += o.Value;
            return total >= cost;
        }

        // ────────────────────────────────────── 버린 카드 더미에서 플레이

        /// <summary>버린 카드 더미에서 바로 플레이할 수 있는 카드인가(록죠).</summary>
        public bool CanPlayFromDiscard(Card card)
        {
            if (card == null || GameEnded || Phase != Phase.Player) return false;
            if (!Discard.Contains(card)) return false;
            if (card.Def.Code != "05018") return false;      // 당신의 턴에 버린 더미에서 플레이할 수 있는 카드
            if (InPlayByCode(card.Def.Code)) return false;
            return true;
        }

        /// <summary>
        /// 버린 카드 더미의 카드를 비용을 지불하고 플레이한다.
        /// (록죠 — "당신의 턴 동안, 당신의 버린 카드 더미에서 록죠를 플레이할 수 있습니다.")
        /// </summary>
        public void PlayFromDiscard(Card card)
        {
            if (!RequirePlayerPhase()) return;
            if (card == null || !Discard.Contains(card))
            {
                Say("버린 카드 더미에 그 카드가 없습니다.");
                Ui.Sound(SoundKind.Deny);
                return;
            }
            // v3.15.19 — 고유 카드는 다른 플레이어의 플레이 영역에 있어도 놓을 수 없다(록죠 05018).
            if (InPlayByCode(card.Def.Code) || DuplicateUniqueInPlay(card))
            {
                Say($"{Josa.Eun(card.Name)} 이미 플레이 영역에 있습니다.");
                Ui.Sound(SoundKind.Deny);
                return;
            }
            string block = PlayBlockReason(card);
            if (block != null)
            {
                Say(block);
                Ui.Sound(SoundKind.Bad);
                return;
            }

            int cost = ComputeCost(card.Def);
            if (!CanAfford(cost, card))
            {
                Say($"{card.Name}: 비용 {cost}를 지불할 자원이 부족합니다.");
                Ui.Sound(SoundKind.Bad);
                return;
            }
            if (cost > 0)
            {
                var req = new PaymentRequest
                {
                    Title = card.Def.Ko + " (버린 카드 더미에서)",
                    CardKo = card.Def.Ko,
                    Message = $"비용 {Josa.Eul(cost)} 지불하세요.",
                    Card = card.Def,
                    PlayingCard = card,
                    Cost = cost,
                    DiscountInfo = HelicarrierBonus,   // 표시 전용 — Cost 에 이미 반영됨(UX 2차 섹션 5)
                    DiscountAllowed = true      // v1.8.7 — 버린 카드 더미에서 플레이하는 행동 타이밍
                };
                req.Options.AddRange(BuildPaymentOptions(card));
                PaymentResult pay = Pay(req);
                if (pay == null || pay.Cancelled)
                {
                    Say("버린 카드 더미에서 플레이 취소");
                    return;
                }
                // v2.0.1 — pay.Discount 는 요청에 적힌 값(헬리캐리어 행동 효과)이라 ComputeCost 가 이미 반영했다.
                //  여기서 또 빼면 지불한 자원이 모자란 것처럼 경고가 뜬다.
                ApplyPayment(pay, cost, card);
            }
            else ConsumeOneShotDiscounts(card);   // 큰 변경 — 비용 0 플레이도 일회성 할인 소모(잔존 근사 29)

            Discard.Remove(card);
            ResetCard(card);
            card.Zone = Zone.Play;
            Play.Add(card);
            InitEntryCounters(card);
            Say($"{card.Name}: 버린 카드 더미에서 플레이!");
            Ui.Animate(AnimKind.Banner, null, card.Name + "!");
            // v3.15.19 — 버린 더미에서 플레이해도 동료 한도를 진입 능력보다 먼저 적용하고,
            //  스티브 로저스 첫 동료 할인 등 일회성 할인을 소모한다. (전에는 둘 다 없었다.)
            ConsumeWave1Discount(card.Def);
            EnforceAllyLimitAfterPlay(card);
            if (Play.Contains(card))
            {
                // 구간22 재검수 E8 — 중첩 시 바깥 값을 지우지 않게 이전 값 복원.
                bool prevByPlay = AllyEnteringByPlay;
                PlayerState prevPlayedBy = AllyEnteringPlayedBy;
                AllyEnteringByPlay = true;
                AllyEnteringPlayedBy = Active;
                try { OnAllyEnter(card); }
                finally { AllyEnteringByPlay = prevByPlay; AllyEnteringPlayedBy = prevPlayedBy; }
            }
            RefreshGrantedTraits();
            Ui.Refresh();
        }

        /// <summary>
        /// 결제 적용. playingCard는 이 결제로 <b>플레이하는 카드</b>일 때만 넘긴다
        /// (큰 변경 2026-12-25 — 결제 맥락 전달). 능숙한 집중(16024·49023) 할인은
        /// ComputeCost에서 이미 빠졌으므로, 난입·반응처럼 ExecuteCard를 거치지 않는
        /// 카드 플레이 결제는 여기서 소모한다. 능력 비용·추가 비용 결제는 넘기지 않는다
        /// (혼돈 마법 추가 비용·트롤 핍 등 PlayingCard가 실려 있어도 플레이 비용이 아니다).
        /// 비용 0이라 ApplyPayment를 건너뛰는 경로는 공용 헬퍼·호출처가
        /// ConsumeOneShotDiscounts를 직접 부른다.
        /// </summary>
        public void ApplyPayment(PaymentResult pay, int cost, Card playingCard = null)
        {
            // 자원 반응으로 끼어든 다른 플레이가 할인을 먼저 가져가지 않게 결제 시작에 소모한다.
            if (playingCard != null) ConsumeOneShotDiscounts(playingCard);
            // v1.8.7 — 결제로 손패에서 빠지는 카드는 '버려진 카드' 연출을 기다리지 않는다(UI 가 이 값을 본다).
            PayingCost = true;
            try
            {
            foreach (ResourceOption o in pay.Used)
            {
                if (o.Source == "w99unified") { W99ResourceUsed(o.Card, o.Source); continue; }   // Wave 9 — 통합 전선
                if (o.Source == "help")
                {
                    // v3.6 — 2인 대납: 그 플레이어의 손패에서 버린다.
                    ApplyHelpPayment(o);
                    continue;
                }
                if (o.Source == "hand")
                {
                    if (o.Card != null && Hand.Contains(o.Card)) DiscardFromHand(o.Card);
                }
                else if (o.Source == "wave3discard")
                {
                    // v3.15.11 — 임기응변(20020): 플레이 영역의 카드를 버려 자원을 낸다.
                    if (o.Card != null && Play.Contains(o.Card)) DiscardFromPlay(o.Card, o.Card.Name);
                }
                else if (o.Source == "webshooter")
                {
                    Card ws = o.Card;
                    ws.Exhausted = true;
                    ws.Counters--;
                    Say($"웹슈터 사용 → 카운터 {ws.Counters}");
                    if (ws.Counters <= 0)
                    {
                        Say("웹슈터의 카운터가 모두 소모되어 버립니다.");
                        DiscardFromPlay(ws);
                    }
                }
                else if (o.Source == "scientist")
                {
                    // v3.15.17 — Limit once per 공용 게이트로 이관(RRG p.26-27).
                    LimitUsage.TryConsume(Cards.LimitRegistry.ForAbility("01001b", "scientist"), o.Card ?? Identity, Active);
                    ScientistUsed = true;
                    Say("과학자: 정신 자원 생성");
                }
                else if (o.Source == "pepper")
                {
                    if (o.Card != null) o.Card.Exhausted = true;
                    Say("페퍼 포츠: 버린 더미 맨 위 카드의 자원 생성 (소진)");
                }
                else if (o.Source == "milano")
                {
                    if (o.Card != null) o.Card.Exhausted = true;
                    Say("밀라노: 만능 자원 1 생성 (소진)");
                }
                else if (o.Source == "venombond")
                {
                    // v2.8 — 베놈 '공생체 유대': 피해 1을 받고 만능 1 (페이즈당 1회).
                    // v3.15.17 — Limit once per 공용 게이트로 이관(RRG p.26-27).
                    LimitUsage.TryConsume(Cards.LimitRegistry.ForAbility("20001a", "symbiotic-bond"), o.Card ?? Identity, Active);
                    VenomBondUsed = true;
                    Say("공생체 유대: 피해 1점을 받고 만능 자원 1을 생성합니다.");
                    DealDamage(Identity, 1, false, "공생체 유대");
                }
                else if (o.Source == "novasuit")
                {
                    if (o.Card != null) o.Card.Exhausted = true;
                    Say("슈퍼노바 헬멧: 만능 자원 1 생성 (소진)");
                }
                else if (o.Source == "toon")
                {
                    if (Identity != null && Identity.Counters > 0)
                    {
                        Identity.Counters--;
                        Say($"카툰 카운터 소비 → 만능 자원 1 (남은 {Identity.Counters})");
                    }
                }
                else if (o.Source == "synratio")
                {
                    if (o.Card != null) o.Card.Exhausted = true;
                    Say($"동기화율: {o.Card.Name} 소진 → 자원 {o.Value} 생성");
                }
                else if (o.Source == "w5brawn")
                {
                    // v3.15.17 — Limit once per 공용 게이트로 이관(RRG p.26-27).
                    LimitUsage.TryConsume(Cards.LimitRegistry.ForAbility("29004", "resource"), o.Card, Active);
                    Say("브론: 정신 자원 1 생성 (페이즈 1회)");
                }
                else if (o.Source == "w5clarity")
                {
                    if (o.Card != null)
                    {
                        o.Card.Exhausted = true;
                        Card host = o.Card.Host ?? Identity;
                        Say($"목적의 명확성: {host.Name}에게 피해 1을 주고 만능 자원 1을 생성합니다.");
                        DealDamage(host, 1, false, "목적의 명확성");
                    }
                }
                else if (o.Source == "w63bond")
                {
                    // v3.12 사이오닉 유대: 피닉스 포스에서 파워 카운터 1개 제거 → 만능 1 (페이즈 1회).
                    // v3.15.17 — Limit once per 공용 게이트로 이관(RRG p.26-27).
                    LimitUsage.TryConsume(Cards.LimitRegistry.ForAbility("34001a", "psionic-bond"), o.Card, Active);
                    W63PsionicBondUsedThisPhase = true;
                    W63RemovePower(1);
                    Say("사이오닉 유대: 파워 카운터 1개를 제거해 만능 자원 1을 생성합니다.");
                }
                else if (o.Source == "w63visor")
                {
                    // v3.12 루비 쿼츠 바이저: 소진 → 옵틱 블래스트용 에너지 1.
                    if (o.Card != null) o.Card.Exhausted = true;
                    Say("루비 쿼츠 바이저: 소진해 에너지 자원 1을 생성합니다.");
                }
                else if (o.Source == "w73psi")
                {
                    // v3.16.2 — 사이-나이프/카타나: 소진 → 자원. 뒤집기는 결제가 끝난 뒤에 묻는다.
                    if (o.Card != null)
                    {
                        o.Card.Exhausted = true;
                        Say($"{o.Card.Name}: 소진 → 자원 1 생성");
                        Active.W73PsiResourceUses++;
                        W73PsiResourceUsed(o.Card);
                    }
                }
                else if (o.Source == "w71gray")
                {
                    // 웨이브7 검수(40007) — 그레이몰킨 자원: 소진 비용을 실제로 낸다.
                    if (o.Card != null) o.Card.Exhausted = true;
                    Say("그레이몰킨: 소진 → [energy] 자원 1 생성");
                    W71SuperpowerFeedback();   // 구간38 E2 — 케이블 전용 카드 자원 능력
                }
                else if (o.Source == "w74grim" || o.Source == "w74self" || o.Source == "w81belt")
                {
                    // v3.16.3 — 굳은 결의(소진 + 피해 1) · Self 자원(피해 5 미만 2배 / 0 3배).
                    W74ResourceUsed(o.Card, o.Source);
                    W81ResourceUsed(o.Card, o.Source);   // Wave 8 — 파워 벨트 소진
                }
                else if (o.Source == "w91staff" || o.Source == "w91watch" || o.Source == "w91org" || o.Source == "w91jemma" || o.Source == "w98arm")
                {
                    W91ResourceUsed(o.Card, o.Source, pay, cost);   // v3.16.14 — 지원 인력 · 퓨리의 시계 · 조직 지원 · 젬마 시먼스
                    W98ResourceUsed(o.Card, o.Source);   // Wave 9 — 사이버네틱 팔(54002)
                }
                else if (o.Source == "w97flock" || o.Source == "w97reserve")
                {
                    W97ResourceUsed(o.Card, o.Source);   // Wave 9 — 팔콘의 무리 · 자원 비축
                }
                else if (o.Source == "w101amulet" || o.Source == "w101alien")
                {
                    W101ResourceUsed(o.Card, o.Source);   // Wave 10 — 캣츠 헤드 아뮬릿·외계 신체 소진
                }
                else if (o.Source != null && o.Source.StartsWith("w105"))
                {
                    W105ResourceUsed(o);   // Wave 10 — 제트 벨트·에너지 흡수·미스터 할리우드
                }
                else if (o.Source != null && o.Source.StartsWith("w106"))
                {
                    W106ResourceUsed(o);   // Wave 10 — 올림푸스·퀀캐리어 소진
                }
                else if (o.Source == "w111asl")
                {
                    W111ResourceUsed(o);   // Wave 11 — 미국 수어(60043) 소진
                }
                else if (o.Source != null && o.Source.StartsWith("w117"))
                {
                    W117ResourceUsed(o);   // Wave 11 구간 G — 기의 방향 전환(64012) 기 2개 제거
                }
                else if (o.Source == "w82gem")
                {
                    W82ResourceUsed(o.Card, o.Source);   // v3.16.9 — 블러드젬
                }
                else if (o.Source == "w84jubilee" || o.Source == "w84xgene" || o.Source == "w84tail" || o.Source == "w84helmet")
                {
                    W84ResourceUsed(o.Card, o.Source);   // 구간46 E2 — 주빌리 · X-유전자 · 꼬리 · 투구 소진
                }
                else if (o.Source == "wave2")
                {
                    // v3.13.5 — 저격 전문가(04010) · 멋진 기교(04033): 소진 → 만능 자원 1.
                    if (o.Card != null) o.Card.Exhausted = true;
                    Say($"{o.Card?.Name ?? "자원 카드"}: 자원 생성 (소진)");
                }
                else if (o.Source == "w6solid" || o.Source == "w6titanium" || o.Source == "w6xjet" || o.Source == "w64crown" || o.Source == "w65gene")
                {
                    // v3.15.4 — 32031a 고체 상태: 소진 → [[공격]]·[[방어]] 이벤트를 위해 [physical] 1.
                    // 웨이브6 검수 A — 티타늄 근육(32005)·엑스젯(32020)도 소진 비용이라 함께 소진시킨다
                    // (전에는 분기가 없어 결제에 써도 소진되지 않았다).
                    //  Source "w6solid" 분기가 없어 결제에 써도 소진되지 않던 것을 카드 원문대로 소진시킨다.
                    //  (영속 카드라 버리지 않고 소진만 한다 — 폼 전환은 공격/방어 뒤 반응이 맡는다.)
                    if (o.Card != null)
                    {
                        o.Card.Exhausted = true;
                        Say($"{o.Card.Name}: 자원 생성 (소진)");
                    }
                }
                else if (o.Source == "upgrade")
                {
                    Card up = o.Card;
                    if (up != null)
                    {
                        up.Exhausted = true;
                        if (up.Counters > 0) up.Counters--;
                        Say($"{up.Name}: 자원 생성 (소진" + (up.Counters >= 0 && (up.Def.Code == "03034" || up.Def.Code == "05024" || up.Def.Code == "06034" || up.Def.Code == "17031" || up.Def.Code == "18032" || up.Def.Code == "19033") ? $", 카운터 {up.Counters}" : "") + ")");
                        // 웨이브4 재검사(23) — 건틀릿 건(23005): 자원 생성과 함께 워 머신에게 탄약 1개.
                        if (up.Def.Code == "23005") WmAddAmmo(1, "건틀릿 건");
                        // Uses 카운터가 다 떨어지면 버린다(향상된 체격 06034 포함).
                        if ((up.Def.Code == "03034" || up.Def.Code == "05024" || up.Def.Code == "06034" || up.Def.Code == "17031" || up.Def.Code == "18032" || up.Def.Code == "19033") && up.Counters <= 0)
                        {
                            Say($"{up.Name}의 카운터가 모두 소모되어 버립니다.");
                            DiscardFromPlay(up);
                        }
                    }
                }
            }
            if (HelicarrierBonus > 0)
            {
                Say($"헬리캐리어: 비용 {HelicarrierBonus} 감소");
                HelicarrierBonus = 0;
            }
            // v1.9.3 — 핌 입자(12006·13007): 이 카드로 비용을 지불한 뒤의 반응
            //   자이언트면 히어로 피해 2 치료 / 타이니면 카드 1장.
            // 구간12-10 — 대납으로 다른 플레이어가 소비했으면 소비한 플레이어의
            //   형태·체력·덱이 기준이다(다른 자원 반응과 같은 As(HelpFrom) 처리).
            foreach (ResourceOption o in pay.Used)
            {
                if (o.Card == null) continue;
                string pc = o.Card.Def.Code;
                if (pc != "12006" && pc != "13007") continue;
                if (o.Source == "help" && o.HelpFrom != null)
                {
                    using (As(o.HelpFrom)) V193OfferPymParticles(pc);
                }
                else V193OfferPymParticles(pc);
            }
            // v3.0 — 대담함·결의·혁신·보존: 이 카드를 소비한 뒤의 히어로 반응(소비한 플레이어 기준).
            foreach (ResourceOption o in pay.Used.ToList())
            {
                if (o.Card == null) continue;
                if (o.Source == "hand") MtsAfterResourceSpent(o.Card);
                else if (o.Source == "help" && o.HelpFrom != null)
                {
                    using (As(o.HelpFrom)) MtsAfterResourceSpent(o.Card);
                }
            }
            // Wave 10 — 소비한 자원 카드의 히어로 반응(대담함·보존·출동 준비·순수한 힘·국민 영웅·비밀 연락망·법률 자문 등).
            foreach (ResourceOption o in pay.Used.ToList())
            {
                if (o.Card == null) continue;
                if (o.Source == "hand")
                {
                    W101AfterResourceSpent(o.Card);
                    W102ResourceUsed(o.Card);
                    W103ResourceUsed(o.Card);
                    W104ResourceUsed(o.Card);
                    W114AfterResourceSpent(o.Card);   // Wave 11 구간 D — 결의(61022)
                    W115AfterResourceSpent(o.Card);   // Wave 11 구간 E — 혁신(62016)
                }
                else if (o.Source == "help" && o.HelpFrom != null)
                {
                    using (As(o.HelpFrom))
                    {
                        W101AfterResourceSpent(o.Card);
                        W102ResourceUsed(o.Card);
                        W103ResourceUsed(o.Card);
                        W104ResourceUsed(o.Card);
                        W114AfterResourceSpent(o.Card);   // Wave 11 구간 D — 결의(61022)
                        W115AfterResourceSpent(o.Card);   // Wave 11 구간 E — 혁신(62016)
                    }
                }
            }
            // v3.15.12 — 결의·혁신·대담함·보존: 이 카드를 소비한 뒤의 반응.
            // 웨이브4 재검사(발키리) — 대납으로 다른 플레이어가 소비한 경우도 그 플레이어의
            // Hero Response 가 격발되므로 소비한 플레이어 기준으로 해결한다.
            foreach (ResourceOption o in pay.Used.ToList())
            {
                if (o.Card == null) continue;
                if (o.Source == "hand") Wave4BAfterResourceSpent(o.Card);
                else if (o.Source == "help" && o.HelpFrom != null)
                    using (As(o.HelpFrom)) Wave4BAfterResourceSpent(o.Card);
            }
            // v3.4 — 천재적 착상 · 평범한 영웅 · 모르비우스의 강제 반응.
            // 웨이브5 검수 — 평범한 영웅(28019)은 대납으로 다른 플레이어에게 써도
            // 그 플레이어의 아이덴티티를 치료하므로 help 경로도 넘긴다.
            foreach (ResourceOption o in pay.Used.ToList())
            {
                if (o.Card == null) continue;
                if (o.Source == "hand") W5FAfterResourceSpent(o.Card, Active, Active);
                else if (o.Source == "help" && o.HelpFrom != null)
                    W5FAfterResourceSpent(o.Card, o.HelpFrom, Active);
            }
            // v3.15.11 — 인양(16033): 이 카드를 소비한 뒤 버린 더미의 [[기술]] 업그레이드를 덱 맨 위로.
            // 구간14 확정10 — 대납(help)으로 다른 플레이어가 소비했으면 소비한
            //   플레이어의 버린 더미·덱이 기준이다(다른 자원 반응과 같은 As 처리).
            foreach (ResourceOption o in pay.Used.ToList())
            {
                if (o.Card == null || o.Card.Def == null || o.Card.Def.Code != "16033") continue;
                if (o.Source == "hand") GmwAfterResourceSpent16033();
                else if (o.Source == "help" && o.HelpFrom != null)
                    using (As(o.HelpFrom)) GmwAfterResourceSpent16033();
            }
            // v3.11 — 역할 업그레이드 자원 카드(32180·32185·32190·32195)의 부가 효과.
            // 웨이브6 검수 — 분자 가속(37010): 이벤트뿐 아니라 어떤 비용으로 써도 전하 +1.
            foreach (ResourceOption o in pay.Used)
                if (o.Source == "hand" && o.Card != null && o.Card.Def != null && o.Card.Def.Code == "37010" &&
                    IsGambit && Form == Form.Hero)
                    W65AddCharge(1, "분자 가속");
            var roleUsed = new HashSet<Card>();
            foreach (ResourceOption o in pay.Used.ToList())
                if (o.Source == "role" && o.Card != null && roleUsed.Add(o.Card)) W6RoleResourceUsed(o.Card);
            if (pay.Used.Count > 0 && Minions.Any(m => m.Def.Code == "31027"))
            {
                Card mor = Minions.First(m => m.Def.Code == "31027");
                if (mor.EngagedWith == Active && Form == Form.Hero)   // 구간3 — "that hero"는 일상 형태에 닿지 않음
                {
                    int total = pay.Total;
                    if (total > 0)
                    {
                        Say($"M.O.R.B.I.U.S.: 자원을 생성해 피해 {total}점을 받습니다.");
                        DealDamage(Identity, total, false, "M.O.R.B.I.U.S.");
                    }
                }
            }
            if (pay.Total < cost)
                Say("경고: 지불한 자원이 비용보다 적습니다.");
            }
            finally
            {
                PayingCost = false;
            }
        }

        /// <summary>
        /// v3.15.17 — 취소된 이벤트의 Limit 소진(RRG Limit p.26-27: "If an effect with a limit is
        /// canceled, the card is still considered to have been played ... and it counts toward the limit").
        /// 주문 무효화(09030)·기절 상태 공격 이벤트는 ExecuteCard 조기 반환이 ResolveEvent→공용 게이트보다
        /// 앞에 있어, 여기서 직접 차감한다(정상 경로는 게이트가 차감하므로 여기서 부르면 안 된다).
        /// </summary>
        private void ConsumeCanceledEventLimit(Card card)
        {
            if (card == null || card.Def == null || LimitUsage == null) return;
            Cards.LimitRule rule;
            if (!Cards.LimitRegistry.TryGet(card.Def.Code, Cards.CardTrigger.Event, out rule)) return;
            LimitUsage.TryConsume(rule, card, Active);
        }

        private void ExecuteCard(Card card, PaymentResult pay, Card hostTarget, bool fromHand = true)   // 구간37 E7 — 덱에서 찾아 플레이하면 손에서 플레이가 아니다
        {
            Hand.Remove(card);
            // 2026-12-15 의무 감사 — 주문 시전(57063)은 비용을 내고 플레이한 뒤 강제 난입으로
            // 효과를 취소한다(결제 전 가로채기가 아니다). 플레이한 카드로 취급해 반응은 격발한다.
            // 항목25 — 베어 허그(60164)도 같다: [[공격]]·[[저지]] 이벤트 비용을 낸 뒤
            // 강제 난입이 효과 대신 악력 카운터 1개를 제거한다.
            if (W104TrySpellcasting(card) || W113TryBearHugEvent(card))
            {
                ResetCard(card);
                card.Zone = Zone.Discard;
                Discard.Add(card);
                if (card.Def != null && card.Def.Kind == CardType.Event)
                {
                    ConsumeCanceledEventLimit(card);
                    Wave3AfterEventPlayed(card);
                    W5FAfterEventPlayed(card, false);
                    W73AfterEventPlayed(card, null);
                }
                else SmAfterCardPlayed(card);
                if (!GameEnded) W71AfterPsionicCardPlayed(card);   // 구간37 E4 — 취소돼도 플레이한 카드다
                OfferMorphogenetics(card);
                PlayingPayment = null;
                Ui.Refresh();
                return;
            }
            Wave3OnCardPlayed(card);     // v2.8 — 가모라 '이번 라운드 첫 카드' 판정
            // 웨이브4 재검사 — 사이버 개조(22001b)는 "플레이한 뒤" 반응이라 업그레이드가
            // 플레이 영역에 놓인 뒤에 부른다(아래 업그레이드 분기).
            GmwConsumeDiscounts(card);   // v2.7 — 한 번짜리 비용 감소 소모
            CardDef def = card.Def;
            PlayingPayment = pay;
            Wave2OnAspectCardPlayed(card);      // v1.9.0 — 스파이더우먼 초인적 민첩
            CardType kind = def.Kind;
            Ui.Sound(ComputeCost(def, hostTarget) >= 3 ? SoundKind.Slam : SoundKind.PlayCard);

            if (kind == CardType.Ally)
            {
                if (W83ProfessorXBlocked(card))
                {
                    Say("교수님 보호: 프로페서 X는 이번 판에 플레이 영역에 들어올 수 없습니다.");
                    EnterHand(Active, card, false); card.Zone = Zone.Hand; PlayingPayment = null;   // 잔존 근사 17 — 플레이 차단 반환은 진입이 아니다 Ui.Sound(SoundKind.Deny); Ui.Refresh(); return;
                }
                if (NextAllyDiscount > 0) { Say($"\"어서 타\": 동료 비용 -{NextAllyDiscount}"); foreach (PlayerState fp in Players) fp.NextAllyDiscount = 0; }   // 구간18 P1 — 다음 동료 한 번으로 전원 해제
                // 웨이브8 검수 — 목적지는 비용 전에 정했다(W83AskAllyDestination).
                // 정하지 않은 경로(효과로 플레이 등)에서는 여기서 묻는다.
                if (W83MissionInPlay && !W83MissionAllies.Contains(card))
                {
                    bool? pending = W83TakePendingDestination(card);
                    bool toMission = pending ?? W83AskAllyDestination(card);
                    W83TakePendingDestination(card);
                    if (toMission)
                    {
                        W83PlayAllyToMission(card);
                        PlayingPayment = null;
                        if (!GameEnded) W71AfterPsionicCardPlayed(card);   // 구간37 E4
                        return;
                    }
                }
                card.Zone = Zone.Play;
                Play.Add(card);
                InitEntryCounters(card);
                Say($"{def.Ko} 플레이 (동료)");
                // v3.15.15 — 동료 한도(RRG p.7): "This occurs before abilities that resolve upon
                //   entering play." 진입 능력을 해결하기 전에 한도 초과 동료를 먼저 버린다.
                //   새로 낸 동료가 버려지면 그 동료의 진입 능력은 해결하지 않는다.
                EnforceAllyLimitAfterPlay(card);
                if (Play.Contains(card))
                {
                    // 구간22 재검수 E8 — 중첩 플레이(등장 효과로 또 플레이)에서도
                    // 바깥 동료의 반응이 사라지지 않게 이전 값을 복원한다.
                    // 플레이한 플레이어는 PlayCard가 조종자 전환 전에 세워 둔 값을 쓴다.
                    bool prevByPlay = AllyEnteringByPlay;
                    bool prevFromHand = AllyEnteringFromHand;
                    AllyEnteringByPlay = true;
                    // 구간37 E7 — 덱에서 찾아 플레이(심부름 퀘스트)는 "손에서 플레이"가
                    // 아니다. PlayingPayment를 손 플레이 증거로 보는 핸들러(카르마 등)도
                    // 같은 기준이라, 손이 아니면 등장 동안 비워 둔다.
                    AllyEnteringFromHand = fromHand;
                    PaymentResult prevPay = PlayingPayment;
                    if (!fromHand) PlayingPayment = null;
                    try { OnAllyEnter(card); }
                    finally { AllyEnteringByPlay = prevByPlay; AllyEnteringFromHand = prevFromHand; PlayingPayment = prevPay; }
                }
                // 구간12 판단15 — 동료 한도로 등장 전에 버려졌으면 초과 지불 캡처도 버린다
                // (같은 카드가 나중에 비용 없이 플레이될 때 옛 캡처가 새지 않게).
                if (ReferenceEquals(PlayingOverpayCard, card))
                {
                    PlayingOverpayCard = null;
                    PlayingOverpay = 0;
                    PlayingOverpayEnergy = 0;
                }
                // v3.12 — 효율적인 리더십(33018): 동료 비용으로 쓰면 그 동료가 페이즈 끝까지 +1/+1.
                if (pay != null && pay.Used.Any(o => o.Source == "hand" && o.Card != null && o.Card.Def != null &&
                    (o.Card.Def.Code == "33018" || o.Card.Def.Code == "36021")))
                {
                    W5FAddPhaseTemp(card, 1, 1);   // 구간5B — 페이즈 끝까지
                    Say($"효율적인 리더십: {Josa.Iga(card.Name)} 페이즈가 끝날 때까지 저지 +1과 공격 +1을 얻습니다.");
                }
                // 구간33 E4 — 유토피아·데인저 룸은 OnAllyEnter 공용 훅에서 처리한다(중복 호출 제거).
                Wave3AfterAllyPlayed(card);   // v2.8 노웨어(17022)
                SmAfterCardPlayed(card);      // 웨이브5 검수 A — 스카이 디스트로이어(27055)
                PlayingPayment = null;
                RefreshGrantedTraits();
                if (!GameEnded) W71AfterPsionicCardPlayed(card);   // v3.16 사이미타
                return;
            }
            if (kind == CardType.Support)
            {
                card.Zone = Zone.Play;
                Play.Add(card);
                InitEntryCounters(card);
                Say($"{def.Ko} 플레이 (서포트)");
                RefreshGrantedTraits();
                SmAfterCardPlayed(card);      // 웨이브5 검수 A — 스카이 디스트로이어(27055, 자기 자신 포함)
                PlayingPayment = null;
                if (!GameEnded) W71AfterPsionicCardPlayed(card);   // v3.16 사이미타
                return;
            }
            if (kind == CardType.Upgrade)
            {
                // v3.13.7 — 감시 아래(06031): 메인 음모에 장착한다.
                if ((def.Code == "06031" || def.Code == "50053") && MainScheme != null)
                {
                    card.Zone = Zone.Play;
                    card.Host = MainScheme;
                    MainScheme.Attachments.Add(card);
                    InitEntryCounters(card);
                    Say($"{Josa.Eul(def.Ko)} 메인 음모({MainScheme.Name})에 장착");
                    SmAfterCardPlayed(card);   // 정리2 A7 — 장착 플레이 뒤 스카이 디스트로이어
                    PlayingPayment = null;
                    if (!GameEnded) W71AfterPsionicCardPlayed(card);   // 구간37 E4 — 장착 플레이도 플레이한 카드다
                    return;
                }
                // v3.8 — 부가 음모 등에 '장착'하는 업그레이드(26034 우연한 만남).
                //  장착 핸들러가 있으면 호스트를 골라 붙이고, 없으면 지금까지처럼 플레이 영역에 놓는다.
                if (hostTarget == null && Cards.CardSystem.TryAttach(this, card))
                {
                    InitEntryCounters(card);
                    Say($"{def.Ko} 장착");
                    RecalcIdentity();
                    SmAfterCardPlayed(card);   // 정리2 A7 — 장착 플레이 뒤 스카이 디스트로이어
                    PlayingPayment = null;
                    if (!GameEnded) W71AfterPsionicCardPlayed(card);   // 구간37 E4
                    return;
                }
                if (hostTarget != null)
                {
                    card.Zone = Zone.Play;
                    card.Host = hostTarget;
                    hostTarget.Attachments.Add(card);
                    InitEntryCounters(card);
                    Say($"{Josa.Eul(def.Ko)} {hostTarget.Name}에게 장착");
                    RefreshGrantedTraits(); // 구간17 재검수 P4 — 통신 이식 장치 등 최대 체력 보정 즉시 반영(전 플레이어)
                    RecalcIdentity();
                    // v3.8 — 가디언즈 오브 갤럭시(22033): 동료에게 업그레이드를 플레이한 뒤 카드 1장.
                    if (!GameEnded && hostTarget.Def != null && hostTarget.Def.Kind == CardType.Ally)
                        V38AfterUpgradeOnAlly(card, hostTarget);
                    SmAfterCardPlayed(card);   // 정리2 A7 — 장착 플레이 뒤 스카이 디스트로이어
                    PlayingPayment = null;
                    if (!GameEnded) W71AfterPsionicCardPlayed(card);   // 구간37 E4
                    return;
                }
                card.Zone = Zone.Play;
                Play.Add(card);
                InitEntryCounters(card);
                Say($"{def.Ko} 플레이 (업그레이드)");
                Wave4OnCardPlayed(card);     // 웨이브4 재검사 — 네뷸라 사이버 개조(플레이한 뒤)
                SmAfterCardPlayed(card);      // 웨이브5 검수 A — 스카이 디스트로이어(27055)
                if (HasTrait(card, "Preparation")) OnPreparationPlayed(card);
                RecalcIdentity();
                PlayingPayment = null;
                if (!GameEnded) W71AfterPsionicCardPlayed(card);   // v3.16 사이미타
                return;
            }

            if (kind == CardType.PlayerSideScheme)
            {
                // v3.16 — 플레이어 부가 음모: 메인 음모 옆에 놓고 시작 위협만큼 위협을 놓는다.
                W71PlayPlayerSideScheme(card);
                SmAfterCardPlayed(card);   // 정리2 A7 — 플레이 뒤 스카이 디스트로이어
                PlayingPayment = null;
                if (!GameEnded) W71AfterPsionicCardPlayed(card);   // 구간37 E4
                return;
            }

            // 이벤트
            card.Zone = Zone.Discard;
            Discard.Add(card);
            // v3.14.3 — 주문 무효화(09030) 강제 난입: 이벤트를 플레이하면 그 효과를 취소하고
            //   이벤트 카드를 버린 뒤(이미 버림) 이 카드도 버린다.
            Card nullify = Identity != null
                ? Identity.Attachments.FirstOrDefault(a => a.Def != null && a.Def.Code == "09030" && !IsTextBlanked(a)) ??
                  Play.FirstOrDefault(a => a.Def != null && a.Def.Code == "09030" && !IsTextBlanked(a))   // 구간10 재검수 — 본문 무효면 강제 난입 없음
                : null;
            if (nullify != null)
            {
                Say($"주문 무효화: {def.Ko}의 효과를 취소하고 카드를 버립니다.");
                Ui.Animate(AnimKind.Banner, null, "주문 무효화!");
                // 이벤트 자체는 플레이되었으므로 신체적 피로(09027)의 추가 비용도 소모된 것으로 본다.
                if (EventCostPenalty > 0) { EventCostPenalty = 0; Say("신체적 피로: 추가 비용을 소모했습니다."); }
                // v3.15.17 — 취소된 이벤트도 Limit 한도에 산다(RRG p.26-27).
                ConsumeCanceledEventLimit(card);
                DiscardFromPlay(nullify, "주문 무효화");
                Say("주문 무효화: 이 카드를 버립니다.");
                // v3.15.20 — 효과가 취소돼도 이벤트는 플레이된 것이므로 형태 유전(05001a,
                //  "After you play an [[Attack]]/[[Thwart]]/[[Defense]] event")이 격발된다.
                Wave3AfterEventPlayed(card);   // 웨이브3 재검사 — 취소돼도 플레이한 이벤트다(가모라)
                W5FAfterEventPlayed(card, false);   // 웨이브5 재검사 — 미즈 마블(28002)·유연한 움직임(28016)도 같은 이유로 격발
                W73AfterEventPlayed(card, null);   // v3.16.2 — 엔젤 생명/죽음의 천사
                if (!GameEnded) W71AfterPsionicCardPlayed(card);   // 구간37 E4 — 취소·대체돼도 플레이한 이벤트다(RRG EVENT)
                OfferMorphogenetics(card);
                PlayingPayment = null;
                Ui.Refresh();
                return;
            }
            // v3.16.14 — 그래플링 훅(50069) 강제 난입: 이벤트 효과를 무효로 하고 두 카드를 버린다.
            if (W92GrapplingHookCancels(card))
            {
                if (EventCostPenalty > 0) { EventCostPenalty = 0; Say("신체적 피로: 추가 비용을 소모했습니다."); }
                ConsumeCanceledEventLimit(card);
                Wave3AfterEventPlayed(card);
                W5FAfterEventPlayed(card, false);
                W73AfterEventPlayed(card, null);
                if (!GameEnded) W71AfterPsionicCardPlayed(card);   // 구간37 E4 — 취소·대체돼도 플레이한 이벤트다(RRG EVENT)
                OfferMorphogenetics(card);
                PlayingPayment = null;
                Ui.Refresh();
                return;
            }
            // v3.12.1 — 기절 상태에서 공격 이벤트를 내면 기절만 제거하고 나머지는 해결하지 않는다(공식 FAQ).
            // 구간53 A7 확인 — PlayBlockReason이 비어 있는 것은 시도 자체를 허용하기
            // 위해서다. 비용은 지불하고 효과는 기절 제거로 대체되는 이 처리가
            // RRG Stun/Labeled Ability와 일치하므로 윈터 솔저 공격 이벤트도 같다.
            // 구간10 판단2(사용자 결정 2026-12-24) — 국면 전환(09016)처럼 화살표 앞에 치료가 있어도
            //   그 치료는 비용이 아니라 효과의 일부라, 기절로 대체되면 치료도 하지 않는다.
            //   앞으로 모든 공격 이벤트는 기절에 취소되는 것으로 통일한다(아래 예외만 유지).
            // 죽음의 춤(08004)은 세 번의 별도 공격이라 기절이 첫 공격만 막는다(RRG FAQ) — 핸들러가 처리한다.
            // 웨이브4 재검사(26) — 태양 광선(26008)은 밀집이면 공격, 비실체면 저지라 반대 분류 상태는 막지 않는다.
            if (HasTrait(card, "Attack") && Identity != null && Identity.Stunned && def.Code != "08004" && def.Code != "35009" &&
                !(def.Code == "26008" && VisionIntangible) &&
                !(def.Code == "42003" && W73IsAngelFace))   // 코드42 검수 — 적응형 깃털 엔젤 면은 저지라 기절이 막지 않는다
            {
                // 웨이브4 재검사(23) — 탄약 제거도 비용이라 기절로 대체돼도 지불한다.
                if (def.Code == "23008") WmSpendAmmo(1, def.Ko);
                else if (def.Code == "23011") WmSpendAmmo(4, def.Ko);
                // 웨이브3 재검사 — (attack/thwart)처럼 복수 분류면 혼란도 함께 제거된다.
                Identity.Status &= ~Status.Stunned;
                if (def.TextEn != null && def.TextEn.Contains("/thwart)")) Identity.Status &= ~Status.Confused;
                Say("기절 상태라 공격 이벤트를 해결하지 않고 기절만 제거합니다.");
                // v3.15.17 — 해결되지 않은 공격 이벤트도 플레이한 것으로 쳐 Limit 한도에 산다(RRG p.26-27).
                ConsumeCanceledEventLimit(card);
                // v3.15.20 — 기절로 해결이 대체돼도 플레이한 이벤트라 형태 유전(05001a)이 격발된다.
                Wave3AfterEventPlayed(card);   // 웨이브3 재검사 — 기절로 대체돼도 플레이한 이벤트다
                W5FAfterEventPlayed(card, false);   // 웨이브5 재검사 — 미즈 마블(28002)·유연한 움직임(28016)도 같은 이유로 격발
                W73AfterEventPlayed(card, null);   // v3.16.2 — 엔젤 생명/죽음의 천사
                if (!GameEnded) W71AfterPsionicCardPlayed(card);   // 구간37 E4 — 취소·대체돼도 플레이한 이벤트다(RRG EVENT)
                OfferMorphogenetics(card);
                Ui.Animate(AnimKind.Status, Identity.Uid, "기절!");
                Ui.Refresh();
                PlayingPayment = null;
                return;
            }
            // 코어 재검사 — 혼란 상태에서 (thwart) 이벤트를 내면 혼란만 제거하고 해결하지 않는다
            // (RRG Confused: "attempts to thwart or use a thwart ability, discard the confused
            //  card instead. Costs must still be paid."). 위기 개입·법률 실무·정의를 위해! 등.
            // 반응/난입 저지(적을 추적하다·비상사태)는 각 제안 경로에서 같은 처리를 한다.
            // 아홉 왕국의 수호자(06003)는 하수인 교전이 비용이라 혼란이어도 하수인은 얻는다(FFG 재정) — 핸들러가 처리한다.
            if (Identity != null && Identity.Confused && def.Code != "06003" && def.TextEn != null &&
                (def.TextEn.Contains("(thwart)") || def.TextEn.Contains("/thwart)")) &&
                !(def.Code == "26008" && VisionDense) &&
                !(def.Code == "42003" && W73IsArchangelFace))   // 코드42 검수 — 적응형 깃털 아크엔젤 면은 공격이라 혼란이 막지 않는다
            {
                // 웨이브4 재검사(23) — 탄약 제거도 비용이라 혼란으로 대체돼도 지불한다.
                if (def.Code == "23009") WmSpendAmmo(1, def.Ko);
                Identity.Status &= ~Status.Confused;
                if (def.TextEn.Contains("(attack/")) Identity.Status &= ~Status.Stunned;
                Say("혼란 상태라 저지 이벤트를 해결하지 않고 혼란만 제거합니다.");
                ConsumeCanceledEventLimit(card);
                // v3.15.20 — 혼란으로 해결이 대체돼도 플레이한 이벤트라 형태 유전(05001a)이 격발된다.
                Wave3AfterEventPlayed(card);   // 웨이브3 재검사 — 혼란으로 대체돼도 플레이한 이벤트다
                W5FAfterEventPlayed(card, false);   // 웨이브5 재검사 — 미즈 마블(28002)·유연한 움직임(28016)도 같은 이유로 격발
                W73AfterEventPlayed(card, null);   // v3.16.2 — 엔젤 생명/죽음의 천사
                if (!GameEnded) W71AfterPsionicCardPlayed(card);   // 구간37 E4 — 취소·대체돼도 플레이한 이벤트다(RRG EVENT)
                OfferMorphogenetics(card);
                Ui.Animate(AnimKind.Status, Identity.Uid, "혼란!");
                Ui.Refresh();
                PlayingPayment = null;
                return;
            }
            Say($"{def.Ko} 사용" + (pay != null && pay.HasType("mental") ? " (정신 자원 지불)" : ""));
            if (card.Def != null && card.Def.Kind == CardType.Event && HasTrait(card, "Aerial") &&
                (W73AerialEventDiscountOwner == null || W73AerialEventDiscountOwner == Active))
            { W73AerialEventDiscount = 0; W73AerialEventDiscountOwner = null; }   // 구간41 E12 — 소유자 이벤트에서만 소모
            // v3.16 — 스트라이프(40032): [[사이오닉]] 이벤트를 취소하고 자신에게 피해 1.
            if (W71StryfeCancelsPsionic(card))
            {
                // 구간8 재검수 — 효과가 취소돼도 플레이한 이벤트라 형태 유전이 격발된다(주문 무효화와 동일).
                ConsumeCanceledEventLimit(card);
                Wave3AfterEventPlayed(card);
                W5FAfterEventPlayed(card, false);
                W73AfterEventPlayed(card, null);
                if (!GameEnded) W71AfterPsionicCardPlayed(card);   // 구간37 E4 — 취소·대체돼도 플레이한 이벤트다(RRG EVENT)
                OfferMorphogenetics(card);
                PlayingPayment = null; Ui.Refresh(); return;
            }
            OfferEventBoost(card);
            W65OfferThrowDeCard(card);   // v3.14 갬빗 카드 투척 — [[공격]] 이벤트 피해 보정
            W6OnEventPayment(card, pay);   // v3.9 — 방어 에너지 · 공격 에너지
            W65AfterEventPayment(card, pay);   // v3.14 — 분자 가속 · 정의에 대한 열정 · 방어 에너지(재판)
            W5FOfferHonedTechnique(card, pay);   // v3.4 연마된 기술
            // 구간30 E7 — 위상 상태 섀도우캣이 공격/저지 이벤트로 경호·순찰·위기를
            // 무시했는지 판정하려고 해결 전 상태를 잡아 둔다.
            bool w6EventPhased = W6IgnoresGuard;
            var w6GuardBefore = w6EventPhased ? W6GuardMinions() : new List<Card>();
            var w6PatrolBefore = w6EventPhased ? W6PatrolMinions() : new List<Card>();
            bool w6CrisisBefore = w6EventPhased && CrisisInPlay;
            int w6MainThreatBefore = MainScheme != null ? SchemeThreatOf(MainScheme) : 0;
            // 커져라!·작아져라!의 보정은 이 이벤트가 다 해결될 때까지 유지된다(다중 대상 포함).
            try
            {
                ResolvingEventCard = card;
                // v3.16.14 — 닉 퓨리 돌격: [[공격]] 이벤트 피해 보정(50037·50039는 내부 처리라 제외).
                if (card.Def == null || (card.Def.Code != "50037" && card.Def.Code != "50039"))
                    W91BeforeAttackEvent(card);
                if (HasTrait(card, "Attack"))
                {
                    LastAttackEventTarget = null; LastAttackEventTargets.Clear();
                    HeroStrikeJarnOffered.Clear(); HeroStrikeFuryOffered = false; CrewTauntOfferedThisEvent = false;
                    W83HorseWingOfferedThisEvent.Clear();   // 구간44 P3
                }
                ResolveEvent(card, pay);
            }
            finally
            {
                W91AttackEventBonus = 0;
                ResolvingEventCard = null;
                EndEventBoost();
                W65EndThrowBonus();   // v3.14 카드 투척 보정 되돌리기
                PlayingPayment = null;
            }
            Wave3AfterEventPlayed(card);   // v2.8 — 가모라 기교·정밀함 · 가모라의 검
            // v3.16.2 — 사일록 41011·41010: 공격/저지 이벤트로도 "공격한 뒤·저지한 뒤" 반응이 열린다.
            if (!GameEnded && card.Def != null && Form == Form.Hero && HeroDef != null && HeroDef.Code == "41001a")
            {
                if (HasTrait(card, "Attack")) W73OfferAfterHeroAttack();
                if (HasTrait(card, "Thwart")) W73AfterHeroThwart(null);
            }
            SmAfterEventPlayed(card);      // v3.3 — 고스트 스파이더 어지러운 반사신경 · 웹 브레이슬릿
            SmAfterCardPlayed(card);       // 웨이브5 검수 A — 스카이 디스트로이어(27055)
            W5FAfterEventPlayed(card);     // v3.4 — 미즈 마블
            W73AfterEventPlayed(card, pay);   // v3.16.2 — 엔젤 생명/죽음의 천사 · 42008 조류 해부학
            // v3.8 — 물처럼 흐르듯(26016): [[방어]] 카드를 플레이한 뒤 공격한 적에게 피해 1.
            if (!GameEnded) V38AfterDefenseCardPlayed(card);
            // 구간30 E7 — 이벤트로 무시한 뒤에도 정밀 제어/무형의 간섭 반응이 열린다.
            if (!GameEnded && w6EventPhased && card.Def != null && HasTrait(card, "Attack") &&
                w6GuardBefore.Count > 0 &&
                LastAttackEventTargets.Any(t => t != null && !w6GuardBefore.Contains(t)))
                W6OfferAcuteControl(w6GuardBefore.FirstOrDefault(m => Minions.Contains(m)));
            if (!GameEnded && w6EventPhased && card.Def != null && HasTrait(card, "Thwart") &&
                MainScheme != null && SchemeThreatOf(MainScheme) < w6MainThreatBefore)
            {
                if (w6CrisisBefore) W6OfferIntangibleInterference(MainScheme);
                if (!GameEnded && w6PatrolBefore.Count > 0)
                    W6OfferAcuteControl(w6PatrolBefore.FirstOrDefault(m => Minions.Contains(m)));
            }
            // v3.9 — 섀도우캣: 공격 이벤트(공격 특성)를 사용하고 나면 질량 형태를 뒤집는다.
            if (!GameEnded && card.Def != null && HasTrait(card, "Attack"))
            {
                // v3.15.16 — 공격 이벤트 해결 사실을 공용 해결 장부에 기록한다(RRG p.37).
                //   섀도우캣 질량 형태 뒤집기는 카드별 반응이라 그대로 둔다.
                ResolveLedger.Record(card, "attack", Cards.CardTrigger.Event);
                W6AfterAttackResolved();
            }
            // v3.12.1 — 공격 이벤트로도 초인적 힘(01028) · 야른비외른(06019)이 발동한다(개발자 재정).
            // 웨이브8 검수 — 황금마(45090)·금속 날개(45091)는 "공격한 뒤"라 공격 이벤트 뒤에도 반응 창이 열린다.
            //  공격한 적 목록을 Wave1BAfterHeroAttackEvent가 비우므로 그 전에 부른다.
            if (!GameEnded && card.Def != null && HasTrait(card, "Attack")) W83AfterAttackEvent();
            if (!GameEnded && card.Def != null && HasTrait(card, "Attack")) Wave1BAfterHeroAttackEvent(card);
            // 2026-12-15 의무 감사 — 티찰라의 그림자(51031)는 기본 능력만이 아니라
            // 공격/저지 이벤트로 공격·저지한 뒤에도 의심 카운터가 줄어든다.
            if (!GameEnded && card.Def != null && (HasTrait(card, "Attack") || HasTrait(card, "Thwart")))
                W95ObligationAfterAct(Active);
            // 구간32 P1 — "After you thwart"는 (thwart) 라벨 이벤트도 포함한다.
            if (!GameEnded && card.Def != null && HasTrait(card, "Thwart")) W6OfferSurpriseAfterThwart();
            // v3.14.3 — 09027 신체적 피로: '다음 이벤트'를 플레이했으니 이제 의무 카드를 버린다.
            if (!GameEnded) Wave1BAfterEventObligation();
            OfferMorphogenetics(card);
            // v3.16 — 사이미타(40029): 다른 [[사이오닉]] 카드를 플레이한 뒤 피해 2.
            if (!GameEnded) W71AfterPsionicCardPlayed(card);
        }

        /// <summary>
        /// v3.12.1 — 지금 해결 중인 이벤트 카드(공격 이벤트의 대상을 기록하기 위해).
        /// StrikeAndRetaliate 가 공격 특성 이벤트의 대상을 LastAttackEventTarget 에 적는다.
        /// </summary>
        public Card ResolvingEventCard;
        /// <summary>구간13 — 직전 StrikeAndRetaliate의 방지 후 피해량(초과 피해 계산용).
        /// 반환값은 남은 체력으로 잘린 실제 피해라 초과분을 알 수 없다. 보복 등
        /// 후속 피해가 LastDealDamagePostPrevention을 덮으므로 타격 시점에 따로 남긴다.</summary>
        public int LastStrikePostPreventionAmount;
        /// <summary>정리 3단계 항목12 — 직전 StrikeAndRetaliate에서 사이오닉 환영(41028)으로
        /// 공격 대상이 아군으로 바뀌었으면 그 아군, 아니면 null. 호출부가 원래 적을
        /// 공격한 것으로 기록하지 않게 한다(기본 공격 찔린 상처 기록 등).</summary>
        public Card LastStrikeRedirectedTo;
        /// <summary>큰 변경 3 — 기본 공격에서 사이오닉 환영(41028) 강제 난입을
        /// 선택 보정(묵직한 일격 등)보다 먼저 해결한 기록. StrikeAndRetaliateCore가
        /// 소비해 같은 사본을 다시 해결하지 않고, 교체된 아군 대상을 안다.</summary>
        private HashSet<Card> _illusionPreTried;
        private Card _illusionPreRedirectedTo;

        /// <summary>
        /// 큰 변경 3 — 기본 공격 개시 시 사이오닉 환영 강제 난입을 먼저 해결한다.
        /// 강제 난입은 선택 난입(기본 공격 보정)보다 먼저라, 대상이 아군으로
        /// 바뀔지를 알고 보정 사용 여부를 고를 수 있어야 한다. 종전에는
        /// StrikeAndRetaliate 안에서 해결돼 묵직한 일격 등이 이미 확정된 뒤였다.
        /// 대상이 바뀌면 target을 교체해 돌려준다.
        /// </summary>
        private Card PreResolvePsionicIllusionForBasicAttack(Card target)
        {
            _illusionPreTried = null;
            _illusionPreRedirectedTo = null;
            if (GameEnded || Identity == null || target == null || !Enemies.Contains(target))
                return target;
            if (!Identity.Attachments.Any(a => a.Def != null && a.Def.Code == "41028" && !IsTextBlanked(a)))
                return target;
            var tried = new HashSet<Card>();
            int amount = HeroAtk + AttackBoost;
            Card current = target;
            while (!GameEnded && Enemies.Contains(current) &&
                   Identity.Attachments.Any(a => a.Def != null && a.Def.Code == "41028" &&
                       !IsTextBlanked(a) && !tried.Contains(a)))
            {
                if (W73PsionicIllusionRedirect(ref current, ref amount, tried)) break;
            }
            _illusionPreTried = tried;
            if (!Enemies.Contains(current)) _illusionPreRedirectedTo = current;
            return current;
        }
        /// <summary>v3.12.1 — 직전 공격 이벤트가 공격한 적.</summary>
        public Card LastAttackEventTarget;
        /// <summary>
        /// 공격 이벤트가 공격한 적 전부(중복 없이, 공격한 순서).
        /// RRG Appendix IV FAQ(06019 야른비외른): 공격 이벤트가 여러 적에게 피해를 주면
        /// 각 적이 공격받은 것으로 쳐 적마다 발동할 수 있다. StrikeAndRetaliate가 공격
        /// 대상을, DealDamage가 실제로 피해를 입은 적을 여기에 기록한다.
        /// </summary>
        public readonly List<Card> LastAttackEventTargets = new List<Card>();

        internal void RecordAttackEventTarget(Card target)
        {
            if (target == null || target.Def == null) return;
            if (target.Def.Kind != CardType.Minion && target.Def.Kind != CardType.Villain) return;
            if (!LastAttackEventTargets.Contains(target)) LastAttackEventTargets.Add(target);
        }

        private void ResolveEvent(Card card, PaymentResult pay)
        {
            // v2.4 — '신체적 피로'(09030)의 추가 비용 해제는 **카드 효과보다 먼저**다(v2.0.0 동작).
            //   v2.1 에서 아래 디스패처를 이 줄 위에 두면서, 새 시스템이 처리하는(이관된) 이벤트 카드에서는
            //   페널티가 해제되지 않고 다음 이벤트까지 남는 회귀가 있었다. 순서를 v2.0.0 으로 되돌린다.
            if (EventCostPenalty > 0) { EventCostPenalty = 0; Say("신체적 피로: 추가 비용을 소모했습니다."); }
            // v2.1 — 새 카드 등록 시스템(정형 효과 · 핸들러)이 먼저 처리한다.
            // 등록되지 않은 카드는 지금까지처럼 아래 switch 가 처리한다(스트랭글러 공존).
            if (Cards.CardSystem.TryResolveEvent(this, card, pay)) return;
            if (ResolveWave2Event(card, pay)) return;
            if (ResolveWave1BEvent(card, pay)) return;
            // v2.4 — 코어 이벤트 카드(01053·01069·01070·01071)의 본문은 카드 핸들러
            //   (`Cards/Handlers/CorePlayerHandlers.cs`, 트리거 Event)로 옮겼다.
            //   등록되지 않은 카드만 아래 기본 문구로 넘어간다.
            switch (card.Def.Code)
            {
                default:
                    Say($"{card.Name}의 효과는 지금 시점에는 발동하지 않습니다.");
                    break;
            }
        }

        /// <summary>
        /// 와칸다 포에버! — 본문은 v2.1 3단계-①에서 카드 핸들러(`Cards/Handlers/CoreHeroHandlers.cs`)로 옮겼다.
        /// 이 메서드는 테스트·다른 코드가 쓰는 공개 진입점만 유지한다(동작 동일).
        /// </summary>
        public void ResolveWakandaForever()
        {
            int retaliate = 0;
            Card target = null;
            Cards.Handlers.BlackPantherSpecials.ResolveSequence(Cards.CardSystem.Runtime(this), ref retaliate, ref target);
            _wakandaRetaliate = retaliate;
            _wakandaTarget = target;
        }

        /// <summary>블랙 팬서 업그레이드 하나의 '특별' — 본문은 카드 핸들러로 이관(공개 진입점 유지).</summary>
        public void ResolveBlackPantherSpecial(Card upgrade, bool final)
        {
            int retaliate = _wakandaRetaliate;
            Card target = _wakandaTarget;
            Cards.Handlers.BlackPantherSpecials.ResolveSpecial(Cards.CardSystem.Runtime(this), upgrade, final, ref retaliate, ref target);
            _wakandaRetaliate = retaliate;
            _wakandaTarget = target;
        }

        /// <summary><paramref name="mandatory"/>면 취소 자체가 없다(2026-12-24 — 취소하면
        /// 호출처가 첫 음모를 대신 놓는 강제 선택용). UI 누수로 취소가 돌아오면 첫 후보.</summary>
        public Card PickSchemeList(string title, List<Card> schemes, bool mandatory = false)
        {
            if (schemes.Count == 0) return null;
            ChoicePrompt p = new ChoicePrompt
            {
                Title = title, Mode = ChoiceMode.TargetScheme,
                Cancelable = !mandatory, CancelLabel = mandatory ? null : "취소"
            };
            foreach (Card s in schemes)
                p.Add(s == MainScheme ? $"메인 음모 ({Threat}/{MainSchemeMax})" : $"{s.Name} ({s.Threat}/{SideSchemeBaseThreat(s)})", s);
            int i = Choose(p);
            if (!mandatory) AbortPlayIfCanceled(i);
            if (i < 0 || i >= p.Options.Count) return mandatory ? schemes[0] : null;
            return (Card)p.Options[i].Tag;
        }

        /// <summary>
        /// 캐릭터 선택 — 후보가 한 명뿐이어도 자동으로 고르지 않고 사용자가 직접 고르게 한다(v1.8.2).
        /// <paramref name="mandatory"/>면 반드시 하나를 골라야 하는 선택이다(의무 버리기 등 —
        /// 취소하면 호출처가 첫 후보를 대신 고르는 자리). 플레이/발동 트랜잭션 안에서는
        /// 취소가 전체 롤백이라 안전하므로 취소 버튼을 두고, 밖에서는 취소 버튼 자체를
        /// 없앤다 — '취소'라고 써 놓고 첫 후보가 버려지는 일이 없게 한다(2026-12-17).
        /// </summary>
        /// <param name="chooserIndex">구간11 재검수 C — 고르는 플레이어(0-based). 지정하면
        /// 프롬프트 PlayerIndex에 실어 UI가 그 플레이어 매트로 전환하게 한다
        /// (타이탄들의 충돌 동률처럼 Active와 고르는 사람이 다를 때).</param>
        public Card PickCharacter(string title, List<Card> candidates, bool mandatory = false, int chooserIndex = -1)
        {
            if (candidates == null || candidates.Count == 0) return null;
            ChoicePrompt p = new ChoicePrompt
            {
                Title = title,
                Mode = ChoiceMode.TargetCharacter,
                Cancelable = !mandatory || _playTxn != null,
                PlayerIndex = chooserIndex,
                PlayerLabel = chooserIndex >= 0 && chooserIndex < Players.Count ? Players[chooserIndex].Label : ""
            };
            foreach (Card c in candidates)
            {
                // 구간32 A5 — 손패 카드 등 체력이 없는 후보에 "HP 0/0"을 붙이지 않는다.
                string label = c.MaxHp > 0
                    ? (c == Identity ? $"{IdentityName} (HP {c.MaxHp - c.Damage}/{c.MaxHp})"
                                     : $"{c.Name} (HP {c.MaxHp - c.Damage}/{c.MaxHp})")
                    : c.Name;
                p.Add(label, c);
            }
            int i = Choose(p);
            AbortPlayIfCanceled(i);
            // 2026-12-24 — mandatory인데 취소가 돌아오면(UI 누수) 트랜잭션 밖에서는
            // 첫 후보를 골라 강제 효과가 건너뛰어지지 않게 한다.
            if (i < 0 || i >= p.Options.Count) return mandatory && _playTxn == null ? candidates[0] : null;
            return (Card)p.Options[i].Tag;
        }

        /// <summary>
        /// 강제 탐색 후보 선택(2026-12-24 사용자 결정) — 개시가 강제인 탐색은 후보가
        /// 있으면 반드시 골라야 하며 취소 자체가 없다. 플레이 트랜잭션 안에서도 취소
        /// 버튼을 두지 않는다(취소=탐색 실패로 건너뛰기 금지). 후보가 없으면 호출부가
        /// 탐색 실패로 넘어간다. UI 누수로 취소가 돌아오면 첫 후보를 고른다.
        /// </summary>
        public Card PickSearchCandidate(string title, List<Card> candidates)
        {
            if (candidates == null || candidates.Count == 0) return null;
            ChoicePrompt p = new ChoicePrompt
            {
                Title = title,
                Mode = ChoiceMode.TargetCharacter,
                Cancelable = false
            };
            foreach (Card c in candidates)
            {
                // 구간32 A5 — 손패 카드 등 체력이 없는 후보에 "HP 0/0"을 붙이지 않는다.
                string label = c.MaxHp > 0
                    ? (c == Identity ? $"{IdentityName} (HP {c.MaxHp - c.Damage}/{c.MaxHp})"
                                     : $"{c.Name} (HP {c.MaxHp - c.Damage}/{c.MaxHp})")
                    : c.Name;
                p.Add(label, c);
            }
            int i = Choose(p);
            if (i < 0 || i >= p.Options.Count) return candidates[0];
            return (Card)p.Options[i].Tag;
        }

        /// <summary>
        /// 지금 OnAllyEnter 중인 동료가 손패(또는 버린 더미)에서 '플레이'되어 들어왔는가.
        /// 코어 재검사 — 블랙 캣(01002)은 "After you <b>play</b> Black Cat"이라
        /// 메이크 더 콜(01071)처럼 '플레이 영역에 놓기'로는 발동하지 않는다.
        /// 다른 진입 효과("enters play")는 이 플래그를 보지 않는다.
        /// </summary>
        public bool AllyEnteringByPlay;

        /// <summary>
        /// 웨이브2 재검사 — 지금 OnAllyEnter 중인 동료가 <b>손에서</b> 플레이되어 들어왔는가.
        /// 스파이더걸(04040)·스파이더맨(04045)처럼 "After you play ~ <b>from your hand</b>"인
        /// 반응은 놓기(put into play)뿐 아니라 버린 더미에서 플레이한 경우에도 발동하지 않는다.
        /// </summary>
        public bool AllyEnteringFromHand;

        /// <summary>
        /// 구간22 재검수 E8 — 지금 플레이되어 들어오는 동료를 <b>플레이한</b> 플레이어.
        /// 다른 플레이어의 조종으로 낸 경우 조종자(Active)와 다르다. 노웨어(22021)는
        /// "그 플레이어"가 뽑으므로 조종자가 아니라 이 값을 본다. 중첩 플레이에서는
        /// 이전 값을 복원한다(바깥 반응이 사라지지 않게).
        /// </summary>
        public PlayerState AllyEnteringPlayedBy;

        /// <summary>동료가 플레이에 들어올 때의 반응.</summary>
        public void OnAllyEnter(Card ally)
        {
            // v3.8 — 인쇄 '강인함' 동료(01076 루크 케이지 · 04020 워 머신 · 21193 볼스태그 · 25013 토르)는
            //  강인함 상태 카드를 가진 채로 들어온다(21011·21032·21059 는 핸들러가 함께 알린다).
            if (ally != null && ally.Def != null && ally.Def.ToughOnEntry) ally.Status |= Status.Tough;
            W66SciFiAllyEnter(ally);   // v3.15 모조 러너(SF — 동료도 강인함, 구간6 일반 시나리오 포함)
            // 웨이브6 검수 C — 농구장(32128b): 각 동료는 강인함을 얻는다(등장 시 강인함 상태 카드).
            if (ally != null && IsMansionScenario && MainScheme != null && MainScheme.Def.Code == "32128b" && !IsTextBlanked(MainScheme) && !ally.Tough)
                AddStatus(ally, Status.Tough, "강인함");
            // 큰 변경 2 — 미끄러운 지면(54036) 강제 반응은 공개 중 연기 큐로.
            DeferOtherAllyEnterReaction("미끄러운 지면", ally, true, () => W98OnAllyEntered(ally));
            // 2026-12-18 — 진입한 동료 자신의 능력은 그 동료가 출처다. 메이크 더 콜 등
            // 바깥 효과 안에서 들어와도 반응 창이 바깥 카드로 표시되지 않게 범위를 연다.
            // (다른 카드가 동료 등장에 반응하는 아래 호출들은 범위 밖이라 각자 출처를 쓴다.)
            bool handled;
            using (EffectScope(ally)) handled = Cards.CardSystem.TryAllyEnter(this, ally);
            // v2.1 — 새 카드 등록 시스템이 먼저 처리한다(등록된 동료만).
            // 구간22 재검수 E8 — 노웨어는 조종자(Active)가 아니라 플레이한 플레이어가 뽑는다.
            PlayerState playedBy = AllyEnteringPlayedBy ?? Active;
            // 큰 변경 2 — 다른 카드 진입 반응(노웨어·스파이더우먼·유토피아·
            // 데인저 룸)은 공개 중 연기 큐로 미룬다. 진입 상태(W102·W104
            // 소진 상태로 들어옴, W111 안내)는 즉시 적용한다.
            if (handled) { DeferOtherAllyEnterReaction("노웨어", ally, false, () => Wave4BOnAllyPlayedFor(playedBy, ally)); DeferOtherAllyEnterReaction("스파이더우먼", ally, false, () => W96OnAllyEntered(ally)); W102OnAllyEntered(ally); W104OnAllyEntered(ally); W111OnAllyEntered(ally); DeferOtherAllyEnterReaction("유토피아·데인저 룸", ally, false, () => W63AfterXMenAllyEnter(ally)); if (!AllyEnteringByPlay) W72AfterCardEntersPlay(ally, ControllerOf(ally) ?? Active); W113AfterCharacterEntersPlay(ally); return; }   // 구간33 E4 — 유토피아·데인저 룸 공용 훅 · 구간62 E10 빨래널기
            DeferOtherAllyEnterReaction("노웨어", ally, false, () => Wave4BOnAllyPlayedFor(playedBy, ally));   // v3.15.12 노웨어(22021) — 가디언 동료를 플레이한 뒤
            DeferOtherAllyEnterReaction("스파이더우먼", ally, false, () => W96OnAllyEntered(ally));   // Wave 9 — 스파이더우먼(52033)
            W102OnAllyEntered(ally);  // Wave 10 — 돌이킬 수 없다(56124b) 소진 상태로 등장
            W104OnAllyEntered(ally);  // Wave 10 — 월권 폭로(57045b) 소진 상태로 등장
            W111OnAllyEntered(ally);  // Wave 11 — 클록/대거 상호 작용 안내
            using (EffectScope(ally))
            {
                OnWave1BAllyEnter(ally);
                OnWave2AllyEnter(ally);
            }
            DeferOtherAllyEnterReaction("유토피아·데인저 룸", ally, false, () => W63AfterXMenAllyEnter(ally));   // 구간33 E4 — 손패 플레이·효과로 놓기 모두 유토피아·데인저 룸 반응
            if (!AllyEnteringByPlay) W72AfterCardEntersPlay(ally, ControllerOf(ally) ?? Active);   // 구간40 A1
            // 구간62 E10 — 빨래널기(60136b): 손에서 플레이뿐 아니라 카드 효과로
            // 들어온 동료(가게 주인 60139 등)도 여기서 한 번만 발동한다.
            W113AfterCharacterEntersPlay(ally);
            // v2.4 — 코어 동료 등장 효과(01084 닉 퓨리)는 카드 핸들러(AllyEnter)로 옮겼다.
        }

        // ────────────────────────────────────────── 빌런 장착물 해제(히어로 행동)

        /// <summary>히어로 행동으로 버릴 수 있는 빌런 장착 카드인가.</summary>
        public bool IsRemovableAttachment(Card c)
        {
            if (c == null || c.Def.Kind != CardType.Attachment) return false;
            if (c.Host == null) return false;
            // v2.4 — 카드별 목록은 표(Cards/CardLookupTables.cs)에 모았다.
            return Cards.CardLookup.IsRemovableAttachment(c.Def.Code);
        }

        /// <summary>
        /// 구간16 P5 — "아무 플레이어나 이렇게 할 수 있습니다" 장착물(복종의 물약 16123·독 16125).
        /// 붙은 플레이어가 아닌 다른 플레이어도 자기 턴에 자기 자원·피해로 해제할 수 있다.
        /// ActivateAttachment는 활성 플레이어(해제하는 쪽) 형태·결제·피해를 기준으로 처리한다.
        /// </summary>
        public bool IsAnyPlayerRemovableAttachment(Card c)
        {
            return c != null && c.Def != null && (c.Def.Code == "16123" || c.Def.Code == "16125" || c.Def.Code == "40092")   // 구간38 E14 — 억제 목걸이도 "아무 플레이어나"
                && IsRemovableAttachment(c);
        }

        public string AttachmentRequirement(Card c)
        {
            if (c == null) return "";
            // v2.4 — 카드별 문구는 표(Cards/CardLookupTables.cs)에 모았다.
            string text = Cards.CardLookup.ReleaseRequirementTextOf(c.Def.Code);
            return text ?? "에너지·정신·육체 자원 각 1개";
        }

        /// <summary>강화 상아 뿔·음파 변환기·고체 음파 몸체를 자원을 지불해 버린다.</summary>
        public void ActivateAttachment(Card c)
        {
            if (!RequirePlayerPhase()) return;
            if (c == null || !IsRemovableAttachment(c)) return;
            // 구간9 근사 — 장착물 히어로 행동은 인쇄 본문이라 무효면 쓸 수 없다
            // (인질·무기·레커의 명령 등 크루 장착물 포함).
            if (IsTextBlanked(c)) { Say($"{c.Name}: 본문이 무효라 히어로 행동을 사용할 수 없습니다."); Ui.Sound(SoundKind.Deny); return; }
            if (Wave4BBlocksAttachmentDiscard(c)) return;   // 25030 강력한 마법
            // 웨이브7 검수 B — 분노로 벼려진(40082): 캐릭터 소진 + 자원 X('패주' 아래 빌런 수) → 버리기.
            // 전에는 해제 목록에 없어 버릴 방법이 없었다.
            if (c.Def.Code == "40082")
            {
                if (Form != Form.Hero) { Say("분노로 벼려진을 버리려면 히어로 형태여야 합니다."); Ui.Sound(SoundKind.Deny); return; }
                Card own82 = W72PickOwnCharacter("분노로 벼려진");
                if (own82 == null || own82.Exhausted) { Say("분노로 벼려진: 소진할 캐릭터가 없습니다."); Ui.Sound(SoundKind.Deny); return; }
                int x82 = W72VillainsUnderRouted;
                if (!W72SpendAnyResources(x82, "분노로 벼려진")) { Ui.Sound(SoundKind.Deny); return; }
                own82.Exhausted = true;
                if (c.Host != null) c.Host.Attachments.Remove(c);
                c.Host = null;
                ResetCard(c);
                ToEncounterDiscard(c);
                Say($"분노로 벼려진: {Josa.QEul(own82.Name)} 소진하고 자원 {x82}개를 내 이 카드를 버립니다.");
                Ui.Refresh();
                return;
            }
            // 웨이브7 검수 B — 억제 목걸이(40092): 행동(형태 무관·아무 플레이어) 캐릭터 소진 또는 피해 3 → 버리기.
            if (c.Def.Code == "40092")
            {
                var ask92 = new ChoicePrompt { Title = "억제 목걸이", Message = "고르세요.", Cancelable = true };
                ask92.Add("내 캐릭터 1명을 소진한다");
                ask92.Add("피해 3점을 받는다");
                int idx92 = Choose(ask92);
                if (idx92 == 0)
                {
                    Card own92 = W72PickOwnCharacter("억제 목걸이");
                    if (own92 == null || own92.Exhausted) { Say("억제 목걸이: 소진할 캐릭터가 없습니다."); Ui.Sound(SoundKind.Deny); return; }
                    own92.Exhausted = true;
                }
                else if (idx92 == 1) DealDamage(Identity, 3, false, "억제 목걸이");
                else return;
                if (c.Host != null) c.Host.Attachments.Remove(c);
                c.Host = null;
                ResetCard(c);
                ToEncounterDiscard(c);
                Say("억제 목걸이를 버립니다.");
                Ui.Refresh();
                return;
            }
            // 웨이브7 검수 B — 중화기(40090): 같은 종류 자원 2개(전에는 에너지 2개로 고정).
            // 구간38 A3 — 히어로 반응이라 장착된 적을 공격한 직후 창에서만 버릴 수 있다.
            if (c.Def.Code == "40090")
            {
                if (!W72HeavyArmamentResponseOpen)
                {
                    Say("중화기: 장착된 적을 공격한 뒤에만 버릴 수 있습니다.");
                    Ui.Sound(SoundKind.Deny);
                    return;
                }
                if (Form != Form.Hero) { Say("중화기를 버리려면 히어로 형태여야 합니다."); Ui.Sound(SoundKind.Deny); return; }
                if (!W72SpendSameResources(2, out string kind90, "중화기")) { Ui.Sound(SoundKind.Deny); return; }
                if (c.Host != null) c.Host.Attachments.Remove(c);
                c.Host = null;
                ResetCard(c);
                ToEncounterDiscard(c);
                Say("중화기를 버립니다.");
                Ui.Refresh();
                return;
            }
            // 웨이브7 검수 B — 티타늄 외골격(40091): 아무 자원 3개 또는 혼란/기절 상태 제거.
            // (전에는 emp 혼합이라 에너지·정신·육체를 각 1개씩 내야 했다.)
            if (c.Def.Code == "40091")
            {
                if (Form != Form.Hero) { Say("티타늄 외골격을 버리려면 히어로 형태여야 합니다."); Ui.Sound(SoundKind.Deny); return; }
                // 구간38 P2 — 침착으로 상태 카드 1장만 있는 경우도 제거 대상이다.
                bool hasStatus91 = c.Host != null && (c.Host.StunCards > 0 || c.Host.ConfuseCards > 0 ||
                                                      c.Host.Stunned || c.Host.Confused);
                var ask91 = new ChoicePrompt { Title = "티타늄 외골격", Message = "고르세요.", Cancelable = true };
                ask91.Add("아무 자원 3개를 내고 버린다");
                if (hasStatus91) ask91.Add("장착된 적의 혼란/기절 상태를 제거하고 버린다");
                int idx91 = Choose(ask91);
                if (idx91 < 0) return;
                if (idx91 == 1 && hasStatus91)
                {
                    // 구간38 P2 — "상태 카드 1장"만 제거한다. 침착 2장이면 1장이 남아 기절/혼란이 풀린다.
                    bool removeStun = c.Host.StunCards > 0 || c.Host.Stunned;
                    if (removeStun && (c.Host.ConfuseCards > 0 || c.Host.Confused))
                    {
                        var askKind = new ChoicePrompt { Title = "티타늄 외골격", Message = "제거할 상태 카드를 고르세요.", Cancelable = false };
                        askKind.Add("기절 상태 카드 1장");
                        askKind.Add("혼란 상태 카드 1장");
                        removeStun = Choose(askKind) == 0;
                    }
                    // Status setter가 플래그를 내릴 때 장수도 0으로 정리하므로 남은 장수를 뒤에 되돌린다.
                    if (removeStun)
                    {
                        int remain = Math.Max(0, c.Host.StunCards - 1);
                        c.Host.Status &= ~Status.Stunned;   // 침착: 1장만 남으면 기절 아님
                        c.Host.StunCards = remain;
                    }
                    else
                    {
                        int remain = Math.Max(0, c.Host.ConfuseCards - 1);
                        c.Host.Status &= ~Status.Confused;
                        c.Host.ConfuseCards = remain;
                    }
                }
                else
                {
                    if (!W72SpendAnyResources(3, "티타늄 외골격")) { Ui.Sound(SoundKind.Deny); return; }
                }
                if (c.Host != null) c.Host.Attachments.Remove(c);
                c.Host = null;
                ResetCard(c);
                ToEncounterDiscard(c);
                Say("티타늄 외골격을 버립니다.");
                Ui.Refresh();
                return;
            }
            // v3.16.1 — 저거너트의 투구(40122a): 같은 종류 자원 3개 → 모멘텀 카운터를 모두 제거하고 뒤집는다.
            if (c.Def.Code == "40122a")
            {
                if (Form != Form.Hero) { Say("저거너트의 투구를 벗기려면 히어로 형태여야 합니다."); Ui.Sound(SoundKind.Deny); return; }
                var askH = new ChoicePrompt { Title = "저거너트의 투구", Message = "같은 종류의 자원 3개를 내고 투구를 벗길까요?", PreviewCode = "40122a", CancelLabel = "취소" };
                askH.Add("벗긴다 — 모멘텀 카운터를 모두 제거하고 뒤집는다");
                if (Choose(askH) != 0) return;
                if (!W72SpendSameResources(3, out string kindH, "저거너트의 투구")) return;
                if (Villain != null) { Villain.Counters = 0; Say("저거너트의 투구: 모멘텀 카운터를 모두 제거합니다."); }
                W72FlipHelmet(true);
                Ui.Refresh();
                return;
            }
            // v3.16.1 — 한계까지 몰린(40083): 장착된 빌런이 공격 → 버린다.
            if (c.Def.Code == "40083")
            {
                if (Form != Form.Hero) { Say("한계까지 몰린을 버리려면 히어로 형태여야 합니다."); Ui.Sound(SoundKind.Deny); return; }
                // 웨이브7 검수 B — "공격하게 합니다 → 이 카드를 버립니다"라 공격 뒤에 버린다
                // (전에는 먼저 버려 공격력 +1이 사라졌다).
                Card hostL = c.Host;
                if (hostL == Villain) VillainAttacks("한계까지 몰린");
                else if (hostL != null) MinionAttack(hostL, false, false, 0, true);
                if (hostL != null && hostL.Attachments.Contains(c))
                {
                    hostL.Attachments.Remove(c);
                    c.Host = null;
                    ResetCard(c);
                    ToEncounterDiscard(c);
                }
                Ui.Refresh();
                return;
            }
            // 웨이브6 검수 B — 제거 대상 지정(32107): 행동(형태 무관), 붙은 플레이어만 아이덴티티 소진 → 버리기.
            if (c.Def.Code == "32107")
            {
                if (c.Host != Identity) { Say("제거 대상 지정은 붙은 플레이어만 버릴 수 있습니다."); Ui.Sound(SoundKind.Deny); return; }
                if (Identity == null || Identity.Exhausted) { Say("제거 대상 지정을 버리려면 아이덴티티가 소진되어 있지 않아야 합니다."); Ui.Sound(SoundKind.Deny); return; }
                Identity.Exhausted = true;
                c.Host.Attachments.Remove(c);
                c.Host = null;
                ResetCard(c);
                ToEncounterDiscard(c);
                Say("제거 대상 지정: 아이덴티티를 소진하고 이 카드를 버립니다.");
                Ui.Refresh();
                return;
            }
            // 유혹(25032)은 붙은 플레이어의 일상 행동으로만 버릴 수 있다.
            if ((c.Def.Code == "25032" || c.Def.Code == "21179" || c.Def.Code == "55015") && c.Host != Identity)
            {
                Say("유혹은 붙은 플레이어만 버릴 수 있습니다.");
                Ui.Sound(SoundKind.Deny);
                return;
            }
            // v3.0 — 일상 행동으로 버리는 장착물(동력 흡수·얼어붙음·유혹)
            bool alterAction = c.Def.Code == "21029" || c.Def.Code == "21158" || c.Def.Code == "21179" ||
                               c.Def.Code == "25032" || c.Def.Code == "55015";   // v3.11 유혹 · Wave 9
            if (alterAction ? Form != Form.AlterEgo : Form != Form.Hero)
            {
                Say(alterAction
                    ? $"{Josa.Eul(c.Name)} 버리려면 일상 형태여야 합니다."
                    : $"{Josa.Eul(c.Name)} 버리려면 히어로 형태여야 합니다.");
                Ui.Sound(SoundKind.Deny);
                return;
            }
            // 렉킹 크루 인질: 붙은 부가 음모의 빌런이 공격한 뒤 이 카드를 버린다.
            if (c.Def.Code == "07005" || c.Def.Code == "07021" || c.Def.Code == "07036" || c.Def.Code == "07050")
            {
                int idx = CrewSchemes.IndexOf(c.Host);
                if (idx < 0) { Say("인질: 붙은 부가 음모를 찾을 수 없습니다."); Ui.Sound(SoundKind.Deny); return; }
                CrewAttackFrom(idx, "인질");
                if (c.Host != null) c.Host.Attachments.Remove(c);
                c.Host = null;
                ResetCard(c);
                ToEncounterDiscard(c);
                Say("인질: 공격을 받고 이 카드를 버립니다.");
                Ui.Refresh();
                return;
            }
            // 렉킹 크루 무기: 히어로 소진 + 손에서 무작위 1장 버리기 → 이 카드를 버린다.
            if (c.Def.Code == "07006" || c.Def.Code == "07020" || c.Def.Code == "07049")
            {
                if (Identity == null || Identity.Exhausted) { Say($"{Josa.Eul(c.Name)} 버리려면 히어로가 소진되어 있지 않아야 합니다."); Ui.Sound(SoundKind.Deny); return; }
                if (Hand.Count == 0) { Say($"{c.Name}: 손에 버릴 카드가 없습니다."); Ui.Sound(SoundKind.Deny); return; }
                Identity.Exhausted = true;
                Card drop = Hand[Rng.Next(Hand.Count)];
                DiscardFromHand(drop);
                if (c.Host != null) c.Host.Attachments.Remove(c);
                c.Host = null;
                ResetCard(c);
                ToEncounterDiscard(c);
                Say($"{c.Name}: 히어로를 소진하고 {Josa.QEul(drop.Name)} 버려 이 카드를 버립니다.");
                Ui.Refresh();
                return;
            }
            // v3.0 — 무기를 버리려면 피해 1점을 받는다(프록시마의 창·코버스의 글레이브).
            // v3.5 — 원작 대조: 자원을 지불하지 못하면 해제 자체가 불가능하므로, 결제를 먼저 받고
            //   결제가 성사된 뒤에 피해 1점을 받는다(예전에는 피해를 먼저 받고 취소할 수 있었다).
            bool weaponRelease = c.Def.Code == "21103" || c.Def.Code == "21104";
            // v2.8 — 유니버설 웨폰(16109): 피해 2 + 뒷면 조우 1장 → 조우 덱에 섞는다.
            if (c.Def.Code == "16109")
            {
                DealDamage(Identity, 2, false, "유니버설 웨폰");
                Wave3GiveFacedownEncounter(Active, "유니버설 웨폰");
                Card hostW = c.Host;
                if (hostW != null) hostW.Attachments.Remove(c);
                c.Host = null;
                ResetCard(c);
                c.Zone = Zone.EncounterDeck;
                EncounterDeck.Add(c);
                Shuffle(EncounterDeck);
                Say("유니버설 웨폰: 피해 2와 뒷면 조우 1장을 받고, 이 카드를 조우 덱에 섞습니다.");
                Ui.Refresh();
                return;
            }
            // v3.11 — 치명적인 무기(22030): 업그레이드 1장을 버리고 이 카드를 버린다(자원 없음).
            if (c.Def.Code == "22030")
            {
                if (IsTextBlanked(c)) { Say("치명적인 무기: 본문이 무효라 행동을 사용할 수 없습니다."); Ui.Sound(SoundKind.Deny); return; }
                var ups = HoodControlledCards(CardType.Upgrade).Where(x => !x.Def.Permanent).ToList(); // 구간22 E11 — 장착 업그레이드 포함, 영속 제외
                if (ups.Count == 0) { Say("치명적인 무기: 버릴 업그레이드가 없습니다."); Ui.Sound(SoundKind.Deny); return; }
                // 구간22 재검수 E11 — 해제 행동은 선택이라 취소하면 아무것도 버리지 않는다.
                //   강제 반응(22028 가모라)은 V311DiscardOwnUpgrade의 강제 선택을 그대로 쓴다.
                Card up = PickCharacter("치명적인 무기 — 버릴 업그레이드", ups);
                if (up == null) { Say("치명적인 무기: 해제를 취소합니다."); Ui.Refresh(); return; }
                DiscardFromPlay(up, "치명적인 무기");
                Card hostC = c.Host;
                if (hostC != null) hostC.Attachments.Remove(c);
                c.Host = null;
                ResetCard(c);
                ToEncounterDiscard(c);
                Say($"치명적인 무기: 업그레이드 {Josa.QEul(up.Name)} 버리고 이 장착을 버립니다.");
                Ui.Refresh();
                return;
            }
            // v3.11 — 히어로 소진이 비용인 장착물(태스크마스터의 검·크로스파이어의 소총).
            // v3.15.5 — 코어 울트론·클로 장착물 세 장도 원문이 "Exhaust your hero and spend …" 다.
            //   (01141 프로그램 송신기 · 01152 비브라늄 아머 · 01153 총경 파동포)
            bool exhaustHeroCost = c.Def.Code == "40152" || c.Def.Code == "40153" ||   // 웨이브7 검수 C 공중 폭격·손이 닿지 않는
                                   c.Def.Code == "04102" || c.Def.Code == "04103" || c.Def.Code == "04029" ||
                                   c.Def.Code == "01141" || c.Def.Code == "01152" || c.Def.Code == "01153";
            if (exhaustHeroCost && Identity != null && Identity.Exhausted)
            {
                Say($"{Josa.Eul(c.Name)} 버리려면 히어로가 소진되어 있지 않아야 합니다.");
                Ui.Sound(SoundKind.Deny);
                return;
            }
            // v1.8.5 — 조건을 혼합 문자열 하나로 통일한다.
            // (예전에는 육체 2개 카드에 "emp"가 들어가 화면에 '자원 0/3'으로 보이고 1/3에서 안 올라갔다.)
            // v2.4 — 카드별 비용은 표(Cards/CardLookupTables.cs)에 모았다(표에 없으면 예전 기본값 emp).
            string need = Cards.CardLookup.ReleaseCostMixOf(c.Def.Code);
            // 크로스파이어의 소총(04029)은 '만능 자원 1개' — 아무 자원 1개면 된다.
            bool wildOne = c.Def.Code == "04029";
            // v3.15.11 — 은하계 유물·크리 전투 갑옷의 해제 비용
            bool anyTwo = c.Def.Code == "16124";      // 비욘더의 블레이저 — 같은 종류 자원 2 + 메인 음모 위협 2 (실물 원문, 데이터 본문에는 '같은 종류' 누락)
            bool sameThree = c.Def.Code == "16131";   // 크리 전투 갑옷 — 같은 종류 자원 3
            bool takeOne = c.Def.Code == "16123";     // 복종의 물약 — 피해 1 + 정신 2
            bool freeMix = wildOne || anyTwo || sameThree;
            var req = new PaymentRequest
            {
                Title = c.Name + " 해제",
                Message = "",
                Card = c.Def,
                Cost = sameThree ? 3 : anyTwo ? 2 : wildOne ? 1 : need.Length,
                RequireMix = freeMix ? "" : need,
                CancelLabel = "취소"
            };
            req.Options.AddRange(BuildPaymentOptions(null));
            PaymentResult pay = Pay(req);
            if (pay == null || pay.Cancelled) { Say("해제 취소"); return; }
            if (!PaymentMeets(req, pay))
            {
                Say($"{Josa.Eul(c.Name)} 버릴 자원이 부족합니다. ({AttachmentRequirement(c)})");
                Ui.Sound(SoundKind.Bad);
                return;
            }
            // v3.15.11 — 크리 전투 갑옷: 같은 종류 자원 3개인지 확인한다(만능은 어느 종류로도 센다).
            // 웨이브3 GMW 재검사 — 비욘더의 블레이저도 실물 원문은 같은 종류 자원 2개다.
            if (sameThree || anyTwo)
            {
                var kinds = new HashSet<string>();
                foreach (ResourceOption po in pay.Used)
                    if (po.Type != "wild") kinds.Add(po.Type);
                if (kinds.Count > 1)
                {
                    Say(sameThree ? "크리 전투 갑옷: 같은 종류의 자원 3개를 내야 합니다."
                                  : "비욘더의 블레이저: 같은 종류의 자원 2개를 내야 합니다.");
                    Ui.Sound(SoundKind.Bad);
                    return;
                }
            }
            ApplyPayment(pay, pay.Total);
            // v3.15.11 — 비욘더의 블레이저: 자원을 낸 뒤 메인 음모에 위협 2.
            if (anyTwo) PlaceThreat(MainScheme, 2, c.Name);
            // v3.15.11 — 복종의 물약: 자원을 낸 뒤 피해 1.
            // 구간16 P5 — 피해는 붙은 플레이어가 아니라 해제하는(활성) 플레이어가 받는다.
            if (takeOne)
            {
                Say($"{c.Name}: 피해 1점을 받습니다.");
                DealDamage(Identity, 1, false, c.Name);
                // 구간16 재검수 — 비용을 냈으면 그 피해로 게임이 끝나도 버리기까지 해결한다.
            }
            if (exhaustHeroCost && Identity != null)
            {
                Identity.Exhausted = true;
                Say($"{c.Name}: 히어로를 소진합니다.");
            }
            if (weaponRelease)
            {
                Say($"{c.Name}: 피해 1점을 받습니다.");
                DealDamage(Identity, 1, false, c.Name);
                // 웨이브4 재검사 — 비용(자원·피해)을 냈으면 그 피해로 쓰러져도
                //   장착물을 버리는 것까지 해결한다.
            }
            // 웨이브7 검수 C — 불침(40156): 육체 2개를 내면 빌런에게 강인함을 주고 버린다.
            if (c.Def.Code == "40156" && c.Host != null) W72Tough(c.Host, c.Name);
            Card host = c.Host;
            if (host != null) host.Attachments.Remove(c);
            c.Host = null;
            ResetCard(c);
            if (c.Def.Code == "04084")   // 족쇄 — 조우 덱에 섞는다
            {
                c.Zone = Zone.EncounterDeck;
                EncounterDeck.Add(c);
                Shuffle(EncounterDeck);
                Say("족쇄: 자원을 지불해 조우 덱에 섞어 넣었습니다.");
                Ui.Animate(AnimKind.Banner, null, "족쇄 해제!");
                Ui.Sound(SoundKind.Thwart);
                Ui.Refresh();
                return;
            }
            // 빌런 장착 카드는 조우 버린 더미로 — 플레이어 덱으로 섞이지 않게 한다(v1.8.3).
            ToEncounterDiscard(c);
            W6OnHpAttachmentDiscarded(c, host);   // 웨이브6 검수 B — 32096 최대 체력 +8 되돌리기
            // 강화 드론(01142) 해제 — 드론 +1/+1 보정을 즉시 되돌린다.
            if (c.Def.Code == "01142") RefreshDroneStats();
            Say($"{Josa.Eul(c.Name)} 자원을 지불해 버렸습니다.");
            Ui.Animate(AnimKind.Destroy, null, c.Def.Code);
            Ui.Animate(AnimKind.Banner, null, c.Name + " 해제!");
            Ui.Sound(SoundKind.Thwart);
            Ui.Refresh();
        }

        /// <summary>
        /// v3.15.15 — 요구(Requirement) 자원 (RRG p.37: "A card with the requirement keyword cannot be
        /// played unless each resource of the specified type is spent while paying for that card's cost.").
        /// cards.json 의 요구 텍스트에서 확인한 9장만 매핑한다. 빈 문자열이면 요구가 없는 카드다.
        /// MtsPayAndDiscardPay(거미줄 결박 27006의 난입 경로)에서도 재사용하려고 public static 으로 둔다.
        /// · 27006 거미줄 결박 [mental] · 27016 나를 죽이지 못하는 것 [physical]
        /// · 27049 스파이더맨 [energy] [mental] [physical] · 28013 무관용 [physical]
        /// · 28017 연마된 기술 [mental] [mental] · 29017 전력투구 [energy] · 29018 밀고 나가기 [mental]
        /// · 29020 연구 개발 시설 [mental] [mental] · 30014 균형 맞추기 [energy]
        /// </summary>
        public static string RequirementMixOf(string code)
        {
            switch (code)
            {
                case "27006": return "m";
                case "27016": return "p";
                case "27049": return "emp";
                case "28013": return "p";
                case "28017": return "mm";
                case "29017": return "e";
                case "29018": return "m";
                case "29020": return "mm";
                case "30014": return "e";
                case "40052": return "e";   // 웨이브7 검수 — 균형 맞추기 요구 [energy]
                case "52019": return "p";   // Wave 9 — 싸울 준비 완료 요구 [physical]
                case "52022": return "emp"; // Wave 9 — 스파이더맨 요구 [energy][mental][physical]
                case "52034": return "m";   // Wave 9 — 재빠른 한마디 요구 [mental]
                default: return "";
            }
        }

        /// <summary>지불 결과가 자원 조건(육체 3개 / 에너지·정신·육체 각 1개)을 만족하는가.</summary>
        public static bool PaymentMeets(PaymentRequest req, PaymentResult pay)
        {
            if (req == null || pay == null) return false;
            // 구간48 A1 — 조직 지원 소진은 본체 동반·최대 3장 제한을 지켜야 한다.
            if (!W91OrgSelectionValid(pay.Used)) return false;
            if (req.RequirePhysical)
            {
                int p = 0;
                foreach (ResourceOption o in pay.Used)
                    if (o.Type == "physical" || o.Type == "wild") p += o.Value;
                return p >= req.PhysicalNeeded;
            }
            if (!string.IsNullOrEmpty(req.RequireMix))
            {
                // 구간62 E6·E7 — 종류 무관('a')·만능('w') 칸까지 공용 판정으로
                // 본다. 예전 판정은 'a' 칸을 검사하지 않아 빈 결제도 통과했고,
                // 만능 1개를 e·m·p 칸에 중복으로 셌다.
                return PaymentRules.Satisfied(req.RequireMix, pay.Used);
            }
            if (req.RequireEnergy) return pay.HasType("energy");
            return pay.Total >= req.Cost;
        }

        // ────────────────────────────────────────── 기본 행동

        public void HeroBasicAttack()
        {
            LogAction("hero-attack", Identity);
            if (!RequirePlayerPhase()) return;
            if (Form != Form.Hero) { Say("일상 형태에서는 공격할 수 없습니다."); Ui.Sound(SoundKind.Deny); return; }
            if (VisionCannotAttack) { Say("비실체: 비전은 공격할 수 없습니다."); Ui.Sound(SoundKind.Deny); return; }
            if (W105CannotAttack()) { Say("평화주의: 원더맨은 공격할 수 없습니다."); Ui.Sound(SoundKind.Deny); return; }   // Wave 10 — 평화주의(58025)
            if (W6CannotAttack) { Say("영구 위상 상태: 섀도우캣은 공격할 수 없습니다."); Ui.Sound(SoundKind.Deny); return; }
            if (W63CannotAttack) { Say("잃어버린 바이저: 사이클롭스는 공격할 수 없습니다."); Ui.Sound(SoundKind.Deny); return; }
            if (W6IdentityActionBlocked("공격")) return;
            // v3.11 — 유혹(25032): 장착된 동안 기본 공격을 할 수 없다.
            // 웨이브4 재검사 D — 인챈트리스 유혹(21179)도 같은 문구다.
            if (Identity.Attachments.Any(a => a.Def != null && (a.Def.Code == "25032" || a.Def.Code == "21179" || a.Def.Code == "55015") && !IsTextBlanked(a)))
            {
                Say("유혹: 기본 공격을 할 수 없습니다.");
                Ui.Sound(SoundKind.Deny);
                return;
            }
            if (Identity.Exhausted) { Say($"{Josa.Iga(HeroName)} 이미 소진되었습니다."); Ui.Sound(SoundKind.Deny); return; }
            // 구간13 근사 — 자이언트 와스프 분할 공격은 대상을 한 번만 묻는다(분할 창에서).
            if (IsThreeForm && IsGiant && TinyHeroDef != null && TinyHeroDef.Code == "13001a" && !IsTextBlanked(Identity))
            {
                HeroAttackTarget(null);
                return;
            }
            Card target = PickEnemy("공격 대상");
            if (target == null) return;
            HeroAttackTarget(target);
        }

        /// <summary>히어로가 보드에서 고른 적을 공격한다(버튼 없이 직접 조작).</summary>
        public void HeroAttackTarget(Card target)
        {
            if (!RequirePlayerPhase()) return;
            if (Form != Form.Hero) { Say("일상 형태에서는 공격할 수 없습니다."); Ui.Sound(SoundKind.Deny); return; }
            if (Identity.Exhausted) { Say($"{Josa.Iga(HeroName)} 이미 소진되었습니다."); Ui.Sound(SoundKind.Deny); return; }
            // 구간13 근사 — 자이언트 와스프 분할 공격은 대상 없이 들어와 분할 창에서 한 번만 묻는다.
            bool dividedEntry = target == null && IsThreeForm && IsGiant && TinyHeroDef != null && TinyHeroDef.Code == "13001a" && !IsTextBlanked(Identity);
            if (!dividedEntry && (target == null || !Enemies.Contains(target))) return;
            // 구간11 재검수 C — 보드에서 다른 시간대 하수인을 직접 골라도 공격할 수 없다.
            if (target != null && !KangCardInActiveZone(target))
            { Say("다른 시간대의 적은 공격할 수 없습니다."); Ui.Sound(SoundKind.Deny); return; }
            if (VisionCannotAttack) { Say("비실체: 비전은 공격할 수 없습니다."); Ui.Sound(SoundKind.Deny); return; }
            if (W105CannotAttack()) { Say("평화주의: 원더맨은 공격할 수 없습니다."); Ui.Sound(SoundKind.Deny); return; }   // Wave 10 — 평화주의(58025)
            if (target != null && W115CannotBeAttacked(target)) { Say("독기 어린 속삭임: [[서펜트 소사이어티]] 하수인은 공격받을 수 없습니다."); Ui.Sound(SoundKind.Deny); return; }   // Wave 11 구간 E
            if (W113CannotThwartOrAttack()) { Say("투옥됨: 저지하거나 공격할 수 없습니다."); Ui.Sound(SoundKind.Deny); return; }   // Wave 11 구간 C
            if (W6CannotAttack) { Say("영구 위상 상태: 섀도우캣은 공격할 수 없습니다."); Ui.Sound(SoundKind.Deny); return; }
            if (W63CannotAttack) { Say("잃어버린 바이저: 사이클롭스는 공격할 수 없습니다."); Ui.Sound(SoundKind.Deny); return; }
            if (W6IdentityActionBlocked("공격")) return;
            // 웨이브4 재검사 D — 유혹(21179·25032) 장착 중에는 보드 직접 공격도 막는다.
            // 구간54 E5 — 유혹(55015)도 같은 문구라 대상 클릭 경로에서 함께 막는다.
            if (Identity.Attachments.Any(a => a.Def != null && (a.Def.Code == "21179" || a.Def.Code == "25032" || a.Def.Code == "55015") && !IsTextBlanked(a)))
            {
                Say("유혹: 기본 공격을 할 수 없습니다.");
                Ui.Sound(SoundKind.Deny);
                return;
            }
            if (W84CannotAttackVillain(Active) && target == Villain)
            {
                Say("과거와 대면: 이번 단계에는 빌런을 공격할 수 없습니다.");
                Ui.Sound(SoundKind.Deny);
                return;
            }
            if (target != null && W84ShawCannotBeAttacked(target))
            {
                Say("세바스찬 쇼: 이번 단계 다시 공격받을 수 없습니다.");
                Ui.Sound(SoundKind.Deny);
                return;
            }
            if (target == Villain && W6MystiqueBlocksVillain)
            {
                Say("미스티크: 그녀가 플레이에 있는 동안에는 빌런을 공격할 수 없습니다.");
                Ui.Sound(SoundKind.Deny);
                return;
            }
            if (target != null && ValkyrieAttackBlocked(target)) return;
            // 도발(07035) — 파일드라이버 외 빌런은 공격할 수 없다(보드 직접 클릭 포함).
            if (target != null && CrewAttackBlocked(target)) { Ui.Sound(SoundKind.Deny); return; }
            // v1.8.5 — 경호 하수인이 있으면 빌런을 직접 공격할 수 없다(보드에서 빌런을 클릭해도 막힌다).
            // v3.9 — 섀도우캣(위상 상태)·섀도우캣 동료는 경호를 무시한다(GuardMinionInPlay 가 이미 false).
            bool w6IgnoredGuard = target == Villain && W6IgnoresGuard && W6GuardMinions().Count > 0;
            // 전수조사 구간9 — 경호는 활성 빌런만이 아니라 모든 빌런(렉킹 크루
            // 비활성 빌런 포함) 공격을 막는다(공식 재정).
            if (target != null && (target == Villain || IsCrewVillain(target)) && GuardMinionInPlay && !Wave4IgnoresGuard)
            {
                Say("경호 하수인과 교전 중이라 빌런을 공격할 수 없습니다. 하수인을 먼저 처리해야 합니다.");
                Ui.Sound(SoundKind.Deny);
                return;
            }
            if (target == Villain && Play.Any(c => c.Def.Code == "11049"))
            {
                Say("캉에 대한 두려움: 캉을 공격할 수 없습니다.");
                Ui.Sound(SoundKind.Deny);
                return;
            }
            if (Identity.Stunned)
            {
                Identity.Status &= ~Status.Stunned;
                Identity.Exhausted = true;
                Say("기절 상태라 공격하지 못하고 기절을 제거합니다.");
                // v1.8.6 — 영웅이 기절/혼란으로 행동하지 못할 때도 화면 가운데에 크게 알린다.
                Ui.Animate(AnimKind.Status, Identity.Uid, "기절!");
                Ui.Refresh();
                Ui.Pause(320);
                return;
            }
            // Wave 10 — 얽혀 버림(56181) 강제 난입: 공격 대신 이 카드를 버리고 소진된다.
            if (W103TryTangledUp(Identity))
            {
                Identity.Exhausted = true;
                ClearAttackBoost();
                Ui.Refresh();
                return;
            }
            // Wave 11 구간 C — 베어 허그(60164) 강제 난입: 공격 대신 악력 카운터 1개 제거.
            if (W113TryBearHug(Identity))
            {
                Identity.Exhausted = true;
                ClearAttackBoost();
                Ui.Refresh();
                return;
            }
            if (target != null && !W105BrotherAdditionalCost(target)) return;   // Wave 10 — 형제 대 형제(58027) 그림 리퍼 공격 추가 비용
            W105BeforeFriendlyAttack(Identity);               // Wave 10 — 십자포화(58030) 선언 직후 피해 1
            // v3.16.14 — 단단한 음파 속박(50145): 기본 공격 대신 버리고 기절한다.
            if (W93BindingsBlockAttack())
            {
                Identity.Exhausted = true;
                ClearAttackBoost();
                Ui.Refresh();
                return;
            }
            // 웨이브5 재검사 D — 27166 거미줄 포획: 기본 공격 대신 버리고 기절한다.
            if (SmWebbedUpBlocksAttack())
            {
                Identity.Exhausted = true;
                ClearAttackBoost();
                Ui.Refresh();
                return;
            }
            if (!V192PayMothersOrders()) return;
            // 큰 변경 3 — 사이오닉 환영 강제 난입을 선택 보정보다 먼저 해결한다.
            target = PreResolvePsionicIllusionForBasicAttack(target);
            OfferWave1BAttackInterrupts();
            V192OfferRapidGrowth(true);
            // v2.7 — 그루트 덩굴 가시 · 로켓 핸드 캐논(기본 공격 난입).
            GmwOfferBasicAttackUpgrade();
            // 자이언트 와스프 — 기본 공격 피해를 원하는 적에게 나눈다.
            if (IsThreeForm && IsGiant && TinyHeroDef != null && TinyHeroDef.Code == "13001a" && !IsTextBlanked(Identity))
            {
                Identity.Exhausted = true;
                Say("자이언트 와스프: 기본 공격 피해를 나누어 줍니다.");
                int amount = HeroAtk + AttackBoost;
                ClearAttackBoost();
                // 구간13 근사 — 보드에서 고른 적은 첫 분할 대상으로 그대로 쓰고 다시 묻지 않는다.
                // 첫 선택을 취소하면 소진을 되돌린다.
                if (!V192DealDivided(amount, "기본 공격", V192BasicAttackPiercing(), target))
                {
                    Identity.Exhausted = false;
                    Ui.Refresh();
                    return;
                }
                V192AfterBasicPower();
                OfferBruteForceDiscard();
                Ui.Refresh();
                return;
            }
            // v3.12 — 혼선(33033): 장착된 하수인에게 기본 공격할 때는 공격력 대신 저지를 쓴다.
            bool w63Befuddled = target != null && target.Def != null && target.Def.Kind == CardType.Minion &&
                target.Attachments.Any(a => a.Def != null && a.Def.Code == "33033" && !IsTextBlanked(a));
            if (w63Befuddled) Say($"어리둥절하게 만들기: {target.Name}에게 기본 공격 — 공격력 대신 저지({HeroThw})를 사용합니다.");
            // v3.16.2 — 사일록 Psi-Energy Control: 기본 공격 전에 [[사이 에너지]] 1장을 뒤집는다(공격력 계산 전).
            W73PsiEnergyControl();
            int atkValue = (w63Befuddled ? HeroThw : HeroAtk) + AttackBoost + W99OfferDomineeringForce();   // Wave 9 — 위압적인 힘
            atkValue = W73OfferSoaringAcrobatics(Identity, "공격", atkValue);   // v3.16.2 곡예 비행
            atkValue = W71OfferProbabilityBoost(atkValue, "공격");   // v3.16 확률장
            atkValue += W64BasicAttackBonus(Identity, target);   // v3.13 주빌리 표적 +2
            atkValue = W64OfferMeanSwing(atkValue);              // v3.13 묵직한 일격
            atkValue = W63OfferTeamwork(atkValue, true);   // v3.12 팀워크
            atkValue += ValkyrieAttackBonus(target);   // 드래곤팽 추가분(상시 +1은 HeroAtk, 죽음의 빛 적에게 합계 +2)
            atkValue = Wave3PistolBoost(atkValue);   // v2.8 베놈의 권총
            // v2.8 — 갓슬레이어 · 단검 도약 · 선두 타격(기본 공격 난입)
            // v3.14.3 — 압살은 '압살을 얻는다'는 카드(헐크 스매시 등)가 켜는 플래그로만 판정한다.
            //   (예전에는 AttackBoost > 0 을 압살로 넘겨, 묵직한 일격 같은 단순 보정 카드까지
            //    이제 실제 초과 피해가 들어갈 뻔했다 — 연출용이었을 때의 잔재.)
            bool wave3Overkill = AttackBoostOverkill;
            // 웨이브2 재검사(퀵실버) — 무력(14029)·레드 룸 훈련 관통은 기본 공격에만 붙는다
            // (AttackHasPiercing에서 빼고 여기서만 넘긴다 — 공격 이벤트에는 붙지 않는다).
            bool wave3Piercing = W64BasicAttackPiercing || V192BasicAttackPiercing();
            bool wave3Ready = false;
            atkValue = Wave3OfferBasicAttackBoost(target, atkValue, ref wave3Overkill, ref wave3Piercing, ref wave3Ready);
            W5FOfferBasicAttackBoost(ref atkValue, ref wave3Overkill);   // v3.4 거대 나무 망치 · 웹 유체 압축기
            W6OfferBasicAttackBoost(ref atkValue, ref wave3Overkill);   // v3.9 분노의 화신
            W6OfferCoupDeGrace(ref atkValue, ref wave3Overkill);        // v3.10 역할 업그레이드 일격 필살
            // v3.3 — 레이저 고글(27184): 기본 공격이 압살(개량은 관통)을 얻는다.
            if (SmBasicAttackOverkill) wave3Overkill = true;
            if (W65TouchedOverkill()) wave3Overkill = true;   // v3.14 접촉(하수인) — 로그 공격 압살
            if (SmBasicAttackPiercing) wave3Piercing = true;
            if (W73BasicAttackPiercing) wave3Piercing = true;   // v3.16.2 — 사이-카타나: 기본 공격 관통
            if (W74BasicAttackPiercing) wave3Piercing = true;   // v3.16.3 — 아다만티움 도금(X-23) · 키드풀: 기본 공격 관통
            if (W74BasicAttackOverkill && W74HoneyBadger != null) wave3Overkill = true;   // 구간41 E8 — 허니 배저가 있을 때만 압살
            // v3.1 — 네뷸라 잔혹한 야망(22004): 공격이 판통과 압살을 얻는다.
            bool nebulaRuthless = Form == Form.Hero && Play.Any(c => c.Def.Code == "22004" && !IsTextBlanked(c));
            if (nebulaRuthless)
            {
                wave3Piercing = true;
                Say("잔혹한 야망: 이 공격은 판통과 압살을 얻습니다.");
            }
            W66OfferBandolier(ref atkValue, ref wave3Piercing);   // 39048 말뚝 탄띠 기본 공격 난입
            // v3.15.17 — 관통 벗기기는 StrikeAndRetaliate 안에서 피해 직전에 한다
            //   (0피해면 강인함을 남겨야 한다 — RRG Piercing p.32). wave3Piercing 을 넘긴다.
            // 구간46 E3 — 기본 공격 소진 비용을 먼저 치러야 극저온 지각 준비가 공격 뒤에도 남는다.
            Identity.Exhausted = true;
            // Wave 8 — 아이스맨 "얼어붙어라!" 난입 · 기습 동작(46015) +2.
            W81OfferFreeze(target);
            atkValue += W81OfferSurpriseMove(target);
            // v3.16.9 — 비숍 과충전 난입(+2/충전 카운터) · 소울소드 관통 유무.
            atkValue += W82OfferSuperCharged();
            atkValue += W91BeforeHeroAttack(target);   // v3.16.14 — 닉 퓨리 위장 해제·돌격
            atkValue += W96OfferSpiderClaws(target, ref wave3Piercing);   // Wave 9 — 거미 발톱(52011)
            atkValue += W84OfferSynch("공격");   // v3.16.11 — 싱크
            atkValue += W84OfferYouGotThis(true);   // v3.16.11 — "넌 할 수 있어!" 동료 공격력 합산
            atkValue += W97BattlefieldBonus("공격");   // Wave 9 — 전장 파악(53010)
            if (W82BasicAttackPiercing()) wave3Piercing = true;
            bool w98Ranged = false;   // Wave 9 — 윈터 라이플·밤비노·보조 무기 난입
            atkValue = W98OfferBasicAttackInterrupts(Identity, atkValue, ref wave3Overkill, ref wave3Piercing, ref w98Ranged);
            atkValue = W101OfferBasicAttackInterrupts(Identity, atkValue, ref wave3Overkill, ref wave3Piercing);   // Wave 10 — 날카로운 발톱·거침없는 일격
            atkValue += W106OfferGoldenMace(ref wave3Overkill);   // Wave 10 — 황금 메이스(59014)
            atkValue += W111BasicPowerBonus(Identity, true);      // Wave 11 — 스틱 난입(+1 소진 / -1 준비)
            atkValue += W116HeroBasicPowerBonus("공격");          // Wave 11 구간 F — 엘렉트라 악당 부스트 뒤집기
            if (W106BasicAttackPiercing()) wave3Piercing = true;  // Wave 10 — 선물(59007) 관통
            W72NoteHeroBasic(true);   // 웨이브7 검수 C — 사이킥 관성(40173)
            Say($"기본 공격 (공격력 {atkValue})");
            Ui.Animate(AnimKind.HeroStrike, target.Uid, atkValue.ToString());
            Ui.Pause(240);
            int wave3DealtAmount = StrikeAndRetaliate(Identity, target, atkValue, "기본 공격", false, wave3Overkill, wave3Piercing, w98Ranged);
            Card strikeRedirectedTo = LastStrikeRedirectedTo;   // 항목12 — 환영으로 아군이 대상이었는가
            W99AfterAttackingLaufey(Identity, target);   // Wave 9 — 라우페이 강제 반응
            bool wave3Dealt = wave3DealtAmount > 0;   // 선두 타격: 실제로 피해를 줬을 때만 준비
            // 웨이브4 재검사 — 압살 초과 피해는 DealDamage(overkill)가 이미 처리한다.
            // 예전에는 여기서 한 번 더 줘서 초과 피해가 두 번 들어갔다.
            MtsAfterHeroBasicAttackOnVillain(target);   // v3.0 타노스의 갑옷 · 로키의 장비 해제
            W6AfterHeroBasicAttackOnMagneto(target);   // 웨이브6 검수 C — 매그니토의 투구·갑옷(32147·32148) 반응
            SmAfterBasicAttack(target);                 // v3.3 소형 다트 · 충격 너클
            // v3.7 (5-1) — 고스트 스파이더: 기본 공격 뒤 고스트 킥(27002).
            if (!GameEnded) SmOfferBasicPowerResponse("attack");
            if (!GameEnded) W73AfterHeroBasicAttack(target, wave3Dealt);   // v3.16.2 — 무기 훈련(사일록)
            // 항목12 — 환영으로 대상이 바뀌었으면 원래 적을 찔린 상처 대상으로 기록하지 않는다.
            if (!GameEnded) W74AfterHeroBasicAttack(strikeRedirectedTo != null ? null : target);                // v3.16.3 — 찔린 상처 대상 기록 · 전투 전문가
            if (!GameEnded) W81AfterBasicAttack(target);                    // Wave 8 — 기습 동작 격파 시 준비
            if (!GameEnded) W82AfterBasicAttack(target);                    // v3.16.9 — 피의 분노
            if (!GameEnded) W83AfterBasicAttack(target);                    // 웨이브8 검수 — 프렐레이트 장착 해제·황금마/금속 날개
            if (!GameEnded) W95AfterHeroBasicPower();                       // Wave 9 — 슈리 반응 · 의무 카운터
            if (!GameEnded) W101AfterHeroBasicAttack(target);               // Wave 10 — 더 후드의 망토(56026) 히어로 반응
            if (!GameEnded) W102AfterBasicAttack(Identity, target);         // Wave 10 — 에너지 채널·리더 장착물 반응
            if (!GameEnded) W103AfterBasicAttack(Identity, target, wave3DealtAmount);   // Wave 10 — 캡의 방패 이동·헬멧 반응
            if (!GameEnded) W104AfterBasicAttack(Identity, target, wave3DealtAmount);   // Wave 10 — 태양 보석·비전의 망토·날 화나게 해 봐
            if (!GameEnded) W105AfterHeroBasicAttack();                     // Wave 10 — 끼워진 카드 전부 버리기(강제 반응)
            if (!GameEnded) W111AfterBasicAttack(Identity, target);         // Wave 11 — 레이더 센스·고스트 라이더 난입
            if (!GameEnded) W114AfterBasicPower(Active);                    // Wave 11 구간 D — 증거 수집(61001a)
            if (!GameEnded) W84AfterBasicPower();                           // v3.16.11 — "넌 할 수 있어!"
            ClearAttackBoost();
            if (wave3Ready && wave3Dealt && !GameEnded)
            {
                TryReady(Identity, "카드 효과");   // 구간12 — 11016 등 준비 대체·금지 적용
                Say("선두 타격: 그래도 피해를 주어 히어로가 준비됩니다.");
            }

            // 초인적 힘 — 쉬헐크가 공격한 뒤 **반드시** 버리고 공격받은 적을 기절시킨다(강제 반응, 개발자 재정).
            if (!GameEnded)
                Wave1BForcedSuperhumanStrength(target);
            // v1.8.0 — 야른비외른(공격 뒤 [physical] 소비 → 피해 2), 전투의 분노(하수인 격파 → 준비)
            bool v35MinionDefeated = target != null && target.Def.Kind == CardType.Minion && !Minions.Contains(target);
            // 야른비외른·전투의 분노는 StrikeAndRetaliate 안에서 이미 제시됐다(중복 방지).
            OfferWave1BAfterHeroAttack(target, minionDefeated: v35MinionDefeated, skipJarnAndFury: true);
            // v3.5 — 반응 이벤트(되치기 28012 · 적을 추적하다 28011)를 트리거 시점에 낸다.
            if (!GameEnded) V35OfferAttackResponses(v35MinionDefeated);
            V192AfterBasicPower();
            OfferBruteForceDiscard();
            // v3.8 — 적을 추적하다(06013): 히어로가 공격해 적을 격파한 뒤 위협 2.
            if (!GameEnded && target != null && !Enemies.Contains(target)) V38OfferPursuit();
            // 원투 펀치 — 기본 공격 뒤 쉬헐크를 준비시킨다.
            OfferOneTwoPunch();
            // DWI 시트 숙련(19010): Hero Response — 사본마다 선택 반응.
            if (!GameEnded && Form == Form.Hero)
            {
                foreach (Card dwi in Play.Where(c => c.Def.Code == "19010" && !IsTextBlanked(c)).ToList())
                {
                    if (GameEnded) break;
                    var dp = new ChoicePrompt { Title = "DWI 시트 숙련", Message = "기본 공격 뒤입니다. 카드 1장을 뽑을까요?", PreviewCode = "19010", CancelLabel = "넘어간다" };
                    dp.Add("카드 1장을 뽑는다");
                    dp.Add("넘어간다");
                    if (Choose(dp) == 0)
                    {
                        Say("DWI 시트 숙련: 기본 공격 뒤 카드 1장을 뽑습니다.");
                        DrawToHand(1);
                    }
                }
            }
            // v2.8 — 도전 수락(19028): 단일 공격으로 4점 이상을 준 뒤 버린다.
            if (!GameEnded && target != null && wave3DealtAmount >= 4 && target.Attachments.Any(a => a.Def.Code == "19028"))
            {
                Card chal = target.Attachments.First(a => a.Def.Code == "19028");
                target.Attachments.Remove(chal);
                chal.Host = null;
                ToEncounterDiscard(chal);
                Say("도전 수락: 단일 공격으로 4점 이상을 줘 이 카드를 버립니다.");
            }
            // v2.7 — 채찍 덩굴: 기본 능력을 쓴 뒤 성장 2 → 준비.
            GmwAfterBasicPower();
            GmwAfterHeroBasicAttack();   // v2.7 — 버그(16040) 피해 1 치료
            // v3.9 — 섀도우캣: 경호를 무시했으면 정밀 제어, 공격을 마쳤으면 질량 형태를 뒤집는다.
            if (!GameEnded && w6IgnoredGuard) W6OfferAcuteControl(W6GuardMinions().FirstOrDefault());
            if (!GameEnded)
            {
                // v3.15.16 — 기본 공격 해결 사실을 공용 해결 장부에 기록한다(RRG p.37).
                //   기본 공격은 CardTrigger에 맞는 시점이 없어 트리거는 null로 둔다.
                //   섀도우캣 질량 형태 뒤집기는 카드별 반응이라 그대로 둔다.
                ResolveLedger.Record(Identity, "basic-attack", null);
                W6AfterAttackResolved();
            }
            Ui.Refresh();
        }

        /// <summary>원투 펀치 — 기본 공격 뒤 손에서 내어 쉬헐크를 준비시킨다.</summary>
        public void OfferOneTwoPunch()
        {
            if (GameEnded) return;
            Card ev = Hand.FirstOrDefault(c => c.Def.Code == "01024");
            if (ev == null) return;
            if (Form != Form.Hero || HeroDef.Code != "01019a") return;
            int cost = ComputeCost(ev.Def);
            if (!CanAfford(cost)) return;
            var p = new ChoicePrompt
            {
                Title = "원투 펀치",
                Message = "기본 공격을 마쳤습니다. 카드를 내서 쉬헐크를 준비시킬까요?",
                PreviewCode = "01024",
                Mode = ChoiceMode.Interrupt,
                CancelLabel = "넘어간다"
            };
            p.Add("사용한다 — 쉬헐크 준비", ev, ev.Name + " (손패)");
            if (Choose(p) != 0) return;
            if (!Hand.Contains(ev)) return;
            if (cost > 0)
            {
                var req = new PaymentRequest
                {
                    Title = "원투 펀치",
                    CardKo = ev.Def.Ko,
                    Message = $"비용 {Josa.Eul(cost)} 지불할 카드를 고르세요.",
                    Card = ev.Def,
                    PlayingCard = ev,
                    Cost = cost
                };
                req.Options.AddRange(BuildPaymentOptions(ev));
                PaymentResult pay = Pay(req);
                // 2026-12-24 — 결제 재검증: UI가 돌려준 지불이 비용·자원 종류 조건을
                // 실제로 충족하는지 엔진이 다시 확인한다(다른 카드들과 동일).
                if (pay == null || pay.Cancelled || !PaymentMeets(req, pay)) return;
                ApplyPayment(pay, cost, ev);
            }
            else ConsumeOneShotDiscounts(ev);
            DiscardFromHand(ev);
            TryReady(Identity, "카드 효과");   // 구간12 — 11016 등 준비 대체·금지 적용
            Say("원투 펀치! 쉬헐크 준비");
            Ui.Animate(AnimKind.Banner, null, "원투 펀치!");
            Ui.Refresh();
        }

        /// <summary>음모의 지금 위협 — 메인 음모는 게임의 Threat 를 쓴다.</summary>
        public int SchemeThreatOf(Card scheme)
        {
            if (scheme == null) return 0;
            return ReferenceEquals(scheme, MainScheme) ? Threat : scheme.Threat;
        }

        public void HeroBasicThwart()
        {
            LogAction("hero-thwart", Identity);
            if (!RequirePlayerPhase()) return;
            if (ThwartBlockedByZemo) { Say("바론 제모와 교전 중이라 저지할 수 없습니다."); Ui.Sound(SoundKind.Deny); return; }
            if (W6IdentityActionBlocked("저지")) return;
            if (Form != Form.Hero) { Say("일상 형태에서는 저지할 수 없습니다."); Ui.Sound(SoundKind.Deny); return; }
            if (Identity.Exhausted) { Say($"{Josa.Iga(HeroName)} 이미 소진되었습니다."); Ui.Sound(SoundKind.Deny); return; }
            if (Threat <= 0 && !SideSchemes.Any(s2 => s2.Threat > 0)) { Say("위협을 제거할 음모가 없습니다."); return; }
            // 구간13 근사 — 자이언트 와스프 분할 저지는 음모를 한 번만 묻는다(분할 창에서).
            if (IsThreeForm && IsGiant && TinyHeroDef != null && TinyHeroDef.Code == "13001a" && !IsTextBlanked(Identity))
            {
                HeroThwartTarget(null);
                return;
            }
            Card sch = PickSchemeForThreatRemoval(HeroThw, true, null, false, true);   // 구간27 E3 — 영웅 기본 저지만 27186 무시 적용
            if (sch == null) return;
            HeroThwartTarget(sch);
        }

        public void HeroThwartTarget(Card scheme)
        {
            if (!RequirePlayerPhase()) return;
            if (W113CannotThwartOrAttack()) { Say("투옥됨: 저지하거나 공격할 수 없습니다."); Ui.Sound(SoundKind.Deny); return; }   // Wave 11 구간 C
            if (ThwartBlockedByZemo) { Say("바론 제모와 교전 중이라 저지할 수 없습니다."); Ui.Sound(SoundKind.Deny); return; }
            if (W6IdentityActionBlocked("저지")) return;   // 웨이브6 검수 C — 금속에 휘감기다(32150) 보드 클릭 저지도 차단
            if (Form != Form.Hero) { Say("일상 형태에서는 저지할 수 없습니다."); Ui.Sound(SoundKind.Deny); return; }
            if (Identity.Exhausted) { Say($"{Josa.Iga(HeroName)} 이미 소진되었습니다."); Ui.Sound(SoundKind.Deny); return; }
            // 구간13 근사 — 분할 저지 진입은 음모 없이 들어와 분할 창에서 한 번만 묻는다.
            bool dividedEntry = scheme == null && IsThreeForm && IsGiant && TinyHeroDef != null && TinyHeroDef.Code == "13001a" && !IsTextBlanked(Identity);
            if (scheme == null && !dividedEntry) return;
            // 구간11 재검수 C — 보드에서 다른 시간대 음모를 직접 골라도 저지할 수 없다.
            if (scheme != null && !KangCardInActiveZone(scheme))
            { Say("다른 시간대의 음모는 저지할 수 없습니다."); Ui.Sound(SoundKind.Deny); return; }
            if (scheme != null && SchemeThreatOf(scheme) <= 0)
            {
                Say($"'{scheme.Name}'에는 위협이 없어 저지할 수 없습니다.");
                Ui.Sound(SoundKind.Deny);
                return;
            }
            // v3.15.11 — 순찰: 팩 구분 없이 인쇄 키워드를 본다(전에는 GMW·SM 함수에서만 판정해
            //  베놈 네메시스 등 다른 시나리오의 순찰 하수인이 조용히 무효였다).
            if (ReferenceEquals(scheme, MainScheme) && PatrolBlocksMainAgainstActive() && !SmIgnorePatrol && !W6IgnoresPatrol && !Wave4IgnoresPatrol && !W73IgnorePatrolThisThwart && !W73IgnoresGuardPatrol)
            {
                Say("순찰: 교전 중인 하수인이 있어 메인 음모를 저지할 수 없습니다.");
                Ui.Sound(SoundKind.Deny);
                return;
            }
            // v3.3 — 27186 망막 디스플레이: 기본 저지는 위협이 가장 많은 음모에만.
            if (scheme != null && SmBasicThwartHighestOnly && !IsHighestThreatScheme(scheme))
            {
                Say("망막 디스플레이: 기본 저지는 위협이 가장 많은 음모에서만 할 수 있습니다.");
                Ui.Sound(SoundKind.Deny);
                return;
            }
            // 웨이브6 검수 B — 가차없는 로봇들(32108): 센티넬과 교전 중 저지 불가(소진 전 차단).
            if (scheme != null && W6RelentlessBlocksThwart(scheme))
            {
                Say("가차없는 로봇들: 센티넬과 교전 중이라 이 음모를 저지할 수 없습니다.");
                Ui.Sound(SoundKind.Deny);
                return;
            }
            // v3.3 — 27133 자원봉사: 저지할 수 없다.
            if (scheme != null && scheme.Def.Code == "27133")
            {
                Say("자원봉사: 이 음모에는 저지할 수 없습니다.");
                Ui.Sound(SoundKind.Deny);
                return;
            }
            // 웨이브5 재검사 C — 27142 실물 크기 미끼와 교전 중이면 부가 음모를 저지할 수 없다.
            if (scheme != null && SideSchemes.Contains(scheme) && Minions.Any(m => m.Def.Code == "27142" && m.EngagedWith == Active))
            {
                Say("실물 크기 미끼: 교전 중이라 부가 음모를 저지할 수 없습니다.");
                Ui.Sound(SoundKind.Deny);
                return;
            }
            // 27177 추가 비용은 RemoveThreat에서 모든 저지 출처에 적용한다.
            if (ReferenceEquals(scheme, MainScheme) && CrisisInPlay && !SmIgnoreCrisis && !W6IgnoresCrisis && !Wave4IgnoresCrisis && !W73IgnoreCrisisThisThwart)
            {
                Say("위기 아이콘 때문에 메인 음모를 저지할 수 없습니다.");
                Ui.Sound(SoundKind.Deny);
                return;
            }
            if (Identity.Confused)
            {
                Identity.Status &= ~Status.Confused;
                Identity.Exhausted = true;
                Say("혼란 상태라 저지하지 못하고 혼란을 제거합니다.");
                W6WhiteQueenEnsureConfused(Active);   // 구간30 P2 — 교전 중이면 다시 놓는다
                // v1.8.6 — 영웅이 혼란으로 저지하지 못할 때도 화면 가운데에 크게 알린다.
                Ui.Animate(AnimKind.Status, Identity.Uid, "혼란!");
                Ui.Refresh();
                Ui.Pause(320);
                return;
            }
            // Wave 10 — 얽혀 버림(56181) 강제 난입: 저지 대신 이 카드를 버리고 소진된다.
            if (W103TryTangledUp(Identity))
            {
                Identity.Exhausted = true;
                Ui.Refresh();
                return;
            }
            // Wave 11 구간 C — 베어 허그(60164) 강제 난입: 저지 대신 악력 카운터 1개 제거.
            if (W113TryBearHug(Identity))
            {
                Identity.Exhausted = true;
                Ui.Refresh();
                return;
            }
            // v3.4 — 거대 괴수 습격(31026): 저지 추가 비용으로 [energy] 1.
            if (scheme != null && scheme.Def.Code == "31026")
            {
                var en = BuildPaymentOptions(null).Where(o => o.Type == "energy" || o.Type == "wild").ToList();
                if (en.Count == 0) { Say("거대 괴수 습격: 저지하려면 [energy] 자원 1개가 필요합니다."); Ui.Sound(SoundKind.Bad); return; }
                var reqE = new PaymentRequest { Title = "거대 괴수 습격", Message = "저지 추가 비용: [energy] 자원 1개를 소비합니다.", Cost = 1, RequireEnergy = true, EnergyNeeded = 1 };
                reqE.Options.AddRange(en);
                PaymentResult payE = Pay(reqE);
                if (payE == null || payE.Cancelled || !payE.HasType("energy")) { Say("거대 괴수 습격: 저지를 취소합니다."); return; }
                ApplyPayment(payE, 1);
            }            V192OfferRapidGrowth(false);
            // v2.7 — 그루트 휘감는 덩굴(기본 저지 난입).
            GmwOfferBasicThwartUpgrade();
            if (IsThreeForm && IsGiant && TinyHeroDef != null && TinyHeroDef.Code == "13001a" && !IsTextBlanked(Identity))
            {
                Identity.Exhausted = true;
                Say("자이언트 와스프: 기본 저지 위협을 나누어 제거합니다.");
                // 구간13 근사 — 보드에서 고른 음모는 첫 분할 대상으로 그대로 쓰고 다시 묻지 않는다.
                if (!V192RemoveDivided(HeroThw, "기본 저지", ThreatRemovalSource.HeroThwart, scheme))
                {
                    Identity.Exhausted = false;
                    Ui.Refresh();
                    return;
                }
                if (!GameEnded) W5FOfferYawAndRoll();   // 웨이브5 검수 — 요 앤 롤(28026)
                if (!GameEnded) W6OfferSurpriseAfterThwart();   // 웨이브6 검수 D — 기습!(32187·32191)
                V192AfterBasicPower();
                Ui.Refresh();
                return;
            }
            // 구간54 E9 — 거세지는 저항 +4는 아래 기본 수치 재대입(돌격 등)에도 남아야 한다.
            int w99MountingBonus = W99OfferMountingResistance();
            int thwValue = HeroThw + w99MountingBonus;   // Wave 9 — 거세지는 저항
            // v3.16.3 — 돌격(Assault): 돌격이 있는 음모에는 THW 대신 ATK 로 기본 저지한다.
            if (W74SchemeHasAssault(scheme) || W72SchemeHasAssault(scheme) || W106SchemeHasAssault(scheme))   // Wave 10 — 파토스를 구현하라(59003) 돌격
            {
                thwValue = HeroAtk;
                Say($"돌격: 이 음모에는 저지 대신 공격력 {Josa.Eul(HeroAtk)} 사용합니다.");
            }
            // v3.16.2 — 사일록 Psi-Energy Control: 기본 저지 전에 [[사이 에너지]] 1장을 뒤집는다(저지력 계산 전).
            W73PsiEnergyControl();
            // 구간14 판단 — 계획이 있어(16030) "(using your THW)" 판정용: ATK로 대신 저지했는가.
            bool basicThwartUsedAtk = W74SchemeHasAssault(scheme) || W72SchemeHasAssault(scheme) || W106SchemeHasAssault(scheme);
            thwValue = (basicThwartUsedAtk ? HeroAtk : HeroThw) + w99MountingBonus;   // Wave 10 — 파토스 돌격 · 구간54 E9
            thwValue += W84ThwartBonus(scheme);   // 47016 제너레이션 X([[엑스맨]] 기본 저지 +1) — 재계산 뒤에 더한다
            thwValue += W96OfferOutwit(scheme);   // Wave 9 — 한 수 위(52010)
            thwValue += W111BasicPowerBonus(Identity, false);   // Wave 11 — 스틱 난입(+1 소진 / -1 준비)
            thwValue += W116HeroBasicPowerBonus("저지");          // Wave 11 구간 F — 엘렉트라 악당 부스트 뒤집기
            thwValue = W74OfferAnimalInstinct(thwValue);   // v3.16.3 동물적 본능 — 저지 +ATK
            thwValue = W73OfferSoaringAcrobatics(Identity, "저지", thwValue);   // v3.16.2 곡예 비행
            thwValue = W71OfferProbabilityBoost(thwValue, "저지");   // v3.16 확률장
            // v3.3 — 27180 잔해 구조: 저지 수치 대신 공격 수치를 쓸 수 있다.
            if (scheme.Def.Code == "27180")
            {
                var pAlt = new ChoicePrompt { Title = "잔해 구조", PreviewCode = "27180", CancelLabel = "저지 수치를 쓴다" };
                pAlt.Add($"공격 수치 {HeroAtk}를 대신 사용한다");
                if (Choose(pAlt) == 0) { thwValue = HeroAtk; basicThwartUsedAtk = true; }
            }
            // v3.15.7 — 04139 레드 하우스: "캐릭터가 이 부가 음모를 저지할 때, 저지 대신 공격력을 쓸 수 있다."
            if (scheme.Def.Code == "04139" && !IsTextBlanked(scheme))
            {
                var pHouse = new ChoicePrompt { Title = "레드 하우스", PreviewCode = "04139", CancelLabel = "저지 수치를 쓴다" };
                pHouse.Add($"공격 수치 {HeroAtk}를 대신 사용한다");
                if (Choose(pHouse) == 0)
                {
                    thwValue = HeroAtk;
                    basicThwartUsedAtk = true;
                    Say($"레드 하우스: 저지 대신 공격 수치 {Josa.Eul(HeroAtk)} 사용합니다.");
                }
            }
            thwValue += W84OfferSynch("저지");   // v3.16.11 — 싱크
            thwValue += W84OfferYouGotThis(false);   // v3.16.11 — "넌 할 수 있어!" 동료 저지력 합산
            thwValue += W97BattlefieldBonus("저지");   // Wave 9 — 전장 파악(53010)
            thwValue = Wave3PistolBoost(thwValue);   // v2.8 베놈의 권총
            thwValue = W63OfferTeamwork(thwValue, false);   // v3.12 팀워크
            bool wave3HealAfter = false;
            thwValue = Wave3OfferBasicThwartBoost(scheme, thwValue, ref wave3HealAfter);   // v2.8 화려한 등장
            W5FOfferBasicThwartBoost(ref thwValue);   // v3.4 정신 연결
            W65OfferOperativeSkill(ref thwValue);     // v3.14 요원 스킬 — 요원 카운터 1개 → 위협 +1
            // v3.4 — 화려한 등장(30016): 손패에서 내어 기본 저지 +2, 모두 제거하면 피해 2 치료.
            Card entrance = Hand.FirstOrDefault(c => c.Def.Code == "30016");
            if (entrance != null && Form == Form.Hero)
            {
                var pe = new ChoicePrompt
                {
                    Title = "화려한 등장",
                    Message = "화려한 등장을 써서 이번 저지에 저지 +2를 얻을까요? (위협을 모두 제거하면 피해 2 치료)",
                    PreviewCode = "30016",
                    Mode = ChoiceMode.Interrupt,
                    CancelLabel = "넘어간다"
                };
                pe.Add("사용한다 — 저지 +2", entrance);
                if (Choose(pe) == 0)
                {
                    int cCost = ComputeCost(entrance.Def);
                    if (cCost <= 0 || CanAfford(cCost))
                    {
                        if (cCost > 0)
                        {
                            var reqE = new PaymentRequest { Title = "화려한 등장", CardKo = "화려한 등장", Card = entrance.Def, PlayingCard = entrance, Cost = cCost };
                            reqE.Options.AddRange(BuildPaymentOptions(entrance));
                            PaymentResult payE = Pay(reqE);
                            if (payE != null && !payE.Cancelled) { ApplyPayment(payE, cCost, entrance); DiscardFromHand(entrance); thwValue += 2; wave3HealAfter = true; Say("화려한 등장: 이번 저지 저지 +2"); }
                        }
                        else { ConsumeOneShotDiscounts(entrance); DiscardFromHand(entrance); thwValue += 2; wave3HealAfter = true; Say("화려한 등장: 이번 저지 저지 +2"); }
                    }
                }
            }
            scheme = W113TrafficJamRedirect(scheme, Identity);   // Wave 11 구간 C — 교통 체증(60189) 차량 장착 캐릭터 위협 제거 대체
            int threatBefore = SchemeThreatOf(scheme);
            Identity.Exhausted = true;
            W72NoteHeroBasic(false);   // 웨이브7 검수 C — 사이킥 관성(40173)
            Say($"기본 저지 (저지력 {thwValue})");
            Ui.Animate(AnimKind.HeroStrike, scheme.Uid, thwValue.ToString());
            Ui.Pause(220);
            RemoveThreat(scheme, thwValue, "기본 저지", ThreatRemovalSource.HeroThwart, sourceCharacter: Identity);
            // 웨이브5 재검사 — 실제로 위협이 모두 제거됐을 때만 치료한다(제거가 막힌 경우 제외).
            if (wave3HealAfter && threatBefore > 0 && SchemeThreatOf(scheme) <= 0 && !GameEnded)
            {
                Say("화려한 등장: 위협을 모두 제거해 피해 2점을 치료합니다.");
                Heal(Identity, 2);
            }
            if (!GameEnded) W84AfterBasicPower();   // v3.16.11 — "넌 할 수 있어!" 준비 적용
            // v2.7 — 휘감는 덩굴로 얻은 저지 +2는 이번 저지에만 적용한다.
            if (GmwTempThwUsed > 0) { Identity.TempThw -= GmwTempThwUsed; GmwTempThwUsed = 0; }
            // v1.9.4 — 전세 역전(15015) 반응 창은 위협 제거 공통 경로(RemoveThreat)가 연다(중복 호출 없음).
            V192AfterBasicPower();
            GmwAfterBasicPower();
            // v3.15.11 — 계획이 있어(16030): 기본 저지 직후에만 열리는 반응.
            if (!GameEnded) GmwOfferPlanInPlace(!basicThwartUsedAtk);
            // v3.7 (5-1) — 고스트 스파이더: 기본 저지 뒤 환상적인 공중제비(27004).
            if (!GameEnded) SmOfferBasicPowerResponse("thwart");
            if (!GameEnded) W73AfterHeroThwart(scheme);   // v3.16.2 — 사이오닉 훈련(사일록)
            if (!GameEnded) W74AfterHeroThwart(scheme);   // v3.16.3 — 감시 전문가
            if (!GameEnded) W84AfterHeroThwart(scheme, threatBefore > 0 && SchemeThreatOf(scheme) <= 0);   // v3.16.11 — 매복
            if (!GameEnded) W91AfterHeroBasicThwart();   // v3.16.14 — 닉 퓨리 정보 수집
            if (!GameEnded) W95AfterHeroBasicPower();   // Wave 9 — 슈리 반응 · 의무 카운터
            // v3.8 — 완력보다 지혜(22018): 기본 저지 뒤 저지 값만큼 피해.
            if (!GameEnded) V38OfferWisdomOverStrength();
            // 웨이브5 검수 — 요 앤 롤(28026): 기본 저지 뒤 위협 3 제거.
            if (!GameEnded) W5FOfferYawAndRoll();
            // v3.9 — 섀도우캣: 위기·순찰을 무시했으면 반응 카드(무형의 간섭 · 정밀 제어)를 물어본다.
            if (!GameEnded && ReferenceEquals(scheme, MainScheme))
            {
                if (CrisisInPlay && W6IgnoresCrisis) W6OfferIntangibleInterference(scheme);
                if (!GameEnded && W6IgnoresPatrol) W6OfferAcuteControl(W6PatrolMinions().FirstOrDefault());
            }
            if (!GameEnded) W6OfferSurpriseAfterThwart();   // 웨이브6 검수 D — 기습!(32187·32191)
            if (!GameEnded) W114AfterBasicPower(Active);           // Wave 11 구간 D — 증거 수집(61001a)
            Ui.Refresh();
        }

        public void Recover()
        {
            LogAction("recover", Identity);
            if (!RequirePlayerPhase()) return;
            if (W6IdentityActionBlocked("회복")) return;
            if (Form != Form.AlterEgo) { Say("일상 형태에서만 회복할 수 있습니다."); return; }
            if (Identity.Exhausted) { Say($"{Josa.Iga(AlterName)} 이미 소진되었습니다."); return; }
            // 웨이브7 검수(43) — 자기 고립(43028)은 피해가 없어도 기본 회복으로 해제할 수 있어야 한다.
            // 2026-12-15 의무 감사 — 회복으로 해제하는 의무(46024·60032·62028)도 마찬가지다.
            if (Identity.Damage <= 0 && ObligationInPlay("43028") == null &&
                ObligationInPlay("46024") == null && ObligationInPlay("60032") == null &&
                ObligationInPlay("62028") == null) { Say("치료할 피해가 없습니다."); return; }
            int damageBeforeRecover = Identity.Damage;
            Identity.Exhausted = true;
            Say($"회복 (회복력 {HeroRec})");
            // 정리1C 근사13 — 연민은 아래 Recover 말미에서 한 번만 제시한다.
            //   Heal 훅이 같은 기본 회복으로 먼저 제시하지 않게 억제한다.
            _w6CompassionSuppress++;
            try
            {
                // v3.13 데스팩터 — 기본 회복 대신 이 카드를 버릴 수 있다.
                if (!W64TryDeathFactorRecover())
                {
                    int recValue = W71OfferProbabilityBoost(HeroRec, "회복");   // 웨이브7 검수(40049) — 기본 회복도 기본 능력
                    recValue += W84OfferSynch("회복");   // 47018 싱크 — 기본 회복 +1
                    recValue = Math.Max(0, recValue + W111BasicPowerBonus(Identity, "회복"));   // Wave 11 중앙 검수 — 스틱(60029) 기본 회복 ±1
                    Heal(Identity, recValue);
                }
            }
            finally { _w6CompassionSuppress--; }
            Ui.Refresh();
            W63AfterBasicRecover();   // v3.12 진 그레이 — 기본 회복 뒤 파워 카운터 +1
            W5FAfterBasicRecover();   // v3.4 카툰 파워
            W74AfterBasicRecovery();   // 웨이브7 검수(43) — 자기 고립(43028) 해제 훅이 빠져 있었다
            W81AfterBasicRecovery();   // Wave 8 — 다혈질(46024) 해제
            W82AfterBasicRecovery();   // v3.16.9 — 사이드킥(45015) 피해 2 치료
            W84AfterBasicRecovery();   // v3.16.11 — 커트의 예배당
            OfferCampaignImprovedDraw("04162b", "회복");
            if (!GameEnded) W6OfferCompassionAfterRecover();   // 웨이브6 검수 D — 연민(32182·32192)
            if (!GameEnded) W72AfterRecover();   // 웨이브7 검수 C — 정신 개조(40170)
            // 매기 수녀·감각 과부하·내상은 Heal 공용 훅에서 처리한다(카드 효과 회복 포함).
            // 만피 기본 회복(치료량 0)은 Heal 훅이 안 타므로 여기서 직접 부른다.
            if (!GameEnded && damageBeforeRecover <= 0)
            {
                W111AfterRecover(Active);
                W115AfterRecover(Active);
            }
        }

        public void FlipForm()
        {
            LogAction("flip-form", Identity);
            if (!RequirePlayerPhase()) return;
            // Wave 11 구간 C — 투옥됨(60150)·베어 허그(60164): 일상 형태로 바꿀 수 없다.
            if (Form == Form.Hero && W113CannotChangeForm())
            {
                Say("일상 형태로 바꿀 수 없습니다.");
                Ui.Sound(SoundKind.Deny);
                return;
            }
            if (TiedUpInPlay)
            {
                Say("꽁꽁 묶인: 형태를 바꿀 수 없습니다.");
                Ui.Sound(SoundKind.Deny);
                return;
            }
            if (FormChangedThisRound)
            {
                Say("이번 라운드에는 이미 형태를 바꿨습니다.");
                Ui.Sound(SoundKind.Bad);
                return;
            }
            // 폐소공포증(36030) 실물: "You cannot change forms." 양방향 금지.
            if (W64CannotChangeToHero())
            {
                Say("폐소공포증: 형태를 전환할 수 없습니다.");
                Ui.Sound(SoundKind.Deny);
                return;
            }
            // v3.3 — 27134 "위협인가, 재앙인가?": 다음 턴 동안 형태를 바꿀 수 없다.
            if (Active != null && Active.SmFormLockedNextTurn)
            {
                Say("이번 턴에는 형태를 바꿀 수 없습니다.");
                Ui.Sound(SoundKind.Deny);
                return;
            }
            // v3.15.10 — 12025 캐시 돌보기: 다음 턴이 끝날 때까지 형태를 바꿀 수 없다.
            if (Active != null && Active.V192FormLockedNextTurn)
            {
                Say("캐시 돌보기: 이번 턴에는 형태를 바꿀 수 없습니다.");
                Ui.Sound(SoundKind.Deny);
                return;
            }
            // 웨이브6 검수 B — 제거 대상 지정(32107): 센티넬과 교전 중 히어로→일상 전환 불가.
            if (W6TargetedBlocksFlip())
            {
                Say("제거 대상 지정: 센티넬과 교전 중이라 일상 형태로 전환할 수 없습니다.");
                Ui.Sound(SoundKind.Deny);
                return;
            }
            // v3.4 — SP//dr 4면: 활성 슈트 ↔ 페니 파커는 슈트 카드까지 함께 뒤집는다.
            if (IsSpDr) { W5FSpdrFlip(voluntary: true); return; }
            // 47023 외출 금지 — 자기 차례 히어로 전환 추가 비용(같은 종류 자원 2개).
            if (Form == Form.AlterEgo && !W84PayGroundedCost()) return;
            if (W114FormChangeBlocked()) return;        // Wave 11 구간 D — 잠행 모드 복귀 금지
            if (!W114PayFormChangeCost()) return;       // Wave 11 구간 D — 워라밸(61030) 추가 비용
            ApplyFormChange(voluntary: true);
        }

        /// <summary>
        /// v3.15.2 — 카드 효과로 형태를 바꾼다(01025 이중 인격).
        /// 원작 FAQ: 카드 능력에 의한 전환은 기본 행동의 '라운드당 1회' 제한을 쓰지 않는다.
        /// 다만 형태 변경을 막는 효과(꽁꽁 묶인 · 폐소공포증 · 위협인가 재앙인가)는 그대로 지킨다.
        /// 변신으로 발동하는 반응(쉬헐크 01019a 피해 2 · 스펙트럼 · 모이라 · 모조 등)을 모두 태운다.
        /// </summary>
        public bool ChangeFormByEffect()
        {
            // Wave 11 구간 C — 투옥됨(60150)·베어 허그(60164): 일상 형태로 바꿀 수 없다.
            if (Form == Form.Hero && W113CannotChangeForm())
            {
                Say("일상 형태로 바꿀 수 없습니다.");
                Ui.Sound(SoundKind.Deny);
                return false;
            }
            if (TiedUpInPlay)
            {
                Say("꽁꽁 묶인: 형태를 바꿀 수 없습니다.");
                Ui.Sound(SoundKind.Deny);
                return false;
            }
            // 폐소공포증(36030) 실물: "You cannot change forms." 양방향 금지.
            if (W64CannotChangeToHero())
            {
                Say("폐소공포증: 형태를 전환할 수 없습니다.");
                Ui.Sound(SoundKind.Deny);
                return false;
            }
            // v3.3 — 27134 "위협인가, 재앙인가?": 다음 턴 동안 형태를 바꿀 수 없다.
            if (Active != null && Active.SmFormLockedNextTurn)
            {
                Say("이번 턴에는 형태를 바꿀 수 없습니다.");
                Ui.Sound(SoundKind.Deny);
                return false;
            }
            // v3.15.10 — 12025 캐시 돌보기: 다음 턴이 끝날 때까지 형태를 바꿀 수 없다.
            if (Active != null && Active.V192FormLockedNextTurn)
            {
                Say("캐시 돌보기: 이번 턴에는 형태를 바꿀 수 없습니다.");
                Ui.Sound(SoundKind.Deny);
                return false;
            }
            if (W6TargetedBlocksFlip())
            {
                Say("제거 대상 지정: 센티넬과 교전 중이라 일상 형태로 전환할 수 없습니다.");
                Ui.Sound(SoundKind.Deny);
                return false;
            }
            if (IsSpDr) { W5FSpdrFlip(voluntary: false); return true; }
            // 47023 외출 금지 — 자기 차례(플레이어 단계) 히어로 전환이면 카드 효과 전환도 추가 비용을 낸다.
            if (Form == Form.AlterEgo && Phase == Phase.Player && !W84PayGroundedCost()) return false;
            if (W114FormChangeBlocked()) return false;  // Wave 11 구간 D — 잠행 모드 복귀 금지
            if (!W114PayFormChangeCost()) return false; // Wave 11 구간 D — 워라밸(61030) 추가 비용
            ApplyFormChange(voluntary: false);
            return true;
        }

        /// <summary>
        /// 형태를 실제로 뒤집고 변신 반응을 모두 처리한다 — 기본 변신(FlipForm)과
        /// 카드 효과 변신(ChangeFormByEffect)이 같은 경로를 쓴다(v3.15.2).
        /// RRG v1.8 FORM: 카드 능력이 형태를 바꾸게 하면 라운드 기본 자발적 전환
        /// 1회를 소모하지 않는다 — voluntary 일 때만 FormChangedThisRound 를 세운다.
        /// </summary>
        /// <summary>
        /// 구간12-14 — 형태 전환 뒤 공용 후속 훅. 2형태(ApplyFormChange)와
        /// 3형태(V192.ChangeHeroForm 등)가 같은 목록을 탄다. 전에는 3형태 경로가
        /// OnFormChanged·Wave2OnFormChanged·V192AfterFormChange만 불러 다른 팩의
        /// 「형태를 바꾼 뒤」 반응(W63~W116 등)이 앤트맨·와스프에게 뜨지 않았다.
        /// 호출 전에 Form/Size가 새 형태로 바뀌어 있어야 한다.
        /// </summary>
        internal void AfterFormChangeCommonHooks()
        {
            RefreshGrantedTraits();   // 구간12-12 — 옐로재킷 등 형태 의존 특성을 전환 즉시 새로고침
            OnFormChanged();
            W63AfterFormChanged();   // v3.12 정신 마비 — 일상으로 전환하면 버린다
            W64AfterFormChanged();   // v3.13 광전사의 광란 — 일상으로 전환하면 버린다
            W65AfterFormChanged();   // v3.14 속내 — 일상으로 전환하면 접촉을 따로 빼 둔다
            W81AfterFormChange(Active, Form == Form.AlterEgo);   // Wave 8 — 아이스 슬라이드·진정하기
            W82AfterFormChange(Active, Form == Form.AlterEgo);   // v3.16.9 — 시간적 전이·일리아나 라스푸틴
            W84AfterFormChange(Active, Form == Form.AlterEgo);   // v3.16.11 — 생존자 · 모이라 맥태거트 · 울버린
            W104AfterFormChange(Active, Form == Form.Hero);      // Wave 10 — 쉬헐크 강제 반응·법률 실무 일상 반응
            W105AfterFormChanged();                              // Wave 10 — 시그니처 선글라스·자비스
            W111AfterFormChanged(Active, Form == Form.Hero);     // Wave 11 — 마야 로페즈 난입(성향/기본 이벤트 탐색)
            if (!GameEnded) V192AfterFormChange();               // 2026-12-16 히어로 반응 전수조사 — 패기(12016)·기습(13014)·법을 집행하다(12031)·인내(13033)는 3형태/엔젤 경로에서만 제시돼 일반 히어로 형태 전환에서 안 떴다
            W114AfterFormChanged();                              // Wave 11 구간 D — 법을 집행하다(61018) 히어로 반응
            W116AfterFormChange(Active, Form == Form.Hero);      // Wave 11 구간 F — 닌자 훈련·화이트 타이거·핸드와의 과거 버리기
            Wave2OnFormChanged();
            Wave3OnFormChanged();   // v2.8 드랙스 복수 카운터 정리
            // v3.15 — 모조 1B: 아이덴티티가 뒤집히면 그 위협을 메인 음모로 옮긴다.
            if (IsMojoScenario) W66MoveCharacterThreat(Identity);
        }

        private void ApplyFormChange(bool voluntary)
        {
            Form = Form == Form.Hero ? Form.AlterEgo : Form.Hero;
            if (voluntary) FormChangedThisRound = true;
            AfterFormChangeCommonHooks();
            // v1.9.12 — 원작 공식 룰: 영웅 ↔ 일상 변신을 해도 상태이상(기절·혼란·강인함)은 그대로 남는다.
            //   (초기 버전에서 '형태를 바꾸면 기절/혼란이 사라진다'로 잘못 들어가 있던 코드를 제거했다.)
            Say(Form == Form.Hero
                ? $"변신! {HeroName} (히어로 형태, 손패 {MaxHandSize})"
                : $"{Josa.Euro(AlterName)} 돌아갑니다 (일상 형태, 손패 {MaxHandSize})");
            Ui.Animate(AnimKind.Transform, null, Form == Form.Hero ? "변신!" : AlterName);
            Ui.Sound(SoundKind.Transform);
            Ui.Refresh();

            // v3.14.1 — 38018 모이라 맥태거트: [[뮤턴트]] 일상 캐릭터가 히어로로 전환한 뒤 1장 드로우.
            if (Form == Form.Hero && !GameEnded) W65OfferMoira(Active);

            // 웨이브5 검수 A — 마일스 모랄레스(27030b): 일상 형태로 전환한 뒤의 선택 반응.
            if (Form == Form.AlterEgo && !GameEnded) SmMilesAlterResponse();

            // v3.0 — 스펙트럼: 히어로 면 '에너지 변환' · 일상 면 '동력 차단'.
            if (IsSpectrum && !GameEnded && !HeroTriggersBlocked)   // v3.5 27153
            {
                if (Form == Form.Hero) MtsHeroEnergyTransformation();
                else MtsPowerDown();
            }

            // 쉬헐크 — "이 정도도 못 들어?" 이 형태로 전환한 뒤 적 하나에게 피해 2
            // (공격 판정이 아니므로 경호(Guard) 하수인이 있어도 빌런을 고를 수 있다 — v1.8.2)
            if (Form == Form.Hero && HeroDef.Code == "01019a" && !GameEnded && !HeroTriggersBlocked && !IsTextBlanked(Identity))   // v3.5 27153 · 구간1 재검수 본문 무효
            {
                // v2.0.1 — 효과 창의 제목을 카드 이름만('쉬헐크')이 아니라 무엇으로 발동했는지 알 수 있게.
                // 2026-12-24 — 선택 반응이라 대상 선택 취소는 이 효과만 거절한 것이다.
                // 이중 인격 플레이 도중이어도 전체 롤백하지 않는다(드로우 후 취소 악용 방지).
                SuppressPlayCancelDepth++;
                Card target;
                try { target = PickEnemy("쉬헐크 - 히어로 효과", true, true, true); }
                finally { SuppressPlayCancelDepth--; }
                if (target != null)
                {
                    Say("이 정도도 못 들어?: 적 하나에게 피해 2점");
                    Ui.Animate(AnimKind.HeroStrike, target.Uid, "2");
                    Ui.Pause(240);
                    DealDamage(target, 2, false, "이 정도도 못 들어?", true);
                }
            }
            Ui.Refresh();
        }

        // ────────────────────────────────────────── 히어로 고유 능력

        /// <summary>캡틴 마블 재충전 — 에너지 1 소비 → 피해 1 치료 + 카드 1장.</summary>
        public void HeroSpecial()
        {
            using (EffectScope(Identity)) HeroSpecialCore();
        }

        private void HeroSpecialCore()
        {
            if (!RequirePlayerPhase()) return;
            if (W83IdentityTextBlanked) { Say("역병: 이번 빌런 페이즈까지 아이덴티티 본문이 없는 것으로 취급됩니다."); Ui.Sound(SoundKind.Deny); return; }
            // v3.7 (5-1) — 마일스 모랄레스의 베놈 블라스트·스파이더 위장은 '특수' 능력이라
            //  다른 카드의 지시로만 발동한다(직접 쓰기 버튼 제거).
            if (W91HeroSpecial()) return;             // v3.16.14 — 마리아 힐/닉 퓨리
            if (W95HeroSpecial()) return;             // Wave 9 — 블랙 팬서(슈리) 반응 안내
            if (W96HeroSpecial()) return;             // Wave 9 — 실크 센스 안내
            if (W97HeroSpecial()) return;             // Wave 9 — 팔콘(매의 눈은 반응)
            if (W101HeroSpecial()) return;            // Wave 10 — 티그라·헐클링
            if (W106HeroSpecial()) return;            // Wave 10 — 헤라클레스 속죄
            if (W111HeroSpecial()) return;            // Wave 11 — 데어데블 감각 덱 맨 위 플레이
            if (W115HeroSpecial()) return;            // Wave 11 구간 E — 루크 케이지 강제 반응 안내
            if (W117HeroSpecial()) return;            // Wave 11 구간 G — 무술의 달인 기 카운터 안내
            if (HeroDef != null && HeroDef.Code == "48001a") { W84RapidTeleport(); return; }   // 구간47 E1 — 모바일 빠른 순간이동
            if (HeroDef != null && HeroDef.Code == "49001a") { W84MagneticPull(); return; }    // 구간47 E1 — 모바일 자기 끌어당기기
            // UI 버튼 전수 점검(2026-12-26) — PC 버튼은 전용 메서드를 직접 부르는데 모바일
            // 영능(heroAbility) 경로에 연결이 없어 눌러도 "특별한 행동이 없습니다"만 나오던 4종.
            if (HeroDef != null && HeroDef.Code == "21031a") { MtsBattleMage(); return; }        // 아담 워록 전투 마법사
            if (HeroDef != null && HeroDef.Code == "25001a") { ValkyrieSenseDeath(); return; }   // 발키리 죽음의 감지
            if (HeroDef != null && HeroDef.Code == "26001a") { VisionFlipDensity("밀도 조작"); return; }   // 비전 밀도 조작
            if (HeroDef != null && HeroDef.Code == "45030a") { W82MagikPlayTop(); return; }      // 매직 덱 맨 위 플레이
            if (W65ChargeDeCard()) return;            // 구간35 E7 — 갬빗 카드 충전(모바일 경로)
            if (W65SkinContact()) return;             // 구간35 E7 — 로그 피부 접촉(모바일 경로)
            if (W64WeatherControlAbility()) return;   // v3.13 — 스톰 날씨 제어
            if (W71HeroSpecial()) return;             // v3.16 — 도미노의 교환
            if (W63HeroSpecial()) return;    // v3.12 — 사이클롭스 옵틱 블래스트
            if (W5FHeroSpecial()) return;   // v3.4 — 아이언하트 (버전 3) 최고 효율
            if (Wave3HeroSpecial()) return;
            if (Wave2HeroSpecial()) return;
            if (Wave1BHeroSpecial()) return;
            if (Wave1HeroSpecial()) return;
            if (HeroDef.Code != "01010a")
            {
                Say($"{Josa.Eun(HeroName)} 특별한 행동이 없습니다.");
                return;
            }
            if (Form != Form.Hero) { Say("재충전은 히어로 형태에서만 사용할 수 있습니다."); Ui.Sound(SoundKind.Deny); return; }
            // v3.15.17 — Limit once per 공용 게이트로 이관(RRG p.26-27). 차감은 결제 성공 뒤(옛 플래그 자리)에서 한다.
            if (!LimitUsage.CanUse(Cards.LimitRegistry.ForAbility("01010a", "rechannel"), Identity, Active)) { Say("재충전은 라운드당 1회만 사용할 수 있습니다."); Ui.Sound(SoundKind.Deny); return; }
            var energy = BuildPaymentOptions(null).Where(o => o.Type == "energy" || o.Type == "wild").ToList();
            if (energy.Count == 0) { Say("에너지 자원이 없습니다."); Ui.Sound(SoundKind.Bad); return; }
            var req = new PaymentRequest
            {
                Title = "재충전",
                Message = "에너지 자원 1개를 소비하고 피해 1점을 치료한 뒤 카드 1장을 뽑습니다.",
                Card = HeroDef,
                Cost = 1,
                RequireEnergy = true,
                EnergyNeeded = 1
            };
            req.Options.AddRange(energy);
            PaymentResult pay = Pay(req);
            if (pay == null || pay.Cancelled) return;
            ApplyPayment(pay, 1);
            LimitUsage.TryConsume(Cards.LimitRegistry.ForAbility("01010a", "rechannel"), Identity, Active);
            HeroAbilityUsed = true;
            Heal(Identity, 1);
            Say("재충전: 피해 1점 치료 + 카드 1장");
            DrawToHand(1);
            Ui.Refresh();
        }

        /// <summary>토니 스타크 퓨처리스트 — 덱 맨 위 3장 중 1장을 손에.</summary>
        public void Futurist()
        {
            if (!RequirePlayerPhase()) return;
            if (Form != Form.AlterEgo) { Say("퓨처리스트는 일상 형태에서만 사용할 수 있습니다."); Ui.Sound(SoundKind.Deny); return; }
            // v3.15.17 — Limit once per 공용 게이트로 이관(RRG p.26-27).
            if (!LimitUsage.CanUse(Cards.LimitRegistry.ForAbility("01029b", "futurist"), Identity, Active)) { Say("퓨처리스트는 라운드당 1회만 사용할 수 있습니다."); Ui.Sound(SoundKind.Deny); return; }
            // 구간7 결정 — 덱 확인은 있는 것까지만 본다(재셔플해 마저 보지 않음).
            var peek = TakeTopPlayerCards(3);
            if (peek.Count == 0) { Say("덱이 비어 있습니다."); return; }
            // 카드 확인 창에서 카드를 직접 눌러 가져간다(v1.8.2)
            var p = new ChoicePrompt
            {
                Title = "카드 확인!",
                PreviewCode = "01029b",
                Cancelable = false, CancelLabel = null   // 2026-12-24 — 가져갈 카드를 반드시 고른다
            };
            foreach (Card c in peek) p.Add(c.Name, c);
            int pick = Choose(p);
            if (pick < 0) pick = 0;
            Card take = (Card)p.Options[pick].Tag;
            var rest = peek.Where(c => c != take).ToList();
            // v3.13.3 — "나머지는 버린다"는 동시에 버리는 것이므로 플레이어가 버릴 순서를 정한다.
            //  (마지막에 버린 카드가 버린 더미 맨 위에 온다 — 스타크 타워·버린 더미 맨 위를 보는 카드에 영향.)
            var order = new List<Card>();
            while (rest.Count > 1)
            {
                var po = new ChoicePrompt
                {
                    Title = "퓨처리스트 — 버릴 순서",
                    Message = "먼저 버릴 카드를 고르세요. (마지막에 버리는 카드가 버린 더미 맨 위에 옵니다)",
                    PreviewCode = "01029b",
                    Cancelable = false, CancelLabel = null   // 2026-12-24 — 버릴 순서를 반드시 고른다
                };
                foreach (Card c in rest) po.Add(c.Name, c);
                int oi = Choose(po);
                if (oi < 0 || oi >= rest.Count) oi = 0;
                order.Add(rest[oi]);
                rest.RemoveAt(oi);
            }
            order.AddRange(rest);
            take.Zone = Zone.Hand;
            EnterHand(Active, take);
            Say($"퓨처리스트: {Josa.Eul(take.Name)} 손에 넣습니다.");
            foreach (Card c in order)
            {
                // 덱에서 버리는 카드 — 거울의 미로 강제 난입 공용 경로를 거친다.
                if (!DiscardFromPlayerDeck(Active, c))
                    Say($"퓨처리스트: {Josa.Eul(c.Name)} 버립니다.");
            }
            // v3.15.17 — Limit once per 공용 게이트로 이관(RRG p.26-27).
            LimitUsage.TryConsume(Cards.LimitRegistry.ForAbility("01029b", "futurist"), Identity, Active);
            FuturistUsed = true;
            Ui.Refresh();
        }

        /// <summary>캐럴 댄버스 사령관 — 카드 1장 드로우.</summary>
        public void AlterEgoSpecial()
        {
            using (EffectScope(Identity)) AlterEgoSpecialCore();
        }

        private void AlterEgoSpecialCore()
        {
            if (!RequirePlayerPhase()) return;
            if (W83IdentityTextBlanked) { Say("역병: 이번 빌런 페이즈까지 아이덴티티 본문이 없는 것으로 취급됩니다."); Ui.Sound(SoundKind.Deny); return; }
            if (W91AlterEgoSpecial()) return;   // v3.16.14 — 마리아 힐/닉 퓨리
            if (W98AlterEgoSpecial()) return;   // Wave 9 — 버키 반스 사이버네틱 강화
            if (W95AlterEgoSpecial()) return;   // Wave 9 — 슈리 발명가
            if (W96AlterEgoSpecial()) return;   // Wave 9 — 신디 문 일상 행동
            if (W97AlterEgoSpecial()) return;   // Wave 9 — 샘 윌슨 같은 깃털의 새들
            if (W101AlterEgoSpecial()) return;  // Wave 10 — 그리어 넬슨·테디 올트먼
            if (W106AlterEgoSpecial()) return;  // Wave 10 — 헤라클레스 과업 공개
            if (W111AlterEgoSpecial()) return;  // Wave 11 — 에코 일상 난입 안내(형태 전환 훅이 본체)
            if (W114AlterEgoSpecial()) return;  // Wave 11 구간 D — 잠행 모드(61001b)
            if (W115AlterEgoSpecial()) return;  // Wave 11 구간 E — 버스타인 프로세스 찾기
            if (W117AlterEgoSpecial()) return;  // Wave 11 구간 G — 대니 랜드 명상([[테크닉]] 탐색)
            if (W65ThiefExtraordinaire()) return;   // 구간35 E7 — 레미 르보 뛰어난 도둑(모바일 경로)
            if (W84IsJubilee(Active) && Form == Form.AlterEgo) { W84MallRat(); return; }   // 구간46 E11 — 몰 타운 모바일 경로
            if (AlterDef != null && AlterDef.Code == "48001b") { W84KurtSearchBamf(); return; }   // 구간47 E1 — 모바일 밤프! 찾기
            // UI 버튼 전수 점검(2026-12-26) — PC 버튼 전용 메서드라 모바일 일상 영능
            // (alterAbility) 경로에 연결이 없어 눌러도 아무 일도 없던 4종.
            if (AlterDef != null && AlterDef.Code == "21031b") { MtsWarlockCleanse(); return; }       // 아담 워록 생명의 화신
            if (AlterDef != null && AlterDef.Code == "23001b") { WmAlterAction(); return; }           // 제임스 로즈
            if (AlterDef != null && AlterDef.Code == "25001b")
            {
                if (Form != Form.AlterEgo) { Say("\"오늘은 아니야.\"는 일상 형태에서만 사용할 수 있습니다."); Ui.Sound(SoundKind.Deny); return; }
                ValkyrieNotToday(); return;        // 브룬힐데 오늘은 아니야
            }
            if (AlterDef != null && AlterDef.Code == "27001b")
            {
                if (Form != Form.AlterEgo) { Say("그웬 스테이시의 행동은 일상 형태에서만 사용할 수 있습니다."); Ui.Sound(SoundKind.Deny); return; }
                SmGhostSpiderAlterAbility(); return;   // 그웬 스테이시 멀티버스
            }
            if (W63AlterEgoSpecial()) return;   // v3.12 스콧 서머스 끊임없는 훈련
            if (W74AlterEgoSpecial()) return;   // v3.16.3 로라 키니(슁크!) · 웨이드 윌슨(네 번째 벽)
            if (W73AlterEgoSpecial()) return;   // v3.16.2 사일록(사이오닉 현현) · 엔젤(재생)
            if (W71AlterEgoSpecial()) return;   // v3.16 니나 서먼의 교환
            if (W5FAlterEgoSpecial()) return;   // v3.4 노바 · 아이언하트 · SP//dr
            // 구간30 E6 — 키티 프라이드 위상 제어(모바일 alterAbility 경로 포함).
            if (IsShadowcat && Form == Form.AlterEgo) { W6PhaseControl(); return; }
            // v2.7 — 그루트 '급성장' · 로켓 '만지작거리기'.
            if (HeroDef != null && HeroDef.Code == "16001a") { GmwGrootGrowthSpurt(); return; }
            if (HeroDef != null && HeroDef.Code == "16029a") { GmwRocketTinker(); return; }
            if (Wave3AlterEgoSpecial()) return;   // v2.8 피터 퀼 · 가모라
            if (Wave2AlterEgoSpecial()) return;   // v3.13.3 호크아이 '애착 무기'(04001b)
            if (Wave1BAlterEgoSpecial()) return;
            if (Wave1HeroSpecial()) return;
            if (AlterDef.Code == "01029b")
            {
                Futurist();
                return;
            }
            if (AlterDef.Code != "01010b")
            {
                Say($"{Josa.Eun(AlterName)} 특별한 행동이 없습니다.");
                return;
            }
            if (Form != Form.AlterEgo) { Say("사령관은 일상 형태에서만 사용할 수 있습니다."); Ui.Sound(SoundKind.Deny); return; }
            // v3.15.17 — Limit once per 공용 게이트로 이관(RRG p.26-27).
            if (!LimitUsage.CanUse(Cards.LimitRegistry.ForAbility("01010b", "commander"), Identity, Active)) { Say("사령관은 라운드당 1회만 사용할 수 있습니다."); Ui.Sound(SoundKind.Deny); return; }
            LimitUsage.TryConsume(Cards.LimitRegistry.ForAbility("01010b", "commander"), Identity, Active);
            HeroAbilityUsed = true;
            // v2.0 Phase 3 (4.3 G) — "플레이어 1명을 골라 카드 1장을 뽑게 합니다"
            if (PlayerCount > 1)
            {
                PlayerState tgt = ChooseOnePlayer("사령관 — 카드 1장을 뽑을 플레이어",
                    "플레이어 1명을 골라 카드 1장을 뽑게 합니다.");
                if (tgt == null) tgt = Active;
                Say($"사령관: {Josa.Iga(tgt.Label)} 카드 1장을 뽑습니다.");
                DrawFor(tgt, 1);
            }
            else
            {
                Say("사령관: 카드 1장 드로우");
                DrawToHand(1);
            }
            Ui.Refresh();
        }

        // ────────────────────────────────────────── 동료 행동

        public int AllyAtkBonus(Card ally)
        {
            int v = 0;
            if (ally.Attachments.Any(a => a.Def.Code == "01074")) v += 1;
            // 2026-12-24 전수조사 구간2: 선두 지휘는 동료를 조종하는 플레이어 기준으로 적용한다
            //   (활성 플레이어가 아니어도 그 플레이어의 동료에게 붙는다).
            v += (ControllerOf(ally) ?? Active).LeadFromTheFront;
            v += Wave1AllyAtkBonus(ally);
            if (ally.Def.Code == "10013") v += ally.Damage;   // 쉬헐크 — 피해 토큰 1개당 공격력 +1
            v += ally.TempAtk;
            v += V192AllyAtkBonus(ally);      // v1.9.2
            v += Wave3AllyAtkBonus(ally);     // v2.8 레이저 블래스터
            v += MtsAllyAtkBonus(ally);       // v3.0 영감 · 마이티 어벤져스
            v += Wave4AllyAtkBonus(ally);      // v3.1 비전 비비안(밀집)
            v += HoodAtkBonus(ally);           // v3.1 뒷골목 아지트
            v += W5FAllyAtkBonus(ally);        // v3.4 VEN#m · 스노우가드
            if (ally.Def.Code == "31015") v += V35NoirX(ally) + 1;   // v3.5 스파이더맨 누아르 — 인쇄 X(-1 대신 장착한 뒷면 카드 수)
            if (ally.Attachments.Any(a => a.Def != null && a.Def.Code == "32043" && !IsTextBlanked(a))) v += 1;   // v3.9 공격 훈련 +1
            if (ally.Attachments.Any(a => a.Def != null && a.Def.Code == "33015" && !IsTextBlanked(a))) v += 1;   // 웨이브6 검수 — 데인저 룸 훈련 공격 +1
            // v3.15.12 — 에너지 창(22032, +2) · 보조 무기(23035, +1) · 22029 가모라 +1
            if (ally.Attachments.Any(a => a.Def != null && a.Def.Code == "22032" && !IsTextBlanked(a))) v += 2;
            if (ally.Attachments.Any(a => a.Def != null && a.Def.Code == "22030" && !IsTextBlanked(a))) v += 1;   // 치명적인 무기 인쇄 +1 ATK (2026-12-17 전수 대조)
            if (ally.Attachments.Any(a => a.Def != null && a.Def.Code == "23035" && !IsTextBlanked(a))) v += 1;
            v += W71SidearmAtkBonus(ally);   // v3.16 보조 무기(40030, 재판)
            v += W74AllyAtkBonus(ally);       // v3.16.3 케이블 — 가속 토큰당 공격 +1
            v += Wave4BGamoraBonus(ally);
            v += W6MansionAtkBonus(ally);   // 웨이브6 검수 C — 안뜰(32129b) 각 캐릭터 공격 +1
            v += W83AllyStatBonus(ally, true);   // 웨이브8 검수 — 필사의 수단(45176)
            v += W95StatBonus(ally);             // Wave 9 — 오코예 단계 보정
            v += W115AllyAtkBonus(ally);         // Wave 11 구간 E — 미스티 나이트·헐크 분노·의로운 목적
            v += W64WeatherAtkMod(ally);
            if (HasTrait(ally, "Aerial") && SideSchemes.Any(s => s.Def != null && s.Def.Code == "50140" && !IsTextBlanked(s))) v += 1; // 구간50 E4 하늘의 지배자         // 구간34 E6 — 뇌우/눈보라 각 캐릭터 보정은 AllyAtk 값에도 반영
            return v;
        }

        public int AllyThwBonus(Card ally)
        {
            int v = 0;
            if (ally.Attachments.Any(a => a.Def.Code == "01074")) v += 1;
            v += (ControllerOf(ally) ?? Active).LeadFromTheFront;   // 선두 지휘: 조종 플레이어 기준(위 AllyAtkBonus 참조)
            if (ally.Def.Code == "01059") v += VisibleSideSchemes().Count;   // 제시카 존스 — 구간11 재검수 B: 3B·타시간대 제외
            v += ally.TempThw;
            v += V192AllyThwBonus(ally);      // v1.9.2
            v += Wave3AllyThwBonus(ally);     // v2.8 가디언즈의 지도자 · 통신 이식 장치
            v += MtsAllyThwBonus(ally);       // v3.0 영감 · 마이티 어벤져스
            v += Wave4AllyThwBonus(ally);      // v3.1 비전 비비안(비실체)
            v += HoodThwBonus(ally);           // v3.1 비밀 아지트
            v += W5FAllyThwBonus(ally);        // v3.4 VEN#m · 스노우가드
            if (ally.Def.Code == "31015") v += V35NoirX(ally) + 1;   // v3.5 스파이더맨 누아르 — 인쇄 X
            v += W66FriendlyThwBonus();   // v3.15 M은 모조(범죄)
            if (ally.Attachments.Any(a => a.Def != null && a.Def.Code == "33015" && !IsTextBlanked(a))) v += 1;   // 웨이브6 검수 — 데인저 룸 훈련 저지 +1
            if (ally.Attachments.Any(a => a.Def != null && a.Def.Code == "34016" && !IsTextBlanked(a))) v += 1;   // 웨이브6 재검사(34) — 임무 훈련 저지 +1
            v += W71UncannyThwBonus(ally);   // v3.16 언캐니 엑스포스(40022)
            v += W74AllyThwBonus(ally);        // v3.16.3 케이블 — 가속 토큰당 저지 +1
            v += W83AllyStatBonus(ally, false);   // 웨이브8 검수 — 필사의 수단(45176)
            v += W95StatBonus(ally);             // Wave 9 — 오코예 단계 보정
            v += W115AllyThwBonus(ally);         // Wave 11 구간 E — 제시카 존스·미스티 나이트·의로운 목적
            return v;
        }

        public int AllyAtk(Card ally) => Math.Max(0, (ally.Def.Code == "40130" ? W72HopeStat(true) : ally.Def.Atk) + AllyAtkBonus(ally) - W66FriendlyAtkPenalty() + W84AllyStatBonus(ally, true) + W97SpectrumBonus(ally, true));   // v3.15 법과 질서 / v3.16.1 호프 서머스 / v3.16.11 갬빗 X / Wave 9 스펙트럼
        public int AllyThw(Card ally) => Math.Max(0, (ally.Def.Code == "40130" ? W72HopeStat(false) : ally.Def.Thw) + AllyThwBonus(ally) + W84AllyStatBonus(ally, false) + W97SpectrumBonus(ally, false));

        /// <summary>v3.5 — 31015 스파이더맨 누아르의 X(뒷면으로 장착된 카드 수).</summary>
        public int Wave5NoirX(Card ally) => V35NoirX(ally);

        public void AllyAttack(Card ally)
        {
            AllyAttack(ally, null);
        }

        /// <summary>동료 공격. target 을 미리 고르면 확인 창 없이 바로 그 적을 친다(보드 직접 조작).</summary>
        public void AllyAttack(Card ally, Card target)
        {
            LogAction("ally-attack", ally, target);
            if (!RequirePlayerPhase()) return;
            if (ally == null || !Play.Contains(ally)) return;
            if (ally.Def.Kind != CardType.Ally) return;
            // 봇 검수 — '의원 찾기'에 붙은 로버트 켈리는 조종자가 없어 기본 행동을 할 수 없다.
            if (ally.Def.Code == "32066" && ally.Host != null)
            { Say("로버트 켈리는 아직 어느 플레이어의 조종도 아닙니다."); Ui.Sound(SoundKind.Deny); return; }
            if (ally.Exhausted) { Say($"{Josa.Iga(ally.Name)} 이미 소진되었습니다."); Ui.Sound(SoundKind.Deny); return; }
            // 기절 — 공격 대신 기절을 제거하고 소진된다(v1.8.3, 원작 룰).
            if (ally.Stunned)
            {
                ally.Status &= ~Status.Stunned;
                ally.Exhausted = true;
                Say($"{Josa.Eun(ally.Name)} 기절 상태라 공격하지 못하고 기절을 제거합니다.");
                Ui.Animate(AnimKind.Status, ally.Uid, "기절!");
                Ui.Sound(SoundKind.Deny);
                Ui.Refresh();
                return;
            }
            // Wave 10 — 얽혀 버림(56181) 강제 난입: 공격 대신 이 카드를 버리고 소진된다.
            if (W103TryTangledUp(ally))
            {
                ally.Exhausted = true;
                Ui.Refresh();
                return;
            }
            // 웨이브5 재검사 — 와스프(29034)는 경호를 무시하고, 폭탄(29033)는 적 각각에게 나눈다.
            // 웨이브6 검수 A — 섀도우캣 동료(32002)는 자기 공격에서 경호를 무시한다.
            bool waspAlly = (ally.Def.Code == "29034" || ally.Def.Code == "32002") && !IsTextBlanked(ally);
            bool bombshellAlly = ally.Def.Code == "29033" && !IsTextBlanked(ally);
            // 구간40 E3 — 손아귀가 있으면 호프(40130)는 스트라이프만 공격할 수 있다.
            bool hopeOnlyStryfe = ally.Def.Code == "40130" &&
                SideSchemes.Any(x => x.Def != null && x.Def.Code == "40168a" && !IsTextBlanked(x));
            if (target == null)
            {
                // 구간11 재검수 C — 폭탄 대표 대상도 같은 시간대에서 고른다.
                target = bombshellAlly ? (Villain ?? Minions.FirstOrDefault(m => KangCardInActiveZone(m)))
                    : PickEnemy("공격 대상", true, !hopeOnlyStryfe, waspAlly);
                if (target == null) return;
            }
            else if (!Enemies.Contains(target))
            {
                return;
            }
            if (hopeOnlyStryfe && target != Villain)
            {
                Say("스트라이프의 손아귀: 호프 서머스는 스트라이프만 공격할 수 있습니다.");
                Ui.Sound(SoundKind.Deny);
                return;
            }
            // 구간11 재검수 C — 미리 고른 대상이 다른 시간대 하수인이면 막는다.
            if (!KangCardInActiveZone(target))
            { Say("다른 시간대의 적은 공격할 수 없습니다."); Ui.Sound(SoundKind.Deny); return; }
            if (W115CannotBeAttacked(target)) { Say("독기 어린 속삭임: [[서펜트 소사이어티]] 하수인은 공격받을 수 없습니다."); Ui.Sound(SoundKind.Deny); return; }   // Wave 11 구간 E
            // Wave 9 — 삼각관계(55062): 장착된 동료는 빌런을 공격할 수 없다.
            if (target == Villain && ally.Attachments.Any(a => a.Def != null && a.Def.Code == "55062" && !IsTextBlanked(a)))
            {
                Say("삼각관계: 장착된 동료는 빌런을 공격할 수 없습니다.");
                Ui.Sound(SoundKind.Deny);
                return;
            }
            // 도발(07035) — 파일드라이버 외 빌런은 공격할 수 없다(보드 직접 클릭 포함).
            if (CrewAttackBlocked(target)) { Ui.Sound(SoundKind.Deny); return; }
            if (W84AllyCannotAttack(target))
            {
                Say("셀린: 동료는 셀린을 공격할 수 없습니다.");
                Ui.Sound(SoundKind.Deny);
                return;
            }
            if (W84ShawCannotBeAttacked(target))
            {
                Say("세바스찬 쇼: 이번 단계 다시 공격받을 수 없습니다.");
                Ui.Sound(SoundKind.Deny);
                return;
            }
            // 웨이브6 검수 B — 미스티크(32080)가 플레이에 있으면 동료도 빌런을 공격할 수 없다.
            if (target == Villain && W6MystiqueBlocksVillain)
            {
                Say("미스티크: 그녀가 플레이에 있는 동안에는 빌런을 공격할 수 없습니다.");
                Ui.Sound(SoundKind.Deny);
                return;
            }
            // v1.8.5 — 경호 하수인이 있으면 동료도 빌런을 직접 공격할 수 없다.
            // 전수조사 구간9 — 렉킹 크루 비활성 빌런도 경호가 막는다(공식 재정).
            if ((target == Villain || IsCrewVillain(target)) && !waspAlly && !bombshellAlly &&
                (GuardMinionInPlay || (W73IgnoresGuardPatrol && Minions.Any(m => (m.EngagedWith == null || m.EngagedWith == Active) && MinionHasGuard(m)))))   // 구간40 E5 — 사일록 본인만 무시, 동료는 경호에 막힌다
            {
                Say("경호 하수인과 교전 중이라 빌런을 공격할 수 없습니다. 하수인을 먼저 처리해야 합니다.");
                Ui.Sound(SoundKind.Deny);
                return;
            }
            // v2.8 — 드랙스(동료, 18019)는 하수인을 공격할 수 없다.
            if (ally.Def.Code == "18019" && target.Def.Kind == CardType.Minion)
            {
                Say("드랙스(동료)는 하수인을 공격할 수 없습니다. 다른 대상을 고르세요.");
                Ui.Sound(SoundKind.Deny);
                return;
            }
            // 웨이브4 재검사(발키리) — 토르(25013) 난입: 플레이어와 교전 중인 하수인을
            // 공격할 때 [energy] 1개를 소비하면 그 플레이어와 교전 중인 하수인 각각에게
            // 이 공격을 원하는 순서로 처리한다. (전에는 클릭 행동으로 따로 처리해 결과
            // 피해·기절·기본 공격 보너스가 빠졌다.)
            bool thorSweep = false;
            PlayerState thorEngagedPlayer = null;
            if (ally.Def.Code == "25013" && target != null && target.Def != null &&
                target.Def.Kind == CardType.Minion && target.EngagedWith != null && !IsTextBlanked(ally) &&
                Minions.Count(m => m.EngagedWith == target.EngagedWith) > 1)
            {
                var enOpts = BuildPaymentOptions(null).Where(o => o.Type == "energy" || o.Type == "wild").ToList();
                if (enOpts.Count > 0)
                {
                    var pThor = new ChoicePrompt
                    {
                        Title = "토르",
                        Message = "[energy] 자원 1개를 소비해 그 플레이어와 교전 중인 하수인 각각에게 이 공격을 처리할까요?",
                        PreviewCode = "25013",
                        Mode = ChoiceMode.Interrupt,
                        CancelLabel = "넘어간다"
                    };
                    pThor.Add("소비한다 — 교전 중인 하수인 각각에게 공격");
                    if (Choose(pThor) == 0)
                    {
                        var reqThor = new PaymentRequest { Title = "토르", CardKo = "토르", Message = "[energy] 자원 1개를 소비하세요.", Cost = 1, RequireEnergy = true, EnergyNeeded = 1 };
                        reqThor.Options.AddRange(enOpts);
                        PaymentResult payThor = Pay(reqThor);
                        if (payThor != null && !payThor.Cancelled && payThor.HasType("energy"))
                        {
                            ApplyPayment(payThor, 1);
                            thorSweep = true;
                            thorEngagedPlayer = target.EngagedWith;
                        }
                    }
                }
            }
            if (!W105BrotherAdditionalCost(target)) return;   // Wave 10 — 형제 대 형제(58027) 그림 리퍼 공격 추가 비용
            W105BeforeFriendlyAttack(ally);                   // Wave 10 — 십자포화(58030) 선언 직후 피해 1
            W106OfferDeathcry(ally);                          // Wave 10 — 데스크라이(59018) 선언 직후
            // v3.8 — 동료 공격에도 머신 맨(26022)의 자원 보너스가 붙는다.
            int atk = AllyAtk(ally) + V192SWAllyBonus(ally, "attack") + V38MachineManBoost(ally) + W84OfferHusk(ally) + W84OfferSynch("공격") + W99AllyAttackBonus(ally);   // 구간46 E4 — 싱크 동료 기본 공격   // v3.16.11 — 허스크 · Wave 9 업소빙 맨/위압적인 힘
            atk += W101IronLadBonus(ally, "atk");             // Wave 10 — 아이언 래드(56052) 공격 합산
            atk += W105OfferUnifiedStrike(ally, true);        // Wave 10 — 합동 공격(58020) 히어로 소진 합산
            atk += W111BasicPowerBonus(ally, true);           // Wave 11 — 스틱 난입(+1 소진 / -1 준비)
            atk += W116AllyBasicPowerBonus(ally, "공격");     // Wave 11 구간 F — 블랙 캣 악당 부스트·문드래곤 +X
            atk += W64BasicAttackBonus(ally, target);         // v3.13 주빌리 표적 +2
            atk += W64OfferLeadershipSkill(ally, true);       // v3.13 리더십 스킬
            int w64ExtraConseq = 0;
            atk = W64HavokAttack(ally, ref atk, out w64ExtraConseq);   // v3.13 하복
            atk = W64OfferPsylocke(ally, atk, target);        // v3.13 사일록
            atk += W65BishopAttackBonus(ally);                // v3.14 비숍 — 에너지 카운터를 모두 제거해 +2씩
            atk += W65GambitAllyAttackBonus(ally, target);    // v3.14 갬빗(로그 팩) — 전하 1개로 피해 1
            atk += W71OutlawAttackBoost(ally);               // v3.16 아웃로(40039) — 공격 시 덱 맨 위를 버려 보정
            atk = W74ShatterstarAttack(ally, target, atk);    // v3.16.3 섀터스타 — 하수인과 교전 / 이미 교전이면 +1
            atk = W74OfferSisterlyBond(ally, "공격", atk);      // v3.16.3 자매의 유대 — 허니 배저에게 X-23의 공격을 더한다
            atk = W73OfferSoaringAcrobatics(ally, "공격", atk);   // 구간41 E5 — 곡예 비행 동료 기본 공격
            atk += W81SharkGirlAtkBonus(ally, target);          // Wave 8 — 샤크걸: 대상 업그레이드마다 +1
            atk += W82OfferGoldballs(ally);                     // v3.16.9 — 골드볼즈: 덱 위 최대 3장 버리기

            atk = Wave3OfferTargetPractice(ally, atk);   // v2.8 사격 연습
            // v2.7 — 로켓 라쿤(동료 16019): 하수인 공격 +3 · 압살.
            if (ally.Def.Code == "16019" && target.Def.Kind == CardType.Minion)
            {
                atk += 3;
                Say("로켓 라쿤: 하수인 공격 +3 (압살)");
            }
            if (!PayWonderManCost(ally)) return;
            // v1.9.3 — 최후의 저항(15029): 이번 공격 +3, 공격이 끝나면 그 동료를 버린다.
            atk += V193OfferLastStand(ally);
            if (ally.Def.Code == "09014" && ally.Counters > 0)   // 아이언 피스트 — 신비 카운터
            {
                var pif = new ChoicePrompt
                {
                    Title = "아이언 피스트",
                    Message = $"신비 카운터를 1개 제거하고 그 적을 기절시키고 피해 1점을 더 줄까요? (남은 카운터 {ally.Counters})",
                    PreviewCode = "09014",
                    Mode = ChoiceMode.Interrupt,
                    CancelLabel = "넘어간다"
                };
                pif.Add("사용한다 — 기절 + 피해 1");
                if (Choose(pif) == 0)
                {
                    ally.Counters--;
                    AddStatus(target, Status.Stunned, "기절");
                    // v3.14.3 — 원문: "remove 1 mystic counter → stun that enemy and deal 1 damage to it."
                    //   피해 1은 공격력에 더하지 않고 별도 피해로 준다.
                    Say($"아이언 피스트: 신비 카운터 1개 → 기절, 피해 1 (남은 {ally.Counters})");
                    DealDamage(target, 1, false, "아이언 피스트", true);
                    if (target == null || !Enemies.Contains(target))
                    {
                        ally.Exhausted = true;
                        Say($"아이언 피스트: 별도 피해로 적이 격파되어 공격을 진행하지 않습니다.");
                        Wave2AfterAllyAction(ally, "attack", null);
                        W63ConsumePsychicKicker(ally);   // 구간33 E6 — 기본 공격 개시로 소비
                        Ui.Refresh();
                        return;
                    }
                }
            }
            if (!W94PayDividedLoyalties(ally)) return;   // v3.16.14 — 분열된 충성(50173) 자원 1
            ally.Exhausted = true;
            // v3.12 더스트 — 하수인을 공격할 때 플레이 영역의 각 하수인을 공격한다.
            // 웨이브6 검수 — 난입은 선택이라 쓸지 묻는다.
            if (ally.Def.Code == "33012" && target != null && target.Def != null && target.Def.Kind == CardType.Minion &&
                !IsTextBlanked(ally) && Minions.Count > 1)
            {
                var dp = new ChoicePrompt
                {
                    Title = ally.Name,
                    Message = "플레이 영역의 각 하수인을 공격할까요? (결과 피해 +1)",
                    PreviewCode = "33012",
                    Mode = ChoiceMode.Interrupt,
                    CancelLabel = "넘어간다"
                };
                dp.Add("사용한다 — 각 하수인 공격");
                if (Choose(dp) == 0)
                {
                    W63DustSweep(ally);
                    W63ConsumePsychicKicker(ally);   // 구간33 E6 — 기본 공격 1회 소비
                    Ui.Refresh();
                    return;
                }
            }
            atk += SmOfferDumDum(ally, "공격");   // v3.3 덤덤 듀건
            // v3.12 혼선(33033) — 장착된 하수인에게 기본 공격할 때는 공격력 대신 저지를 쓴다.
            if (target != null && target.Def != null && target.Def.Kind == CardType.Minion &&
                target.Attachments.Any(a => a.Def != null && a.Def.Code == "33033" && !IsTextBlanked(a)))
            {
                atk = AllyThw(ally);
                Say($"어리둥절하게 만들기: {Josa.Eun(ally.Name)} 공격력 대신 저지({atk})를 사용합니다.");
            }
            Say($"{ally.Name} 공격 (공격력 {atk})");
            Ui.Animate(AnimKind.Strike, target.Uid, atk.ToString(), ally.Uid);
            Ui.Pause(260);            // v2.7 — 로켓 라쿤(동료 16019)의 하수인 공격은 압살을 얻는다.
            bool rocketOverkill = (ally.Def.Code == "16019" && target != null && target.Def.Kind == CardType.Minion)
                || ally.Attachments.Any(a => a.Def.Code == "17019" && !IsTextBlanked(a))   // v2.8 레이저 블래스터 — 압살
                || (ally.Def.Code == "29023" && ally.Counters == 1 && !IsTextBlanked(ally))   // 웨이브5 재검사 — 스노우가드 변화 1: 압살
                || W93AttackOverkill(ally) || W99AllyOverkill(ally);   // v3.16.14 — 사라 가르자 압살 · Wave 9 타이타니아
            // v3.0 — 마벨 보이(관통·원거리) · 호건(관통)
            bool mtsRanged = false;
            // v3.15.17 — 마벨 보이 강화는 Mts.cs 안에서 미리 강인함을 벗기므로(Mts.cs는 다른 작업 범위),
            //   그 전 장수를 여기서 저장해 두고 최종 피해가 0이면 아래에서 되돌린다.
            int toughBeforeMarvelBoy = SnapshotToughCards(target);
            atk = MtsMarvelBoyBoost(ally, target, atk, ref mtsRanged);
            // v3.15.17 — 호건·울버린식 관통 부여는 StrikeAndRetaliate 에 넘긴다
            //   (미리 벗기면 0피해 공격에서도 강인함이 날아간다 — RRG Piercing p.32).
            bool allyPiercing = (ally.Def.Code == "21192" && !IsTextBlanked(ally)) || (ally.Def.Code == "32092" && !IsTextBlanked(ally)) || W6AllyAttackPiercing(ally)
                || (ally.Def.Code == "44015" && !IsTextBlanked(ally)) || W99AllyPiercing(ally)   // Wave 9 — 타이타니아   // 웨이브7 검수(44) — 키드풀 자기 공격 관통   // 웨이브6 검수 B — 울프스베인 관통
                || W105AllyPiercing(ally);   // Wave 10 — 소드맨(58022) 관통
            bool w98AllyRanged = mtsRanged;   // Wave 9 — 밤비노·보조 무기 난입
            atk = W98OfferBasicAttackInterrupts(ally, atk, ref rocketOverkill, ref allyPiercing, ref w98AllyRanged);
            MtsAttackRangedOnce = w98AllyRanged;
            // v3.12 마블 걸 — 하수인을 공격할 때 메인 음모에서 인쇄 암약 수치만큼 위협 제거.
            if (ally.Def.Code == "34015" && !IsTextBlanked(ally) && target != null && target.Def != null && target.Def.Kind == CardType.Minion && !GameEnded)
            {
                int x = target.Def.Sch;
                if (x > 0 && Threat > 0)
                {
                    // 웨이브6 재검사(34) — 선택 난입이고, 기본 저지가 아니므로 Direct로 제거한다.
                    var pmg = new ChoicePrompt
                    {
                        Title = ally.Name,
                        Message = $"마블 걸이 하수인을 공격합니다. 메인 음모에서 위협 {x}를 제거할까요?",
                        PreviewCode = "34015",
                        CancelLabel = "넘어간다"
                    };
                    pmg.Add("난입 사용 — 위협 제거");
                    if (Choose(pmg) == 0)
                    {
                        Say($"마블 걸: 하수인을 공격해 메인 음모에서 위협 {x}를 제거합니다.");
                        RemoveThreat(MainScheme, x, ally.Name, ThreatRemovalSource.Direct);
                    }
                }
            }
            // v3.15.16 — 파워 글러브(12017) 장착 스냅샷: 보복으로 동료가 격파되면 장착물이 동료와
            //   함께 버려져 V192AfterAllyAction의 장착 검사가 실패한다. 공격 직전 장착 여부를
            //   보복 피해 전에 확정해 둔다(사용자 결정 2026-12-12: 보복으로 쓰러져도 "공격한 뒤" 반응 해결).
            bool glovesAttached = ally.Attachments.Any(a => a.Def.Code == "12017" && !IsTextBlanked(a))
                || (ally.Host != null && ally.Host.Def.Code == "12017" && !IsTextBlanked(ally.Host));
            // v3.15.16 — 헐크 스냅샷: 위 파워 글러브와 같은 이유 — 보복으로 쓰러져도 "공격한 뒤"
            //   강제 반응은 격발된다(사용자 결정 2026-12-12; RRG p.13 7~8단계 — 격발 조건은
            //   공격이 해결된 시점에 이미 충족됐고, 보복 피해가 그 격발을 취소하지 않는다).
            //   아래 HulkForcedResponse 호출부의 Play.Contains(ally) 게이트를 이 스냅샷으로 바꾼다.
            bool allyInPlayBeforeStrike = Play.Contains(ally);
            // 구간11 재검수 A — 브론(10011)도 보복으로 격파돼도 공격한 뒤 선택 반응을 제시한다.
            // 본문 무효 여부는 장착물이 함께 버려지기 전인 공격 직전에 확정한다.
            bool brawnLiveBeforeStrike = allyInPlayBeforeStrike && ally.Def != null &&
                ally.Def.Code == "10011" && !IsTextBlanked(ally);
            // 웨이브3 확인 필요 3 — 마터(19012): 빌런 단계 격파도 세도록 단계 스냅샷.
            Wave3AllyAttackStageBefore = VillainStage;
            Wave3AllyConseqTaken = false;
            int w117HpBefore = target != null ? Math.Max(0, target.MaxHp - target.Damage) : 0;   // Wave 11 구간 G — 정확히 격파 판정용 공격 전 남은 체력
            bool cosmoSkipAtk = Wave3OfferCosmo(ally);   // 구간22 근사 A7 — 공격 해결 전에 난입
            int allyDealt;
            if (bombshellAlly)
            {
                // 웨이브5 재검사 — 폭탄: 공격 피해를 적 각각에게 최대한 균등하게 나눈다.
                //   나머지를 누가 받을지는 플레이어가 정하고, 피해받은 적 각각이 보복 대상이다.
                var foes = Enemies.ToList();
                var dist = new Dictionary<Card, int>();
                foreach (Card f in foes) dist[f] = 0;
                int remaining = atk;
                while (remaining > 0 && foes.Count > 0)
                {
                    int min = dist.Values.Min();
                    var pool = foes.Where(f => dist[f] == min).ToList();
                    Card pick = pool.Count == 1 ? pool[0]
                        : PickCharacter($"폭탄 — 남은 피해 {remaining}점 중 1점을 받을 적", pool, true) ?? pool[0];
                    dist[pick]++; remaining--;
                }
                allyDealt = 0;
                foreach (Card f in foes)
                {
                    if (GameEnded) break;
                    if (dist[f] <= 0 || !Enemies.Contains(f)) continue;
                    Say($"폭탄: {f.Name}에게 피해 {dist[f]}점");
                    allyDealt += StrikeAndRetaliate(ally, f, dist[f], ally.Name, false, rocketOverkill, allyPiercing, w98AllyRanged);
                }
            }
            else if (thorSweep)
            {
                // 토르 난입 — 교전 중인 하수인 각각에게 원하는 순서로 이 공격을 처리한다.
                // 보복은 하수인마다 StrikeAndRetaliate 가 적용하고, 결과 피해·공격 뒤
                // 반응은 아래 공용 경로에서 한 번만 처리한다.
                allyDealt = 0;
                var thorTargets = Minions.Where(m => m.EngagedWith == thorEngagedPlayer).ToList();
                while (!GameEnded)
                {
                    var remaining = thorTargets.Where(m => Minions.Contains(m)).ToList();
                    if (remaining.Count == 0) break;
                    Card next = remaining.Count == 1 ? remaining[0]
                        : PickCharacter("토르 — 다음으로 공격할 하수인", remaining, true) ?? remaining[0];
                    Say($"토르: {next.Name}에게 공격 ({atk})");
                    thorTargets.Remove(next);
                    allyDealt += StrikeAndRetaliate(ally, next, atk, ally.Name, false, rocketOverkill, allyPiercing, w98AllyRanged);
                }
            }
            else
            {
                // Wave 10 — 투건 키드(56010): 두 번째 대상이 있으면 각각에게 해결(결과 피해는 1회).
                Card w101Second = W101TwoGunSecondTarget(ally, target);
                allyDealt = StrikeAndRetaliate(ally, target, atk, ally.Name, false, rocketOverkill, allyPiercing, w98AllyRanged);
                if (w101Second != null && !GameEnded && Enemies.Contains(w101Second))
                    allyDealt += StrikeAndRetaliate(ally, w101Second, atk, ally.Name, false, rocketOverkill, allyPiercing, w98AllyRanged);
            }
            W99AfterAttackingLaufey(ally, target);   // Wave 9 — 라우페이 강제 반응
            // v3.15.17 — 마벨 보이 선행 벗기기분 복원(StrikeAndRetaliate 안에서는 못 본다).
            //   관통이 없었으면 강인함은 DealDamage 가 막는 데 쓴 것이므로 되돌리지 않는다.
            if ((mtsRanged || allyPiercing) && allyDealt <= 0)
                RestoreToughCards(target, toughBeforeMarvelBoy);
            if (!GameEnded) W64AfterLongshot(ally, target);   // v3.13 롱샷
            SmAfterAllyAction(ally, "attack", target);   // v3.3 에이전트 13 · 스파이더맨(27049)
            W96AfterAllyBasicPower(ally);   // Wave 9 — 스파이더맨 2099(52032)
            W6AfterAllyAttackResponse(ally, target);     // v3.10 릭터(32089) · 웨이브6 검수 B 붐붐(32090) 대상 전달
            W5FAfterAllyAction(ally, "attack", target);   // v3.4 팔콘 · 레이디 스파이더 · 스파이더햄
            MtsAttackRangedOnce = false;
            // v3.12.1 — 티그라(01051): 결과 피해를 받기 **전**에 반응을 처리한다(공식 FAQ).
            bool minionDefeated = target != null && target.Def.Kind == CardType.Minion && !Minions.Contains(target);
            // v3.14.1 — 37030 작전실: 동료가 하수인을 격파한 뒤 소진 → 위협 1 제거.
            if (minionDefeated && !GameEnded) W65OfferWarRoom(ally);
            // 웨이브6 검수 D — 매그니토(32172b) 반응: 공격해 센티넬 하수인을 격파한 뒤 피해 1 회복.
            // 전에는 미구현이었다. 결과 피해 전에 해결한다(티그라와 같은 타이밍).
            if (minionDefeated && Play.Contains(ally) && ally.Def.Code == "32172b" &&   // 티그라와 같은 회복 개시 판정(피해 0이어도 제시)
                target != null && HasTrait(target, "Sentinel") && !IsTextBlanked(ally) && !GameEnded)
            {
                var magOffer = new ChoicePrompt
                {
                    Title = "매그니토",
                    Message = "매그니토가 공격해 센티넬 하수인을 격파했습니다. 반응으로 매그니토의 피해 1점을 회복할까요?",
                    PreviewCode = "32172b",
                    CancelLabel = "넘어간다"
                };
                magOffer.Add("반응 사용 — 피해 1 회복");
                if (Choose(magOffer) == 0)
                {
                    Say("매그니토: 센티넬 하수인을 격파해 피해 1점을 회복합니다. (결과 피해 전)");
                    Heal(ally, 1);
                }
            }
            if (minionDefeated && Play.Contains(ally) && ally.Def.Code == "01051" && !IsTextBlanked(ally) && !GameEnded)   // 2026-12-24 전수조사 구간2: 피해 0이어도 치료 반응 제시(회복 개시 판정) · 구간2 재검수: 본문 무효면 반응 없음
            {
                // 코어 확인 필요 정리 — 원문은 선택 반응("Response", RRG v1.8 p.38)이라 묻고 해결한다.
                var tigraOffer = new ChoicePrompt
                {
                    Title = "티그라",
                    Message = "티그라가 공격해 하수인을 격파했습니다. 반응으로 티그라의 피해 1점을 치료할까요?",
                    PreviewCode = "01051"
                };
                tigraOffer.Add("반응 사용 — 피해 1 치료");
                tigraOffer.Add("넘어간다");
                if (Choose(tigraOffer) == 0)
                {
                    Say("티그라: 하수인을 격파해 피해 1점을 치료합니다. (결과 피해 전)");
                    Heal(ally, 1);
                }
            }
            // v3.15.1 — 헐크(01050): 강제 반응을 결과 피해를 받기 **전**에 처리한다(티그라 01051과 같은 타이밍 · 공식 순서).
            //  예전에는 결과 피해 뒤에 불러서, 체력 1인 헐크가 결과 피해로 먼저 필드를 떠나 반응이 발동하지 않았다.
            // v3.15.16 — 보복으로 쓰러진 헐크도 강제 반응이 발동한다(위 allyInPlayBeforeStrike 스냅샷).
            //   예전 Play.Contains(ally) 게이트는 보복 피해로 격파된 헐크의 반응을 스킵했다.
            //   (HulkForcedResponse 안의 정신 자원 "헐크를 버린다"는 여전히 필드에 있을 때만 버린다.)
            if (ally.Def.Code == "01050" && allyInPlayBeforeStrike) HulkForcedResponse(ally);
            // v3.15.15 — "공격/저지한 뒤" 반응은 결과 피해보다 먼저 해결한다(RRG p.13: 결과 피해는
            //   공격/저지로 격발된 능력을 해결한 뒤에 준다. 공격 해결 순서 7~8 반응 → 9 결과 피해).
            //   뒤에 두면 체력 1인 동료가 결과 피해로 먼저 쓰러져 반응이 스킵됐다
            //   (캡틴 마블 04032 카드 1장 · 파워 글러브 12017 피해 1 · 블레이드 21019 강제 반응).
            //   마터(19012)는 원문이 "결과 피해를 받은 뒤"라 Wave3AfterAllyAction 은 뒤에 그대로 둔다.
            // v3.15.16 — 보복도 이 반응들보다 먼저 해결된다(StrikeAndRetaliate 안, RRG p.13 순서 7).
            //   그래서 체력 1인 동료가 보복으로 쓰러져도 반응이 스킵되지 않게 했다: 캡틴 마블 04032는
            //   Wave2AfterAllyAction의 플레이 게이트를 풀고, 파워 글러브 12017은 위 스냅샷을 넘기고,
            //   블레이드 21019는 이미 격파됐으면 '버린다'가 충족된 것으로 보고 프롬프트를 띄우지 않는다.
            Wave2AfterAllyAction(ally, "attack", target);
            W74RictorAfterAttack(ally);   // v3.16.3 릭터 — 공격한 뒤 덱 맨 위를 버려 교전 하수인에게 피해
            if (allyDealt > 0) W74HeadpoolAfterAttack(ally, target);   // 웨이브7 검수(44) — 피해를 준 경우만   // v3.16.3 헤드풀 — 하수인에게 피해를 준 뒤 그 하수인이 다른 적을 공격
            V192AfterAllyAction(ally, "attack", target, glovesAttached);   // v3.15.10 — 파워 글러브(12017) 반응 연결
            MtsAfterAllyActivated(ally, true);   // v3.0 블레이드
            // 웨이브8 검수 — X-23·리전·첨단 슈트도 결과 피해보다 먼저 해결한다.
            if (!GameEnded) W82AfterAllyAttack(ally, target);
            if (!GameEnded) W82AfterAllyBasicPower(ally);
            if (!GameEnded) W91AfterAllyBasicPower(ally);   // v3.16.14 — 닉 퓨리 동료 · 멜린다 메이
            if (!GameEnded) W95AfterAllyBasicPower(ally);   // Wave 9 — 티찰라·도라 밀라제 반응
            if (!GameEnded) W111AfterAllyBasicPower(ally);  // Wave 11 — 데어데블 동료 반응
            if (!GameEnded) W116AfterAllyBasicPower(ally);  // Wave 11 구간 F — 데어데블(63005) 반응
            if (!GameEnded) W117AfterAllyBasicAttack(ally, target, atk, w117HpBefore);   // Wave 11 구간 G — 린 리 기절·정확히 격파 기록(결과 피해 전)
            if (!GameEnded) W95AfterAllyAttack(ally);       // Wave 9 — 화이트 울프 강제 반응
            if (!GameEnded) W97AfterAllyAttack(ally, target);   // Wave 9 — 윈터 솔저(53035) 격파 뒤 위협 제거
            if (!GameEnded) W102AfterBasicAttack(ally, target);             // Wave 10 — 에너지 채널 강제 반응
            if (!GameEnded) W103AfterBasicAttack(ally, target, allyDealt);  // Wave 10 — 캡의 방패 이동
            if (!GameEnded) W104AfterBasicAttack(ally, target, allyDealt);  // Wave 10 — 날 화나게 해 봐 강제 반응
            if (!GameEnded) W111AfterBasicAttack(ally, target);             // Wave 11 — 레이더 센스·고스트 라이더 난입
            if (!GameEnded && minionDefeated) W82AdvancedSuitAfterAllyDefeat(ally);
            AfterWave1BAllyAttack(ally, brawnLiveBeforeStrike); // 구간11 브론 결과 피해 전
            if (Play.Contains(ally) && !cosmoSkipAtk && !W6PreventAllyConsequential)
            {
                // 웨이브7 검수 B — 호프 서머스(40130)는 결과 피해 아이콘이 없다(데이터 누락 보정).
                int w63Conseq = (ally.Def.Code == "40130" ? 0 : ally.Def.AtkConseq) + Wave1AllyConseqBonus(ally) - W63AllyConseqReduction(ally, target)
                    + W64ConseqBonus(ally, target) + w64ExtraConseq    // v3.13 젠틀 · 하복
                    - W66AllyConseqReduction(ally, target)             // v3.15 모조 파일(호러)
                    - W6AllyConseqReduction(ally, target)              // 웨이브6 검수 B — 캐논볼(32091)
                    - W81SnowCloneConsequentialReduction(ally, target)   // Wave 8 — 눈 클론 동상 적 공격 시 -1
                    - W84AllyConseqReduction(ally, target)                 // v3.16.11 — 체임버
                    + W116AllyConseqBonus(ally);                           // Wave 11 구간 F — 문드래곤(63038) 결과 피해 +X
                if (W74NoConsequentialDamage(ally)) w63Conseq = 0;   // v3.16.3 — 'Pool 동료 · '풀'화된 동료
                int conseqBefore = ally.Damage;
                W73ConseqTarget = target;   // v3.16.2 — 캐틴 브리튼(하수인 공경 -1) 판정용
                ConsequentialDamage(ally, Math.Max(0, w63Conseq), "공격");
                W84AfterHuskUse(ally);   // v3.16.11 — 허스크 [physical] 소비 → 사용 뒤 준비
                // 웨이브3 확인 필요 3 — 결과 피해가 실제로 들어갔을 때만(방지·강인함·코스모 제외).
                Wave3AllyConseqTaken = ally.Damage > conseqBefore;
            }
            if (!GameEnded) W73AfterAllyAttack(ally, target, allyDealt > 0);   // v3.16.2 — 사이퍼·시린·사일록·엘릭서
            if (!GameEnded) W73AfterAllyBasicPower(ally);                     // v3.16.2 — 도미노
            Wave3AfterAllyAction(ally, "attack", target);   // v2.8 아담 워록·베타 레이 빌·마터·코스모·가모라
            // v1.9.3 — 최후의 저항으로 공격했다면 그 동료를 버린다.
            V193AfterLastStand(ally);
            W63ConsumePsychicKicker(ally);   // 구간33 E6 — 다음 기본 공격 1회만 +2/+2
            Ui.Refresh();
        }

        public void AllyThwart(Card ally)
        {
            AllyThwart(ally, null);
        }

        /// <summary>동료 저지. scheme 을 미리 고르면 확인 창 없이 바로 그 음모의 위협을 지운다.</summary>
        public void AllyThwart(Card ally, Card scheme)
        {
            LogAction("ally-thwart", ally, scheme);
            if (!RequirePlayerPhase()) return;
            // v3.15.19 — 바론 제모(03028)는 "you cannot thwart"라 아이덴티티의 저지만 막는다.
            //  동료의 기본 저지는 막지 않는다. (전에는 동료 저지까지 막았다.)
            if (ally == null || !Play.Contains(ally)) return;
            // 봇 검수 — '의원 찾기'에 붙은 로버트 켈리는 조종자가 없어 기본 행동을 할 수 없다.
            if (ally.Def != null && ally.Def.Code == "32066" && ally.Host != null)
            { Say("로버트 켈리는 아직 어느 플레이어의 조종도 아닙니다."); Ui.Sound(SoundKind.Deny); return; }
            if (W81CannotThwart(ally)) { Say("눈 클론은 저지 수치가 없어(—) 기본 저지를 할 수 없습니다."); Ui.Sound(SoundKind.Deny); return; }
            if (ally.Exhausted) { Say($"{Josa.Iga(ally.Name)} 이미 소진되었습니다."); Ui.Sound(SoundKind.Deny); return; }
            if (ally.Confused)
            {
                ally.Status &= ~Status.Confused;
                ally.Exhausted = true;
                Say($"{Josa.Eun(ally.Name)} 혼란 상태라 저지하지 못하고 혼란을 제거합니다.");
                Ui.Animate(AnimKind.Status, ally.Uid, "혼란!");
                Ui.Sound(SoundKind.Deny);
                Ui.Refresh();
                return;
            }
            // Wave 10 — 얽혀 버림(56181) 강제 난입: 저지 대신 이 카드를 버리고 소진된다.
            if (W103TryTangledUp(ally))
            {
                ally.Exhausted = true;
                Ui.Refresh();
                return;
            }
            if (scheme != null && SchemeThreatOf(scheme) <= 0)
            {
                Say($"'{scheme.Name}'에는 위협이 없어 저지할 수 없습니다.");
                Ui.Sound(SoundKind.Deny);
                return;
            }
            if (scheme == null && Threat <= 0 && !SideSchemes.Any(s2 => s2.Threat > 0)) { Say("위협을 제거할 음모가 없습니다."); Ui.Sound(SoundKind.Deny); return; }
            // 보드에서 음모를 직접 골라 저지할 때(PC 클릭·모바일 조준)도
            // 음모 선택 창과 같은 제한을 소진·보정 제안 전에 적용한다.
            // 전에는 위기·순찰로 막힌 메인 음모를 직접 골라도 동료가 소진된
            // 뒤 위협만 안 지워졌다. 렉킹 크루 빌런별 음모는 SideSchemes에
            // 있어 그대로 저지 대상이 된다(2026-12-19).
            if (scheme != null && scheme != MainScheme && !SideSchemes.Contains(scheme) &&
                !TdSchemes.Contains(scheme) && !SmMains.Contains(scheme)) return;
            // 구간11 재검수 C — 미리 고른 음모가 다른 시간대 부가 음모면 막는다.
            if (scheme != null && !KangCardInActiveZone(scheme))
            { Say("다른 시간대의 음모는 저지할 수 없습니다."); Ui.Sound(SoundKind.Deny); return; }
            bool allyIgnoresCrisis = ally.Def != null && ((ally.Def.Code == "21191" && !IsTextBlanked(ally)) ||
                (ally.Def.Code == "29034" && !IsTextBlanked(ally)) ||
                (ally.Def.Code == "32002" && !IsTextBlanked(ally)));
            bool allyIgnoresPatrol = ally.Def != null &&
                ((ally.Def.Code == "29034" && !IsTextBlanked(ally)) ||
                 (ally.Def.Code == "32002" && !IsTextBlanked(ally)));   // 구간21 재검수 — 판드랄은 위기만 무시
            if (scheme != null && ReferenceEquals(scheme, MainScheme) && CrisisInPlay &&
                !allyIgnoresCrisis && !MtsIgnoreCrisis && !Wave4IgnoresCrisis && !W6IgnoresCrisis && !W73IgnoreCrisisThisThwart)
            {
                Say("위기 아이콘 때문에 메인 음모를 저지할 수 없습니다.");
                Ui.Sound(SoundKind.Deny);
                return;
            }
            if (scheme != null && ReferenceEquals(scheme, MainScheme) && PatrolBlocksMainAgainstActive() &&
                !allyIgnoresPatrol &&   // 구간5B — 와스프(29034·32002)는 순찰도 무시 (구간27 E3: 27186b는 영웅 기본 저지만)
                !W6IgnoresPatrol && !Wave4IgnoresPatrol && !W73IgnorePatrolThisThwart)
            {
                Say("순찰: 교전 중인 하수인이 있어 메인 음모를 저지할 수 없습니다.");
                Ui.Sound(SoundKind.Deny);
                return;
            }
            // 웨이브7 검수 C — 스트라이프의 손아귀: 호프는 이 음모에만 저지할 수 있다.
            if (ally.Def.Code == "40130" && SideSchemes.Any(x => x.Def != null && x.Def.Code == "40168a" && !IsTextBlanked(x)) &&
                (scheme == null || scheme.Def.Code != "40168a"))
            {
                scheme = SideSchemes.FirstOrDefault(x => x.Def != null && x.Def.Code == "40168a");
                if (scheme == null || scheme.Threat <= 0)
                {
                    Say("스트라이프의 손아귀: 호프 서머스는 이 음모에만 저지할 수 있습니다.");
                    Ui.Sound(SoundKind.Deny);
                    return;
                }
            }
            // 웨이브6 검수 B — 가차없는 로봇들(32108) 동료 저지도 소진 전에 차단한다.
            if (scheme != null && W6RelentlessBlocksThwart(scheme))
            {
                Say("가차없는 로봇들: 센티넬과 교전 중이라 이 음모를 저지할 수 없습니다.");
                Ui.Sound(SoundKind.Deny);
                return;
            }
            // Wave 9 — 꼭두각시 조종자(55061): 동료는 이 음모를 저지할 수 없다.
            if (scheme != null && scheme.Def.Code == "55061" && !IsTextBlanked(scheme))
            {
                Say("꼭두각시 조종자: 동료는 이 음모를 저지할 수 없습니다.");
                Ui.Sound(SoundKind.Deny);
                return;
            }
            // 웨이브5 재검사 C — 동료 기본 저지도 27133·27142 제한을 받는다.
            if (scheme != null && scheme.Def.Code == "27133")
            {
                Say("자원봉사: 이 음모에는 저지할 수 없습니다.");
                Ui.Sound(SoundKind.Deny);
                return;
            }
            if (scheme != null && SideSchemes.Contains(scheme) &&
                Minions.Any(m => m.Def.Code == "27142" && m.EngagedWith == Active))
            {
                Say("실물 크기 미끼: 교전 중이라 부가 음모를 저지할 수 없습니다.");
                Ui.Sound(SoundKind.Deny);
                return;
            }
            // 웨이브2 확인 필요 39 — 스칼렛 위치(14002) 난입은 저지 음모 선택이 확정된 뒤에 묻는다
            // (음모 선택을 취소하면 저지 없이 조우 카드만 버리는 일이 없게).
            int thw = AllyThw(ally) + V38MachineManBoost(ally) + W84OfferHusk(ally) + W84OfferSynch("저지") + W99AllyThwartBonus(ally);   // 구간46 E4 — 싱크 동료 기본 저지   // v3.16.11 — 허스크 · Wave 9
            // v3.16.3 — 돌격(Assault): 돌격이 있는 음모에는 ATK 로 저지하고, 결과 피해는 ATK 아래의 값을 받는다.
            bool w74Assault = W74SchemeHasAssault(scheme) || W72SchemeHasAssault(scheme) || W106SchemeHasAssault(scheme);   // Wave 10 — 파토스 돌격
            if (w74Assault)
            {
                thw = AllyAtk(ally);
                Say($"돌격: {Josa.Iga(ally.Name)} 저지 대신 공격력 {Josa.Eul(thw)} 사용합니다.");
            }
            thw += W97MistyThwartBonus(ally);   // Wave 9 — 미스티 나이트(53036) 저지 보정
            thw += W101IronLadBonus(ally, "thw");        // Wave 10 — 아이언 래드(56052) 저지 합산
            thw += W105OfferUnifiedStrike(ally, false);  // Wave 10 — 합동 공격(58020) 히어로 소진 합산
            thw += W111BasicPowerBonus(ally, false);     // Wave 11 — 스틱 난입(+1 소진 / -1 준비)
            thw += W116AllyBasicPowerBonus(ally, "저지"); // Wave 11 구간 F — 블랙 캣 악당 부스트·문드래곤 +X
            thw += W64OfferLeadershipSkill(ally, false);   // v3.13 리더십 스킬
            thw = W74OfferSisterlyBond(ally, "저지", thw);   // v3.16.3 자매의 유대 — 허니 배저에게 X-23의 저지를 더한다
            thw = W73OfferSoaringAcrobatics(ally, "저지", thw);   // 구간41 E5 — 곡예 비행 동료 기본 저지
            // v3.15.12 — C20: 판드랄(21191)은 기본 저지에서 위기 아이콘을 무시한다(음모 선택 창부터).
            bool fandralThw = ally.Def != null && (ally.Def.Code == "21191" ||
                (ally.Def.Code == "29034" && !IsTextBlanked(ally)) ||
                (ally.Def.Code == "32002" && !IsTextBlanked(ally)));   // 섀도우캣 동료도 위기 아이콘 무시(웨이브6 검수 A)
            bool prevFandralCrisis = MtsIgnoreCrisis;
            if (fandralThw) MtsIgnoreCrisis = true;
            if (scheme == null)
            {
                scheme = PickSchemeForThreatRemoval(thw, true);   // 웨이브7 검수 — 동료 저지도 순찰·제한 음모 제외
                if (scheme == null) { if (fandralThw) MtsIgnoreCrisis = prevFandralCrisis; return; }
            }
            if (W6RelentlessBlocksThwart(scheme))
            {
                Say("가차없는 로봇들: 센티넬과 교전 중이라 이 음모를 저지할 수 없습니다.");
                Ui.Sound(SoundKind.Deny);
                if (fandralThw) MtsIgnoreCrisis = prevFandralCrisis;
                return;
            }
            // 웨이브5 재검사 — 거대 괴수 습격(31026) 추가 비용은 동료 저지에도 적용된다.
            if (scheme.Def.Code == "31026")
            {
                var en = BuildPaymentOptions(null).Where(o => o.Type == "energy" || o.Type == "wild").ToList();
                if (en.Count == 0) { Say("거대 괴수 습격: 저지하려면 [energy] 자원 1개가 필요합니다."); Ui.Sound(SoundKind.Bad); if (fandralThw) MtsIgnoreCrisis = prevFandralCrisis; return; }
                var reqE = new PaymentRequest { Title = "거대 괴수 습격", Message = "저지 추가 비용: [energy] 자원 1개를 소비합니다.", Cost = 1, RequireEnergy = true, EnergyNeeded = 1 };
                reqE.Options.AddRange(en);
                PaymentResult payE = Pay(reqE);
                if (payE == null || payE.Cancelled || !payE.HasType("energy")) { Say("거대 괴수 습격: 저지를 취소합니다."); if (fandralThw) MtsIgnoreCrisis = prevFandralCrisis; return; }
                ApplyPayment(payE, 1);
            }
            thw += V192SWAllyBonus(ally, "thwart");
            thw += W84ThwartBonus(scheme, ally);   // 47016 제너레이션 X — [[엑스맨]] 동료 기본 저지 +1
            if (!W94PayDividedLoyalties(ally)) { if (fandralThw) MtsIgnoreCrisis = prevFandralCrisis; return; }   // v3.16.14 — 분열된 충성(50173)
            ally.Exhausted = true;
            thw += SmOfferDumDum(ally, "저지");   // v3.3 덤덤 듀건
            // v3.5 — 27180 잔해 구조: 동료도 기본 저지에서 저지 대신 공격 수치를 쓸 수 있다.
            if (scheme.Def.Code == "27180")
            {
                var pAlt = new ChoicePrompt { Title = "잔해 구조", PreviewCode = "27180", CancelLabel = "저지 수치를 쓴다" };
                pAlt.Add($"공격 수치 {AllyAtk(ally)}를 대신 사용한다");
                if (Choose(pAlt) == 0) thw = AllyAtk(ally);
            }
            // v3.15.7 — 04139 레드 하우스: 동료도 저지 대신 공격 수치를 쓸 수 있다.
            if (scheme.Def.Code == "04139" && !IsTextBlanked(scheme))
            {
                var pHouse = new ChoicePrompt { Title = "레드 하우스", PreviewCode = "04139", CancelLabel = "저지 수치를 쓴다" };
                pHouse.Add($"공격 수치 {AllyAtk(ally)}를 대신 사용한다");
                if (Choose(pHouse) == 0)
                {
                    thw = AllyAtk(ally);
                    Say($"레드 하우스: {Josa.Iga(ally.Name)} 저지 대신 공격 수치 {Josa.Eul(thw)} 사용합니다.");
                }
            }
            Say($"{ally.Name} 저지 (저지력 {thw})");
            Ui.Animate(AnimKind.Strike, scheme.Uid, thw.ToString(), ally.Uid);
            Ui.Pause(240);
            scheme = W113TrafficJamRedirect(scheme, ally);   // Wave 11 구간 C — 교통 체증(60189) 차량 장착 캐릭터 위협 제거 대체
            int threatBeforeThw = SchemeThreatOf(scheme);
            bool w64WasSideScheme = SideSchemes.Contains(scheme);   // v3.13 지휘 본부
            if (fandralThw) Say("판드랄: 이번 기본 저지에서 위기 아이콘을 무시합니다.");
            // 웨이브6 재검사(34) — 스톰(34021) 난입은 저지 위협 제거 전에 옮긴다
            //  ("When Storm thwarts a scheme, move 2 threat from that scheme to another scheme").
            if (ally.Def.Code == "34021" && !IsTextBlanked(ally) && !GameEnded && SchemeThreatOf(scheme) > 0)
            {
                var others = new List<Card>();
                if (MainScheme != null && !ReferenceEquals(scheme, MainScheme)) others.Add(MainScheme);
                others.AddRange(SideSchemes.Where(x => !ReferenceEquals(x, scheme)));
                if (others.Count > 0)
                {
                    var ps = new ChoicePrompt
                    {
                        Title = ally.Name,
                        Message = "스톰이 저지합니다. 이 음모에서 위협 2를 다른 음모로 옮길까요?",
                        PreviewCode = "34021",
                        CancelLabel = "넘어간다"
                    };
                    ps.Add("위협 2를 옮긴다");
                    if (Choose(ps) == 0)
                    {
                        Card dest = others.Count == 1 ? others[0] : PickCharacter("스톰 — 위협을 옮길 음모", others);
                        if (dest != null)
                        {
                            int moved = Math.Min(2, SchemeThreatOf(scheme));
                            if (moved > 0)
                            {
                                if (ReferenceEquals(scheme, MainScheme)) Threat -= moved;
                                else scheme.Threat -= moved;
                                // 구간44 E1 — 유전자 풀에서 옮겨 9 미만이 돼도 병사 체력 +3 환원.
                                W83AfterThreatRemoved(scheme, moved);
                                PlaceThreat(dest, moved, ally.Name);   // 결정8-4 — 위협 이동도 배치 난입 대상
                                Say($"스톰: '{scheme.Name}'에서 위협 {Josa.Eul(moved)} {Josa.QEuro(dest.Name)} 옮깁니다.");
                                // 구간62 E8 — 위협 이동으로 메인 음모가 0이 돼도 선두는 뒤집힌다.
                                if (!GameEnded && ReferenceEquals(scheme, MainScheme) && Threat <= 0)
                                    W113CheckOutFrontFlip();
                            }
                        }
                    }
                }
            }
            bool cosmoSkipThw = Wave3OfferCosmo(ally);   // 구간22 근사 A7 — 저지 해결 전에 난입
            int w91ThreatBefore = SchemeThreatOf(scheme);
            RemoveThreat(scheme, thw, ally.Name, ThreatRemovalSource.AllyThwart, ally);
            // v3.16.14 — 마리아 힐 동료(50036): 제거한 위협을 슈트에 놓을 수 있다.
            if (!GameEnded) W91AllyThwartThreatToSuit(ally, scheme, Math.Max(0, w91ThreatBefore - SchemeThreatOf(scheme)));
            if (fandralThw) MtsIgnoreCrisis = prevFandralCrisis;
            if (!GameEnded && w64WasSideScheme && !SideSchemes.Contains(scheme)) W64OfferCommandCenter();
            // v3.12 밴시 — 저지한 뒤 하수인 하나를 혼란시킨다.
            if (ally.Def.Code == "34014" && !IsTextBlanked(ally) && !GameEnded && Minions.Count > 0)
            {
                var pp = new ChoicePrompt
                {
                    Title = ally.Name,
                    Message = "밴시가 저지했습니다. 하수인 하나를 혼란시킬까요?",
                    PreviewCode = "34014",
                    CancelLabel = "넘어간다"
                };
                pp.Add("혼란시킨다");
                if (Choose(pp) == 0)
                {
                    Card mi = Minions.Count == 1 ? Minions[0] : PickCharacter("밴시 — 혼란시킬 하수인", Minions.ToList());
                    if (mi != null)
                    {
                        AddStatus(mi, Status.Confused, "혼란");
                        Say($"밴시: {Josa.Eul(mi.Name)} 혼란시킵니다.");
                    }
                }
            }
            SmAfterAllyAction(ally, "thwart", scheme);   // v3.3 에이전트 13 · 스파이더맨(27049)
            W96AfterAllyBasicPower(ally);   // Wave 9 — 스파이더맨 2099(52032)
            W5FAfterAllyAction(ally, "thwart", scheme, Math.Min(thw, Math.Max(0, w91ThreatBefore - SchemeThreatOf(scheme))));   // 구간29 E3 — 실제로 제거한 양만
            // 저지 완료 시점에 반응 효과를 먼저 처리한다 — 결과 피해로 쓰러져도 반응은 발동한다(데어데블).
            if (ally.Def.Code == "01058" && Play.Contains(ally) && !IsTextBlanked(ally) && !GameEnded)
            {
                // 2026-12-24 전수조사 구간2: 선택 반응이라 다른 반응들과 같이 사용 여부 확인창을 먼저 띄운다.
                var ddOffer = new ChoicePrompt
                {
                    Title = "데어데블",
                    Message = "데어데블이 저지했습니다. 반응으로 적 하나에게 피해 1점을 입힐까요?",
                    PreviewCode = "01058",
                    CancelLabel = "넘어간다"
                };
                ddOffer.Add("반응 사용 — 적 하나에게 피해 1");
                if (Choose(ddOffer) == 0)
                {
                    Card target = PickEnemy("데어데블 반응: 피해 1", true, true, true);   // 피해 효과는 공격이 아니다
                    if (target != null) DealDamage(target, 1, false, "데어데블");
                }
            }
            // v1.9.3 — 스피드(15010) · 위칸(15011)의 '저지한 뒤' 반응
            V193AfterAllyThwart(ally);
            // 웨이브7 검수(40050·40051) — 페럴·울프스베인 저지 반응이 연결돼 있지 않았다.
            if (!GameEnded) W71AfterAllyThwart(ally, scheme);
            if (!GameEnded) W93AfterAllyThwart(ally, scheme);   // v3.16.14 — 비행/사이오닉 인휴먼
            // v3.15.15 — 공격 경로와 같은 이유(RRG p.13): "저지한 뒤" 반응을 결과 피해보다 먼저 해결한다
            //   (캡틴 마블 04032 · 파워 글러브 12017 · 블레이드 21019). 마터는 공격 전용이라 해당 없다.
            Wave2AfterAllyAction(ally, "thwart", null);
            V192AfterAllyAction(ally, "thwart", scheme);   // v3.15.10 — 파워 글러브(12017) 반응 연결
            MtsAfterAllyActivated(ally, false);   // v3.0 블레이드
            // 웨이브8 검수 — 리전·케이블·첨단 슈트도 결과 피해보다 먼저 해결한다.
            if (!GameEnded) W82AfterAllyBasicPower(ally);
            if (!GameEnded) W91AfterAllyBasicPower(ally);   // v3.16.14 — 닉 퓨리 동료 · 멜린다 메이
            if (!GameEnded) W95AfterAllyBasicPower(ally);   // Wave 9 — 티찰라·도라 밀라제 반응
            if (!GameEnded) W111AfterAllyBasicPower(ally);  // Wave 11 — 데어데블 동료 반응
            if (!GameEnded) W116AfterAllyBasicPower(ally);  // Wave 11 구간 F — 데어데블(63005) 반응
            if (!GameEnded) W116AfterAllyThwartScheme(ally, scheme, thw, threatBeforeThw);   // Wave 11 구간 F — 스톤(63022) 정확히 격파
            if (!GameEnded) W117AfterAllyBasicThwart(ally, scheme, thw, threatBeforeThw);    // Wave 11 구간 G — 정확히 격파 기록(결과 피해 전)
            if (!GameEnded) W105AfterAllyThwart(ally);      // Wave 10 — 호크아이(58013) 반응
            if (!GameEnded) W111AfterAllyThwart(ally);      // Wave 11 — 블라인드스팟 반응
            if (!GameEnded) W106AfterAllyThwart(ally);      // Wave 10 — 토르(59020) 강제 반응
            if (!GameEnded) W82AfterAllyThwartDefeatedScheme(ally, w64WasSideScheme && !SideSchemes.Contains(scheme));
            if (!GameEnded && w64WasSideScheme && !SideSchemes.Contains(scheme)) W82AdvancedSuitAfterAllyDefeat(ally);
            if (Play.Contains(ally) && !cosmoSkipThw)
                if (!W6PreventAllyThwartConsequential)
                {
                    W73ConseqTarget = scheme;   // v3.16.2 — 캐틴 브리튼(부가 음모 저지 -1) 판정용
                    ConsequentialDamage(ally, ((W74NoConsequentialDamage(ally) || ally.Def.Code == "40130") ? 0 : (w74Assault ? ally.Def.AtkConseq : ally.Def.ThwConseq)) + W116AllyConseqBonus(ally), "저지");   // 웨이브7 검수 B — 호프 결과 피해 없음 · Wave 11 구간 F 문드래곤 +X
                    W84AfterHuskUse(ally);   // v3.16.11 — 허스크 [physical] 소비 → 사용 뒤 준비
                }
            if (!GameEnded) W73AfterAllyThwart(ally, scheme);   // v3.16.2 — 엘릭서
            if (!GameEnded) W73AfterAllyBasicPower(ally);      // v3.16.2 — 도미노
            Wave3AfterAllyAction(ally, "thwart", scheme);   // v2.8 아담 워록·코스모·가모라(동료)
            W63ConsumePsychicKicker(ally);   // 구간33 E6 — 다음 기본 저지 1회만 +2/+2
            Ui.Refresh();
        }

        /// <summary>
        /// v3.15.17 — 관통용 강인함 장수 스냅샷. StripAllTough 가 버리는 장수와 같은 수다
        /// (플래그만 있고 ToughCards 가 0인 경우도 1장으로 센다 — StripTough 참조).
        /// CardRuntime·CardEffectInterpreter(같은 어셈블리)도 쓴다.
        /// </summary>
        internal int SnapshotToughCards(Card target)
        {
            if (target == null || !target.Tough) return 0;
            return Math.Max(1, target.ToughCards);
        }

        /// <summary>
        /// v3.15.17 — 관통으로 벗겼던 강인함을 되돌린다. 최종 입힌 피해가 0일 때만 부른다
        /// (RRG Piercing p.32: 피해를 주지 않는 관통 공격은 강인함을 버리지 않는다).
        /// DealDamage 중에 강인함을 새로 얻은 경우 그 장수보다 적게 되돌리지 않는다.
        /// CardRuntime·CardEffectInterpreter(같은 어셈블리)도 쓴다.
        /// </summary>
        internal void RestoreToughCards(Card target, int count)
        {
            if (target == null || count <= 0) return;
            if (target.Tough && target.ToughCards >= count) return;
            target.Status |= Status.Tough;
            target.ToughCards = Math.Max(target.ToughCards, count);
            Say($"{target.Name}의 강인함을 되돌립니다. (관통 공격이 피해를 주지 않았습니다)");
        }

        /// <summary>적을 공격하고, 빌런이 보복을 가졌다면 공격자에게 피해를 준다.</summary>
        /// <param name="piercingOverride">AttackHasPiercing 이 모르는 관통 부여(기본 공격·동료 공격의 업그레이드 등) — 호출처가 넘긴다.</param>
        /// <returns>대상이 실제로 입은 피해(0이면 피해를 주지 못한 공격 — 관통 강인함 복원 판정용).</returns>
        public int StrikeAndRetaliate(Card attacker, Card target, int amount, string source, bool heavy, bool overkill = false, bool piercingOverride = false, bool rangedOverride = false, bool suppressRetaliate = false)
        {
            return StrikeAndRetaliate(attacker, target, amount, source, heavy, overkill, piercingOverride, rangedOverride, out _, suppressRetaliate);
        }

        /// <summary>구간14 재검수 B — 방지·상한 후 피해량을 out으로 돌려준다.
        /// 공격 뒤 반응에서 다른 공격이 일어나면 전역 LastStrikePostPreventionAmount가
        /// 덮어써지므로, 초과 피해를 계산하는 호출처는 이 값을 지역 변수에 보관한다.</summary>
        public int StrikeAndRetaliate(Card attacker, Card target, int amount, string source, bool heavy, bool overkill, bool piercingOverride, bool rangedOverride, out int postPreventionAmount, bool suppressRetaliate = false)
        {
            // 구간24 E4 — 공격자/대상 기록은 이 공격이 해결되는 동안에만 유효하다.
            // 공격이 끝난 뒤 남으면, 나중에 조우 효과·다른 플레이어 피해로 격파된
            // 죽음의 빛(25002) 적을 "발키리가 공격해 격파"로 오인한다. 중첩 공격은
            // 바깥 기록을 복원한다.
            Card prevWave4Attacker = Wave4LastAttacker;
            Card prevWave4Target = Wave4LastAttackTarget;
            LastStrikeRedirectedTo = null;   // 항목12 — 이 공격의 교체 기록은 코어가 남긴다
            AttackDamageFrame damageFrame = PushAttackDamageFrame(attacker);   // 구간42 E5 — 44040 공격 범위
            MarkAntiRegenTarget(target);
            try
            {
                int dealt = StrikeAndRetaliateCore(attacker, target, amount, source, heavy, overkill, piercingOverride, rangedOverride, out postPreventionAmount, suppressRetaliate);
                // 전역 기록도 이 공격 값으로 되돌린다 — 반응 중 중첩 공격이 덮어쓴 값을 남기지 않는다.
                LastStrikePostPreventionAmount = postPreventionAmount;
                return dealt;
            }
            finally { PopAttackDamageFrame(damageFrame); Wave4LastAttacker = prevWave4Attacker; Wave4LastAttackTarget = prevWave4Target; }
        }

        private int StrikeAndRetaliateCore(Card attacker, Card target, int amount, string source, bool heavy, bool overkill, bool piercingOverride, bool rangedOverride, out int postPreventionAmount, bool suppressRetaliate = false)
        {
            postPreventionAmount = 0;
            bool w73Redirected = false;   // 항목12 — 사이오닉 환영으로 대상이 아군이 됐는가
            // v3.16.11 — 셀린(49039)은 동료가 공격할 수 없고, 세바스찬 쇼(49038)는
            // 공격받은 뒤 이번 단계 다시 공격받을 수 없으며, 과거와 대면(49022)을 쓴
            // 플레이어의 히어로는 이번 단계 빌런을 공격할 수 없다(공격 이벤트 포함).
            // v3.16.14 — 기절 그물 장착 캐릭터·A.I.M. 과학자 공격 불가.
            if (W92AttackBlocked(attacker, target)) return 0;
            if (W98EncasedBlocksAttack(attacker, target)) return 0;   // Wave 9 — 얼음에 갇히다(54035)
            if (target != null && attacker != null && attacker.Def != null &&
                attacker.Def.Kind == CardType.Ally && W84AllyCannotAttack(target))
            {
                Say("셀린: 동료는 셀린을 공격할 수 없습니다.");
                Ui.Sound(SoundKind.Deny);
                return 0;
            }
            if (W84ShawCannotBeAttacked(target))
            {
                Say("세바스찬 쇼: 이번 단계 다시 공격받을 수 없습니다.");
                Ui.Sound(SoundKind.Deny);
                return 0;
            }
            if (target != null && target == Villain && attacker != null &&
                attacker == (ControllerOf(attacker) ?? Active)?.Identity &&
                W84CannotAttackVillain(ControllerOf(attacker) ?? Active))
            {
                Say("과거와 대면: 이번 단계에는 빌런을 공격할 수 없습니다.");
                Ui.Sound(SoundKind.Deny);
                return 0;
            }
            // 아더월드의 문제(25028) — 발키리는 죽음의 빛이 장착된 적을 어떤 공격으로도 공격할 수 없다.
            if (ValkyrieAttackBlocked(attacker, target, true))
            {
                Say("아더월드의 문제: 발키리는 죽음의 빛이 장착된 적을 공격할 수 없습니다.");
                Ui.Sound(SoundKind.Deny);
                return 0;
            }
            if (W115CannotBeAttacked(target)) { Say("독기 어린 속삭임: [[서펜트 소사이어티]] 하수인은 공격받을 수 없습니다."); Ui.Sound(SoundKind.Deny); return 0; }   // Wave 11 구간 E
            // 구간60 E5·E6 — 공격 이벤트도 공격이다(형제 대 형제 추가 비용·십자포화).
            if (!W105AttackEventHooks(attacker, target)) return 0;
            // 공격 자체를 대신하는 강제 효과(속박·거미줄)는 공격이 성립하기 전이라
            // 환영·적의 공격받을 때 난입보다 먼저 본다(항목12에서 순서 정리).
            if (attacker != null && attacker == Identity && W93BindingsBlockAttack())   // v3.16.14 — 단단한 음파 속박
            {
                Ui.Refresh();
                return 0;
            }
            if (attacker != null && attacker == Identity && SmWebbedUpBlocksAttack())
            {
                Ui.Refresh();
                return 0;
            }
            // 정리 3단계 항목12 — 사이오닉 환영(41028) 강제 난입을 공격 기록·적 난입·
            // 반사보다 먼저 해결하고, 대상이 아군으로 바뀌어도 공격 흐름을 계속 탄다.
            // 사본마다 해결하되, 한 번 바뀌면 아군 공격이라 나머지 사본은 발동하지 않는다.
            // 큰 변경 3 — 기본 공격은 보정 선택 전에 이미 해결했으므로 그 기록을
            // 소비해 같은 사본을 다시 해결하지 않는다.
            HashSet<Card> illPreTried = _illusionPreTried;
            Card illPreTarget = _illusionPreRedirectedTo;
            _illusionPreTried = null;
            _illusionPreRedirectedTo = null;
            if (illPreTarget != null && target == illPreTarget) w73Redirected = true;
            if (!GameEnded && attacker != null && target != null && Enemies.Contains(target))
            {
                PlayerState illOwner = Players.FirstOrDefault(q => q != null && q.Identity == attacker);
                if (illOwner != null)
                {
                    var illTried = illPreTried ?? new HashSet<Card>();
                    using (As(illOwner))
                    {
                        while (!GameEnded && Enemies.Contains(target) &&
                               illOwner.Identity.Attachments.Any(a => a.Def != null &&
                                   a.Def.Code == "41028" && !IsTextBlanked(a) && !illTried.Contains(a)))
                        {
                            if (W73PsionicIllusionRedirect(ref target, ref amount, illTried))
                            {
                                w73Redirected = true;
                                break;
                            }
                        }
                    }
                }
            }
            // v3.12.1 — 공격 이벤트가 공격한 적을 기록(01028 · 06019 공격 이벤트 발동용).
            // 환영으로 아군이 대상이 됐으면 적 기록을 남기지 않는다.
            if (ResolvingEventCard != null && HasTrait(ResolvingEventCard, "Attack") &&
                target != null && Enemies.Contains(target))
            {
                LastAttackEventTarget = target;
                RecordAttackEventTarget(target);
            }
            if (!w73Redirected) W115WhenAttacked(attacker, target);   // Wave 11 구간 E — 사이드와인더(62033) 강제 난입
            // Wave 11 중앙 검수 — 사이드와인더가 뒷면 조우 카드가 되어 플레이를 떠났으면
            //   이 공격은 대상이 없어 피해 없이 끝난다.
            if (target != null && target.Def != null && target.Def.Code == "62033" && !Minions.Contains(target))
            {
                Say("사이드와인더: 뒷면 조우 카드가 되어 공격이 무효가 됩니다.");
                Ui.Refresh();
                return 0;
            }
            // 구간40 E3 — 효과로 시키는 호프 공격도 손아귀 제한을 받는다.
            if (!w73Redirected && attacker != null && attacker.Def != null && attacker.Def.Code == "40130" && target != Villain &&
                SideSchemes.Any(x => x.Def != null && x.Def.Code == "40168a" && !IsTextBlanked(x)))
            {
                Say("스트라이프의 손아귀: 호프 서머스는 스트라이프만 공격할 수 있습니다.");
                Ui.Sound(SoundKind.Deny);
                return 0;
            }
            int stageBefore = VillainStage;
            // 웨이브7 검수(43) — 찔린 상처(43012): X-23·허니 배저의 모든 공격(기본·이벤트·능력)을 기록한다.
            if (target != null && Enemies.Contains(target) && ((attacker != null && attacker == Identity && IsX23Hero) ||
                (attacker != null && attacker.Def != null && attacker.Def.Code == "43003")))
                W74RecordAttacked(target);
            // 웨이브7 검수(43) — 발톱의 달인 압살은 허니 배저가 있는 동안 X-23의 모든 공격에 붙는다.
            if (!w73Redirected && attacker != null && attacker == Identity && IsX23Hero && W74BasicAttackOverkill && W74HoneyBadger != null)
                overkill = true;
            // 구간35 E5 — 접촉(하수인) 압살은 기본 공격뿐 아니라 로그의 모든 공격에 붙는다.
            if (!w73Redirected && attacker != null && attacker == Identity && W65TouchedOverkill()) overkill = true;
            Wave4LastAttacker = attacker;   // v3.1 — 죽음의 빛 격파 판정
            Wave4LastAttackTarget = target;
            HoodSpeedDemonCounter(target, attacker);   // v3.1 반격하는 하수인(24046)
            // 24046 스피드 데몬의 선행 공격으로 공격한 동료가 쓰러졌으면 원래 공격은 해결되지 않는다.
            if (attacker != null && attacker.Def != null && attacker.Def.Kind == CardType.Ally &&
                !AllPlay.Contains(attacker)) { Ui.Refresh(); return 0; }
            if (GameEnded) return 0;
            SmNotePlayerAttack(attacker);   // 베놈 (III) 응보 — 이번 턴 첫 공격 추적
            // v1.9.0 — 태스크마스터의 사진 기억 반사: 공격 피해를 대신 공격한 플레이어의 아이덴티티가 받는다.
            // v3.15.7 — 아이덴티티 공격뿐 아니라 동료의 공격에도 반사된다(공격자의 조종 플레이어 기준).
            // 결정 12 — 반사 피해량은 난입 등 효과로 추가된 것까지 포함한 최종 피해로 산정한다.
            //   그래서 여기서 바로 반사하지 않고, 아래 피해 보정(전사의 기술·약점 공략·감소 등)을
            //   모두 거친 뒤 DealDamage 직전에 최종 amount 로 반사한다.
            Card reflexVictim = null;
            if (target == Villain && target != null && attacker != null && target.Attachments.Any(a => a.Def.Code == "04104"))
            {
                Card refl = target.Attachments.First(a => a.Def.Code == "04104");
                PlayerState atkPlayer = ControllerOf(attacker) ?? Active;
                reflexVictim = atkPlayer != null && atkPlayer.Identity != null ? atkPlayer.Identity : Identity;
                target.Attachments.Remove(refl);
                ToEncounterDiscard(refl);
            }
            // v1.9.2 — 시간 방패: 캉이 공격받을 때 피해를 모두 방지하고 공격자에게 1
            if (target == Villain && V192TemporalShield(attacker, target)) return 0;
            // v3.15.17 — 관통 벗기기는 피해 직전(DealDamage 바로 앞)으로 옮겼다.
            //   사진 반사·시간 방패·종탑 가로채기처럼 DealDamage 에 닿지 않는 경로는 강인함을 건드리지 않는다.
            if (target != null && Enemies.Contains(target))
                W117NoteAttack(attacker, target);   // Wave 11 구간 G — 이번 단계 히어로/무술가에게 공격받은 적 기록
            int w116HpBefore = target != null ? Math.Max(0, target.MaxHp - target.Damage) : 0;   // Wave 11 구간 F — 정확 격파 판정용 공격 전 남은 체력
            // 사이오닉 환영은 위에서 이미 해결했다(항목12). 큰 변경 3 — 아군
            // 대상이어도 선택 피해 보정(전사의 기술·아이언 피스트 집중·명사수·
            // 집중된 힘)은 원문대로 제시한다(쓸지는 플레이어 선택). 적 전용
            // 보정·감소(사이클롭스·약점 공략·매를 벌다·진동 저항 등)는 아군
            // 대상에 붙지 않으므로 그대로 제외한다.
            // 구간40 E4 — 기본 공격뿐 아니라 (공격) 이벤트·능력도 "공격했다"로 센다(40173).
            if (attacker != null && attacker == Identity) W72NoteHeroBasic(true);
            // v3.13 전사의 기술 — 공격 난입: 카운터 1개 → 피해 +1.
            if (attacker == Identity && !GameEnded) amount = W64OfferWarriorSkill(amount);
            if (attacker != null && attacker == Identity && !GameEnded)
                amount += W117ChannelBonus(attacker, target, source == "기본 공격");   // Wave 11 구간 G — 아이언 피스트 집중(64008) 기 1개 → 피해 +1(기본 공격 +2)
            // 웨이브7 검수(40064) — 명사수는 모든 원거리 공격에서 묻는다(기본 공격·원거리 이벤트 포함).
            if (attacker == Identity && !GameEnded &&
                (rangedOverride || AttackHasRanged(Identity) ||
                 (ResolvingEventCard != null && ResolvingEventCard.Def != null &&
                  ResolvingEventCard.Def.TextEn != null &&
                  (ResolvingEventCard.Def.TextEn.Contains("gains ranged") ||
                   ResolvingEventCard.Def.TextEn.Contains("gain ranged")))))
                amount = W71OfferSharpshooter(amount);
            // v3.16.2 — 41019 집중된 힘(키워드 공격 +2) · 41017 나비처럼 날아(혼란한 적 +1).
            if (attacker == Identity && !GameEnded)
            {
                // 구간40 A5 — 다른 카드가 부여한 키워드·이벤트 문구 키워드도 집중된 힘 판정에 넣는다.
                string evText = ResolvingEventCard != null && ResolvingEventCard.Def != null ? ResolvingEventCard.Def.TextEn ?? "" : "";
                bool kwOverkill = overkill || evText.Contains("gains overkill") || evText.Contains("gain overkill");
                bool kwPiercing = piercingOverride || AttackHasPiercing(Identity) || evText.Contains("gains piercing") || evText.Contains("gain piercing");
                bool kwRanged = rangedOverride || AttackHasRanged(Identity) || evText.Contains("gains ranged") || evText.Contains("gain ranged");
                amount = W73OfferDirectedForce(amount, kwOverkill, kwPiercing, kwRanged, target);
            }
            // 나비처럼 날아는 "혼란한 적" 대상이라 아군으로 교체되면 붙지 않는다.
            if (!GameEnded && target != null && Enemies.Contains(target)) amount += W73FloatLikeButterflyBonus(attacker, target);
            // v3.16.11 — 사이클롭스(49015): 이번 단계 그 적이 각 공격으로 받는 피해 +1.
            int w84CyclopsBonus = w73Redirected ? 0 : W84EnemyDamageBonus(target);
            if (w84CyclopsBonus > 0 && amount > 0)
            {
                amount += w84CyclopsBonus;
                Say($"사이클롭스: {Josa.Iga(target.Name)} 공격으로 받는 피해 +{w84CyclopsBonus} (피해 {amount})");
            }
            // v3.12 — 약점 공략(33005): 장착된 적이 공격으로 받는 피해 +1.
            int w63Bonus = w73Redirected ? 0 : W63ExploitWeaknessBonus(target);
            if (w63Bonus > 0)
            {
                amount += w63Bonus;
                Say($"약점 공략: {Josa.Iga(target.Name)} 공격으로 받는 피해 +{w63Bonus} (피해 {amount})");
            }
            if (!w73Redirected) amount += W115CruisinBonus(target);   // Wave 11 구간 E — 매를 벌다(62009) 공격 피해 +2
            if (!w73Redirected && W115CruisinOverkill(target)) overkill = true;   // Wave 11 구간 E — 매를 벌다 압살
            // v3.12 — 표적 표시(33032): 장착된 하수인에 대한 공격은 압살을 얻는다.
            bool w63Marked = target != null && target.Def != null && target.Def.Kind == CardType.Minion &&
                target.Attachments.Any(a => a.Def != null && a.Def.Code == "33032" && !IsTextBlanked(a));
            // v3.14.3 — 표적 표시의 압살은 공통 압살 처리(DealDamage)로 넘긴다(수동 초과 피해 제거 — 이중 피해 방지).
            if (w63Marked) { heavy = true; overkill = true; }
            // v3.3 — 종탑(고요): 공격 피해를 대신 종소리 카운터로 놓을 수 있다.
            if (SmBellTowerIntercept(target, ref amount)) { Ui.Refresh(); return 0; }   // 대상은 피해를 입지 않았다
            // v3.15.10 — 14027 진동 저항: 장착된 적이 공격으로 받는 피해 -1.
            // 웨이브2 결정(48) — 다중 타격 공격은 타격마다 StrikeAndRetaliate를 타므로
            //   타격마다 1씩 감소한다(죽음의 춤·난투 등). DealDamage 직접 처리 공격 능력은
            //   이 경로를 타지 않아 감소가 빠질 수 있다(기존 한계).
            if (!w73Redirected && target != null && target.Def != null && !GameEnded &&
                target.Attachments.Any(a => a.Def != null && a.Def.Code == "14027" && !IsTextBlanked(a)) && amount > 0)
            {
                amount = Math.Max(0, amount - 1);
                Say($"진동 저항: {Josa.Iga(target.Name)} 공격으로 받는 피해 -1 (피해 {amount})");
            }
            // v3.15.11 — 16131 크리 전투 갑옷: 장착된 적이 각 공격에서 받는 피해 -1.
            if (!w73Redirected && target != null && target.Def != null && !GameEnded &&
                target.Attachments.Any(a => a.Def != null && a.Def.Code == "16131" && !IsTextBlanked(a)) && amount > 0)
            {
                amount = Math.Max(0, amount - 1);
                Say($"크리 전투 갑옷: {Josa.Iga(target.Name)} 공격으로 받는 피해 -1 (피해 {amount})");
            }
            // 24039 제트팩 강제 난입 — 장착된 하수인이 공격으로 피해를 받으려 할 때
            // 조우 덱 맨 위 카드를 버리고 그 부스트 아이콘 수만큼 그 공격의 피해를 줄인다.
            // (전에는 적→플레이어 경로인 StrikeTarget 쪽에만 있어 플레이어 공격에 발동하지 않았다.)
            if (!w73Redirected && target != null && target.Def != null && !GameEnded && amount > 0 &&
                target.Attachments.Any(a => a.Def != null && a.Def.Code == "24039" && !IsTextBlanked(a)))
            {
                Card jetTop;
                int icons = V192DiscardTopBoost(out jetTop);   // 구간14 재검수 A
                if (jetTop != null)
                {
                    Say($"제트팩: 조우 덱 위 {jetTop.Name} (부스트 아이콘 {icons})");
                    if (icons > 0)
                    {
                        int beforeJet = amount;
                        amount = Math.Max(0, amount - icons);
                        Say($"제트팩: 공격 피해 -{icons} ({beforeJet} → {amount})");
                    }
                }
            }
            // 웨이브3 GMW 재검사 — 16098 넓은 자세: 각 공격에서 받는 피해 -1(장착 1장마다).
            //  16094 잔혹한 야망: 단일 공격으로 5점을 초과해 받지 않는다.
            if (target != null && target == Villain && !GameEnded && amount > 0)
            {
                int stance = target.Attachments.Count(a => a.Def != null && a.Def.Code == "16098" && !IsTextBlanked(a));
                if (stance > 0)
                {
                    amount = Math.Max(0, amount - stance);
                    Say($"넓은 자세: 네뷸라가 공격으로 받는 피해 -{stance} (피해 {amount})");
                }
                if (amount > 5 && target.Attachments.Any(a => a.Def != null && a.Def.Code == "16094" && !IsTextBlanked(a)))
                {
                    amount = 5;
                    Say("잔혹한 야망: 네뷸라는 단일 공격으로 피해 5점을 초과하여 받지 않습니다.");
                }
            }
            // v3.15.11 — 16045 후속타: 어떤 영웅의 히어로 공격이든 초과 피해를 줄 때 그 양 +1.
            //  (전에는 로켓 플레이어·활성 플레이어 분기 안에만 있어 다른 영웅은 발동하지 않았고, 소진도 했다.)
            // 구간14 판단 — Hero Interrupt(선택)라 사본마다 사용 여부를 묻고,
            //   피해 감소 난입(W112·W92·W93·W116) 뒤에 초과 여부가 확정된 다음 적용한다.
            //   사진 기억 반사로 대상이 바뀌는 경로만 반사 확정 시점에 묻는다.
            void OfferFollowThrough()
            {
                if (attacker == null || target == null || target.Def == null ||
                    (target.Def.Kind != CardType.Minion && target.Def.Kind != CardType.Villain)) return;
                // 구간14 재검수 C — Active의 후속타만이 아니라 전 플레이어의
                // 후속타를 찾고, 공격자가 그 조종자의 히어로일 때만 제시한다
                // ("your hero's attack"). 다른 플레이어 턴에 그 히어로가 공격해도
                // 자기 후속타가 열리고, 남의 후속타는 열리지 않는다.
                foreach (PlayerState owner in PlayersInPlayerOrder())
                {
                    if (owner == null || owner.Defeated || owner.Identity != attacker ||
                        owner.Form != Form.Hero) continue;
                    foreach (Card ft in owner.Play.Where(c => c.Def != null && c.Def.Code == "16045" && !IsTextBlanked(c)).ToList())
                    {
                        int room = Math.Max(0, target.MaxHp - target.Damage);
                        if (room <= 0 || amount <= room) return;
                        var fp = new ChoicePrompt
                        {
                            Title = "후속타",
                            Message = $"히어로의 공격이 초과 피해 {amount - room}점을 줍니다. 후속타로 그 양을 1 늘릴까요? (피해 {amount} → {amount + 1})",
                            PreviewCode = "16045",
                            Mode = ChoiceMode.Interrupt,
                            CancelLabel = "넘어간다",
                            PlayerIndex = owner.Index,
                            PlayerLabel = owner.Label
                        };
                        fp.Add("초과 피해 +1", ft);
                        if (Choose(fp) != 0) continue;
                        amount += 1;
                        Say($"후속타: 초과 피해 +1 (피해 {amount})");
                    }
                }
            }
            if (reflexVictim != null)
            {
                OfferFollowThrough();
                Say($"사진 기억 반사: {Villain.Name}가 받을 최종 피해 {amount}점을 {Josa.Iga(reflexVictim.Name)} 대신 받습니다.");
                Ui.Pause(240);
                DealDamage(reflexVictim, amount, false, "사진 기억 반사", heavy);
                // 웨이브2 재검사 — 피해는 방지됐어도 공격 자체는 해결됐으므로 보복(키워드)은
                // 그대로 적용된다(예: 방패 04103 보복 1). 원거리 공격은 보복을 받지 않는다.
                int reflexRet = GameEnded ? 0 : RetaliateOf(target);
                if (reflexRet > 0 && !rangedOverride && !AttackHasRanged(attacker))
                {
                    Say($"보복 {reflexRet}: {attacker.Name}에게 피해 {reflexRet}점");
                    DealDamage(attacker, reflexRet, false, "보복", sourceCard: target);
                }
                return 0;   // 대상은 피해를 입지 않았다
            }
            // v3.16.14 — 블랙 위도우 준비 강제 난입: 대상(말단 요원)·피해량(방지)이 바뀔 수 있다.
            W112WhenAttacked(attacker, target);   // Wave 11 — 위플래시(60081) 공격받을 때 충전 카운터 제거→공격자 피해
            W92PrepCtx w92Prep = W92BeforePlayerAttack(attacker, ref target, ref amount);
            amount = W93AerialDogfightReduce(attacker, target, amount, rangedOverride);   // v3.16.14 — 공중전(50159)
            amount = W116StealthModify(amount, attacker, target);   // Wave 11 구간 F — 은신 숙련(63014) 강제 난입 피해 ±3
            OfferFollowThrough();   // 구간14 판단 — 감소 난입 뒤 초과 확정 후 후속타(16045)
            int v192RoomBefore = target != null ? Math.Max(0, target.MaxHp - target.Damage) : 0;   // v3.15.10 승리의 순간
            int v192Dealt = amount;
            // v3.15.17 — 관통(RRG Piercing p.32): 피해를 주기 전에 강인함을 버리되,
            //   최종 입힌 피해가 0이면(0피해 공격 · DealDamage 내부 방지(그루트 성장 카운터 · 방어구 흡수 등))
            //   벗긴 강인함을 되돌린다. "would deal no damage"면 강인함을 버리지 않기 때문이다.
            //   벗기기 전 장수를 저장해 두었다가 DealDamage 반환값이 0이면 복원한다.
            //   (강인함 자체가 피해를 막는 경로는 벗긴 뒤라 DealDamage 가 타지 않는다.)
            bool piercing = piercingOverride || W64ForcePiercing ||
                (attacker != null && AttackHasPiercing(attacker));
            if (W64ForcePiercing && target != null) Say("울버린의 발톱: 이 공격은 관통을 얻습니다.");
            int toughBefore = 0;
            if (piercing && target != null && target.Tough && amount > 0)
            {
                toughBefore = SnapshotToughCards(target);
                StripAllTough(target, "관통");
            }
            // 웨이브4 재검사 — 잔혹한 야망(22004): 네뷸라의 모든 공격이 압살을 얻는다.
            if (!overkill && NebulaRuthlessActive(attacker)) overkill = true;
            // 항목12 — 아군 대상 공격의 초과 피해는 빌런에게 넘어가지 않는다.
            if (w73Redirected) overkill = false;
            // 웨이브3 확인 필요 11 — 쾌재·"죽였어!"는 로켓 아이덴티티가 준 피해만 센다.
            Card prevStrikeAttacker = GmwCurrentStrikeAttacker;
            GmwCurrentStrikeAttacker = attacker;
            bool prevW66Piercing = W66CurrentAttackPiercing;   // 39051 뱀파이어 관통 2배
            W66CurrentAttackPiercing = piercing;
            int dealt;
            try { dealt = DealDamage(target, amount, overkill, source, heavy); }
            finally { GmwCurrentStrikeAttacker = prevStrikeAttacker; W66CurrentAttackPiercing = prevW66Piercing; }
            postPreventionAmount = LastDealDamagePostPrevention;   // Wave 11 중앙 검수 — 정확 격파는 방지 후 피해량 기준 (구간14 재검수 B — out으로 호출처에 전달)
            LastStrikePostPreventionAmount = postPreventionAmount;   // 구간13 — 난전 속으로(13013) 초과 피해 계산용
            if (piercing && toughBefore > 0 && dealt <= 0) RestoreToughCards(target, toughBefore);
            // v3.15.16 — 공격 해결 뒤 격발을 공용 큐로 해결한다(RRG v1.8 p.13 공격 해결 순서 7~8단계
            //   + p.5 동시 타이밍 우선순위 4단계: 7단계 강제 능력 → 8단계 일반 능력).
            //   · 강제 반응(41등급): 보복(키워드, p.13 7단계 "forced abilities (such as the retaliate keyword)"),
            //     쇼커 24045·파워 스톤 16149·폭력적 성향 27165·이제 화났어! 27078·베놈 복수
            //     (SmAfterAttackDamage 안 — 데이터 원문이 모두 Forced Response), 후드 쇼커.
            //     같은 강제 등급 안은 접수 순서(FIFO)라 예전 호출 순서와 같다.
            //   · 일반 반응(42등급): 승리의 순간 12030(히어로 반응)·적을 추적하다 01052/16041.
            //   보복 피해로 공격자가 쓰러져도 "공격한 뒤" 격발은 이미 충족됐으므로(2026-12-12 결정),
            //   격파 판정·초과 피해는 큐에 담기 전에(보복과 무관하게) 확정해 둔다.
            bool heroDefeatedTarget = false;
            int v192Excess = 0;
            if (!GameEnded && attacker == Identity && target != null && target.Def != null)
            {
                heroDefeatedTarget = (target.Def.Kind == CardType.Minion && !Minions.Contains(target)) ||
                                     (target == Villain && VillainStage != stageBefore);
                if (heroDefeatedTarget) v192Excess = Math.Max(0, v192Dealt - v192RoomBefore);
            }
            // 보복 수치도 큐에 담기 전에 확정한다 — 강제 반응들의 해결이 보복 수치에 영향을 주지 않으며
            // (파워 스톤 이동은 공격력, 쇼커 기절은 공격자 상태만 바꾼다), 예전 코드도 같은 시점에 계산했다.
            Card retaliator = target;
            if (target != null && target.Def != null && target.Def.Kind == CardType.Villain &&
                VillainStage != stageBefore && Villain != null)
                retaliator = Villain;
            bool targetInPlay = false;
            PlayerState retaliatorOwner = retaliator == null ? null
                : Players.FirstOrDefault(q => q != null && q.Identity == retaliator);
            if (retaliator != null)
            {
                // 항목12 — 환영으로 다른 플레이어 아이덴티티가 대상이 될 수 있다.
                if (retaliatorOwner != null) targetInPlay = !GameEnded && !retaliatorOwner.Defeated;
                else if (retaliator.Def != null && retaliator.Def.Kind == CardType.Ally) targetInPlay = AllPlay.Contains(retaliator);
                else targetInPlay = Enemies.Contains(retaliator);
            }
            int ret = targetInPlay ? RetaliateOf(retaliator) : 0;
            // 히어로 보복은 업그레이드 보정까지 PlayerState.HeroRetaliate가 센다.
            // RetaliateOf와 겹치는 오라가 있어 합산하지 않고 큰 쪽을 쓴다.
            if (targetInPlay && retaliatorOwner != null && retaliatorOwner.Form == Form.Hero)
                ret = Math.Max(ret, retaliatorOwner.HeroRetaliate);
            // 구간65 E4/A3 — 다중 타격 공격은 타격마다가 아니라 공격 전체에
            // 보복이 한 번이라, 호출처가 보복을 따로 지급할 때 억제한다.
            bool retaliateApplies = ret > 0 && attacker != null && !rangedOverride && !AttackHasRanged(attacker) && !suppressRetaliate;
            var attackQueue = new TriggerQueue();
            Card queueAttacker = attacker;
            Card queueTarget = target;
            Card queueRetaliator = retaliator;   // 정리4 묶음A — 보복 출처는 실제 보복 캐릭터
            int queueAmount = amount;
            int queueDealt = dealt;
            attackQueue.Enqueue(TriggeredAbility.ForcedResponse("공격 후 반응(시나리오)", "공격받은 뒤",
                () => { SmAfterAttackDamage(queueAttacker, queueTarget, queueDealt); return true; }));   // 27165는 실제 입은 피해 기준
            // 웨이브5 재검사 — 샌드맨(31035): 공격으로 피해를 받은 뒤 조우 덱 위 7장 버리기.
            if (queueTarget != null && queueTarget.Def != null && queueTarget.Def.Code == "31035" && dealt > 0)
                attackQueue.Enqueue(TriggeredAbility.ForcedResponse("샌드맨", "공격으로 피해를 받은 뒤",
                    () => { W5FSandmanDiscard(); return true; }));
            attackQueue.Enqueue(TriggeredAbility.ForcedResponse("쇼커", "공격받은 뒤",
                () => { HoodAfterAttackedMinion(queueTarget, queueAttacker); return true; }));
            attackQueue.Enqueue(TriggeredAbility.ForcedResponse("세바스찬 쇼", "공격받은 뒤",
                () => { W84AfterSebastianShawAttacked(queueTarget); return true; }));   // v3.16.11 — 헬파이어 모듈러
            attackQueue.Enqueue(TriggeredAbility.ForcedResponse("파워 스톤", "공격으로 피해 3점 이상",
                () => { GmwPowerStoneAfterAttack(queueAttacker, queueTarget, queueAmount); return true; }));
            attackQueue.Enqueue(TriggeredAbility.ForcedResponse("보복 " + ret, "공격받은 뒤",
                () =>
                {
                    if (!retaliateApplies || GameEnded) return true;
                    Say($"보복 {ret}: {queueAttacker.Name}에게 피해 {ret}점");
                    DealDamage(queueAttacker, ret, false, "보복", sourceCard: queueRetaliator);
                    return true;
                }));
            // 2026-12-24 — 초인적 힘(01028): 기본 공격·공격 이벤트만이 아니라 비이벤트
            // 공격 능력까지, 쉬헐크의 모든 공격 뒤 강제 반응한다. 공용 경로인 여기서
            // 강제 등급으로 넣는다(기본 공격·이벤트 종료 시점의 기존 호출은 카드가 이미
            // 버려져 있어 무동작이라 중복되지 않는다). 다중 대상 공격은 대상마다 별개의
            // 공격이라 첫 대상에서 버려지고 그 적을 기절시킨다.
            if (attacker != null && attacker == Identity && HeroDef != null && HeroDef.Code == "01019a" &&
                queueTarget != null && queueTarget.Def != null &&
                (queueTarget.Def.Kind == CardType.Minion || queueTarget.Def.Kind == CardType.Villain))
            {
                Card shTarget = queueTarget;
                attackQueue.Enqueue(TriggeredAbility.ForcedResponse("초인적 힘", "쉬헐크가 공격한 뒤",
                    () => { Wave1BForcedSuperhumanStrength(shTarget); return true; }));
            }
            if (heroDefeatedTarget)
            {
                int excess = v192Excess;
                attackQueue.Enqueue(TriggeredAbility.OptionalResponse("승리의 순간", "공격으로 적을 격파한 뒤",
                    () => { V192OfferVictoriousMoment(excess); return true; }));
                // 웨이브7 검수(43) — 치명타(43016)도 같은 공격 뒤 반응 창에서 제시한다.
                Card critTarget = queueTarget;
                attackQueue.Enqueue(TriggeredAbility.OptionalResponse("치명타", "적을 공격한 뒤",
                    () => { W74OfferCriticalHit(critTarget); return true; }));
                attackQueue.Enqueue(TriggeredAbility.OptionalResponse("적을 추적하다", "공격으로 적을 격파한 뒤",
                    () => { OfferChaseThemDown(); return true; }));
                W98QueueDefeatResponses(attackQueue);   // Wave 9 — 치명적인 수호자·은밀 잠입·윈터 마스크
                int w106Excess = excess;
                attackQueue.Enqueue(TriggeredAbility.OptionalResponse("힘의 왕자", "적을 공격해 격파한 뒤",
                    () => { W106OfferPrinceOfPower(w106Excess); return true; }));   // Wave 10 — 힘의 왕자(59017) 초과 피해만큼 치료
            }
            if (!heroDefeatedTarget && attacker != null && attacker == Identity && queueTarget != null &&
                queueTarget.Def != null && (queueTarget.Def.Kind == CardType.Minion || queueTarget.Def.Kind == CardType.Villain))
            {
                Card critTarget2 = queueTarget;
                attackQueue.Enqueue(TriggeredAbility.OptionalResponse("치명타", "적을 공격한 뒤",
                    () => { W74OfferCriticalHit(critTarget2); return true; }));
            }
            ResolveTriggerQueue(attackQueue);
            W92AfterPlayerAttack(w92Prep);   // v3.16.14 — 준비 공격 뒤 효과·건틀릿 반응(보복 뒤)
            W93AfterPlayerAttack(queueAttacker, queueTarget, queueDealt);   // v3.16.14 — 검·블래스터·썬더볼트 교전·행인들
            W106AfterPlayerAttack(queueAttacker, queueTarget, queueDealt);  // Wave 10 — 레르나 히드라(59037) 선택
            W102AfterAnyAttack(queueAttacker, queueTarget);   // 구간56 A4 — 에너지 채널 강제 반응(모든 공격)
            // Wave 11 구간 D — 족치기(61035): 공격해 하수인을 정확히 격파(초과 0)한 뒤 반응
            if (!GameEnded && queueTarget != null && queueTarget.Def != null &&
                queueTarget.Def.Kind == CardType.Minion && !Minions.Contains(queueTarget) &&
                queueDealt > 0 && postPreventionAmount == v192RoomBefore && queueDealt == v192RoomBefore)
                W114AfterExactMinionDefeat(queueAttacker, queueTarget.Def, ControllerOf(queueAttacker) ?? Active);
            W116AfterStrike(attacker, target, postPreventionAmount, w116HpBefore, stageBefore);   // Wave 11 중앙 검수 — 방지 후 피해량·빌런 단계 스냅샷 전달
            W111AfterAttackRadar(attacker, target);   // Wave 11 중앙 검수 — 레이더 센스(60005)는 기본 공격만이 아니라 모든 공격 뒤
            W72AfterPlayerAttack(queueAttacker, queueTarget);   // 웨이브7 검수 C — 스트라이프 (III)
            // v3.15.21 — 히어로 공격 능력 전반(기본 공격·공격 이벤트·업그레이드/아이덴티티
            //   공격 능력)이 지나는 공용 경로라, 여기서 공격 하나마다 야른비외른(06019)과
            //   전투의 분노(06018)를 제시한다. 개별 공격이 나뉜 이벤트에서는 공격 사이에,
            //   여러 대상을 치는 공격에서는 대상마다 제시된다. 이벤트 종료 시점의 제시는
            //   HeroStrikeJarnOffered/HeroStrikeFuryOffered 기록으로 중복을 막는다.
            if (!GameEnded && attacker != null && attacker == Identity && target != null && target.Def != null &&
                (target.Def.Kind == CardType.Minion || target.Def.Kind == CardType.Villain))
            {
                bool strikeMinionDefeated = target.Def.Kind == CardType.Minion && !Minions.Contains(target);
                Wave1BAfterHeroStrike(target, strikeMinionDefeated);
            }
            // 웨이브5 재검사 D — 27182 소형 다트: 히어로가 공격한 뒤(기본 공격만이 아니다).
            if (!GameEnded && attacker != null && attacker == Identity &&
                target != null && target.Def != null &&
                (target.Def.Kind == CardType.Minion || target.Def.Kind == CardType.Villain))
                SmAfterHeroAttackDarts();
            // 도전 수락(19028) 강제 반응: 드랙스가 단일 공격으로 실제로 4점 이상을 줬으면 버린다.
            // 기본 공격만이 아니라 공격 이벤트 등 모든 드랙스 공격에 적용된다.
            if (!GameEnded && attacker != null && attacker == Identity && IsDrax && target != null &&
                dealt >= 4 && target.Attachments.Any(a => a.Def.Code == "19028"))
            {
                Card chal = target.Attachments.First(a => a.Def.Code == "19028");
                target.Attachments.Remove(chal);
                chal.Host = null;
                ToEncounterDiscard(chal);
                Say("도전 수락: 단일 공격으로 4점 이상을 줘 이 카드를 버립니다.");
            }
            // 항목12 — 호출부가 원래 적을 공격한 것으로 기록하지 않게 교체 대상을 남긴다.
            LastStrikeRedirectedTo = w73Redirected && target != null && !Enemies.Contains(target)
                ? target : null;
            return dealt;
        }

        /// <summary>
        /// 적을 추적하다(01052·16041·28011) — 히어로가 공격으로 적을 격파하면 손에서 내어 위협 2를 제거한다.
        /// 웨이브5 검수 — 노바 팩 재판 28011도 같은 창을 쓰고, 장수 제한이 없어
        /// 같은 격파에 손의 여러 장을 각각 쓸 수 있다(거절한 사본은 다시 묻지 않는다).
        /// </summary>
        public void OfferChaseThemDown()
        {
            var declined = new HashSet<Card>();
            while (!GameEnded)
            {
                if (Threat <= 0 && !SideSchemes.Any(sc => sc.Threat > 0)) return;
                Card ev = Hand.FirstOrDefault(c => !declined.Contains(c) &&
                    (c.Def.Code == "01052" || c.Def.Code == "16041" || c.Def.Code == "28011"));
                if (ev == null) return;
                ChoicePrompt p = new ChoicePrompt
                {
                    Title = "적을 추적하다",
                    Message = "히어로가 적을 격파했습니다. 손에서 내서 위협 2를 제거할까요?",
                    PreviewCode = ev.Def.Code,
                    Mode = ChoiceMode.Interrupt,
                    CancelLabel = "넘어간다",
                    Amount = 2
                };
                p.Add("사용한다 — 음모 하나에서 위협 2 제거", ev, ev.Name + " (손패)");
                if (Choose(p) != 0) { declined.Add(ev); continue; }
                if (!Hand.Contains(ev)) return;
                DiscardFromHand(ev);
                // 코어 재검사 — Response (thwart)라 혼란 상태면 혼란만 제거하고 위협은 제거하지 않는다.
                if (Identity != null && Identity.Confused)
                {
                    Identity.Status &= ~Status.Confused;
                    Say("적을 추적하다: 혼란 상태라 위협을 제거하지 못하고 혼란만 제거합니다.");
                    Ui.Animate(AnimKind.Status, Identity.Uid, "혼란!");
                    Ui.Refresh();
                    continue;
                }
                Say("적을 추적하다! 음모에서 위협 2 제거");
                Ui.Animate(AnimKind.Banner, null, "적을 추적하다!");
                // 구간14 확정4 — Response (thwart)라 순찰 중에는 메인 음모가 후보에서
                //   빠진다(01052·16041·28011 공용 경로).
                Card sch = PickSchemeForThreatRemoval(2, true);
                if (sch != null) RemoveThreat(sch, 2, "적을 추적하다", ThreatRemovalSource.HeroThwart);
                Ui.Refresh();
            }
        }

        /// <summary>헐크 — 강제 반응: 공격한 뒤 덱 맨 위 카드를 버리고 그 자원에 따라 효과.</summary>
        private void HulkForcedResponse(Card hulk)
        {
            // 코어 재검사 — 덱이 비었으면 버린 더미 맨 위 카드를 그대로 쓰는 게 아니라
            // 버린 더미를 섞어 새 덱을 만든 뒤 맨 위를 버린다(TopDiscardCandidate 공용 경로).
            Card top = TopDiscardCandidate();
            if (top == null) { Say("헐크: 버릴 카드가 없습니다."); return; }
            string res = top.Def.Res.Count == 0 ? "자원 없음" : string.Join("·", top.Def.Res.Select(ResName));

            bool phys = top.Def.Res.Contains("physical") || top.Def.Res.Contains("wild");
            bool energy = top.Def.Res.Contains("energy") || top.Def.Res.Contains("wild");
            bool mental = top.Def.Res.Contains("mental") || top.Def.Res.Contains("wild");

            int reps = W71PresenceRepetitions(top, Active, phys || energy || mental);
            // v1.8.6 — 버린 카드 아래에 실제 적용되는 효과를 적어 준다.
            var applied = new List<string>();
            if (phys) applied.Add(Enemies.Any(e => e != null) ? "적 하나에게 피해 2 (대상은 창을 닫은 뒤 선택)" : "적 하나에게 피해 2 — 고를 적이 없어 적용 없음");
            if (energy) applied.Add("모든 캐릭터에게 피해 1");
            if (mental) applied.Add("헐크를 버린다");
            string effectText = applied.Count > 0 ? string.Join(" + ", applied) + (reps > 1 ? $" (×{reps})" : "") : "적용되는 효과 없음";
            string wildNote = top.Def.Res.Contains("wild") ? " (만능 — 세 효과 모두)" + W71WildDoublingNote(new[] { top }, Active) : "";
            Ui.RevealTaken(new List<Card> { top }, $"헐크 강제 반응 — 덱 맨 위 카드 자원 {res}{wildNote} → {effectText}");
            Say($"헐크 — 덱 맨 위 {Josa.Eul(top.Name)} 버립니다. (자원: {res}) → 적용: {effectText}");
            // 같은 카드를 Ui.Notify로 다시 알리던 중복 알림은 제거했다(공개 창 캡션에 자원·효과를 모두 적음).

            for (int rep = 0; rep < reps && !GameEnded; rep++)
            {
            if (phys)
            {
                Card target = PickEnemy("헐크 — 피해 2", true, true, true, null, true);   // 피해 효과는 공격이 아니다(경호 무시, v1.9.1) · 강제 반응이라 취소 불가(2026-12-24)
                if (target != null)
                {
                    Say($"헐크: 육체 — {target.Name}에게 피해 2점");
                    DealDamage(target, 2, false, "헐크", true);
                }
                else Say("헐크: 육체 — 고를 적이 없어 피해 2를 적용하지 못합니다.");
            }
            if (energy && !GameEnded)
            {
                Say("헐크: 에너지 — 모든 캐릭터에게 피해 1점");
                Ui.Animate(AnimKind.Banner, null, "모든 캐릭터에 피해 1!");
                // 코어 검수 A — "each character": 모든 플레이어 아이덴티티·동료, 하수인, 모든 빌런
                //   (다중 빌런 시나리오는 Enemies 가 CrewVillains 전원을 준다).
                //   동시 피해라 Begin/EndEnemyDamageBatch 로 감싼다(울트론 III 드론 면역 판정, 01022 패턴).
                var chars = new List<Card>();
                foreach (PlayerState p in PlayersInPlayerOrder())
                    if (!p.Defeated && p.Identity != null) chars.Add(p.Identity);
                chars.AddRange(AllPlay.Where(x => x.Def != null && x.Def.Kind == CardType.Ally).ToList());
                chars.AddRange(Enemies.ToList());
                BeginEnemyDamageBatch();
                foreach (Card ch in chars)
                {
                    if (GameEnded) break;
                    if (ch == null) continue;
                    DealDamage(ch, 1, false, "헐크 (에너지)");
                }
                EndEnemyDamageBatch();
            }
            if (mental && !GameEnded)
            {
                Say("헐크: 정신 — 헐크를 버립니다.");
                if (Play.Contains(hulk)) DiscardFromPlay(hulk, "헐크 (정신)");
            }
            }
            Ui.Refresh();
        }

        // ────────────────────────────────────────── 능력 사용

        // 멀티 M-6 — ActivateHelpCard가 activate-help로 이미 기록한 경우 안쪽 기록을 막는다.
        internal int SuppressActivateLog;

        public void ActivateCard(Card c)
        {
            if (!RequirePlayerPhase()) return;
            if (c == null) return;
            // 봇 검수 — 뒷면 포로/끼워진 카드는 클릭해도 능력이 발동하지 않는다.
            if (c.FaceDown)
            {
                Say("뒷면 카드는 능력을 사용할 수 없습니다.");
                Ui.Sound(SoundKind.Deny);
                return;
            }
            if (W74MercBlocks(c))
            {
                Say("입담 좋은 용병: 다른 플레이어는 웨이드의 턴 동안 카드 능력을 해결할 수 없습니다.");
                Ui.Sound(SoundKind.Deny);
                return;
            }
            // 구간2 재검수 — 본문이 무효인 카드는 인쇄 행동을 발동할 수 없다(헬리캐리어 01092 등).
            if (IsTextBlanked(c))
            {
                Say($"{c.Name}: 본문이 무효라 행동을 사용할 수 없습니다.");
                Ui.Sound(SoundKind.Deny);
                return;
            }
            // v1.9.1 (원칙 1) — 화살표 왼쪽 비용을 지금 치를 수 없으면 발동 자체를 막는다.
            string abilityBlock = AbilityBlockReason(c);
            if (abilityBlock != null)
            {
                Say(abilityBlock);
                Ui.Sound(SoundKind.Deny);
                return;
            }
            // 멀티 M-6 — 실제로 발동을 시도하는 카드 활성화 명령을 남긴다.
            if (SuppressActivateLog <= 0) LogAction("activate", c);
            // v1.9.1 (원칙 1) — 발동 도중 취소하면 발동 전 상태로 되돌린다.
            // (카드 플레이와 같은 스냅샷을 쓴다. 이미 카드 플레이 트랜잭션 안이면 그쪽이 되돌린다.)
            bool ownTxn = _playTxn == null;
            PlayTxn txn = ownTxn ? SnapshotPlay() : null;
            if (ownTxn) _playTxn = txn;
            try
            {
                using (EffectScope(c)) ActivateCardCore(c);
            }
            catch (PlayCanceledException)
            {
                if (!ownTxn) throw;
                RestorePlay(txn);
                Say($"{c.Name}: 발동을 취소했습니다. 비용과 카드가 되돌아갑니다.");
                Ui.Sound(SoundKind.Deny);
                Ui.Refresh();
            }
            finally
            {
                if (ownTxn) _playTxn = null;
            }
        }

        private void ActivateCardCore(Card c)
        {
            // GMW — '첫 번째 플레이어 행동'이 적힌 음모·환경 카드를 직접 눌러도 그 행동을 쓴다.
            // (전에는 밀라노를 눌러 목록에서 골라야만 해서, 압제의 함대를 눌러도 아무 일도 없었다.)
            if (GmwFirstPlayerAction(c)) { Ui.Refresh(); return; }
            // 위대한 수집품 (1B) 히어로 행동 — 메인 음모 자체를 눌러 수집품 카드를 고른다(2026-12-18).
            // 전에는 PC판에서 수집품 카드를 직접 눌러야만 했고 모바일에는 경로가 없었다.
            if (GmwCollectionSchemeAction(c)) { Ui.Refresh(); return; }
            // 빌런·아이덴티티 장착물 해제(히어로/일상 행동) — PC판은 ActivateAttachment를
            // 직접 부르지만 모바일·봇은 공용 ActivateCard로 오므로 여기서 연결한다(2026-12-18).
            // 전에는 모바일에서 장착 카드를 눌러도 확대 창만 열리고 제거할 방법이 없었다.
            if (IsRemovableAttachment(c)) { ActivateAttachment(c); Ui.Refresh(); return; }
            // v3.5 — 27131 흔한 범죄자: 하수인을 클릭해 쓰는 일상 행동.
            if (V35AlterEgoMinionAction(c)) { Ui.Refresh(); return; }
            // v3.5 — 21185 시스템 충격: 손에서 쓰는 일상 행동.
            if (V35SystemShockAction(c)) { Ui.Refresh(); return; }
            // v3.3 — 장착물·환경 카드의 히어로 행동(검증기상 Activate 핸들러를 쓸 수 없다).
            if (W72CardAction(c)) { Ui.Refresh(); return; }   // 웨이브7 검수 C — 의무/장착/환경 행동
            if (W94CardAction(c)) { Ui.Refresh(); return; }   // v3.16.14 — 증거/이사/캠페인 행동
            if (W99CardAction(c)) { Ui.Refresh(); return; }   // Wave 9 코드 55 — 강제 행동 · 왕관 · 사슬 등
            if (W102CardAction(c)) { Ui.Refresh(); return; }  // Wave 10 — 등록 찬성파 리더부 행동
            if (W103CardAction(c)) { Ui.Refresh(); return; }  // Wave 10 — 저항군 리더부 행동
            if (W104CardAction(c)) { Ui.Refresh(); return; }  // Wave 10 — 신서조이드 행동
            if (W111CardAction(c)) { Ui.Refresh(); return; }  // Wave 11 — 감각 과부하·킹핀 밑에서 자람 행동
            if (W112CardAction(c)) { Ui.Refresh(); return; }  // Wave 11 — 전기 충전·명령 의무 강제 행동
            if (W113CardAction(c)) { Ui.Refresh(); return; }  // Wave 11 구간 C — 투옥됨·지명 수배·환경/장착 행동
            if (W97CardAction(c)) { Ui.Refresh(); return; }   // Wave 9 코드 53 — 테크 팩 · 할렘의 수호자
            if (W98CardAction(c)) { Ui.Refresh(); return; }   // Wave 9 — 첨단 무장 해제 · 얼음에 갇히다 공격
            if (SmAttachmentHeroAction(c)) { Ui.Refresh(); return; }
            // v2.1 — 새 카드 등록 시스템이 먼저 처리한다(등록된 카드만).
            if (Cards.CardSystem.TryActivate(this, c)) { Ui.Refresh(); return; }
            if (ActivateWave2(c)) { Ui.Refresh(); return; }
            if (ActivateWave1B(c)) { Ui.Refresh(); return; }
            if (ActivateWave1(c)) { Ui.Refresh(); return; }
            // v1.8.9 — 비전(01068)은 '행동' 능력이라 소진 비용이 없다(소진 중에도 쓸 수 있다).
            if (c.Exhausted && c.Def.Code != "01093" && c.Def.Code != "01068") { Say($"{Josa.Iga(c.Name)} 이미 소진되었습니다."); Ui.Sound(SoundKind.Deny); return; }
            // v2.4 — 코어 발동 카드(01093 불굴의 의지 · 01068 비전)의 본문은 카드 핸들러(Activate)로 옮겼다.
            switch (c.Def.Code)
            {
                default:
                    // 2026-12-24 구간5 — 직접 발동 능력이 없는 카드 클릭 안내 문구는 내지 않는다.
                    Ui.Sound(SoundKind.Deny);
                    return;
            }
            Ui.Refresh();
        }

        private bool RequirePlayerPhase()
        {
            if (GameEnded) return false;
            if (Phase != Phase.Player)
            {
                Say("지금은 플레이어 페이즈가 아닙니다.");
                return false;
            }
            return true;
        }
    }
}
