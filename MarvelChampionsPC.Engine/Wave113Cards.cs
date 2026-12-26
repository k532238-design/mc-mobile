using System;
using System.Collections.Generic;
using System.Linq;

namespace MarvelChampionsPC.Engine
{
    /// <summary>
    /// Wave 11 구간 C — Fear No Evil 시나리오 뒷부분 + 모듈러 카드별 효과 본체.
    /// 등록은 Cards/Handlers/Wave113Handlers.cs, 공용 상태·훅은 Wave113.cs.
    /// </summary>
    public sealed partial class Game
    {
        // ────────────────────────────────────────── 미술품(60122~60125)

        /// <summary>미술품 장착 — 붙은 뒤 상태 카드 강제 반응까지 해결한다.</summary>
        public void W113AttachArt(Card art, Card host, string source)
        {
            if (art == null || host == null) return;
            W113AttachTo(art, host, source);
            if (IsTextBlanked(art)) return;
            switch (art.Def.Code)
            {
                case "60122": AddStatus(host, Status.Confused, art.Name); break;
                case "60124": AddStatus(host, Status.Tough, art.Name); break;
                case "60125": AddStatus(host, Status.Stunned, art.Name); break;
                // 60123 영감을 주는 도자기: 확고 상시 효과(W113IsStalwart)
            }
            Ui.Refresh();
        }

        /// <summary>빌런/아이덴티티에게 장착된 미술품 목록.</summary>
        public List<Card> W113ArtOn(Card host) =>
            host == null ? new List<Card>()
                : host.Attachments.Where(a => HasTrait(a, "Art")).ToList();

        // ────────────────────────────────────────── 장착

        public bool W113Attach(Card attachment)
        {
            if (attachment == null || attachment.Def == null) return false;
            string code = attachment.Def.Code;
            switch (code)
            {
                case "60122": case "60123": case "60124": case "60125":
                    W113AttachArt(attachment, Villain, attachment.Name);
                    return true;
                case "60129a": // 선두 — 영속, 빌런에게
                    W113AttachTo(attachment, Villain, attachment.Name);
                    return true;
                case "60143": // 마스터 키 — 영속, 빌런에게
                    W113AttachTo(attachment, Villain, attachment.Name);
                    return true;
                case "60164": // 베어 허그 — 킹핀 무술가면 히어로에게, 아니면 쇄도
                    if (Villain != null && HasTrait(Villain, "Martial Artist"))
                        W113AttachTo(attachment, Identity, attachment.Name);
                    else
                    {
                        Say("베어 허그: 킹핀에게 [[무술가]] 특성이 없어 쇄도를 얻습니다.");
                        ResetCard(attachment);
                        ToEncounterDiscard(attachment);
                        Surge("베어 허그");
                    }
                    if (attachment.Host != null) attachment.Counters = 3;
                    return true;
                case "60165": // 제임스 웨슬리 — 킹핀에게 + 뒷면 부스트
                    W113AttachTo(attachment, Villain, attachment.Name);
                    W113GiveFacedownBoost(Villain, attachment.Name);
                    return true;
                case "60166": // 킹핀의 지팡이 — 킹핀에게, 당신은 기절
                    W113AttachTo(attachment, Villain, attachment.Name);
                    AddStatus(Identity, Status.Stunned, attachment.Name);
                    return true;
                case "60167": // 근육 덩어리 — 킹핀 무술가면 킹핀에게, 아니면 쇄도
                    if (Villain != null && HasTrait(Villain, "Martial Artist"))
                        W113AttachTo(attachment, Villain, attachment.Name);
                    else
                    {
                        Say("근육 덩어리: 킹핀에게 [[무술가]] 특성이 없어 쇄도를 얻습니다.");
                        ResetCard(attachment);
                        ToEncounterDiscard(attachment);
                        Surge("근육 덩어리");
                    }
                    return true;
                case "60168": // 버네사 피스크 — 킹핀에게, 당신은 혼란
                    W113AttachTo(attachment, Villain, attachment.Name);
                    AddStatus(Identity, Status.Confused, attachment.Name);
                    return true;
                case "60186": // 스포츠카 — 공격력 최고 적(차량 없는)
                    // 구간63 P4 — 인쇄값이 아니라 현재 공격력 기준이다.
                    return W113AttachVehicle(attachment,
                        e => e == Villain ? VillainAtk : MinionAtk(e), highest: true);
                case "60187": // 오토바이 — 암약력 최고 적
                    return W113AttachVehicle(attachment,
                        e => e == Villain ? VillainScheme : EnemySchemeValue(e), highest: true);
                case "60188": // 다용도 밴 — 남은 체력 최소 적
                    return W113AttachVehicle(attachment,
                        e => e.MaxHp - e.Damage, highest: false);
                case "60191": // 비행 혈청 — 비행 없는 적, 없으면 쇄도
                {
                    var pool = W113Enemies().Where(e => !HasTrait(e, "Aerial")).ToList();
                    if (pool.Count == 0)
                    {
                        Say("비행 혈청: 장착할 [[비행]] 없는 적이 없어 쇄도를 얻습니다.");
                        ResetCard(attachment);
                        ToEncounterDiscard(attachment);
                        Surge("비행 혈청");
                        return true;
                    }
                    Card host = pool.Count == 1 ? pool[0]
                        : PickCharacter("비행 혈청 — 장착할 적", pool, true) ?? pool[0];
                    W113AttachTo(attachment, host, attachment.Name);
                    if (!host.GrantedTraits.Contains("Aerial")) host.GrantedTraits.Add("Aerial");
                    return true;
                }
                case "60195": // 얼음처럼 차가운 — 기본 체력 최고 하수인 + 강인함
                case "60196": // 대리석처럼 단단한
                {
                    if (Minions.Count == 0)
                    {
                        Say($"{attachment.Name}: 장착할 하수인이 없어 쇄도를 얻습니다.");
                        ResetCard(attachment);
                        ToEncounterDiscard(attachment);
                        Surge(attachment.Name);
                        return true;
                    }
                    int maxHp = Minions.Max(m => m.Def.Hp);
                    var pool = Minions.Where(m => m.Def.Hp == maxHp).ToList();
                    Card host = pool.Count == 1 ? pool[0]
                        : PickCharacter(attachment.Name + " — 장착할 하수인", pool, true) ?? pool[0];
                    W113AttachTo(attachment, host, attachment.Name);
                    AddStatus(host, Status.Tough, attachment.Name);
                    return true;
                }
            }
            return false;
        }

        /// <summary>구간63 E12 — 이 장착물이 하수인에게 장착될 수 있는가(비틀 60197).
        /// 영문 본문의 장착 대상 문구로 판정한다. 킹핀·빌런·히어로·아이덴티티 전용은 제외.</summary>
        public bool W113CanAttachToMinion(CardDef def, Card minion)
        {
            if (def == null || def.Kind != CardType.Attachment) return false;
            string text = (def.TextEn ?? "").ToLowerInvariant();
            if (text.Contains("attach to kingpin") || text.Contains("attach to the villain") ||
                text.Contains("attach to your hero") || text.Contains("attach to your identity") ||
                text.Contains("attach to an ally") || text.Contains("attach to your ally"))
                return false;
            bool ok = text.Contains("attach to the enemy") || text.Contains("attach to an enemy") ||
                      text.Contains("attach to the minion") || text.Contains("attach to a minion") ||
                      text.Contains("attach to a character") || text.Contains("attach to the character") ||
                      (text.Contains("attach to a non-") && text.Contains("enemy"));
            if (!ok) return false;
            if (minion != null)
            {
                // 차량은 [[차량]] 장착물이 없는 적에게만, 비행 혈청은 [[비행]] 없는 적에게만.
                if (HasTraitForDef(def, "Vehicle") &&
                    minion.Attachments.Any(a => HasTrait(a, "Vehicle"))) return false;
                if (def.Code == "60191" && HasTrait(minion, "Aerial")) return false;
            }
            return true;
        }

        public List<Card> W113Enemies()
        {
            var list = new List<Card>();
            if (Villain != null) list.Add(Villain);
            list.AddRange(Minions);
            return list;
        }

        private bool W113AttachVehicle(Card attachment, Func<Card, int> stat, bool highest)
        {
            var pool = W113Enemies()
                .Where(e => !e.Attachments.Any(a => HasTrait(a, "Vehicle"))).ToList();
            if (pool.Count == 0)
            {
                Say($"{attachment.Name}: [[차량]] 장착물이 없는 적이 없어 쇄도를 얻습니다.");
                ResetCard(attachment);
                ToEncounterDiscard(attachment);
                Surge(attachment.Name);
                return true;
            }
            int best = highest ? pool.Max(stat) : pool.Min(stat);
            var tied = pool.Where(e => stat(e) == best).ToList();
            Card host = tied.Count == 1 ? tied[0]
                : PickCharacter(attachment.Name + " — 장착할 적", tied, true) ?? tied[0];
            W113AttachTo(attachment, host, attachment.Name);
            attachment.Counters = 0;
            return true;
        }

        // ────────────────────────────────────────── 클릭 행동

        public bool W113IsActivatable(Card c) => c != null && c.Def != null &&
            (W113Code(c, "60122") || W113Code(c, "60123") || W113Code(c, "60124") ||
             W113Code(c, "60125") || W113Code(c, "60150") || W113Code(c, "60152") ||
             W113Code(c, "60153") || W113Code(c, "60154") || W113Code(c, "60155") ||
             W113Code(c, "60161b") || W113Code(c, "60165") ||
             W113Code(c, "60168") || W113Code(c, "60169") || W113Code(c, "60177") ||
             W113Code(c, "60178") || W113Code(c, "60179") || W113Code(c, "60184") ||
             W113Code(c, "60191"));

        /// <summary>ActivateCardCore 훅 — 미술품/의무/데일리 뷰글/재난/킹핀 장착물 행동.</summary>
        public bool W113CardAction(Card c)
        {
            if (c == null || c.Def == null || GameEnded) return false;
            string code = c.Def.Code;
            switch (code)
            {
                case "60122": case "60123": case "60124": case "60125":
                    return W113ArtHeroAction(c);
                case "60150": return W113ImprisonedAction(c);
                case "60152": return W113DailyBugleEnvAction(c);
                case "60153": case "60154": case "60155": case "60156":
                    return W113DailyBugleSupportAction(c);
                case "60161b": return W113KingsGambitAction(c);
                case "60165": return W113DiscardWithEvent(c, "Thwart", villainAttacks: false);
                case "60168": return W113DiscardWithEvent(c, "Attack", villainAttacks: true);
                case "60169": return W113BlackCatAction(c);
                case "60177": case "60178": case "60179":
                    return W113DisasterAction(c);
                case "60184": return W113WantedAction(c);
                case "60191": return W113DiscardWithEvent(c, "Attack", villainAttacks: null);
                default: return false;
            }
        }

        private bool W113RequireHero(Card c)
        {
            if (Form == Form.Hero) return true;
            Say($"{c.Name}: 히어로 행동이라 히어로 형태에서만 발동할 수 있습니다.");
            Ui.Sound(SoundKind.Deny);
            return false;
        }

        private bool W113ArtHeroAction(Card art)
        {
            if (!W113RequireHero(art)) return true;
            if (art.Host == Identity)
            {
                Say($"{art.Name}: 이미 당신의 히어로에게 장착되어 있습니다.");
                return true;
            }
            string mix = art.Def.Code == "60122" ? "m" :
                         art.Def.Code == "60123" ? "w" :
                         art.Def.Code == "60124" ? "p" : "e";
            bool exhaust = false;
            if (!Identity.Exhausted)
                exhaust = W113Ask(art.Name,
                    "히어로를 소진해 이 미술품을 당신의 히어로에게 장착하겠습니까? 넘어가면 자원을 소비합니다.",
                    art.Def.Code, "히어로를 소진한다");
            if (exhaust) Identity.Exhausted = true;
            else if (!W93SpendMix(mix, art.Name, art.Def.Code)) return true;
            W113AttachArt(art, Identity, art.Name);
            return true;
        }

        private bool W113ImprisonedAction(Card c)
        {
            if (!W113RequireHero(c)) return true;
            // 자원 3개 또는 총 저지력 3 이상 캐릭터 소진
            var ready = W113ControlledCharacters().Where(x => !x.Exhausted).ToList();
            bool exhaustPath = ready.Sum(x => x == Identity ? HeroThw : AllyThw(x)) >= 3 &&
                W113Ask(c.Name, "당신이 조종하는 캐릭터들을 총 저지력 3 이상이 되도록 소진하겠습니까? 넘어가면 자원 3개를 소비합니다.",
                    c.Def.Code, "캐릭터를 소진한다");
            if (exhaustPath)
            {
                int total = 0;
                while (total < 3)
                {
                    var pool = W113ControlledCharacters().Where(x => !x.Exhausted).ToList();
                    if (pool.Count == 0) break;
                    Card pick = pool.Count == 1 ? pool[0]
                        : PickCharacter(c.Name + $" — 소진할 캐릭터 (현재 저지력 합 {total})", pool, true) ?? pool[0];
                    pick.Exhausted = true;
                    total += pick == Identity ? HeroThw : AllyThw(pick);
                    Say($"{c.Name}: {Josa.QEul(pick.Name)} 소진합니다. (저지력 합 {total})");
                }
                if (total < 3)
                {
                    Say($"{c.Name}: 저지력 합이 부족합니다.");
                    return true;
                }
            }
            else if (!W93SpendMix("aaa", c.Name, c.Def.Code)) return true;
            Play.Remove(c);
            ResetCard(c);
            ToEncounterDiscard(c);
            Say($"{c.Name}: 이 카드를 버립니다.");
            Ui.Refresh();
            return true;
        }

        private bool W113DailyBugleEnvAction(Card env)
        {
            if (Form != Form.AlterEgo)
            {
                Say($"{env.Name}: 일상 행동이라 일상 형태에서만 발동할 수 있습니다.");
                Ui.Sound(SoundKind.Deny);
                return true;
            }
            var supports = Play.Where(x => HasTrait(x, "Daily Bugle") && !x.Exhausted).ToList();
            if (supports.Count == 0)
            {
                Say($"{env.Name}: 소진할 수 있는 [[데일리 뷰글]] 서포트가 없습니다.");
                return true;
            }
            Card pick = supports.Count == 1 ? supports[0]
                : PickCharacter(env.Name + " — 소진할 서포트", supports, true) ?? supports[0];
            pick.Exhausted = true;
            pick.Counters++;
            Say($"{env.Name}: {Josa.QEul(pick.Name)} 소진하고 체력 카운터 1개를 놓습니다. (체력 카운터 {pick.Counters}개)");
            Ui.Refresh();
            return true;
        }

        private bool W113DailyBugleSupportAction(Card support)
        {
            if (support.Exhausted || support.Counters <= 0)
            {
                Say($"{support.Name}: 소진 상태이거나 체력 카운터가 없습니다.");
                Ui.Sound(SoundKind.Deny);
                return true;
            }
            // 베티 브랜트(60154)는 부스트 난입 전용 — 클릭으로는 발동하지 않는다.
            if (W113Code(support, "60154"))
            {
                Say($"{support.Name}: 부스트 카드가 뒤집힐 때 난입으로 발동합니다.");
                return true;
            }
            // 구간63 E13 — 로비 로버트슨(60156)은 반응 전용이다.
            if (W113Code(support, "60156"))
            {
                Say($"{support.Name}: 플레이어가 뒷면 조우 카드를 받은 뒤 반응으로 발동합니다.");
                return true;
            }
            support.Exhausted = true;
            switch (support.Def.Code)
            {
                case "60153": // 벤 유릭 — 조우 덱 맨 위 2장 보기, 1장 버리기 가능
                {
                    var top = EncounterDeck.Take(Math.Min(2, EncounterDeck.Count)).ToList();
                    if (top.Count == 0) Say($"{support.Name}: 조우 덱에 카드가 없습니다.");
                    else
                    {
                        Say($"{support.Name}: 조우 덱 맨 위 카드는 {string.Join(", ", top.Select(x => "'" + x.Name + "'"))}입니다.");
                        if (W113Ask(support.Name, "그중 1장을 버리겠습니까?", support.Def.Code, "버린다"))
                        {
                            Card pick = top.Count == 1 ? top[0]
                                : PickCharacter(support.Name + " — 버릴 카드", top, true) ?? top[0];
                            EncounterDeck.Remove(pick);
                            ToEncounterDiscard(pick);
                            Say($"{support.Name}: {Josa.QEul(pick.Name)} 버립니다.");
                        }
                    }
                    break;
                }
                case "60155": // J. 조나 제임슨 — 뒷면 조우 카드 받고 2장 뽑기
                {
                    Card top = TopEncounter();
                    if (top != null)
                    {
                        EncounterDeck.Remove(top);
                        W113GiveFacedown(top, Active, support.Name);
                    }
                    DrawToHand(2);
                    Say($"{support.Name}: 카드 2장을 뽑습니다.");
                    break;
                }
            }
            W113RemoveStamina(support, 1, support.Name);
            Ui.Refresh();
            return true;
        }

        private bool W113KingsGambitAction(Card scheme)
        {
            if (!W113RequireHero(scheme)) return true;
            int need = W113Expert ? 4 : 5;
            // 구간63 P1 — 위협이 부족해도 할 수 있는 만큼 제거하고 나머지를 진행한다
            // (FFG 전문가 답변: 위협 5개 미만이어도 발동 가능).
            int remove = Math.Min(scheme.Threat, need);
            if (remove > 0)
                RemoveThreat(scheme, remove, scheme.Name, ThreatRemovalSource.Encounter);
            foreach (Card c in EncounterDiscard.ToList())
            {
                EncounterDiscard.Remove(c);
                ResetCard(c);
                c.Zone = Zone.EncounterDeck;
                EncounterDeck.Add(c);
            }
            Shuffle(EncounterDeck);
            Card minion = null;
            while (EncounterDeck.Count > 0)
            {
                Card top = TopEncounter();
                EncounterDeck.Remove(top);
                if (top.Def != null && top.Def.Kind == CardType.Minion) { minion = top; break; }
                ToEncounterDiscard(top);
            }
            if (minion != null)
            {
                Say($"{scheme.Name}: 하수인 {Josa.QEul(minion.Name)} 공개합니다.");
                PutMinion(minion, true);
            }
            else Say($"{scheme.Name}: 버릴 하수인이 조우 덱에 없습니다.");
            Ui.Refresh();
            return true;
        }

        /// <summary>손에서 특성 이벤트를 버려 장착물을 버린다(웨슬리/버네사/비행 혈청).</summary>
        private bool W113DiscardWithEvent(Card attachment, string trait, bool? villainAttacks)
        {
            if (!W113RequireHero(attachment)) return true;
            var pool = Hand.Where(c => c.Def != null && c.Def.Kind == CardType.Event &&
                HasTrait(c, trait)).ToList();
            if (pool.Count == 0)
            {
                Say($"{attachment.Name}: 손에 버릴 [[{trait}]] 이벤트가 없습니다.");
                Ui.Sound(SoundKind.Deny);
                return true;
            }
            Card pick = pool.Count == 1 ? pool[0]
                : PickCharacter(attachment.Name + " — 버릴 이벤트", pool, true) ?? pool[0];
            DiscardFromHand(pick, attachment.Name);
            W113DiscardAttachment(attachment, attachment.Name);
            if (villainAttacks == true && !GameEnded)
            {
                Say($"{attachment.Name}: 킹핀이 당신을 공격합니다.");
                VillainAttacks(attachment.Name);
            }
            else if (villainAttacks == false && !GameEnded)
            {
                Say($"{attachment.Name}: 킹핀이 암약합니다.");
                VillainScheming(attachment.Name);
            }
            Ui.Refresh();
            return true;
        }

        private bool W113BlackCatAction(Card cat)
        {
            if (!W113RequireHero(cat)) return true;
            if (!W93SpendMix("m", cat.Name, cat.Def.Code)) return true;
            cat.Threat = Math.Min(4, cat.Threat + 1);
            Say($"{cat.Name}: 여기에 위협 1개를 놓습니다. (위협 {cat.Threat}개)");
            if (cat.Threat >= 4 && Minions.Contains(cat))
            {
                Minions.Remove(cat);
                cat.EngagedWith = null;
                cat.Zone = Zone.Play;
                cat.Owner = Active;
                cat.MaxHp = cat.Def.Hp; // 구간63 E8 — 동료 인쇄 체력 6
                Play.Add(cat);
                Say($"{cat.Name}: 위협이 4개가 되어 동료로 조종합니다. (공격/저지 뒤 결과 피해 2점)");
                OnAllyEnter(cat);
            }
            Ui.Refresh();
            return true;
        }

        private bool W113DisasterAction(Card env)
        {
            if (!W113RequireHero(env)) return true;
            if (env.Counters <= 0)
            {
                Say($"{env.Name}: 시민 카운터가 없습니다.");
                return true;
            }
            string mix = env.Def.Code == "60177" ? "mm" :
                         env.Def.Code == "60178" ? "ee" : "pp";
            var ready = W113ControlledCharacters().Where(x => !x.Exhausted).ToList();
            bool exhaust = ready.Count > 0 &&
                W113Ask(env.Name, "히어로/동료 1명을 소진해 시민 카운터를 제거하겠습니까? 넘어가면 자원을 소비합니다.",
                    env.Def.Code, "소진한다");
            int remove = 1;
            if (exhaust)
            {
                Card pick = ready.Count == 1 ? ready[0]
                    : PickCharacter(env.Name + " — 소진할 캐릭터", ready, true) ?? ready[0];
                pick.Exhausted = true;
                bool bonus = (env.Def.Code == "60177" && HasTrait(pick, "Mystic")) ||
                             (env.Def.Code == "60178" && HasTrait(pick, "Aerial")) ||
                             (env.Def.Code == "60179" && pick.Tough);
                if (bonus) remove = 2;
                Say($"{env.Name}: {Josa.QEul(pick.Name)} 소진합니다.");
            }
            else if (!W93SpendMix(mix, env.Name, env.Def.Code)) return true;
            env.Counters = Math.Max(0, env.Counters - remove);
            Say($"{env.Name}: 시민 카운터 {remove}개를 제거합니다. (시민 카운터 {env.Counters}개)");
            if (env.Counters <= 0)
            {
                foreach (PlayerState p in Players) p.Play.Remove(env);
                ResetCard(env);
                ToEncounterDiscard(env);
                Say($"{env.Name}: 시민 카운터가 모두 제거되어 이 환경을 버립니다.");
            }
            Ui.Refresh();
            return true;
        }

        private bool W113WantedAction(Card c)
        {
            if (!W113RequireHero(c)) return true;
            Card police = null;
            while (EncounterDeck.Count > 0)
            {
                Card top = TopEncounter();
                EncounterDeck.Remove(top);
                if (top.Def != null && top.Def.Kind == CardType.Minion && HasTrait(top, "Police"))
                {
                    police = top;
                    break;
                }
                ToEncounterDiscard(top);
            }
            if (police != null)
            {
                Say($"{c.Name}: [[경찰]] 하수인 {Josa.QEul(police.Name)} 당신과 교전한 상태로 플레이에 놓습니다.");
                PutMinion(police, false);
            }
            else
            {
                Say($"{c.Name}: 버릴 [[경찰]] 하수인이 조우 덱에 없습니다.");
                ResetEncounterDeckIfEmpty();   // 덱을 다 버렸으면 재섞기+가속 토큰
            }
            Play.Remove(c);
            ResetCard(c);
            ToEncounterDiscard(c);
            Say($"{c.Name}: 이 카드를 버립니다.");
            Ui.Refresh();
            return true;
        }

        /// <summary>의무 공개 해결 — 투옥됨/지명 수배는 Active 플레이어 앞에 놓인다.</summary>
        public bool W113ResolveObligation(Card c)
        {
            if (!W113Code(c, "60150") && !W113Code(c, "60184")) return false;
            c.Zone = Zone.Play;
            c.Owner = Active;
            if (!Play.Contains(c)) Play.Add(c);
            Say($"의무 카드 {Josa.QEul(c.Name)} {Active.Label}에게 줍니다. 히어로 행동으로 발동할 수 있습니다.");
            Ui.Refresh();
            return true;
        }

        // ────────────────────────────────────────── 하수인 등장/격파

        public void W113MinionRevealed(Card minion)
        {
            if (minion == null || IsTextBlanked(minion)) return;
            switch (minion.Def.Code)
            {
                case "60126": // 미술품 도둑 — 미술품 찾아 빌런에게, 없으면 아이덴티티에서 옮기기
                {
                    Card art = W113FindEncounter(c => HasTrait(c, "Art") &&
                        c.Def.Kind == CardType.Attachment);
                    if (art != null)
                    {
                        Shuffle(EncounterDeck);
                        W113AttachArt(art, Villain, minion.Name);
                    }
                    else
                    {
                        Card held = W113AllFriendlyCharacters()
                            .SelectMany(ch => W113ArtOn(ch)).FirstOrDefault();
                        if (held != null) W113AttachArt(held, Villain, minion.Name);
                        else Say("미술품 도둑: 옮길 [[미술품]] 장착물이 없습니다.");
                    }
                    break;
                }
                case "60139": // 가게 주인 — 동료로 플레이에, 쇄도 (핸들러가 AllyEnter로도 부른다)
                    W113ShopProprietorRevealed(minion);
                    break;
                case "60145": // 바론 제모 — 위협 없는 동료에게 위협 1, 교전
                {
                    var allies = AllPlay.Where(c => c.Def != null &&
                        c.Def.Kind == CardType.Ally && c.Threat == 0).ToList();
                    if (allies.Count == 0)
                    {
                        Say("바론 제모: 위협이 없는 동료가 없습니다.");
                        break;
                    }
                    Card pick = allies.Count == 1 ? allies[0]
                        : PickCharacter("바론 제모 — 위협을 놓을 동료", allies, true) ?? allies[0];
                    pick.Threat = 1;
                    pick.EngagedWith = W113PlayAreaOwner(pick);
                    Say($"바론 제모: '{pick.Name}'에게 위협 1개를 놓습니다. 그 동료는 [[속은]] 하수인으로 취급합니다.");
                    W113SyncDeceivedAllies();   // Wave 11 중앙 검수 — 즉시 AsMinion 전환
                    break;
                }
                case "60171": // 스팟 — 스팟 카운터 1개로 등장
                    if (minion.Counters <= 0) minion.Counters = 1;
                    break;
                case "60172": // 스틸트맨 — 죽마 카운터 2개로 등장
                    if (minion.Counters <= 0) minion.Counters = 2;
                    break;
                case "60192": // 미스터 피시 — 남은 체력 최소 아이덴티티와 교전
                {
                    PlayerState target = LivingPlayersFromFirst()
                        .OrderBy(p => p.Identity != null ? p.Identity.MaxHp - p.Identity.Damage : 999)
                        .FirstOrDefault();
                    if (target != null)
                    {
                        minion.EngagedWith = target;
                        Say($"미스터 피시: 남은 체력이 가장 적은 {Josa.Wa(target.Label)} 교전합니다.");
                    }
                    break;
                }
                case "60197": // 비틀 — 하수인에게 장착할 수 있는 장착물만 찾아 자기에게 장착
                {
                    // 구간63 E12 — 킹핀 전용(60165 등)·빌런 전용·히어로 전용 장착물은
                    // 후보가 아니다. 장착 부수 효과(강인함·[[비행]]·차량 카운터)도 함께 적용한다.
                    Card att = W113FindEncounter(c => W113CanAttachToMinion(c.Def, minion));
                    if (att != null)
                    {
                        Shuffle(EncounterDeck);
                        Say($"비틀: 장착물 {Josa.QEul(att.Name)} 찾아 자기에게 장착합니다.");
                        W113AttachTo(att, minion, minion.Name);
                        if (W113Code(att, "60195") || W113Code(att, "60196"))
                            AddStatus(minion, Status.Tough, att.Name);
                        else if (W113Code(att, "60191") && !minion.GrantedTraits.Contains("Aerial"))
                            minion.GrantedTraits.Add("Aerial");
                        else if (HasTrait(att, "Vehicle"))
                            att.Counters = 0;
                    }
                    else Say("비틀: 조우 덱과 버린 카드 더미에 하수인에게 장착할 수 있는 장착물이 없습니다.");
                    break;
                }
                case "60200": // 이반 바니오니스 — 가속 토큰 1개
                    minion.Counters++;
                    Say($"이반 바니오니스: 여기에 가속 토큰 1개를 놓습니다. (가속 토큰 {minion.Counters}개)");
                    break;
                case "60202": case "60203": case "60201":
                    break; // 협동은 엔진 키워드 처리
            }
            // 호위 차량 속도 키워드 강인함
            if (W113EscortKeyword(minion, "tough") && !minion.Tough)
                AddStatus(minion, Status.Tough, minion.Name);
            Ui.Refresh();
        }

        public void W113ShopProprietorRevealed(Card ally)
        {
            if (ally == null) return;
            // 구간62 E2 — 이미 플레이 중이면 재진입이다(OnAllyEnter 핸들러가
            // 다시 부른다). 쇄도는 공개될 때 한 번만 얻는다.
            if (AllPlay.Contains(ally)) return;
            Minions.Remove(ally);
            ally.Zone = Zone.Play;
            ally.Owner = Active;
            ally.MaxHp = ally.Def.Hp;
            Play.Add(ally);
            Say($"가게 주인: {Active.Label}의 조종 아래 플레이에 놓입니다.");
            OnAllyEnter(ally);
            if (!GameEnded)
            {
                Say("가게 주인: 쇄도를 얻습니다.");
                Surge("가게 주인");
            }
            Ui.Refresh();
        }

        /// <summary>하수인 격파 핸들러 본체 — 경찰·츄리닝.</summary>
        public void W113MinionDefeated(Card minion)
        {
            if (minion == null || minion.Def == null || IsTextBlanked(minion)) return;
            switch (minion.Def.Code)
            {
                case "60182": // 경찰 — 메인 음모 위협 2
                    Say("경찰: 격파되어 메인 음모에 위협 2개를 놓습니다.");
                    W113PlaceThreatOnMain(2, "경찰");
                    break;
                case "60183": // 부패 경찰 — 격파한 플레이어 뒷면 조우 카드
                {
                    PlayerState credit = CurrentDefeatCredit() ?? LastMinionDefeatCredit ?? Active;
                    Card top = TopEncounter();
                    if (top != null)
                    {
                        EncounterDeck.Remove(top);
                        W113GiveFacedown(top, credit, minion.Name);
                    }
                    break;
                }
                case "60202": // 츄리닝 마피아 — 끼우기, 없으면 격파자 기절+혼란
                case "60203": // 츄리닝 브로 — 끼우기, 없으면 섞기
                {
                    // 강화 봇 구간 C — 다른 격파 반응이 이미 카드를 옮겼으면(뒷면 부스트 등)
                    // 끼우기/섞기를 또 적용해 복제하지 않는다. 마피아 기절·혼란은
                    // 카드 위치와 무관하게 적용된다.
                    Card scheme = SideSchemes.FirstOrDefault(s => W113Code(s, "60204"));
                    if (scheme != null && EncounterDiscard.Contains(minion))
                    {
                        EncounterDiscard.Remove(minion);
                        ResetCard(minion);
                        minion.Zone = Zone.SetAside;
                        minion.Host = scheme;
                        scheme.Attachments.Add(minion);
                        Say($"{minion.Name}: 츄리닝 마피아 부가 음모 아래에 끼웁니다.");
                    }
                    else if (minion.Def.Code == "60202")
                    {
                        Card defeater = W113CurrentAttacker() ?? Identity;
                        if (defeater != null)
                        {
                            Say($"츄리닝 마피아: 끼울 부가 음모가 없어 격파한 캐릭터 {Josa.QEul(defeater.Name)} 기절시키고 혼란시킵니다.");
                            AddStatus(defeater, Status.Stunned, minion.Name);
                            AddStatus(defeater, Status.Confused, minion.Name);
                        }
                    }
                    else if (EncounterDiscard.Contains(minion))
                    {
                        EncounterDiscard.Remove(minion);
                        ResetCard(minion);
                        minion.Zone = Zone.EncounterDeck;
                        EncounterDeck.Add(minion);
                        Shuffle(EncounterDeck);
                        Say("츄리닝 브로: 끼울 부가 음모가 없어 조우 덱에 섞어 넣습니다.");
                    }
                    break;
                }
            }
            Ui.Refresh();
        }

        // ────────────────────────────────────────── 부가 음모 등장/격파

        public void W113SideSchemeRevealed(Card scheme)
        {
            if (scheme == null || IsTextBlanked(scheme)) return;
            switch (scheme.Def.Code)
            {
                case "60157": // 단독 인터뷰 — 각 데일리 뷰글 서포트 소진
                    foreach (Card support in AllPlay.Where(c => HasTrait(c, "Daily Bugle")).ToList())
                    {
                        support.Exhausted = true;
                        Say($"단독 인터뷰: {Josa.QEul(support.Name)} 소진합니다.");
                    }
                    break;
                case "60185": // 경찰 저지선 — 경찰 하수인 찾아 공개
                {
                    Card police = W113FindEncounter(c => c.Def.Kind == CardType.Minion &&
                        HasTrait(c, "Police"));
                    if (police != null)
                    {
                        Shuffle(EncounterDeck);
                        W113RevealFound(police, scheme.Name);
                    }
                    else Say("경찰 저지선: 조우 덱과 버린 카드 더미에 [[경찰]] 하수인이 없습니다.");
                    break;
                }
                case "60204": // 츄리닝 마피아 — 츄리닝 하수인 버려 끼우기
                {
                    Card tucked = null;
                    while (EncounterDeck.Count > 0)
                    {
                        Card top = TopEncounter();
                        EncounterDeck.Remove(top);
                        if (top.Def != null && top.Def.Kind == CardType.Minion &&
                            HasTrait(top, "Tracksuit"))
                        {
                            tucked = top;
                            break;
                        }
                        ToEncounterDiscard(top);
                    }
                    if (tucked != null)
                    {
                        ResetCard(tucked);
                        tucked.Zone = Zone.SetAside;
                        tucked.Host = scheme;
                        scheme.Attachments.Add(tucked);
                        Say($"츄리닝 마피아: [[츄리닝]] 하수인 {Josa.QEul(tucked.Name)} 여기에 끼웁니다.");
                    }
                    else Say("츄리닝 마피아: 버릴 [[츄리닝]] 하수인이 조우 덱에 없습니다.");
                    break;
                }
            }
            Ui.Refresh();
        }

        public void W113SideSchemeDefeated(Card scheme)
        {
            if (scheme == null || scheme.Def == null || IsTextBlanked(scheme)) return;
            PlayerState credit = CurrentDefeatCredit() ?? LastSchemeDefeatCredit ?? Active;
            switch (scheme.Def.Code)
            {
                case "60173": // 킹핀의 영향력 — 네메시스 부가 음모 위협 3 / 찾아 공개
                {
                    Card nemesis = SideSchemes.FirstOrDefault(s => s != scheme &&
                        credit != null && credit.HeroDeck != null &&
                        s.Def.Code == credit.HeroDeck.NemesisScheme);
                    if (nemesis != null)
                    {
                        Say($"킹핀의 영향력: {credit.Label}의 네메시스 부가 음모에 위협 3개를 놓습니다.");
                        PlaceThreat(nemesis, 3, scheme.Name);
                    }
                    else
                    {
                        Card found = W113NemesisSetAside(credit).FirstOrDefault(c =>
                            c.Def.Kind == CardType.SideScheme);
                        if (found != null)
                        {
                            SetAside.Remove(found);
                            Say($"킹핀의 영향력: 네메시스 부가 음모 {Josa.QEul(found.Name)} 찾아 공개합니다.");
                            using (As(credit)) PutSideScheme(found, scheme.Name, true);
                            // 구간63 P2 — 찾아 공개한 뒤에도 위협 3개를 놓는다.
                            if (SideSchemes.Contains(found))
                            {
                                Say($"킹핀의 영향력: {credit.Label}의 네메시스 부가 음모에 위협 3개를 놓습니다.");
                                PlaceThreat(found, 3, scheme.Name);
                            }
                        }
                        else Say("킹핀의 영향력: 찾을 네메시스 부가 음모가 없습니다.");
                    }
                    break;
                }
                case "60204": // 츄리닝 마피아 격파 — 끼운 카드 버리기
                    foreach (Card tucked in scheme.Attachments.ToList())
                    {
                        scheme.Attachments.Remove(tucked);
                        tucked.Host = null;
                        ResetCard(tucked);
                        ToEncounterDiscard(tucked);
                    }
                    break;
            }
            Ui.Refresh();
        }

        /// <summary>붕괴하는 다리(60180) — 위협 제거 뒤 위협 1개(중앙 훅 RemoveThreat 뒤).</summary>
        public void W113AfterThreatRemoved(Card scheme, int removed)
        {
            if (!W113Code(scheme, "60180") || removed <= 0 || GameEnded) return;
            if (IsTextBlanked(scheme) || !SideSchemes.Contains(scheme)) return;
            Say("붕괴하는 다리: 위협이 제거되어 여기에 위협 1개를 놓습니다.");
            PlaceThreat(scheme, 1, "붕괴하는 다리");
        }

        /// <summary>암살 명단(60199) — 빌런 단계 시작 뒤 선 플레이어 간접 피해 3.</summary>
        public void W113HitListVillainPhase()
        {
            Card scheme = SideSchemes.FirstOrDefault(s => W113Code(s, "60199") && !IsTextBlanked(s));
            if (scheme == null || GameEnded) return;
            PlayerState first = Players[Math.Max(0, Math.Min(Players.Count - 1, FirstPlayerIndex))];
            int alliesBefore = first.Play.Count(c => c.Def != null && c.Def.Kind == CardType.Ally);
            Say("암살 명단: 선 플레이어에게 간접 피해 3점을 줍니다.");
            using (As(first)) AssignDamage(3, "암살 명단");
            int alliesAfter = first.Play.Count(c => c.Def != null && c.Def.Kind == CardType.Ally);
            int defeated = Math.Max(0, alliesBefore - alliesAfter);
            if (defeated > 0 && SideSchemes.Contains(scheme))
            {
                int remove = defeated * PlayerCount;
                Say($"암살 명단: 격파된 동료 {defeated}명만큼 위협 {remove}개를 제거합니다.");
                RemoveThreat(scheme, remove, "암살 명단", ThreatRemovalSource.Encounter);
            }
            Ui.Refresh();
        }

        // ────────────────────────────────────────── 메인 음모 공개

        public void W113MainSchemeRevealed(Card scheme)
        {
            if (scheme == null || IsTextBlanked(scheme)) return;
            if (W113Code(scheme, "60161b"))
            {
                if (W113EnvInPlay("60163a") == null && W113EnvInPlay("60163b") == null)
                    W113PutEnvironment(NewCard("60163a"), scheme.Name);
            }
            else if (W113Code(scheme, "60162a"))
            {
                // 각 플레이어 네메시스 하수인 / 부하 하수인, 전문가 조직 범죄
                foreach (PlayerState p in LivingPlayersFromFirst())
                {
                    Card nemesis = W113NemesisSetAside(p).FirstOrDefault(c =>
                        c.Def.Kind == CardType.Minion);
                    if (nemesis != null && !W113TitleInPlay(nemesis.Def.En))
                    {
                        SetAside.Remove(nemesis);
                        Say($"최종 국면: {p.Label}의 네메시스 하수인 {Josa.QEul(nemesis.Name)} 찾아 공개합니다.");
                        using (As(p)) PutMinion(nemesis, true);
                    }
                    else
                    {
                        Card underling = W113FindEncounter(c => c.Def.Kind == CardType.Minion &&
                            HasTrait(c, "Underling"));
                        if (underling != null)
                        {
                            Shuffle(EncounterDeck);
                            Say($"최종 국면: {Josa.Iga(p.Label)} [[부하]] 하수인 {Josa.QEul(underling.Name)} 찾아 공개합니다.");
                            using (As(p)) PutMinion(underling, true);
                        }
                    }
                }
                if (W113Expert)
                {
                    Card crime = W113FindEncounter(c => W113Code(c, "60174"));
                    if (crime != null)
                    {
                        Shuffle(EncounterDeck);
                        W113RevealFound(crime, scheme.Name);
                    }
                }
            }
            Ui.Refresh();
        }

        // ────────────────────────────────────────── 배반

        public void W113Treachery(Card treachery)
        {
            if (treachery == null || treachery.Def == null) return;
            bool hero = Form == Form.Hero;
            switch (treachery.Def.Code)
            {
                case "60127": // 줄다리기
                {
                    Card villainArt = Villain != null ? W113ArtOn(Villain).FirstOrDefault() : null;
                    bool paid = villainArt != null &&
                        W113Ask(treachery.Name,
                            "[physical] [physical] [physical] 자원을 소비해 빌런의 미술품 1장을 당신의 아이덴티티에게 옮기겠습니까?",
                            treachery.Def.Code, "소비한다") &&
                        W93SpendMix("ppp", treachery.Name, treachery.Def.Code);
                    if (paid)
                    {
                        var pool = W113ArtOn(Villain);
                        Card pick = pool.Count == 1 ? pool[0]
                            : PickCharacter("줄다리기 — 옮길 미술품", pool, true) ?? pool[0];
                        W113AttachArt(pick, Identity, treachery.Name);
                    }
                    else
                    {
                        Card held = W113AllFriendlyCharacters()
                            .SelectMany(ch => W113ArtOn(ch)).FirstOrDefault();
                        if (held != null && Villain != null)
                            W113AttachArt(held, Villain, treachery.Name);
                        Say("줄다리기: 쇄도를 얻습니다.");
                        Surge(treachery.Name);
                    }
                    break;
                }
                case "60132": // 불타는 바퀴 — 속도 카운터마다 자원/위협
                {
                    int speed = MainScheme != null ? MainScheme.Counters : 0;
                    for (int i = 0; i < speed && !GameEnded; i++)
                    {
                        bool spend = W113Ask(treachery.Name,
                            $"아무 종류의 자원 1개를 소비하겠습니까? 넘어가면 메인 음모에 위협 1개를 놓습니다. ({i + 1}/{speed})",
                            treachery.Def.Code, "자원을 소비한다") &&
                            W93SpendMix("a", treachery.Name, treachery.Def.Code);   // 구간62 E7 — 종류 무관 자원 1개(만능 전용 아님)
                        // 구간62 E13 — 배반을 공개한 플레이어의 메인 음모에 놓는다.
                        if (!spend) PlaceThreat(W113MainSchemeFor(Active), 1, treachery.Name);
                    }
                    break;
                }
                case "60133": // 보행자들 — 속도 카운터마다 소진/간접 피해
                {
                    int speed = MainScheme != null ? MainScheme.Counters : 0;
                    for (int i = 0; i < speed && !GameEnded; i++)
                    {
                        var ready = W113ControlledCharacters().Where(x => !x.Exhausted).ToList();
                        bool exhaust = ready.Count > 0 &&
                            W113Ask(treachery.Name,
                                $"당신이 조종하는 캐릭터 1명을 소진하겠습니까? 넘어가면 간접 피해 1점을 받습니다. ({i + 1}/{speed})",
                                treachery.Def.Code, "소진한다");
                        if (exhaust)
                        {
                            Card pick = ready.Count == 1 ? ready[0]
                                : PickCharacter(treachery.Name + " — 소진할 캐릭터", ready, true) ?? ready[0];
                            pick.Exhausted = true;
                            Say($"{treachery.Name}: {Josa.QEul(pick.Name)} 소진합니다.");
                        }
                        else AssignDamage(1, treachery.Name);
                    }
                    break;
                }
                case "60141": // 재판지 변경 — 메인 음모 교체
                    W113ChangeOfVenue(Active, treachery.Name);
                    break;
                case "60158": // 속보 — 서포트 소진+체력 제거 / 위협 2
                {
                    var supports = AllPlay.Where(c => HasTrait(c, "Daily Bugle")).ToList();
                    bool exhaust = supports.Count > 0 &&
                        W113Ask(treachery.Name,
                            "데일리 뷰글 서포트 1장을 소진하고 체력 카운터 1개를 제거하겠습니까? 넘어가면 메인 음모에 위협 2개를 놓습니다.",
                            treachery.Def.Code, "서포트를 소진한다");
                    if (exhaust)
                    {
                        Card pick = supports.Count == 1 ? supports[0]
                            : PickCharacter(treachery.Name + " — 소진할 서포트", supports, true) ?? supports[0];
                        pick.Exhausted = true;
                        W113RemoveStamina(pick, 1, treachery.Name);
                    }
                    else PlaceThreat(MainScheme, 2, treachery.Name);
                    break;
                }
                case "60175": // 온갖 술수 — 네메시스 세트 무작위 공개
                {
                    var nemesisSet = W113NemesisSetAside(Active);
                    if (nemesisSet.Count == 0)
                    {
                        Say("온갖 술수: 따로 빼 둔 네메시스 세트에서 공개할 카드가 없어 쇄도를 얻습니다.");
                        Surge(treachery.Name);
                    }
                    else
                    {
                        Card pick = nemesisSet[Rng.Next(nemesisSet.Count)];
                        SetAside.Remove(pick);
                        Say($"온갖 술수: 네메시스 세트에서 {Josa.QEul(pick.Name)} 공개합니다.");
                        pick.Zone = Zone.EncounterDeck;
                        EncounterDeck.Insert(0, pick);
                        RevealEncounterCard(treachery.Name, Active);
                    }
                    break;
                }
                case "60176": // 집요한 증오 — 네메시스 하수인 활성화/공개/부하
                {
                    Card nemesis = Minions.FirstOrDefault(m => m.Def != null &&
                        Active.HeroDeck != null && m.Def.Code == Active.HeroDeck.NemesisMinion);
                    if (nemesis != null)
                    {
                        Say($"집요한 증오: 네메시스 하수인 {Josa.QIga(nemesis.Name)} 당신을 상대로 활성화합니다.");
                        MinionActivation(nemesis);
                    }
                    else
                    {
                        Card found = W113NemesisSetAside(Active).FirstOrDefault(c =>
                            c.Def.Kind == CardType.Minion);
                        if (found != null)
                        {
                            SetAside.Remove(found);
                            Say($"집요한 증오: 네메시스 하수인 {Josa.QEul(found.Name)} 찾아 공개합니다.");
                            PutMinion(found, true);
                        }
                        else
                        {
                            Card underling = W113FindEncounter(c => c.Def.Kind == CardType.Minion &&
                                HasTrait(c, "Underling"));
                            if (underling != null)
                            {
                                Shuffle(EncounterDeck);
                                Say($"집요한 증오: [[부하]] 하수인 {Josa.QEul(underling.Name)} 찾아 공개합니다.");
                                PutMinion(underling, true);
                            }
                            else Say("집요한 증오: 찾을 하수인이 없습니다.");
                        }
                    }
                    break;
                }
                case "60181": // 위험에 처한 행인들 — 재난 시민 카운터/환경 공개
                {
                    var disasters = AllPlay.Where(c => HasTrait(c, "Disaster")).ToList();
                    if (disasters.Count > 0)
                    {
                        Card pick = disasters.Count == 1 ? disasters[0]
                            : PickCharacter(treachery.Name + " — 시민 카운터를 놓을 재난", disasters, true) ?? disasters[0];
                        pick.Counters++;
                        Say($"{treachery.Name}: '{pick.Name}'에 시민 카운터 1개를 놓습니다. (시민 카운터 {pick.Counters}개)");
                    }
                    else
                    {
                        Card env = W113FindEncounter(c => HasTrait(c, "Disaster"));
                        if (env != null)
                        {
                            Shuffle(EncounterDeck);
                            W113RevealFound(env, treachery.Name);
                        }
                        else Say("위험에 처한 행인들: 찾을 [[재난]] 환경이 없습니다.");
                    }
                    break;
                }
                case "60190": // 차량 강탈 — 차량 장착물 버려 공개 / 자원 3개로 아이덴티티 장착
                {
                    Card vehicle = null;
                    while (EncounterDeck.Count > 0)
                    {
                        Card top = TopEncounter();
                        EncounterDeck.Remove(top);
                        if (top.Def != null && top.Def.Kind == CardType.Attachment &&
                            HasTrait(top, "Vehicle"))
                        {
                            vehicle = top;
                            break;
                        }
                        ToEncounterDiscard(top);
                    }
                    if (vehicle == null)
                    {
                        Say("차량 강탈: 버릴 [[차량]] 장착물이 조우 덱에 없습니다.");
                        break;
                    }
                    bool identityHasVehicle = Identity != null &&
                        Identity.Attachments.Any(a => HasTrait(a, "Vehicle"));
                    bool pay = !identityHasVehicle &&
                        W113Ask(treachery.Name,
                            $"같은 종류의 자원 3개를 소비해 {Josa.QEul(vehicle.Name)} 당신의 아이덴티티에게 장착하겠습니까? 넘어가면 공개합니다.",
                            treachery.Def.Code, "소비한다") &&
                        W113SpendSameType3(treachery.Name, treachery.Def.Code);
                    if (pay) W113AttachTo(vehicle, Identity, treachery.Name);
                    else
                    {
                        Say($"차량 강탈: {Josa.QEul(vehicle.Name)} 공개합니다.");
                        vehicle.Zone = Zone.EncounterDeck;
                        EncounterDeck.Insert(0, vehicle);
                        RevealEncounterCard(treachery.Name, Active);
                    }
                    break;
                }
                case "60194": // 급강하 — 형태별 빌런+하수인 활성화, 비행 +2
                {
                    W113ActivationAtkBonus = 0;
                    W113ActivationSchBonus = 0;
                    if (!hero)
                    {
                        Say("급강하: 빌런과 당신과 교전 중인 각 하수인이 암약합니다. [[비행]] 적은 암약력 +2를 얻습니다.");
                        W113ActivationSchBonus = 2;
                        VillainScheming(treachery.Name);
                        foreach (Card m in Minions.Where(x => x.EngagedWith == Active).ToList())
                        {
                            if (GameEnded || !Minions.Contains(m)) continue;
                            MinionActivation(m);
                        }
                    }
                    else
                    {
                        Say("급강하: 빌런과 당신과 교전 중인 각 하수인이 당신을 공격합니다. [[비행]] 적은 공격력 +2를 얻습니다.");
                        W113ActivationAtkBonus = 2;
                        VillainAttacks(treachery.Name);
                        foreach (Card m in Minions.Where(x => x.EngagedWith == Active).ToList())
                        {
                            if (GameEnded || !Minions.Contains(m)) continue;
                            MinionActivation(m);
                        }
                    }
                    W113ActivationAtkBonus = 0;
                    W113ActivationSchBonus = 0;
                    break;
                }
            }
            Ui.Refresh();
        }

        public void W113ChangeOfVenue(PlayerState p, string source)
        {
            if (W113SetAsideSchemes.Count == 0)
            {
                Say($"{source}: 따로 빼 둔 메인 음모가 없습니다.");
                return;
            }
            Card current = W113MainSchemeFor(p);
            int threat = current != null ? current.Threat : 0;
            Card next = W113SetAsideSchemes[Rng.Next(W113SetAsideSchemes.Count)];
            W113SetAsideSchemes.Remove(next);
            if (current != null)
            {
                // 구간62 P7 — FAQ: 교체되는 이전 메인 음모의 장착물은 전부 버린다
                // (감시 아래 등도 새 음모로 옮겨가지 않는다).
                foreach (Card att in current.Attachments.ToList())
                {
                    current.Attachments.Remove(att);
                    att.Host = null;
                    Say($"{source}: 이전 메인 음모의 장착물 {Josa.QEul(att.Name)} 버립니다.");
                    if (att.Def != null && att.Def.Faction == Faction.Encounter &&
                        !IsCampaignAllyCard(att.Def))
                        ToEncounterDiscard(att);
                    else
                        DiscardFromPlay(att, source);
                }
                current.Threat = 0;
                current.Zone = Zone.SetAside;
                W113SetAsideSchemes.Add(current);
                int idx = W113ProtectionSchemes.IndexOf(current);
                if (idx >= 0) W113ProtectionSchemes[idx] = next;
                if (MainScheme == current) MainScheme = next;
            }
            next.Zone = Zone.Play;
            next.Owner = p;
            next.Threat = threat;
            Say($"{source}: 메인 음모를 '{next.Name}'으로 바꿉니다. (위협 {threat}개 유지)");
            W113SyncProtectionThreat();
            Ui.Refresh();
        }

        /// <summary>같은 종류의 자원 3개 소비(차량 강탈).</summary>
        public bool W113SpendSameType3(string title, string previewCode)
        {
            var p = new ChoicePrompt
            {
                Title = title, Message = "같은 종류의 자원 3개를 소비하세요. 종류를 고르세요.",
                PreviewCode = previewCode, CancelLabel = "취소", PlayerIndex = ActiveIndex,
            };
            p.Add("[energy] 에너지 3개");
            p.Add("[mental] 정신 3개");
            p.Add("[physical] 육체 3개");
            int pick = Choose(p);
            if (pick < 0 || pick > 2) return false;
            string mix = pick == 0 ? "eee" : pick == 1 ? "mmm" : "ppp";
            return W93SpendMix(mix, title, previewCode);
        }

        // ────────────────────────────────────────── 적 활성화 훅

        /// <summary>경찰(60182) 암약 대체 — 빌런을 공격한다. true면 암약 취소.</summary>
        public bool W113TryCopSchemeRedirect(Card enemy)
        {
            if (!W113Code(enemy, "60182") || IsTextBlanked(enemy) || Villain == null)
                return false;
            Say("경찰: 암약하는 대신 빌런을 공격합니다.");
            DealDamage(Villain, enemy.Def.Atk, false, "경찰");
            return true;
        }

        /// <summary>
        /// 적 공격 개시 — 공격력 보정을 돌려준다.
        /// 다이아몬드백 피해 1 · 프록시마 선택 · 킹핀 추가 부스트/압살 ·
        /// 아울/미스터 피시 관통·원거리 · 라이노 압살 · 보데가 전투 반응은 공격 뒤.
        /// </summary>
        public int W113BeforeEnemyAttack(Card attacker)
        {
            W113ClearActivationFlags();
            if (attacker == null || GameEnded) return 0;
            int bonus = W113AttackBonus(attacker);
            if (W113ActivationAtkBonus > 0 && HasTrait(attacker, "Aerial"))
                bonus += W113ActivationAtkBonus;
            if (IsTextBlanked(attacker)) return bonus;
            switch (attacker.Def.Code)
            {
                case "60170": // 다이아몬드백 — 당신 피해 1
                    Say("다이아몬드백: 공격할 때 피해 1점을 받습니다.");
                    DealDamage(Identity, 1, false, "다이아몬드백");
                    break;
                case "60148": // 프록시마 미드나이트 — 위협 1 또는 공격력 +2
                {
                    bool threat = W113Ask("프록시마 미드나이트",
                        "메인 음모에 위협 1개를 놓겠습니까? 넘어가면 프록시마 미드나이트가 이번 공격의 공격력 +2를 얻습니다.",
                        "60148", "위협을 놓는다");
                    if (threat) W113PlaceThreatOnMain(1, "프록시마 미드나이트", Active);
                    else
                    {
                        bonus += 2;
                        Say("프록시마 미드나이트: 이번 공격의 공격력 +2를 얻습니다.");
                    }
                    break;
                }
                case "60149": // 라이노 — 압살
                    W113ActivationOverkill = true;
                    break;
                case "60192": // 미스터 피시 — 관통+원거리
                    W113ActivationPiercing = true;
                    W113ActivationRanged = true;
                    break;
                case "60193": // 아울 — 관통
                    W113ActivationPiercing = true;
                    break;
                case "60144": // 업소빙 맨 — 강제 난입: 덱 맨 위를 끼우고 자원 종류마다 공격력 +1
                {
                    if (Deck.Count == 0 && Discard.Count > 0)
                    {
                        foreach (Card c in Discard) { ResetCard(c); Deck.Add(c); c.Zone = Zone.Deck; }
                        Discard.Clear();
                        Shuffle(Deck);
                        Say("덱이 비어 버린 카드 더미를 섞어 다시 만듭니다. (뒷면 조우 카드 1장)");
                        Wave3GiveFacedownEncounter(Active, "덱 재순환");
                    }
                    if (Deck.Count > 0)
                    {
                        Card tucked = Deck[0];
                        Deck.RemoveAt(0);
                        tucked.Host = attacker;
                        tucked.Zone = Zone.Play;
                        attacker.Attachments.Add(tucked);
                        var kinds = new HashSet<string>();
                        foreach (Card t in attacker.Attachments)
                            if (t.Def != null && t.Def.Faction != Faction.Encounter && t.Def.Res != null)
                                foreach (string r in t.Def.Res) kinds.Add(r);
                        bonus += kinds.Count;
                        Say($"업소빙 맨: 덱 맨 위 카드 {Josa.QEul(tucked.Name)} 아래에 끼웁니다. 끼워진 카드의 서로 다른 자원 종류 {kinds.Count}가지라 이번 공격의 공격력 +{kinds.Count}를 얻습니다.");
                    }
                    break;
                }
                case "60159a": case "60160a": // 킹핀 1면 — 공격 대신 암약(중앙 훅에서 대체)
                    break;
                case "60159b": case "60160b": // 킹핀 2면 — 하수인과 교전 안 했으면 추가 부스트(+압살)
                    if (!Minions.Any(m => m.EngagedWith == Active))
                    {
                        VillainExtraBoostCards += 1;
                        Say("킹핀: 하수인과 교전 중이 아니라 부스트 카드 1장을 추가로 받습니다.");
                        if (attacker.Def.Code == "60160b") W113ActivationOverkill = true;
                    }
                    break;
            }
            // 선두 — 빌런 공격 원거리
            if (attacker == Villain && Villain.Attachments.Any(a => W113Code(a, "60129a")))
                W113ActivationRanged = true;
            return bonus;
        }

        /// <summary>적 암약 개시 — 암약력 보정을 돌려준다.</summary>
        public int W113BeforeEnemySchemes(Card enemy)
        {
            int bonus = W113SchemeBonus(enemy);
            if (W113ActivationSchBonus > 0 && enemy != null && HasTrait(enemy, "Aerial"))
                bonus += W113ActivationSchBonus;
            if (enemy != null && enemy == Villain &&
                (W113Code(enemy, "60159b") || W113Code(enemy, "60160b")) &&
                !Minions.Any(m => m.EngagedWith == Active))
            {
                VillainExtraBoostCards += 1;
                Say("킹핀: 하수인과 교전 중이 아니라 부스트 카드 1장을 추가로 받습니다.");
            }
            return bonus;
        }

        public bool W113AttackPiercing(Card attacker) =>
            attacker != null && W113ActivationPiercing;
        public bool W113AttackRanged(Card attacker) =>
            attacker != null && W113ActivationRanged;
        public bool W113AttackOverkill(Card attacker) =>
            attacker != null && W113ActivationOverkill;

        /// <summary>적 공격 종료 뒤 — 맨불/드랭/미스테리오/킹핀 지팡이/대리석/보데가.</summary>
        public void W113AfterEnemyAttack(Card attacker)
        {
            if (attacker == null) { W113ClearActivationBonuses(); return; }
            if (!GameEnded && !IsTextBlanked(attacker))
            {
                switch (attacker.Def.Code)
                {
                    case "60140": // 맨불 — 초과 피해만큼 위협(구간62 E12: 적 공격 프레임에서 기록)
                        if (W113AttackExcessAttacker == attacker && W113AttackExcessThisAttack > 0)
                        {
                            Say($"맨불: 초과 피해 {W113AttackExcessThisAttack}점만큼 메인 음모에 위협을 놓습니다.");
                            W113PlaceThreatOnMain(W113AttackExcessThisAttack, "맨불",
                                W113PlayAreaOwner(attacker) ?? Active);
                        }
                        break;
                    case "60146": // 드랭 — 탄막 카운터 + 간접 피해
                        attacker.Counters++;
                        Say($"드랭: 탄막 카운터 1개를 놓습니다. 탄막 카운터 {attacker.Counters}개만큼 간접 피해를 받습니다.");
                        AssignDamage(attacker.Counters, "드랭");
                        break;
                    case "60147": // 미스테리오 — 부스트 배반 뒷면 지급(근사: 부스트 카드 목록에서)
                        W113DealBoostCardsOfKind(attacker, CardType.Treachery, "미스테리오");
                        break;
                }
                // 킹핀의 지팡이 — 공격해 히어로에게 피해 준 뒤 기절, 기절하면 버리기
                if (attacker == Villain && W113IsKingpin(attacker))
                {
                    Card cane = attacker.Attachments.FirstOrDefault(a => W113Code(a, "60166"));
                    // 웨이브11 검수 — 공격으로 실제 피해를 받은 히어로만 기절시킨다(교차 방어 포함).
                    Card hurtHero = LastAttackDamagedCharacters.FirstOrDefault(c =>
                        Players.Any(p => p != null && p.Identity == c));
                    // 구간63 E6 — LastAttackFromVillain은 부스트 뽑기 시작에서 꺼져
                    // 항상 거짓이었다. 공격자가 킹핀 빌런임이 이미 확인됐으므로
                    // 실제 피해 기록만으로 판정한다.
                    if (cane != null && hurtHero != null)
                    {
                        bool wasStunned = hurtHero.Stunned;
                        AddStatus(hurtHero, Status.Stunned, cane.Name);
                        if (!wasStunned && hurtHero.Stunned)
                            W113DiscardAttachment(cane, cane.Name);
                    }
                }
                // 대리석처럼 단단한 — 공격 뒤 공격받은 캐릭터 기절 + 버리기
                Card marble = attacker.Attachments.FirstOrDefault(a => W113Code(a, "60196"));
                // 웨이브11 검수 — 방어자가 없어 아이덴티티가 공격받은 경우도 기절·버리기가 일어난다.
                Card marbleTarget = LastDefendingCharacter ?? Identity;
                if (marble != null && marbleTarget != null)
                {
                    AddStatus(marbleTarget, Status.Stunned, marble.Name);
                    W113DiscardAttachment(marble, marble.Name);
                }
                // 보데가에서의 전투 — 공격받은 캐릭터의 플레이 영역
                W113BodegaAfterAttack(attacker);
            }
            // 구간62 E12 — 초과 피해 기록은 ★부스트(60140) 해결까지 남긴다.
            // 다음 적 공격/부스트 뽑기 시작(W113BeginAttackExcessRecord)에서 비운다.
            W113ClearActivationFlags();
            Ui.Refresh();
        }

        private void W113BodegaAfterAttack(Card attacker)
        {
            if (!IsW113ProtectionScenario || GameEnded) return;
            Card target = LastDefendingCharacter ?? Identity;
            PlayerState owner = W113PlayAreaOwner(target);
            Card scheme = owner != null ? W113MainSchemeFor(owner) : null;
            if (scheme == null || !W113Code(scheme, "60134b") || IsTextBlanked(scheme)) return;
            if (!W113Expert && W113BodegaUsedThisPhase.Contains(scheme)) return;
            W113BodegaUsedThisPhase.Add(scheme);
            Say($"보데가에서의 전투: 공격자 '{attacker.Name}'에게 피해 1점을 주고 위협 1개를 놓습니다.");
            DealDamage(attacker, 1, false, "보데가에서의 전투");
            PlaceThreat(scheme, 1, "보데가에서의 전투");
            W113SyncProtectionThreat();
        }

        /// <summary>적 암약 종료 뒤 — 마스터 키/이반/클라운/얼음처럼 차가운.</summary>
        public void W113AfterEnemySchemes(Card enemy)
        {
            if (enemy == null || GameEnded) { W113ClearActivationBonuses(); return; }
            if (!IsTextBlanked(enemy))
            {
                switch (enemy.Def.Code)
                {
                    case "60200": // 이반 — 가속 토큰
                        enemy.Counters++;
                        Say($"이반 바니오니스: 가속 토큰 1개를 놓습니다. (가속 토큰 {enemy.Counters}개)");
                        break;
                    case "60201": // 더 클라운 — 뒷면 부스트
                        W113GiveFacedownBoost(enemy, enemy.Name);
                        break;
                }
                // 마스터 키 — 빌런 암약 부스트 하수인 뒷면 지급
                if (enemy == Villain && Villain.Attachments.Any(a => W113Code(a, "60143")))
                    W113DealBoostCardsOfKind(enemy, CardType.Minion, "마스터 키");
                // 얼음처럼 차가운 — 암약 뒤 선 플레이어 혼란 + 버리기
                Card cold = enemy.Attachments.FirstOrDefault(a => W113Code(a, "60195"));
                if (cold != null)
                {
                    PlayerState first = Players[Math.Max(0, Math.Min(Players.Count - 1, FirstPlayerIndex))];
                    if (first.Identity != null) AddStatus(first.Identity, Status.Confused, cold.Name);
                    W113DiscardAttachment(cold, cold.Name);
                }
            }
            W113ClearActivationFlags();
            Ui.Refresh();
        }

        /// <summary>이번 활성화 부스트 카드 중 종류가 맞는 카드를 뒷면 조우 카드로 나눠준다.</summary>
        public void W113DealBoostCardsOfKind(Card enemy, CardType kind, string source)
        {
            var matches = BoostCards.Where(c => c != null && c.Def != null &&
                c.Def.Kind == kind).ToList();
            foreach (Card c in matches)
            {
                BoostCards.Remove(c);
                Say($"{source}: 부스트 카드 {Josa.QEul(c.Name)} 뒷면 조우 카드로 나눠줍니다.");
                W113GiveFacedown(c, Active, source);
            }
            if (matches.Count == 0)
                Say($"{source}: 해당 종류의 부스트 카드가 없습니다.");
        }

        // ────────────────────────────────────────── ★부스트

        public void W113Boost(Card boost, bool attackDealtDamage)
        {
            if (boost == null || boost.Def == null) return;
            switch (boost.Def.Code)
            {
                case "60126": // 미술품 도둑 — 아이덴티티 미술품 빌런에게
                {
                    Card held = W113AllFriendlyCharacters()
                        .SelectMany(ch => W113ArtOn(ch)).FirstOrDefault();
                    if (held != null && Villain != null)
                        W113AttachArt(held, Villain, boost.Name);
                    else Say("미술품 도둑(부스트): 옮길 [[미술품]] 장착물이 없습니다.");
                    break;
                }
                case "60140": // 맨불 — 공격이면 초과 피해 위협(구간62 E12)
                    // 부스트 해결은 공격 피해 뒤라 기록된 초과 피해를 여기서 쓴다.
                    // 암약 활성화(LastBoostKind != Attack)면 발동하지 않는다.
                    if (LastBoostKind == BoostKind.Attack &&
                        W113AttackExcessThisAttack > 0 &&
                        (BoostActivatingEnemy == null ||
                         W113AttackExcessAttacker == BoostActivatingEnemy))
                    {
                        Say($"맨불(부스트): 초과 피해 {W113AttackExcessThisAttack}점만큼 메인 음모에 위협을 놓습니다.");
                        PlayerState owner = BoostActivatingEnemy != null
                            ? W113PlayAreaOwner(BoostActivatingEnemy) : null;
                        W113PlaceThreatOnMain(W113AttackExcessThisAttack, "맨불(부스트)",
                            owner ?? Active);
                    }
                    else Say("맨불(부스트): 이 활성화가 공격이 아니거나 초과 피해가 없습니다.");
                    break;
                case "60141": // 재판지 변경 — 공개될 때 해결
                    W113ChangeOfVenue(Active, boost.Name);
                    break;
                case "60149": // 라이노 — 활성화하는 적 강인함
                {
                    Card enemy = BoostActivatingEnemy ?? Villain;
                    if (enemy != null) AddStatus(enemy, Status.Tough, boost.Name);
                    break;
                }
                case "60150": // 투옥됨 — 이 카드 공개
                    Say("투옥됨(부스트): 이 카드를 공개합니다.");
                    W113RevealFound(boost, boost.Name);
                    break;
                case "60158": // 속보 — 데일리 뷰글 서포트 소진
                {
                    var supports = AllPlay.Where(c => HasTrait(c, "Daily Bugle")).ToList();
                    if (supports.Count > 0)
                    {
                        Card pick = supports.Count == 1 ? supports[0]
                            : PickCharacter(boost.Name + " — 소진할 서포트", supports, true) ?? supports[0];
                        pick.Exhausted = true;
                        Say($"속보(부스트): {Josa.QEul(pick.Name)} 소진합니다.");
                    }
                    break;
                }
                case "60165": // 제임스 웨슬리 — 킹핀에게 장착
                    W113AttachTo(boost, Villain, boost.Name);
                    break;
                case "60166": // 킹핀의 지팡이 — 기절, 이미 기절이면 피해 1
                    if (!Identity.Stunned && !Identity.PendingStun)
                        AddStatus(Identity, Status.Stunned, boost.Name);
                    else DealDamage(Identity, 1, false, boost.Name);
                    break;
                case "60168": // 버네사 피스크 — 혼란, 이미 혼란이면 위협 1
                    if (!Identity.Confused && !Identity.PendingConfuse)
                        AddStatus(Identity, Status.Confused, boost.Name);
                    else W113PlaceThreatOnMain(1, boost.Name, Active);
                    break;
                case "60170": // 다이아몬드백 — 피해 1
                    DealDamage(Identity, 1, false, boost.Name);
                    break;
                case "60175": // 온갖 술수 — 네메시스 무작위 추가 부스트
                {
                    var nemesisSet = W113NemesisSetAside(Active);
                    if (nemesisSet.Count > 0)
                    {
                        Card enemy = BoostActivatingEnemy ?? Villain;
                        // Wave 11 중앙 검수 — 대중의 지지(60163b) 대체 시 네메시스 카드는 주어지지 않는다.
                        if (enemy == null || !W113TryPublicSupportReplace(enemy))
                        {
                            Card pick = nemesisSet[Rng.Next(nemesisSet.Count)];
                            SetAside.Remove(pick);
                            pick.FaceDown = true;
                            pick.Zone = Zone.SetAside;
                            if (enemy != null)
                            {
                                enemy.FacedownBoosts.Add(pick);
                                Say($"온갖 술수(부스트): '{enemy.Name}'에게 네메시스 세트 카드 1장을 추가 부스트 카드로 줍니다.");
                            }
                        }
                    }
                    else Say("온갖 술수(부스트): 따로 빼 둔 네메시스 세트에 카드가 없습니다.");
                    break;
                }
                case "60176": // 집요한 증오 — 공격이면 압살
                    W113ActivationOverkill = true;
                    Say("집요한 증오(부스트): 이 활성화가 공격이면 압살을 얻습니다.");
                    break;
                case "60181": // 위험에 처한 행인들 — 재난 시민 카운터
                {
                    var disasters = AllPlay.Where(c => HasTrait(c, "Disaster")).ToList();
                    if (disasters.Count > 0)
                    {
                        Card pick = disasters.Count == 1 ? disasters[0]
                            : PickCharacter(boost.Name + " — 시민 카운터를 놓을 재난", disasters, true) ?? disasters[0];
                        pick.Counters++;
                        Say($"{boost.Name}(부스트): '{pick.Name}'에 시민 카운터 1개를 놓습니다.");
                    }
                    break;
                }
                case "60183": // 부패 경찰 — 간접 피해 2
                    AssignDamage(2, boost.Name);
                    break;
                case "60193": // 아울 — 공격이면 관통
                    W113ActivationPiercing = true;
                    Say("아울(부스트): 이 활성화가 공격이면 관통을 얻습니다.");
                    break;
                case "60198": // 툼스톤 — 빌런 강인함
                    if (Villain != null) AddStatus(Villain, Status.Tough, boost.Name);
                    break;
            }
            Ui.Refresh();
        }
    }
}
