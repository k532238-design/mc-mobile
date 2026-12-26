using System;
using System.Collections.Generic;
using System.Linq;
using MarvelChampionsPC.Engine.Cards;

namespace MarvelChampionsPC.Engine.Cards.Handlers
{
    // ══════════════════════════════════════════════════════════════════════
    // v3.3 (Wave 5 2/3) — 사악한 동기 조우 카드
    //   시나리오 5종(샌드맨·베놈·미스테리오·시니스터 식스·베놈 고블린) + 모듈러 9종
    //   카드 밖 규칙(밀려드는 모래·종탑·활성 카운터·글라이더)은 Sm.cs / SmScenarios.cs
    // ══════════════════════════════════════════════════════════════════════

    // ─────────────────────────────────────────────── 샌드맨

    /// <summary>샌드맨 (II) 공개 — 밀려드는 모래.</summary>
    [CardHandler("27062", Trigger = CardTrigger.VillainReveal)]
    public sealed class SandmanIIRevealHandler : IVillainRevealHandler
    {
        public void OnVillainRevealed(CardRuntime rt, Card villain, List<string> extras)
        {
            rt.Say("샌드맨 (II) 공개: 도시의 거리의 밀려드는 모래를 해결합니다.");
            rt.Game.SmSurgingSands("샌드맨 (II) 공개");
        }
    }

    /// <summary>샌드맨 (III) 공개 — 모래 카운터 1, 밀려드는 모래.</summary>
    [CardHandler("27063", Trigger = CardTrigger.VillainReveal)]
    public sealed class SandmanIIIRevealHandler : IVillainRevealHandler
    {
        public void OnVillainRevealed(CardRuntime rt, Card villain, List<string> extras)
        {
            if (rt.Game.SmCityStreets != null)
            {
                rt.Game.SmCityStreets.Counters++;
                rt.Say($"샌드맨 (III) 공개: 도시의 거리에 모래 카운터 1개 (총 {rt.Game.SmCityStreets.Counters})");
            }
            rt.Game.SmSurgingSands("샌드맨 (III) 공개");
        }
    }

    /// <summary>밀물 모래(27069) — 공개: 모래 카운터 수만큼 위협 추가.</summary>
    [CardHandler("27069", Trigger = CardTrigger.SideSchemeEnter)]
    public sealed class QuicksandHandler : ISideSchemeEnterHandler
    {
        public void OnSideSchemeEnter(CardRuntime rt, Card scheme)
        {
            if (!rt.IsRevealed) return;   // v3.15.8 — When Revealed 전용: 찾아서 놓기(put into play)에는 발동하지 않는다
            int x = rt.Game.SmSandCounters;
            if (x <= 0) { rt.Say("밀물 모래: 모래 카운터가 없습니다."); return; }
            rt.Say($"밀물 모래: 위협 {x} 추가 (모래 카운터)");
            rt.Game.PlaceThreat(scheme, x, "밀물 모래");
        }
    }

    /// <summary>모래 산사태(27070) — 모래 카운터 2 + 밀려드는 모래, 샌드맨 카드가 버려졌으면 기절.</summary>
    [CardHandler("27070", Trigger = CardTrigger.Treachery)]
    public sealed class SandslideHandler : ITreacheryHandler
    {
        public void ResolveWhenRevealed(CardRuntime rt, Card treachery)
        {
            Game g = rt.Game;
            if (g.SmCityStreets != null)
            {
                g.SmCityStreets.Counters += 2;
                rt.Say($"모래 산사태: 모래 카운터 2개 (총 {g.SmCityStreets.Counters})");
            }
            int sandmanCards = g.SmSurgingSands("모래 산사태");
            if (sandmanCards > 0)
            {
                rt.Say($"모래 산사태: 샌드맨 카드 {sandmanCards}장이 버려져 기절합니다.");
                rt.AddStatus(rt.Identity, Status.Stunned, "기절");
            }
        }
    }

    /// <summary>모래 폭풍(27071) — 간접 피해 X(모래 카운터), 없으면 카운터 3 + 조우 덱에 섞기.</summary>
    [CardHandler("27071", Trigger = CardTrigger.Treachery)]
    public sealed class SandstormHandler : ITreacheryHandler
    {
        public void ResolveWhenRevealed(CardRuntime rt, Card treachery)
        {
            Game g = rt.Game;
            int x = g.SmSandCounters;
            if (x <= 0)
            {
                rt.Say("모래 폭풍: 모래 카운터가 없습니다 — 모래 카운터 3개를 놓고 이 카드를 조우 덱에 섞습니다.");
                if (g.SmCityStreets != null) g.SmCityStreets.Counters += 3;
                g.EncounterDiscard.Remove(treachery);
                treachery.Zone = Zone.EncounterDeck;
                g.EncounterDeck.Add(treachery);
                g.Shuffle(g.EncounterDeck);
                return;
            }
            rt.Say($"모래 폭풍: 플레이어들 사이에 간접 피해 {x}점을 나누어 줍니다.");
            g.SmDealIndirectToPlayers(x, "모래 폭풍");
        }
    }

    /// <summary>모래 강타(27072) — 일상: 밀려드는 모래 + 쇄도 / 히어로: 공격 +1로 공격.</summary>
    [CardHandler("27072", Trigger = CardTrigger.Treachery)]
    public sealed class SandStrikeHandler : ITreacheryHandler
    {
        public void ResolveWhenRevealed(CardRuntime rt, Card treachery)
        {
            Game g = rt.Game;
            if (rt.Form == Form.AlterEgo)
            {
                rt.Say("모래 강타 (일상): 밀려드는 모래를 해결하고 이 카드는 쇄도를 얻습니다.");
                g.SmSurgingSands("모래 강타");
                g.Surge("모래 강타");
                return;
            }
            rt.Say("모래 강타 (히어로): 샌드맨이 공격 +1을 받은 상태로 공격합니다.");
            g.VillainAttacks("모래 강타", false, 1);
        }
    }

    // ─────────────────────────────────────────────── 베놈

    /// <summary>베놈 (II) 공개 — 조우 덱·버린 더미에서 이빨과 손톱(27081)을 찾아 놓는다.</summary>
    [CardHandler("27074", Trigger = CardTrigger.VillainReveal)]
    public sealed class VenomIIRevealHandler : IVillainRevealHandler
    {
        public void OnVillainRevealed(CardRuntime rt, Card villain, List<string> extras)
        {
            Game g = rt.Game;
            Card scheme = g.TakeFromEncounter("27081");
            if (scheme == null) { rt.Say("베놈 (II) 공개: 이빨과 손톱이 조우 덱·버린 더미에 없습니다."); return; }
            rt.Say("베놈 (II) 공개: 이빨과 손톱을 찾아 플레이 영역에 놓습니다.");
            g.PutSideScheme(scheme, "베놈 (II) 공개", false);
            g.Shuffle(g.EncounterDeck);
        }
    }

    /// <summary>베놈 (III) 공개 — 각 아이덴티티에 뒷면 부스트 카드 2장.</summary>
    [CardHandler("27075", Trigger = CardTrigger.VillainReveal)]
    public sealed class VenomIIIRevealHandler : IVillainRevealHandler
    {
        public void OnVillainRevealed(CardRuntime rt, Card villain, List<string> extras)
        {
            Game g = rt.Game;
            rt.Say("베놈 (III) 공개: 각 아이덴티티에 뒷면 부스트 카드 2장을 놓습니다.");
            foreach (PlayerState pl in g.PlayersInPlayerOrder())
            {
                if (pl.Defeated || g.GameEnded) continue;
                g.SmPlaceBoostOnIdentityFor(pl, "베놈 (III) 공개");
                g.SmPlaceBoostOnIdentityFor(pl, "베놈 (III) 공개");
            }
        }
    }

    /// <summary>이제 화났어!(27078) — 장착: 격노 카운터 2, 공격 압살, 공격 피해 뒤 카운터 1 제거.</summary>
    [CardHandler("27078", Trigger = CardTrigger.Attach)]
    public sealed class NowImAngryHandler : IAttachHandler
    {
        public bool Attach(CardRuntime rt, Card attachment)
        {
            Game g = rt.Game;
            if (g.Villain == null) return false;
            attachment.Zone = Zone.Play;
            attachment.Counters = 2;
            attachment.Host = g.Villain;
            g.Villain.Attachments.Add(attachment);
            rt.Say("이제 화났어!: 베놈에게 장착합니다. (격노 카운터 2)");
            return true;
        }
    }

    /// <summary>종탑을 지켜라(27079) — 공개: 종소리 카운터 모두 제거하고 고요 면으로.</summary>
    [CardHandler("27079", Trigger = CardTrigger.SideSchemeEnter)]
    public sealed class GuardTheBellTowerHandler : ISideSchemeEnterHandler
    {
        public void OnSideSchemeEnter(CardRuntime rt, Card scheme)
        {
            if (!rt.IsRevealed) return;   // v3.15.8 — When Revealed 전용: 찾아서 놓기(put into play)에는 발동하지 않는다
            Game g = rt.Game;
            if (g.SmBellTower == null) return;
            rt.Say("종탑을 지켜라: 종탑의 종소리 카운터를 모두 제거하고 [고요] 면으로 뒤집습니다.");
            g.SmBellTower.Counters = 0;
            if (g.SmBellRinging) g.SmFlipBellTower("종탑을 지켜라");
        }
    }

    /// <summary>신랄한 응수(27082) — 베놈이 활성화.</summary>
    [CardHandler("27082", Trigger = CardTrigger.Treachery)]
    public sealed class SharpRetortHandler : ITreacheryHandler
    {
        public void ResolveWhenRevealed(CardRuntime rt, Card treachery)
        {
            Game g = rt.Game;
            rt.Say("신랄한 응수: 베놈이 당신을 상대로 활성화합니다. 이번 활성화에 앞면이 되는 부스트 카드는 아이콘 +1을 얻습니다.");
            g.SmBoostIconBonusPerCard++;
            try
            {
                if (rt.Form == Form.AlterEgo) g.VillainScheming("신랄한 응수");
                else g.VillainAttacks("신랄한 응수");
            }
            finally { g.SmBoostIconBonusPerCard--; }
        }
    }

    /// <summary>누구를 위해 종은 울리나(27083) — 종소리 2 제거, 고요면 피해 1, 울림이면 위협 1 제거.</summary>
    [CardHandler("27083", Trigger = CardTrigger.Treachery)]
    public sealed class ForWhomTheBellTollsHandler : ITreacheryHandler
    {
        public void ResolveWhenRevealed(CardRuntime rt, Card treachery)
        {
            Game g = rt.Game;
            if (g.SmBellTower == null) { rt.Say("누구를 위해 종은 울리나: 종탑이 없습니다."); return; }
            int before = g.SmBellTower.Counters;
            g.SmBellTower.Counters = Math.Max(0, before - 2);
            rt.Say($"누구를 위해 종은 울리나: 종소리 카운터 {before - g.SmBellTower.Counters}개 제거 (남은 {g.SmBellTower.Counters})");
            // 구간26 판단 P1 — 카운터가 0이 되면 상시 능력이 즉시 [고요]로 뒤집으므로,
            // 울림 면에서 정확히 2개를 제거하면 다음 문장은 고요 면으로 판정해 피해 1을 받는다.
            // (본문 무효 중이면 A2대로 뒤집히지 않아 울림 면 판정이 유지된다.)
            g.SmBellTowerConstantFlip();
            if (g.SmBellRinging)
            {
                rt.Say("울림 면: 메인 음모에서 위협 1 제거");
                rt.RemoveThreat(g.MainScheme, 1, "누구를 위해 종은 울리나", false);
            }
            else
            {
                rt.Say("고요 면: 피해 1점을 받습니다.");
                rt.DealDamage(rt.Identity, 1, "누구를 위해 종은 울리나");
            }
        }
    }

    // ─────────────────────────────────────────────── 미스테리오

    /// <summary>미스테리오 (II) 공개 — 조우 덱 위 카드를 각 플레이어 덱에 섞는다.</summary>
    [CardHandler("27085", Trigger = CardTrigger.VillainReveal)]
    public sealed class MysterioIIRevealHandler : IVillainRevealHandler
    {
        public void OnVillainRevealed(CardRuntime rt, Card villain, List<string> extras)
        {
            Game g = rt.Game;
            rt.Say("미스테리오 (II) 공개: 플레이어 순서대로 조우 덱 위 카드를 각 플레이어의 덱에 섞어 넣습니다.");
            foreach (PlayerState p in g.PlayersInPlayerOrder())
            {
                if (p.Defeated || g.GameEnded) continue;
                Card c = g.TopEncounter();
                if (c == null) break;
                using (g.As(p))
                {
                    c.Zone = Zone.Deck;
                    c.FaceDown = true;   // 구간26 E8 — 덱에 섞는 조우 카드는 뒷면
                    g.Deck.Add(c);
                    g.Shuffle(g.Deck);
                    rt.Say($"{p.Label}: {Josa.QEul(c.Name)} 덱에 섞어 넣습니다.");
                }
            }
        }
    }

    /// <summary>미스테리오 (III) 공개 — 각 플레이어 덱 위 5장 버리기.</summary>
    [CardHandler("27086", Trigger = CardTrigger.VillainReveal)]
    public sealed class MysterioIIIRevealHandler : IVillainRevealHandler
    {
        public void OnVillainRevealed(CardRuntime rt, Card villain, List<string> extras)
        {
            Game g = rt.Game;
            rt.Say("미스테리오 (III) 공개: 각 플레이어의 덱 맨 위에서 카드 5장을 버립니다.");
            foreach (PlayerState p in g.PlayersInPlayerOrder())
            {
                if (p.Defeated || g.GameEnded) continue;
                using (g.As(p)) g.DiscardTopCards(5, "미스테리오 (III)");
            }
        }
    }

    /// <summary>현실의 끝(27088) 공개 — 플레이어 순서대로 조우 덱 위 2장을 각 덱에 섞는다.</summary>
    [CardHandler("27088", Trigger = CardTrigger.MainSchemeReveal)]
    public sealed class EdgeOfRealityRevealHandler : IMainSchemeRevealHandler
    {
        public void OnMainSchemeRevealed(CardRuntime rt, Card scheme)
        {
            Game g = rt.Game;
            rt.Say("현실의 끝 공개: 플레이어 순서대로 조우 덱 위 카드 2장을 각 플레이어의 덱에 섞어 넣습니다.");
            foreach (PlayerState p in g.PlayersInPlayerOrder())
            {
                if (p.Defeated || g.GameEnded) continue;
                using (g.As(p))
                {
                    for (int i = 0; i < 2; i++)
                    {
                        Card c = g.TopEncounter();
                        if (c == null) break;
                        c.Zone = Zone.Deck;
                        c.FaceDown = true;
                        g.Deck.Add(c);
                    }
                    g.Shuffle(g.Deck);
                }
            }
        }
    }

    /// <summary>거대한 환각(27089) — 장착: 미스테리오. 히어로 행동으로 버린다.</summary>
    [CardHandler("27089", Trigger = CardTrigger.Attach)]
    public sealed class GrandIllusionHandler : IAttachHandler
    {
        public bool Attach(CardRuntime rt, Card attachment)
        {
            Game g = rt.Game;
            if (g.Villain == null) return false;
            attachment.Zone = Zone.Play;
            attachment.Host = g.Villain;
            g.Villain.Attachments.Add(attachment);
            rt.Say("거대한 환각: 미스테리오에게 장착합니다.");
            return true;
        }
    }

    /// <summary>변화하는 환영(27091) — 초과 피해로 격파되면 격파한 플레이어 덱에 조우 덱 위를 섞는다.</summary>
    [CardHandler("27091", Trigger = CardTrigger.MinionDefeat)]
    public sealed class ShiftingApparitionHandler : IMinionDefeatHandler
    {
        public void OnMinionDefeated(CardRuntime rt, Card minion)
        {
            Game g = rt.Game;
            bool excess = g.SmShiftingExcessDefeat;
            g.SmShiftingExcessDefeat = false;
            if (!excess) return;
            PlayerState who = g.LastMinionDefeatCredit ?? rt.Active;
            Card c = g.TopEncounter();
            if (c == null) return;
            using (g.As(who))
            {
                c.Zone = Zone.Deck;
                c.FaceDown = true;
                g.Deck.Add(c);
                g.Shuffle(g.Deck);
                rt.Say($"변화하는 환영: 초과 피해로 격파되어 {Josa.QEul(c.Name)} {who.Label}의 덱에 섞어 넣습니다.");
            }
        }
    }

    /// <summary>데자뷰(27092) — 위험: 피해 1 또는 메인 위협 1, 이 카드를 플레이어 덱에 섞는다.</summary>
    [CardHandler("27092", Trigger = CardTrigger.Treachery)]
    public sealed class DejaVuHandler : ITreacheryHandler
    {
        public void ResolveWhenRevealed(CardRuntime rt, Card treachery)
        {
            Game g = rt.Game;
            var p = new ChoicePrompt { Title = treachery.Name, PreviewCode = "27092", Cancelable = false };
            p.Add("피해 1점을 받는다");
            p.Add("메인 음모에 위협 1을 놓는다");
            int pick = rt.Choose(p);
            if (pick == 1) g.PlaceThreat(g.MainScheme, 1, "데자뷰");
            else rt.DealDamage(rt.Identity, 1, "데자뷰");
            if (g.GameEnded) return;
            rt.Say("데자뷰: 이 카드를 아무 플레이어의 덱에 섞어 넣습니다.");
            g.EncounterDiscard.Remove(treachery);
            PlayerState owner = g.Players.Count > 1 ? g.ChooseOnePlayer("데자뷰", "이 카드를 섞어 넣을 플레이어를 고르세요.") : rt.Active;
            if (owner == null) owner = rt.Active;
            using (g.As(owner))
            {
                treachery.Zone = Zone.Deck;
                treachery.FaceDown = true;   // 구간26 E8 — 같은 규칙(데자뷰 자신도 뒷면으로)
                g.Deck.Add(treachery);
                g.Shuffle(g.Deck);
            }
        }
    }

    /// <summary>공포 조장자(27093) — 쇄도: 손을 버리고 손패 크기까지 뽑는다.</summary>
    [CardHandler("27093", Trigger = CardTrigger.Treachery)]
    public sealed class FearmongerHandler : ITreacheryHandler
    {
        public void ResolveWhenRevealed(CardRuntime rt, Card treachery)
        {
            Game g = rt.Game;
            rt.Say("공포 조장자: 손을 버리고 손패 크기까지 카드를 뽑습니다.");
            foreach (Card c in new List<Card>(rt.Hand)) g.DiscardFromHand(c, "공포 조장자");
            g.DrawToMaxHand();
        }
    }

    // ─────────────────────────────────────────────── 시니스터 식스

    /// <summary>
    /// 사악한 구타(27101b) 공개 — 따로 놓인 빌런 하나를 무작위로 놓고 활성 카운터를 놓는다.
    /// 놓지 못했거나 전문가 모드면 선 플레이어에게 뒷면 조우 카드 1장.
    /// </summary>
    [CardHandler("27101b", Trigger = CardTrigger.MainSchemeReveal)]
    public sealed class SinisterBeatdownRevealHandler : IMainSchemeRevealHandler
    {
        public void OnMainSchemeRevealed(CardRuntime rt, Card scheme)
        {
            Game g = rt.Game;
            if (!g.IsSinisterSix) return;
            rt.Say("사악한 구타 공개: 따로 놓인 빌런 하나를 무작위로 플레이 영역에 놓고 활성 카운터를 놓습니다.");
            Card v = g.SmAmbush("사악한 구타");
            if (v == null || g.SmIsExpert)
            {
                PlayerState first = g.Players.Count > 0 ? g.Players[Math.Max(0, Math.Min(g.Players.Count - 1, g.FirstPlayerIndex))] : rt.Active;
                rt.Say("사악한 구타: 선 플레이어에게 뒷면 조우 카드 1장을 줍니다.");
                g.SmGiveFacedownEncounter(first, "사악한 구타");
            }
        }
    }

    /// <summary>고양된 사기(27103) — 활성화 순서가 가장 높은 빌런에게 장착. 공격 +X(빌런 수).</summary>
    [CardHandler("27103", Trigger = CardTrigger.Attach)]
    public sealed class HeightenedMoraleHandler : IAttachHandler
    {
        public bool Attach(CardRuntime rt, Card attachment)
        {
            Game g = rt.Game;
            Card v = g.SmVillainByOrder(true);
            if (v == null) { g.SmAmbush("고양된 사기"); v = g.ActiveCrewVillain; }
            if (v == null)
            {
                // 구간26 근사 A5 — 장착할 빌런이 없고 매복!으로도 놓이지 않으면 이 카드는 버려진다.
                // false를 돌려주면 기본 경로(AttachToVillain)가 빌런 없음 상태에서 깨지거나 엉뚱한 빌런에 붙는다.
                rt.Say("고양된 사기: 장착할 빌런이 없어 버려집니다.");
                attachment.Host = null;
                g.ToEncounterDiscard(attachment);
                return true;
            }
            attachment.Zone = Zone.Play;
            attachment.Host = v;
            v.Attachments.Add(attachment);
            rt.Say($"고양된 사기: {v.Name}에게 장착합니다. (공격 +{g.CrewVillains.Count})");
            return true;
        }
    }

    /// <summary>도발적인 위압(27104) — 남은 체력이 가장 많은 빌런에게 장착.</summary>
    [CardHandler("27104", Trigger = CardTrigger.Attach)]
    public sealed class TauntingPresenceHandler : IAttachHandler
    {
        public bool Attach(CardRuntime rt, Card attachment)
        {
            Game g = rt.Game;
            Card v = null;
            if (g.CrewVillains.Count > 0)
            {
                int best = g.CrewVillains.Max(c => c.MaxHp - c.Damage);
                var tied = g.CrewVillains.Where(c => c.MaxHp - c.Damage == best).ToList();
                v = tied.Count == 1 ? tied[0] : g.PickCharacter("도발적인 위압 — 남은 체력이 가장 많은 빌런", tied, true);   // 2026-12-24 — 취소하면 매복이 오발동하므로 취소 불가
            }
            if (v == null) { g.SmAmbush("도발적인 위압"); v = g.ActiveCrewVillain; }
            if (v == null)
            {
                // 구간26 근사 A5 — 장착할 빌런이 없고 매복!으로도 놓이지 않으면 이 카드는 버려진다.
                // false를 돌려주면 기본 경로(AttachToVillain)가 빌런 없음 상태에서 깨지거나 엉뚱한 빌런에 붙는다.
                rt.Say("도발적인 위압: 장착할 빌런이 없어 버려집니다.");
                attachment.Host = null;
                g.ToEncounterDiscard(attachment);
                return true;
            }
            attachment.Zone = Zone.Play;
            attachment.Host = v;
            v.Attachments.Add(attachment);
            rt.Say($"도발적인 위압: {v.Name}에게 장착합니다.");
            return true;
        }
    }

    /// <summary>팀 리더(27105) — 활성화 순서가 가장 낮은 빌런에게 장착.</summary>
    [CardHandler("27105", Trigger = CardTrigger.Attach)]
    public sealed class TeamLeaderHandler : IAttachHandler
    {
        public bool Attach(CardRuntime rt, Card attachment)
        {
            Game g = rt.Game;
            Card v = g.SmVillainByOrder(false);
            if (v == null) { g.SmAmbush("팀 리더"); v = g.ActiveCrewVillain; }
            if (v == null)
            {
                // 구간26 근사 A5 — 장착할 빌런이 없고 매복!으로도 놓이지 않으면 이 카드는 버려진다.
                // false를 돌려주면 기본 경로(AttachToVillain)가 빌런 없음 상태에서 깨지거나 엉뚱한 빌런에 붙는다.
                rt.Say("팀 리더: 장착할 빌런이 없어 버려집니다.");
                attachment.Host = null;
                g.ToEncounterDiscard(attachment);
                return true;
            }
            attachment.Zone = Zone.Play;
            attachment.Host = v;
            v.Attachments.Add(attachment);
            rt.Say($"팀 리더: {v.Name}에게 장착합니다.");
            return true;
        }
    }

    /// <summary>팀을 위한 희생(27106) — 공격 수치가 가장 높은 빌런에게 장착. 다른 빌런 공격 불가.</summary>
    [CardHandler("27106", Trigger = CardTrigger.Attach)]
    public sealed class TakeOneForTheTeamHandler : IAttachHandler
    {
        public bool Attach(CardRuntime rt, Card attachment)
        {
            Game g = rt.Game;
            Card v = null;
            if (g.CrewVillains.Count > 0)
            {
                int best = g.CrewVillains.Max(c => g.VillainAtkOfSm(c));
                var tied = g.CrewVillains.Where(c => g.VillainAtkOfSm(c) == best).ToList();
                v = tied.Count == 1 ? tied[0] : g.PickCharacter("팀을 위한 희생 — 공격 수치가 가장 높은 빌런", tied, true);   // 2026-12-24 — 취소하면 매복이 오발동하므로 취소 불가
            }
            if (v == null) { g.SmAmbush("팀을 위한 희생"); v = g.ActiveCrewVillain; }
            if (v == null)
            {
                // 구간26 근사 A5 — 장착할 빌런이 없고 매복!으로도 놓이지 않으면 이 카드는 버려진다.
                // false를 돌려주면 기본 경로(AttachToVillain)가 빌런 없음 상태에서 깨지거나 엉뚱한 빌런에 붙는다.
                rt.Say("팀을 위한 희생: 장착할 빌런이 없어 버려집니다.");
                attachment.Host = null;
                g.ToEncounterDiscard(attachment);
                return true;
            }
            attachment.Zone = Zone.Play;
            attachment.Host = v;
            v.Attachments.Add(attachment);
            rt.Say($"팀을 위한 희생: {v.Name}에게 장착합니다. (다른 빌런을 공격할 수 없습니다)");
            return true;
        }
    }

    /// <summary>상용 고객(27108) — 따로 놓인 홉고블린·벌처를 놓는다.</summary>
    [CardHandler("27108", Trigger = CardTrigger.Treachery)]
    public sealed class FrequentFlyersHandler : ITreacheryHandler
    {
        public void ResolveWhenRevealed(CardRuntime rt, Card treachery)
        {
            Game g = rt.Game;
            if (g.SmIsExpert) { rt.Say("상용 고객 (전문가): 선동 1 — 메인 음모에 위협 1"); g.PlaceThreat(g.MainScheme, 1, "상용 고객 (선동)"); }
            bool hobs = g.SmVillainInPlay("홉고블린");
            bool vult = g.SmVillainInPlay("벌처");
            if (!hobs) g.SmPutSetAsideVillain("홉고블린", "상용 고객");
            if (!vult) g.SmPutSetAsideVillain("벌처", "상용 고객");
            if (hobs) { rt.Say("상용 고객: 홉고블린이 이미 있어 당신에게 간접 피해 2점"); g.AssignDamage(2, "상용 고객"); }
            if (vult && rt.Game.Hand.Count > 0) g.SmDiscardRandomFromHand("상용 고객");
        }
    }

    /// <summary>고급 패션(27109) — 따로 놓인 일렉트로·크레이븐.</summary>
    [CardHandler("27109", Trigger = CardTrigger.Treachery)]
    public sealed class HighFashionHandler : ITreacheryHandler
    {
        public void ResolveWhenRevealed(CardRuntime rt, Card treachery)
        {
            Game g = rt.Game;
            if (g.SmIsExpert) { rt.Say("고급 패션 (전문가): 선동 1 — 메인 음모에 위협 1"); g.PlaceThreat(g.MainScheme, 1, "고급 패션 (선동)"); }
            bool elec = g.SmVillainInPlay("일렉트로");
            bool krav = g.SmVillainInPlay("사냥꾼 크레이븐");
            if (!elec) g.SmPutSetAsideVillain("일렉트로", "고급 패션");
            if (!krav) g.SmPutSetAsideVillain("사냥꾼 크레이븐", "고급 패션");
            if (elec) { rt.Say("고급 패션: 일렉트로가 이미 있어 비용이 가장 높은 카드를 버립니다."); g.SmDiscardControlledByCost(true, "고급 패션"); }
            if (krav) { rt.Say("고급 패션: 사냥꾼 크레이븐이 이미 있어 비용이 가장 낮은 카드를 버립니다."); g.SmDiscardControlledByCost(false, "고급 패션"); }
        }
    }

    /// <summary>로봇 개조(27110) — 따로 놓인 닥터 옥토퍼스·스콜피온.</summary>
    [CardHandler("27110", Trigger = CardTrigger.Treachery)]
    public sealed class RoboticEnhancementsHandler : ITreacheryHandler
    {
        public void ResolveWhenRevealed(CardRuntime rt, Card treachery)
        {
            Game g = rt.Game;
            if (g.SmIsExpert) { rt.Say("로봇 개조 (전문가): 선동 1 — 메인 음모에 위협 1"); g.PlaceThreat(g.MainScheme, 1, "로봇 개조 (선동)"); }
            bool doc = g.SmVillainInPlay("닥터 옥토퍼스");
            bool sco = g.SmVillainInPlay("스콜피온");
            if (!doc) g.SmPutSetAsideVillain("닥터 옥토퍼스", "로봇 개조");
            if (!sco) g.SmPutSetAsideVillain("스콜피온", "로봇 개조");
            if (doc)
            {
                Card c = g.SmPickFriendlyCharacter("로봇 개조 — 혼란");
                if (c != null) { rt.Say($"로봇 개조: {Josa.Eul(c.Name)} 혼란시킵니다."); rt.AddStatus(c, Status.Confused, "혼란"); }
            }
            if (sco)
            {
                Card c = g.SmPickFriendlyCharacter("로봇 개조 — 기절");
                if (c != null) { rt.Say($"로봇 개조: {Josa.Eul(c.Name)} 기절시킵니다."); rt.AddStatus(c, Status.Stunned, "기절"); }
            }
        }
    }

    /// <summary>고통의 동업(27111) — 일상: 가장 낮은 빌런이 암약 +X / 히어로: 가장 높은 빌런이 공격 +X.</summary>
    [CardHandler("27111", Trigger = CardTrigger.Treachery)]
    public sealed class PartnershipOfPainHandler : ITreacheryHandler
    {
        public void ResolveWhenRevealed(CardRuntime rt, Card treachery)
        {
            Game g = rt.Game;
            if (g.IsSinisterSix)
            {
                if (g.CrewVillains.Count == 0) g.SmAmbush("고통의 동업");
                if (g.CrewVillains.Count == 0) { rt.Say("고통의 동업: 플레이 영역에 빌런이 없습니다."); return; }
                if (rt.Form == Form.AlterEgo) g.SmVillainAttackWithSum(g.SmVillainByOrder(false), true);
                else g.SmVillainAttackWithSum(g.SmVillainByOrder(true), false);
                return;
            }
            if (rt.Form == Form.AlterEgo)
            {
                rt.Say("고통의 동업 (일상): 빌런이 암약합니다.");
                g.VillainScheming("고통의 동업");
            }
            else
            {
                rt.Say("고통의 동업 (히어로): 빌런이 공격합니다.");
                g.VillainAttacks("고통의 동업");
            }
        }
    }

    /// <summary>기습!(27112) — 매복!, 빌런이 놓이지 않았으면 끝의 빛에 위협 3.</summary>
    [CardHandler("27112", Trigger = CardTrigger.Treachery)]
    public sealed class SurpriseHandler : ITreacheryHandler
    {
        public void ResolveWhenRevealed(CardRuntime rt, Card treachery)
        {
            Game g = rt.Game;
            if (g.SmIsExpert) { rt.Say("기습! (전문가): 쇄도"); g.Surge("기습!"); }
            Card v = g.SmAmbush("기습!");
            if (v == null)
            {
                Card light = g.SmLightAtTheEnd;
                if (light != null)
                {
                    rt.Say("기습!: 빌런이 놓이지 않아 끝의 빛에 위협 3");
                    g.PlaceThreat(light, 3, "기습!");
                }
            }
        }
    }

    // ─────────────────────────────────────────────── 베놈 고블린

    /// <summary>베놈 고블린 (II) 공개 — 각 플레이어에게 뒷면 조우 카드 2장.</summary>
    [CardHandler("27114", Trigger = CardTrigger.VillainReveal)]
    public sealed class VenomGoblinIIRevealHandler : IVillainRevealHandler
    {
        public void OnVillainRevealed(CardRuntime rt, Card villain, List<string> extras)
        {
            Game g = rt.Game;
            rt.Say("베놈 고블린 (II) 공개: 각 플레이어에게 뒷면 조우 카드 2장.");
            foreach (PlayerState p in g.PlayersInPlayerOrder())
            {
                if (p.Defeated || g.GameEnded) continue;
                g.SmGiveFacedownEncounter(p, "베놈 고블린 (II)");
                g.SmGiveFacedownEncounter(p, "베놈 고블린 (II)");
            }
        }
    }

    /// <summary>베놈 고블린 (III) 공개 — 각 플레이어에게 뒷면 조우 카드 3장.</summary>
    [CardHandler("27115", Trigger = CardTrigger.VillainReveal)]
    public sealed class VenomGoblinIIIRevealHandler : IVillainRevealHandler
    {
        public void OnVillainRevealed(CardRuntime rt, Card villain, List<string> extras)
        {
            Game g = rt.Game;
            rt.Say("베놈 고블린 (III) 공개: 각 플레이어에게 뒷면 조우 카드 3장.");
            foreach (PlayerState p in g.PlayersInPlayerOrder())
            {
                if (p.Defeated || g.GameEnded) continue;
                g.SmGiveFacedownEncounter(p, "베놈 고블린 (III)");
                g.SmGiveFacedownEncounter(p, "베놈 고블린 (III)");
                g.SmGiveFacedownEncounter(p, "베놈 고블린 (III)");
            }
        }
    }

    /// <summary>우리는 하나(27120) — 장착: 베놈 고블린. 히어로 행동으로 기본 자원 소비 후 버린다.</summary>
    [CardHandler("27120", Trigger = CardTrigger.Attach)]
    public sealed class WeAreOneHandler : IAttachHandler
    {
        public bool Attach(CardRuntime rt, Card attachment)
        {
            Game g = rt.Game;
            if (g.Villain == null) return false;
            attachment.Zone = Zone.Play;
            attachment.Host = g.Villain;
            g.Villain.Attachments.Add(attachment);
            rt.Say("우리는 하나: 베놈 고블린에게 장착합니다.");
            return true;
        }
    }

    /// <summary>즐거운 드라이브(27125) — 공개: 글라이더를 위협이 가장 많은 음모로, 그 음모의 특수.</summary>
    [CardHandler("27125", Trigger = CardTrigger.SideSchemeEnter)]
    public sealed class JoyRideHandler : ISideSchemeEnterHandler
    {
        public void OnSideSchemeEnter(CardRuntime rt, Card scheme)
        {
            if (!rt.IsRevealed) return;   // v3.15.8 — When Revealed 전용: 찾아서 놓기(put into play)에는 발동하지 않는다
            Game g = rt.Game;
            if (!g.IsVenomGoblin || g.SmMains.Count == 0) return;
            int most = 0;
            for (int i = 1; i < g.SmMains.Count; i++)
            {
                int a = g.SmMains[i] == g.MainScheme ? rt.Threat : g.SmMains[i].Threat;
                int b = g.SmMains[most] == g.MainScheme ? rt.Threat : g.SmMains[most].Threat;
                if (a > b) most = i;
            }
            rt.Say("즐거운 드라이브: 글라이더 카운터를 위협이 가장 많은 메인 음모로 옮깁니다.");
            g.SmMoveGlider(most, "즐거운 드라이브");
            g.SmSchemeSpecial(g.SmGliderIndex, "즐거운 드라이브");
        }
    }

    /// <summary>번지는 공포(27126) — 쇄도: 글라이더 음모의 특수.</summary>
    [CardHandler("27126", Trigger = CardTrigger.Treachery)]
    public sealed class SpreadingFearHandler : ITreacheryHandler
    {
        public void ResolveWhenRevealed(CardRuntime rt, Card treachery)
        {
            Game g = rt.Game;
            if (!g.IsVenomGoblin) return;
            g.SmSchemeSpecial(g.SmGliderIndex, "번지는 공포");
        }
    }

    // ─────────────────────────────────────────────── 모듈러: city_in_chaos

    /// <summary>라이노(27128) — 침착 · 공격 압살·관통.</summary>
    [CardHandler("27128", Trigger = CardTrigger.MinionEnter)]
    public sealed class RhinoMinionHandler : IMinionEnterHandler
    {
        public void OnMinionEnter(CardRuntime rt, Card minion)
        {
            rt.Say("라이노: 공격이 압살과 관통을 얻습니다.");
        }
    }

    /// <summary>은혜 요청(27129) — 라이노가 암약 +2로 암약 / 없으면 라이노 하수인을 찾아 교전.</summary>
    [CardHandler("27129", Trigger = CardTrigger.Treachery)]
    public sealed class CallingInAFavorHandler : ITreacheryHandler
    {
        public void ResolveWhenRevealed(CardRuntime rt, Card treachery)
        {
            Game g = rt.Game;
            Card rhino = g.Minions.FirstOrDefault(m => m.Def.Code == "27128");
            if (rhino != null)
            {
                // 웨이브5 재검사 C — 혼란이면 암약이 취소되고, 암약 보정(27145 등)도 더한다.
                if (rhino.Confused)
                {
                    rhino.Status &= ~Status.Confused;
                    rt.Say("은혜 요청: 라이노가 혼란 상태라 암약하지 못합니다. (혼란 제거)");
                    return;
                }
                int sch = g.EnemySchemeValue(rhino) + g.SmMinionSchemeBonus(rhino) + 2;
                rt.Say("은혜 요청: 라이노가 암약 +2를 받은 상태로 암약합니다.");
                // 구간27 E1 — 라이노는 악당(Villainous)이 없어 부스트 카드를 받지 않는다(RRG Boost).
                g.PlaceThreat(g.SmMainForThreat, sch, "은혜 요청");
                g.OfferQuakeAfterMinionSchemes(rhino);   // 구간10 근사3 — 카드 효과 암약 뒤에도 퀘이크
                return;
            }
            Card found = g.TakeFromEncounter("27128")
                          ?? g.EncounterDiscard.FirstOrDefault(c => c.Def.Code == "27128");
            if (found == null) { rt.Say("은혜 요청: 라이노를 찾지 못했습니다."); g.Shuffle(g.EncounterDeck); return; }   // v3.15.18 — 27129 탐색(RRG p.39)
            if (g.EncounterDiscard.Contains(found)) g.EncounterDiscard.Remove(found);
            g.Shuffle(g.EncounterDeck);   // v3.15.18 — 27129 탐색(RRG p.39)
            rt.Say("은혜 요청: 라이노 하수인을 찾아 당신과 교전하는 상태로 놓습니다.");
            g.PutMinion(found, false);   // v3.15.8 — put him into play
            found.EngagedWith = rt.Active;
        }
    }

    /// <summary>지금 아니면 영원히(27130) — 가속 카운터 1 또는 캐릭터 소진 + 자원 1.</summary>
    [CardHandler("27130", Trigger = CardTrigger.Treachery)]
    public sealed class NowOrNeverHandler : ITreacheryHandler
    {
        public void ResolveWhenRevealed(CardRuntime rt, Card treachery)
        {
            Game g = rt.Game;
            // 웨이브5 재검사 C — 소진할 준비 캐릭터와 자원이 있을 때만 두 번째 선택지를 고를 수 있다.
            var ready = new System.Collections.Generic.List<Card>();
            if (rt.Identity != null && !rt.Identity.Exhausted) ready.Add(rt.Identity);
            ready.AddRange(rt.Play.Where(c => c.Def.Kind == CardType.Ally && !c.Exhausted));
            bool canPay = ready.Count > 0 && g.BuildPaymentOptions(null).Sum(o => o.Value) >= 1;
            var p = new ChoicePrompt { Title = treachery.Name, PreviewCode = "27130", Cancelable = false };
            p.Add("메인 음모에 가속 카운터 1개를 놓는다");
            p.Add("캐릭터 1장을 소진하고 자원 1개를 소비한다", null, canPay ? null : "준비된 캐릭터나 자원이 없습니다", canPay);
            int pick = rt.Choose(p);
            if (pick != 1 || !canPay)
            {
                if (g.IsVenomGoblin) g.SmAddAccelToGlider("지금 아니면 영원히");
                else
                {
                    rt.Say("지금 아니면 영원히: 메인 음모에 가속 카운터 1개");
                    g.PlaceAccelerationTokenOnMain("지금 아니면 영원히");   // 구간26 E5 — 27064 강제 반응
                }
                return;
            }
            Card c = ready.Count == 1 ? ready[0] : rt.PickCharacter("지금 아니면 영원히 — 소진", ready, true);
            if (c == null) return;
            if (!g.SmPayResource(1, "지금 아니면 영원히", true)) return;   // 구간27 P1 — 선택 확정 후 결제 취소로 회피 불가
            c.Exhausted = true;
            rt.Say($"지금 아니면 영원히: {c.Name} 소진");
        }
    }

    // ─────────────────────────────────────────────── 모듈러: down_to_earth

    /// <summary>친구와 가족(27132) — 히어로 형태 이벤트 비용 +1 (엔진 훅에서 처리).</summary>
    [CardHandler("27132", Trigger = CardTrigger.Obligation)]
    public sealed class FriendsAndFamilyHandler : IObligationHandler
    {
        public void ResolveSecondOption(CardRuntime rt, Card obligation)
        {
            Game g = rt.Game;
            // 상시 의무 + 일상 행동 — 히어로 형태에서는 아이덴티티 전용 카드를 버려
            // 해제할 수 없고, 카드는 플레이 영역에 남는다.
            if (rt.Form != Form.AlterEgo) { rt.Say("친구와 가족: 일상 행동입니다."); return; }
            var cards = rt.Hand.Where(c => DeckRules.IsHeroSpecific(c.Def)).ToList();
            if (cards.Count == 0) { rt.Say("친구와 가족: 버릴 아이덴티티 전용 카드가 없습니다."); return; }
            Card c = cards.Count == 1 ? cards[0] : rt.PickCharacter("친구와 가족 — 버릴 카드", cards);
            if (c == null) return;
            g.DiscardFromHand(c, "친구와 가족");
            g.Play.Remove(obligation);
            g.EncounterDiscard.Remove(obligation);
            obligation.Zone = Zone.EncounterDiscard;
            g.EncounterDiscard.Add(obligation);
            rt.Say("친구와 가족: 의무를 버립니다.");
        }
    }

    /// <summary>자원봉사(27133) — 일상 행동: 자원 2 소비 → 회복 수치만큼 위협 제거.</summary>
    [CardHandler("27133", Trigger = CardTrigger.SideSchemeEnter)]
    public sealed class VolunteerWorkHandler : ISideSchemeEnterHandler
    {
        public void OnSideSchemeEnter(CardRuntime rt, Card scheme)
        {
            rt.Say("자원봉사: 이 음모에는 저지할 수 없습니다. (일상 행동으로 자원 2를 소비해 위협 제거)");
        }
    }

    /// <summary>"위협인가, 재앙인가?"(27134) — 형태를 바꿀 수 있다. 히어로면 위협 2, 일상이면 다음 턴 전환 불가.</summary>
    [CardHandler("27134", Trigger = CardTrigger.Treachery)]
    public sealed class ThreatOrMenaceHandler : ITreacheryHandler
    {
        public void ResolveWhenRevealed(CardRuntime rt, Card treachery)
        {
            Game g = rt.Game;
            // 웨이브5 재검사 C — 어느 형태에서든 먼저 바꿀지 고르고, 그 뒤 형태를 본다.
            var p = new ChoicePrompt { Title = treachery.Name, PreviewCode = "27134", CancelLabel = "그대로 둔다" };
            p.Add(rt.Form == Form.Hero ? "일상 형태로 전환한다" : "히어로 형태로 전환한다");
            if (rt.Choose(p) == 0) g.ChangeFormByEffect();   // 카드 능력 전환 — 기본 전환 소모 안 함(RRG)
            if (g.GameEnded) return;
            if (rt.Form == Form.Hero)
            {
                rt.Say("위협인가, 재앙인가?: 히어로 형태 — 메인 음모에 위협 2를 놓습니다.");
                g.PlaceThreat(g.SmMainForThreat, 2, "위협인가, 재앙인가?");
            }
            else
            {
                rt.Say("위협인가, 재앙인가?: 일상 형태 — 다음 턴 동안 형태를 바꿀 수 없습니다.");
                rt.Active.SmFormLockedNextTurn = true;
            }
        }
    }

    /// <summary>남은 뒷정리(27135) — 의무를 찾아 공개, 일상으로 전환했으면 무작위 1장 버리기 / 없으면 쇄도.</summary>
    [CardHandler("27135", Trigger = CardTrigger.Treachery)]
    public sealed class LeftoverCleanupHandler : ITreacheryHandler
    {
        public void ResolveWhenRevealed(CardRuntime rt, Card treachery)
        {
            Game g = rt.Game;
            string obligation = rt.Active.HeroDeck != null ? rt.Active.HeroDeck.Obligation : "";
            Card found = !string.IsNullOrEmpty(obligation) ? g.TakeFromEncounter(obligation) : null;
            // 웨이브5 재검사 C — 조우 버린 더미·게임에서 제거된 영역(승리 영역 포함)도 찾는다.
            if (found == null && !string.IsNullOrEmpty(obligation)) found = g.EncounterDiscard.FirstOrDefault(c => c.Def.Code == obligation);
            if (found == null && !string.IsNullOrEmpty(obligation)) found = g.SetAside.FirstOrDefault(c => c.Def.Code == obligation);
            if (found == null && !string.IsNullOrEmpty(obligation)) found = g.VictoryDisplay.FirstOrDefault(c => c.Def.Code == obligation);
            // 구간27 A3 — 게임에서 제거된 영역(RemovedFromGame)도 원문대로 찾는다.
            if (found == null && !string.IsNullOrEmpty(obligation)) found = g.RemovedFromGame.FirstOrDefault(c => c.Def.Code == obligation);
            if (found == null)
            {
                rt.Say("남은 뒷정리: 의무를 찾지 못해 이 카드는 쇄도를 얻습니다.");
                g.Shuffle(g.EncounterDeck);   // v3.15.18 — 27135 탐색(RRG p.39)
                g.Surge("남은 뒷정리");
                return;
            }
            if (g.SetAside.Contains(found)) g.SetAside.Remove(found);
            if (g.EncounterDiscard.Contains(found)) g.EncounterDiscard.Remove(found);
            if (g.VictoryDisplay.Contains(found)) g.VictoryDisplay.Remove(found);
            if (g.RemovedFromGame.Contains(found)) g.RemovedFromGame.Remove(found);
            g.Shuffle(g.EncounterDeck);   // v3.15.18 — 27135 탐색(RRG p.39)
            rt.Say($"남은 뒷정리: 의무 {Josa.QEul(found.Name)} 공개합니다.");
            bool wasHero = rt.Form == Form.Hero;
            g.RevealDealtEncounterCard(found, "남은 뒷정리", rt.Active);
            // 그 공개 중에 일상 형태로 전환했을 때만 무작위 1장을 버린다.
            if (wasHero && rt.Form == Form.AlterEgo && !g.GameEnded) g.SmDiscardRandomFromHand("남은 뒷정리");
        }
    }

    // ─────────────────────────────────────────────── 모듈러: goblin_gear

    /// <summary>고급 글라이더(27136) — 장착: 빌런. 활성화 뒤 한 번 더 활성화.</summary>
    [CardHandler("27136", Trigger = CardTrigger.Attach)]
    public sealed class SuperiorGliderHandler : IAttachHandler
    {
        public bool Attach(CardRuntime rt, Card attachment)
        {
            Game g = rt.Game;
            if (g.Villain == null) return false;
            attachment.Zone = Zone.Play;
            attachment.Host = g.Villain;
            g.Villain.Attachments.Add(attachment);
            rt.Say("고급 글라이더: 빌런에게 장착합니다.");
            return true;
        }
    }

    /// <summary>충격 폭탄(27137) — 장착: 폭탄 카운터 2.</summary>
    [CardHandler("27137", Trigger = CardTrigger.Attach)]
    public sealed class ConcussiveBombHandler : IAttachHandler
    {
        public bool Attach(CardRuntime rt, Card attachment)
        {
            Game g = rt.Game;
            if (g.Villain == null) return false;
            attachment.Zone = Zone.Play;
            attachment.Counters = 2;
            attachment.Host = g.Villain;
            g.Villain.Attachments.Add(attachment);
            rt.Say("충격 폭탄: 빌런에게 장착합니다. (폭탄 카운터 2)");
            return true;
        }
    }

    /// <summary>소이 폭탄(27138) — 장착: 폭탄 카운터 2.</summary>
    [CardHandler("27138", Trigger = CardTrigger.Attach)]
    public sealed class IncendiaryBombHandler : IAttachHandler
    {
        public bool Attach(CardRuntime rt, Card attachment)
        {
            Game g = rt.Game;
            if (g.Villain == null) return false;
            attachment.Zone = Zone.Play;
            attachment.Counters = 2;
            attachment.Host = g.Villain;
            g.Villain.Attachments.Add(attachment);
            rt.Say("소이 폭탄: 빌런에게 장착합니다. (폭탄 카운터 2)");
            return true;
        }
    }

    /// <summary>연막 폭탄(27139) — 장착: 폭탄 카운터 2.</summary>
    [CardHandler("27139", Trigger = CardTrigger.Attach)]
    public sealed class SmokeBombHandler : IAttachHandler
    {
        public bool Attach(CardRuntime rt, Card attachment)
        {
            Game g = rt.Game;
            if (g.Villain == null) return false;
            attachment.Zone = Zone.Play;
            attachment.Counters = 2;
            attachment.Host = g.Villain;
            g.Villain.Attachments.Add(attachment);
            rt.Say("연막 폭탄: 빌런에게 장착합니다. (폭탄 카운터 2)");
            return true;
        }
    }

    /// <summary>원격 조종 항법(27141) — 고급 글라이더가 있으면 빌런 활성화, 없으면 찾아 공개.</summary>
    [CardHandler("27141", Trigger = CardTrigger.Treachery)]
    public sealed class RemotePilotingHandler : ITreacheryHandler
    {
        public void ResolveWhenRevealed(CardRuntime rt, Card treachery)
        {
            Game g = rt.Game;
            Card glider = g.CardsInPlay().FirstOrDefault(c => c.Def.Code == "27136");
            if (glider != null)
            {
                // "the villain activates against you" — 일상이면 암약, 히어로면 공격.
                rt.Say("원격 조종 항법: 고급 글라이더가 있어 빌런이 활성화합니다.");
                g.VillainActivation();
                return;
            }
            Card found = g.TakeFromEncounter("27136") ?? g.EncounterDiscard.FirstOrDefault(c => c.Def.Code == "27136");
            if (found == null) { rt.Say("원격 조종 항법: 고급 글라이더를 찾지 못했습니다."); g.Shuffle(g.EncounterDeck); return; }   // v3.15.18 — 27141 탐색(RRG p.39)
            if (g.EncounterDiscard.Contains(found)) g.EncounterDiscard.Remove(found);
            g.Shuffle(g.EncounterDeck);   // v3.15.18 — 27141 탐색(RRG p.39)
            // "search ... and reveal it" — 공개 경로(쇄도 부여 27140 포함)로 해결한다.
            g.RevealDealtEncounterCard(found, "원격 조종 항법", rt.Active);
        }
    }

    // ─────────────────────────────────────────────── 모듈러: guerrilla_tactics

    /// <summary>합동 작전(27143) — 적 각각 가속 1 (엔진 훅).</summary>
    [CardHandler("27143", Trigger = CardTrigger.SideSchemeEnter)]
    public sealed class SmJointOperationHandler : ISideSchemeEnterHandler
    {
        public void OnSideSchemeEnter(CardRuntime rt, Card scheme)
        {
            rt.Say("합동 작전: 적 각각이 가속 아이콘 1개를 얻습니다.");
        }
    }

    /// <summary>그림자 속에 숨어(27144) — 적 각각 수렁 1.</summary>
    [CardHandler("27144", Trigger = CardTrigger.SideSchemeEnter)]
    public sealed class HideInShadowHandler : ISideSchemeEnterHandler
    {
        public void OnSideSchemeEnter(CardRuntime rt, Card scheme)
        {
            rt.Say("그림자 속에 숨어: 적 각각이 수렁 아이콘 1개를 얻습니다.");
        }
    }

    /// <summary>팀워크가 꿈을 이뤄(27145) — 적 각각 암약 +1 · 공격 +1.</summary>
    [CardHandler("27145", Trigger = CardTrigger.SideSchemeEnter)]
    public sealed class TeamworkHandler : ISideSchemeEnterHandler
    {
        public void OnSideSchemeEnter(CardRuntime rt, Card scheme)
        {
            rt.Say("팀워크가 꿈을 이뤄: 적 각각이 암약 +1과 공격 +1을 받습니다.");
        }
    }

    /// <summary>사방에서(27146) — 적 1명마다 메인 음모에 위협 1.</summary>
    [CardHandler("27146", Trigger = CardTrigger.Treachery)]
    public sealed class FromAllSidesHandler : ITreacheryHandler
    {
        public void ResolveWhenRevealed(CardRuntime rt, Card treachery)
        {
            Game g = rt.Game;
            int n = g.Enemies.Count(e => e != null);   // 활성 빌런 중복 계산 방지
            if (n <= 0) { rt.Say("사방에서: 적이 없습니다."); return; }
            rt.Say($"사방에서: 적 {n}명 → 메인 음모에 위협 {n}");
            g.PlaceThreat(g.SmMainForThreat, n, "사방에서");
        }
    }

    // ─────────────────────────────────────────────── 모듈러: osborn_tech

    /// <summary>오스본 기술 장착물 공통 — 빌런에게 장착.</summary>
    [CardHandler("27147", Trigger = CardTrigger.Attach)]
    [CardHandler("27148", Trigger = CardTrigger.Attach)]
    [CardHandler("27149", Trigger = CardTrigger.Attach)]
    [CardHandler("27150", Trigger = CardTrigger.Attach)]
    [CardHandler("27151", Trigger = CardTrigger.Attach)]
    [CardHandler("27152", Trigger = CardTrigger.Attach)]
    public sealed class OsbornTechAttachHandler : IAttachHandler
    {
        public bool Attach(CardRuntime rt, Card attachment)
        {
            Game g = rt.Game;
            if (g.Villain == null) return false;
            attachment.Zone = Zone.Play;
            attachment.Host = g.Villain;
            g.Villain.Attachments.Add(attachment);
            rt.Say($"{attachment.Name}: 빌런에게 장착합니다.");
            return true;
        }
    }

    // ─────────────────────────────────────────────── 모듈러: personal_nightmare

    /// <summary>유도된 공황(27153) — 아이덴티티에 장착.</summary>
    [CardHandler("27153", Trigger = CardTrigger.Attach)]
    public sealed class InducedPanicHandler : IAttachHandler
    {
        public bool Attach(CardRuntime rt, Card attachment)
        {
            attachment.Zone = Zone.Play;
            attachment.Host = rt.Identity;
            rt.Identity.Attachments.Add(attachment);
            rt.Say("유도된 공황: 당신의 아이덴티티에 장착합니다. (히어로 기본 본문의 유발 능력을 해결할 수 없습니다)");
            return true;
        }
    }

    /// <summary>바보의 낙원(27155) — 승리 1, 손패 +2 (엔진 훅).</summary>
    [CardHandler("27155", Trigger = CardTrigger.SideSchemeEnter)]
    public sealed class FoolsParadiseHandler : ISideSchemeEnterHandler
    {
        public void OnSideSchemeEnter(CardRuntime rt, Card scheme)
        {
            rt.Say("바보의 낙원: 아이덴티티 각각이 손패 크기 +2를 받습니다.");
        }
    }

    /// <summary>내면의 약점(27156) — 공개: 손의 카드 수만큼 위협 추가.</summary>
    [CardHandler("27156", Trigger = CardTrigger.SideSchemeEnter)]
    public sealed class InnerWeaknessHandler : ISideSchemeEnterHandler
    {
        public void OnSideSchemeEnter(CardRuntime rt, Card scheme)
        {
            if (!rt.IsRevealed) return;   // v3.15.8 — When Revealed 전용: 찾아서 놓기(put into play)에는 발동하지 않는다
            int n = rt.Hand.Count;
            if (n <= 0) return;
            rt.Say($"내면의 약점: 손의 카드 {n}장 → 위협 {n} 추가");
            rt.Game.PlaceThreat(scheme, n, "내면의 약점");
        }
    }

    /// <summary>가장 깊은 공포(27157) — 위험: 손의 카드 수만큼 덱 위 버리기, 아이덴티티 전용이면 위협 1 / 아니면 피해 1.</summary>
    [CardHandler("27157", Trigger = CardTrigger.Treachery)]
    public sealed class DeepestFearHandler : ITreacheryHandler
    {
        public void ResolveWhenRevealed(CardRuntime rt, Card treachery)
        {
            Game g = rt.Game;
            int n = rt.Hand.Count;
            // 봇 검수(별건) — 공용 경로로 버려야 거울의 미로 강제 난입·덱 재순환·
            // 덱 위 버리기 반응이 빠지지 않는다. 직접 버리면 전부 우회됐다.
            var gone = g.DiscardTopCards(n, "가장 깊은 공포");
            int hero = gone.Count(c => DeckRules.IsHeroSpecific(c.Def));
            if (hero > 0)
            {
                rt.Say($"가장 깊은 공포: 아이덴티티 전용 카드 {hero}장 → 메인 음모에 위협 1");
                g.PlaceThreat(g.MainScheme, 1, "가장 깊은 공포");
            }
            else
            {
                rt.Say("가장 깊은 공포: 아이덴티티 전용 카드가 버려지지 않아 피해 1점");
                rt.DealDamage(rt.Identity, 1, "가장 깊은 공포");
            }
        }
    }

    // ─────────────────────────────────────────────── 모듈러: sinister_assault

    /// <summary>닥터 옥토퍼스(27158) — 악당: 활성화 뒤 음모 각각에 위협 1.</summary>
    [CardHandler("27158", Trigger = CardTrigger.MinionEnter)]
    public sealed class DocOckMinionHandler : IMinionEnterHandler
    {
        public void OnMinionEnter(CardRuntime rt, Card minion)
        {
            rt.Say("닥터 옥토퍼스: 선동 2 · 악당 · 활성화 뒤 음모 각각에 위협 1");
            if (rt.IsRevealed) rt.Game.ApplyIncite(minion);   // 선동은 공개될 때만
        }
    }

    /// <summary>일렉트로(27159) — 악당.</summary>
    [CardHandler("27159", Trigger = CardTrigger.MinionEnter)]
    public sealed class ElectroMinionHandler : IMinionEnterHandler
    {
        public void OnMinionEnter(CardRuntime rt, Card minion)
        {
            rt.Say("일렉트로: 보복 1 · 악당 — 활성화하면 [energy]·[wild] 카드를 버릴 때까지 덱 위를 버립니다.");
        }
    }

    /// <summary>홉고블린(27160) — 순찰 · 악당: 공격 뒤 간접 피해 2.</summary>
    [CardHandler("27160", Trigger = CardTrigger.MinionEnter)]
    public sealed class HobgoblinMinionHandler : IMinionEnterHandler
    {
        public void OnMinionEnter(CardRuntime rt, Card minion)
        {
            rt.Say("홉고블린: 순찰 · 악당 · 공격 뒤 간접 피해 2");
        }
    }

    /// <summary>사냥꾼 크레이븐(27161) — 침착 · 악당.</summary>
    [CardHandler("27161", Trigger = CardTrigger.MinionEnter)]
    public sealed class KravenMinionHandler : IMinionEnterHandler
    {
        public void OnMinionEnter(CardRuntime rt, Card minion)
        {
            rt.Say("사냥꾼 크레이븐: 침착 · 악당 · 공격 피해 뒤 업그레이드/서포트 1장 버리기");
        }
    }

    /// <summary>스콜피온(27162) — 강인함 · 악당.</summary>
    [CardHandler("27162", Trigger = CardTrigger.MinionEnter)]
    public sealed class ScorpionMinionHandler : IMinionEnterHandler
    {
        public void OnMinionEnter(CardRuntime rt, Card minion)
        {
            rt.Say("스콜피온: 강인함 · 악당 · 공격 피해 뒤 대상 기절(이미 기절이면 피해 2)");
        }
    }

    /// <summary>벌처(27163) — 신속 · 악당.</summary>
    [CardHandler("27163", Trigger = CardTrigger.MinionEnter)]
    public sealed class VultureMinionHandler : IMinionEnterHandler
    {
        public void OnMinionEnter(CardRuntime rt, Card minion)
        {
            rt.Say("벌처: 신속 · 악당 — 활성화 뒤 손에서 무작위 1장을 버립니다.");
        }
    }

    // ─────────────────────────────────────────────── 모듈러: symbiotic_strength

    /// <summary>급조 무기(27164) — 장착: 빌런.</summary>
    [CardHandler("27164", Trigger = CardTrigger.Attach)]
    public sealed class MakeshiftWeaponHandler : IAttachHandler
    {
        public bool Attach(CardRuntime rt, Card attachment)
        {
            Game g = rt.Game;
            if (g.Villain == null) return false;
            attachment.Zone = Zone.Play;
            attachment.Host = g.Villain;
            g.Villain.Attachments.Add(attachment);
            rt.Say("급조 무기: 빌런에게 장착합니다.");
            return true;
        }
    }

    /// <summary>폭력적 성향(27165) — 장착: 빌런.</summary>
    [CardHandler("27165", Trigger = CardTrigger.Attach)]
    public sealed class ViolentTendenciesHandler : IAttachHandler
    {
        public bool Attach(CardRuntime rt, Card attachment)
        {
            Game g = rt.Game;
            if (g.Villain == null) return false;
            attachment.Zone = Zone.Play;
            attachment.Host = g.Villain;
            g.Villain.Attachments.Add(attachment);
            rt.Say("폭력적 성향: 빌런에게 장착합니다.");
            return true;
        }
    }

    /// <summary>거미줄 포획(27166) — 아이덴티티에 장착: 공격하려 할 때 버리고 기절.</summary>
    [CardHandler("27166", Trigger = CardTrigger.Attach)]
    public sealed class WebbedUpHandler : IAttachHandler
    {
        public bool Attach(CardRuntime rt, Card attachment)
        {
            attachment.Zone = Zone.Play;
            attachment.Host = rt.Identity;
            rt.Identity.Attachments.Add(attachment);
            rt.Say("거미줄 포획: 당신의 아이덴티티에 장착합니다.");
            return true;
        }
    }

    /// <summary>격노한 심비오트(27167) — 경호 · 순찰.</summary>
    [CardHandler("27167", Trigger = CardTrigger.MinionEnter)]
    public sealed class EnragedSymbioteHandler : IMinionEnterHandler
    {
        public void OnMinionEnter(CardRuntime rt, Card minion)
        {
            rt.Say("격노한 심비오트: 경호 · 순찰");
        }
    }

    /// <summary>스윙 강습(27168) — 일상: 히어로로 전환 후 빌런 공격 / 히어로: 공격 + 부스트 1장.</summary>
    [CardHandler("27168", Trigger = CardTrigger.Treachery)]
    public sealed class SwingAssaultHandler : ITreacheryHandler
    {
        public void ResolveWhenRevealed(CardRuntime rt, Card treachery)
        {
            Game g = rt.Game;
            if (rt.Form == Form.AlterEgo)
            {
                rt.Say("스윙 강습 (일상): 히어로 형태로 전환하고 빌런이 공격합니다.");
                g.ChangeFormByEffect();   // 카드 능력 전환 — 기본 전환 소모 안 함(RRG)
                if (g.GameEnded) return;
            }
            else
            {
                rt.Say("스윙 강습 (히어로): 빌런이 공격하며 부스트 카드 1장을 추가로 받습니다.");
                g.VillainExtraBoostCards += 1;
            }
            g.VillainAttacks("스윙 강습");
        }
    }

    /// <summary>불안정한 지성(27169) — 쇄도: 빌런에게 뒷면 부스트 카드 1장.</summary>
    [CardHandler("27169", Trigger = CardTrigger.Treachery)]
    public sealed class UnstableMindHandler : ITreacheryHandler
    {
        public void ResolveWhenRevealed(CardRuntime rt, Card treachery)
        {
            rt.Game.SmPlaceBoostOnVillain("불안정한 지성");
        }
    }

    // ─────────────────────────────────────────────── 모듈러: whispers_of_paranoia

    /// <summary>공모의 망상(27170) — 아이덴티티에 장착.</summary>
    [CardHandler("27170", Trigger = CardTrigger.Attach)]
    public sealed class DelusionOfCollusionHandler : IAttachHandler
    {
        public bool Attach(CardRuntime rt, Card attachment)
        {
            attachment.Zone = Zone.Play;
            attachment.Host = rt.Identity;
            rt.Identity.Attachments.Add(attachment);
            rt.Say("공모의 망상: 당신의 아이덴티티에 장착합니다. (동료·[[페르소나]] 서포트를 준비시킬 수 없습니다)");
            return true;
        }
    }

    /// <summary>조종된 정신(27171) — 비용이 가장 낮은 동료에게 장착.</summary>
    [CardHandler("27171", Trigger = CardTrigger.Attach)]
    public sealed class ManipulatedMindHandler : IAttachHandler
    {
        public bool Attach(CardRuntime rt, Card attachment)
        {
            Game g = rt.Game;
            var allies = rt.Play.Where(c => c.Def.Kind == CardType.Ally && !g.MtsCannotHaveEncounterAttached(c)).ToList();
            if (allies.Count == 0) { rt.Say("조종된 정신: 동료가 없어 쇄도를 얻습니다."); g.Surge("조종된 정신"); return true; }
            int lowest = allies.Min(c => c.Def.Cost);
            var tied = allies.Where(c => c.Def.Cost == lowest).ToList();
            Card pick = tied.Count == 1 ? tied[0] : rt.PickCharacter("조종된 정신 — 장착할 동료", tied, true);
            if (pick == null) pick = tied[0];
            rt.Say($"조종된 정신: '{pick.Name}'에게 장착합니다. (본문 없는 하수인으로 취급)");
            rt.Game.V35TurnAllyIntoMinion(pick, attachment, "", rt.Active, "조종된 정신");
            return true;
        }
    }

    /// <summary>오랜 원한(27172) — 네메시스 하수인을 찾아 공개하고 장착.</summary>
    [CardHandler("27172", Trigger = CardTrigger.Attach)]
    public sealed class OldGrudgeHandler : IAttachHandler
    {
        public bool Attach(CardRuntime rt, Card attachment)
        {
            Game g = rt.Game;
            string code = rt.Active.HeroDeck != null && rt.Active.HeroDeck.NemesisMinion != null
                ? rt.Active.HeroDeck.NemesisMinion : "";
            Card minion = null;
            if (!string.IsNullOrEmpty(code))
            {
                minion = g.SetAside.FirstOrDefault(c => c.Def.Code == code)
                         ?? g.TakeFromEncounter(code);
            }
            if (minion == null) { rt.Say("오랜 원한: 네메시스 하수인을 찾지 못했습니다."); if (!string.IsNullOrEmpty(code)) g.Shuffle(g.EncounterDeck); return false; }   // v3.15.18 — 27172 탐색(RRG p.39)
            if (g.SetAside.Contains(minion)) g.SetAside.Remove(minion);
            g.Shuffle(g.EncounterDeck);   // v3.15.18 — 27172 탐색(RRG p.39)
            rt.Say($"오랜 원한: 네메시스 하수인 {Josa.QEul(minion.Name)} 공개합니다.");
            g.PutMinion(minion);
            attachment.Zone = Zone.Play;
            attachment.Host = minion;
            minion.Attachments.Add(attachment);
            g.W5FRefreshEnemyHp();   // 27172 체력 +1은 동적 재계산
            rt.Say($"오랜 원한: {minion.Name}에게 장착합니다. (체력 +1)");
            return true;
        }
    }

    /// <summary>분석 마비(27173) — 네메시스 부가 음모를 찾아 공개, 그 위협만큼 추가.</summary>
    [CardHandler("27173", Trigger = CardTrigger.SideSchemeEnter)]
    public sealed class AnalysisParalysisHandler : ISideSchemeEnterHandler
    {
        public void OnSideSchemeEnter(CardRuntime rt, Card scheme)
        {
            if (!rt.IsRevealed) return;   // v3.15.8 — When Revealed 전용: 찾아서 놓기(put into play)에는 발동하지 않는다
            Game g = rt.Game;
            string code = rt.Active.HeroDeck != null && rt.Active.HeroDeck.NemesisScheme != null
                ? rt.Active.HeroDeck.NemesisScheme : "";
            if (string.IsNullOrEmpty(code)) { rt.Say("분석 마비: 네메시스 부가 음모가 없습니다."); return; }
            Card nem = g.SetAside.FirstOrDefault(c => c.Def.Code == code) ?? g.TakeFromEncounter(code);
            if (nem == null) { rt.Say("분석 마비: 네메시스 부가 음모를 찾지 못했습니다."); g.Shuffle(g.EncounterDeck); return; }   // v3.15.18 — 27173 탐색(RRG p.39)
            if (g.SetAside.Contains(nem)) g.SetAside.Remove(nem);
            g.Shuffle(g.EncounterDeck);   // v3.15.18 — 27173 탐색(RRG p.39)
            rt.Say($"분석 마비: 네메시스 부가 음모 {Josa.QEul(nem.Name)} 공개합니다.");
            g.PutSideScheme(nem, "분석 마비");
            int x = nem.Threat;
            if (x > 0)
            {
                rt.Say($"분석 마비: 그 음모의 위협 {x}만큼 이 카드에 추가합니다.");
                g.PlaceThreat(scheme, x, "분석 마비");
            }
        }
    }

    // ─────────────────────────────────────────────── 영웅 네메시스 (27026~27029 · 27057~27060)

    /// <summary>재생 연구(27026)/리저드(27027) — 엔진 훅에서 빌런 페이즈 시작 치료.</summary>
    [CardHandler("27026", Trigger = CardTrigger.SideSchemeEnter)]
    public sealed class RegenerativeResearchHandler : ISideSchemeEnterHandler
    {
        public void OnSideSchemeEnter(CardRuntime rt, Card scheme)
        {
            // 구간25 A5 — 등장 안내는 찍지 않는다(치료는 빌런 페이즈 시작 훅).
        }
    }

    [CardHandler("27027", Trigger = CardTrigger.MinionEnter)]
    public sealed class LizardHandler : IMinionEnterHandler
    {
        public void OnMinionEnter(CardRuntime rt, Card minion)
        {
            // 구간25 A5 — 등장 안내는 찍지 않는다.
        }
    }

    /// <summary>실험용 주사(27028) — 남은 체력이 가장 많은 하수인에게 장착(없으면 쇄도).</summary>
    [CardHandler("27028", Trigger = CardTrigger.Attach)]
    public sealed class ExperimentalInjectionHandler : IAttachHandler
    {
        public bool Attach(CardRuntime rt, Card attachment)
        {
            Game g = rt.Game;
            if (g.Minions.Count == 0) { rt.Say("실험용 주사: 하수인이 없어 쇄도를 얻습니다."); g.Surge("실험용 주사"); return true; }
            int most = g.Minions.Max(m => m.MaxHp - m.Damage);
            var tied = g.Minions.Where(m => m.MaxHp - m.Damage == most).ToList();
            Card pick = tied.Count == 1 ? tied[0] : rt.PickCharacter("실험용 주사 — 장착할 하수인", tied, true);
            if (pick == null) pick = tied[0];
            attachment.Zone = Zone.Play;
            attachment.Host = pick;
            pick.Attachments.Add(attachment);
            if (!pick.GrantedTraits.Contains("Creature")) pick.GrantedTraits.Add("Creature");
            // 잔존 근사 11 — 27028 +4는 MaxHp 게터 동적 보정
            rt.Say($"실험용 주사: {pick.Name}에게 장착합니다. ([[생명체]] · 체력 +4)");
            return true;
        }
    }

    /// <summary>냉혈하게(27029) — 리저드가 공격, 그 공격이 끝날 때까지 이벤트 사용 불가, 공격이 없으면 쇄도.</summary>
    [CardHandler("27029", Trigger = CardTrigger.Treachery)]
    public sealed class InColdBloodHandler : ITreacheryHandler
    {
        public void ResolveWhenRevealed(CardRuntime rt, Card treachery)
        {
            Game g = rt.Game;
            Card lizard = g.Minions.FirstOrDefault(m => m.Def.Code == "27027");
            // 웨이브5 검수 A — 일상 형태면 공격이 이루어지지 않으므로 쇄도.
            //   카드 효과 공격이라 리저드가 소진 상태여도 공격한다(activation=false).
            if (lizard == null || rt.Form != Form.Hero)
            {
                rt.Say(lizard == null ? "냉혈하게: 리저드가 없어 쇄도를 얻습니다."
                                      : "냉혈하게: 일상 형태라 리저드가 공격하지 못해 쇄도를 얻습니다.");
                g.Surge("냉혈하게");
                return;
            }
            rt.Say("냉혈하게: 리저드가 당신을 공격합니다. 그 공격이 끝날 때까지 이벤트를 사용할 수 없습니다.");
            rt.Active.SmEventLocked = true;
            g.SmMinionActivationProceeded = false;
            try { g.MinionAttack(lizard, false, false); }
            finally { rt.Active.SmEventLocked = false; }
            if (!g.SmMinionActivationProceeded && !g.GameEnded)
            {
                rt.Say("냉혈하게: 공격이 이루어지지 않아 쇄도를 얻습니다.");
                g.Surge("냉혈하게");
            }
        }
    }

    /// <summary>먹잇감 추적(27057) — 일상 형태면 가속 카운터 1.</summary>
    [CardHandler("27057", Trigger = CardTrigger.SideSchemeEnter)]
    public sealed class HuntedHandler : ISideSchemeEnterHandler
    {
        public void OnSideSchemeEnter(CardRuntime rt, Card scheme)
        {
            if (!rt.IsRevealed) return;   // v3.15.8 — When Revealed 전용: 찾아서 놓기(put into play)에는 발동하지 않는다
            if (rt.Form == Form.AlterEgo)
            {
                scheme.Counters++;
                rt.Say("먹잇감 추적: 일상 형태 → 가속 카운터 1개");
            }
        }
    }

    /// <summary>프라울러(27058) — 완강, 일상 형태면 강인함.</summary>
    [CardHandler("27058", Trigger = CardTrigger.MinionEnter)]
    public sealed class ProwlerHandler : IMinionEnterHandler
    {
        public void OnMinionEnter(CardRuntime rt, Card minion)
        {
            if (!rt.IsRevealed) return;   // v3.15.8 — When Revealed 전용: 찾아서 놓기(put into play)에는 발동하지 않는다
            if (rt.Form == Form.AlterEgo)
            {
                minion.Status |= Status.Tough;
                rt.Say("프라울러: 일상 형태 → 강인함 상태 카드를 받습니다.");
            }
        }
    }

    /// <summary>면도날 발톱(27059) — 기본 체력이 가장 높은 하수인에게 장착, 관통.</summary>
    [CardHandler("27059", Trigger = CardTrigger.Attach)]
    public sealed class RazorClawsHandler : IAttachHandler
    {
        public bool Attach(CardRuntime rt, Card attachment)
        {
            Game g = rt.Game;
            if (g.Minions.Count == 0) { rt.Say("면도날 발톱: 하수인이 없어 쇄도를 얻습니다."); g.Surge("면도날 발톱"); return true; }
            int most = g.Minions.Max(m => m.Def.Hp);
            var tied = g.Minions.Where(m => m.Def.Hp == most).ToList();
            Card pick = tied.Count == 1 ? tied[0] : rt.PickCharacter("면도날 발톱 — 장착할 하수인", tied, true);
            if (pick == null) pick = tied[0];
            attachment.Zone = Zone.Play;
            attachment.Host = pick;
            pick.Attachments.Add(attachment);
            rt.Say($"면도날 발톱: {pick.Name}에게 장착합니다. (공격 +2 · 관통)");
            return true;
        }
    }

    /// <summary>난도질(27060) — 프라울러가 남은 체력이 가장 적은 플레이어를 공격(일상 형태여도).</summary>
    [CardHandler("27060", Trigger = CardTrigger.Treachery)]
    public sealed class SlashHandler : ITreacheryHandler
    {
        public void ResolveWhenRevealed(CardRuntime rt, Card treachery)
        {
            Game g = rt.Game;
            Card prowler = g.Minions.FirstOrDefault(m => m.Def.Code == "27058");
            if (prowler == null)
            {
                rt.Say("난도질: 프라울러가 없어 쇄도를 얻습니다.");
                g.Surge("난도질");
                return;
            }
            var living = g.Players.Where(p => !p.Defeated && p.Identity != null).ToList();
            int fewest = living.Min(p => p.Identity.MaxHp - p.Identity.Damage);
            var tied = living.Where(p => p.Identity.MaxHp - p.Identity.Damage == fewest).ToList();
            PlayerState weakest = tied.Count == 1 ? tied[0]
                : g.ChooseOnePlayer("난도질", "남은 체력이 가장 적은 플레이어 중 프라울러가 공격할 플레이어를 고르세요.",
                                    p => tied.Contains(p));
            if (weakest == null) weakest = tied[0];
            // 웨이브5 검수 A — 격파 판정을 위해 공격 전 캐릭터 상태를 기록한다.
            var before = new List<Card>();
            foreach (PlayerState p in g.Players)
            {
                if (p.Identity != null) before.Add(p.Identity);
                before.AddRange(p.Play.Where(c => c.Def.Kind == CardType.Ally));
            }
            using (g.As(weakest))
            {
                rt.Say($"난도질: 프라울러가 남은 체력이 가장 적은 {Josa.Eul(weakest.Label)} 공격합니다.");
                g.SmMinionActivationProceeded = false;
                // 2026-12-24 사용자 결정 — 소진한 프라울러도 난도질로 공격한다.
                // 기절 등 다른 사유로 공격이 이루어지지 않으면 쇄도를 얻는다.
                // 일상 형태인 플레이어도 공격 대상이 되는 것은 forceAttack이 맡는다.
                g.MinionAttack(prowler, false, false, 0, true);
            }
            bool defeatedAny = before.Any(c => c.Damage >= c.MaxHp &&
                (g.Players.Any(p => p.Defeated && p.Identity == c) ||
                 !g.AllPlay.Contains(c)));
            if (!g.GameEnded && (defeatedAny || !g.SmMinionActivationProceeded))
            {
                rt.Say("난도질: 캐릭터가 격파됐거나 공격이 이루어지지 않아 쇄도를 얻습니다.");
                g.Surge("난도질");
            }
        }
    }
}
