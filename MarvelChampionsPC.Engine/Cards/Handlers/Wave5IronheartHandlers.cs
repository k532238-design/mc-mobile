using System;
using System.Collections.Generic;
using System.Linq;
using MarvelChampionsPC.Engine.Cards;

namespace MarvelChampionsPC.Engine.Cards.Handlers
{
    // ══════════════════════════════════════════════════════════════════════
    // v3.4 (Wave 5 3/3) — 아이언하트 영웅 팩(ironheart) + 팩 동봉 지휘/공용 카드
    //   카드 밖 규칙(진척 카운터·3버전)은 Wave5Final.cs
    // ══════════════════════════════════════════════════════════════════════

    /// <summary>브론(29004) — 소진 상태인 동안 [mental] 자원(페이즈당 1회).</summary>
    [CardHandler("29004", Trigger = CardTrigger.Resource, Pack = "ironheart")]
    public sealed class BrawnResourceHandler : IResourceHandler
    {
        public bool AddResourceOption(CardRuntime rt, Card card, Card playing, List<ResourceOption> opts)
        {
            if (!card.Exhausted || rt.Game.IsTextBlanked(card)) return false;   // 웨이브5 재검사 — 본문 무효면 자원 없음
            // v3.15.17 — Limit once per 공용 게이트로 이관(RRG p.26-27). 페이즈·인스턴스별 한도는 게이트가 맡는다.
            if (!rt.Game.LimitUsage.CanUse(LimitRegistry.ForAbility("29004", "resource"), card, rt.Game.Active)) return false;
            opts.Add(new ResourceOption
            {
                Id = "brawn:" + card.Uid,
                Label = "브론 (정신 1, 페이즈 1회)",
                Type = "mental",
                Value = 1,
                Card = card,
                Source = "w5brawn"
            });
            return true;
        }
    }

    /// <summary>브론 자원 사용 표시 — ApplyPayment 확장 지점.</summary>
    [CardHandler("29004", Trigger = CardTrigger.Activate, Pack = "ironheart")]
    public sealed class BrawnNoopHandler : IActivateHandler
    {
        public void Activate(CardRuntime rt, Card card) { }
    }

    /// <summary>상공 비행(29005) — 저지: 위협 3 제거 + 진척 1 (마지막 위협이면 2).</summary>
    [CardHandler("29005", Trigger = CardTrigger.Event, Pack = "ironheart")]
    public sealed class FlyOverHandler : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay)
        {
            Game g = rt.Game;
            Card scheme = rt.PickSchemeForThreatRemoval(3);
            if (scheme == null) return;
            int before = g.SchemeThreatOf(scheme);
            rt.Say($"상공 비행: {scheme.Name}에서 위협 3 제거");
            rt.RemoveThreat(scheme, 3, "상공 비행", true);
            // 웨이브5 재검사 — 실제로 마지막 위협이 제거됐을 때만 2개(방지·차단 시 1개).
            int progress = before > 0 && g.SchemeThreatOf(scheme) <= 0 ? 2 : 1;
            if (progress == 2) rt.Say("상공 비행: 마지막 위협을 제거해 진척 카운터 2개");
            g.W5FAddProgress(progress, "상공 비행");
        }
    }

    /// <summary>광자 빔(29006) — 공격: 피해 4 + 진척 1 (격파하면 2).</summary>
    [CardHandler("29006", Trigger = CardTrigger.Event, Pack = "ironheart")]
    public sealed class PhotonBeamHandler : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay)
        {
            Game g = rt.Game;
            Card target = rt.PickEnemy("광자 빔 — 피해 4", true, true, false);
            if (target == null) { rt.Say("광자 빔: 대상이 없습니다."); return; }
            bool wasMinion = target.Def.Kind == CardType.Minion;
            int stageBefore = g.VillainStage;
            rt.Say($"광자 빔: {target.Name}에게 피해 4점");
            rt.Animate(AnimKind.HeroStrike, target.Uid, "4");
            rt.Pause(200);
            rt.StrikeAndRetaliate(rt.Identity, target, 4, "광자 빔", true);
            // 웨이브5 재검사 — 빌런 단계 격파(다음 단계로 진행)도 격파로 센다.
            bool defeated = wasMinion ? !g.Minions.Contains(target) : (g.VillainStage != stageBefore || g.Villain == null);
            g.W5FAddProgress(defeated ? 2 : 1, "광자 빔");
        }
    }

    /// <summary>새롭고 개선된(29007) — 버전 수만큼 서로 다른 선택지.</summary>
    [CardHandler("29007", Trigger = CardTrigger.Event, Pack = "ironheart")]
    public sealed class NewAndImprovedHandler : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay)
        {
            Game g = rt.Game;
            int x = Math.Max(1, g.IronheartVersion);
            var taken = new HashSet<int>();
            for (int n = 0; n < x; n++)
            {
                var p = new ChoicePrompt
                {
                    Title = "새롭고 개선된 (" + (n + 1) + "/" + x + ")",
                    PreviewCode = "29007",
                    CancelLabel = null   // 웨이브5 재검사 — 버전 수만큼 서로 다른 선택지를 정해야 한다
                };
                if (!taken.Contains(0)) p.Add("덱에서 아이언하트 카드 1장을 찾아 손에");
                if (!taken.Contains(1)) p.Add("아이언하트에게 강인함 상태 카드");
                if (!taken.Contains(2)) p.Add("아이언하트를 준비시킨다");
                if (p.Options.Count == 0) break;
                int pick = rt.Choose(p);
                if (pick < 0 || pick >= p.Options.Count) break;
                string label = p.Options[pick].Label;
                if (label.Contains("덱에서")) taken.Add(0);
                else if (label.Contains("강인함")) taken.Add(1);
                else taken.Add(2);
                if (label.Contains("덱에서"))
                {
                    // 웨이브5 재검사 — '아이언하트 카드'는 시그니처 카드만(지휘·기본 29번 카드 제외).
                    var ih = g.Deck.Where(c => (c.Def.Set ?? "") == "ironheart" && c.Def.Faction != Faction.Encounter).ToList();
                    if (ih.Count == 0) { rt.Say("새롭고 개선된: 덱에 아이언하트 카드가 없습니다."); g.Shuffle(g.Deck); continue; }   // v3.15.18 — 29007 탐색(RRG p.39)
                    var p2 = new ChoicePrompt { Title = "새롭고 개선된 — 찾을 카드", PreviewCode = "29007", CancelLabel = "넘어간다" };
                    foreach (Card c in ih) p2.Add(c.Name, c);
                    int i2 = rt.Choose(p2);
                    if (i2 < 0 || i2 >= p2.Options.Count) { g.Shuffle(g.Deck); continue; }   // v3.15.18 — 29007 탐색(RRG p.39)
                    Card take = (Card)p2.Options[i2].Tag;
                    g.Deck.Remove(take);
                    g.ResetCard(take);
                    take.Zone = Zone.Hand;
                    g.EnterHand(g.Active, take);
                    g.Shuffle(g.Deck);
                    rt.Say($"새롭고 개선된: {Josa.QEul(take.Name)} 손에 넣고 덱을 섞습니다.");
                }
                else if (label.Contains("강인함"))
                {
                    rt.AddStatus(rt.Identity, Status.Tough, "강인함");
                    rt.Say("새롭고 개선된: 아이언하트에게 강인함 상태 카드를 줍니다.");
                }
                else
                {
                    rt.TryReady(rt.Identity, "준비");
                    rt.Say("새롭고 개선된: 아이언하트를 준비시킵니다.");
                }
            }
            rt.Refresh();
        }
    }

    /// <summary>구역 스캔(29008) — 이번 라운드 조우 덱 맨 위를 언제든 본다.</summary>
    [CardHandler("29008", Trigger = CardTrigger.Event, Pack = "ironheart")]
    public sealed class SectorScanHandler : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay)
        {
            Game g = rt.Game;
            Card top = g.TopEncounterPeek();
            g.Active.SectorScanThisRound = true;
            if (top != null)
            {
                rt.Say($"구역 스캔: 이번 라운드가 끝날 때까지 조우 덱 맨 위를 볼 수 있습니다. (지금 맨 위: {top.Name})");
                g.Ui.RevealTaken(new List<Card> { top }, "구역 스캔 — 조우 덱 맨 위 카드");
            }
            else rt.Say("구역 스캔: 조우 덱이 비어 있습니다.");
            rt.Refresh();
        }
    }

    /// <summary>로니 윌리엄스(29010) — 일상 행동: 소진 → 피해 2 치료 또는 진척 1.</summary>
    [CardHandler("29010", Trigger = CardTrigger.Activate, Pack = "ironheart")]
    public sealed class RonnieWilliamsHandler : IActivateHandler
    {
        public void Activate(CardRuntime rt, Card card)
        {
            Game g = rt.Game;
            if (rt.Form != Form.AlterEgo) { rt.Say("로니 윌리엄스: 일상 형태에서만 사용할 수 있습니다."); rt.Sound(SoundKind.Deny); return; }
            if (card.Exhausted) { rt.Say("로니 윌리엄스: 이미 소진되었습니다."); rt.Sound(SoundKind.Deny); return; }
            var p = new ChoicePrompt { Title = "로니 윌리엄스", PreviewCode = "29010", CancelLabel = "취소" };
            p.Add("리리 윌리엄스의 피해 2점을 치료한다");
            p.Add("리리 윌리엄스에게 진척 카운터 1개를 놓는다");
            int i = rt.Choose(p);
            if (i < 0) return;
            card.Exhausted = true;
            if (i == 0) { rt.Heal(rt.Identity, 2); rt.Say("로니 윌리엄스: 피해 2점 치료"); }
            else g.W5FAddProgress(1, "로니 윌리엄스");
            rt.Refresh();
        }
    }

    /// <summary>토니 스타크 A.I.(29011) — 발동: 소진 → 덱 맨 위 2장 중 1장 손, 1장 버림.</summary>
    [CardHandler("29011", Trigger = CardTrigger.Activate, Pack = "ironheart")]
    public sealed class TonyStarkAiHandler : IActivateHandler
    {
        public void Activate(CardRuntime rt, Card card)
        {
            Game g = rt.Game;
            if (card.Exhausted) { rt.Say("토니 스타크 A.I.: 이미 소진되었습니다."); rt.Sound(SoundKind.Deny); return; }
            card.Exhausted = true;
            var peek = new List<Card>();
            for (int i = 0; i < 2; i++)
            {
                if (g.Deck.Count == 0 && !g.RefillPlayerDeckIfEmpty()) break;   // 웨이브5 재검사 — 덱 소진 시 재섞어 계속 본다
                Card c = g.Deck[0]; g.Deck.RemoveAt(0); peek.Add(c);
            }
            if (peek.Count == 0) { rt.Say("토니 스타크 A.I.: 덱이 비어 있습니다."); return; }
            var p = new ChoicePrompt { Title = "토니 스타크 A.I.", PreviewCode = "29011", Cancelable = false, CancelLabel = null };   // 2026-12-24 — 가져갈 카드를 반드시 고른다
            foreach (Card c in peek) p.Add(c.Name, c);
            int pick = rt.Choose(p);
            if (pick < 0) pick = 0;
            Card take = (Card)p.Options[pick].Tag;
            foreach (Card c in peek)
            {
                // 봇 검수 — 거울의 미로 강제 난입: 덱의 조우 카드를 뽑거나 버리려 하면
                // 대신 뒷면 조우 카드로 받고 1장 뽑는다.
                if (g.SmMazeOfMirrorsInterrupt(c)) continue;
                if (c == take) { c.Zone = Zone.Hand; g.EnterHand(g.Active, c); rt.Say($"토니 스타크 A.I.: {Josa.QEul(c.Name)} 손에 넣습니다."); }
                else { g.ResetCard(c); c.Zone = Zone.Discard; g.Discard.Add(c); rt.Say($"토니 스타크 A.I.: {Josa.QEul(c.Name)} 버립니다."); }
            }
            rt.Refresh();
        }
    }

    /// <summary>광자 블래스터(29012) — 발동: 소진 → 버전 수만큼 적 하나에게 피해.</summary>
    [CardHandler("29012", Trigger = CardTrigger.Activate, Pack = "ironheart")]
    public sealed class PhotonBlastersHandler : IActivateHandler
    {
        public void Activate(CardRuntime rt, Card card)
        {
            Game g = rt.Game;
            if (card.Exhausted) { rt.Say("광자 블래스터: 이미 소진되었습니다."); rt.Sound(SoundKind.Deny); return; }
            int n = Math.Max(1, g.IronheartVersion);
            Card target = rt.PickEnemy($"광자 블래스터 — 피해 {n}", true, true, true);   // 웨이브5 재검사 — 공격이 아니라 경호 무시
            if (target == null) return;
            card.Exhausted = true;
            rt.Say($"광자 블래스터: {target.Name}에게 피해 {n}점");
            rt.Animate(AnimKind.HeroStrike, target.Uid, n.ToString());
            rt.Pause(180);
            rt.DealDamage(target, n, "광자 블래스터", true);
            rt.Refresh();
        }
    }

    /// <summary>추진 제트(29013) — 발동: 소진 → 버전 수만큼 음모 하나에서 위협 제거.</summary>
    [CardHandler("29013", Trigger = CardTrigger.Activate, Pack = "ironheart")]
    public sealed class PropulsionJetsHandler : IActivateHandler
    {
        public void Activate(CardRuntime rt, Card card)
        {
            Game g = rt.Game;
            if (card.Exhausted) { rt.Say("추진 제트: 이미 소진되었습니다."); rt.Sound(SoundKind.Deny); return; }
            int n = Math.Max(1, g.IronheartVersion);
            Card scheme = rt.PickSchemeForThreatRemoval(n);
            if (scheme == null) return;
            card.Exhausted = true;
            rt.Say($"추진 제트: {scheme.Name}에서 위협 {n} 제거");
            // 구간28 판단2 — 원문에 (thwart) 표기가 없어 저지가 아니다. 순찰에 막히지 않고, 위기 아이콘은 그대로 막는다.
            rt.RemoveThreat(scheme, n, "추진 제트", false);
            rt.Refresh();
        }
    }

    /// <summary>루시아 폰 바르다스(29030) — 등장 시 안내(강제 반응은 빌런 페이즈 끝).</summary>
    [CardHandler("29030", Trigger = CardTrigger.MinionEnter, Pack = "ironheart")]
    public sealed class LuciaEnterHandler : IMinionEnterHandler
    {
        public void OnMinionEnter(CardRuntime rt, Card minion)
        {
            rt.Say("루시아 폰 바르다스: 강인함 상태 카드를 가진 동안 암약 +1과 공격 +1, 빌런 페이즈가 끝나면 강인함을 얻습니다.");
        }
    }

    /// <summary>사이보그 기술(29031) — 특성이 가장 많은 하수인에게 장착. +3 HP, 보복 1.</summary>
    [CardHandler("29031", Trigger = CardTrigger.Attach, Pack = "ironheart")]
    public sealed class CyborgTechHandler : IAttachHandler
    {
        public bool Attach(CardRuntime rt, Card attachment)
        {
            Game g = rt.Game;
            var cand = g.Minions.Where(m => m.Def != null).ToList();
            if (cand.Count == 0) { rt.Say("사이보그 기술: 장착할 하수인이 없어 쇄도를 얻습니다."); g.Surge("사이보그 기술"); return true; }
            int maxTraits = cand.Max(m => (m.Def.Traits ?? "").Split(new[] { '.', ' ' }, StringSplitOptions.RemoveEmptyEntries).Length);
            var tied = cand.Where(m => (m.Def.Traits ?? "").Split(new[] { '.', ' ' }, StringSplitOptions.RemoveEmptyEntries).Length == maxTraits).ToList();
            // 웨이브5 재검사 — 동률이면 플레이어가 고른다.
            Card host = tied.Count == 1 ? tied[0] : rt.PickCharacter("사이보그 기술 — 장착할 하수인", tied, true) ?? tied[0];
            attachment.Zone = Zone.Play;
            attachment.Host = host;
            host.Attachments.Add(attachment);
            rt.Say($"사이보그 기술: {host.Name}에게 장착합니다. (체력 +3, 보복 1)");
            g.W5FRefreshEnemyHp();
            rt.Refresh();
            return true;
        }
    }

    /// <summary>정치적 보복(29032) — 루시아 암약 / 무력 통치에 위협 3 / 둘 다 없으면 쇄도.</summary>
    [CardHandler("29032", Trigger = CardTrigger.Treachery, Pack = "ironheart")]
    public sealed class PoliticalRetributionHandler : ITreacheryHandler
    {
        public void ResolveWhenRevealed(CardRuntime rt, Card treachery)
        {
            Game g = rt.Game;
            bool acted = false;
            Card lucia = g.Minions.FirstOrDefault(m => m.Def.Code == "29030");
            if (lucia != null)
            {
                acted = true;
                // 웨이브5 재검사 — 형태와 무관하게 암약한다. 혼란이면 암약 대신 혼란 제거,
                //   암약 +1은 강인함을 가진 동안만.
                if (lucia.Confused)
                {
                    lucia.Status &= ~Status.Confused;
                    rt.Say("정치적 보복: 루시아 폰 바르다스가 혼란 상태라 암약하지 못하고 혼란을 제거합니다.");
                }
                else
                {
                    rt.Say("정치적 보복: 루시아 폰 바르다스가 암약합니다.");
                    g.PlaceThreat(g.MainScheme, lucia.Def.Sch + (lucia.Tough && !g.IsTextBlanked(lucia) ? 1 : 0), "루시아 폰 바르다스");
                }
            }
            Card rule = g.SideSchemes.FirstOrDefault(s => s.Def.Code == "29029");
            if (rule != null)
            {
                acted = true;
                rt.Say("정치적 보복: 무력 통치에 위협 3을 놓습니다.");
                g.PlaceThreat(rule, 3, "정치적 보복");
            }
            if (!acted) g.Surge("정치적 보복");
            rt.Refresh();
        }
    }

    // ─────────────────────────────────────────────── 팩 동봉 지휘/공용

    /// <summary>클라우드 9(29014) — 발동: 플레이어 1명, 그 플레이어의 [[비행]] 캐릭터 저지 +1(이번 페이즈).</summary>
    [CardHandler("29014", Trigger = CardTrigger.Activate, Pack = "ironheart")]
    [CardHandler("53016", Trigger = CardTrigger.Activate)]   // Wave 9 팔콘 팩 재판
    public sealed class Cloud9Handler : IActivateHandler
    {
        public void Activate(CardRuntime rt, Card card)
        {
            Game g = rt.Game;
            if (g.IsTextBlanked(card)) { rt.Say("클라우드 9: 본문이 무효라 사용할 수 없습니다."); rt.Sound(SoundKind.Deny); return; }
            if (card.Exhausted) { rt.Say("클라우드 9: 이미 소진되었습니다."); rt.Sound(SoundKind.Deny); return; }
            PlayerState t = g.Active;
            if (g.PlayerCount > 1)
            {
                var p = new ChoicePrompt { Title = "클라우드 9", Message = "플레이어 1명을 정합니다.", CancelLabel = "취소" };
                foreach (PlayerState q in g.PlayersInPlayerOrder()) if (!q.Defeated) p.Add(q.Label + " " + q.IdentityName, q);
                int i = rt.Choose(p);
                if (i < 0) return;   // 웨이브5 재검사 — 취소하면 소진하지 않는다
                t = (PlayerState)p.Options[i].Tag;
            }
            card.Exhausted = true;
            using (g.As(t))
            {
                if (t.Form == Form.Hero && g.HasTrait(g.Identity, "Aerial")) g.W5FAddPhaseTemp(g.Identity, 0, 1);   // 구간28 근사3 — 일상 형태는 캐릭터가 아니다
                foreach (Card a in g.Play.Where(c => c.Def.Kind == CardType.Ally && g.HasTrait(c, "Aerial"))) g.W5FAddPhaseTemp(a, 0, 1);
                rt.Say($"클라우드 9: {t.Label}의 [[비행]] 캐릭터가 이번 페이즈 저지 +1");
            }
            rt.Refresh();
        }
    }

    /// <summary>패트리어트(29016) — 등장: [[챔피언]] 캐릭터 하나, 이번 라운드 기본 능력 +1.</summary>
    [CardHandler("29016", Trigger = CardTrigger.AllyEnter, Pack = "ironheart")]
    public sealed class PatriotEnterHandler : IAllyEnterHandler
    {
        public void OnEnterPlay(CardRuntime rt, Card ally)
        {
            // v3.15.17 — 공개 과정 반응 연기(G, RRG v1.8 p.38): 이 반응이 공개 과정 중에
            //   격발되면 공개 1~4단계가 끝날 때까지 대기한다. 공개 밖이면 바로 해결한다.
            Game g = rt.Game;
            if (g.TryDeferRevealResponse("패트리어트", "동료가 들어온 뒤", () => { ResolveEnter(rt, ally); return true; })) return;
            ResolveEnter(rt, ally);
        }

        private void ResolveEnter(CardRuntime rt, Card ally)
        {
            Game g = rt.Game;
            // 웨이브5 재검사 — 히어로 반응(히어로 형태에서만)·선택 반응·전 플레이어 [[챔피언]] 캐릭터.
            if (rt.Form != Form.Hero || g.IsTextBlanked(ally)) return;
            var chars = new List<Card>();
            foreach (PlayerState pl in g.PlayersInPlayerOrder())
            {
                if (pl.Defeated) continue;
                if (pl.Form == Form.Hero && pl.Identity != null && g.HasTrait(pl.Identity, "Champion")) chars.Add(pl.Identity);   // 구간28 근사3
                chars.AddRange(pl.Play.Where(c => c.Def.Kind == CardType.Ally && g.HasTrait(c, "Champion")));
            }
            if (chars.Count == 0) return;
            var ask = new ChoicePrompt { Title = "패트리어트", Message = "[[챔피언]] 캐릭터 하나에게 이번 라운드 기본 능력 +1을 줄까요?", PreviewCode = "29016", CancelLabel = "넘어간다" };
            ask.Add("사용한다");
            if (rt.Choose(ask) != 0) return;
            Card t = chars.Count == 1 ? chars[0] : rt.PickCharacter("패트리어트 — [[챔피언]] 캐릭터", chars);
            if (t == null) return;
            t.TempAtk += 1; t.TempThw += 1; t.TempDef += 1;
            rt.Say($"패트리어트: {Josa.Iga(t.Name)} 이번 라운드 기본 능력 각각 +1");
            rt.Refresh();
        }
    }

    /// <summary>전력투구(29017) — 공격: 히어로를 소진하고 저지·공격·방어 합만큼 피해.</summary>
    [CardHandler("29017", Trigger = CardTrigger.Event, Pack = "ironheart")]
    public sealed class GoAllOutHandler : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay)
        {
            Game g = rt.Game;
            Card target = rt.PickEnemy("전력투구 — 피해", true, true, false);
            if (target == null) { rt.Say("전력투구: 대상이 없습니다."); return; }
            int dmg = g.HeroThw + g.HeroAtk + g.HeroDef_;
            rt.Identity.Exhausted = true;
            rt.Say($"전력투구: {target.Name}에게 피해 {dmg}점 (저지 {g.HeroThw} + 공격 {g.HeroAtk} + 방어 {g.HeroDef_})");
            rt.Animate(AnimKind.HeroStrike, target.Uid, dmg.ToString());
            rt.Pause(220);
            rt.StrikeAndRetaliate(rt.Identity, target, dmg, "전력투구", true);
        }
    }

    /// <summary>밀고 나가기(29018) — 저지: 히어로를 소진하고 합만큼 위협 제거.</summary>
    [CardHandler("29018", Trigger = CardTrigger.Event, Pack = "ironheart")]
    public sealed class PushAheadHandler : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay)
        {
            Game g = rt.Game;
            int amount = g.HeroThw + g.HeroAtk + g.HeroDef_;
            Card scheme = rt.PickSchemeForThreatRemoval(amount);
            if (scheme == null) { rt.Say("밀고 나가기: 대상 음모가 없습니다."); return; }
            rt.Identity.Exhausted = true;
            rt.Say($"밀고 나가기: {scheme.Name}에서 위협 {amount} 제거 (저지 {g.HeroThw} + 공격 {g.HeroAtk} + 방어 {g.HeroDef_})");
            rt.RemoveThreat(scheme, amount, "밀고 나가기", true);
        }
    }

    /// <summary>사기 진작(29019) — 히어로 1명, 이번 라운드 기본 능력 +1.</summary>
    [CardHandler("29019", Trigger = CardTrigger.Event, Pack = "ironheart")]
    public sealed class MoraleBoostHandler : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay)
        {
            Game g = rt.Game;
            // 웨이브5 재검사 — '히어로 1명'이라 히어로 형태인 플레이어만 고를 수 있다.
            var heroes = g.Players.Where(q => !q.Defeated && q.Form == Form.Hero).ToList();
            PlayerState t = heroes.FirstOrDefault(q => q == g.Active) ?? heroes.FirstOrDefault() ?? g.Active;
            if (heroes.Count > 1)
            {
                // 정리1B B4 — 해결 전 취소는 플레이 전체 롤백(05032 앞군 기준 통일).
                var p = new ChoicePrompt { Title = "사기 진작", Message = "히어로 1명을 정합니다.", CancelLabel = "취소" };
                foreach (PlayerState q in heroes) p.Add(q.Label + " " + q.HeroName, q);
                int i = rt.Choose(p);
                if (i < 0 || i >= p.Options.Count) { g.AbortPlayIfCanceled(-1); return; }
                t = (PlayerState)p.Options[i].Tag;
            }
            using (g.As(t))
            {
                g.Identity.TempAtk += 1; g.Identity.TempThw += 1; g.Identity.TempDef += 1;
                rt.Say($"사기 진작: {Josa.Iga(t.HeroName)} 이번 라운드 저지·공격·방어 +1");
            }
            rt.Refresh();
        }
    }

    /// <summary>연구 개발 시설(29020) — 발동: 소진 + 연구 카운터 1 → 아군 캐릭터 저지·공격 +1.</summary>
    [CardHandler("29020", Trigger = CardTrigger.Activate, Pack = "ironheart")]
    public sealed class RndFacilityHandler : IActivateHandler
    {
        public void Activate(CardRuntime rt, Card card)
        {
            Game g = rt.Game;
            if (g.IsTextBlanked(card)) { rt.Say("연구 개발 시설: 본문이 무효라 사용할 수 없습니다."); rt.Sound(SoundKind.Deny); return; }
            if (card.Exhausted) { rt.Say("연구 개발 시설: 이미 소진되었습니다."); rt.Sound(SoundKind.Deny); return; }
            if (card.Counters <= 0) { rt.Say("연구 개발 시설: 연구 카운터가 없습니다."); rt.Sound(SoundKind.Bad); return; }
            // 웨이브5 재검사 — '아군 캐릭터'라 다른 플레이어 캐릭터도 고를 수 있다.
            var chars = new List<Card>();
            foreach (PlayerState pl in g.PlayersInPlayerOrder())
            {
                if (pl.Defeated) continue;
                if (pl.Form == Form.Hero && pl.Identity != null) chars.Add(pl.Identity);   // 구간28 근사3 — 일상 형태는 캐릭터가 아니다
                chars.AddRange(pl.Play.Where(c => c.Def.Kind == CardType.Ally));
            }
            Card t = chars.Count == 1 ? chars[0] : rt.PickCharacter("연구 개발 시설 — 캐릭터", chars);
            if (t == null) return;
            card.Exhausted = true;
            card.Counters--;
            g.W5FAddPhaseTemp(t, 1, 1);
            rt.Say($"연구 개발 시설: {Josa.Iga(t.Name)} 이번 페이즈 저지·공격 +1 (연구 카운터 {card.Counters})");
            if (card.Counters <= 0) { rt.Say("연구 개발 시설: 연구 카운터가 모두 소모되어 버립니다."); g.DiscardFromPlay(card, "연구 개발 시설"); }
            rt.Refresh();
        }
    }

    /// <summary>스노우가드(29023) — 등장: 변화 카운터 3.</summary>
    [CardHandler("29023", Trigger = CardTrigger.AllyEnter, Pack = "ironheart")]
    public sealed class SnowguardEnterHandler : IAllyEnterHandler
    {
        public void OnEnterPlay(CardRuntime rt, Card ally)
        {
            // 웨이브5 재검사 — 선택 반응, 변화 카운터는 3개까지 플레이어가 정한다.
            var p = new ChoicePrompt { Title = "스노우가드", Message = "변화 카운터를 몇 개 놓을까요?", PreviewCode = "29023", CancelLabel = "놓지 않는다" };
            p.Add("1개 — 공격 +3·압살");
            p.Add("2개 — 저지 +3·[[비행]]");
            p.Add("3개 — 체력 +5·보복 1");
            int i = rt.Choose(p);
            ally.Counters = i >= 0 && i < 3 ? i + 1 : 0;
            rt.Say($"스노우가드: 변화 카운터 {ally.Counters}개");
            rt.Game.RefreshGrantedTraits();
            rt.Refresh();
        }
    }

    /// <summary>비비안(29024) — 등장: 장착물·정예 아닌 하수인·영속 아닌 부가 음모의 본문 무효(이번 라운드).</summary>
    [CardHandler("29024", Trigger = CardTrigger.AllyEnter, Pack = "ironheart")]
    public sealed class VivianEnterHandler : IAllyEnterHandler
    {
        public void OnEnterPlay(CardRuntime rt, Card ally)
        {
            // v3.15.17 — 공개 과정 반응 연기(G, RRG v1.8 p.38): 이 반응이 공개 과정 중에
            //   격발되면 공개 1~4단계가 끝날 때까지 대기한다. 공개 밖이면 바로 해결한다.
            Game g = rt.Game;
            if (g.TryDeferRevealResponse("비비안", "동료가 들어온 뒤", () => { ResolveEnter(rt, ally); return true; })) return;
            ResolveEnter(rt, ally);
        }

        private void ResolveEnter(CardRuntime rt, Card ally)
        {
            Game g = rt.Game;
            // 웨이브5 재검사 — 히어로 반응이라 히어로 형태에서만. 장착물도 후보에 포함한다.
            if (rt.Form != Form.Hero || g.IsTextBlanked(ally)) return;
            var cand = new List<Card>();
            foreach (Card m in g.Minions) if (!g.HasTrait(m, "Elite")) cand.Add(m);
            foreach (Card s in g.VisibleSideSchemes()) if (!s.Def.Permanent) cand.Add(s); // 구간11 재검수 B: 3B는 부가 음모 아님
            var hosts = new List<Card>();
            if (g.Villain != null) hosts.Add(g.Villain);
            hosts.AddRange(g.Minions);
            hosts.AddRange(g.SideSchemes);
            foreach (PlayerState pl in g.Players)
            {
                if (pl.Identity != null) hosts.Add(pl.Identity);
                hosts.AddRange(pl.Play);
            }
            foreach (Card h in hosts) foreach (Card a in h.Attachments) if (!cand.Contains(a)) cand.Add(a);
            if (cand.Count == 0) { rt.Say("비비안: 본문을 무효로 할 카드가 없습니다."); return; }
            var p = new ChoicePrompt { Title = "비비안", PreviewCode = "29024", CancelLabel = "넘어간다" };
            foreach (Card c in cand) p.Add(c.Name, c);
            int i = rt.Choose(p);
            if (i < 0 || i >= p.Options.Count) return;
            Card pick = (Card)p.Options[i].Tag;
            if (!g.VivianBlankedCards.Contains(pick)) g.VivianBlankedCards.Add(pick);
            rt.Say($"비비안: '{pick.Name}'의 기본 본문을 이번 라운드가 끝날 때까지 없는 것으로 취급합니다.");
            // 잔존 근사 11 — 최대 체력 장착물이 무효가 돼 호스트가 격파될 수 있다.
            g.CheckBlankedMaxHpDefeats();
            rt.Refresh();
        }
    }

    /// <summary>"챔피언이 간다!"(29025) — [[챔피언]] 캐릭터 각각 이번 라운드 피해를 받지 않는다.</summary>
    [CardHandler("29025", Trigger = CardTrigger.Event, Pack = "ironheart")]
    public sealed class GoForChampionsHandler : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay)
        {
            Game g = rt.Game;
            // 웨이브5 재검사 — 해결 시점에 플레이 영역에 있는 [[챔피언]] 캐릭터만, 카드는 게임에서 제거.
            foreach (PlayerState pl in g.PlayersInPlayerOrder())
            {
                if (pl.Defeated) continue;
                if (pl.Identity != null && g.HasTrait(pl.Identity, "Champion")) g.ChampionsImmuneCards.Add(pl.Identity);
                foreach (Card a in pl.Play.Where(c => c.Def.Kind == CardType.Ally && g.HasTrait(c, "Champion")))
                    g.ChampionsImmuneCards.Add(a);
            }
            g.Discard.Remove(card);
            card.Zone = Zone.Removed;
            rt.Say("\"챔피언이 간다!\": 플레이 영역의 [[챔피언]] 캐릭터가 이번 라운드 피해를 받지 않습니다.");
            rt.Animate(AnimKind.Banner, null, "챔피언이 간다!");
            rt.Refresh();
        }
    }

    /// <summary>헬리캐리어(29026) — 발동: 소진 → 플레이어 1명의 다음 카드 비용 -1.</summary>
    [CardHandler("29026", Trigger = CardTrigger.Activate, Pack = "ironheart")]
    public sealed class HelicarrierHandler : IActivateHandler
    {
        public void Activate(CardRuntime rt, Card card)
        {
            Game g = rt.Game;
            if (card.Exhausted) { rt.Say("헬리캐리어: 이미 소진되었습니다."); rt.Sound(SoundKind.Deny); return; }
            PlayerState t = g.Active;
            if (g.PlayerCount > 1)
            {
                var p = new ChoicePrompt { Title = "헬리캐리어", Message = "플레이어 1명을 정합니다.", CancelLabel = "취소" };
                foreach (PlayerState q in g.PlayersInPlayerOrder()) if (!q.Defeated) p.Add(q.Label + " " + q.IdentityName, q);
                int i = rt.Choose(p);
                if (i < 0) return;   // 웨이브5 재검사 — 취소하면 소진하지 않는다
                t = (PlayerState)p.Options[i].Tag;
            }
            card.Exhausted = true;
            t.HelicarrierBonus += 1;
            rt.Say($"헬리캐리어: {t.Label}의 다음 카드 자원 비용 -1");
            rt.Refresh();
        }
    }

    /// <summary>독창성(29027) — 소진 → [mental] 1.</summary>
    [CardHandler("29027", Trigger = CardTrigger.Resource, Pack = "ironheart")]
    public sealed class IngenuityResourceHandler : IResourceHandler
    {
        public bool AddResourceOption(CardRuntime rt, Card card, Card playing, List<ResourceOption> opts)
        {
            if (card.Exhausted || rt.Game.IsTextBlanked(card)) return false;   // 웨이브5 재검사 — 본문 무효면 자원 없음
            opts.Add(new ResourceOption
            {
                Id = "ingenuity:" + card.Uid,
                Label = "독창성 (정신 1)",
                Type = "mental",
                Value = 1,
                Card = card,
                Source = "upgrade"
            });
            return true;
        }
    }

    /// <summary>폭탄(29033) — 공격 피해를 적 각각에게 최대한 균등하게 나눈다.</summary>
    [CardHandler("29033", Trigger = CardTrigger.AllyEnter, Pack = "ironheart")]
    public sealed class BombshellAllyHandler : IAllyEnterHandler
    {
        public void OnEnterPlay(CardRuntime rt, Card ally)
        {
            rt.Say("폭탄: 공격 피해를 적 각각에게 최대한 균등하게 나눕니다.");
        }
    }

    /// <summary>와스프(29034) — 경호·순찰·위기 무시.</summary>
    [CardHandler("29034", Trigger = CardTrigger.AllyEnter, Pack = "ironheart")]
    public sealed class WaspAllyHandler : IAllyEnterHandler
    {
        public void OnEnterPlay(CardRuntime rt, Card ally)
        {
            rt.Say("와스프: 경호·순찰·위기 아이콘을 무시합니다.");
        }
    }

    /// <summary>핀포인트(29035) — 난입: 카드가 버린 더미로 갈 때 대신 덱에 섞는다. (표시용)</summary>
    [CardHandler("29035", Trigger = CardTrigger.AllyEnter, Pack = "ironheart")]
    public sealed class PinpointAllyHandler : IAllyEnterHandler
    {
        public void OnEnterPlay(CardRuntime rt, Card ally)
        {
            rt.Say("핀포인트: 카드가 버린 더미로 놓이려 할 때 소진해 대신 소유자의 덱에 섞을 수 있습니다.");
        }
    }
}
