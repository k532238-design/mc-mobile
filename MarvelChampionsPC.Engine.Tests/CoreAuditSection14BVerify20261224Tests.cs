using System;
using System.Collections.Generic;
using System.Linq;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>
    /// 전수조사 구간14 재검수 구멍 묶음 B 킵 수정(2026-12-24) 회귀 테스트.
    /// 1) 빌런 공격 금지 검사(미스티크·과거와 대면) 2) 초과 피해 상한·전역 덮어쓰기
    /// 3) 마법 방패 직접 피해·강인함 4) 전세 역전 사본·대상 5) 최후의 저항 사본
    /// 6) 현실 왜곡 소유자별 제시 7) 혼돈 마법 후보 1장 확인 창 8) 비행 특성 연결.
    /// 결정 사안(15012·15005)은 건드리지 않는다.
    /// </summary>
    public static partial class Program
    {
        private static Card R14BPlay(Game g, string code)
        {
            Card c = g.NewCard(code);
            c.Zone = Zone.Play;
            g.Play.Add(c);
            return c;
        }

        private static Card R14BMinion(Game g, string code, int hp)
        {
            Card m = g.NewCard(code);
            m.Zone = Zone.Play; m.MaxHp = hp; m.Damage = 0; m.EngagedWith = g.Active;
            g.Minions.Add(m);
            return m;
        }

        private static Card R14BHand(Game g, string code)
        {
            Card c = g.NewCard(code);
            c.Zone = Zone.Hand;
            g.Hand.Add(c);
            return c;
        }

        private static void R14BResources(Game g, int n = 8)
        {
            for (int i = 0; i < n; i++) R14BHand(g, "01088");
        }

        private static void CoreAuditSection14BVerify20261224(StubUi ui)
        {
            Section("전수조사 구간14 재검수 구멍 묶음B 킵 (2026-12-24)");
            ui.MultiChooser = null; ui.PayOverride = null;

            // 1a) 위압(15028) — 미스티크(32080)가 있으면 빌런을 공격할 수 없다
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "quicksilver");
                g.Form = Form.Hero; g.Minions.Clear();
                R14BMinion(g, "32080", 5);
                Card ev = GiveCard(g, "15028");
                ui.Chooser = p => p.Cancelable ? -1 : 0;
                int vdmg = g.Villain.Damage;
                g.PlayCardFree(ev);
                Check(g.Villain.Damage == vdmg && g.Log.Any(l => l.Contains("위압: 미스티크")),
                    "15028: 미스티크가 있으면 빌런 피해 없음", "villainDmg " + vdmg + "→" + g.Villain.Damage);
            }

            // 1b) 신속한 응징(15014) — 암약 뒤 미스티크 때문에 공격 부분만 막힌다
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "quicksilver");
                g.Form = Form.Hero; g.Minions.Clear();
                R14BMinion(g, "32080", 5);
                Card ev = GiveCard(g, "15014");
                ui.Chooser = p => p.Cancelable ? -1 : 0;
                int vdmg = g.Villain.Damage;
                g.PlayCardFree(ev);
                Check(g.Villain.Damage == vdmg && g.Log.Any(l => l.Contains("신속한 응징: 미스티크")),
                    "15014: 미스티크가 있으면 빌런 피해 없음", "villainDmg " + vdmg + "→" + g.Villain.Damage);
            }

            // 1c) PickEnemy — 과거와 대면(49022) 중에는 빌런이 공격 대상 후보에서 빠진다
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
                g.Form = Form.Hero; g.Minions.Clear();
                Card m = R14BMinion(g, "01121", 3);
                g.W84CannotAttackVillainPlayers.Add(g.Active);
                List<Card> seen = null;
                ui.Chooser = p =>
                {
                    seen = p.Options.Select(o => o.Tag as Card).ToList();
                    int i = p.Options.FindIndex(o => o.Tag == m);
                    return i >= 0 ? i : -1;
                };
                Card pick = g.PickEnemy("입자 포 — 공격 대상");
                Check(pick == m && seen != null && !seen.Contains(g.Villain),
                    "49022: 공격 대상 선택에서 빌런 후보 제외");
                // 경호 무시 선택(피해 효과)은 그대로 빌런을 고를 수 있다
                seen = null;
                ui.Chooser = p =>
                {
                    seen = p.Options.Select(o => o.Tag as Card).ToList();
                    int i = p.Options.FindIndex(o => o.Tag == g.Villain);
                    return i >= 0 ? i : -1;
                };
                pick = g.PickEnemy("피해 효과 — 대상", true, true, true);
                Check(pick == g.Villain && seen != null && seen.Contains(g.Villain),
                    "49022: 경호 무시 피해 효과 선택은 빌런 허용");
            }

            // 2a) 난전 속으로(16042) — 님로드 단계 상한 3을 반영한 초과 피해만 위협 제거
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "rocket");
                g.Form = Form.Hero; g.Minions.Clear(); g.Threat = 5;
                Card nimrod = R14BMinion(g, "32166", 2);
                Card ev = GiveCard(g, "16042");
                ui.Chooser = p =>
                {
                    int i = p.Options.FindIndex(o => o.Tag == nimrod);
                    if (i >= 0) return i;
                    return p.Cancelable ? -1 : 0;
                };
                g.PlayCardFree(ev);
                Check(!g.Minions.Contains(nimrod) && g.Threat == 4,
                    "16042+님로드: 상한 3 반영 초과 1만큼만 위협 제거(5→4)", "threat=" + g.Threat);
            }

            // 2b) 죽였어(16029a) — 단계 상한이 거의 소진된 뒤의 큰 피해는 초과 피해가 아니다
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "rocket");
                g.Form = Form.Hero; g.Minions.Clear();
                Card nimrod = R14BMinion(g, "32166", 3);
                ui.Chooser = p => p.Cancelable ? -1 : 0;
                g.DealDamage(nimrod, 2, false, "테스트");   // 단계 상한 3 중 2 사용, 남은 체력 1
                ui.Prompts.Clear();
                g.DealDamage(nimrod, 6, false, "테스트");   // 상한 반영 시 1점만 들어감 → 초과 0
                Check(!g.Minions.Contains(nimrod) && g.LastDealDamagePostPrevention == 1 &&
                      !ui.Prompts.Any(p => p.Title.Contains("죽였어")),
                    "16029a+님로드: 상한 반영 양 1 기록·초과 피해 반응 없음",
                    "last=" + g.LastDealDamagePostPrevention);
            }

            // 2c) 공격 뒤 반응의 다른 공격이 전역 기록을 덮어써도 out 값은 원래 공격 값
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
                g.Form = Form.Hero; g.Minions.Clear(); g.Threat = 5;
                Card m = R14BMinion(g, "01121", 2);
                GiveCard(g, "01052");   // 적을 추적하다 — 격파 뒤 반응 창
                bool nested = false;
                ui.Chooser = p =>
                {
                    if (!nested && (p.Title.Contains("적을 추적하다") ||
                        p.Options.Any(o => o.Label != null && o.Label.Contains("적을 추적하다"))))
                    {
                        nested = true;
                        g.StrikeAndRetaliate(g.Identity, g.Villain, 1, "중첩 공격", false);
                        return -1;
                    }
                    return p.Cancelable ? -1 : 0;
                };
                int dealt = g.StrikeAndRetaliate(g.Identity, m, 6, "테스트 공격", false,
                                                 false, false, false, out int postPrevention);
                Check(dealt == 2 && postPrevention == 6 && g.LastStrikePostPreventionAmount == 6 && nested,
                    "StrikeAndRetaliate: 중첩 공격 뒤에도 방지 후 피해량 6 유지",
                    $"dealt={dealt} post={postPrevention} last={g.LastStrikePostPreventionAmount}");
            }

            // 3a) 마법 방패(15008) — 공격 아닌 직접 피해(아이덴티티)에도 제시, 한 번만
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "scarlet-witch");
                g.Form = Form.Hero;
                Card shield = R14BPlay(g, "15008");
                ui.Prompts.Clear();
                ui.Chooser = p => p.Title.Contains("마법 방패") ? 0 : (p.Cancelable ? -1 : 0);
                int dmg0 = g.Identity.Damage;
                g.DealDamage(g.Identity, 4, false, "테스트 직접 피해");
                Check(g.Identity.Damage == dmg0 + 1 && !g.Play.Contains(shield) &&
                      ui.Prompts.Count(p => p.Title.Contains("마법 방패")) == 1,
                    "15008: 직접 피해 4 중 3 방지·제시 1회",
                    "dmg=" + g.Identity.Damage);
            }

            // 3b) 마법 방패 — 동료 직접 피해에도 제시
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "scarlet-witch");
                g.Form = Form.Hero;
                Card ally = R14BPlay(g, "01068");
                ally.MaxHp = Math.Max(ally.MaxHp, 3);
                Card shield = R14BPlay(g, "15008");
                ui.Chooser = p => p.Title.Contains("마법 방패") ? 0 : (p.Cancelable ? -1 : 0);
                g.DealDamage(ally, 3, false, "테스트 직접 피해");
                Check(ally.Damage == 0 && !g.Play.Contains(shield),
                    "15008: 동료 직접 피해 3 전부 방지", "allyDmg=" + ally.Damage);
            }

            // 3c) 마법 방패 — 간접 피해 경로와 이중 제시 없음
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "scarlet-witch");
                g.Form = Form.Hero;
                Card shield = R14BPlay(g, "15008");
                ui.Prompts.Clear();
                ui.Chooser = p =>
                {
                    int i = p.Options.FindIndex(o => o.Tag == g.Identity);
                    if (i >= 0) return i;
                    if (p.Title.Contains("마법 방패")) return 0;
                    // 난입 창(여러 장)에서는 마법 방패 선택지를 고른다
                    int j = p.Options.FindIndex(o => o.Label != null && o.Label.Contains("마법 방패"));
                    if (j >= 0) return j;
                    return p.Cancelable ? -1 : 0;
                };
                int dmg0 = g.Identity.Damage;
                g.AssignDamage(3, "테스트 간접 피해");
                int shieldPrompts = ui.Prompts.Count(p => p.Title.Contains("마법 방패") ||
                    p.Options.Any(o => o.Label != null && o.Label.Contains("마법 방패")));
                Check(g.Identity.Damage == dmg0 + 2 && !g.Play.Contains(shield) && shieldPrompts == 1,
                    "15008: 간접 피해 3점 중 1점 방지·제시 1회(이중 제시 없음)",
                    $"dmg={g.Identity.Damage} prompts={shieldPrompts}");
            }

            // 3d) 마법 방패 — 강인함인 아이덴티티에게 공격 방지 창을 열지 않음(관통이면 예외)
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "scarlet-witch");
                g.Form = Form.Hero;
                Card shield = R14BPlay(g, "15008");
                g.Identity.Status |= Status.Tough;
                ui.Prompts.Clear();
                ui.Chooser = p => p.Cancelable ? -1 : 0;
                int left = g.OfferAttackInterrupts(5, g.Villain);
                bool offered = ui.Prompts.Any(p => p.Title.Contains("마법 방패") ||
                    p.Options.Any(o => o.Label != null && o.Label.Contains("마법 방패")));
                Check(left == 5 && !offered && g.Play.Contains(shield),
                    "15008: 강인함이면 공격 방지 창 없음", "left=" + left);

                // 관통 공격이면 강인함이 벗겨지므로 제시한다
                Card pierce = g.NewCard("32028");   // 멈출 수 없는 힘 — 장착된 적 공격 관통
                pierce.Zone = Zone.Play; pierce.Host = g.Villain;
                g.Villain.Attachments.Add(pierce);
                ui.Prompts.Clear();
                ui.Chooser = p =>
                {
                    if (p.Title.Contains("마법 방패")) return 0;
                    int j = p.Options.FindIndex(o => o.Label != null && o.Label.Contains("마법 방패"));
                    if (j >= 0) return j;
                    return p.Cancelable ? -1 : 0;
                };
                left = g.OfferAttackInterrupts(5, g.Villain);
                Check(left == 2 && !g.Play.Contains(shield),
                    "15008: 관통 공격이면 강인함이어도 제시·3 방지", "left=" + left);
            }

            // 4a) 전세 역전(15015) — 사본 2장 연속 사용
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "scarlet-witch");
                g.Form = Form.Hero; g.Minions.Clear(); g.Threat = 0;
                foreach (Card c in g.Hand.ToList()) g.DiscardFromHand(c);
                Card ev1 = R14BHand(g, "15015");
                Card ev2 = R14BHand(g, "15015");
                R14BResources(g);
                ui.Chooser = p =>
                {
                    if (p.Title.Contains("전세 역전")) return 0;
                    int i = p.Options.FindIndex(o => o.Tag == g.Villain);
                    return i >= 0 ? i : (p.Cancelable ? -1 : 0);
                };
                int vdmg = g.Villain.Damage;
                g.V193OfferTotalDomination(g.MainScheme);
                Check(g.Villain.Damage == vdmg + 6 && !g.Hand.Contains(ev1) && !g.Hand.Contains(ev2),
                    "15015: 사본 2장 연속 사용해 피해 3+3", "villainDmg " + vdmg + "→" + g.Villain.Damage);
            }

            // 4b) 전세 역전 — 첫 사본 거절 시 두 번째 사본 제시, 거절 사본은 다시 묻지 않음
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "scarlet-witch");
                g.Form = Form.Hero; g.Minions.Clear(); g.Threat = 0;
                foreach (Card c in g.Hand.ToList()) g.DiscardFromHand(c);
                Card ev1 = R14BHand(g, "15015");
                Card ev2 = R14BHand(g, "15015");
                R14BResources(g);
                int offers = 0;
                ui.Chooser = p =>
                {
                    if (p.Title == "전세 역전") { offers++; return offers == 1 ? -1 : 0; }
                    int i = p.Options.FindIndex(o => o.Tag == g.Villain);
                    return i >= 0 ? i : (p.Cancelable ? -1 : 0);
                };
                int vdmg = g.Villain.Damage;
                g.V193OfferTotalDomination(g.MainScheme);
                Check(offers == 2 && g.Villain.Damage == vdmg + 3 &&
                      g.Hand.Contains(ev1) && !g.Hand.Contains(ev2),
                    "15015: 거절한 사본은 다시 묻지 않고 다음 사본 제시",
                    $"offers={offers} villainDmg={g.Villain.Damage}");
            }

            // 4c) 전세 역전 — 대상이 없으면 확인 창 없이 카드·비용 유지
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "scarlet-witch");
                g.Form = Form.Hero; g.Minions.Clear(); g.Threat = 0;
                g.Villain = null;
                foreach (Card c in g.Hand.ToList()) g.DiscardFromHand(c);
                Card ev = R14BHand(g, "15015");
                R14BResources(g);
                ui.Prompts.Clear();
                ui.Chooser = p => 0;
                g.V193OfferTotalDomination(g.MainScheme);
                Check(g.Hand.Contains(ev) && !ui.Prompts.Any(p => p.Title.Contains("전세 역전")),
                    "15015: 대상 없으면 제시 없이 카드 유지");
            }

            // 4d) 전세 역전 — 대상 선택 취소 불가(취소가 돌아와도 첫 대상에게 피해)
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "scarlet-witch");
                g.Form = Form.Hero; g.Minions.Clear(); g.Threat = 0;
                foreach (Card c in g.Hand.ToList()) g.DiscardFromHand(c);
                R14BHand(g, "15015");
                R14BResources(g);
                bool targetCancelable = true;
                ui.Chooser = p =>
                {
                    if (p.Title.Contains("전세 역전 — 피해")) { targetCancelable = p.Cancelable; return -1; }
                    if (p.Title.Contains("전세 역전")) return 0;
                    return p.Cancelable ? -1 : 0;
                };
                int vdmg = g.Villain.Damage;
                g.V193OfferTotalDomination(g.MainScheme);
                Check(!targetCancelable && g.Villain.Damage == vdmg + 3,
                    "15015: 대상 선택 취소 불가·비용만 소모되지 않음",
                    "villainDmg " + vdmg + "→" + g.Villain.Damage);
            }

            // 5) 최후의 저항(15029) — 같은 공격에 두 번째 사본도 제시, 동료 버리기는 한 번
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "quicksilver");
                g.Form = Form.Hero; g.Play.Clear();
                Card ally = R14BPlay(g, "01051");
                ally.MaxHp = ally.Def.Hp;
                foreach (Card c in g.Hand.ToList()) g.DiscardFromHand(c);
                Card ev1 = R14BHand(g, "15029");
                Card ev2 = R14BHand(g, "15029");
                R14BResources(g);
                ui.Chooser = p => p.Title.Contains("최후의 저항") ? 0 : (p.Cancelable ? -1 : 0);
                int bonus = g.V193OfferLastStand(ally);
                g.V193AfterLastStand(ally);
                Check(bonus == 6 && !g.Hand.Contains(ev1) && !g.Hand.Contains(ev2) &&
                      !g.Play.Contains(ally) && g.Discard.Count(c => c == ally) == 1,
                    "15029: 사본 2장 +6·동료 버리기 한 번", "bonus=" + bonus);
            }

            // 6a) 현실 왜곡(15006) — 2인에서 첫 소유자 거절 시 다음 소유자에게 제시
            {
                Game g = NewDuo(ui, "rhino", Difficulty.Normal, "bomb_scare", "scarlet-witch", "quicksilver");
                PlayerState p1 = g.Players[0], p2 = g.Players[1];
                p1.Form = Form.Hero; p2.Form = Form.Hero;
                ClearHand(g, p1); ClearHand(g, p2);
                Card ev1 = PutHandFor(g, p1, "15006");
                for (int i = 0; i < 4; i++) PutHandFor(g, p1, "01088");
                Card ev2 = PutHandFor(g, p2, "15006");
                for (int i = 0; i < 4; i++) PutHandFor(g, p2, "01088");
                Card revealed = g.NewCard("01133");
                revealed.Zone = Zone.EncounterDeck;
                int offers = 0;
                ui.Chooser = p =>
                {
                    if (p.Title.Contains("현실 왜곡")) { offers++; return offers == 1 ? -1 : 0; }
                    return p.Cancelable ? -1 : 0;
                };
                bool used;
                using (g.As(p1)) used = g.V193OfferEncounterCancel(revealed);
                Check(used && offers == 2 && p1.Hand.Contains(ev1) && !p2.Hand.Contains(ev2) &&
                      g.EncounterDiscard.Contains(revealed),
                    "15006: 첫 소유자 거절 시 다음 소유자가 사용",
                    $"used={used} offers={offers}");
            }

            // 6b) 현실 왜곡 — 지불 취소 시 다음 소유자에게 제시
            {
                Game g = NewDuo(ui, "rhino", Difficulty.Normal, "bomb_scare", "scarlet-witch", "quicksilver");
                PlayerState p1 = g.Players[0], p2 = g.Players[1];
                p1.Form = Form.Hero; p2.Form = Form.Hero;
                ClearHand(g, p1); ClearHand(g, p2);
                Card ev1 = PutHandFor(g, p1, "15006");
                for (int i = 0; i < 4; i++) PutHandFor(g, p1, "01088");
                Card ev2 = PutHandFor(g, p2, "15006");
                for (int i = 0; i < 4; i++) PutHandFor(g, p2, "01088");
                Card revealed = g.NewCard("01133");
                revealed.Zone = Zone.EncounterDeck;
                bool cancelledOnce = false;
                ui.PayOverride = r =>
                {
                    if (r.Title.Contains("현실 왜곡") && !cancelledOnce)
                    {
                        cancelledOnce = true;
                        return new PaymentResult { Cancelled = true };
                    }
                    return null;
                };
                ui.Chooser = p => p.Title.Contains("현실 왜곡") ? 0 : (p.Cancelable ? -1 : 0);
                bool used;
                using (g.As(p1)) used = g.V193OfferEncounterCancel(revealed);
                ui.PayOverride = null;
                Check(used && cancelledOnce && p1.Hand.Contains(ev1) && !p2.Hand.Contains(ev2),
                    "15006: 지불 취소 시 다음 소유자에게 제시", $"used={used}");
            }

            // 6c) 현실 왜곡 지불 취소 뒤에도 질서와 혼돈 제시 + 보정 가능성 문구
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "scarlet-witch");
                g.Form = Form.Hero;
                Card qsAlly = R14BPlay(g, "15002");   // 퀵실버 동료 — 팀업 조건
                qsAlly.MaxHp = qsAlly.Def.Hp;
                Card evo = g.NewCard("15024");        // 다음 진화 — 보정 가능성
                evo.Zone = Zone.Play; evo.Threat = 2;
                g.SideSchemes.Add(evo);
                foreach (Card c in g.Hand.ToList()) g.DiscardFromHand(c);
                Card reality = R14BHand(g, "15006");
                Card chaos = R14BHand(g, "15018");
                R14BResources(g);
                Card revealed = g.NewCard("01133");   // 배반
                revealed.Zone = Zone.EncounterDeck;
                string realityMessage = null;
                bool cancelledOnce = false;
                ui.PayOverride = r =>
                {
                    if (r.Title.Contains("현실 왜곡") && !cancelledOnce)
                    {
                        cancelledOnce = true;
                        return new PaymentResult { Cancelled = true };
                    }
                    return null;
                };
                ui.Chooser = p =>
                {
                    if (p.Title.Contains("현실 왜곡")) { realityMessage = p.Message; return 0; }
                    if (p.Title.Contains("질서와 혼돈")) return 0;
                    return p.Cancelable ? -1 : 0;
                };
                int vdmg = g.Villain.Damage;
                bool used = g.V193OfferEncounterCancel(revealed);
                ui.PayOverride = null;
                Check(used && cancelledOnce && g.Hand.Contains(reality) && !g.Hand.Contains(chaos) &&
                      g.Villain.Damage == vdmg + 2 && g.EncounterDiscard.Contains(revealed),
                    "15006 지불 취소 뒤 질서와 혼돈 제시·사용",
                    $"used={used} villainDmg={g.Villain.Damage}");
                Check(realityMessage != null && realityMessage.Contains("보정") &&
                      realityMessage.Contains("달라질 수 있음"),
                    "15006: 확인 문구에 보정 가능성 표시", realityMessage ?? "(없음)");
            }

            // 7) 혼돈 마법(15003) — 후보 1장이어도 확인 창, 취소 시 전체 롤백
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "scarlet-witch");
                g.Form = Form.Hero;
                foreach (Card c in g.Hand.ToList()) g.DiscardFromHand(c);
                Card chaosMagic = R14BHand(g, "15003");
                Card ally = R14BHand(g, "01006");   // 메이 숙부 — 유일한 후보
                R14BResources(g);
                ui.Prompts.Clear();
                ui.Chooser = p => p.Title.Contains("혼돈 마법") ? -1 : (p.Cancelable ? -1 : 0);
                g.PlayCard(chaosMagic);
                Check(ui.Prompts.Any(p => p.Title.Contains("혼돈 마법 — 플레이할 카드")) &&
                      g.Hand.Contains(chaosMagic) && g.Hand.Contains(ally) && !g.Play.Contains(ally),
                    "15003: 후보 1장 확인 창·취소 시 전체 롤백");

                // 수락하면 후보를 비용 없이 플레이한다
                ui.Chooser = p =>
                {
                    int i = p.Options.FindIndex(o => o.Tag == ally);
                    if (i >= 0) return i;
                    return p.Cancelable ? -1 : 0;
                };
                g.PlayCard(chaosMagic);
                Check(g.Play.Contains(ally) && !g.Hand.Contains(chaosMagic),
                    "15003: 확인 창에서 수락하면 후보 플레이");
            }

            // 8a) 추진 부츠(16039) — HasTrait 비행 연결(형태·본문 무효)
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "rocket");
                g.Form = Form.Hero; g.Play.Clear();
                R14BPlay(g, "16039");
                Check(g.HasTrait(g.Identity, "Aerial") && g.GetTraits(g.Identity).Contains("Aerial"),
                    "16039: 히어로 형태에서 HasTrait 비행");
                g.Form = Form.AlterEgo;
                Check(!g.HasTrait(g.Identity, "Aerial"),
                    "16039: 일상 형태에서는 비행 없음");
                g.Form = Form.Hero;
                Card theft = g.NewCard("12026");
                theft.Zone = Zone.Play; theft.Threat = 2;
                g.SideSchemes.Add(theft);
                Check(!g.HasTrait(g.Identity, "Aerial"),
                    "16039: 본문 무효(기술 절도)면 비행 없음");
            }

            // 8b) 코스믹 플라이트(01017) — 같은 패턴
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "captain-marvel");
                g.Form = Form.Hero; g.Play.Clear();
                R14BPlay(g, "01017");
                Check(g.HasTrait(g.Identity, "Aerial"),
                    "01017: 히어로 형태에서 HasTrait 비행");
                g.Form = Form.AlterEgo;
                Check(!g.HasTrait(g.Identity, "Aerial"),
                    "01017: 일상 형태에서는 비행 없음");
            }

            // 8c) 2인 — 다른 플레이어 아이덴티티의 비행도 소유자 기준으로 판정
            {
                Game g = NewDuo(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man", "rocket");
                PlayerState p1 = g.Players[0], p2 = g.Players[1];
                p1.Form = Form.Hero; p2.Form = Form.Hero;
                PutPlayFor(g, p2, "16039");
                bool otherAerial;
                using (g.As(p1)) otherAerial = g.HasTrait(p2.Identity, "Aerial");
                Check(otherAerial, "16039: 다른 플레이어 아이덴티티도 소유자 기준 비행");
            }

            ui.Chooser = p => 0;
            ui.PayOverride = null;
        }
    }
}
