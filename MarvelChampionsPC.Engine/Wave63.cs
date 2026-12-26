using System;
using System.Collections.Generic;
using System.Linq;
using MarvelChampionsPC.Engine.Cards;

namespace MarvelChampionsPC.Engine
{
    /// <summary>
    /// v3.12 (Wave 6-3) — 사이클롭스 · 피닉스 영웅 팩의 카드 밖 규칙.
    ///  · 사이클롭스: 옵틱 블래스트(라운드 1회) · 끊임없는 훈련 · 성향 무관 [[엑스맨]] 동료 ·
    ///    적 장착 전술(임시) · 야전 사령관(플레이어 페이즈 첫 턴)
    ///  · 피닉스: 피닉스 포스(억제 ↔ 해방 양면 · 파워 카운터) · 사이오닉 유대 · 해방 시 저지 -2/공격 +2
    ///  · 공용: 유토피아 동료 한도 · 데인저 룸/유토피아 등장 반응 · 팀워크 · 팀업 · 정신 지배
    /// 카드별 효과문은 `Cards/Handlers/Wave63*.cs` 가 맡는다.
    ///
    /// 원작 근거(FFG mc33/mc34 룰 인서트 · RRG 1.8):
    ///  · Team-Up — 두 캐릭터 중 한 명이 아이덴티티여야 덱에 넣을 수 있고, 둘 다 플레이에 있어야 사용할 수 있다.
    ///  · Temporary — 라운드가 끝나면 플레이 영역에서 버린다(야전 사령관이 있으면 하수인 장착은 예외).
    ///  · Field Commander — 사이클롭스가 플레이어 페이즈의 첫 턴을 진행한다. 선 플레이어 토큰은 그대로다.
    /// </summary>
    public sealed partial class Game
    {
        // ══════════════════════════════════════════════════════ 신원 판정

        public bool IsCyclops => HeroDef != null && HeroDef.Code == "33001a";
        public bool IsPhoenix => HeroDef != null && HeroDef.Code == "34001a";

        /// <summary>피닉스 포스 업그레이드(억제 34002a · 해방 34002b)인가.</summary>
        public static bool IsPhoenixForceCard(string code) => code == "34002a" || code == "34002b";

        /// <summary>지금 앞면인 피닉스 포스(없으면 null).</summary>
        public Card W63ForceFront =>
            Play.FirstOrDefault(c => c.Def != null && IsPhoenixForceCard(c.Def.Code) && !c.FaceDown);

        /// <summary>지금 [[억제]] 상태인가 — 피닉스 포스가 억제 면이다.</summary>
        public bool W63Restrained => IsPhoenix && W63ForceFront != null && W63ForceFront.Def.Code == "34002a" && !IsTextBlanked(W63ForceFront);   // 구간33 본문 무효

        /// <summary>지금 [[해방]] 상태인가 — 피닉스 포스가 해방 면이다.</summary>
        public bool W63Unleashed => IsPhoenix && W63ForceFront != null && W63ForceFront.Def.Code == "34002b" && !IsTextBlanked(W63ForceFront);   // 구간33 본문 무효

        /// <summary>이 카드가 텍스트가 비워진 [[지배됨]] 동료인가(정신 지배).</summary>
        public static bool W63IsControlledAlly(Card c) => c != null && c.OriginalDef != null;

        // ══════════════════════════════════════════════════════ 셋업

        /// <summary>영웅별 셋업 — RunScenarioSetup 의 플레이어 루프에서 부른다.</summary>
        public void W63HeroSetup(PlayerState p)
        {
            if (p == null || p.HeroDef == null) return;
            if (p.HeroDef.Code != "34001a") return;
            using (As(p))
            {
                if (Play.Any(c => c.Def != null && IsPhoenixForceCard(c.Def.Code))) return;
                // 진 그레이 — 셋업: 피닉스 포스를 '억제' 면이 위로 오게 놓고 파워 카운터 4개.
                Card restrained = NewCard("34002a");
                restrained.Zone = Zone.Play;
                restrained.FaceDown = false;
                restrained.Counters = 4;
                restrained.MaxHp = 0;
                Play.Add(restrained);
                Card unleashed = NewCard("34002b");
                unleashed.Zone = Zone.Play;
                unleashed.FaceDown = true;
                unleashed.MaxHp = 0;
                Play.Add(unleashed);
                Say("셋업: 피닉스 포스를 '억제' 면이 위로 오게 놓고 파워 카운터 4개를 놓습니다.");
                RecalcIdentity();
                Ui.Refresh();
            }
        }

        // ══════════════════════════════════════════════════════ 피닉스 포스 카운터

        /// <summary>피닉스 포스에 파워 카운터 n개를 놓는다.</summary>
        public void W63PlacePower(int n)
        {
            if (n <= 0) return;
            Card f = W63ForceFront;
            if (f == null)
            {
                Say("피닉스 포스가 플레이 영역에 없어 파워 카운터를 놓지 않습니다.");
                return;
            }
            f.Counters += n;
            Say($"피닉스 포스: 파워 카운터 +{n} (총 {f.Counters})");
            // 34002b 강제 반응 — 카운터가 놓인 뒤 4개 이상이면 억제 면으로 뒤집는다.
            if (f.Def.Code == "34002b" && f.Counters >= 4 && !IsTextBlanked(f)) W63FlipForce(false, "파워 카운터 4개 이상");   // 강제 반응 본문 무효
            Ui.Refresh();
        }

        /// <summary>피닉스 포스에서 파워 카운터 n개를 제거한다. 실제로 제거한 수를 돌려준다.</summary>
        public int W63RemovePower(int n)
        {
            Card f = W63ForceFront;
            if (f == null || n <= 0) return 0;
            int real = Math.Min(Math.Max(0, f.Counters), n);
            if (real <= 0)
            {
                Say("피닉스 포스에 제거할 파워 카운터가 없습니다.");
                return 0;
            }
            f.Counters -= real;
            Say($"피닉스 포스: 파워 카운터 -{real} (남은 {f.Counters})");
            // 34002a 강제 반응 — 마지막 파워 카운터가 제거되면 해방 면으로 뒤집는다.
            if (f.Def.Code == "34002a" && f.Counters <= 0 && !IsTextBlanked(f)) W63FlipForce(true, "마지막 파워 카운터 제거");   // 강제 반응 본문 무효
            Ui.Refresh();
            return real;
        }

        /// <summary>피닉스 포스를 뒤집는다(양면 중 앞면만 바꾼다).</summary>
        public void W63FlipForce(bool toUnleashed, string reason)
        {
            var forms = Play.Where(c => c.Def != null && IsPhoenixForceCard(c.Def.Code)).ToList();
            if (forms.Count == 0) return;
            Card front = forms.FirstOrDefault(c => !c.FaceDown);
            int counters = front != null ? front.Counters : 0;
            foreach (Card c in forms)
            {
                c.FaceDown = (c.Def.Code == "34002b") != toUnleashed;
                c.Counters = 0;
            }
            Card now = forms.FirstOrDefault(c => !c.FaceDown);
            if (now != null) now.Counters = counters;
            Say($"피닉스 포스 → {(toUnleashed ? "해방" : "억제")} ({reason})");
            Ui.Animate(AnimKind.Banner, null, toUnleashed ? "해방!" : "억제");
            Ui.Sound(SoundKind.Transform);
            RefreshGrantedTraits();
            RecalcIdentity();
            Ui.Refresh();
        }

        /// <summary>추가로 받은 [[억제]]/[[해방]] 특성 — RefreshGrantedTraitsCore 가 붙인다.</summary>
        public string W63ForceTrait()
        {
            if (!IsPhoenix || Identity == null) return "";
            if (W63Unleashed) return "Unleashed";
            if (W63Restrained) return "Restrained";
            return "";
        }

        // ══════════════════════════════════════════════════════ 수치 보정

        /// <summary>해방 상태의 피닉스 — 저지 -2.</summary>
        public int W63HeroThwBonus()
        {
            if (!W63Unleashed) return 0;
            return -2;
        }

        /// <summary>해방 상태의 피닉스 — 공격 +2.</summary>
        public int W63HeroAtkBonus()
        {
            if (!W63Unleashed) return 0;
            return 2;
        }

        /// <summary>휴식 시간(34024) — 일상 형태 회복 +2. 플레이어당 최대 1장.</summary>
        public int W63AlterEgoRecBonus()
        {
            int n = Play.Count(c => c.Def != null && c.Def.Code == "34024" && !IsTextBlanked(c));
            return n * 2;
        }

        /// <summary>피닉스 슈트(34005) — 해방 상태에서 보복 1.</summary>
        public int W63HeroRetaliateBonus()
        {
            if (!IsPhoenix || !W63Unleashed) return 0;
            return Play.Any(c => c.Def != null && c.Def.Code == "34005" && !IsTextBlanked(c)) ? 1 : 0;
        }

        /// <summary>피닉스 슈트(34005) — 비행.</summary>
        public bool W63HeroAerial()
        {
            return IsPhoenix && Form == Form.Hero &&
                   Play.Any(c => c.Def != null && c.Def.Code == "34005" && !IsTextBlanked(c));
        }

        /// <summary>피닉스 슈트(34005) — 억제 상태에서 침착.</summary>
        public bool W63IsSteady(Card c)
        {
            if (c == null || c != Identity || !IsPhoenix || !W63Restrained) return false;
            return Play.Any(x => x.Def != null && x.Def.Code == "34005" && !IsTextBlanked(x));
        }

        /// <summary>유토피아(33020) — 모든 동료가 [[엑스맨]]이면 동료 한도 +1.</summary>
        public int W63AllyLimitBonus()
        {
            if (!Play.Any(c => c.Def != null && (c.Def.Code == "33020" || c.Def.Code == "36024") && !IsTextBlanked(c))) return 0;
            var allies = Play.Where(c => c.Def != null && c.Def.Kind == CardType.Ally).ToList();
            // 웨이브6 검수 — 동료가 없어도 "각 동료가 [[엑스맨]]" 조건은 충족된다.
            return allies.All(a => HasTrait(a, "X-Men")) ? 1 : 0;
        }

        /// <summary>
        /// 동료 최대 체력 보정 — 데인저 룸 훈련(33015 +1) · 임무 훈련(34016 +2) · 명예 엑스맨(33035 +1).
        /// (RefreshGrantedTraitsCore 가 부른다.)
        /// </summary>
        internal int W63AllyHpBonus(Card ally)
        {
            if (ally == null || ally.Def == null) return 0;
            int v = 0;
            if (ally.Attachments.Any(a => a.Def != null && a.Def.Code == "33015" && !IsTextBlanked(a))) v += 1;
            if (ally.Attachments.Any(a => a.Def != null && a.Def.Code == "34016" && !IsTextBlanked(a))) v += 2;
            if (ally.Attachments.Any(a => a.Def != null && a.Def.Code == "33035" && !IsTextBlanked(a))) v += 1;
            return v;
        }

        /// <summary>명예 엑스맨(33035)이 붙은 캐릭터인가 — 특성 부여 판정.</summary>
        public bool W63HasHonoraryXMen(Card c) =>
            c != null && c.Attachments.Any(a => a.Def != null && a.Def.Code == "33035" && !IsTextBlanked(a)); // 구간5 재검수 — 명예 어벤져와 같은 본문 무효 검사

        // ══════════════════════════════════════════════════════ 결제 (사이오닉 유대 · 루비 쿼츠 바이저)

        /// <summary>페이즈당 1회 자원(사이오닉 유대)을 이미 썼는가.</summary>
        public bool W63PsionicBondUsedThisPhase
        {
            get { return Active != null && Active.W63PsionicBondUsed; }
            set { if (Active != null) Active.W63PsionicBondUsed = value; }
        }

        /// <summary>사이오닉 유대 — 결제 후보를 추가한다(페이즈당 1회).</summary>
        public void W63AddResourceOptions(List<ResourceOption> opts)
        {
            if (opts == null || !IsPhoenix || Form != Form.Hero) return;
            if (Identity != null && IsTextBlanked(Identity)) return;   // 구간33 — 사이오닉 유대 본문 무효
            Card f = W63ForceFront;
            if (f == null || f.Counters <= 0) return;
            // v3.15.17 — Limit once per 공용 게이트로 이관(RRG p.26-27). W63PsionicBondUsedThisPhase 쓰기는 호환용으로만 남긴다.
            if (!LimitUsage.CanUse(Cards.LimitRegistry.ForAbility("34001a", "psionic-bond"), f, Active)) return;
            opts.Add(new ResourceOption
            {
                Id = "w63bond:" + f.Uid,
                Label = "사이오닉 유대 (만능 1, 파워 " + f.Counters + ")",
                Type = "wild",
                Value = 1,
                Card = f,
                Source = "w63bond"
            });
        }

        // ══════════════════════════════════════════════════════ 영웅 고유 행동

        /// <summary>사이클롭스의 턴 — 옵틱 블래스트(라운드당 1회).</summary>
        public bool W63OpticBlastUsed
        {
            get { return Active != null && Active.W63OpticBlastUsed; }
            set { if (Active != null) Active.W63OpticBlastUsed = value; }
        }

        /// <summary>사이클롭스의 히어로 고유 행동 — 옵틱 블래스트.</summary>
        public bool W63HeroSpecial()
        {
            if (!IsCyclops) return false;
            if (!RequirePlayerPhase()) return true;
            if (Identity != null && IsTextBlanked(Identity))
            {
                Say("옵틱 블래스트: 본문이 무효라 사용할 수 없습니다.");
                Ui.Sound(SoundKind.Deny);
                return true;
            }
            if (Form != Form.Hero)
            {
                Say("옵틱 블래스트는 히어로 형태에서만 사용할 수 있습니다.");
                Ui.Sound(SoundKind.Deny);
                return true;
            }
            // v3.15.18 — Limit once per 공용 게이트로 이관(RRG p.26-27). W63OpticBlastUsed 쓰기는 골든·테스트 호환용으로만 남긴다.
            if (!LimitUsage.CanUse(Cards.LimitRegistry.ForAbility("33001a", "optic-blast"), Identity, Active))
            {
                Say("옵틱 블래스트는 라운드당 1회만 사용할 수 있습니다.");
                Ui.Sound(SoundKind.Deny);
                return true;
            }
            if (W63CannotAttack)
            {
                Say("잃어버린 바이저: 사이클롭스는 공격할 수 없습니다.");
                Ui.Sound(SoundKind.Deny);
                return true;
            }
            var targets = Enemies.Where(e => e != null && e.Def != null &&
                e.Attachments.Any(a => a.Def != null && a.Def.Kind == CardType.Upgrade)).ToList();
            if (targets.Count == 0)
            {
                Say("옵틱 블래스트: 업그레이드가 장착된 적이 없습니다.");
                Ui.Sound(SoundKind.Deny);
                return true;
            }
            // 웨이브6 검수 — 업그레이드가 장착된 적만 후보로 보여 준다(경호 중이면 빌런 제외).
            var pickable = targets.Where(e => !(GuardMinionInPlay && e == Villain)).ToList();
            if (pickable.Count == 0)
            {
                Say("옵틱 블래스트: 경호 때문에 공격할 수 있는 대상이 없습니다.");
                Ui.Sound(SoundKind.Deny);
                return true;
            }
            Card target = pickable.Count == 1 ? pickable[0] : PickCharacter("옵틱 블래스트 — 업그레이드가 장착된 적", pickable);
            if (target == null) return true;
            // 비용 — 원하는 종류의 자원 1개. 루비 쿼츠 바이저를 소진해 에너지를 만들 수 있다.
            var opts = BuildPaymentOptions(null);
            Card visor = Play.FirstOrDefault(c => c.Def != null && c.Def.Code == "33003" && !c.Exhausted && !IsTextBlanked(c));
            if (visor != null)
            {
                opts.Add(new ResourceOption
                {
                    Id = "w63visor:" + visor.Uid,
                    Label = visor.Name + " (에너지 1 · 관통·원거리)",
                    Type = "energy",
                    Value = 1,
                    Card = visor,
                    Source = "w63visor"
                });
            }
            var req = new PaymentRequest
            {
                Title = "옵틱 블래스트",
                CardKo = "옵틱 블래스트",
                Card = HeroDef,
                Message = "원하는 종류의 자원 1개를 소모합니다.",
                Cost = 1
            };
            req.Options.AddRange(opts);
            PaymentResult pay = Ui.Pay(req);
            if (pay == null || pay.Cancelled)
            {
                Say("옵틱 블래스트: 취소합니다.");
                return true;
            }
            ApplyPayment(pay, 1);
            bool visorUsed = pay.Used.Any(o => o.Source == "w63visor");
            LimitUsage.TryConsume(Cards.LimitRegistry.ForAbility("33001a", "optic-blast"), Identity, Active);
            W63OpticBlastUsed = true;

            // 풀 블래스트(33008) — 히어로 난입: 사이클롭스를 소진하면 피해 +8 · 압살.
            int damage = 3;
            bool overkill = false;
            Card full = Hand.FirstOrDefault(c => c.Def != null && c.Def.Code == "33008");
            if (full != null && Identity != null && !Identity.Exhausted && CanAfford(ComputeCost(full.Def)))
            {
                var p = new ChoicePrompt
                {
                    Title = full.Name,
                    Message = "옵틱 블래스트입니다. 사이클롭스를 소진해 피해 8점을 더 주고 압살을 얻을까요?",
                    PreviewCode = "33008",
                    Mode = ChoiceMode.Interrupt,
                    CancelLabel = "넘어간다"
                };
                p.Add("사용한다 — 피해 +8 · 압살", full);
                if (Choose(p) == 0)
                {
                    int c = ComputeCost(full.Def);
                    if (c <= 0 || MtsPayAndDiscard(full, "풀 블래스트", c))
                    {
                        if (c <= 0 && Hand.Contains(full)) { ConsumeOneShotDiscounts(full); DiscardFromHand(full); }
                        Identity.Exhausted = true;
                        damage += 8;
                        overkill = true;
                        Say("풀 블래스트! 피해 +8 · 압살");
                    }
                }
            }
            if (visorUsed)
            {
                Say("루비 쿼츠 바이저: 이 공격은 관통과 원거리를 얻습니다.");
                // v3.15.17 — 벗기기는 StrikeAndRetaliate 안에서 피해 직전에 한다
                //   (0피해면 강인함을 남겨야 한다 — RRG Piercing p.32).
            }
            Say($"옵틱 블래스트: {target.Name}에게 피해 {damage}점");
            Ui.Animate(AnimKind.HeroStrike, target.Uid, damage.ToString());
            W63RangedOnce = visorUsed;
            StrikeAndRetaliate(Identity, target, damage, "옵틱 블래스트", false, overkill, visorUsed);
            W63RangedOnce = false;
            Ui.Refresh();
            return true;
        }

        /// <summary>옵틱 블래스트(원거리) — 이번 공격만 보복을 무시한다.</summary>
        public bool W63RangedOnce { get; set; }

        /// <summary>스콧 서머스의 일상 고유 행동 — 끊임없는 훈련(라운드당 1회).</summary>
        public bool W63TrainingUsed
        {
            get { return Active != null && Active.W63TrainingUsed; }
            set { if (Active != null) Active.W63TrainingUsed = value; }
        }

        public bool W63AlterEgoSpecial()
        {
            if (!IsCyclops) return false;
            if (!RequirePlayerPhase()) return true;
            if (Identity != null && IsTextBlanked(Identity))
            {
                Say("끊임없는 훈련: 본문이 무효라 사용할 수 없습니다.");
                Ui.Sound(SoundKind.Deny);
                return true;
            }
            if (Form != Form.AlterEgo)
            {
                Say("끊임없는 훈련은 일상 형태에서만 사용할 수 있습니다.");
                Ui.Sound(SoundKind.Deny);
                return true;
            }
            // v3.15.18 — Limit once per 공용 게이트로 이관(RRG p.26-27). W63TrainingUsed 쓰기는 골든·테스트 호환용으로만 남긴다.
            if (!LimitUsage.CanUse(Cards.LimitRegistry.ForAbility("33001b", "constant-training"), Identity, Active))
            {
                Say("끊임없는 훈련은 라운드당 1회만 사용할 수 있습니다.");
                Ui.Sound(SoundKind.Deny);
                return true;
            }
            // 웨이브6 검수 — 찾을 [[전술]] 업그레이드는 플레이어가 고른다.
            var tacticPool = Deck.Where(c => c.Def != null && c.Def.Kind == CardType.Upgrade && HasTrait(c, "Tactic")).ToList();
            Card found = tacticPool.Count == 0 ? null
                : tacticPool.Count == 1 ? tacticPool[0]
                : PickCharacter("끊임없는 훈련 — 찾을 [[전술]] 업그레이드", tacticPool);
            if (found == null)
            {
                Say("끊임없는 훈련: 덱에서 [[전술]] 업그레이드를 찾지 못했습니다.");
                Shuffle(Deck);
                LimitUsage.TryConsume(Cards.LimitRegistry.ForAbility("33001b", "constant-training"), Identity, Active);
                W63TrainingUsed = true;
                Ui.Refresh();
                return true;
            }
            Deck.Remove(found);
            ResetCard(found);
            found.Zone = Zone.Hand;
            EnterHand(Active, found);
            Shuffle(Deck);
            LimitUsage.TryConsume(Cards.LimitRegistry.ForAbility("33001b", "constant-training"), Identity, Active);
            W63TrainingUsed = true;
            Say($"끊임없는 훈련: 덱에서 {Josa.QEul(found.Name)} 찾아 손에 넣습니다.");
            Ui.Refresh();
            return true;
        }

        /// <summary>잃어버린 바이저(33027) — 사이클롭스는 공격할 수 없다.</summary>
        /// <summary>엔젤(33019) · 스톰(34021) — [[뮤턴트]] 또는 [[엑스맨]] 아이덴티티면 비용 -1.</summary>
        public int W63CostReduction(CardDef def)
        {
            if (def == null) return 0;
            if (def.Code != "33019" && def.Code != "34021") return 0;
            if (Identity == null) return 0;
            return (HasTrait(Identity, "Mutant") || HasTrait(Identity, "X-Men")) ? 1 : 0;
        }

        public bool W63CannotAttack =>
            // 웨이브6 검수 — 의무는 아이덴티티에 장착되지 않고 플레이 영역에 놓인다.
            IsCyclops && Play.Any(c => c.Def != null && c.Def.Code == "33027" && !IsTextBlanked(c));   // 구간33 본문 무효

        // ══════════════════════════════════════════════════════ 라운드 종료 · 턴 순서

        /// <summary>임시(Temporary) 업그레이드를 버린다 — 라운드 종료. 야전 사령관이 있으면 하수인 장착은 예외.</summary>
        public void W63DiscardTemporary()
        {
            if (GameEnded) return;
            // 2인 — 야전 사령관은 다른 플레이어의 플레이 영역에 있을 수 있다.
            bool fieldCommander = false;
            foreach (PlayerState p in Players)
            {
                if (p == null || p.Play == null) continue;
                if (p.Play.Any(c => c.Def != null && c.Def.Code == "33004" && !IsTextBlanked(c))) { fieldCommander = true; break; }
            }
            foreach (Card enemy in Enemies.ToList())
            {
                if (enemy == null) continue;
                foreach (Card a in enemy.Attachments.Where(x => x.Def != null && x.Def.Temporary).ToList())
                {
                    if (fieldCommander && enemy.Def != null && enemy.Def.Kind == CardType.Minion &&
                        a.Def.Set == "cyclops")   // 웨이브6 검수 — 사이클롭스 업그레이드만 임시를 잃는다
                    {
                        Say($"야전 사령관: {enemy.Name}에게 장착된 {Josa.QEun(a.Name)} 임시를 잃어 남습니다.");
                        continue;
                    }
                    enemy.Attachments.Remove(a);
                    a.Host = null;
                    CardDef orig = a.Def;
                    ResetCard(a);
                    a.Zone = Zone.Discard;
                    var owner = a.Owner ?? Active;
                    owner.Discard.Add(a);
                    Say($"임시: {Josa.QEul(orig.Ko)} 버립니다.");
                }
            }
            Ui.Refresh();
        }

        /// <summary>
        /// 야전 사령관(33004) — 플레이어 페이즈의 첫 턴을 그 카드의 조종자가 진행한다.
        /// 선 플레이어 토큰은 그대로이고, 그 뒤에는 첫 번째 플레이어부터 순서대로 진행한다.
        /// </summary>
        public int W63FirstTurnIndex()
        {
            if (PlayerCount <= 1) return FirstPlayerIndex;
            foreach (PlayerState p in PlayersInPlayerOrder())
            {
                if (p == null || p.Defeated || p.Play == null) continue;
                if (p.Play.Any(c => c.Def != null && c.Def.Code == "33004" && !IsTextBlanked(c))) return p.Index;
            }
            return FirstPlayerIndex;
        }

        // ══════════════════════════════════════════════════════ 동료 등장 반응 · 팀워크

        /// <summary>[[엑스맨]] 동료가 등장한 뒤의 반응 — 유토피아(33020) · 데인저 룸(33021).</summary>
        public void W63AfterXMenAllyEnter(Card ally)
        {
            if (GameEnded || ally == null || ally.Def == null) return;
            if (!HasTrait(ally, "X-Men")) return;
            // 유토피아 — 소진 → [[엑스맨]] 캐릭터 하나를 준비시킨다.
            // 웨이브6 검수 — 다른 플레이어의 유토피아도 반응한다. 준비 대상도 전 플레이어 [[엑스맨]] 캐릭터.
            Card utopia = AllPlay.FirstOrDefault(c => c.Def != null && (c.Def.Code == "33020" || c.Def.Code == "36024") && !c.Exhausted && !IsTextBlanked(c));
            if (utopia != null)
            {
                var chars = new List<Card>();
                foreach (PlayerState pl in PlayersInPlayerOrder())
                {
                    if (pl == null || pl.Defeated) continue;
                    if (pl.Identity != null && HasTrait(pl.Identity, "X-Men")) chars.Add(pl.Identity);
                    chars.AddRange(pl.Play.Where(c => c.Def != null && c.Def.Kind == CardType.Ally && HasTrait(c, "X-Men")));
                }
                if (chars.Count > 0)
                {
                    var p = new ChoicePrompt
                    {
                        Title = utopia.Name,
                        Message = "[[엑스맨]] 동료가 등장했습니다. 유토피아를 소진해 [[엑스맨]] 캐릭터 하나를 준비시킬까요?",
                        PreviewCode = "33020",
                        CancelLabel = "넘어간다"
                    };
                    p.Add("소진하고 준비시킨다");
                    if (Choose(p) == 0)
                    {
                        Card t = chars.Count == 1 ? chars[0] : PickCharacter("유토피아 — 준비시킬 캐릭터", chars);
                        if (t != null)
                        {
                            utopia.Exhausted = true;
                            TryReady(t, "유토피아");
                            Say($"유토피아: {Josa.Eul(t.Name)} 준비시킵니다.");
                            Ui.Refresh();
                        }
                    }
                }
            }
            if (GameEnded) return;
            // 데인저 룸 — 일상 반응. 일상 형태가 [[뮤턴트]]인 플레이어가 발동한다.
            Card room = AllPlay.FirstOrDefault(c => c.Def != null && c.Def.Code == "33021" && !c.Exhausted && !IsTextBlanked(c));
            if (room == null) return;
            if (!AllPlay.Contains(ally)) return;   // 등장 반응 중 떠난 동료에게는 장착할 수 없다
            // 웨이브6 검수 — 일상 형태가 [[뮤턴트]]인 어느 플레이어든 발동할 수 있다.
            //   탐색은 발동한 플레이어의 덱·버린 더미에서 한다.
            // 구간33 P4 — 조건을 만족하는 플레이어가 여럿이면 누가 발동할지 고르게 한다.
            var eligible = PlayersInPlayerOrder().Where(pl => pl != null && !pl.Defeated &&
                pl.Form == Form.AlterEgo && HasTrait(pl.Identity, "Mutant")).ToList();
            if (eligible.Count == 0) return;
            // 구간33 A5 — 이미 [[훈련]]이 붙은 동료에게는 장착할 수 없음을 알린다(Max 1 TRAINING).
            if (ally.Attachments.Any(a => a.Def != null && a.Def.Kind == CardType.Upgrade && HasTrait(a, "Training")))
            {
                Say($"데인저 룸: {ally.Name}에게는 이미 [[훈련]] 업그레이드가 장착되어 있어 장착할 수 없습니다.");
                return;
            }
            Func<PlayerState, List<Card>> trainingOf = pl =>
                pl.Deck.Concat(pl.Discard).Where(c => c.Def != null && c.Def.Kind == CardType.Upgrade && HasTrait(c, "Training")).ToList();
            var canTrigger = eligible.Where(pl => trainingOf(pl).Count > 0).ToList();
            if (canTrigger.Count == 0)
            {
                Say("데인저 룸: 발동할 수 있는 플레이어의 덱·버린 더미에 [[훈련]] 업그레이드가 없습니다.");
                return;
            }
            PlayerState trigger = canTrigger[0];
            if (canTrigger.Count > 1)
            {
                var pw = new ChoicePrompt
                {
                    Title = room.Name,
                    Message = "데인저 룸을 발동할 플레이어를 고르세요. (그 플레이어의 덱·버린 더미에서 [[훈련]] 업그레이드를 탐색합니다)",
                    PreviewCode = "33021",
                    CancelLabel = "넘어간다"
                };
                foreach (PlayerState pl in canTrigger) pw.Add($"{pl.Label} {Josa.Iga(pl.AlterDef.Ko)} 발동한다", pl);
                int wi = Choose(pw);
                if (wi < 0 || wi >= pw.Options.Count) return;
                trigger = pw.Options[wi].Tag as PlayerState ?? trigger;
            }
            var candidates = trainingOf(trigger);
            var pr = new ChoicePrompt
            {
                Title = room.Name,
                Message = $"[[엑스맨]] 동료가 등장했습니다. {Josa.Iga(trigger.Label)} 데인저 룸을 소진해 [[훈련]] 업그레이드를 그 동료에게 장착할까요?",
                PreviewCode = "33021",
                CancelLabel = "넘어간다"
            };
            pr.Add("소진하고 장착한다");
            if (Choose(pr) != 0) return;
            Card up = candidates.Count == 1 ? candidates[0] : PickCharacter("데인저 룸 — 장착할 훈련", candidates);
            if (up == null) { Shuffle(trigger.Deck); return; }   // v3.15.18 — 33021 탐색(RRG p.39)
            trigger.Deck.Remove(up);
            trigger.Discard.Remove(up);
            ResetCard(up);
            room.Exhausted = true;
            up.Zone = Zone.Play;
            up.Host = ally;
            ally.Attachments.Add(up);
            Say($"데인저 룸: {Josa.QEul(up.Name)} {ally.Name}에게 장착합니다.");
            Shuffle(trigger.Deck);
            RefreshGrantedTraits();
            Ui.Refresh();
        }

        /// <summary>조종 중인 [[엑스맨]] 캐릭터(아이덴티티 포함).</summary>
        public List<Card> W63XMenCharacters()
        {
            var list = new List<Card>();
            if (Identity != null && HasTrait(Identity, "X-Men")) list.Add(Identity);
            list.AddRange(Play.Where(c => c.Def != null && c.Def.Kind == CardType.Ally && HasTrait(c, "X-Men")));
            return list;
        }

        /// <summary>
        /// 팀워크(33017·59021) — 기본 공격·저지 능력을 사용할 때 동료를 소진해 같은 능력치를 더한다.
        /// value 에 더한 값을 돌려준다.
        /// </summary>
        public int W63OfferTeamwork(int value, bool attack)
        {
            if (GameEnded || Form != Form.Hero) return value;
            // 팀워크(06032·33017·59021)는 장수 제한이 없어 같은 기본 능력에 여러 장을 각각 쓸 수 있다.
            while (!GameEnded)
            {
            // 전수 검사 고장 — 재판 59021이 별칭 목록에서 빠져 제안이 뜨지 않았다.
            // 33017과 같은 문구라 공격·저지 모두 여기서 처리한다(06032 저지 분기와 구분).
            Card tw = Hand.FirstOrDefault(c => c.Def != null &&
                (c.Def.Code == "33017" || c.Def.Code == "59021"));
            // v3.14.3 — 토르의 팀워크(06032)는 기본 저지에서도 같은 효과를 낸다.
            //   (공격 쪽은 OfferWave1BAttackInterrupts 가 이미 맡으므로 여기서는 저지만 처리한다.)
            if (tw == null && !attack) tw = Hand.FirstOrDefault(c => c.Def != null && c.Def.Code == "06032");
            if (tw == null || !CanAfford(ComputeCost(tw.Def))) return value;
            var allies = Play.Where(c => c.Def != null && c.Def.Kind == CardType.Ally && !c.Exhausted).ToList();
            if (allies.Count == 0) return value;
            var p = new ChoicePrompt
            {
                Title = tw.Name,
                Message = attack
                    ? "팀워크: 동료 1명을 소진해 그 동료의 공격력을 이번 기본 공격에 더할까요?"
                    : "팀워크: 동료 1명을 소진해 그 동료의 저지를 이번 기본 저지에 더할까요?",
                PreviewCode = tw.Def.Code,
                Mode = ChoiceMode.Interrupt,
                CancelLabel = "넘어간다"
            };
            p.Add("사용한다 — 동료 1명 소진", tw);
            if (Choose(p) != 0) return value;
            Card ally = allies.Count == 1 ? allies[0] : PickCharacter("팀워크 — 소진할 동료", allies);
            if (ally == null) return value;
            int add = attack ? AllyAtk(ally) : AllyThw(ally);
            int cost = ComputeCost(tw.Def);
            if (cost > 0 && !MtsPayAndDiscard(tw, "팀워크", cost)) return value;
            if (cost <= 0 && Hand.Contains(tw)) { ConsumeOneShotDiscounts(tw); DiscardFromHand(tw); }
            ally.Exhausted = true;
            Say($"팀워크: {ally.Name} 소진 → {(attack ? "공격" : "저지")} +{add} ({(attack ? "공격력" : "저지")} {value} → {value + add})");
            Ui.Refresh();
            value += add;
            }
            return value;
        }

        // ══════════════════════════════════════════════════════ 팀업

        /// <summary>
        /// 팀업 카드의 두 캐릭터가 모두 플레이에 있는가(아이덴티티 또는 동료).
        /// 2026-12-24 전수 수정 — cards.json 본문 "Team-Up (" 36장 전부에 케이스가 있다.
        /// 예전에는 케이스 없는 팀업 카드가 default true라 조건 없이 써졌다
        /// (군집 전술 12020/13020 제보 · 타노스의 딸들 22022 · 둘이서 세상을 마주하다 23024 ·
        ///  미녀와 도둑 37019/38020 · 슈퍼 스파이들 50024 — 50024는 히어로 형태 검사만 있었다).
        /// 다른 곳에서 검사하던 카드(동식물 16020/16048 PlayerActions · 어린 사랑 27019/27050
        /// SmPlayBlock · 비상하는 마음 41020/42021 W73 · 팬서의 심장 51025 W95 · 오래된 라이벌
        /// 59026 W106 · 악마와의 춤 60031/63027 W111/W116 · 악을 보지도 듣지도 말라 60055 W111 ·
        /// 깨지지 않는 유대 61027/62024 W114/W115)도 여기 케이스를 둬서 이 함수가 36장 전부에
        /// 대해 참/거짓을 제대로 답하게 했다. 형태 제한(비상하는 마음의 엔젤 형태, 팬서의 심장의
        /// 양쪽 히어로 형태 등)은 기존 검사가 그대로 추가로 건다 — 여기는 형태 무관 캐릭터 존재만 본다.
        /// 동료 코드는 cards.json에서 이름(en)이 같은 동료 전부다(부제가 다른 판본 포함 —
        /// 행크 핌 앤트맨 12011, 재닛 반 다인 와스프 13012, 제인 포스터 토르 13011 등).
        /// </summary>
        public bool W63TeamUpCharactersInPlay(string code)
        {
            switch (code)
            {
                case "12020":
                case "13020":
                    // 군집 전술 — 앤트맨 12001a/동료 13002·12011 · 와스프 13001a/동료 12002·13012·29034.
                    return (W63CharacterInPlay("12001a", "13002") || W63CharacterInPlay(null, "12011")) &&
                           (W63CharacterInPlay("13001a", "12002") || W63CharacterInPlay(null, "13012") ||
                            W63CharacterInPlay(null, "29034"));
                case "14018":
                case "15018":
                    // 웨이브2 재검사 — 질서와 혼돈 팀업(퀵실버와 스칼렛 위치).
                    return W63CharacterInPlay("14001a", "15002") &&
                           (W63CharacterInPlay("15001a", "14002") || W63CharacterInPlay(null, "58014"));
                case "16020":
                case "16048":
                    // 식물군과 동물군 — 그루트 16001a/동료 16047 · 로켓 라쿤 16029a/동료 16019.
                    return W63CharacterInPlay("16001a", "16047") && W63CharacterInPlay("16029a", "16019");
                case "22022":
                    // 타노스의 딸들 — 가모라 18001a/동료 22002·19020 · 네뷸라 22001a/동료 18002.
                    return (W63CharacterInPlay("18001a", "22002") || W63CharacterInPlay(null, "19020")) &&
                           W63CharacterInPlay("22001a", "18002");
                case "23024":
                    // 둘이서 세상을 마주하다 — 아이언맨 01029a/동료 23002·09039 · 워 머신 23001a/동료 01030·04020.
                    return (W63CharacterInPlay("01029a", "23002") || W63CharacterInPlay(null, "09039")) &&
                           (W63CharacterInPlay("23001a", "01030") || W63CharacterInPlay(null, "04020"));
                case "27019":
                case "27050":
                    // 어린 사랑 — 그웬 스테이시 27001a/동료 27048 · 마일스 모랄레스 27030a/동료 27011·13019.
                    return W63CharacterInPlay("27001a", "27048") &&
                           (W63CharacterInPlay("27030a", "27011") || W63CharacterInPlay(null, "13019"));
                case "32021":
                case "32050":
                    return (W63CharacterInPlay("32001a", "32048") || W63CharacterInPlay(null, "35021") ||
                            W63CharacterInPlay(null, "45031")) &&
                           (W63CharacterInPlay("32030a", "32002") || W63CharacterInPlay(null, "46019"));
                case "33023":
                case "34023":
                    return (W63CharacterInPlay("33001a", "34003") || W63CharacterInPlay(null, "49015")) &&
                           (W63CharacterInPlay("34001a", "33002") || W63CharacterInPlay(null, "49014"));
                case "34035":
                    // 소울 시스터즈 — 피닉스 34001a · 스톰 36001a/동료 34021.
                    return (W63CharacterInPlay("34001a", "33002") || W63CharacterInPlay(null, "49014")) &&
                           W63CharacterInPlay("36001a", "34021");   // 구간33 E3 — 피닉스 동료도 팀업 캐릭터
                case "35023":
                    // v3.13 패스트볼 스페셜 — 콜로서스와 울버린(아이덴티티 또는 동료).
                    return (W63CharacterInPlay("32001a", "32048") || W63CharacterInPlay(null, "35021") ||
                            W63CharacterInPlay(null, "45031")) &&
                           (W63CharacterInPlay("35001a", "32041") || W63CharacterInPlay(null, "47002"));
                case "37019":
                case "38020":
                    // 미녀와 도둑 — 갬빗 37001a/동료 38003·48021 · 로그 38001a/동료 37002·48012.
                    return (W63CharacterInPlay("37001a", "38003") || W63CharacterInPlay(null, "48021")) &&
                           (W63CharacterInPlay("38001a", "37002") || W63CharacterInPlay(null, "48012"));
                case "40026":
                case "44031":
                    // 웨이브7 검수·감사 B — 프레너미 팀업(케이블 40001a/동료 44002·45011 · 데드풀 44001a/동료 40024).
                    return (W63CharacterInPlay("40001a", "44002") || W63CharacterInPlay(null, "45011")) &&
                           W63CharacterInPlay("44001a", "40024");
                case "41020":
                case "42021":
                    // 비상하는 마음 — 엔젤 42001a/동료 41003·33019 · 사일록 41001a/동료 42002·35013.
                    // 엔젤 형태 제한은 W73SoaringHeartsBlock이 추가로 건다.
                    return (W63CharacterInPlay("42001a", "41003") || W63CharacterInPlay(null, "33019")) &&
                           (W63CharacterInPlay("41001a", "42002") || W63CharacterInPlay(null, "35013"));
                case "47022":
                    // 주빌리 팩 검수 — 뜻밖의 콤비 팀업(주빌리 47001a/동료 35003·32088b · 울버린 35001a/동료 47002·32041).
                    return (W63CharacterInPlay("47001a", "35003") || W63CharacterInPlay(null, "32088b")) &&
                           (W63CharacterInPlay("35001a", "47002") || W63CharacterInPlay(null, "32041"));
                case "50024":
                    // 슈퍼 스파이들 — 마리아 힐 50001a/동료 50036·01067 · 닉 퓨리 50034a/동료 50002·01084·08019.
                    return (W63CharacterInPlay("50001a", "50036") || W63CharacterInPlay(null, "01067")) &&
                           (W63CharacterInPlay("50034a", "50002") || W63CharacterInPlay(null, "01084") ||
                            W63CharacterInPlay(null, "08019"));
                case "51025":
                    // 팬서의 심장 — 블랙 팬서/티찰라 01040a/동료 51002·23012 · 블랙 팬서/슈리 51001a/동료 01041.
                    // 구간51 P1 — 일상 형태 아이덴티티도 제목/부제 일치로 센다(W95PlayBlock도 이 표를 쓴다).
                    return (W63CharacterInPlay("01040a", "51002") || W63CharacterInPlay(null, "23012")) &&
                           W63CharacterInPlay("51001a", "01041");
                case "52024":
                    // Wave 9 — 탐사 보도 팀업(신디 문 52001a/동료 27010 · 피터 파커 01001a/동료 27049·52022·04045).
                    return W63CharacterInPlay("52001a", "27010") &&
                           (W63CharacterInPlay("01001a", "27049") || W63CharacterInPlay(null, "52022") ||
                            W63CharacterInPlay(null, "04045"));
                case "54022":
                    // Wave 9 — 슈퍼 솔저스(캡틴 아메리카 03001a/동료 54012·21011 · 윈터 솔저 54001a/동료 08002·53035).
                    return (W63CharacterInPlay("03001a", "54012") || W63CharacterInPlay(null, "21011")) &&
                           (W63CharacterInPlay("54001a", "08002") || W63CharacterInPlay(null, "53035"));
                case "54023":
                    // Wave 9 — 겨울, 과부, 병사, 스파이(블랙 위도우 08001a/동료 54003·01075 · 윈터 솔저 54001a/동료 08002·53035).
                    return (W63CharacterInPlay("08001a", "54003") || W63CharacterInPlay(null, "01075")) &&
                           (W63CharacterInPlay("54001a", "08002") || W63CharacterInPlay(null, "53035"));
                case "59026":
                    // 오래된 라이벌 — 헤라클레스 59001a/동료 06011 · 토르 06001a/동료 59020·25013·13011.
                    return W63CharacterInPlay("59001a", "06011") &&
                           (W63CharacterInPlay("06001a", "59020") || W63CharacterInPlay(null, "25013") ||
                            W63CharacterInPlay(null, "13011"));
                case "60031":
                case "63027":
                    // 악마와의 춤 — 데어데블 60001a/동료 60039·63005·01058·31014 · 엘렉트라 63001a/동료 60007·04100.
                    return (W63CharacterInPlay("60001a", "60039") || W63CharacterInPlay(null, "63005") ||
                            W63CharacterInPlay(null, "01058") || W63CharacterInPlay(null, "31014")) &&
                           (W63CharacterInPlay("63001a", "60007") || W63CharacterInPlay(null, "04100"));
                case "60055":
                    // 악을 보지도 듣지도 말라 — 데어데블 60001a/동료 60039·63005·01058·31014 · 에코 60037a/동료 61038.
                    return (W63CharacterInPlay("60001a", "60039") || W63CharacterInPlay(null, "63005") ||
                            W63CharacterInPlay(null, "01058") || W63CharacterInPlay(null, "31014")) &&
                           W63CharacterInPlay("60037a", "61038");
                case "61027":
                case "62024":
                    // 깨지지 않는 유대 — 제시카 존스 61001a/동료 62002·01059 · 루크 케이지 62001a/동료 61003·01076·64022.
                    return (W63CharacterInPlay("61001a", "62002") || W63CharacterInPlay(null, "01059")) &&
                           (W63CharacterInPlay("62001a", "61003") || W63CharacterInPlay(null, "01076") ||
                            W63CharacterInPlay(null, "64022"));
                case "62023":
                case "64024":
                    // Wave 11 구간 E·G — 파워 맨과 아이언 피스트(아이언 피스트 64001a/동료 64014·09014·62012 · 루크 케이지 62001a/동료 64022·01076·61003).
                    return (W63CharacterInPlay("64001a", "64014") || W63CharacterInPlay(null, "09014") ||
                            W63CharacterInPlay(null, "62012")) &&
                           (W63CharacterInPlay("62001a", "64022") || W63CharacterInPlay(null, "01076") || W63CharacterInPlay(null, "61003"));
                default:
                    // 팀업 카드인데 케이스가 없으면 막는다 — 새 팀업 카드가 조건 없이
                    // 써지는 사고(군집 전술 제보)를 다시 만들지 않기 위해서다.
                    // 팀업이 아닌 코드는 이 함수와 무관하므로 true(기존 호출 V193 15018 ·
                    // Wave96 52024 · Wave6Cards 32021/32050은 전부 케이스가 있어 영향 없음).
                    return !DeckRules.IsTeamUpCard(code);
            }
        }

        /// <summary>그 캐릭터가 플레이에 있는가 — 아이덴티티 코드 또는 동료 코드.</summary>
        private bool W63CharacterInPlay(string heroCode, string allyCode)
        {
            // HeroIs — 3면 영웅(앤트맨·와스프)은 자이언트 면에서 HeroDef가 12001c/13001c로
            // 바뀌므로 타이니 면 코드로도 맞아야 한다. 일상/히어로 형태는 가리지 않는다.
            if (!string.IsNullOrEmpty(heroCode) && Active != null && Active.HeroIs(heroCode)) return true;
            if (!string.IsNullOrEmpty(allyCode) && Play.Any(c => c.Def != null && c.Def.Code == allyCode)) return true;
            // 2인 — 다른 플레이어의 아이덴티티·동료도 센다.
            if (PlayerCount > 1)
            {
                foreach (PlayerState p in PlayersInPlayerOrder())
                {
                    if (p == Active || p.Defeated) continue;
                    if (!string.IsNullOrEmpty(heroCode) && p.HeroIs(heroCode)) return true;
                    if (!string.IsNullOrEmpty(allyCode) && p.Play != null && p.Play.Any(c => c.Def != null && c.Def.Code == allyCode)) return true;
                }
            }
            return false;
        }

        /// <summary>팀업 카드의 플레이 제한 안내(없으면 null).</summary>
        public string W63TeamUpPlayBlock(CardDef def)
        {
            if (def == null) return null;
            string names = DeckRules.TeamUpNames(def.Code);
            if (string.IsNullOrEmpty(names)) return null;
            if (!W63TeamUpCharactersInPlay(def.Code))
                return $"{def.Ko}: 팀업 — {Josa.Iga(names)} 모두 플레이 영역에 있어야 합니다.";
            return null;
        }

        // ══════════════════════════════════════════════════════ 피해 보정 · 방어

        /// <summary>약점 공략(33005) — 장착된 적이 공격으로 받는 피해 +1.</summary>
        public int W63ExploitWeaknessBonus(Card target)
        {
            if (target == null) return 0;
            return target.Attachments.Any(a => a.Def != null && a.Def.Code == "33005" && !IsTextBlanked(a)) ? 1 : 0;
        }

        /// <summary>제압(33034) -2 · 숙련된 방어(33006) -1 — 장착된 적의 공격력 감소.</summary>
        public int W63MinionAtkBonus(Card minion)
        {
            if (minion == null) return 0;
            int v = 0;
            if (minion.Attachments.Any(a => a.Def != null && a.Def.Code == "33034" && !IsTextBlanked(a))) v -= 2;
            // 웨이브6 검수 — 숙련된 방어(-1 ATK)가 미구현이었다.
            if (minion.Attachments.Any(a => a.Def != null && a.Def.Code == "33006" && !IsTextBlanked(a))) v -= 1;
            return v;
        }

        /// <summary>협공(33016) — 장착된 하수인을 공격하는 동료의 결과 피해 -1.</summary>
        public int W63AllyConseqReduction(Card ally, Card target)
        {
            if (target == null) return 0;
            return target.Attachments.Any(a => a.Def != null && a.Def.Code == "33016" && !IsTextBlanked(a)) ? 1 : 0;
        }

        /// <summary>
        /// 염동 방패(34007) — 적의 공격 피해를 대신 받는다. 처리했으면 true.
        /// (DealDamage 맨 앞에서 부른다 — 적 공격 중에만.)
        /// </summary>
        public bool W63TryTelekineticShield(Card target, int amount)
        {
            if (target == null || amount <= 0 || !W6InEnemyAttack) return false;
            if (target.Tough) return false;   // 강인함이 대신 받기보다 먼저 막는다
            Card shield = target.Attachments.FirstOrDefault(a => a.Def != null && a.Def.Code == "34007" && !IsTextBlanked(a));
            if (shield == null) return false;
            shield.Damage += amount;
            Say($"염동 방패: 피해 {amount}점을 대신 받습니다. ({shield.Damage}/5)");
            Ui.Animate(AnimKind.Flash, shield.Uid, null);
            if (shield.Damage >= 5)
            {
                target.Attachments.Remove(shield);
                shield.Host = null;
                var owner = shield.Owner ?? Active;
                CardDef orig = shield.Def;
                ResetCard(shield);
                shield.Zone = Zone.Discard;
                owner.Discard.Add(shield);
                Say($"염동 방패: 피해 5점 이상을 받아 버립니다. ({orig.Ko})");
                Ui.Animate(AnimKind.Destroy, null, orig.Code);
            }
            Ui.Refresh();
            return true;
        }

        /// <summary>잿더미에서의 부활(34006) — 패배 대신 되살아난다. 처리했으면 true.</summary>
        public bool W63TryRiseFromTheAshes()
        {
            if (GameEnded) return false;
            Card rise = Play.FirstOrDefault(c => c.Def != null && c.Def.Code == "34006" && !IsTextBlanked(c));
            if (rise == null) return false;
            // 웨이브6 재검사(34) — 강제 난입이 아니라 선택 난입이다.
            var pr = new ChoicePrompt
            {
                Title = rise.Name,
                Message = "패배하는 대신 잿더미에서의 부활을 게임에서 제거하고 인쇄된 체력으로 돌아올까요?",
                PreviewCode = "34006",
                CancelLabel = "쓰지 않는다"
            };
            pr.Add("난입 사용 — 부활한다");
            if (Choose(pr) != 0) return false;
            Play.Remove(rise);
            rise.Host = null;
            CardDef orig = rise.Def;
            ResetCard(rise);
            rise.Zone = Zone.Removed;
            RemovedFromGame.Add(rise);
            if (Identity != null)
            {
                // 구간33 A1 — 최대 체력이 아니라 인쇄 체력까지만 회복한다
                //   (명예 엑스맨 등으로 최대 체력이 늘어난 경우 차이만큼 피해가 남는다).
                int printedHp = HeroDef != null ? HeroDef.Hp : Identity.MaxHp;
                Identity.Damage = Math.Max(0, Identity.MaxHp - printedHp);
                TryReady(Identity, "카드 효과");   // 구간12 — 11016 등 준비 대체·금지 적용
            }
            // 피닉스 포스의 파워 카운터를 모두 제거한다(0이 되면 해방으로 뒤집힌다 — 카드 지시대로).
            Card f = W63ForceFront;
            if (f != null)
            {
                int n = f.Counters;
                if (n > 0) W63RemovePower(n);
            }
            Say($"잿더미에서의 부활: 패배 대신 {Josa.Iga(HeroName)} 인쇄된 체력으로 돌아옵니다. ({orig.Ko})");
            Ui.Animate(AnimKind.BigBanner, null, "잿더미에서의 부활!");
            Ui.Sound(SoundKind.Transform);
            RecalcIdentity();
            Ui.Refresh();
            return true;
        }

        // ══════════════════════════════════════════════════════ 적 활성화 보조

        /// <summary>유전자 치료(33030)가 장착된 적인가 — 공격이 압살·관통을 얻는다.</summary>
        public bool W63HasGeneTherapy(Card enemy) =>
            enemy != null && enemy.Attachments.Any(a => a.Def != null && a.Def.Code == "33030" && !IsTextBlanked(a));   // 구간33 본문 무효

        /// <summary>유전자 치료 — 공격이 끝나면 버린다.</summary>
        public void W63AfterEnemyAttackGeneTherapy(Card enemy)
        {
            if (enemy == null) return;
            Card gt = enemy.Attachments.FirstOrDefault(a => a.Def != null && a.Def.Code == "33030");
            if (gt == null) return;
            enemy.Attachments.Remove(gt);
            gt.Host = null;
            ResetCard(gt);
            ToEncounterDiscard(gt);
            Say("유전자 치료: 공격이 끝나 카드를 버립니다.");
        }

        /// <summary>정신 마비(34008) — 장착된 하수인은 활성화할 수 없다.</summary>
        public bool W63CannotActivate(Card minion) =>
            minion != null && minion.Attachments.Any(a => a.Def != null && a.Def.Code == "34008" && !IsTextBlanked(a));

        // ══════════════════════════════════════════════════════ 형태 전환 반응

        /// <summary>형태가 바뀐 뒤 — 정신 마비(34008)를 버린다(일상으로 전환했을 때).</summary>
        public void W63AfterFormChanged()
        {
            if (GameEnded || Form != Form.AlterEgo || !IsPhoenix) return;   // 웨이브6 재검사(34) — 피닉스가 일상으로 바꿀 때만
            foreach (Card m in Minions.ToList())
            {
                Card mp = m.Attachments.FirstOrDefault(a => a.Def != null && a.Def.Code == "34008");
                if (mp == null) continue;
                m.Attachments.Remove(mp);
                mp.Host = null;
                var owner = mp.Owner ?? Active;
                CardDef orig = mp.Def;
                ResetCard(mp);
                mp.Zone = Zone.Discard;
                owner.Discard.Add(mp);
                Say($"정신 마비: 일상 형태로 전환해 {Josa.QEul(orig.Ko)} 버립니다.");
            }
        }

        /// <summary>기본 회복을 한 뒤 — 진 그레이의 [star] 반응(파워 카운터 +1).</summary>
        public void W63AfterBasicRecover()
        {
            if (GameEnded || !IsPhoenix) return;
            if (Identity != null && IsTextBlanked(Identity)) return;   // 구간33 — 진 그레이 반응 본문 무효
            if (W63ForceFront == null) return;
            // 웨이브6 재검사(34) — 선택 반응이다.
            var pr2 = new ChoicePrompt
            {
                Title = "진 그레이",
                Message = "기본 회복을 했습니다. 피닉스 포스에 파워 카운터 1개를 놓을까요?",
                PreviewCode = "34001b",
                CancelLabel = "넘어간다"
            };
            pr2.Add("반응 사용 — 파워 카운터 1개");
            if (Choose(pr2) != 0) return;
            Say("진 그레이: 기본 회복을 해 피닉스 포스에 파워 카운터 1개를 놓습니다.");
            W63PlacePower(1);
        }

        // ══════════════════════════════════════════════════════ 정신 지배 (34009)

        /// <summary>
        /// 정신 지배 — 하수인을 텍스트가 비어 있는 [[지배됨]] 동료로 만든다.
        /// 저지는 인쇄된 암약 수치, 공격·저지 뒤 결과 피해 1.
        /// </summary>
        public Card W63ConvertMinionToAlly(Card minion, string sourceName = "정신 지배")   // 구간35 — 카르마 로그 출처 구분
        {
            if (minion == null || minion.Def == null) return null;
            CardDef orig = minion.Def;
            var allyDef = new CardDef
            {
                Code = orig.Code,
                Ko = orig.Ko,
                En = orig.En,
                Set = orig.Set,
                Kind = CardType.Ally,
                Faction = orig.Faction,
                Cost = orig.Cost,
                Atk = orig.Atk,
                Thw = orig.Sch,
                Def = 0,
                Hp = orig.Hp,
                Rec = 0,
                Sch = 0,
                Text = "",
                TextEn = "",
                Traits = (orig.Traits ?? "").Trim(),
                AtkConseq = 1,
                ThwConseq = 1,
                DeckLimit = 1,
                RuntimeOnly = true
            };
            minion.OriginalDef = orig;
            minion.Def = allyDef;
            minion.MaxHp = orig.Hp;
            minion.Damage = Math.Min(minion.Damage, minion.MaxHp);
            minion.EngagedWith = null;
            minion.FaceDown = false;
            Minions.Remove(minion);
            minion.Zone = Zone.Play;
            minion.Owner = Active;
            Play.Add(minion);
            if (!minion.GrantedTraits.Contains("Controlled")) minion.GrantedTraits.Add("Controlled");
            Say($"{sourceName}: {orig.Ko}의 조종권을 얻습니다. (텍스트 없는 [[지배됨]] 동료 · 저지 {orig.Sch})");
            EnforceAllyLimitAfterPlay(minion);   // 웨이브6 재검사(34) — 지배한 동료도 동료 한도를 센다
            RefreshGrantedTraits();
            Ui.Refresh();
            return minion;
        }

        /// <summary>구간33 A2 — 정신 지배(34009) 자체가 플레이를 떠나면 호스트는 하수인으로 돌아간다.
        /// 호스트가 함께 떠나는 경로(DiscardAttachmentsOf)는 호스트 연결이 먼저 끊겨 여기 걸리지 않는다.</summary>
        public void W63BeforeDiscardFromPlay(Card c)
        {
            if (c == null || c.Def == null || c.Def.Code != "34009") return;
            Card host = c.Host;
            if (host == null || host.OriginalDef == null) return;
            PlayerState controller = host.Owner;
            foreach (PlayerState p in PlayersInPlayerOrder()) p.Play.Remove(host);
            host.Attachments.Remove(c);
            c.Host = null;
            CardDef orig = host.OriginalDef;
            host.Def = orig;
            host.OriginalDef = null;
            host.GrantedTraits.Remove("Controlled");
            host.MaxHp = orig.Hp;
            host.Zone = Zone.Play;
            host.Owner = null;
            host.EngagedWith = controller != null && !controller.Defeated ? controller : Active;
            if (!Minions.Contains(host)) Minions.Add(host);
            Say($"정신 지배가 플레이를 떠나 {Josa.Eun(host.Name)} 하수인으로 돌아갑니다.");
            RefreshGrantedTraits();
            Ui.Refresh();
        }

        /// <summary>지배된 동료가 격파·버려졌을 때 원본 카드의 버린 더미로 보낸다.
        /// 부착물(정신 지배 자체 포함)은 먼저 버린다 — 안 그러면 ResetCard가
        /// Attachments를 비워 증발한다(봇 검수).
        /// 전사한 전사 등으로 플레이어 동료가 하수인이 됐다가 정신 지배로 다시
        /// 동료가 된 경우(밴시 34014) 원본은 플레이어 카드라 소유자 버린 더미로
        /// 가야 한다 — 조우 버린 더미에 넣으면 재섞여 조우 덱에서 공개된다
        /// (봇 전 조합 잔여 이상, 피닉스 vs 헬라 seed 3130231).</summary>
        public void W63DiscardControlledAlly(Card ally)
        {
            if (ally == null) return;
            CardDef orig = ally.OriginalDef ?? ally.Def;
            PlayerState owner = ally.Owner;
            DiscardAttachmentsOf(ally, "정신 지배");
            RemoveCardFromAllZones(ally);
            ResetCard(ally);   // OriginalDef 복원 포함
            ally.AsMinion = false;
            ally.FaceDown = false;
            if (orig != null && orig.Faction != Faction.Encounter && !IsCampaignAllyCard(orig))
            {
                PlayerState dest = owner != null && Players.Contains(owner) ? owner : Active;
                ally.Zone = Zone.Discard;
                if (dest != null && !dest.Discard.Contains(ally)) dest.Discard.Add(ally);
                Say($"{Josa.QEun(orig.Ko)} 소유자 버린 카드 더미로 갑니다.");
            }
            else
            {
                ally.Zone = Zone.EncounterDiscard;
                if (!EncounterDiscard.Contains(ally)) EncounterDiscard.Add(ally);
                Say($"{Josa.QEun(orig.Ko)} 조우 버린 카드 더미로 갑니다.");
            }
        }
    }
}
