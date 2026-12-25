using System;
using System.Collections.Generic;
using System.Linq;

namespace MarvelChampionsPC.Engine
{
    /// <summary>
    /// Wave 11 구간 A — Fear No Evil 영웅부(60001~60064) 카드별 효과.
    /// 공용 상태·반응 훅은 Wave111.cs, 등록은 Cards/Handlers/Wave111Handlers.cs.
    /// 추가 훅: PlayerActions.cs PlayCardCore 시작에
    ///   if (W111TryPhotographic(card)) return;   // 사진 기억 반사(60040a/b/c) 손에서 버려 플레이
    /// </summary>
    public sealed partial class Game
    {
        // ══════════════════════════════════════════════ 이벤트

        public void W111ResolveEvent(Card card, PaymentResult pay)
        {
            if (card == null || card.Def == null || GameEnded) return;
            switch (card.Def.Code)
            {
                case "60008": // 반대 신문 — 피해 3 + 장착 업그레이드마다 1 추가 가능
                {
                    Card t = PickEnemy("반대 신문 — 피해 3");
                    if (t != null)
                    {
                        int ups = t.Attachments.Count(a => a.Def != null &&
                            a.Def.Kind == CardType.Upgrade);
                        int dmg = 3;
                        if (ups > 0 && W111Ask("반대 신문",
                                t.Name + "에게 업그레이드가 " + ups + "장 장착되어 있습니다. 피해 " +
                                ups + "점을 추가로 주겠습니까?",
                                "60008", "추가 피해를 준다"))
                            dmg += ups;
                        Say("반대 신문: " + t.Name + "에게 피해 " + dmg + "점");
                        Ui.Animate(AnimKind.HeroStrike, t.Uid, dmg.ToString());
                        DealDamage(t, dmg, false, "반대 신문", true);
                    }
                    break;
                }
                case "60009": // 증언 청취 — 감각 업그레이드 무료 플레이 가능 + 위협 2 제거
                {
                    PlayerState dd = W111DaredevilPlayer() ?? Active;
                    if (W111SenseDeck(dd).Count > 0 &&
                        W111Ask("증언 청취",
                                "[[감각]] 덱에서 업그레이드 1장을 골라 자원 비용을 무시하고 플레이하겠습니까?",
                                "60009", "플레이한다"))
                        W111ChooseSenseAndPlay(dd, true, "증언 청취", true);
                    if (!GameEnded)
                    {
                        Card sch = PickSchemeForThreatRemoval(2);
                        if (sch != null)
                            RemoveThreat(sch, 2, "증언 청취", ThreatRemovalSource.HeroThwart);
                    }
                    break;
                }
                case "60010": // 살아있는 거짓말 탐지기 — 위협 2 + 장착 업그레이드마다 1 추가 가능
                {
                    Card sch = PickSchemeForThreatRemoval(2);
                    if (sch != null)
                    {
                        int ups = sch.Attachments.Count(a => a.Def != null &&
                            a.Def.Kind == CardType.Upgrade);
                        int amount = 2;
                        if (ups > 0 && W111Ask("살아있는 거짓말 탐지기",
                                sch.Name + "에 업그레이드가 " + ups + "장 장착되어 있습니다. 위협 " +
                                ups + "개를 추가로 제거하겠습니까?",
                                "60010", "추가로 제거한다"))
                            amount += ups;
                        RemoveThreat(sch, amount, "살아있는 거짓말 탐지기", ThreatRemovalSource.HeroThwart);
                    }
                    break;
                }
                case "60011": // 난장판 — 각 적에게 장착 업그레이드마다 피해 2(비행이면 3)
                {
                    bool aerial = Identity != null && HasTrait(Identity, "Aerial");
                    int per = aerial ? 3 : 2;
                    foreach (Card foe in Enemies.ToList())
                    {
                        if (GameEnded) break;
                        int ups = foe.Attachments.Count(a => a.Def != null &&
                            a.Def.Kind == CardType.Upgrade);
                        if (ups <= 0) continue;
                        int dmg = per * ups;
                        Say("난장판: " + foe.Name + "에게 피해 " + dmg + "점 (업그레이드 " + ups + "장)");
                        DealDamage(foe, dmg, false, "난장판", true);
                    }
                    break;
                }
                case "60023": // 적을 알라 — 위협 1 제거, 위협 1 제거
                    for (int i = 0; i < 2 && !GameEnded; i++)
                    {
                        Card sch = PickSchemeForThreatRemoval(1, $"{i + 1}/2");
                        if (sch == null) break;
                        RemoveThreat(sch, 1, "적을 알라", ThreatRemovalSource.HeroThwart);
                    }
                    break;
                case "60041": // 녹화 영상 연구 — 아무 버린 더미에서 성향/기본 이벤트나 사진 기억 반사
                {
                    var cands = new List<Card>();
                    foreach (PlayerState p in Players.Where(x => x != null))
                        cands.AddRange(p.Discard.Where(c => c.Def != null &&
                            (W111IsAspectOrBasicEvent(c.Def) ||
                             c.Def.Code == "60040a" || c.Def.Code == "60040b" || c.Def.Code == "60040c")));
                    if (cands.Count == 0)
                    {
                        Say("녹화 영상 연구: 버린 더미에 찾을 카드가 없습니다.");
                        break;
                    }
                    Card pick = cands.Count == 1 ? cands[0]
                        : PickCharacter("녹화 영상 연구 — 손에 넣을 카드", cands);
                    if (pick != null)
                    {
                        foreach (PlayerState p in Players.Where(x => x != null))
                            p.Discard.Remove(pick);
                        ResetCard(pick);
                        pick.Zone = Zone.Hand;
                        pick.Owner = Active;
                        Hand.Add(pick);
                        Say("녹화 영상 연구: " + Josa.Eul(pick.Name) + " 손에 넣습니다.");
                    }
                    break;
                }
                case "60048": // 1인 군대 — 히어로 준비
                    if (Identity != null)
                    {
                        TryReady(Identity, "1인 군대", Active);
                        Say("1인 군대: 히어로를 준비시킵니다.");
                    }
                    break;
                case "60050": // 위험을 무릅쓰고 — DEF만큼 피해 + 위협 제거
                {
                    int x = Math.Max(0, HeroDef_);
                    Card foe = PickEnemy("위험을 무릅쓰고 — 피해 " + x);
                    if (foe != null && x > 0)
                    {
                        Say("위험을 무릅쓰고: " + foe.Name + "에게 피해 " + x + "점");
                        DealDamage(foe, x, false, "위험을 무릅쓰고", true);
                    }
                    if (!GameEnded)
                    {
                        Card sch = PickSchemeForThreatRemoval(x);
                        if (sch != null && x > 0)
                            RemoveThreat(sch, x, "위험을 무릅쓰고", ThreatRemovalSource.HeroThwart);
                    }
                    break;
                }
                case "60055": // 악을 보지도 듣지도 말라 — 2개 선택(중복 가능)
                    for (int i = 0; i < 2 && !GameEnded; i++)
                    {
                        var prompt = new ChoicePrompt
                        {
                            Title = "악을 보지도 듣지도 말라",
                            Message = "선택지 " + (i + 1) + "/2를 고르세요. (같은 선택지를 두 번 골라도 됩니다.)",
                            PreviewCode = "60055",
                            Cancelable = false
                        };
                        prompt.Add("적 하나에게 피해 3점", "damage");
                        prompt.Add("음모 하나에서 위협 3개 제거", "threat");
                        int pick = Choose(prompt);
                        string mode = pick >= 0 && pick < prompt.Options.Count
                            ? prompt.Options[pick].Tag as string : "damage";
                        if (mode == "threat")
                        {
                            Card sch = PickSchemeForThreatRemoval(3);
                            if (sch != null)
                                RemoveThreat(sch, 3, "악을 보지도 듣지도 말라", ThreatRemovalSource.HeroThwart);
                        }
                        else
                        {
                            Card foe = PickEnemy("악을 보지도 듣지도 말라 — 피해 3");
                            if (foe != null)
                                DealDamage(foe, 3, false, "악을 보지도 듣지도 말라", true);
                        }
                    }
                    break;
            }
            Ui.Refresh();
        }

        /// <summary>
        /// 사진 기억 반사(60040a/b/c) — 히어로 형태에서 손에서 버려 에코 아래에
        /// 끼워진 이벤트를 손에 있는 것처럼 플레이한다(비용 -2, 보고 배운다 불가).
        /// 처리했으면 true(PlayCardCore 시작 훅).
        /// </summary>
        public bool W111TryPhotographic(Card card)
        {
            if (card == null || card.Def == null) return false;
            if (card.Def.Code != "60040a" && card.Def.Code != "60040b" && card.Def.Code != "60040c")
                return false;
            PlayerState echo = W111EchoPlayer();
            if (echo == null || Active != echo || Form != Form.Hero)
            {
                Say("사진 기억 반사: 에코가 히어로 형태일 때만 사용할 수 있습니다.");
                Ui.Sound(SoundKind.Deny);
                return true;
            }
            var tucked = W111EchoTucked(echo);
            if (tucked.Count == 0)
            {
                Say("사진 기억 반사: 에코 아래에 끼워진 이벤트가 없습니다.");
                Ui.Sound(SoundKind.Deny);
                return true;
            }
            Card pick = tucked.Count == 1 ? tucked[0]
                : PickCharacter("사진 기억 반사 — 플레이할 끼워진 이벤트", tucked.ToList());
            if (pick == null) return true;
            // 웨이브11 외부감사 §1-3 — 끼워진 이벤트 플레이가 차단·결제 취소로 끝나면
            // 사진 기억 반사 버리기·할인·끼움 해제까지 통째로 되돌린다(안 그러면 버린 카드만
            // 사라지고 -2 할인이 그 단계의 다른 이벤트에 남는다). 기존 할인이 합쳐지는
            // 경우를 위해 부여 전 할인 상태를 따로 기억해 둔다.
            W111Discount prior = W111LiveDiscount(echo);
            int priorAmount = prior != null ? prior.Amount : 0;
            int priorStamp = prior != null ? prior.Stamp : 0;
            bool priorRoundScope = prior != null && prior.RoundScope;
            bool priorEventOnly = prior != null && prior.EventOnly;
            DiscardFromHand(card, "사진 기억 반사");
            tucked.Remove(pick);
            pick.Host = null;
            ResetCard(pick);
            pick.Zone = Zone.Hand;
            pick.Owner = echo;
            echo.Hand.Add(pick);
            _w111NoTuck.Add(pick);
            W111GrantDiscount(echo, 2, true, false, "사진 기억 반사");
            Say("사진 기억 반사: 끼워진 '" + Josa.QEul(pick.Name) + " 비용 -2로 플레이합니다.");
            PlayCard(pick);
            if (!GameEnded && echo.Hand.Contains(pick))
            {
                // 플레이되지 않았다(차단·취소) — 비용으로 버린 카드와 끼운 이벤트를 되돌린다.
                echo.Hand.Remove(pick);
                ResetCard(pick);
                pick.Zone = Zone.SetAside;
                pick.Owner = echo;
                pick.Host = echo.Identity;
                tucked.Add(pick);
                _w111NoTuck.Remove(pick);
                if (prior == null) _w111Discounts.Remove(echo);
                else
                {
                    prior.Amount = priorAmount;
                    prior.Stamp = priorStamp;
                    prior.RoundScope = priorRoundScope;
                    prior.EventOnly = priorEventOnly;
                    _w111Discounts[echo] = prior;
                }
                echo.Discard.Remove(card);
                ResetCard(card);
                card.Zone = Zone.Hand;
                card.Owner = echo;
                echo.Hand.Add(card);
                Say("사진 기억 반사: '" + Josa.QEul(pick.Name) + " 플레이하지 않아 사진 기억 반사를 손으로 되돌립니다.");
            }
            Ui.Refresh();
            return true;
        }

        // ══════════════════════════════════════════════ 서포트·업그레이드·동료 활성화

        /// <summary>클릭 활성화 가능 여부(중앙 CanActivate 훅용).</summary>
        public bool W111IsActivatable(Card c)
        {
            if (c == null || c.Def == null) return false;
            switch (c.Def.Code)
            {
                case "60013": return Form == Form.AlterEgo && !c.Exhausted;
                case "60042": return Form == Form.AlterEgo && !c.Exhausted;
                case "60014":
                case "60018":
                case "60020":
                case "60044":
                case "60047":
                    return !c.Exhausted;
                // 웨이브11 검수 — 60017(손으로 되돌리기)·60030(끼우기)·60031(버리기)·60035(자원 소비)는
                // 소진이 비용이 아니므로 소진 상태여도 행동할 수 있다.
                case "60017":
                case "60030":
                case "60031":
                case "60035":
                    return true;
                case "60002":
                case "60003":
                case "60004":
                case "60005":
                case "60006":
                case "60015":
                case "60016":
                case "60025":
                case "60026":
                case "60027":
                case "60028":
                case "60029":
                case "60038":
                case "60043":
                case "60045":
                case "60046":
                case "60052":
                case "60053":
                case "60054":
                    return true;   // 지속·반응·자원 전용 — 클릭 시 안내
                default: return false;
            }
        }

        public void W111Activate(Card card)
        {
            if (card == null || card.Def == null || GameEnded) return;
            PlayerState owner = ControllerOf(card) ?? card.Owner ?? Active;
            switch (card.Def.Code)
            {
                case "60013": // 포기 넬슨 — 일상 행동, 소진 → 위협 2 제거
                {
                    if (Form != Form.AlterEgo) { Say("포기 넬슨: 일상 행동이라 일상 형태에서만 사용할 수 있습니다."); Ui.Sound(SoundKind.Deny); return; }
                    if (card.Exhausted) { Say("포기 넬슨이 이미 소진되었습니다."); return; }
                    Card sch = PickSchemeForThreatRemoval(2);
                    if (sch == null) return;
                    card.Exhausted = true;
                    Say("포기 넬슨: 소진해 위협 2개를 제거합니다.");
                    RemoveThreat(sch, 2, "포기 넬슨", ThreatRemovalSource.Direct);
                    break;
                }
                case "60014": // 캐런 페이지 — 소진 → 데어데블 카드 섞기, 일상이면 드로우
                {
                    if (card.Exhausted) { Say("캐런 페이지가 이미 소진되었습니다."); return; }
                    var cands = Discard.Where(c => c.Def != null && c.Def.Set == "daredevil").ToList();
                    card.Exhausted = true;
                    if (cands.Count > 0)
                    {
                        Card pick = cands.Count == 1 ? cands[0]
                            : PickCharacter("캐런 페이지 — 덱에 섞어 넣을 데어데블 카드", cands);
                        if (pick != null)
                        {
                            Discard.Remove(pick);
                            ResetCard(pick);
                            pick.Zone = Zone.Deck;
                            Deck.Add(pick);
                            Shuffle(Deck);
                            Say("캐런 페이지: " + Josa.Eul(pick.Name) + " 덱에 섞어 넣습니다.");
                        }
                    }
                    else Say("캐런 페이지: 버린 더미에 데어데블 카드가 없습니다.");
                    if (Form == Form.AlterEgo) { DrawToHand(1); Say("캐런 페이지: 일상 형태라 카드 1장을 뽑습니다."); }
                    break;
                }
                case "60017": // 빌리 클럽 — 손으로 되돌려 피해 1 또는 비행
                {
                    if (Form != Form.Hero) { Say("데어데블의 빌리 클럽: 히어로 행동이라 히어로 형태에서만 사용할 수 있습니다."); Ui.Sound(SoundKind.Deny); return; }
                    var prompt = new ChoicePrompt
                    {
                        Title = "데어데블의 빌리 클럽",
                        Message = "이 카드를 손으로 되돌립니다. 다음 중 하나를 선택하세요.",
                        PreviewCode = "60017",
                        CancelLabel = "취소"
                    };
                    prompt.Add("적 하나에게 피해 1점", "damage");
                    prompt.Add("데어데블이 라운드 끝까지 [[비행]] 획득", "aerial");
                    int i = Choose(prompt);
                    if (i < 0 || i >= prompt.Options.Count) return;
                    string mode = prompt.Options[i].Tag as string;
                    owner.Play.Remove(card);
                    Play.Remove(card);
                    ResetCard(card);
                    card.Zone = Zone.Hand;
                    card.Owner = owner;
                    owner.Hand.Add(card);
                    Say("데어데블의 빌리 클럽: 손으로 되돌립니다.");
                    if (mode == "aerial")
                    {
                        owner.AerialRoundTemp = true;
                        if (owner.Identity != null && !owner.Identity.GrantedTraits.Contains("Aerial"))
                            owner.Identity.GrantedTraits.Add("Aerial");
                        Say("데어데블의 빌리 클럽: 데어데블이 라운드 끝까지 [[비행]]을 얻습니다.");
                    }
                    else
                    {
                        Card foe = PickEnemy("데어데블의 빌리 클럽 — 피해 1");
                        if (foe != null) DealDamage(foe, 1, false, "데어데블의 빌리 클럽", true);
                    }
                    break;
                }
                case "60018": // 두려움을 모르는 사나이 — 소진+피해 1 → 감각 무료 플레이 또는 준비
                {
                    if (Form != Form.Hero) { Say("두려움을 모르는 사나이: 히어로 행동이라 히어로 형태에서만 사용할 수 있습니다."); Ui.Sound(SoundKind.Deny); return; }
                    if (card.Exhausted) { Say("두려움을 모르는 사나이가 이미 소진되었습니다."); return; }
                    var prompt = new ChoicePrompt
                    {
                        Title = "두려움을 모르는 사나이",
                        Message = "이 카드를 소진하고 데어데블에게 피해 1점을 줍니다. 다음 중 하나를 선택하세요.",
                        PreviewCode = "60018",
                        CancelLabel = "취소"
                    };
                    prompt.Add("[[감각]] 덱에서 업그레이드를 골라 비용 무시하고 플레이", "sense");
                    prompt.Add("데어데블을 준비시킨다", "ready");
                    int i = Choose(prompt);
                    if (i < 0 || i >= prompt.Options.Count) return;
                    string mode = prompt.Options[i].Tag as string;
                    card.Exhausted = true;
                    if (Identity != null) DealDamage(Identity, 1, false, "두려움을 모르는 사나이");
                    if (GameEnded) break;
                    if (mode == "sense")
                    {
                        PlayerState dd = W111DaredevilPlayer() ?? owner;
                        W111ChooseSenseAndPlay(dd, true, "두려움을 모르는 사나이", false);
                    }
                    else if (Identity != null)
                    {
                        TryReady(Identity, "두려움을 모르는 사나이", owner);
                        Say("두려움을 모르는 사나이: 데어데블을 준비시킵니다.");
                    }
                    break;
                }
                case "60020": // 클록 — 소진 + [energy][energy] → 대거 찾아 놓기
                {
                    if (card.Exhausted) { Say("클록이 이미 소진되었습니다."); return; }
                    if (AllPlay.Any(c => W111Code(c, "60021")))
                    {
                        Say("클록: 대거가 이미 플레이 영역에 있습니다.");
                        return;
                    }
                    if (!W111Ask("클록",
                            "클록을 소진하고 [energy] [energy] 자원을 소비해 대거를 찾아 플레이 영역에 놓겠습니까?",
                            "60020", "소비한다"))
                        return;
                    if (!W111SpendMix("ee", "클록", "60020")) return;
                    card.Exhausted = true;
                    Card dagger = null;
                    foreach (PlayerState p in Players.Where(x => x != null))
                    {
                        dagger = p.Deck.FirstOrDefault(c => W111Code(c, "60021")) ??
                                 p.Discard.FirstOrDefault(c => W111Code(c, "60021")) ??
                                 p.Hand.FirstOrDefault(c => W111Code(c, "60021"));
                        if (dagger != null)
                        {
                            p.Deck.Remove(dagger);
                            p.Discard.Remove(dagger);
                            p.Hand.Remove(dagger);
                            break;
                        }
                    }
                    if (dagger == null && CardDatabase.All.ContainsKey("60021"))
                        dagger = NewCard("60021");
                    if (dagger != null)
                    {
                        ResetCard(dagger);
                        dagger.Zone = Zone.Play;
                        dagger.Owner = owner;
                        dagger.MaxHp = dagger.Def.Hp;
                        owner.Play.Add(dagger);
                        Shuffle(owner.Deck);
                        Say("클록: 대거를 찾아 플레이 영역에 놓습니다.");
                        W111OnAllyEntered(dagger);
                    }
                    else Say("클록: 대거를 찾지 못했습니다.");
                    break;
                }
                case "60030": // 비상 계획 — 끼우기 / 끼워진 업그레이드 플레이
                {
                    Card tucked = card.Attachments.FirstOrDefault();
                    var prompt = new ChoicePrompt
                    {
                        Title = "비상 계획",
                        Message = tucked != null
                            ? "끼워진 카드: " + tucked.Name
                            : "손에서 하수인이나 부가 음모에 장착할 수 있는 업그레이드 1장을 끼웁니다.",
                        PreviewCode = "60030",
                        CancelLabel = "취소"
                    };
                    if (tucked == null) prompt.Add("손에서 업그레이드 1장을 끼운다", "tuck");
                    else prompt.Add("끼워진 " + Josa.Eul(tucked.Name) + " 손에 있는 것처럼 플레이한다", "play");
                    int i = Choose(prompt);
                    if (i < 0 || i >= prompt.Options.Count) return;
                    string mode = prompt.Options[i].Tag as string;
                    if (mode == "tuck")
                    {
                        var cands = Hand.Where(c => c.Def != null &&
                            c.Def.Kind == CardType.Upgrade &&
                            ((c.Def.TextEn ?? "").IndexOf("Attach to a minion", StringComparison.OrdinalIgnoreCase) >= 0 ||
                             (c.Def.TextEn ?? "").IndexOf("Attach to a side scheme", StringComparison.OrdinalIgnoreCase) >= 0 ||
                             (c.Def.TextEn ?? "").IndexOf("Attach to an enemy", StringComparison.OrdinalIgnoreCase) >= 0 ||
                             (c.Def.TextEn ?? "").IndexOf("Attach to a scheme", StringComparison.OrdinalIgnoreCase) >= 0)).ToList();
                        if (cands.Count == 0)
                        {
                            Say("비상 계획: 손에 하수인이나 부가 음모에 장착할 수 있는 업그레이드가 없습니다.");
                            return;
                        }
                        Card pick = cands.Count == 1 ? cands[0]
                            : PickCharacter("비상 계획 — 끼울 업그레이드", cands);
                        if (pick == null) return;
                        Hand.Remove(pick);
                        ResetCard(pick);
                        pick.Zone = Zone.Play;
                        pick.Host = card;
                        pick.Owner = owner;
                        card.Attachments.Add(pick);
                        Say("비상 계획: " + Josa.Eul(pick.Name) + " 아래에 끼웁니다.");
                    }
                    else if (tucked != null)
                    {
                        card.Attachments.Remove(tucked);
                        tucked.Host = null;
                        ResetCard(tucked);
                        tucked.Zone = Zone.Hand;
                        tucked.Owner = owner;
                        owner.Hand.Add(tucked);
                        Say("비상 계획: 끼워진 " + Josa.Eul(tucked.Name) + " 플레이합니다.");
                        PlayCard(tucked);
                    }
                    break;
                }
                case "60031": // 악마와의 춤 — 버려 장착된 적에게 피해 3
                {
                    if (Form != Form.Hero) { Say("악마와의 춤: 히어로 행동이라 히어로 형태에서만 사용할 수 있습니다."); Ui.Sound(SoundKind.Deny); return; }
                    Card host = card.Host;
                    if (host == null) { Say("악마와의 춤: 장착된 적이 없습니다."); return; }
                    host.Attachments.Remove(card);
                    card.Host = null;
                    ResetCard(card);
                    card.Zone = Zone.Discard;
                    owner.Discard.Add(card);
                    Say("악마와의 춤: 버려 " + host.Name + "에게 피해 3점");
                    if (Enemies.Contains(host)) DealDamage(host, 3, false, "악마와의 춤", true);
                    break;
                }
                case "60035": // 도난당한 사이 — [physical][physical] → 엘렉트라 장착 또는 버리기
                {
                    if (Form != Form.Hero) { Say("도난당한 사이: 히어로 행동이라 히어로 형태에서만 사용할 수 있습니다."); Ui.Sound(SoundKind.Deny); return; }
                    if (!W111Ask("도난당한 사이",
                            "[physical] [physical] 자원을 소비해 이 카드를 엘렉트라에게 장착하거나 버리겠습니까?",
                            "60035", "자원을 소비한다"))
                        return;
                    if (!W111SpendMix("pp", "도난당한 사이", "60035")) return;
                    Card elektra = AllPlay.FirstOrDefault(c => W111Code(c, "60007"));
                    var prompt = new ChoicePrompt
                    {
                        Title = "도난당한 사이",
                        Message = "다음 중 하나를 선택하세요.",
                        PreviewCode = "60035",
                        Cancelable = false
                    };
                    if (elektra != null) prompt.Add("엘렉트라에게 장착한다", "attach");
                    prompt.Add("버린다", "discard");
                    int i = Choose(prompt);
                    string mode = i >= 0 && i < prompt.Options.Count
                        ? prompt.Options[i].Tag as string : "discard";
                    if (card.Host != null) card.Host.Attachments.Remove(card);
                    card.Host = null;
                    if (mode == "attach" && elektra != null)
                    {
                        card.Zone = Zone.Play;
                        card.Host = elektra;
                        elektra.Attachments.Add(card);
                        Say("도난당한 사이: 엘렉트라에게 장착합니다.");
                    }
                    else
                    {
                        ResetCard(card);
                        ToEncounterDiscard(card);
                        Say("도난당한 사이: 버립니다.");
                    }
                    break;
                }
                case "60042": // 레즈 — 일상 행동, 소진 → 끼워진 최고 비용만큼 치료
                {
                    if (Form != Form.AlterEgo) { Say("레즈: 일상 행동이라 일상 형태에서만 사용할 수 있습니다."); Ui.Sound(SoundKind.Deny); return; }
                    if (card.Exhausted) { Say("레즈가 이미 소진되었습니다."); return; }
                    PlayerState echo = W111EchoPlayer() ?? owner;
                    int x = W111EchoTucked(echo).Select(c => Math.Max(0, c.Def.Cost)).DefaultIfEmpty(0).Max();
                    card.Exhausted = true;
                    if (x > 0 && echo.Identity != null)
                    {
                        Heal(echo.Identity, x);
                        Say("레즈: 마야 로페즈의 피해 " + x + "점을 치료합니다.");
                    }
                    else Say("레즈: 끼워진 카드가 없어 치료량이 0입니다.");
                    break;
                }
                case "60044": // 안무 — 소진 → 성향/기본 이벤트 섞기, 일상이면 드로우
                {
                    if (card.Exhausted) { Say("안무가 이미 소진되었습니다."); return; }
                    var cands = Discard.Where(c => W111IsAspectOrBasicEvent(c.Def)).ToList();
                    card.Exhausted = true;
                    if (cands.Count > 0)
                    {
                        Card pick = cands.Count == 1 ? cands[0]
                            : PickCharacter("안무 — 덱에 섞어 넣을 이벤트", cands);
                        if (pick != null)
                        {
                            Discard.Remove(pick);
                            ResetCard(pick);
                            pick.Zone = Zone.Deck;
                            Deck.Add(pick);
                            Shuffle(Deck);
                            Say("안무: " + Josa.Eul(pick.Name) + " 덱에 섞어 넣습니다.");
                        }
                    }
                    else Say("안무: 버린 더미에 성향/기본 이벤트가 없습니다.");
                    if (Form == Form.AlterEgo) { DrawToHand(1); Say("안무: 일상 형태라 카드 1장을 뽑습니다."); }
                    break;
                }
                case "60047": // 근육 기억 — 히어로 행동, 소진 → 끼워진 이벤트 손에 넣기
                {
                    if (Form != Form.Hero) { Say("근육 기억: 히어로 행동이라 히어로 형태에서만 사용할 수 있습니다."); Ui.Sound(SoundKind.Deny); return; }
                    if (card.Exhausted) { Say("근육 기억이 이미 소진되었습니다."); return; }
                    PlayerState echo = W111EchoPlayer() ?? owner;
                    var tucked = W111EchoTucked(echo);
                    if (tucked.Count == 0) { Say("근육 기억: 에코 아래에 끼워진 이벤트가 없습니다."); return; }
                    Card pick = tucked.Count == 1 ? tucked[0]
                        : PickCharacter("근육 기억 — 손에 넣을 끼워진 이벤트", tucked.ToList());
                    if (pick == null) return;
                    card.Exhausted = true;
                    tucked.Remove(pick);
                    pick.Host = null;
                    ResetCard(pick);
                    pick.Zone = Zone.Hand;
                    pick.Owner = echo;
                    echo.Hand.Add(pick);
                    Say("근육 기억: " + Josa.Eul(pick.Name) + " 손에 넣습니다.");
                    break;
                }
                default:
                    break;
            }
            Ui.Refresh();
        }

        /// <summary>ActivateCardCore 연결용 — W111 카드면 처리하고 true.</summary>
        public bool W111CardAction(Card c)
        {
            if (c == null || c.Def == null) return false;
            if (!c.Def.Code.StartsWith("600")) return false;
            if (!W111IsActivatable(c)) return false;
            W111Activate(c);
            return true;
        }

        // ══════════════════════════════════════════════ 의무 (플레이 영역에 남는 의무)

        /// <summary>감각 과부하(60032)·킹핀 밑에서 자람(60060).</summary>
        public bool W111ResolveObligation(Card c)
        {
            if (c == null || c.Def == null) return false;
            bool overload = c.Def.Code == "60032";
            bool raised = c.Def.Code == "60060";
            if (!overload && !raised) return false;
            PlayerState owner = overload ? (W111DaredevilPlayer() ?? Active)
                                         : (W111EchoPlayer() ?? Active);
            Say(c.Name + ": " + (overload ? "맷 머독" : "마야 로페즈") +
                " 플레이어에게 주고 플레이 영역에 놓습니다.");
            ResetCard(c);
            c.Zone = Zone.Play;
            c.Owner = owner;
            owner.Play.Add(c);
            if (raised)
            {
                // 공개될 때: 킹핀을 찾아 교전 중인 상태로 놓는다.
                W111FindAndPutKingpin(owner, "킹핀 밑에서 자람");
            }
            Ui.Refresh();
            return true;
        }

        /// <summary>킹핀(60061)을 찾아 교전 중인 상태로 놓는다(없으면 새로 만든다).</summary>
        public Card W111FindAndPutKingpin(PlayerState engaged, string source)
        {
            Card kingpin = Minions.FirstOrDefault(m => W111Code(m, "60061"));
            if (kingpin != null)
            {
                Say(source + ": 킹핀이 이미 플레이 영역에 있습니다.");
                return kingpin;
            }
            kingpin = EncounterDeck.FirstOrDefault(c => W111Code(c, "60061")) ??
                      EncounterDiscard.FirstOrDefault(c => W111Code(c, "60061"));
            if (kingpin != null)
            {
                EncounterDeck.Remove(kingpin);
                EncounterDiscard.Remove(kingpin);
                Shuffle(EncounterDeck);
            }
            else if (CardDatabase.All.ContainsKey("60061"))
                kingpin = NewCard("60061");
            if (kingpin == null) return null;
            using (As(engaged ?? Active))
            {
                Say(source + ": 킹핀을 찾아 교전 중인 상태로 플레이 영역에 놓습니다.");
                PutMinion(kingpin, false);
            }
            return Minions.FirstOrDefault(m => W111Code(m, "60061"));
        }

        // ══════════════════════════════════════════════ 배반·부스트·장착·하수인·음모

        /// <summary>표적을 노리다(60036)·킹핀의 졸개(60064) 공개될 때.</summary>
        public void W111Treachery(Card card)
        {
            if (card == null || card.Def == null || GameEnded) return;
            if (W111Code(card, "60036"))
            {
                var removable = Play.Where(c => c.Def != null && !c.Def.Permanent &&
                    (c.Def.Kind == CardType.Ally ||
                     (c.Def.Kind == CardType.Support && HasTrait(c, "Persona")))).ToList(); // 영속 제외
                var prompt = new ChoicePrompt
                {
                    Title = "표적을 노리다",
                    Message = "다음 중 하나를 선택하세요.",
                    PreviewCode = "60036",
                    Cancelable = false
                };
                if (removable.Count > 0)
                    prompt.Add("조종하는 동료나 [[페르소나]] 서포트 1장을 게임에서 제거한다", "remove");
                prompt.Add("불스아이가 당신을 공격한다 (일상 형태에서도). 없으면 찾아 공개한다", "attack");
                int i = Choose(prompt);
                string mode = i >= 0 && i < prompt.Options.Count
                    ? prompt.Options[i].Tag as string : "attack";
                if (mode == "remove" && removable.Count > 0)
                {
                    Card pick = removable.Count == 1 ? removable[0]
                        : PickCharacter("표적을 노리다 — 게임에서 제거할 카드", removable, true);
                    if (pick != null)
                    {
                        Play.Remove(pick);
                        ResetCard(pick);
                        pick.Zone = Zone.Removed;
                        Say("표적을 노리다: " + Josa.Eul(pick.Name) + " 게임에서 제거합니다.");
                    }
                }
                else
                {
                    Card bullseye = W111FindBullseye(Active, "표적을 노리다");
                    if (bullseye != null && Minions.Contains(bullseye))
                    {
                        Say("표적을 노리다: 불스아이가 당신을 공격합니다.");
                        MinionAttack(bullseye, forceAttack: true);
                    }
                }
            }
            else if (W111Code(card, "60064"))
            {
                if (Form == Form.AlterEgo)
                {
                    Card kingpin = Minions.FirstOrDefault(m => W111Code(m, "60061"));
                    if (kingpin != null)
                    {
                        Say("킹핀의 졸개 (일상): 킹핀이 암약합니다.");
                        MinionActivation(kingpin);
                    }
                    else
                    {
                        Say("킹핀의 졸개 (일상): 킹핀이 없어 쇄도를 얻습니다.");
                        Surge("킹핀의 졸개");
                    }
                }
                else
                {
                    int dmg = Math.Max(0, HeroAtk);
                    var heroes = Players.Where(p => p != null && !p.Defeated && p.Identity != null && p.Form == Form.Hero)   // 구간3 — 일상 형태 제외
                        .Select(p => p.Identity).ToList();
                    Card hero = heroes.Count == 1 ? heroes[0]
                        : PickCharacter("킹핀의 졸개 — 피해 " + dmg + "점을 받을 히어로", heroes, true);
                    if (hero != null && dmg > 0)
                    {
                        Say("킹핀의 졸개 (히어로): " + hero.Name + "에게 피해 " + dmg + "점");
                        DealDamage(hero, dmg, false, "킹핀의 졸개");
                    }
                }
            }
            Ui.Refresh();
        }

        /// <summary>불스아이(60033)를 찾는다(플레이 영역에 없으면 찾아 공개).</summary>
        public Card W111FindBullseye(PlayerState engaged, string source)
        {
            Card bullseye = Minions.FirstOrDefault(m => W111Code(m, "60033"));
            if (bullseye != null) return bullseye;
            bullseye = EncounterDeck.FirstOrDefault(c => W111Code(c, "60033")) ??
                       EncounterDiscard.FirstOrDefault(c => W111Code(c, "60033"));
            if (bullseye != null)
            {
                EncounterDeck.Remove(bullseye);
                EncounterDiscard.Remove(bullseye);
                Shuffle(EncounterDeck);
            }
            else if (CardDatabase.All.ContainsKey("60033"))
                bullseye = NewCard("60033");
            if (bullseye == null) return null;
            using (As(engaged ?? Active))
            {
                Say(source + ": 불스아이를 찾아 공개합니다.");
                PutMinion(bullseye, true);
            }
            return Minions.FirstOrDefault(m => W111Code(m, "60033"));
        }

        /// <summary>★부스트 — 도난당한 사이(60035) 관통 · 배후 조종자(60062) 공개.</summary>
        public void W111Boost(Card boost)
        {
            if (boost == null || boost.Def == null || GameEnded) return;
            if (W111Code(boost, "60035"))
            {
                // 관통은 공격 활성화에서만 의미가 있다 — 부스트 처리 지점에서
                // 공격 여부를 알 수 없어 안내만 남긴다(장착 상태 관통은 W111AttackPiercing).
                Say("도난당한 사이 (★부스트): 이 활성화가 공격이면 관통을 얻습니다.");
            }
            else if (W111Code(boost, "60062"))
            {
                if (Minions.Any(m => W111Code(m, "60061")))
                {
                    Say("배후 조종자 (★부스트): 킹핀이 플레이 영역에 있어 이 음모를 공개합니다.");
                    boost.Zone = Zone.EncounterDeck;
                    EncounterDeck.Insert(0, boost);
                    RevealEncounterCard("배후 조종자 (부스트)", Active);
                }
                else Say("배후 조종자 (★부스트): 킹핀이 플레이 영역에 없습니다.");
            }
            Ui.Refresh();
        }

        /// <summary>장착 — 도난당한 사이(60035): 공격이 가장 높은 적에게.</summary>
        public bool W111Attach(Card attachment)
        {
            if (!W111Code(attachment, "60035")) return false;
            var enemies = Enemies.ToList();
            if (enemies.Count == 0) return false;
            int best = enemies.Max(e => e.Def.Atk);
            var cands = enemies.Where(e => e.Def.Atk == best).ToList();
            Card host = cands.Count == 1 ? cands[0]
                : PickCharacter("도난당한 사이 — 공격이 가장 높은 적", cands, true);
            if (host == null) host = cands[0];
            attachment.Zone = Zone.Play;
            attachment.Host = host;
            if (!host.Attachments.Contains(attachment)) host.Attachments.Add(attachment);
            Say("도난당한 사이: " + host.Name + "에게 장착합니다. (공격 +1, 공격은 관통)");
            Ui.Refresh();
            return true;
        }

        /// <summary>하수인 등장 — 불스아이(60033) 공개될 때 선택.</summary>
        public void W111MinionEnter(Card minion, bool isRevealed)
        {
            if (!W111Code(minion, "60033") || !isRevealed || GameEnded) return;
            PlayerState target = minion.EngagedWith ?? Active;
            using (As(target))
            {
                var personas = Play.Where(c => c.Def != null && !c.Def.Permanent &&
                    c.Def.Kind == CardType.Support && HasTrait(c, "Persona")).ToList(); // 영속 제외
                var prompt = new ChoicePrompt
                {
                    Title = "불스아이",
                    Message = "공개될 때: 다음 중 하나를 선택하세요.",
                    PreviewCode = "60033",
                    Cancelable = false
                };
                if (personas.Count > 0)
                    prompt.Add("조종하는 [[페르소나]] 서포트 1장을 버린다", "discard");
                prompt.Add("불스아이가 당신을 공격한다 (일상 형태에서도)", "attack");
                int i = Choose(prompt);
                string mode = i >= 0 && i < prompt.Options.Count
                    ? prompt.Options[i].Tag as string : "attack";
                if (mode == "discard" && personas.Count > 0)
                {
                    Card pick = personas.Count == 1 ? personas[0]
                        : PickCharacter("불스아이 — 버릴 [[페르소나]] 서포트", personas, true);
                    if (pick != null)
                    {
                        Say("불스아이: " + Josa.Eul(pick.Name) + " 버립니다.");
                        DiscardFromPlay(pick, "불스아이");
                    }
                }
                else if (Minions.Contains(minion))
                {
                    Say("불스아이: 당신을 공격합니다.");
                    MinionAttack(minion, forceAttack: true);
                }
            }
            Ui.Refresh();
        }

        /// <summary>부가 음모 등장 — 배후 조종자(60062) 공개될 때 킹핀 찾기.</summary>
        public void W111SideSchemeEnter(Card scheme, bool isRevealed)
        {
            if (!W111Code(scheme, "60062") || !isRevealed || GameEnded) return;
            W111FindAndPutKingpin(Active, "배후 조종자");
            Ui.Refresh();
        }
    }
}
