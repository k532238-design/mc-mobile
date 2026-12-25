using System;
using System.Collections.Generic;
using System.Linq;

namespace MarvelChampionsPC.Engine.Cards.Handlers
{
    /// <summary>
    /// 코어 · Wave 1 **하수인 등장 · 부가 음모 등장 · 장착** 카드 핸들러.
    ///
    /// 기존 `Encounter.PutMinion` / `PutSideScheme` / `AttachEncounter` 의 `switch` · if 본문을
    /// **글자 그대로** 옮긴 것이다. 로그 문구·호출 순서·연출은 한 글자도 바꾸지 않는다
    /// (조우 골든 715/715 — 하수인 enter·부가 음모 enter·장착 attach 변형으로 확인).
    /// </summary>
    public static class CoreEncounterEnterHandlers
    {
    }

    // ══════════════════════════════════════════════ 하수인 등장

    /// <summary>01103 — 쇼커 — 히어로 형태면 피해 1.</summary>
    [CardHandler("01103", Trigger = CardTrigger.MinionEnter)]
    public sealed class CoreMinionEnter_01103 : IMinionEnterHandler
    {
        public void OnMinionEnter(CardRuntime rt, Card minion)
        {
            if (!rt.IsRevealed) return;   // v3.15.8 — When Revealed 전용: 찾아서 놓기(put into play)에는 발동하지 않는다
            Game g = rt.Game;
            if (g.PlayerCount > 1)
            {
                // v2.0 Phase 2 — "각 히어로에게 피해 1"은 플레이어 루프
                g.Say("쇼커 공개: 각 히어로에게 피해 1");
                foreach (PlayerState q in g.PlayersInPlayerOrder())
                {
                    if (g.GameEnded) break;
                    if (q.Defeated) continue;
                    using (g.As(q)) { if (g.Form == Form.Hero) g.HitIdentity(1, "쇼커"); }
                }
            }
            else if (g.Form == Form.Hero)
            {
                g.Say("쇼커 공개: 각 히어로에게 피해 1");
                g.HitIdentity(1, "쇼커");
            }
        }
    }

    /// <summary>01110 — 하이드라 폭파병 — 피해 2 또는 메인 음모에 위협 1.</summary>
    [CardHandler("01110", Trigger = CardTrigger.MinionEnter)]
    public sealed class CoreMinionEnter_01110 : IMinionEnterHandler
    {
        public void OnMinionEnter(CardRuntime rt, Card minion)
        {
            if (!rt.IsRevealed) return;   // v3.15.8 — When Revealed 전용: 찾아서 놓기(put into play)에는 발동하지 않는다
            Game g = rt.Game;
            ChoicePrompt p = new ChoicePrompt
            {
                Title = "하이드라 폭파병",
                Message = "피해 2점을 받거나, 메인 음모에 위협 1을 놓습니다.",
                PreviewCode = "01110",
                Cancelable = false      // v1.8.6 — 반드시 하나를 골라야 한다(넘어간다 없음)
            };
            p.Add("피해 2점을 받는다");
            p.Add("메인 음모에 위협 1");
            if (g.Choose(p) == 0) g.HitIdentity(2, "하이드라 폭파병");
            else g.PlaceThreat(g.MainScheme, 1, "하이드라 폭파병");
        }
    }

    /// <summary>01167 — 벌처 — 공격은 필드에 다 그려진 뒤 ResolveQuickstrike 가 한다(등장 효과 없음).</summary>
    [CardHandler("01167", Trigger = CardTrigger.MinionEnter)]
    public sealed class CoreMinionEnter_01167 : IMinionEnterHandler
    {
        public void OnMinionEnter(CardRuntime rt, Card minion)
        {
            // v1.8.7 — 공격은 필드에 다 그려진 뒤(맨 아래 ResolveQuickstrike)에 나간다.
        }
    }

    /// <summary>01121 — 무기 상인 — 쇄도는 인쇄 키워드(c.Def.Surge)로 조우 공개 때 한 번만 처리한다.</summary>
    [CardHandler("01121", Trigger = CardTrigger.MinionEnter)]
    public sealed class CoreMinionEnter_01121 : IMinionEnterHandler
    {
        public void OnMinionEnter(CardRuntime rt, Card minion)
        {
            // v3.13 — 여기서 Surge 를 부르면 (1) 셋업·부스트로 '놓을 때'도 쇄도가 터지고
            //  (2) 조우 공개 때 c.Def.Surge 와 겹쳐 2번 쇄도한다. 등장 효과는 없다.
        }
    }

    // ══════════════════════════════════════════════ 부가 음모 등장

    /// <summary>01166 — 고속도로 강도 — 손패 1장을 뒷면으로 이 음모에 놓는다.</summary>
    [CardHandler("01166", Trigger = CardTrigger.SideSchemeEnter)]
    public sealed class CoreSideSchemeEnter_01166 : ISideSchemeEnterHandler
    {
        public void OnSideSchemeEnter(CardRuntime rt, Card scheme)
        {
            if (!rt.IsRevealed) return;   // v3.15.8 — When Revealed 전용: 찾아서 놓기(put into play)에는 발동하지 않는다
            Game g = rt.Game;
            if (g.Hand.Count > 0)
            {
                Card lost = g.Hand[g.Rng.Next(g.Hand.Count)];
                g.Hand.Remove(lost);
                lost.Zone = Zone.SetAside;
                lost.FaceDown = true;   // 봇 검수(2026-12-15) — 뒷면으로 놓는 카드
                lost.Host = scheme;
                lost.Owner = g.Active;   // 격파될 때 주인의 손으로 돌아간다
                scheme.Attachments.Add(lost);
                g.Say($"고속도로 강도: {Josa.Eul(lost.Name)} 뒷면으로 이 음모에 놓습니다.");
                g.Ui.Notify("고속도로 강도", $"손패에서 {Josa.QEul(lost.Name)} 뒷면으로 이 음모에 놓았습니다.\n음모를 격파하면 손으로 돌려받습니다.", lost.Def.Code);
            }
        }
    }

    /// <summary>01127 — "불멸의" 클로 — 클로의 최대 체력 +10.</summary>
    [CardHandler("01127", Trigger = CardTrigger.SideSchemeEnter)]
    public sealed class CoreSideSchemeEnter_01127 : ISideSchemeEnterHandler
    {
        public void OnSideSchemeEnter(CardRuntime rt, Card scheme)
        {
            Game g = rt.Game;
            if (g.Villain != null)
            {
                g.Villain.MaxHp += 10;
                g.Say($"\"불멸의\" 클로: 클로의 최대 체력 +10 → {g.Villain.MaxHp}");
            }
        }
    }

    /// <summary>01128 — 악의 지배자들 — 악의 지배자들 하수인을 소환한다.</summary>
    [CardHandler("01128", Trigger = CardTrigger.SideSchemeEnter)]
    public sealed class CoreSideSchemeEnter_01128 : ISideSchemeEnterHandler
    {
        public void OnSideSchemeEnter(CardRuntime rt, Card scheme)
        {
            if (!rt.IsRevealed) return;   // v3.15.8 — When Revealed 전용: 찾아서 놓기(put into play)에는 발동하지 않는다
            Game g = rt.Game;
            Card found = null;
            int guard = 0;
            while (guard++ < 40 && g.EncounterDeck.Count > 0)
            {
                Card d = g.TopEncounter();
                if (d == null) break;
                if (d.Def.Kind == CardType.Minion && Game.TraitsContain(d.Def.Traits, "Masters of Evil"))   // v3.15.5 영문 표준 특성
                {
                    found = d;
                    break;
                }
                g.ToEncounterDiscard(d);
            }
            // 코어 재검사 — 원문은 탐색(search)이 아니라 "Discard cards from the encounter deck
            // until a [[Masters of Evil]] minion is discarded"다. 그래서 버린 더미에서 찾지 않고,
            // 남은 조우 덱을 섞지도 않으며, 덱이 비면 그 자리에서 끝난다(RRG Encounter Deck).
            // (전에는 못 찾으면 버린 더미에서 코드 순서로 꺼내고, 찾든 못 찾든 덱을 섞었다.)
            if (found != null) g.PutMinionForFirstPlayer(found, false);   // 구간3 — put into play, 공개 아님
            else
            {
                g.Say("악의 지배자들: 조우 덱에서 [[악의 지배자들]] 하수인을 찾지 못했습니다.");
                g.ResetEncounterDeckIfEmpty();
            }
        }
    }

    /// <summary>01148 — 드론 공장 — 드론 1명 + 드론 수만큼 위협.</summary>
    [CardHandler("01148", Trigger = CardTrigger.SideSchemeEnter)]
    public sealed class CoreSideSchemeEnter_01148 : ISideSchemeEnterHandler
    {
        public void OnSideSchemeEnter(CardRuntime rt, Card scheme)
        {
            if (!rt.IsRevealed) return;   // v3.15.8 — When Revealed 전용: 찾아서 놓기(put into play)에는 발동하지 않는다
            Game g = rt.Game;
            g.PutDroneIntoPlay("드론 공장");
            // 원문 "for each [[Drone]] minion in play" — 고급 울트론 드론(01143)도 센다.
            int drones = g.DroneCountInPlay();
            g.Say($"드론 공장: 드론 {drones}명 → 위협 +{drones}");
            // 코어 검수 B — 직접 더하면 위협 방지 난입 창(이의 있습니다·큰 힘에는 큰 책임이)이
            // 열리지 않는다. PlaceThreat 경유(0이면 무동작).
            g.PlaceThreat(scheme, drones, "드론 공장");
        }
    }

    /// <summary>01150 — 울트론의 명령 — 덱 맨 위 2장을 드론으로.</summary>
    [CardHandler("01150", Trigger = CardTrigger.SideSchemeEnter)]
    public sealed class CoreSideSchemeEnter_01150 : ISideSchemeEnterHandler
    {
        public void OnSideSchemeEnter(CardRuntime rt, Card scheme)
        {
            if (!rt.IsRevealed) return;   // v3.15.8 — When Revealed 전용: 찾아서 놓기(put into play)에는 발동하지 않는다
            Game g = rt.Game;
            g.PutDroneIntoPlay("울트론의 명령");
            g.PutDroneIntoPlay("울트론의 명령");
        }
    }

    /// <summary>01151 — 습격 — 이 음모에 위협 2 또는 히어로 피해 3.</summary>
    [CardHandler("01151", Trigger = CardTrigger.SideSchemeEnter)]
    public sealed class CoreSideSchemeEnter_01151 : ISideSchemeEnterHandler
    {
        public void OnSideSchemeEnter(CardRuntime rt, Card scheme)
        {
            if (!rt.IsRevealed) return;   // v3.15.8 — When Revealed 전용: 찾아서 놓기(put into play)에는 발동하지 않는다
            Game g = rt.Game;
            var p = new ChoicePrompt
            {
                Title = scheme.Name,
                Message = "이 음모에 위협 2를 놓거나, 당신의 히어로에게 피해 3점을 받습니다.",
                PreviewCode = scheme.Def.Code,
                Cancelable = false      // v1.8.5 — 반드시 하나를 골라야 한다('넘어간다' 없음)
            };
            // 코어 재검사 — "deal 3 damage to their hero": 일상 형태에서는 히어로 피해
            // 선택지를 고를 수 없다(RRG Form).
            bool heroForm = g.Form == Form.Hero;
            p.Add("이 음모에 위협 2를 놓는다");
            p.Add("히어로가 피해 3점을 받는다", null, heroForm ? null : "일상 형태에서는 고를 수 없습니다", heroForm);
            int pick = g.Choose(p);
            if (heroForm && pick == 1) g.HitIdentity(3, "습격");
            // 코어 검수 B — 위협 방지 난입 창이 열리도록 PlaceThreat 경유.
            else { g.Say("습격: 위협 2 추가"); g.PlaceThreat(scheme, 2, "습격"); }
        }
    }

    /// <summary>01180 — 하이드라 군단 — 마담 하이드라를 소환하고 하이드라 적 수 ×2 만큼 위협.</summary>
    [CardHandler("01180", Trigger = CardTrigger.SideSchemeEnter)]
    public sealed class CoreSideSchemeEnter_01180 : ISideSchemeEnterHandler
    {
        public void OnSideSchemeEnter(CardRuntime rt, Card scheme)
        {
            if (!rt.IsRevealed) return;   // v3.15.8 — When Revealed 전용: 찾아서 놓기(put into play)에는 발동하지 않는다
            Game g = rt.Game;
            if (!g.Minions.Any(m => m.Def.Code == "01181"))
            {
                Card mh = g.TakeFromEncounter("01181");
                g.Shuffle(g.EncounterDeck);   // v3.15.18 — 01180 탐색(RRG p.39)
                // 원문은 조우 덱·버린 더미 탐색이다. 거기 없으면(게임에서 제거됨 등) 새로 만들지 않는다.
                if (mh != null)
                {
                    mh.Zone = Zone.Play;
                    g.PutMinion(mh, false);   // v3.15.8 — '찾아서 놓기'(put into play): 공개 효과 없음
                }
                else g.Say("하이드라 군단: 마담 하이드라를 찾지 못했습니다.");
            }
            int hydra = g.Minions.Count(m => (m.Def.Traits ?? "").Contains("Hydra")) + (g.Villain != null && (g.Villain.Def.Traits ?? "").Contains("Hydra") ? 1 : 0);
            g.Say($"하이드라 군단: 하이드라 적 {hydra}명 → 위협 +{2 * hydra}");
            // 코어 검수 B — 위협 방지 난입 창이 열리도록 PlaceThreat 경유(0이면 무동작).
            g.PlaceThreat(scheme, 2 * hydra, "하이드라 군단");
        }
    }

    /// <summary>01183 — 둠스데이 체어 — M.O.D.O.K. 소환.</summary>
    [CardHandler("01183", Trigger = CardTrigger.SideSchemeEnter)]
    public sealed class CoreSideSchemeEnter_01183 : ISideSchemeEnterHandler
    {
        public void OnSideSchemeEnter(CardRuntime rt, Card scheme)
        {
            if (!rt.IsRevealed) return;   // v3.15.8 — When Revealed 전용: 찾아서 놓기(put into play)에는 발동하지 않는다
            Game g = rt.Game;
            if (!g.Minions.Any(m => m.Def.Code == "01184"))
            {
                Card modok = g.TakeFromEncounter("01184");
                g.Shuffle(g.EncounterDeck);   // v3.15.18 — 01183 탐색(RRG p.39)
                // 원문은 조우 덱·버린 더미 탐색이다. 거기 없으면 새로 만들지 않는다.
                if (modok != null)
                {
                    modok.Zone = Zone.Play;
                    g.PutMinion(modok, false);   // v3.15.8 — put into play
                }
                else g.Say("둠스데이 체어: M.O.D.O.K.를 찾지 못했습니다.");
            }
        }
    }

    // ══════════════════════════════════════════════ 장착

    /// <summary>01142 — 강화 드론 — 울트론 드론 환경 카드에 붙는다(없으면 기본 경로).</summary>
    [CardHandler("01142", Trigger = CardTrigger.Attach)]
    public sealed class CoreAttach_01142 : IAttachHandler
    {
        public bool Attach(CardRuntime rt, Card attachment)
        {
            Game g = rt.Game;
            Card env = g.UltronDronesEnv;
            // 구간3 재검수 — 환경이 없으면 버리고 끝낸다. false를 돌려주면 기본 경로가
            // 버린 더미의 같은 카드를 빌런에게 장착해 두 구역에 중복된다.
            if (env == null) { g.ToEncounterDiscard(attachment); return true; }
            attachment.Host = env;
            env.Attachments.Add(attachment);
            g.Say($"{Josa.Eul(attachment.Name)} {env.Name} 환경 카드에 장착합니다. (드론 +1/+1)");
            g.Ui.Animate(AnimKind.Attach, env.Uid, attachment.Def.Code);
            g.RefreshDroneStats();
            return true;
        }
    }

    /// <summary>01163 유전자 강화 · 01185 생체 역학 개조 — 인쇄 체력이 가장 높은 하수인에게 붙는다.</summary>
    [CardHandler("01163", Trigger = CardTrigger.Attach)]
    [CardHandler("01185", Trigger = CardTrigger.Attach)]
    public sealed class CoreAttach_ToughestMinion : IAttachHandler
    {
        public bool Attach(CardRuntime rt, Card attachment)
        {
            Game g = rt.Game;
            var candidates = g.Minions.Where(m => attachment.Def.Code != "01185" || !m.Attachments.Any(a => a.Def.Code == "01185"))
                                      .OrderByDescending(m => m.Def.Hp).ToList();
            // 코어 재검사 — 인쇄 체력이 가장 높은 하수인이 여럿이면 플레이어가 고른다
            // (전에는 목록 순서 첫 번째로 자동 결정됐다). 강제 장착이라 취소로 우회할 수 없다.
            Card target = candidates.FirstOrDefault();
            if (target != null)
            {
                var tied = candidates.Where(m => m.Def.Hp == target.Def.Hp).ToList();
                if (tied.Count > 1)
                    target = g.PickCharacter($"{attachment.Name} — 장착할 하수인", tied, true) ?? tied[0];
            }
            if (target == null)
            {
                g.ToEncounterDiscard(attachment);
                // v3.15.5 — 01185 생체 역학 개조는 인쇄에 "Surge." 만 있고 '하수인이 없으면 쇄도'는 없다
                //   (데이터 surge:true 가 이미 한 번 처리). 예전에는 여기서 한 번 더 불려 쇄도가 2회 발동했다.
                if (attachment.Def.Code == "01185")
                    g.Say($"{attachment.Name}: 장착할 하수인이 없어 카드를 버립니다.");
                else
                    g.Surge(attachment.Name);
                return true;
            }
            attachment.Host = target;
            target.Attachments.Add(attachment);
            if (attachment.Def.Code == "01163")
            {
                target.MaxHp += 3;
            }
            g.Say($"{Josa.Eul(attachment.Name)} {target.Name}에게 장착합니다." + (attachment.Def.Code == "01163" ? " (체력 +3)" : ""));
            g.Ui.Animate(AnimKind.Attach, target.Uid, attachment.Def.Code);
            return true;
        }
    }
}
