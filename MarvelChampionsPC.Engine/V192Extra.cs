using System;
using System.Collections.Generic;
using System.Linq;

namespace MarvelChampionsPC.Engine
{
    /// <summary>
    /// v1.9.2 — 난입·반응 보조 처리기(급속 성장 · 무력 · 피해 방지 · 마더스 오더).
    /// </summary>
    public sealed partial class Game
    {

        /// <summary>
        /// 급속 성장(13005) — 기본 능력을 쓰려 할 때, 자이언트로 전환하고 그 능력 +2.
        /// 형태 전환 횟수를 쓰지 않는다(효과에 의한 전환이라 '변신' 행동이 아니다).
        /// </summary>
        /// <summary>웨이브2 결정 35 — 기본 방어(DEF) 사용 시에도 급속 성장을 제시한다.</summary>
        public void V192OfferRapidGrowthDefense()
        {
            V192OfferRapidGrowthCore(2);
        }

        public void V192OfferRapidGrowth(bool attack)
        {
            V192OfferRapidGrowthCore(attack ? 0 : 1);
        }

        // kind: 0=공격(ATK), 1=저지(THW), 2=방어(DEF)
        private void V192OfferRapidGrowthCore(int kind)
        {
            if (GameEnded || !IsThreeForm) return;
            if (TinyHeroDef == null || TinyHeroDef.Code != "13001a") return;
            if (!IsTiny) return;
            if (V192FormChangeLocked()) return;   // 구간12-14 — 잠금 중에는 전환 전제 카드를 제시하지 않는다
            Card ev = Hand.FirstOrDefault(c => c.Def.Code == "13005");
            if (ev == null) return;
            int cost = ComputeCost(ev.Def);
            if (!CanAfford(cost)) return;
            var p = new ChoicePrompt
            {
                Title = "급속 성장",
                Message = "기본 능력을 사용합니다. 급속 성장으로 자이언트 형태가 되어 이번 사용에 +2를 얻을까요?",
                PreviewCode = "13005",
                Mode = ChoiceMode.Interrupt,
                CancelLabel = "넘어간다"
            };
            p.Add("사용한다 — 자이언트로 전환, 이번 사용 +2", ev, ev.Name + " (손패)");
            if (Choose(p) != 0) return;
            if (!Hand.Contains(ev)) return;
            if (!V192PayAndPlay(ev)) return;
            // 웨이브2 재검사 — +2는 이번 사용의 그 능력에만. 기본 능력 뒤에 되돌린다.
            if (kind == 0) { V192TurnAtk += 2; Active.V192RapidGrowthAtk = true; }
            else if (kind == 1) { V192TurnThw += 2; Active.V192RapidGrowthThw = true; }
            else { Active.V192RapidGrowthDef = true; }   // 방어 +2는 HeroDef_가 플래그로 반영, 방어 뒤 되돌림
            // 구간12-14 — 직접 ApplyHeroForm 대신 잠금 검사·공용 후속 훅을 타는 경로로 전환한다.
            // v1.9.12 — 카드 효과로 형태를 바꿔도 상태이상은 유지된다(원작 룰).
            if (!ChangeHeroFormByEffect(true))
            {
                if (kind == 0) { V192TurnAtk -= 2; Active.V192RapidGrowthAtk = false; }
                else if (kind == 1) { V192TurnThw -= 2; Active.V192RapidGrowthThw = false; }
                else { Active.V192RapidGrowthDef = false; }
                Say("급속 성장: 형태를 바꿀 수 없어 전환하지 못합니다.");
                Ui.Refresh();
                return;
            }
            Say("급속 성장: 자이언트 형태로 전환, 이번 사용 +2");
            Ui.Animate(AnimKind.Banner, null, "급속 성장!");
            Ui.Sound(SoundKind.Transform);
            Ui.Refresh();
        }

        /// <summary>무력(14029) — 기본 공격 뒤 강제로 버린다.</summary>
        public void OfferBruteForceDiscard()
        {
            if (GameEnded) return;
            foreach (Card c in Play.Where(x => x.Def.Code == "14029" && !IsTextBlanked(x)).ToList())
            {
                DiscardFromPlay(c, "무력");
                Say("무력: 기본 공격을 마쳐 버립니다.");
            }
        }

        /// <summary>
        /// 피해 방지 난입 — 마법 방패(15008) · 생체 합성 날개(13009) · 사이드 스텝(14015).
        /// 캐릭터가 피해를 받기 직전에 물어보고 남은 피해를 돌려준다.
        /// </summary>
        public int V192PreventDamage(int amount, Card target, string source)
        {
            if (amount <= 0 || target == null || GameEnded) return amount;
            if (target.Tough) return amount;   // 강인함이 방지 난입보다 먼저 막는다
            // 구간14 확정13 — "a friendly character"라 다른 플레이어의 동료도 대상이고,
            //   방패도 소유자가 히어로 형태면 다른 플레이어 것까지 제시한다
            //   (아이덴티티 피해 경로 V193DamagePreventionOffers와 같은 기준).
            // 구간14 재검수 B — 아이덴티티가 대상인 직접 피해도 DealDamage 공용 경로에서
            //   여기서 제시한다. 적 공격·간접 경로에서 이미 제시된 피해는
            //   MagicShieldSuppressDepth로 DealDamage 쪽 제시를 건너뛰어 이중 창을 막는다.
            bool friendly = Players.Any(pl => pl != null && pl.Identity == target) ||
                            (AllPlay.Contains(target) && target.Def != null && target.Def.Kind == CardType.Ally);
            // 마법 방패 — 아군 캐릭터 피해 3 방지 (v1.9.3 — 기술 절도 시 본문 무효)
            if (friendly)
            {
                // Hero Interrupt — 방패 소유자가 히어로 형태에서만 쓸 수 있다.
                var shields = new List<KeyValuePair<PlayerState, Card>>();
                foreach (PlayerState owner in InterruptOwnersInOrder())
                {
                    if (owner.Form != Form.Hero) continue;
                    foreach (Card s in owner.Play.Where(c => c.Def.Code == "15008" && !IsTextBlanked(c)))
                        shields.Add(new KeyValuePair<PlayerState, Card>(owner, s));
                }
                foreach (KeyValuePair<PlayerState, Card> entry in shields)
                {
                    Card shield = entry.Value;
                    if (!entry.Key.Play.Contains(shield)) continue;
                    if (amount <= 0) break;
                    var p = new ChoicePrompt
                    {
                        Title = "마법 방패",
                        Message = $"{(string.IsNullOrEmpty(source) ? "피해" : source)} — {Josa.Iga(target.Name)} 피해 {amount}점을 받으려 합니다. 마법 방패를 버려 3점을 방지할까요?",
                        PreviewCode = "15008",
                        Mode = ChoiceMode.Interrupt,
                        CancelLabel = "넘어간다"
                    };
                    p.Add("버리고 피해 3 방지", shield);
                    p.Add("그냥 받는다");
                    if (Choose(p) != 0) continue;
                    using (As(entry.Key)) DiscardFromPlay(shield, "마법 방패");
                    amount = Math.Max(0, amount - 3);
                    Say($"마법 방패: 피해 3 방지 (남은 피해 {amount})");
                    Ui.Animate(AnimKind.Banner, null, "마법 방패!");
                }
            }
            // 생체 합성 날개(13009)는 결정 36으로 DealDamage 공용 경로에서만 묻는다(이중 창 방지).
            return amount;
        }

        /// <summary>
        /// 생체 합성 날개(13009) — 타이니 와스프가 피해를 받으려 할 때 소진해 1점 방지.
        /// 웨이브2 결정 36: 적 공격만이 아니라 모든 피해에 반응하므로 DealDamage에서 부른다.
        /// </summary>
        public int V192OfferWingsPrevention(int amount, string source)
        {
            if (amount <= 0 || GameEnded || !IsTiny || TinyHeroDef == null || TinyHeroDef.Code != "13001a")
                return amount;
            // 구간13 근사 — 사본마다 제시한다. 같은 피해 이벤트에서 2장을 소진해
            // 2점을 막을 수 있고, 한 장을 거절해도 다음 사본은 따로 묻는다.
            foreach (Card wings in Play.Where(c => c.Def.Code == "13009" && !IsTextBlanked(c) && !c.Exhausted).ToList())
            {
                if (amount <= 0 || GameEnded) break;
                var p = new ChoicePrompt
                {
                    Title = "생체 합성 날개",
                    Message = $"{source} — 피해 {amount}점을 받으려 합니다. 생체 합성 날개를 소진해 1점을 방지할까요?",
                    PreviewCode = "13009",
                    Mode = ChoiceMode.Interrupt,
                    CancelLabel = "넘어간다"
                };
                p.Add("소진하고 피해 1 방지");
                if (Choose(p) == 0)
                {
                    wings.Exhausted = true;
                    amount = Math.Max(0, amount - 1);
                    Say($"생체 합성 날개: 피해 1 방지 (남은 피해 {amount})");
                }
            }
            return amount;
        }

        /// <summary>v1.9.2 장착 — 아이덴티티·특정 하수인에게 붙는 카드.</summary>
        public bool V192AttachEncounter(Card c)
        {
            if (c == null) return false;
            switch (c.Def.Code)
            {
                case "15026": // 마법적 정지 — 내 아이덴티티에 장착
                {
                    if (Identity.Attachments.Any(a => a.Def.Code == "15026")) return false;
                    c.Zone = Zone.Play;
                    c.Host = Identity;
                    Identity.Attachments.Add(c);
                    Say("마법적 정지: 내 아이덴티티에 장착합니다. (플레이하는 카드 비용 +1)");
                    return true;
                }
                case "11016": // 시간 속에 얼어붙다 — 내 아이덴티티에 장착
                {
                    if (Identity.Attachments.Any(a => a.Def.Code == "11016")) return false;
                    c.Zone = Zone.Play;
                    c.Host = Identity;
                    Identity.Attachments.Add(c);
                    Say("시간 속에 얼어붙다: 내 아이덴티티에 장착합니다.");
                    return true;
                }
                case "12028": // 크기 증가 — 옐로재킷(있으면) 아니면 빌런
                {
                    Card host = Minions.FirstOrDefault(m => m.Def.Code == "12027") ?? Villain;
                    if (host == null) return false;
                    c.Zone = Zone.Play;
                    c.Host = host;
                    host.Attachments.Add(c);
                    Say($"크기 증가: {host.Name}에게 장착합니다.");
                    return true;
                }
                case "14027": // 진동 저항 — 아발란체(있으면) 아니면 빌런
                {
                    Card host = Minions.FirstOrDefault(m => m.Def.Code == "14026") ?? Villain;
                    if (host == null) return false;
                    c.Zone = Zone.Play;
                    c.Host = host;
                    host.Attachments.Add(c);
                    Say($"진동 저항: {host.Name}에게 장착합니다.");
                    return true;
                }
                case "13029": // v3.15.10 — 비틀 아머 MK IV: 비틀(있으면) 아니면 빌런
                {
                    Card host = Minions.FirstOrDefault(m => m.Def != null && m.Def.Code == "13028") ?? Villain;
                    if (host == null) return false;
                    c.Zone = Zone.Play;
                    c.Host = host;
                    host.Attachments.Add(c);
                    // 최대 체력 +4 는 데이터 `hp: 4` + Card.MaxHp 의 장착물 합산이 처리한다.
                    Say($"비틀 아머 MK IV: {host.Name}에게 장착합니다. (최대 체력 +4 → HP {host.MaxHp})");
                    return true;
                }
            }
            return false;
        }

        /// <summary>적이 활성화한 뒤 — 크기 증가(12028)의 크기 카운터.</summary>
        public void V192AfterEnemyActivation(Card enemy)
        {
            if (enemy == null) return;
            foreach (Card a in enemy.Attachments.Where(x => x.Def.Code == "12028" && !IsTextBlanked(x)).ToList())  // 구간12 재검수 — 본문 무효면 카운터 감소 없음
            {
                if (a.Counters <= 0) continue;
                a.Counters--;
                Say($"크기 증가: 크기 카운터 -1 (남은 {a.Counters})");
                if (a.Counters <= 0)
                {
                    enemy.Attachments.Remove(a);
                    a.Host = null;
                    ToEncounterDiscard(a);
                    Say("크기 증가: 카운터가 모두 떨어져 버립니다.");
                }
            }
        }

        /// <summary>
        /// 구간12-12 — 옐로재킷(12027)의 「당신」은 앤트맨 플레이어다.
        /// Active가 다른 플레이어여도 그 플레이어의 형태를 기준으로 판정한다.
        /// 앤트맨 플레이어가 없으면 null.
        /// </summary>
        internal PlayerState V192AntManPlayer()
        {
            return Players.FirstOrDefault(pl => pl != null && !pl.Defeated && pl.HeroIs("12001a"));
        }

        /// <summary>하수인 공격력 보정 — 옐로재킷 · 캉 (시간의 지배자).</summary>
        public int V192MinionAtkBonus(Card m)
        {
            if (m == null || m.Def == null) return 0;
            int v = 0;
            PlayerState antMan = V192AntManPlayer();
            if (m.Def.Code == "12027" && antMan != null && antMan.IsTiny && !IsTextBlanked(m)) v += 1;
            // 11047 의무 보너스는 Wave1B 공용 경로에서 한 번만 센다(구간12 중복 제거).
            return v;
        }

        /// <summary>마더스 오더(13027) — 기본 공격의 추가 비용 1.</summary>
        public bool V192PayMothersOrders()
        {
            if (!SideSchemes.Any(s => s.Def.Code == "13027" && !IsTextBlanked(s))) return true;   // 구간13 재검수 — 본문 무효
            if (MaxPayable() <= 0) { Say("어머니의 명령: 기본 공격 비용으로 낼 자원이 없습니다."); Ui.Sound(SoundKind.Deny); return false; }
            var req = new PaymentRequest
            {
                Title = "어머니의 명령",
                Message = "기본 공격의 추가 비용으로 자원 1개를 소모합니다.",
                Cost = 1,
                CancelLabel = "취소"
            };
            req.Options.AddRange(BuildPaymentOptions(null));
            PaymentResult pay = Ui.Pay(req);
            if (pay == null || pay.Cancelled) return false;
            ApplyPayment(pay, 1);
            return true;
        }

        // ══════════════════════════════════════════════════════════════════
        // v3.15.10 — Wave 2 남은 5팩 전수조사(C1·C3·C4)
        // ══════════════════════════════════════════════════════════════════

        /// <summary>
        /// v3.15.10 — 14024 속도에 대한 갈망으로 아이덴티티를 준비시킬 수 없는가(다음 턴이 끝날 때까지).
        /// </summary>
        public bool V192CannotReadyIdentity()
        {
            return Active != null && Active.V192CannotReadyNextTurn &&
                   (Active.V192CannotReadyUntilRound <= 0 || Round <= Active.V192CannotReadyUntilRound);
        }

        /// <summary>
        /// 웨이브2 재검사 — 14024: 플레이어 페이즈 종료의 자연 준비까지 막는가.
        /// 금지 기간은 "다음 턴이 끝날 때까지"라, 다음 턴(만료 라운드)이 끝나는
        /// 페이즈 종료 준비는 허용한다. 금지 도중(만료 라운드 전)에 맞는
        /// 페이즈 종료 준비만 막는다.
        /// </summary>
        public bool V192CannotReadyBlocksNaturalReady()
        {
            return Active != null && Active.V192CannotReadyNextTurn &&
                   Active.V192CannotReadyUntilRound > Round;
        }

        /// <summary>
        /// 파워 글러브(12017)를 붙일 수 있는 동료인가 — [[어벤져]] 동료, 동료당 1장.
        /// </summary>
        public bool V192PowerGlovesCanAttach(Card ally)
        {
            if (ally == null || ally.Def == null) return false;
            // 구간12-17 — 파워 글러브 본문이 무효면(기술 절도 등) 「어벤져 동료에게
            //   장착」 문장도 무효라 장착할 수 없고, 플레이 차단 검사
            //   (PlayBlockReason의 AllPlay.Any(V192PowerGlovesCanAttach))도 함께 막힌다.
            if (IsTextBlanked(CardDatabase.Get("12017"))) return false;
            if (ally.Def.Kind != CardType.Ally) return false;
            if (!HasTrait(ally, "Avenger")) return false;
            return !ally.Attachments.Any(a => a.Def != null && a.Def.Code == "12017" && !IsTextBlanked(a));
        }

        /// <summary>
        /// 승리의 순간(12030) — <b>히어로 반응</b>: 당신이 공격으로 적을 격파한 뒤,
        /// 그 공격이 준 초과 피해 1점마다 히어로의 피해 1을 치료한다.
        /// (전에는 이 카드를 내면 있지도 않은 피해 5를 주는 다른 효과였다.)
        /// </summary>
        public void V192OfferVictoriousMoment(int excess)
        {
            if (GameEnded || excess <= 0) return;
            if (Form != Form.Hero) return;
            // 웨이브7 검수(43) — 재판 43017도 같은 창을 쓴다(전에는 제시되지 않았다).
            Card ev = HandLikeCards().FirstOrDefault(c => c.Def != null && (c.Def.Code == "12030" || c.Def.Code == "43017"));
            if (ev == null) return;
            int cost = ComputeCost(ev.Def);
            if (!CanAfford(cost, ev)) return;
            var p = new ChoicePrompt
            {
                Title = "승리의 순간",
                Message = $"적을 격파했습니다. 이 공격의 초과 피해 {excess}점만큼 히어로의 피해를 치료할까요?",
                PreviewCode = ev.Def.Code,
                Mode = ChoiceMode.Interrupt,
                CancelLabel = "넘어간다",
                Amount = excess
            };
            p.Add($"사용한다 — 피해 {excess} 치료 (비용 {cost})", ev, ev.Name + " (손패)");
            if (Choose(p) != 0) return;
            if (!IsHandLike(ev)) return;
            if (!PayThenDiscard(ev, "승리의 순간", cost)) return;
            Say($"승리의 순간: 초과 피해 {excess}점 → 히어로 피해 {excess} 치료");
            Ui.Animate(AnimKind.Banner, null, "승리의 순간!");
            Heal(Identity, excess);
            W74AfterX23CardPlayed(ev);   // 웨이브7 검수(43) — 통증 내성
            Ui.Refresh();
            // 사본이 더 있으면 같은 격파에 이어서 쓸 수 있다.
            if (Identity != null && Identity.Damage > 0) V192OfferVictoriousMoment(excess);
        }

        /// <summary>
        /// 영웅 팩 4종(앤트맨·와스프·퀵실버·스칼렛 위치)의 의무 — 인쇄된 두 번째 선택지.
        ///  · 12025 캐시 돌보기 — 카드 1장을 골라 버리고 다음 턴이 끝날 때까지 형태 전환 불가
        ///  · 13026 붉은 꿈 — [mental] 자원 카드를 모두 버리고 피해 1
        ///  · 14024 속도에 대한 갈망 — 아이덴티티 소진 · 다음 턴이 끝날 때까지 준비 불가
        ///  · 15023 흔들리는 정신 — 조우 덱 5장을 버리고 그 ★ 아이콘 수만큼 메인 음모 위협
        /// 처리했으면 true.
        /// </summary>
        public bool V192ResolveObligation(Card c)
        {
            if (c == null || c.Def == null) return false;
            string code = c.Def.Code;
            if (code != "12025" && code != "13026" && code != "14024" && code != "15023") return false;

            // 구간12-11 — 「스콧 랭 플레이어에게 줍니다」 등: 공개한 플레이어가 달라도
            //   해당 영웅 플레이어에게 배정해 그 플레이어가 선택하고, 형태 잠금·준비
            //   불가 같은 후속 상태도 그 플레이어에게 건다.
            string heroCode = code == "12025" ? "12001a"
                : code == "13026" ? "13001a"
                : code == "14024" ? "14001a" : "15001a";
            PlayerState owner = Players.FirstOrDefault(pl => pl != null && !pl.Defeated && pl.HeroIs(heroCode));
            if (owner != null && owner != Active)
            {
                using (As(owner)) return V192ResolveObligation(c);
            }

            Say($"의무 카드: {c.Name} — {IdentityName}에게 갑니다.");
            // 두 번째 선택지 가능 여부 — 12025는 손에서 카드 1장을 골라 버려야 하므로
            // 손패가 비면 고를 수 없다. 나머지(13026 피해 1 · 14024 아이덴티티 소진+준비 불가 ·
            // 15023 조우 덱 버리기+위협)는 항상 부분 해결이 가능해 고를 수 있다.
            bool secondAvailable = code == "12025" ? Hand.Count > 0 : true;
            if (Form == Form.Hero)
            {
                // 두 번째 선택지를 고를 수 없으면, 일상 형태로 전환해 첫 선택지를 고를 수 있게
                // 되는 한 전환을 거부해 양쪽을 모두 불가로 만들 수 없다.
                bool mustFlip = !secondAvailable && !Identity.Exhausted;
                var pf = new ChoicePrompt
                {
                    Title = c.Name,
                    Message = mustFlip
                        ? "두 번째 선택지를 고를 수 없어 일상 형태로 전환해야 합니다."
                        : "일상 형태로 전환할 수 있습니다. 전환할까요?",
                    PreviewCode = code,
                    Cancelable = false
                };
                pf.Add("일상 형태로 전환한다");
                if (!mustFlip) pf.Add("히어로 형태를 유지한다");
                if (Choose(pf) == 0)
                {
                    if (!ChangeFormByEffect()) Say($"{c.Name}: 형태를 바꾸지 못합니다.");
                }
            }

            // 네 카드 모두 첫 선택지는 일상 이름 소진(스콧 랭·나디아 반 다인·피에트로 막시모프·
            // 완다 막시모프)이라 일상 형태에서만 고를 수 있다.
            bool canExhaust = Form == Form.AlterEgo && !Identity.Exhausted;
            var p = new ChoicePrompt
            {
                Title = c.Name,
                Message = "다음 중 하나를 합니다.",
                PreviewCode = code,
                Cancelable = false
            };
            // 첫 선택지는 네 카드 모두 일상 이름으로 표기한다.
            string removeName = AlterName;
            p.Add($"{Josa.Eul(removeName)} 소진 → {Josa.Eul(c.Name)} 게임에서 제거", "remove",
                canExhaust ? null : "일상 형태가 아니거나 이미 소진되어 고를 수 없습니다", canExhaust);

            string second;
            switch (code)
            {
                case "12025":
                    second = "손패에서 카드 1장을 골라 버린다. 다음 턴이 끝날 때까지 형태를 바꿀 수 없다";
                    break;
                case "13026":
                    second = "손패의 [mental] 자원 카드를 모두 버리고 피해 1";
                    break;
                case "14024":
                    second = "아이덴티티를 소진한다. 다음 턴이 끝날 때까지 준비할 수 없다";
                    break;
                default:
                    second = "조우 덱 맨 위 5장을 버리고, 버린 ★ 아이콘 1개마다 메인 음모 위협 1";
                    break;
            }
            // 양쪽 모두 불가하면 효과 없이 버린다(결정 목록 4번과 같은 처리).
            if (!canExhaust && !secondAvailable)
            {
                Say($"{c.Name}: 양쪽 선택지를 모두 할 수 없어 효과 없이 버립니다.");
                ToEncounterDiscard(c);
                Ui.Refresh();
                return true;
            }
            p.Add(second, "second", secondAvailable ? null : "손패가 비어 고를 수 없습니다", secondAvailable);
            int pick = Choose(p);
            if (pick == 0 && !canExhaust) pick = 1;
            if (pick == 1 && !secondAvailable) pick = 0;
            if (pick < 0) pick = canExhaust ? 0 : 1;

            if (pick == 0)
            {
                Identity.Exhausted = true;
                c.Zone = Zone.Removed;
                Say($"{Josa.Iga(IdentityName)} 소진되고 {Josa.Iga(c.Name)} 게임에서 제거됩니다.");
                Ui.Refresh();
                return true;
            }

            switch (code)
            {
                case "12025":
                {
                    // 강제 버리기라 선택 취소로 우회할 수 없다.
                    Card drop = Hand.Count == 1 ? Hand[0]
                        : PickCharacter("캐시 돌보기 — 버릴 카드", Hand.ToList(), true) ?? Hand[0];
                    if (drop != null) DiscardFromHand(drop, "캐시 돌보기");
                    if (Active != null)
                    {
                        Active.V192FormLockedNextTurn = true;
                        // 다음 턴은 다음 라운드 플레이어 페이즈다(공개 시점 무관).
                        Active.V192FormLockedUntilRound = Round + 1;
                    }
                    Say("캐시 돌보기: 카드 1장을 버리고, 다음 턴이 끝날 때까지 형태를 바꿀 수 없습니다.");
                    ToEncounterDiscard(c);
                    break;
                }
                case "13026":
                {
                    var mental = Hand.Where(h => h.Def != null && h.Def.Res != null && h.Def.Res.Contains("mental")).ToList();
                    foreach (Card h in mental) DiscardFromHand(h, "붉은 꿈");
                    Say($"붉은 꿈: [mental] 자원 카드 {mental.Count}장을 버리고 피해 1을 받습니다.");
                    DealDamage(Identity, 1, false, "붉은 꿈");
                    if (!GameEnded) ToEncounterDiscard(c);
                    break;
                }
                case "14024":
                {
                    Identity.Exhausted = true;
                    if (Active != null)
                    {
                        Active.V192CannotReadyNextTurn = true;
                        Identity.CannotReady = true;   // 확인 필요 46 — 직접 대입 준비까지 차단
                        // 웨이브2 재검사 — 다음 턴은 다음 라운드 플레이어 페이즈다
                        // (빌런 페이즈 공개든 플레이어 페이즈 공개든 마찬가지).
                        Active.V192CannotReadyUntilRound = Round + 1;
                    }
                    Say("속도에 대한 갈망: 아이덴티티를 소진합니다. 다음 턴이 끝날 때까지 준비할 수 없습니다.");
                    ToEncounterDiscard(c);
                    break;
                }
                default: // 15023 흔들리는 정신
                {
                    // 구간14 결정 — 조우 덱 버리기는 덱이 비면 멈춘다(RRG v1.8).
                    var discarded = DiscardTopEncounterCards(5, "흔들리는 정신");
                    // 구간14 확정3 — ★ 아이콘 = 부스트 영역의 ★(★ Boost 능력을 가진 카드).
                    //  BoostText 유무만으로 가르면 데이터에서 BoostText가 빠진 ★ 카드
                    //  10장(45058·49030 등)을 놓치므로 원문 "[star] Boost"까지 본다.
                    //  본문의 "[star] 강제 난입"은 부스트 영역의 ★가 아니라 세지 않는다
                    //  (12028 가짜 boostText는 이미 제거됨).
                    int stars = discarded.Count(top => HasStarBoostIcon(top.Def));
                    Say($"흔들리는 정신: 조우 덱 {discarded.Count}장을 버렸습니다. ★ 아이콘 {stars}개");
                    if (stars > 0 && !GameEnded) PlaceThreat(MainScheme, stars, "흔들리는 정신");
                    ToEncounterDiscard(c);
                    break;
                }
            }
            Ui.Refresh();
            return true;
        }
    }
}
