using System;
using System.Collections.Generic;
using System.Linq;

namespace MarvelChampionsPC.Engine.Cards.Handlers
{
    /// <summary>
    /// Wave 2(호크아이 · 스파이더우먼 · 레드 스컬의 부상) 플레이어 카드 · 조우 카드 핸들러.
    ///
    /// 기존 `Wave2.cs`(이벤트) · `Wave2Cards.cs`(발동·동료 등장·의무·배반·하수인·부가 음모·장착) 의
    /// switch 본문을 **글자 그대로** 옮긴 것이다. 로그 문구·호출 순서·연출은 한 글자도 바꾸지 않는다
    /// (카드 골든 765/765 · 영웅 골든 1,236/1,236 · 조우 골든 715/715 로 확인).
    ///
    /// 발동(Activate) 카드에는 `ActivateWave2` 첫머리의 '기술 절도' 관문을 그대로 넣었다 —
    /// 등록 카드도 본문이 무효면 같은 문구로 막힌다.
    /// </summary>
    public static class Wave2Handlers
    {
    }

    /// <summary>04005 — 음파 화살 — 혼란 + 피해 3(이미 혼란이면 5)</summary>
    [CardHandler("04005", Trigger = CardTrigger.Event, Pack = "wave2")]
    public sealed class Wave2Event_04005 : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay)
        {
            Game g = rt.Game;
            // v3.15.7 — (공격) 이벤트이므로 경호 하수인과 교전 중이면 빌런을 고를 수 없다.
            Card t = g.PickEnemy("음파 화살", true, true, false);
            if (t == null) return;
            if (!g.ConsumeHawkeyeBow("음파 화살")) return;
            bool already = t.Confused;
            if (!already) g.AddStatus(t, Status.Confused, "혼란");
            int dmg = already ? 5 : 3;
            g.Ui.Animate(AnimKind.HeroStrike, t.Uid, dmg.ToString());
            g.Ui.Pause(240);
            g.StrikeAndRetaliate(g.Identity, t, dmg, "음파 화살", dmg >= 5);
            return;
        }
    }
    /// <summary>04006 — 폭발 화살 — 빌런과 교전 중인 각 하수인에게 3</summary>
    [CardHandler("04006", Trigger = CardTrigger.Event, Pack = "wave2")]
    public sealed class Wave2Event_04006 : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay)
        {
            Game g = rt.Game;
            // 2026-12-24 구간5 — 대상 플레이어를 먼저 고른다. 취소하면 활을 소진하지 않고
            // 카드 플레이 자체를 중단한다(플레이 트랜잭션 롤백으로 비용·카드 복원).
            PlayerState tgt = null;
            if (g.PlayerCount > 1)
            {
                tgt = g.ChooseOnePlayer("폭발 화살 — 대상 플레이어",
                    "빌런과 그 플레이어와 교전 중인 각각의 하수인에게 피해 3점을 줍니다.",
                    null, cancelable: true);
                if (tgt == null) { g.AbortPlayIfCanceled(-1); return; }
            }
            // 결정4(2026-12-24) — 다중 빌런에서 "the villain"의 지시 대상.
            //  · 렉킹 크루 삽입물 'The Active Villain': "Any card effect that refers to
            //    \"the villain\" only refers to the active villain." → 활성 빌런만 맞는다(선택 없음).
            //  · 시니스터 식스 삽입물 'The Active Counter': 활성 한정은 "**Encounter** card
            //    effects"뿐이라 플레이어 카드인 폭발 화살은 빌런 하나를 골라 맞힌다.
            //    타워 디펜스 삽입물도 같은 문구("Encounter cards that refer to \"the villain\"")라 같다.
            //  · 폭발 화살은 (attack) 라벨이 없어 경호·공격 불가 제한을 받지 않는다.
            Card villainTarget = g.Villain;
            if (g.IsSinisterSix || g.IsTowerDefense)
            {
                var aliveVillains = g.CrewVillains
                    .Where(v => v != null && v.Damage < v.MaxHp).ToList();
                if (aliveVillains.Count > 1)
                {
                    villainTarget = g.PickCharacter("폭발 화살 — 대상 빌런", aliveVillains);
                    if (villainTarget == null) { g.AbortPlayIfCanceled(-1); return; }
                }
                else if (aliveVillains.Count == 1) villainTarget = aliveVillains[0];
            }
            if (!g.ConsumeHawkeyeBow("폭발 화살")) return;
            var targets = new List<Card>();
            if (villainTarget != null) targets.Add(villainTarget);
            // v2.0 Phase 3 (4.3 G) — "플레이어 하나를 정해 … 그 플레이어와 교전 중인 각 하수인"
            if (tgt != null)
            {
                targets.AddRange(g.MinionsEngagedWith(tgt));
                g.Say($"폭발 화살: {Josa.Wa(tgt.Label)} 교전 중인 각 하수인을 노립니다.");
            }
            else targets.AddRange(g.MinionsEngagedWith(g.Active)); // 구간5 재검수 — 1인도 교전 중인 하수인만
            // 웨이브2 재검사 — 동시 피해라 시작 시점 상태로 판정하는 배치를 연다
            //  (울트론 드론 면역 등이 도중에 바뀐 수로 재계산되지 않게).
            g.BeginEnemyDamageBatch();
            try
            {
                foreach (Card t in targets.ToList())
                {
                    if (g.GameEnded) break;
                    if (!g.Enemies.Contains(t)) continue;
                    g.Ui.Animate(AnimKind.HeroStrike, t.Uid, "3");
                    g.Ui.Pause(160);
                    g.DealDamage(t, 3, false, "폭발 화살", true);
                }
            }
            finally { g.EndEnemyDamageBatch(); }
            g.Say("폭발 화살: 빌런과 교전 중인 각 하수인에게 피해 3");
            return;
        }
    }
    /// <summary>04007 — 전격 화살 — 기절 + 피해 3(이미 기절이면 5)</summary>
    [CardHandler("04007", Trigger = CardTrigger.Event, Pack = "wave2")]
    public sealed class Wave2Event_04007 : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay)
        {
            Game g = rt.Game;
            // v3.15.7 — (공격) 이벤트이므로 경호를 적용한다.
            Card t = g.PickEnemy("전격 화살", true, true, false);
            if (t == null) return;
            if (!g.ConsumeHawkeyeBow("전격 화살")) return;
            bool already = t.Stunned;
            if (!already) g.AddStatus(t, Status.Stunned, "기절");
            int dmg = already ? 5 : 3;
            g.Ui.Animate(AnimKind.HeroStrike, t.Uid, dmg.ToString());
            g.Ui.Pause(240);
            g.StrikeAndRetaliate(g.Identity, t, dmg, "전격 화살", dmg >= 5);
            return;
        }
    }
    /// <summary>04008 — 케이블 화살 — 위협 3, 위기 무시</summary>
    [CardHandler("04008", Trigger = CardTrigger.Event, Pack = "wave2")]
    public sealed class Wave2Event_04008 : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay)
        {
            Game g = rt.Game;
            // 웨이브2 재검사 — 대상을 먼저 고른 뒤 활을 소진한다(취소 시 활만 소진되는 것 방지).
            //  위협 제거는 공용 RemoveThreat 로 해야 부가 음모 격파 반응(노련한 수사관 등)이
            //  정상 해결된다. 전에는 위협을 직접 깎고 CompleteSideSchemePublic 을 불러
            //  격파 반응·장착물 정리를 건너뛰었다. 위기 무시는 무시 플래그로 통과시킨다.
            // 구간5B — (저지) 이벤트라 공용 후보 선택을 거친다(순찰·위협 제거 차단 필터 적용).
            // 위기 무시는 후보 단계부터 적용되게 선택 전에 켠다.
            bool prevIgnoreCrisis = g.MtsIgnoreCrisis;
            g.MtsIgnoreCrisis = true;
            try
            {
                Card sch = g.PickSchemeForThreatRemoval(3, true);
                // 구간5 재검수 — 후보가 없으면 카드·비용까지 낭비되지 않게 플레이를 되돌린다.
                if (sch == null) { g.AbortPlayIfCanceled(-1); return; }
                if (!g.ConsumeHawkeyeBow("케이블 화살")) return;
                g.RemoveThreat(sch, 3, "케이블 화살 (위기 무시)", ThreatRemovalSource.HeroThwart);
            }
            finally { g.MtsIgnoreCrisis = prevIgnoreCrisis; }
            return;
        }
    }
    /// <summary>04009 — 비브라늄 화살 — 피해 6 관통</summary>
    [CardHandler("04009", Trigger = CardTrigger.Event, Pack = "wave2")]
    public sealed class Wave2Event_04009 : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay)
        {
            Game g = rt.Game;
            // v3.15.7 — (공격) 이벤트: 경호 적용 + 공격이므로 보복을 받는다(StrikeAndRetaliate).
            Card t = g.PickEnemy("비브라늄 화살", true, true, false);
            if (t == null) return;
            if (!g.ConsumeHawkeyeBow("비브라늄 화살")) return;
            g.Ui.Animate(AnimKind.HeroStrike, t.Uid, "6");
            g.Ui.Pause(260);
            // 웨이브2 재검사 — 관통은 StrikeAndRetaliate 에 넘긴다. 미리 강인함을 벗기면
            //  피해가 0으로 방지·반사된 공격에서도 강인함이 날아간다(RRG Piercing).
            g.StrikeAndRetaliate(g.Identity, t, 6, "비브라늄 화살", true, false, true);
            return;
        }
    }
    /// <summary>04036 — 페로몬 — 기절 + 혼란</summary>
    [CardHandler("04036", Trigger = CardTrigger.Event, Pack = "wave2")]
    public sealed class Wave2Event_04036 : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay)
        {
            Game g = rt.Game;
            // ── 스파이더우먼
            {
                Card t = g.PickEnemy("페로몬", true, true, true);
                if (t == null) return;
                g.AddStatus(t, Status.Stunned, "기절");
                g.AddStatus(t, Status.Confused, "혼란");
                g.Say($"페로몬: {Josa.Eul(t.Name)} 기절시키고 혼란에 빠뜨립니다.");
                return;
            }
        }
    }
    /// <summary>04018 — 선두 지휘 — 이번 페이즈 공·저 +1</summary>
    [CardHandler("04018", Trigger = CardTrigger.Event, Pack = "wave2")]
    public sealed class Wave2Event_04018 : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay)
        {
            Game g = rt.Game;
            // ── 성향
            {
                if (g.PlayerCount > 1)
                {
                    // v2.0 Phase 3 (4.3 G) — 고른 플레이어의 캐릭터가 공격 +1, 저지 +1.
                    PlayerState tgt = g.ChooseOnePlayer("선두 지휘 — 대상 플레이어",
                        "그 플레이어가 조종하는 각각의 캐릭터는 페이즈의 끝까지 공격 +1, 저지 +1을 받습니다.");
                    if (tgt == null) tgt = g.Active;
                    tgt.LeadFromTheFront++;   // 재판본(04018)도 같은 중첩 규칙
                    g.Say($"선두 지휘: {tgt.Label}의 캐릭터들이 이번 페이즈 공격 +1, 저지 +1");
                    return;
                }
                g.LeadFromTheFront++;
                g.Say("선두 지휘: 이번 페이즈 모든 캐릭터 공격 +1, 저지 +1");
                return;
            }
        }
    }
    /// <summary>04022 — 지구 최강의 히어로들</summary>
    [CardHandler("04022", Trigger = CardTrigger.Event, Pack = "wave2")]
    public sealed class Wave2Event_04022 : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay)
        {
            Game g = rt.Game;
            var avengers = new List<Card>();
            if (g.Identity != null && g.HasCampaignCard("") == false && g.HasTrait(g.Identity, "Avenger")) avengers.Add(g.Identity);
            avengers.AddRange(g.Play.Where(c => c.Def.Kind == CardType.Ally && g.HasTrait(c, "Avenger")));
            var ready = avengers.Where(c => !c.Exhausted).ToList();
            if (ready.Count == 0) { g.Say("지구 최강의 히어로들: 소진할 [[어벤져]] 캐릭터가 없습니다."); return; }
            Card src = g.PickCharacter("소진할 어벤져", ready);
            if (src == null) return;
            var others = avengers.Where(c => c != src).ToList();
            Card dst = others.Count == 0 ? null : g.PickCharacter("준비할 어벤져", others);
            if (dst == null) { g.Say("지구 최강의 히어로들: 준비할 캐릭터가 없습니다."); return; }
            src.Exhausted = true;
            rt.TryReady(dst, "준비");
            g.Say($"지구 최강의 히어로들: {src.Name} 소진 → {dst.Name} 준비");
            return;
        }
    }
    /// <summary>04002 — 격투 훈련 — 지속</summary>
    [CardHandler("04002", Trigger = CardTrigger.Activate, Pack = "wave2")]
    [CardHandler("04016", Trigger = CardTrigger.Activate, Pack = "wave2")]
    [CardHandler("04046", Trigger = CardTrigger.Activate, Pack = "wave2")]
    [CardHandler("04041", Trigger = CardTrigger.Activate, Pack = "wave2")]
    public sealed class Wave2Activate_04002 : IActivateHandler
    {
        public void Activate(CardRuntime rt, Card c)
        {
            Game g = rt.Game;
            if (g.IsTextBlanked(c)) { g.Say(g.TextBlankBlock(c)); g.Ui.Sound(SoundKind.Deny); return; }
            g.Ui.Sound(SoundKind.Deny);
            return;
        }
    }
    /// <summary>04010 — 멋진 기교 — 자원</summary>
    [CardHandler("04010", Trigger = CardTrigger.Activate, Pack = "wave2")]
    [CardHandler("04033", Trigger = CardTrigger.Activate, Pack = "wave2")]
    public sealed class Wave2Activate_04010 : IActivateHandler
    {
        public void Activate(CardRuntime rt, Card c)
        {
            Game g = rt.Game;
            if (g.IsTextBlanked(c)) { g.Say(g.TextBlankBlock(c)); g.Ui.Sound(SoundKind.Deny); return; }
            g.Ui.Sound(SoundKind.Deny);
            return;
        }
    }
    /// <summary>04003 — 호크아이의 화살통</summary>
    [CardHandler("04003", Trigger = CardTrigger.Activate, Pack = "wave2")]
    public sealed class Wave2Activate_04003 : IActivateHandler
    {
        public void Activate(CardRuntime rt, Card c)
        {
            Game g = rt.Game;
            if (g.IsTextBlanked(c)) { g.Say(g.TextBlankBlock(c)); g.Ui.Sound(SoundKind.Deny); return; }
            g.ActivateQuiver(c);
            return;
        }
    }
    /// <summary>04155 — 아드레날린 자극제 — 준비 + 피해 5 치료</summary>
    [CardHandler("04155", Trigger = CardTrigger.Activate, Pack = "wave2")]
    public sealed class Wave2Activate_04155 : IActivateHandler
    {
        public void Activate(CardRuntime rt, Card c)
        {
            Game g = rt.Game;
            if (g.IsTextBlanked(c)) { g.Say(g.TextBlankBlock(c)); g.Ui.Sound(SoundKind.Deny); return; }
            // ── v1.9.1 — 캠페인 기술 업그레이드(원칙 1: 화살표 왼쪽을 모두 실행한다)
            //    모두 '이 카드를 버리고 캠페인 기록에서 제거 → …' 형태다. 기록에서 지우지 않으면
            //    다음 시나리오에 또 나온다.
            {
                if (g.Form != Form.Hero) { g.Say("히어로 형태에서만 사용할 수 있습니다."); g.Ui.Sound(SoundKind.Deny); return; }
                g.RemoveCampaignUpgrade(c);
                    rt.TryReady(g.Identity, "준비");
                g.Heal(g.Identity, 5);
                g.Say("아드레날린 자극제: 히어로를 준비시키고 피해 5점을 치료합니다. (캠페인 기록에서 제거)");
                g.Ui.Animate(AnimKind.Banner, null, "준비!");
                return;
            }
        }
    }
    /// <summary>04156 — 전술 스캐너 — 카드 5장</summary>
    [CardHandler("04156", Trigger = CardTrigger.Activate, Pack = "wave2")]
    public sealed class Wave2Activate_04156 : IActivateHandler
    {
        public void Activate(CardRuntime rt, Card c)
        {
            Game g = rt.Game;
            if (g.IsTextBlanked(c)) { g.Say(g.TextBlankBlock(c)); g.Ui.Sound(SoundKind.Deny); return; }
            if (g.Form != Form.Hero) { g.Say("히어로 형태에서만 사용할 수 있습니다."); g.Ui.Sound(SoundKind.Deny); return; }
            g.RemoveCampaignUpgrade(c);
            g.DrawToHand(5);
            g.Say("전술 스캐너: 카드 5장을 뽑습니다. (캠페인 기록에서 제거)");
            return;
        }
    }
    /// <summary>04157 — 비상 순간이동기 — 덱·버린 더미에서 동료 1명 + 강인함</summary>
    [CardHandler("04157", Trigger = CardTrigger.Activate, Pack = "wave2")]
    public sealed class Wave2Activate_04157 : IActivateHandler
    {
        public void Activate(CardRuntime rt, Card c)
        {
            Game g = rt.Game;
            if (g.IsTextBlanked(c)) { g.Say(g.TextBlankBlock(c)); g.Ui.Sound(SoundKind.Deny); return; }
            if (g.Form != Form.Hero) { g.Say("히어로 형태에서만 사용할 수 있습니다."); g.Ui.Sound(SoundKind.Deny); return; }
            var allies = g.Deck.Concat(g.Discard).Where(x => x.Def.Kind == CardType.Ally).ToList();
            if (allies.Count == 0) { g.Say("비상 순간이동기: 덱과 버린 카드 더미에 동료가 없습니다."); g.Shuffle(g.Deck); g.Ui.Sound(SoundKind.Bad); return; }   // v3.15.18 — 탐색(RRG p.39)
            Card pick = g.PickCharacter("비상 순간이동기 — 동료", allies);
            if (pick == null) { g.Shuffle(g.Deck); return; }   // v3.15.18 — 탐색(RRG p.39)
            g.RemoveCampaignUpgrade(c);
            g.Deck.Remove(pick);
            g.Discard.Remove(pick);
            g.ResetCard(pick);
            pick.Zone = Zone.Play;
            pick.MaxHp = pick.Def.Hp;
            g.Play.Add(pick);
            g.InitEntryCounters(pick);
            g.AddStatus(pick, Status.Tough, "강인함");
            g.Shuffle(g.Deck);   // v3.15.18 — 04157 탐색(RRG p.39)
            g.Say($"비상 순간이동기: {Josa.Eul(pick.Name)} 플레이에 놓고 강인함을 줍니다. (캠페인 기록에서 제거)");
            // 웨이브2 재검사 — 동료 한도는 진입 능력보다 먼저 처리한다(RRG p.7).
            g.EnforceAllyLimitAfterPlay(pick);
            if (g.Play.Contains(pick)) g.OnAllyEnter(pick);
            return;
        }
    }
    /// <summary>04158 — 레이저 캐논 — 빌런과 교전 중인 각각의 적에게 피해 5</summary>
    [CardHandler("04158", Trigger = CardTrigger.Activate, Pack = "wave2")]
    public sealed class Wave2Activate_04158 : IActivateHandler
    {
        public void Activate(CardRuntime rt, Card c)
        {
            Game g = rt.Game;
            if (g.IsTextBlanked(c)) { g.Say(g.TextBlankBlock(c)); g.Ui.Sound(SoundKind.Deny); return; }
            if (g.Form != Form.Hero) { g.Say("히어로 형태에서만 사용할 수 있습니다."); g.Ui.Sound(SoundKind.Deny); return; }
            g.RemoveCampaignUpgrade(c);
            var targets = new List<Card>();
            if (g.Villain != null) targets.Add(g.Villain);
            // 웨이브2 재검사 — 원문 "the villain and each enemy engaged with you":
            //  다른 플레이어와 교전 중인 하수인은 대상이 아니다(전에는 전체 하수인).
            targets.AddRange(g.MinionsEngagedWith(g.Active));
            foreach (Card t in targets)
            {
                if (g.GameEnded) break;
                g.Ui.Animate(AnimKind.HeroStrike, t.Uid, "5");
                g.DealDamage(t, 5, false, "레이저 캐논", true);
            }
            g.Say("레이저 캐논: 빌런과 교전 중인 각각의 적에게 피해 5점. (캠페인 기록에서 제거)");
            return;
        }
    }
    /// <summary>04034 — 제시카 드류의 아파트</summary>
    [CardHandler("04034", Trigger = CardTrigger.Activate, Pack = "wave2")]
    public sealed class Wave2Activate_04034 : IActivateHandler
    {
        public void Activate(CardRuntime rt, Card c)
        {
            Game g = rt.Game;
            if (g.IsTextBlanked(c)) { g.Say(g.TextBlankBlock(c)); g.Ui.Sound(SoundKind.Deny); return; }
            if (g.Form != Form.AlterEgo) { g.Say("제시카 드류의 아파트는 일상 형태에서만 사용할 수 있습니다."); g.Ui.Sound(SoundKind.Deny); return; }
            if (c.Exhausted) { g.Say("이미 소진되었습니다."); g.Ui.Sound(SoundKind.Deny); return; }
            c.Exhausted = true;
            Card found = g.SearchTopFor(c, 5, d => d.Faction != Faction.Hero && d.Faction != Faction.Encounter && d.Faction != Faction.Campaign && d.Faction != Faction.Basic);
            if (found != null)
            {
                g.Deck.Remove(found);
                found.Zone = Zone.Hand;
                g.EnterHand(g.Active, found);
                g.Say($"제시카 드류의 아파트: {Josa.QEul(found.Name)} 손에 넣습니다.");
                g.Ui.Notify("카드 찾기", Josa.Eul(found.Name) + " 손에 넣었습니다.", found.Def.Code);
            }
            else g.Say("제시카 드류의 아파트: 성향 카드를 찾지 못했습니다.");
            g.Shuffle(g.Deck);
            return;
        }
    }
    /// <summary>04015 — 스카이 사이클</summary>
    [CardHandler("04015", Trigger = CardTrigger.Activate, Pack = "wave2")]
    public sealed class Wave2Activate_04015 : IActivateHandler
    {
        public void Activate(CardRuntime rt, Card c)
        {
            Game g = rt.Game;
            if (g.IsTextBlanked(c)) { g.Say(g.TextBlankBlock(c)); g.Ui.Sound(SoundKind.Deny); return; }
            if (c.Exhausted) { g.Say("스카이 사이클이 이미 소진되었습니다."); g.Ui.Sound(SoundKind.Deny); return; }
            Card host = c.Host;
            // 웨이브2 재검사 — 준비 대상은 장착된 동료뿐이다. Host 가 비어 있으면
            //  이 카드가 붙은 동료만 찾고, 없으면 아무 동료나 준비시키지 않는다.
            if (host == null) host = g.AllPlay.FirstOrDefault(x => x.Def.Kind == CardType.Ally && x.Attachments.Contains(c));
            if (host == null) { g.Say("스카이 사이클: 장착된 동료가 없습니다."); g.Ui.Sound(SoundKind.Deny); return; }
            c.Exhausted = true;
            rt.TryReady(host, "준비");
            g.Say($"스카이 사이클: {host.Name} 준비");
            g.Ui.Animate(AnimKind.Banner, null, "준비!");
            return;
        }
    }
    /// <summary>04021 — 어벤져스 타워</summary>
    [CardHandler("04021", Trigger = CardTrigger.Activate, Pack = "wave2")]
    public sealed class Wave2Activate_04021 : IActivateHandler
    {
        public void Activate(CardRuntime rt, Card c)
        {
            Game g = rt.Game;
            if (g.IsTextBlanked(c)) { g.Say(g.TextBlankBlock(c)); g.Ui.Sound(SoundKind.Deny); return; }
            if (c.Exhausted) { g.Say("어벤져스 타워가 이미 소진되었습니다."); g.Ui.Sound(SoundKind.Deny); return; }
            c.Exhausted = true;
            // 웨이브2 재검사 — 비용 감소는 누적된다. 준비되어 같은 단계에 다시 쓰거나
            //  다른 할인원과 겹치면 합산되어야 하므로 덮어쓰지 않는다.
            g.AvengerAllyDiscount += 1;
            g.Say("어벤져스 타워: 이번 페이즈 다음 [[어벤져]] 동료 비용 -1");
            return;
        }
    }
    /// <summary>04042 — 전술 공격팀</summary>
    [CardHandler("04042", Trigger = CardTrigger.Activate, Pack = "wave2")]
    public sealed class Wave2Activate_04042 : IActivateHandler
    {
        public void Activate(CardRuntime rt, Card c)
        {
            Game g = rt.Game;
            if (g.IsTextBlanked(c)) { g.Say(g.TextBlankBlock(c)); g.Ui.Sound(SoundKind.Deny); return; }
            // 정리1A D4 — 카운터는 인쇄+다목적 총량으로 세고 총량 0에서 버린다(01056과 통일).
            if (g.W91UsableCounters(c) <= 0) { g.Say("공격 카운터가 없습니다."); g.Ui.Sound(SoundKind.Deny); return; }
            if (c.Exhausted) { g.Say("전술 공격팀이 이미 소진되었습니다."); g.Ui.Sound(SoundKind.Deny); return; }
            Card t = g.PickEnemy("전술 공격팀 — 피해 2", true, true, true);
            if (t == null) return;
            c.Exhausted = true;
            g.W91SpendCounter(c);
            g.Say($"전술 공격팀: 공격 카운터 1개 → {t.Name}에게 피해 2 (남은 {g.W91UsableCounters(c)})");
            g.DealDamage(t, 2, false, "전술 공격팀");
            if (g.W91UsableCounters(c) <= 0) g.DiscardFromPlay(c, "공격 카운터 소진");
            return;
        }
    }
    /// <summary>
    /// 04048 — 심문실: "반응: 하수인을 격파한 뒤, 심문실을 소진 → 위협 1 제거".
    /// v3.15.7 — 클릭으로 아무 때나 발동할 수 없다(전에는 Activate 핸들러가 있어 공짜 위협 제거가 됐다).
    ///  실제 반응은 `Wave2AfterMinionDefeatByHero` 가 처리한다.
    /// </summary>
    [CardHandler("04048", Trigger = CardTrigger.Activate, Pack = "wave2")]
    [CardHandler("04047", Trigger = CardTrigger.Activate, Pack = "wave2")] // 구간6: 반응 카드라 클릭 안내 없이 무음 거부
    public sealed class Wave2Activate_04048 : IActivateHandler
    {
        public void Activate(CardRuntime rt, Card c)
        {
            Game g = rt.Game;
            g.Ui.Sound(SoundKind.Deny);
            return;
        }
    }
    /// <summary>04011 — 호크아이(동료) — 행동</summary>
    [CardHandler("04011", Trigger = CardTrigger.Activate, Pack = "wave2")]
    public sealed class Wave2Activate_04011 : IActivateHandler
    {
        public void Activate(CardRuntime rt, Card c)
        {
            Game g = rt.Game;
            if (g.IsTextBlanked(c)) { g.Say(g.TextBlankBlock(c)); g.Ui.Sound(SoundKind.Deny); return; }
            if (c.Exhausted) { g.Say("호크아이가 이미 소진되었습니다."); g.Ui.Sound(SoundKind.Deny); return; }
            if (g.Hand.Count == 0) { g.Say("버릴 손패가 없습니다."); g.Ui.Sound(SoundKind.Bad); return; }
            Card pick = g.PickCharacter("호크아이 — 버릴 카드", g.Hand.ToList());
            if (pick == null) return;
            int x = pick.Def.Res.Count;   // 인쇄된 기본 자원 수 (0이면 피해 0 — v3.13.3)
            c.Exhausted = true;
            g.DiscardFromHand(pick, "호크아이");
            if (x <= 0) { g.Say($"호크아이: {pick.Name}에는 인쇄된 자원이 없어 피해를 주지 않습니다."); return; }
            Card t = g.PickEnemy($"호크아이 — 피해 {x}", true, true, true);
            if (t == null) return;
            g.Say($"호크아이: {pick.Name} 버림 → {t.Name}에게 피해 {x}");
            g.DealDamage(t, x, false, "호크아이");
            return;
        }
    }
    /// <summary>04013 — 골리앗 — 행동 (단계당 최대 1회)</summary>
    [CardHandler("04013", Trigger = CardTrigger.Activate, Pack = "wave2")]
    public sealed class Wave2Activate_04013 : IActivateHandler
    {
        public void Activate(CardRuntime rt, Card c)
        {
            Game g = rt.Game;
            if (g.IsTextBlanked(c)) { g.Say(g.TextBlankBlock(c)); g.Ui.Sound(SoundKind.Deny); return; }
            // 웨이브2 재검사 — 원문에 소진 비용이 없다("Action: Goliath gets +4 ATK...").
            //  소진시키면 정작 +4로 기본 공격을 할 수 없으므로 소진 검사·소진을 하지 않는다.
            // v3.15.7 — "(단계당 최대 1회)" — 재준비되어도 같은 플레이어 페이즈에 두 번 쓸 수 없다.
            // v3.15.17 — Limit once per 공용 게이트로 이관(RRG p.26-27). 카드별 인스턴스 한도(PerInstance)라
            //   골리앗이 2장 있어도 각각 단계당 1회씩 쓸 수 있다(옛 공용 bool 은 둘째 장까지 막았다).
            if (!g.LimitUsage.CanUse(LimitRegistry.ForAbility("04013", "action"), c, g.Active)) { g.Say("골리앗의 행동은 단계당 1회만 사용할 수 있습니다."); g.Ui.Sound(SoundKind.Deny); return; }
            g.LimitUsage.TryConsume(LimitRegistry.ForAbility("04013", "action"), c, g.Active);
            g.W5FAddPhaseTemp(c, 4, 0);   // 구간5B — 페이즈 끝까지
            g.GoliathBoosted = c;
            g.Say("골리앗: 페이즈 끝까지 공격 +4 (페이즈 끝에 버립니다)");
            return;
        }
    }
    /// <summary>04020 — 워 머신 — 강인함</summary>
    [CardHandler("04020", Trigger = CardTrigger.AllyEnter, Pack = "wave2")]
    public sealed class Wave2Ally_04020 : IAllyEnterHandler
    {
        public void OnEnterPlay(CardRuntime rt, Card ally)
        {
            Game g = rt.Game;
            g.AddStatus(ally, Status.Tough, "강인함");
            return;
        }
    }
    /// <summary>04040 — 스파이더걸 — 하수인 하나 기절 + 혼란</summary>
    [CardHandler("04040", Trigger = CardTrigger.AllyEnter, Pack = "wave2")]
    public sealed class Wave2Ally_04040 : IAllyEnterHandler
    {
        public void OnEnterPlay(CardRuntime rt, Card ally)
        {
            Game g = rt.Game;
            // 웨이브2 재검사 — 원문은 "After you play Spider-Girl from your hand"다.
            //  놓기(put into play)·버린 더미에서 플레이한 경우에는 발동하지 않는다.
            if (!g.AllyEnteringFromHand) return;
            // v3.15.17 — 공개 과정 반응 연기(G, RRG v1.8 p.38): 이 반응이 공개 과정 중에
            //   격발되면 공개 1~4단계가 끝날 때까지 대기한다. 공개 밖이면 바로 해결한다.
            if (g.TryDeferRevealResponse("스파이더걸", "동료가 들어온 뒤", () => { ResolveEnter(rt, ally); return true; })) return;
            ResolveEnter(rt, ally);
        }

        private void ResolveEnter(CardRuntime rt, Card ally)
        {
            Game g = rt.Game;
            if (g.IsTextBlanked(ally)) return;
            var minions = g.Minions.ToList();
            if (minions.Count == 0) return;
            // 웨이브2 재검사 — 선택 반응("Response")이라 거절할 수 있게 묻는다.
            var offer = new ChoicePrompt
            {
                Title = "스파이더걸",
                Message = "반응으로 하수인 하나를 기절시키고 혼란에 빠뜨릴까요?",
                PreviewCode = "04040",
                CancelLabel = "넘어간다"
            };
            offer.Add("반응 사용 — 기절 + 혼란");
            if (g.Choose(offer) != 0) return;
            Card t = minions.Count == 1 ? minions[0] : g.PickCharacter("스파이더걸 — 기절+혼란", minions);
            if (t == null) return;
            g.AddStatus(t, Status.Stunned, "기절");
            g.AddStatus(t, Status.Confused, "혼란");
            return;
        }
    }
    /// <summary>04045 — 스파이더맨 — 부가 음모 위협 [per_hero]3</summary>
    [CardHandler("04045", Trigger = CardTrigger.AllyEnter, Pack = "wave2")]
    public sealed class Wave2Ally_04045 : IAllyEnterHandler
    {
        public void OnEnterPlay(CardRuntime rt, Card ally)
        {
            Game g = rt.Game;
            // 웨이브2 재검사 — 원문은 "After you play Spider-Man from your hand"다.
            //  놓기(put into play)·버린 더미에서 플레이한 경우에는 발동하지 않는다.
            if (!g.AllyEnteringFromHand) return;
            // v3.15.17 — 공개 과정 반응 연기(G, RRG v1.8 p.38): 이 반응이 공개 과정 중에
            //   격발되면 공개 1~4단계가 끝날 때까지 대기한다. 공개 밖이면 바로 해결한다.
            if (g.TryDeferRevealResponse("스파이더맨", "동료가 들어온 뒤", () => { ResolveEnter(rt, ally); return true; })) return;
            ResolveEnter(rt, ally);
        }

        private void ResolveEnter(CardRuntime rt, Card ally)
        {
            Game g = rt.Game;
            var schemes = g.VisibleSideSchemes().Where(s => s.Threat > 0).ToList(); // 구간11 재검수 B: 3B 제외
            if (schemes.Count == 0) return;
            // 웨이브2 재검사 — 선택 반응("Response")이라 거절할 수 있게 묻는다.
            var offer = new ChoicePrompt
            {
                Title = "스파이더맨",
                Message = $"반응으로 부가 음모 하나에서 위협 {3 * g.PlayerCount}을 제거할까요?",
                PreviewCode = "04045",
                CancelLabel = "넘어간다"
            };
            offer.Add("반응 사용 — 위협 제거");
            if (g.Choose(offer) != 0) return;
            Card s = schemes.Count == 1 ? schemes[0] : g.PickCharacter("스파이더맨 — 위협 제거", schemes);
            if (s == null) return;
            // v2.0 Phase 3 (4.3 H) — [per_hero] 3 → 2인은 6
            g.RemoveThreat(s, 3 * g.PlayerCount, "스파이더맨");
            return;
        }
    }
    /// <summary>04097 — 문 나이트 — [wild] 소비 → 2장</summary>
    [CardHandler("04097", Trigger = CardTrigger.AllyEnter, Pack = "wave2")]
    public sealed class Wave2Ally_04097 : IAllyEnterHandler
    {
        public void OnEnterPlay(CardRuntime rt, Card ally)
        {
            // v3.15.17 — 공개 과정 반응 연기(G, RRG v1.8 p.38): 이 반응이 공개 과정 중에
            //   격발되면 공개 1~4단계가 끝날 때까지 대기한다. 공개 밖이면 바로 해결한다.
            Game g = rt.Game;
            // 웨이브2 재검사 — 원문 "After you play X from your hand": 손에서 플레이한 경우에만
            // 발동한다(놓기·버린 더미에서 플레이는 제외, PlayingPayment가 손 플레이의 증거).
            if (g.PlayingPayment == null) return;
            if (g.TryDeferRevealResponse("문 나이트", "동료가 들어온 뒤", () => { ResolveEnter(rt, ally); return true; })) return;
            ResolveEnter(rt, ally);
        }

        private void ResolveEnter(CardRuntime rt, Card ally)
        {
            Game g = rt.Game;
            g.OfferAllyResourceResponse(ally, "wild", "카드 2장을 뽑습니다", () => g.DrawToHand(2));
            return;
        }
    }
    /// <summary>04098 — 샹치 — [energy] 소비 → 적 기절</summary>
    [CardHandler("04098", Trigger = CardTrigger.AllyEnter, Pack = "wave2")]
    public sealed class Wave2Ally_04098 : IAllyEnterHandler
    {
        public void OnEnterPlay(CardRuntime rt, Card ally)
        {
            // v3.15.17 — 공개 과정 반응 연기(G, RRG v1.8 p.38): 이 반응이 공개 과정 중에
            //   격발되면 공개 1~4단계가 끝날 때까지 대기한다. 공개 밖이면 바로 해결한다.
            Game g = rt.Game;
            // 웨이브2 재검사 — 원문 "After you play X from your hand": 손에서 플레이한 경우에만
            // 발동한다(놓기·버린 더미에서 플레이는 제외, PlayingPayment가 손 플레이의 증거).
            if (g.PlayingPayment == null) return;
            if (g.TryDeferRevealResponse("샹치", "동료가 들어온 뒤", () => { ResolveEnter(rt, ally); return true; })) return;
            ResolveEnter(rt, ally);
        }

        private void ResolveEnter(CardRuntime rt, Card ally)
        {
            Game g = rt.Game;
            g.OfferAllyResourceResponse(ally, "energy", "적 하나를 기절시킵니다", () =>
            {
                Card t = g.PickEnemy("샹치 — 기절", true, true, true);
                if (t != null) g.AddStatus(t, Status.Stunned, "기절");
            });
            return;
        }
    }
    /// <summary>04099 — 화이트 타이거 — [mental] 소비 → 위협 3</summary>
    [CardHandler("04099", Trigger = CardTrigger.AllyEnter, Pack = "wave2")]
    public sealed class Wave2Ally_04099 : IAllyEnterHandler
    {
        public void OnEnterPlay(CardRuntime rt, Card ally)
        {
            // v3.15.17 — 공개 과정 반응 연기(G, RRG v1.8 p.38): 이 반응이 공개 과정 중에
            //   격발되면 공개 1~4단계가 끝날 때까지 대기한다. 공개 밖이면 바로 해결한다.
            Game g = rt.Game;
            // 웨이브2 재검사 — 원문 "After you play X from your hand": 손에서 플레이한 경우에만
            // 발동한다(놓기·버린 더미에서 플레이는 제외, PlayingPayment가 손 플레이의 증거).
            if (g.PlayingPayment == null) return;
            if (g.TryDeferRevealResponse("화이트 타이거", "동료가 들어온 뒤", () => { ResolveEnter(rt, ally); return true; })) return;
            ResolveEnter(rt, ally);
        }

        private void ResolveEnter(CardRuntime rt, Card ally)
        {
            Game g = rt.Game;
            g.OfferAllyResourceResponse(ally, "mental", "음모 하나에서 위협 3 제거", () =>
            {
                Card s = g.PickSchemeForThreatRemoval(3);
                if (s != null) g.RemoveThreat(s, 3, "화이트 타이거");
            });
            return;
        }
    }
    /// <summary>04100 — 엘렉트라 — [physical] 소비 → 피해 3</summary>
    [CardHandler("04100", Trigger = CardTrigger.AllyEnter, Pack = "wave2")]
    public sealed class Wave2Ally_04100 : IAllyEnterHandler
    {
        public void OnEnterPlay(CardRuntime rt, Card ally)
        {
            // v3.15.17 — 공개 과정 반응 연기(G, RRG v1.8 p.38): 이 반응이 공개 과정 중에
            //   격발되면 공개 1~4단계가 끝날 때까지 대기한다. 공개 밖이면 바로 해결한다.
            Game g = rt.Game;
            // 웨이브2 재검사 — 원문 "After you play X from your hand": 손에서 플레이한 경우에만
            // 발동한다(놓기·버린 더미에서 플레이는 제외, PlayingPayment가 손 플레이의 증거).
            if (g.PlayingPayment == null) return;
            if (g.TryDeferRevealResponse("엘렉트라", "동료가 들어온 뒤", () => { ResolveEnter(rt, ally); return true; })) return;
            ResolveEnter(rt, ally);
        }

        private void ResolveEnter(CardRuntime rt, Card ally)
        {
            Game g = rt.Game;
            g.OfferAllyResourceResponse(ally, "physical", "적 하나에게 피해 3", () =>
            {
                Card t = g.PickEnemy("엘렉트라 — 피해 3", true, true, true);
                if (t != null) g.DealDamage(t, 3, false, "엘렉트라");
            });
            return;
        }
    }
    /// <summary>04026 — 범죄의 과거(클린트 바튼)</summary>
    [CardHandler("04026", Trigger = CardTrigger.Obligation, Pack = "wave2")]
    public sealed class Wave2Obligation_04026 : IObligationHandler
    {
        public void ResolveSecondOption(CardRuntime rt, Card c)
        {
            Game g = rt.Game;
            // 2026-12-12 사용자 결정(의무 통일) — 활이 없으면 두 번째 선택지는 고를 수 없다.
            // 한 가지라도 가능하면 무조건 행하고, 둘 다 불가하면 효과 없이 버린다.
            bool bowAvailable = g.HawkeyeBowCard != null;
            if (g.Form == Form.Hero)
            {
                // 활을 버릴 수 없으면 일상 전환해 첫 선택지를 고를 수 있는 한 전환을 거부할 수 없다.
                bool mustFlip = !bowAvailable && !g.Identity.Exhausted;
                var p = new ChoicePrompt
                {
                    Title = c.Def.Ko,
                    Message = mustFlip ? "호크아이의 활이 없어 일상 형태로 전환해야 합니다." : "일상 형태로 전환할 수 있습니다.",
                    PreviewCode = c.Def.Code,
                    Cancelable = false
                };
                p.Add("일상 형태로 전환한다");
                if (!mustFlip) p.Add("히어로 형태를 유지한다");
                if (g.Choose(p) == 0)
                {
                    if (!g.ChangeFormByEffect())
                        g.Say($"{c.Name}: 형태를 바꾸지 못합니다.");
                }
            }
            // v3.15.7 — "클린트 바튼을 소진"은 일상 형태의 클린트만 소진할 수 있다(히어로를 소진할 수 없다).
            bool canRemove = g.Form == Form.AlterEgo && !g.Identity.Exhausted;
            if (!canRemove && !bowAvailable)
            {
                g.Say($"{c.Name}: 고를 수 있는 선택지가 없어 효과 없이 버립니다.");
                c.Zone = Zone.EncounterDiscard;
                g.EncounterDiscard.Add(c);
                return;
            }
            var q = new ChoicePrompt { Title = c.Def.Ko, PreviewCode = c.Def.Code, Cancelable = false };
            q.Add("클린트 바튼을 소진 → 이 카드를 게임에서 제거", "remove", null, canRemove);
            q.Add("플레이 영역에서 호크아이의 활을 버리고 이 카드를 버린다", "bow",
                bowAvailable ? null : "호크아이의 활이 없어 고를 수 없습니다", bowAvailable);
            int pick = g.Choose(q);
            if (pick == 0 && !canRemove) pick = 1;
            if (pick == 1 && !bowAvailable) pick = 0;
            if (pick < 0) pick = canRemove ? 0 : 1;
            if (pick == 0)
            {
                g.Identity.Exhausted = true;
                c.Zone = Zone.Removed;
                g.Say("범죄의 과거: 클린트 바튼을 소진하고 이 카드를 게임에서 제거합니다.");
            }
            else
            {
                Card bow = g.HawkeyeBowCard;
                if (bow != null) { g.DiscardFromPlay(bow, "범죄의 과거"); g.Say("범죄의 과거: 호크아이의 활을 버립니다."); }
                else g.Say("범죄의 과거: 호크아이의 활이 없습니다.");
                c.Zone = Zone.EncounterDiscard;
                g.EncounterDiscard.Add(c);
            }
            return;
        }
    }
    /// <summary>04053 — 불확실한 충성심(제시카 드류)</summary>
    [CardHandler("04053", Trigger = CardTrigger.Obligation, Pack = "wave2")]
    public sealed class Wave2Obligation_04053 : IObligationHandler
    {
        public void ResolveSecondOption(CardRuntime rt, Card c)
        {
            Game g = rt.Game;
            // 2026-12-15 제보 — 실물 인쇄에 "You may flip to alter-ego form. Choose:"가 있다
            //  (데이터 textEn에서 누락돼 전환 창이 안 떴다). 두 번째 선택지가 항상 가능하므로
            //  전환은 강제하지 않는다.
            if (g.Form == Form.Hero)
            {
                var p = new ChoicePrompt
                {
                    Title = c.Def.Ko,
                    Message = "일상 형태로 전환할 수 있습니다.",
                    PreviewCode = c.Def.Code,
                    Cancelable = false
                };
                p.Add("일상 형태로 전환한다");
                p.Add("히어로 형태를 유지한다");
                if (g.Choose(p) == 0)
                {
                    if (!g.ChangeFormByEffect())
                        g.Say($"{c.Name}: 형태를 바꾸지 못합니다.");
                }
            }
            // "제시카 드류를 소진"은 일상 형태에서만 가능하다.
            bool canRemove = g.Form == Form.AlterEgo && !g.Identity.Exhausted;
            // 두 번째 선택지(위협 3)는 항상 가능하므로 둘 다 불가인 경우는 없고, 취소로 빠져나갈 수 없다.
            var q = new ChoicePrompt { Title = c.Def.Ko, PreviewCode = c.Def.Code, Cancelable = false };
            q.Add("제시카 드류를 소진 → 이 카드를 게임에서 제거", "remove",
                canRemove ? null : "일상 형태가 아니거나 이미 소진되어 고를 수 없습니다", canRemove);
            q.Add("메인 음모에 위협 3을 놓고 이 카드를 버린다", "threat");
            int pick = g.Choose(q);
            if (pick == 0 && !canRemove) pick = 1;
            if (pick < 0) pick = canRemove ? 0 : 1;
            if (pick == 0)
            {
                g.Identity.Exhausted = true;
                c.Zone = Zone.Removed;
                g.Say("불확실한 충성심: 제시카 드류를 소진하고 이 카드를 게임에서 제거합니다.");
            }
            else
            {
                g.PlaceThreat(g.MainScheme, 3, "불확실한 충성심");
                c.Zone = Zone.EncounterDiscard;
                g.EncounterDiscard.Add(c);
            }
            return;
        }
    }
    /// <summary>
    /// 04163~04166 — 익스퍼트 캠페인 의무.
    /// v3.15.7 — 인쇄 그대로: 일상 행동의 **비용을 지불해야** 이 카드를 버릴 수 있다.
    ///  04163 일상 소진 + [mental] / 04164 덱 위 5장 버리기 + [physical] /
    ///  04165 조우 카드 1장 받기 + [energy] / 04166 피해 2 + [wild].
    ///  인쇄문은 "discard this card"이므로 게임에서 제거(Zone.Removed)가 아니라 조우 버린 더미로 보낸다.
    /// </summary>
    [CardHandler("04163", Trigger = CardTrigger.Obligation, Pack = "wave2")]
    [CardHandler("04164", Trigger = CardTrigger.Obligation, Pack = "wave2")]
    [CardHandler("04165", Trigger = CardTrigger.Obligation, Pack = "wave2")]
    [CardHandler("04166", Trigger = CardTrigger.Obligation, Pack = "wave2")]
    public sealed class Wave2Obligation_04163 : IObligationHandler
    {
        public void ResolveSecondOption(CardRuntime rt, Card c)
        {
            Game g = rt.Game;
            if (g.Form == Form.AlterEgo)
            {
                string cost = CostText(c.Def.Code);
                var p = new ChoicePrompt
                {
                    Title = c.Def.Ko,
                    Message = $"일상 행동: {cost} → 이 카드를 버립니다.",
                    PreviewCode = c.Def.Code
                };
                p.Add("비용을 지불하고 버린다");
                p.Add("넘어간다");
                if (g.Choose(p) == 0)
                {
                    if (PayCost(g, c)) { DiscardObligation(g, c); return; }
                    g.Say($"{c.Name}: 비용을 지불하지 못해 카드가 남습니다.");
                }
            }
            c.Zone = Zone.Play;
            g.Play.Add(c);
            g.Say($"{c.Name}: 이 카드가 당신 앞에 남습니다.");
            return;
        }

        internal static string CostText(string code)
        {
            switch (code)
            {
                case "04163": return "일상 형태를 소진하고 [mental] 자원 1개를 소비";
                case "04164": return "덱 맨 위 5장을 버리고 [physical] 자원 1개를 소비";
                case "04165": return "자신에게 조우 카드 1장을 주고 [energy] 자원 1개를 소비";
                case "04166": return "피해 2점을 받고 [wild] 자원 1개를 소비";
                default: return "비용을 지불";
            }
        }

        /// <summary>카드별 비용을 지불한다 — 하나라도 못 내면 false(카드는 남는다).</summary>
        internal static bool PayCost(Game g, Card c)
        {
            switch (c.Def.Code)
            {
                case "04163":
                    if (g.Identity.Exhausted) { g.Say("졸라의 알고리즘: 일상 형태가 이미 소진되었습니다."); g.Ui.Sound(SoundKind.Deny); return false; }
                    if (!PayResource(g, c, "mental")) return false;
                    g.Identity.Exhausted = true;
                    return true;
                case "04164":
                {
                    if (!PayResource(g, c, "physical")) return false;
                    // 전수조사 구간7 — RRG v1.8 PLAYER DECK: 버리는 도중 덱이 비면
                    //   재셔플(뒷면 조우 카드 포함) 뒤 새 덱에서 더 버리지 않는다.
                    //   옛 '결정 20'(모자란 만큼 채워 버리기)은 되돌린다.
                    if (g.Deck.Count == 0) g.RefillPlayerDeckIfEmpty();
                    int discarded = 0;
                    while (discarded < 5 && g.Deck.Count > 0)
                    {
                        Card top = g.TopDiscardCandidate();
                        if (top == null) break;
                        discarded++;
                    }
                    if (discarded > 0 && g.Deck.Count == 0) g.RefillPlayerDeckIfEmpty();
                    g.Say($"의료 응급 상황: 덱 맨 위 {discarded}장을 버립니다.");
                    return true;
                }
                case "04165":
                    if (!PayResource(g, c, "energy")) return false;
                    // 웨이브2 재검사 — "deal yourself an encounter card"는 뒷면 지급이다
                    //  (RRG DEAL). 전에는 즉시 공개해 해결했다.
                    g.Say("계엄령: 자신에게 뒷면 조우 카드 1장을 줍니다.");
                    g.Wave3GiveFacedownEncounter(g.Active, c.Name);
                    return !g.GameEnded;
                case "04166":
                    if (!PayResource(g, c, "wild")) return false;
                    g.Say("반영웅 선전: 피해 2점을 받습니다.");
                    g.HitIdentity(2, c.Name);
                    return !g.GameEnded;
                default: return false;
            }
        }

        /// <summary>지정 자원 1개를 소비한다. wild 는 [wild] 자원만 인정한다.</summary>
        private static bool PayResource(Game g, Card c, string type)
        {
            var opts = g.BuildPaymentOptions(null)
                .Where(o => type == "wild" ? o.Type == "wild" : (o.Type == type || o.Type == "wild"))
                .ToList();
            if (opts.Count == 0)
            {
                g.Say($"{c.Name}: 지불할 자원이 없습니다.");
                g.Ui.Sound(SoundKind.Bad);
                return false;
            }
            var req = new PaymentRequest
            {
                Title = c.Def.Ko,
                Message = "자원 1개를 소비합니다.",
                Card = c.Def,
                Cost = 1,
                CancelLabel = "취소"
            };
            req.Options.AddRange(opts);
            PaymentResult pay = g.Ui.Pay(req);
            if (pay == null || pay.Cancelled || pay.Total < 1) { g.Say($"{c.Name}: 결제를 취소했습니다."); return false; }
            g.ApplyPayment(pay, 1);
            return true;
        }

        internal static void DiscardObligation(Game g, Card c)
        {
            // 웨이브2 재검사 — 플레이 영역에서 일상 행동으로 버릴 때 Play 목록에
            //  남아 있으면 손패·수치·가속·턴 끝 피해 등 상시 효과가 계속 적용됐다.
            foreach (PlayerState p in g.Players) p.Play.Remove(c);
            c.Zone = Zone.EncounterDiscard;
            if (!g.EncounterDiscard.Contains(c)) g.EncounterDiscard.Add(c);
            g.Say($"{c.Name}: 의무를 버립니다(조우 버린 더미).");
        }
    }
    /// <summary>
    /// 04163~04166 — 플레이 영역에 남은 캠페인 의무의 **일상 행동**을 클릭으로 실행한다.
    /// (공개 시에는 ResolveSecondOption 이 묻고, 이후에는 이 핸들러가 같은 비용을 요구한다.)
    /// </summary>
    [CardHandler("04163", Trigger = CardTrigger.Activate, Pack = "wave2")]
    [CardHandler("04164", Trigger = CardTrigger.Activate, Pack = "wave2")]
    [CardHandler("04165", Trigger = CardTrigger.Activate, Pack = "wave2")]
    [CardHandler("04166", Trigger = CardTrigger.Activate, Pack = "wave2")]
    public sealed class Wave2Activate_04163 : IActivateHandler
    {
        public void Activate(CardRuntime rt, Card c)
        {
            Game g = rt.Game;
            if (g.Form != Form.AlterEgo)
            {
                g.Say($"{c.Name}의 일상 행동은 일상 형태에서만 사용할 수 있습니다.");
                g.Ui.Sound(SoundKind.Deny);
                return;
            }
            string cost = Wave2Obligation_04163.CostText(c.Def.Code);
            var p = new ChoicePrompt
            {
                Title = c.Def.Ko,
                Message = $"일상 행동: {cost} → 이 카드를 버립니다.",
                PreviewCode = c.Def.Code
            };
            p.Add("비용을 지불하고 버린다");
            p.Add("넘어간다");
            if (g.Choose(p) != 0) return;
            if (!Wave2Obligation_04163.PayCost(g, c))
            {
                g.Say($"{c.Name}: 비용을 지불하지 못해 카드가 남습니다.");
                return;
            }
            Wave2Obligation_04163.DiscardObligation(g, c);
        }
    }

    /// <summary>04030 — 저격 — 일상: 위협 3 / 히어로: 피해 3</summary>
    [CardHandler("04030", Trigger = CardTrigger.Treachery, Pack = "wave2")]
    public sealed class Wave2Treachery_04030 : ITreacheryHandler
    {
        public void ResolveWhenRevealed(CardRuntime rt, Card c)
        {
            Game g = rt.Game;
            if (g.Form == Form.AlterEgo) g.PlaceThreat(g.MainScheme, 3, c.Name);
            else g.HitIdentity(3, c.Name);
            return;
        }
    }
    /// <summary>04067 — 완전 자동 사격</summary>
    [CardHandler("04067", Trigger = CardTrigger.Treachery, Pack = "wave2")]
    public sealed class Wave2Treachery_04067 : ITreacheryHandler
    {
        public void ResolveWhenRevealed(CardRuntime rt, Card c)
        {
            Game g = rt.Game;
            if (g.Form == Form.AlterEgo) { g.Surge(c.Name); return; }
            {
                int n = g.Villain != null ? g.VillainAtk : 2;
                int icons = g.DiscardTopBoostIcons(n, c.Name);   // 구간14 재검수 A
                g.Say($"{c.Name}: 조우 덱 {n}장을 버려 부스트 아이콘 {icons}개 → 간접 피해 {icons}");
                if (icons > 0) g.AssignDamage(icons, c.Name);
            }
            return;
        }
    }
    /// <summary>04068 — 못처럼 단단한</summary>
    [CardHandler("04068", Trigger = CardTrigger.Treachery, Pack = "wave2")]
    public sealed class Wave2Treachery_04068 : ITreacheryHandler
    {
        public void ResolveWhenRevealed(CardRuntime rt, Card c)
        {
            Game g = rt.Game;
            if (g.Villain != null && !g.Villain.Tough) g.AddStatus(g.Villain, Status.Tough, "강인함");
            else if (g.Villain != null) g.Heal(g.Villain, 3);
            return;
        }
    }
    /// <summary>04069 — 무기고 습격 — 선동 1 + 무기 장착까지 버림</summary>
    [CardHandler("04069", Trigger = CardTrigger.Treachery, Pack = "wave2")]
    public sealed class Wave2Treachery_04069 : ITreacheryHandler
    {
        public void ResolveWhenRevealed(CardRuntime rt, Card c)
        {
            Game g = rt.Game;
            g.ApplyIncite(c);
            int guard = 0;
            while (guard++ < 60 && g.EncounterDeck.Count > 0)
            {
                Card top = g.TopEncounter();
                if (top == null) break;
                if (top.Def.Kind == CardType.Attachment && g.HasTrait(top, "Weapon"))
                {
                    g.Say($"무기고 습격: {Josa.QEul(top.Name)} 공개합니다.");
                    // v3.15.17 — 공개 유사 경로(H, RRG p.38): 직접 ResolveEncounter()로 공개하므로
                    //   공개 스코프를 열어, 이 공개의 반응이 공개가 끝날 때까지 대기하게 한다.
                    g.BeginRevealScope();
                    try { g.ResolveEncounter(top); }
                    finally { g.EndRevealScope(); }
                    break;
                }
                g.ToEncounterDiscard(top);
            }
            // 웨이브2 재검사 — 무기 장착을 찾지 못하고 조우 덱이 비면 그 자리에서 끝나고,
            //   일반 규칙대로 버린 더미를 재섞어 가속 토큰 1개를 놓는다(RRG Encounter Deck).
            g.ResetEncounterDeckIfEmpty();
            return;
        }
    }
    /// <summary>04091 — 눈사태! (부가 음모의 '공개될 때' — 2인은 DuoCards가 각 플레이어로 처리)</summary>
    [CardHandler("04091", Trigger = CardTrigger.SideSchemeEnter, Pack = "wave2")]
    public sealed class Wave2SchemeEnter_04091 : ISideSchemeEnterHandler
    {
        public void OnSideSchemeEnter(CardRuntime rt, Card c)
        {
            if (!rt.IsRevealed) return;   // '공개될 때' 전용 — 찾아서 놓기에는 발동하지 않는다
            Game g = rt.Game;
            var energy = g.BuildPaymentOptions(null).Where(o => o.Type == "energy" || o.Type == "wild").ToList();
            int dmg = (g.MainScheme != null && g.MainScheme.Counters >= 5) ? 3 : 2;
            var p = new ChoicePrompt
            {
                Title = c.Def.Ko,
                Message = $"[energy] 자원 1개를 소비하거나 간접 피해 {dmg}점을 받습니다.",
                PreviewCode = c.Def.Code,
                Cancelable = false
            };
            p.Add("자원을 소비한다", "pay", null, energy.Count > 0);
            p.Add($"간접 피해 {dmg}점을 받는다", "damage");
            int pick = g.Choose(p);
            if (pick == 0 && energy.Count > 0)
            {
                var req = new PaymentRequest { Title = c.Def.Ko, Card = c.Def, Cost = 1, RequireMix = "e", CancelLabel = "취소" };
                req.Options.AddRange(energy);
                PaymentResult pay = g.Ui.Pay(req);
                if (pay == null || pay.Cancelled || !Game.PaymentMeets(req, pay)) g.AssignDamage(dmg, c.Name);
                else g.ApplyPayment(pay, 1);
            }
            else g.AssignDamage(dmg, c.Name);
            return;
        }
    }
    /// <summary>04085 — 지연 작전</summary>
    [CardHandler("04085", Trigger = CardTrigger.Treachery, Pack = "wave2")]
    public sealed class Wave2Treachery_04085 : ITreacheryHandler
    {
        public void ResolveWhenRevealed(CardRuntime rt, Card c)
        {
            Game g = rt.Game;
            int delay = g.MainScheme != null ? g.MainScheme.Counters : 0;
            int n = delay / 2;
            // 웨이브2 재검사 — "If no threat was placed this way, this card gains surge."
            //   지연 카운터가 있어도 난입 등으로 위협이 전부 방지되면 쇄도를 얻는다.
            if (n > 0) g.PlaceThreat(g.MainScheme, n, c.Name);
            if ((n <= 0 || g.LastPlacedThreatAmount <= 0) && !g.GameEnded) g.Surge(c.Name);
            return;
        }
    }
    /// <summary>04086 — 휘두르는 바위</summary>
    [CardHandler("04086", Trigger = CardTrigger.Treachery, Pack = "wave2")]
    public sealed class Wave2Treachery_04086 : ITreacheryHandler
    {
        public void ResolveWhenRevealed(CardRuntime rt, Card c)
        {
            Game g = rt.Game;
            bool stone = g.Villain != null && g.HasTrait(g.Villain, "Stone");
            if (g.Form == Form.AlterEgo)
            {
                // v3.15.7 — "이번 활성화에 암약 +1": VillainTempSchBonus 로 이 활성화에만 적용하고 되돌린다.
                if (stone) g.VillainTempSchBonus += 1;
                try { g.VillainScheming(c.Name + (stone ? " (돌 +1)" : "")); }
                finally { if (stone) g.VillainTempSchBonus -= 1; }
            }
            else
            {
                // v3.15.7 — "이번 활성화에 공격 +1": Villain.TempAtk 는 어느 초기화에도 지워지지 않아
                //  예전에는 영구 보정이 되었다. 이 활성화 동안만 올렸다가 바로 되돌린다.
                if (stone && g.Villain != null) g.Villain.TempAtk += 1;
                try { g.VillainAttacks(c.Name + (stone ? " (돌 +1)" : "")); }
                finally { if (stone && g.Villain != null) g.Villain.TempAtk -= 1; }
            }
            return;
        }
    }
    /// <summary>04087 — 강철 발차기</summary>
    [CardHandler("04087", Trigger = CardTrigger.Treachery, Pack = "wave2")]
    public sealed class Wave2Treachery_04087 : ITreacheryHandler
    {
        public void ResolveWhenRevealed(CardRuntime rt, Card c)
        {
            Game g = rt.Game;
            bool metal = g.Villain != null && g.HasTrait(g.Villain, "Metal");
            if (g.Form == Form.AlterEgo) g.PlaceThreat(g.MainScheme, metal ? 3 : 2, c.Name);
            else g.AssignDamage(metal ? 4 : 3, c.Name);
            return;
        }
    }
    /// <summary>04088 — 꿰뚫는 가시</summary>
    [CardHandler("04088", Trigger = CardTrigger.Treachery, Pack = "wave2")]
    public sealed class Wave2Treachery_04088 : ITreacheryHandler
    {
        public void ResolveWhenRevealed(CardRuntime rt, Card c)
        {
            Game g = rt.Game;
            if (g.Hand.Count > 0) g.DiscardFromHand(g.Hand[g.Rng.Next(g.Hand.Count)], c.Name);
            bool wood = g.Villain != null && g.HasTrait(g.Villain, "Wood");
            if (wood)
            {
                // v3.15.7 — "card you control" — 업그레이드·서포트 뿐 아니라 동료 등 조종하는 카드 전부.
                // 사용자 결정(2026-12-12) — 장착된 플레이어 업그레이드(아이덴티티·동료에 붙은 것)는
                // Play 목록에 없어 후보에서 빠지던 것을 포함한다. 아이덴티티 자체는 제외.
                // 조우 장착물(아이덴티티에 붙은 의무성 장착 등)은 조종하는 카드가 아니라 제외한다.
                // 2026-12-24 전수조사 구간6: 환경 카드는 조종하는 카드가 아니라 후보에서 제외.
                // 조우 진영 카드도 "card you control"이 아니므로 제외한다.
                var cands = g.Play.Where(x => x.Def != null && !x.Def.Permanent && x.Def.Faction != Faction.Encounter &&
                    (x.Def.Kind == CardType.Upgrade || x.Def.Kind == CardType.Support ||
                     x.Def.Kind == CardType.Ally || x.Def.Kind == CardType.Attachment)).ToList(); // 영속 카드는 버림 대상이 될 수 없다
                var hosts = new List<Card>();
                if (g.Identity != null) hosts.Add(g.Identity);
                hosts.AddRange(g.Play.Where(x => x.Def != null && x.Def.Kind == CardType.Ally));
                foreach (Card h in hosts)
                    foreach (Card a in h.Attachments)
                        if (a.Def != null && !a.Def.Permanent && a.Def.Faction != Faction.Encounter && !cands.Contains(a))
                            cands.Add(a);
                if (cands.Count > 0)
                {
                    Card pick = g.PickCharacter("버릴 카드", cands, true);
                    if (pick != null) g.DiscardFromPlay(pick, c.Name);
                }
                else g.Say("꿰뚫는 가시: 버릴 카드가 없습니다.");
            }
            return;
        }
    }
    /// <summary>04089 — 변형 복제</summary>
    [CardHandler("04089", Trigger = CardTrigger.Treachery, Pack = "wave2")]
    public sealed class Wave2Treachery_04089 : ITreacheryHandler
    {
        public void ResolveWhenRevealed(CardRuntime rt, Card c)
        {
            Game g = rt.Game;
            bool ice = g.HasTrait(g.Villain, "Ice"), metal = g.HasTrait(g.Villain, "Metal"),
                 stone = g.HasTrait(g.Villain, "Stone"), wood = g.HasTrait(g.Villain, "Wood");
            if (ice) { g.Identity.Exhausted = true; g.Say($"{c.Name}: 얼음 — 아이덴티티 소진"); }
            if (metal) { g.AddStatus(g.Villain, Status.Tough, "강인함"); g.Heal(g.Villain, 1); }
            if (stone && g.Villain != null)
            {
                // 2026-12-24 전수조사 구간6(사용자 결정): 뒷면 부스트 카드를 지금 뽑아
                // 빌런에게 놓는다. 다음 활성화에 그 카드가 부스트로 공개된다.
                g.MtsGiveFacedownBoost(c.Name + ": 돌");
            }
            if (wood && g.Hand.Count > 0) g.DiscardFromHand(g.Hand[g.Rng.Next(g.Hand.Count)], c.Name);
            return;
        }
    }
    /// <summary>04090 — 얼음 손아귀</summary>
    [CardHandler("04090", Trigger = CardTrigger.Treachery, Pack = "wave2")]
    public sealed class Wave2Treachery_04090 : ITreacheryHandler
    {
        public void ResolveWhenRevealed(CardRuntime rt, Card c)
        {
            Game g = rt.Game;
            g.AddStatus(g.Identity, Status.Stunned, "기절");
            bool ice = g.HasTrait(g.Villain, "Ice");
            if (ice) g.AssignDamage(2, c.Name);
            return;
        }
    }
    /// <summary>04105 — 모방</summary>
    [CardHandler("04105", Trigger = CardTrigger.Treachery, Pack = "wave2")]
    public sealed class Wave2Treachery_04105 : ITreacheryHandler
    {
        public void ResolveWhenRevealed(CardRuntime rt, Card c)
        {
            Game g = rt.Game;
            // v3.15.7 — "Discard the top 5 cards of your deck" — 그대로 버린다(드로우 반응이 끼어들지 않는다).
            var dumped = new List<Card>();
            for (int i = 0; i < 5 && g.Deck.Count > 0; i++)
            {
                Card top = g.TopDiscardCandidate();   // 봇 검수(별건) — 공용 덱 위 버리기(거울의 미로·재순환·반응)
                if (top == null) break;
                dumped.Add(top);
                g.Say($"{c.Name}: 덱 맨 위 {Josa.QEul(top.Name)} 버립니다.");
            }
            // 웨이브2 재검사 — 버리는 도중 덱이 비면 버린 더미를 섞어 새 덱을 만들고 뒷면 조우
            // 카드 1장을 받는다(RRG PLAYER DECK). 새 덱에서 더 버리지는 않는다.
            if (dumped.Count > 0 && g.Deck.Count == 0 && g.Discard.Count > 0)
                g.RefillPlayerDeckIfEmpty();   // 2026-12-24 — 공용 재순환(해결 중 이벤트 제외)
            bool hit = g.Form == Form.AlterEgo
                ? dumped.Any(x => g.HasTrait(x, "Thwart"))
                : dumped.Any(x => g.HasTrait(x, "Attack"));
            if (hit)
            {
                if (g.Form == Form.AlterEgo) g.VillainScheming(c.Name);
                else g.VillainAttacks(c.Name);
            }
            else g.Say($"{c.Name}: 조건에 맞는 카드가 없어 효과가 없습니다.");
            return;
        }
    }
    /// <summary>04106 — 하이드라에게 쫓기다</summary>
    [CardHandler("04106", Trigger = CardTrigger.Treachery, Pack = "wave2")]
    public sealed class Wave2Treachery_04106 : ITreacheryHandler
    {
        public void ResolveWhenRevealed(CardRuntime rt, Card c)
        {
            Game g = rt.Game;
            g.ApplyIncite(c);
            if (g.Form == Form.Hero)
            {
                g.HitIdentity(1, c.Name);
                if (g.Hand.Count > 0) g.DiscardFromHand(g.Hand[g.Rng.Next(g.Hand.Count)], c.Name);
            }
            return;
        }
    }
    /// <summary>04120 — 정신 광선</summary>
    [CardHandler("04120", Trigger = CardTrigger.Treachery, Pack = "wave2")]
    public sealed class Wave2Treachery_04120 : ITreacheryHandler
    {
        public void ResolveWhenRevealed(CardRuntime rt, Card c)
        {
            Game g = rt.Game;
            if (g.Form == Form.AlterEgo)
            {
                g.VillainScheming(c.Name);
                g.AddStatus(g.Identity, Status.Confused, "혼란");
            }
            else
            {
                g.VillainAttacks(c.Name);
                g.AddStatus(g.Identity, Status.Stunned, "기절");
            }
            return;
        }
    }
    /// <summary>04121 — 기술적 강화</summary>
    [CardHandler("04121", Trigger = CardTrigger.Treachery, Pack = "wave2")]
    public sealed class Wave2Treachery_04121 : ITreacheryHandler
    {
        public void ResolveWhenRevealed(CardRuntime rt, Card c)
        {
            Game g = rt.Game;
            g.ApplyIncite(c);
            if (g.MainScheme != null) { g.MainScheme.Counters++; g.Say($"{c.Name}: 실험 카운터 +1 (총 {g.MainScheme.Counters})"); }
            return;
        }
    }
    /// <summary>04136 — 앙숙</summary>
    [CardHandler("04136", Trigger = CardTrigger.Treachery, Pack = "wave2")]
    public sealed class Wave2Treachery_04136 : ITreacheryHandler
    {
        public void ResolveWhenRevealed(CardRuntime rt, Card c)
        {
            Game g = rt.Game;
            int n = g.VisibleSideSchemes().Count; // 구간11 재검수 B: 3B 제외
            var chars = new List<Card>();
            // v3.15.7 — "소진할 캐릭터"이므로 이미 소진된 캐릭터는 고를 수 없다(아이덴티티도 포함).
            if (g.Identity != null && !g.Identity.Exhausted) chars.Add(g.Identity);
            chars.AddRange(g.Play.Where(x => x.Def.Kind == CardType.Ally && !x.Exhausted));
            for (int i = 0; i < n && chars.Count > 0; i++)
            {
                Card pick = chars.Count == 1 ? chars[0] : g.PickCharacter("소진할 캐릭터", chars, true);
                if (pick == null) break;
                pick.Exhausted = true;
                chars.Remove(pick);
                g.Say($"앙숙: {pick.Name} 소진");
            }
            if (n == 0) g.Say("앙숙: 부가 음모가 없어 효과가 없습니다.");
            return;
        }
    }
    /// <summary>04137 — 거짓 소문 퍼뜨리기</summary>
    [CardHandler("04137", Trigger = CardTrigger.Treachery, Pack = "wave2")]
    public sealed class Wave2Treachery_04137 : ITreacheryHandler
    {
        public void ResolveWhenRevealed(CardRuntime rt, Card c)
        {
            Game g = rt.Game;
            // 구간11 재검수 B — each scheme: 메인 음모(자기 시간대 3B) 1회 + 진짜 부가 음모만.
            if (g.MainScheme != null) g.PlaceThreat(g.MainScheme, 2, c.Name);
            foreach (Card s in g.VisibleSideSchemes()) g.PlaceThreat(s, 2, c.Name);
            return;
        }
    }
    /// <summary>04138 — 무한한 힘</summary>
    [CardHandler("04138", Trigger = CardTrigger.Treachery, Pack = "wave2")]
    public sealed class Wave2Treachery_04138 : ITreacheryHandler
    {
        public void ResolveWhenRevealed(CardRuntime rt, Card c)
        {
            Game g = rt.Game;
            if (g.Villain != null) g.AddStatus(g.Villain, Status.Tough, "강인함");
            if (g.Form == Form.AlterEgo) g.VillainScheming(c.Name);
            else g.VillainAttacks(c.Name);
            return;
        }
    }
    /// <summary>04057 — 하이드라 만세!</summary>
    [CardHandler("04057", Trigger = CardTrigger.Treachery, Pack = "wave2")]
    [CardHandler("04147", Trigger = CardTrigger.Treachery, Pack = "wave2")]
    public sealed class Wave2Treachery_04057 : ITreacheryHandler
    {
        public void ResolveWhenRevealed(CardRuntime rt, Card c)
        {
            Game g = rt.Game;
            // 웨이브2 재검사 — 03030(하이드라 만세!) 솔로 핸들러와 같은 판정으로 맞춘다.
            //  전에는 일상 형태여도 attacked=true로 처리해 공격도 탐색도 없었고,
            //  기절·소진 하수인도 공격한 것으로 셌으며, 탐색은 고정 코드 2종만 보고
            //  못 찾으면 원문에 없는 쇄도가 발생했다.
            bool attacked = false;
            if (g.Form == Form.Hero)
            {
                foreach (Card m in g.Minions.Where(x => g.HasTrait(x, "Hydra")
                        && (x.EngagedWith == null || x.EngagedWith == g.Active)).ToList())
                {
                    if (g.GameEnded) break;
                    // 기절로 공격이 일어나지 않으면 '공격받지 않은 플레이어'다.
                    // 소진한 하수인은 카드 효과 공격을 한다(2026-12-24 결정).
                    if (!m.Stunned) attacked = true;
                    g.Say($"하이드라 만세!: {Josa.Iga(m.Name)} 공격합니다.");
                    g.MinionAttack(m);
                }
            }
            else
            {
                g.Say("하이드라 만세!: 일상 형태라 하이드라 하수인이 공격하지 않습니다. (대체 효과)");
            }
            if (!attacked && !g.GameEnded)
            {
                // 조우 덱·버린 더미에서 [[하이드라]] 하수인을 찾아 고른다.
                // 찾을 수 없으면 아무것도 놓지 않고 덱만 섞는다(쇄도 없음).
                var candidates = g.EncounterDeck.Concat(g.EncounterDiscard)
                    .Where(x => x.Def.Kind == CardType.Minion && g.HasTrait(x, "Hydra")
                                && !g.DuplicateUniqueInPlay(x)).ToList();
                Card found = candidates.Count == 0 ? null
                    : candidates.Count == 1 ? candidates[0]
                    : g.PickSearchCandidate("하이드라 만세! — 교전 상태로 놓을 하이드라 하수인", candidates);
                if (found != null)
                {
                    g.EncounterDeck.Remove(found);
                    g.EncounterDiscard.Remove(found);
                    found.Zone = Zone.Play;
                    g.PutMinion(found, false);   // v3.15.8 — puts it into play
                }
                else g.Say("하이드라 만세!: 조우 덱·버린 더미에 [[하이드라]] 하수인이 없습니다.");
                g.Shuffle(g.EncounterDeck);   // v3.15.18 — 04057/04147 탐색(RRG p.39)
            }
            return;
        }
    }
    /// <summary>04150 — 무기 전문가</summary>
    [CardHandler("04150", Trigger = CardTrigger.Treachery, Pack = "wave2")]
    public sealed class Wave2Treachery_04150 : ITreacheryHandler
    {
        public void ResolveWhenRevealed(CardRuntime rt, Card c)
        {
            Game g = rt.Game;
            if (g.Form == Form.AlterEgo) g.VillainScheming(c.Name);
            else g.VillainAttacks(c.Name);
            if (g.Villain != null && g.Villain.Attachments.Any(a => g.HasTrait(a, "Weapon"))) g.Surge(c.Name);
            return;
        }
    }
    /// <summary>04151 — 충격 수류탄</summary>
    [CardHandler("04151", Trigger = CardTrigger.Treachery, Pack = "wave2")]
    public sealed class Wave2Treachery_04151 : ITreacheryHandler
    {
        public void ResolveWhenRevealed(CardRuntime rt, Card c)
        {
            Game g = rt.Game;
            if (g.Form == Form.AlterEgo)
            {
                bool was = g.Identity.Confused;
                g.AddStatus(g.Identity, Status.Confused, "혼란");
                g.PlaceThreat(g.MainScheme, was ? 2 : 1, c.Name);
            }
            else
            {
                bool was = g.Identity.Stunned;
                g.AddStatus(g.Identity, Status.Stunned, "기절");
                g.HitIdentity(was ? 2 : 1, c.Name);
            }
            return;
        }
    }
    /// <summary>04066 — 히드라 폭파병</summary>
    [CardHandler("04066", Trigger = CardTrigger.MinionEnter, Pack = "wave2")]
    public sealed class Wave2Minion_04066 : IMinionEnterHandler
    {
        public void OnMinionEnter(CardRuntime rt, Card m)
        {
            if (!rt.IsRevealed) return;   // v3.15.8 — When Revealed 전용: 찾아서 놓기(put into play)에는 발동하지 않는다
            Game g = rt.Game;
            var p = new ChoicePrompt
            {
                Title = m.Def.Ko,
                Message = "피해 2점을 받거나 메인 음모에 위협 1을 놓습니다.",
                PreviewCode = m.Def.Code,
                Cancelable = false
            };
            p.Add("피해 2점을 받는다");
            p.Add("메인 음모에 위협 1");
            if (g.Choose(p) == 0) g.HitIdentity(2, m.Def.Ko);
            else g.PlaceThreat(g.MainScheme, 1, m.Def.Ko);
            return;
        }
    }
    /// <summary>04114 — 궁극의 생체종 — 강인함</summary>
    [CardHandler("04114", Trigger = CardTrigger.MinionEnter, Pack = "wave2")]
    public sealed class Wave2Minion_04114 : IMinionEnterHandler
    {
        public void OnMinionEnter(CardRuntime rt, Card m)
        {
            Game g = rt.Game;
            g.AddStatus(m, Status.Tough, "강인함");
            return;
        }
    }
    /// <summary>04115 — 졸라의 돌연변이 — 기술 장착</summary>
    [CardHandler("04115", Trigger = CardTrigger.MinionEnter, Pack = "wave2")]
    public sealed class Wave2Minion_04115 : IMinionEnterHandler
    {
        public void OnMinionEnter(CardRuntime rt, Card m)
        {
            if (!rt.IsRevealed) return;   // v3.15.8 — When Revealed 전용: 찾아서 놓기(put into play)에는 발동하지 않는다
            Game g = rt.Game;
            int guard = 0;
            bool attached = false;
            while (guard++ < 60 && g.EncounterDeck.Count > 0)
            {
                Card top = g.TopEncounter();
                if (top == null) break;
                if (top.Def.Kind == CardType.Attachment && g.HasTrait(top, "Tech"))
                {
                    top.Zone = Zone.Play;
                    top.Host = m;
                    m.Attachments.Add(top);
                    // 결정 13 — 모든 [[테크]] 장착 대상. 사용 카운터 등 지속 효과 적용.
                    g.InitEntryCounters(top);
                    // 웨이브2 재검사 — 졸라 기술 장착(04117~04119)의 "체력 +2"는 지속 효과라
                    // 이 경로로 붙어도 적용된다(전에는 장착 핸들러 경로에서만 올랐다).
                    // 잔존 근사 11 — 04117~04119 +2는 MaxHp 게터 동적 보정
                    g.Say($"{m.Name}에게 {Josa.QEul(top.Name)} 장착합니다.");
                    attached = true;
                    break;
                }
                g.ToEncounterDiscard(top);
            }
            if (!attached) g.ResetEncounterDeckIfEmpty();   // 웨이브2 재검사 — 덱 소진 시 재섞기+가속
            return;
        }
    }
    /// <summary>04130 — 잠자는 자</summary>
    [CardHandler("04130", Trigger = CardTrigger.MinionEnter, Pack = "wave2")]
    public sealed class Wave2Minion_04130 : IMinionEnterHandler
    {
        public void OnMinionEnter(CardRuntime rt, Card m)
        {
            Game g = rt.Game;
            g.AddStatus(m, Status.Tough, "강인함");
            return;
        }
    }
    /// <summary>04131 — 히드라 엑소 병사</summary>
    [CardHandler("04131", Trigger = CardTrigger.MinionEnter, Pack = "wave2")]
    public sealed class Wave2Minion_04131 : IMinionEnterHandler
    {
        public void OnMinionEnter(CardRuntime rt, Card m)
        {
            Game g = rt.Game;
            g.AddStatus(m, Status.Tough, "강인함");
            return;
        }
    }
    /// <summary>04055 — 바이퍼의 야망 — 위협 [per_hero]1 추가</summary>
    [CardHandler("04055", Trigger = CardTrigger.SideSchemeEnter, Pack = "wave2")]
    public sealed class Wave2SchemeEnter_04055 : ISideSchemeEnterHandler
    {
        public void OnSideSchemeEnter(CardRuntime rt, Card s)
        {
            if (!rt.IsRevealed) return;   // v3.15.8 — When Revealed 전용: 찾아서 놓기(put into play)에는 발동하지 않는다
            Game g = rt.Game;
            // 2026-12-24 전수조사 구간6: 직접 가산하지 않고 위협 배치 창(방지·전환 난입)을 거친다.
            int before = s.Threat;
            g.PlaceThreat(s, g.PlayerCount, s.Name);
            g.Say($"{s.Name}: 위협 +{Math.Max(0, s.Threat - before)} (총 {s.Threat})");   // 구간6 재검수: 실제 놓인 양만 로그
            return;
        }
    }
    /// <summary>04071 — 몰린 직원들 — 조우 덱 맨 위에서 [per_hero] 1장을 버리고, 버린 부스트 아이콘 1개당 이곳에 위협 1</summary>
    [CardHandler("04071", Trigger = CardTrigger.SideSchemeEnter, Pack = "wave2")]
    public sealed class Wave2SchemeEnter_04071 : ISideSchemeEnterHandler
    {
        public void OnSideSchemeEnter(CardRuntime rt, Card s)
        {
            if (!rt.IsRevealed) return;   // v3.15.8 — When Revealed 전용: 찾아서 놓기(put into play)에는 발동하지 않는다
            Game g = rt.Game;
            int n = g.PlayerCount;
            // 구간6 재검수: 조우 덱 버리기는 덱이 비면 그 자리에서 멈추고
            // 재섞은 덱에서 이어 버리지 않는다(RRG Encounter Deck, 구간14 결정).
            var discarded = g.DiscardTopEncounterCards(n, s.Name);
            int icons = discarded.Count == 0 ? 0
                : g.CountBoostIcons(discarded.Sum(x => Math.Max(0, x.Def.Boost)), discarded);   // 구간14 재검수 A
            // 구간6: 직접 가산하지 않고 위협 배치 창을 거친다.
            int before = s.Threat;
            if (icons > 0) g.PlaceThreat(s, icons, s.Name);
            g.Say($"{s.Name}: 조우 덱 {discarded.Count}장을 버려 부스트 아이콘 {icons}개 → 이곳에 위협 +{Math.Max(0, s.Threat - before)} (총 {s.Threat})");
            return;
        }
    }
    /// <summary>04140 — 깨어난 잠자는 자</summary>
    [CardHandler("04140", Trigger = CardTrigger.SideSchemeEnter, Pack = "wave2")]
    public sealed class Wave2SchemeEnter_04140 : ISideSchemeEnterHandler
    {
        public void OnSideSchemeEnter(CardRuntime rt, Card s)
        {
            if (!rt.IsRevealed) return;   // v3.15.8 — When Revealed 전용: 찾아서 놓기(put into play)에는 발동하지 않는다
            Game g = rt.Game;
            Card sleeper = g.SetAside.FirstOrDefault(c => c.Def.Code == "04130");
            if (sleeper == null) sleeper = g.Minions.FirstOrDefault(c => c.Def.Code == "04130");
            if (sleeper == null) sleeper = g.TakeFromEncounter("04130");
            if (sleeper != null && g.Minions.Contains(sleeper))
            {
                // 결정 22 — 이미 다른 플레이어와 교전 중이어도 첫 플레이어 쪽으로 이동한다.
                PlayerState first = g.Players[Math.Max(0, Math.Min(g.Players.Count - 1, g.FirstPlayerIndex))];
                sleeper.EngagedWith = first;
                g.Say($"깨어난 잠자는 자: '잠자는 자'가 첫 번째 플레이어({first.Label})와 교전합니다.");
            }
            else if (sleeper != null) { g.SetAside.Remove(sleeper); g.PutMinionForFirstPlayer(sleeper, false); }   // 구간3 — put into play
            // 웨이브2 재검사 — 잠자는 자가 이미 격파·제거된 뒤에 공개되면 위협 0인
            //  이 음모가 영구히 남았다. 위협이 없는 부가 음모는 격파된다(RRG Defeat).
            else if (!g.Minions.Any(m => m != null && m.Def != null && m.Def.Code == "04130") && s.Threat <= 0)
            {
                g.Say("깨어난 잠자는 자: '잠자는 자'가 플레이에 없어 위협 0인 이 음모가 격파됩니다.");
                g.CompleteSideSchemePublic(s);
            }
            return;
        }
    }
    /// <summary>04122 — 히드라 감옥 — 영웅 전용 동료를 아래에 뒷면으로(각 플레이어)</summary>
    [CardHandler("04122", Trigger = CardTrigger.SideSchemeEnter, Pack = "wave2")]
    public sealed class Wave2SchemeEnter_04122 : ISideSchemeEnterHandler
    {
        public void OnSideSchemeEnter(CardRuntime rt, Card s)
        {
            if (!rt.IsRevealed) return;   // v3.15.8 — When Revealed 전용: 찾아서 놓기(put into play)에는 발동하지 않는다
            Game g = rt.Game;
            // v3.15.7 — "각 플레이어는 자신의 덱·버린 더미·손에서 영웅 전용 동료 1장을 찾아…
            //  위협 X(X = 그 아래 동료들의 총 비용)" — 1인도 같은 루프로 처리한다(전에는 활성 플레이어 1명뿐).
            int total = 0;
            var placed = new List<Card>();
            g.ForEachPlayer(p =>
            {
                using (g.As(p))
                {
                    var pool = g.Deck.Concat(g.Discard).Concat(g.Hand)
                        .Where(c => c.Def != null && c.Def.Kind == CardType.Ally && DeckRules.IsHeroSpecific(c.Def))
                        .ToList();
                    if (pool.Count == 0) { g.Say($"{p.Label}: 영웅 전용 동료가 없습니다."); g.Shuffle(g.Deck); return; }   // v3.15.18 — 04122 탐색(RRG p.39)
                    Card ally = pool.Count == 1 ? pool[0] : g.PickSearchCandidate("하이드라 감옥 — 영웅 전용 동료", pool);
                    if (ally == null) { g.Shuffle(g.Deck); return; }   // v3.15.18 — 04122 탐색(RRG p.39)
                    g.Deck.Remove(ally); g.Discard.Remove(ally); g.Hand.Remove(ally);
                    ally.Zone = Zone.Play;
                    ally.FaceDown = true;   // 봇 검수(2026-12-15) — 음모 아래 뒷면 포로 동료
                    ally.Host = s;
                    ally.Owner = p;   // 웨이브2 재검사 — 격파될 때 소유자의 손으로 돌아간다
                    s.Attachments.Add(ally);
                    placed.Add(ally);
                    total += Math.Max(0, ally.Def.Cost);
                    g.Say($"{p.Label}: {Josa.Eul(ally.Name)} 이 음모 아래에 뒷면으로 놓습니다. (비용 {ally.Def.Cost})");
                    g.Shuffle(g.Deck);
                }
            });
            if (total > 0) g.PlaceThreat(s, total, s.Name);
            g.Say($"{s.Name}: 동료 {placed.Count}명의 총 비용 {total} → 위협 +{total} (총 {s.Threat})");
            return;
        }
    }
    /// <summary>04144 — 대혼란</summary>
    [CardHandler("04144", Trigger = CardTrigger.SideSchemeEnter, Pack = "wave2")]
    public sealed class Wave2SchemeEnter_04144 : ISideSchemeEnterHandler
    {
        public void OnSideSchemeEnter(CardRuntime rt, Card s)
        {
            if (!rt.IsRevealed) return;   // v3.15.8 — When Revealed 전용: 찾아서 놓기(put into play)에는 발동하지 않는다
            Game g = rt.Game;
            var types = new HashSet<string>();
            // 전수조사 구간7 — 버리는 도중 덱이 비면 재순환+뒷면 조우 카드까지 하고
            //   새 덱에서 더 버리지 않는다(RRG PLAYER DECK). 위협은 PlaceThreat 경유.
            if (g.Deck.Count == 0) g.RefillPlayerDeckIfEmpty();
            int dumped = 0;
            for (int i = 0; i < 5 && g.Deck.Count > 0; i++)
            {
                Card c = g.TopDiscardCandidate();
                if (c == null) break;
                dumped++;
                foreach (string r in c.Def.Res) types.Add(r);
                g.Say($"{s.Name}: 덱 맨 위 {Josa.QEul(c.Name)} 버립니다.");
            }
            if (dumped > 0 && g.Deck.Count == 0) g.RefillPlayerDeckIfEmpty();
            if (types.Count > 0) g.PlaceThreat(s, types.Count, s.Name);
            g.Say($"{s.Name}: 버린 자원 종류 {types.Count} → 위협 +{types.Count} (총 {s.Threat})");
            // 웨이브2 재검사 — 위협이 0이면 부가 음모는 격파된다(RRG Defeat).
            //  전에는 위기 아이콘만 남긴 채 영구히 플레이에 남았다.
            if (s.Threat <= 0) g.CompleteSideSchemePublic(s);
            return;
        }
    }
    /// <summary>04107 — 히드라에게 붙잡히다 — 포로 동료를 아래에</summary>
    [CardHandler("04107", Trigger = CardTrigger.SideSchemeEnter, Pack = "wave2")]
    public sealed class Wave2SchemeEnter_04107 : ISideSchemeEnterHandler
    {
        public void OnSideSchemeEnter(CardRuntime rt, Card s)
        {
            if (!rt.IsRevealed) return;   // v3.15.8 — When Revealed 전용: 찾아서 놓기(put into play)에는 발동하지 않는다
            Game g = rt.Game;
            // 웨이브2 재검사 — 원문 "1 random set-aside [[Captive]] ally": 무작위로 고른다
            // (전에는 따로 놓인 동료 중 첫 장 고정).
            var captives = g.SetAside.Where(c => c.Def.Kind == CardType.Ally &&
                (c.Def.Code == "04097" || c.Def.Code == "04098" || c.Def.Code == "04099" || c.Def.Code == "04100")).ToList();
            var captive = captives.Count == 0 ? null : captives[g.Rng.Next(captives.Count)];
            if (captive != null)
            {
                g.SetAside.Remove(captive);
                captive.Zone = Zone.Play;
                captive.FaceDown = true;   // 봇 검수(2026-12-15) — 포로 동료는 음모 아래 뒷면(고유 검사 제외)
                captive.Host = s;
                s.Attachments.Add(captive);
                g.Say($"{s.Name}: {Josa.Eul(captive.Name)} 아래에 뒷면으로 놓습니다.");
            }
            return;
        }
    }
    /// <summary>04028 — 죽음의 표적 — 모킹버드를 아래에</summary>
    [CardHandler("04028", Trigger = CardTrigger.SideSchemeEnter, Pack = "wave2")]
    public sealed class Wave2SchemeEnter_04028 : ISideSchemeEnterHandler
    {
        public void OnSideSchemeEnter(CardRuntime rt, Card s)
        {
            if (!rt.IsRevealed) return;   // v3.15.8 — When Revealed 전용: 찾아서 놓기(put into play)에는 발동하지 않는다
            Game g = rt.Game;
            // 웨이브2 재검사 — 원문은 "The Clint Barton player searches…"라 공개한
            //  플레이어가 아니라 클린트 바튼 플레이어의 덱·버린 더미·손·플레이 영역을 찾는다.
            PlayerState owner = g.Players.FirstOrDefault(p => p.HeroDef != null && p.HeroDef.Code == "04001a") ?? g.Active;
            using (g.As(owner))
            {
                Card mb = g.Deck.Concat(g.Discard).Concat(g.Hand).Concat(g.Play)
                    .FirstOrDefault(x => x.Def.Code == "04004");
                // 대기 3번 — 플레이 중이던 모킹버드가 음모 아래로 가는 것도 이탈이라
                // 초인 유괴가 먼저 끼워 넣는다(덱·손·버린 더미에서 찾은 경우는 대상 아님).
                if (mb != null && g.AllPlay.Contains(mb) && g.AllyLeavesPlay(mb, "음모 아래")) mb = null;
                if (mb != null)
                {
                    // 플레이 중이던 모킹버드의 장착물은 함께 떠나 버려진다(카드 소실 방지).
                    foreach (Card att in mb.Attachments.ToList()) g.DiscardFromPlay(att, "죽음의 표적");
                    g.Deck.Remove(mb); g.Discard.Remove(mb); g.Hand.Remove(mb); g.Play.Remove(mb);
                    mb.Zone = Zone.Play;
                    mb.Host = s;
                    mb.Owner = owner;   // 격파될 때 소유자의 손으로 돌아간다
                    s.Attachments.Add(mb);
                    g.Say($"{s.Name}: 모킹버드를 아래에 앞면으로 놓습니다.");
                }
                g.Shuffle(g.Deck);   // v3.15.18 — 04028 탐색(RRG p.39): 찾지 못해도 섞는다
            }
            return;
        }
    }
    /// <summary>04070 — 크로스본즈의 공격</summary>
    [CardHandler("04070", Trigger = CardTrigger.SideSchemeDefeat, Pack = "wave2")]
    public sealed class Wave2SchemeDefeat_04070 : ISideSchemeDefeatHandler
    {
        public void OnSideSchemeDefeated(CardRuntime rt, Card s)
        {
            Game g = rt.Game;
            // 원문 "activates against the player who defeated this scheme" —
            //  활성 플레이어가 아니라 음모 격파자 상대로 활성화한다(조우 효과 격파면 Active 폴백).
            PlayerState defeater = g.LastSchemeDefeatCredit;
            if (defeater == null || defeater.Defeated) defeater = g.Active;
            g.Say($"크로스본즈의 공격: 크로스본즈가 {defeater.Label} 상대로 활성화합니다.");
            using (g.As(defeater)) g.VillainActivation();
            return;
        }
    }
    /// <summary>04141 — 포로 수용소</summary>
    [CardHandler("04141", Trigger = CardTrigger.SideSchemeDefeat, Pack = "wave2")]
    public sealed class Wave2SchemeDefeat_04141 : ISideSchemeDefeatHandler
    {
        public void OnSideSchemeDefeated(CardRuntime rt, Card s)
        {
            // v3.15.17 — 공개 과정 반응 연기(G, RRG v1.8 p.38): 이 반응이 공개 과정 중에
            //   격발되면 공개 1~4단계가 끝날 때까지 대기한다. 공개 밖이면 바로 해결한다.
            Game g = rt.Game;
            // 원문 "The player who defeated this scheme searches their deck…" —
            //  연기 해결 시점에 격파자가 바뀌지 않게 지금 캡처한다(조우 효과 격파면 Active 폴백).
            PlayerState defeater = g.LastSchemeDefeatCredit ?? g.Active;
            if (g.TryDeferRevealResponse("포로 수용소", "부가 음모가 격파된 뒤", () => { ResolveDefeat(rt, s, defeater); return true; }, forced: true)) return;
            ResolveDefeat(rt, s, defeater);
        }

        private void ResolveDefeat(CardRuntime rt, Card s, PlayerState defeater)
        {
            Game g = rt.Game;
            using (g.As(defeater)) ResolveDefeatAsDefeater(g, s);
        }

        private void ResolveDefeatAsDefeater(Game g, Card s)
        {
            // v3.15.7 — "searches … for an ally, puts it into play, and shuffles their deck"
            //  덱·버린 더미에서 플레이어가 직접 고르고, 덱을 섞는다.
            var cands = g.Deck.Concat(g.Discard).Where(c => c.Def != null && c.Def.Kind == CardType.Ally).ToList();
            if (cands.Count == 0) { g.Say("포로 수용소: 덱과 버린 더미에 동료가 없습니다."); g.Shuffle(g.Deck); return; }   // v3.15.18 — 04141 탐색(RRG p.39)
            Card ally = cands.Count == 1 ? cands[0] : g.PickSearchCandidate("포로 수용소 — 플레이에 놓을 동료", cands);
            if (ally != null)
            {
                g.Deck.Remove(ally); g.Discard.Remove(ally);
                g.ResetCard(ally);
                ally.Zone = Zone.Play;
                ally.MaxHp = ally.Def.Hp;
                g.Play.Add(ally);
                g.InitEntryCounters(ally);
                g.RecalcIdentity();
                g.Say($"포로 수용소: {Josa.Eul(ally.Name)} 플레이에 놓습니다.");
                // 웨이브2 재검사 — 동료 한도(RRG p.7, 진입 능력보다 먼저)와 진입 능력이
                //  빠져 있었다(다른 '동료를 플레이에 놓기' 경로와 같은 순서로 맞춘다).
                g.EnforceAllyLimitAfterPlay(ally);
                if (g.Play.Contains(ally)) g.OnAllyEnter(ally);
            }
            g.Shuffle(g.Deck);
            g.Say("포로 수용소: 덱을 섞습니다.");
            return;
        }
    }
    /// <summary>04142 — 과거 말살</summary>
    [CardHandler("04142", Trigger = CardTrigger.SideSchemeDefeat, Pack = "wave2")]
    public sealed class Wave2SchemeDefeat_04142 : ISideSchemeDefeatHandler
    {
        public void OnSideSchemeDefeated(CardRuntime rt, Card s)
        {
            // v3.15.17 — 공개 과정 반응 연기(G, RRG v1.8 p.38): 이 반응이 공개 과정 중에
            //   격발되면 공개 1~4단계가 끝날 때까지 대기한다. 공개 밖이면 바로 해결한다.
            Game g = rt.Game;
            if (g.TryDeferRevealResponse("과거 말살", "부가 음모가 격파된 뒤", () => { ResolveDefeat(rt, s); return true; }, forced: true)) return;
            ResolveDefeat(rt, s);
        }

        private void ResolveDefeat(CardRuntime rt, Card s)
        {
            Game g = rt.Game;
            // v3.15.7 — "각 플레이어는 자신의 버린 더미에서 최대 3장을 골라 덱에 섞는다" — 직접 고른다.
            g.ForEachPlayer(p =>
            {
                using (g.As(p))
                {
                    int taken = 0;
                    while (taken < 3 && g.Discard.Count > 0)
                    {
                        var pool = g.Discard.ToList();
                        var prompt = new ChoicePrompt
                        {
                            Title = "과거 말살",
                            Message = $"덱에 섞을 카드를 고르세요. ({taken}/3)",
                            PreviewCode = s.Def.Code,
                            CancelLabel = "그만 고른다"
                        };
                        foreach (Card c in pool) prompt.Add(c.Name, c);
                        int pick = g.Choose(prompt);
                        if (pick < 0 || pick >= pool.Count) break;
                        Card chosen = pool[pick];
                        g.Discard.Remove(chosen);
                        g.ResetCard(chosen);
                        chosen.Zone = Zone.Deck;
                        g.Deck.Add(chosen);
                        taken++;
                        g.Say($"과거 말살: {p.Label} — {Josa.QEul(chosen.Name)} 덱에 섞습니다.");
                    }
                    g.Shuffle(g.Deck);
                    if (taken == 0) g.Say($"과거 말살: {p.Label} — 고른 카드가 없습니다.");
                }
            });
            return;
        }
    }
    /// <summary>04143 — 하이드라 증원</summary>
    [CardHandler("04143", Trigger = CardTrigger.SideSchemeDefeat, Pack = "wave2")]
    public sealed class Wave2SchemeDefeat_04143 : ISideSchemeDefeatHandler
    {
        public void OnSideSchemeDefeated(CardRuntime rt, Card s)
        {
            // v3.15.17 — 공개 과정 반응 연기(G, RRG v1.8 p.38): 이 반응이 공개 과정 중에
            //   격발되면 공개 1~4단계가 끝날 때까지 대기한다. 공개 밖이면 바로 해결한다.
            Game g = rt.Game;
            // 원문 "The player who defeated this scheme discards a non-Elite minion" —
            //  버릴 하수인은 격파자가 고른다. 연기 해결에 대비해 지금 캡처(조우 효과 격파면 Active 폴백).
            PlayerState defeater = g.LastSchemeDefeatCredit ?? g.Active;
            if (g.TryDeferRevealResponse("하이드라 증원", "부가 음모가 격파된 뒤", () => { ResolveDefeat(rt, s, defeater); return true; }, forced: true)) return;
            ResolveDefeat(rt, s, defeater);
        }

        private void ResolveDefeat(CardRuntime rt, Card s, PlayerState defeater)
        {
            Game g = rt.Game;
            using (g.As(defeater)) ResolveDefeatAsDefeater(g, s);
        }

        private void ResolveDefeatAsDefeater(Game g, Card s)
        {
            // v3.15.7 — "이 음모를 격파한 플레이어는 [[정예]]가 아닌 하수인 1장을 버린다" —
            //  조우 덱이 아니라 **플레이 영역의** 하수인을 버린다(전에는 조우 덱에서 1장 빼 버렸다).
            var minions = g.Minions.Where(m => m.Def != null && !g.HasTrait(m, "Elite")).ToList();
            if (minions.Count == 0) { g.Say("하이드라 증원: 버릴 [[정예]]가 아닌 하수인이 없습니다."); return; }
            Card pick = minions.Count == 1 ? minions[0] : g.PickCharacter("하이드라 증원 — 버릴 하수인", minions, true);
            if (pick == null) return;
            g.Say($"하이드라 증원: 하수인 {Josa.QEul(pick.Name)} 버립니다.");
            g.DiscardFromPlay(pick, "하이드라 증원");
            return;
        }
    }
    /// <summary>04154 — 하이드라 순찰</summary>
    [CardHandler("04154", Trigger = CardTrigger.SideSchemeDefeat, Pack = "wave2")]
    public sealed class Wave2SchemeDefeat_04154 : ISideSchemeDefeatHandler
    {
        public void OnSideSchemeDefeated(CardRuntime rt, Card s)
        {
            Game g = rt.Game;
            // v3.15.7 — "조우 덱과 조우 버린 카드 더미에서 [[하이드라]] 하수인을 찾아 공개" —
            //  1인도 버린 더미를 본다(전에는 조우 덱의 04152·04153 만 찾았다).
            Card found = g.Wave2SearchEncounter("하이드라 순찰 — 하이드라 하수인",
                d => d.Kind == CardType.Minion && Game.TraitsContain(d.Traits, "Hydra"))
                ?? g.TakeFromEncounter("04152") ?? g.TakeFromEncounter("04153");
            if (found != null) g.PutMinion(found, false);   // v3.15.8 — puts it into play(격파 시)
            else g.Say("하이드라 순찰: 하이드라 하수인을 찾지 못했습니다.");
            g.Shuffle(g.EncounterDeck);
            return;
        }
    }
    /// <summary>04123 — 실험체</summary>
    [CardHandler("04123", Trigger = CardTrigger.SideSchemeDefeat, Pack = "wave2")]
    public sealed class Wave2SchemeDefeat_04123 : ISideSchemeDefeatHandler
    {
        public void OnSideSchemeDefeated(CardRuntime rt, Card s)
        {
            Game g = rt.Game;
            int guard = 0;
            bool revealed = false;
            while (guard++ < 60 && g.EncounterDeck.Count > 0)
            {
                Card top = g.TopEncounter();
                if (top == null) break;
                if (top.Def.Kind == CardType.Minion)
                {
                    revealed = true;
                    g.Say($"실험체: '{top.Name}' 공개!");
                    // v3.15.17 — 공개 유사 경로(H, RRG p.38): 직접 ResolveEncounter()로 공개하므로
                    //   공개 스코프를 열어, 이 공개의 반응이 공개가 끝날 때까지 대기하게 한다.
                    //   (격파 시점이 공개 밖이어도 이 공개 자체의 반응은 그 공개가 끝난 뒤에 해결된다.)
                    g.BeginRevealScope();
                    try
                    {
                        // v2.0 Phase 3 (4.3 F) — "첫 번째 플레이어는 …"
                        if (g.PlayerCount > 1)
                        {
                            PlayerState first = g.Players[Math.Max(0, Math.Min(g.Players.Count - 1, g.FirstPlayerIndex))];
                            using (g.As(first)) g.ResolveEncounter(top);
                        }
                        else g.ResolveEncounter(top);
                    }
                    finally { g.EndRevealScope(); }
                    break;
                }
                g.ToEncounterDiscard(top);
            }
            if (!revealed) g.ResetEncounterDeckIfEmpty();   // 웨이브2 재검사 — 덱 소진 시 재섞기+가속
            return;
        }
    }
    /// <summary>04028 — 죽음의 표적 — 모킹버드 회수</summary>
    [CardHandler("04028", Trigger = CardTrigger.SideSchemeDefeat, Pack = "wave2")]
    public sealed class Wave2SchemeDefeat_04028 : ISideSchemeDefeatHandler
    {
        public void OnSideSchemeDefeated(CardRuntime rt, Card s)
        {
            Game g = rt.Game;
            foreach (Card a in s.Attachments.ToList())
            {
                s.Attachments.Remove(a);
                a.Host = null;
                g.ResetCard(a);
                a.Zone = Zone.Hand;
                // 웨이브2 재검사 — 원문 "return Mockingbird to her owner's hand":
                //  격파한 플레이어가 아니라 소유자(클린트 바튼 플레이어)의 손으로 돌아간다.
                PlayerState owner = a.Owner ?? g.Active;
                using (g.As(owner)) g.EnterHand(g.Active, a);
                g.Say($"{Josa.Eul(a.Name)} 소유자의 손으로 되돌립니다.");
            }
            return;
        }
    }
    /// <summary>04117 · 04118 · 04119 — 졸라의 기술 장착(하수인)</summary>
    [CardHandler("04117", Trigger = CardTrigger.Attach, Pack = "wave2")]
    [CardHandler("04118", Trigger = CardTrigger.Attach, Pack = "wave2")]
    [CardHandler("04119", Trigger = CardTrigger.Attach, Pack = "wave2")]
    public sealed class Wave2Attach_04117 : IAttachHandler
    {
        public bool Attach(CardRuntime rt, Card c)
        {
            Game g = rt.Game;
            var cands = g.Minions
                .Where(m => !m.Attachments.Any(a => a.Def.Code == c.Def.Code))
                .OrderByDescending(m => m.MaxHp - m.Damage).ToList();
            if (cands.Count == 0)
            {
                // v3.15.7 — 인쇄: "If you cannot, this card gains surge."
                //  (전에는 false 를 돌려 빌런에게 장착되고 서지도 없었다.)
                g.Say($"{c.Name}: 붙일 하수인이 없어 이 카드는 쇄도를 얻습니다.");
                g.ToEncounterDiscard(c);
                g.Surge(c.Name);
                return true;
            }
            // 웨이브2 재검사 — 남은 체력이 가장 높은 하수인이 여럿이면 플레이어가 고른다
            // (전에는 하수인 목록 순서의 첫 번째로 고정).
            int best = cands[0].MaxHp - cands[0].Damage;
            var tied = cands.Where(m => m.MaxHp - m.Damage == best).ToList();
            Card t = tied.Count == 1 ? tied[0] : g.PickCharacter($"{c.Name} — 장착할 하수인", tied, true) ?? tied[0];
            c.Zone = Zone.Play;
            c.Host = t;
            t.Attachments.Add(c);
            // 잔존 근사 11 — 04117~04119 +2는 MaxHp 게터 동적 보정
            g.Say($"{Josa.Eul(c.Name)} {t.Name}에게 장착합니다. (체력 +2)");
            g.Ui.Animate(AnimKind.Attach, t.Uid, c.Def.Code);
            return true;
        }
    }
    /// <summary>04135 — 뒤틀린 현실 — 부가 음모에 장착</summary>
    [CardHandler("04135", Trigger = CardTrigger.Attach, Pack = "wave2")]
    public sealed class Wave2Attach_04135 : IAttachHandler
    {
        public bool Attach(CardRuntime rt, Card c)
        {
            Game g = rt.Game;
            // v3.15.7 — "Incite 1": 장착물도 공개될 때 선동 1을 적용한다(전에는 이 경로가 없었다).
            g.ApplyIncite(c);
            var cands = g.VisibleSideSchemes(); // 구간11 재검수 B: 장착할 부가 음모(3B 제외)
            if (cands.Count == 0)
            {
                // v3.15.7 — 붙일 부가 음모가 없으면 빌런이 아니라 버린다(장착 대상이 아니다).
                g.Say($"{c.Name}: 장착할 부가 음모가 없어 버립니다.");
                g.ToEncounterDiscard(c);
                return true;
            }
            Card t = cands.Count == 1 ? cands[0] : g.PickCharacter("뒤틀린 현실 — 부가 음모", cands, true);
            if (t == null)
            {
                g.ToEncounterDiscard(c);
                return true;
            }
            c.Zone = Zone.Play;
            c.Host = t;
            t.Attachments.Add(c);
            g.Say($"{Josa.Eul(c.Name)} '{t.Name}'에 장착합니다.");
            return true;
        }
    }
    /// <summary>04029 — 크로스파이어의 소총 — 크로스파이어가 있으면 그에게, 없으면 빌런에게.</summary>
    [CardHandler("04029", Trigger = CardTrigger.Attach, Pack = "wave2")]
    public sealed class Wave2Attach_04029 : IAttachHandler
    {
        public bool Attach(CardRuntime rt, Card c)
        {
            Game g = rt.Game;
            Card crossfire = g.Minions.FirstOrDefault(m => m.Def != null && m.Def.Code == "04027");
            if (crossfire == null) return false;   // 크로스파이어가 없으면 기본 경로(빌런 장착)
            c.Zone = Zone.Play;
            c.Host = crossfire;
            crossfire.Attachments.Add(c);
            g.Say($"{Josa.Eul(c.Name)} 크로스파이어에게 장착합니다.");
            g.Ui.Animate(AnimKind.Attach, crossfire.Uid, c.Def.Code);
            return true;
        }
    }
}
