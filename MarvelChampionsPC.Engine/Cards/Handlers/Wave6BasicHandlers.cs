using System;
using System.Collections.Generic;
using System.Linq;

namespace MarvelChampionsPC.Engine.Cards.Handlers
{
    /// <summary>
    /// v3.9 — 뮤턴트 제네시스 베이직 카드.
    ///  32019 프로페서 X · 32020 엑스젯 · 32049 엑스맨션 · 32021/32050 그림자와 강철(팀업)
    /// </summary>
    public static class Wave6Basic
    {
        internal static bool IsTeamUp(string code) => code == "32021" || code == "32050";
    }

    /// <summary>32019 프로페서 X — 등장 뒤: 빌런 혼란 / 하수인 기절 / [[엑스맨]] 준비. 라운드 끝에 버린다.</summary>
    [CardHandler("32019", Trigger = CardTrigger.AllyEnter)]
    public sealed class ProfessorXEnterHandler : IAllyEnterHandler
    {
        public void OnEnterPlay(CardRuntime rt, Card ally)
        {
            // v3.15.17 — 공개 과정 반응 연기(G, RRG v1.8 p.38): 이 반응이 공개 과정 중에
            //   격발되면 공개 1~4단계가 끝날 때까지 대기한다. 공개 밖이면 바로 해결한다.
            Game g = rt.Game;
            if (g.TryDeferRevealResponse("프로페서 X", "동료가 들어온 뒤", () => { ResolveEnter(rt, ally); return true; }, forced: true)) return;
            ResolveEnter(rt, ally);
        }

        private void ResolveEnter(CardRuntime rt, Card ally)
        {
            Game g = rt.Game;
            if (g.IsTextBlanked(ally)) return;
            var p = new ChoicePrompt
            {
                Title = "프로페서 X",
                Message = "하나를 고르세요.",
                PreviewCode = "32019",
                Cancelable = false
            };
            p.Add("빌런을 혼란시킨다");
            p.Add("하수인 하나를 기절시킨다");
            p.Add("[[엑스맨]] 캐릭터 하나를 준비시킨다");
            int pick = rt.Choose(p);
            if (pick < 0 || pick > 2) pick = 0;   // 2026-12-26 — 강제 반응 취소 누수 가드(빌런 혼란)
            if (pick == 0)
            {
                if (g.Villain != null) rt.Game.AddStatus(g.Villain, Status.Confused, "혼란");
            }
            else if (pick == 1)
            {
                var minions = g.Minions.ToList();
                if (minions.Count > 0)
                {
                    Card m = minions.Count == 1 ? minions[0] : rt.PickCharacter("프로페서 X — 기절시킬 하수인", minions);
                    if (m != null) rt.Game.AddStatus(m, Status.Stunned, "기절");
                }
                else rt.Say("프로페서 X: 하수인이 없습니다.");
            }
            else
            {
                var chars = g.W6XMenCharacters();
                if (chars.Count > 0)
                {
                    Card c = chars.Count == 1 ? chars[0] : rt.PickCharacter("프로페서 X — 준비시킬 캐릭터", chars);
                    if (c != null) rt.TryReady(c, "프로페서 X");
                }
                else rt.Say("프로페서 X: [[엑스맨]] 캐릭터가 없습니다.");
            }
            // 라운드 끝 버림은 EndOfVillainPhase 가 처리한다(웨이브6 검수 A — 카운터 표시는 다른 효과와 충돌).
            rt.Refresh();
        }
    }

    /// <summary>32020 엑스젯 — 자원: 소진 → [[엑스맨]] 아이덴티티 플레이어를 위해 [wild] 1.</summary>
    [CardHandler("32020", Trigger = CardTrigger.Resource)]
    [CardHandler("36023", Trigger = CardTrigger.Resource)]   // v3.13 엑스젯(스톰 팩 재판)
    public sealed class XJetResourceHandler : IResourceHandler
    {
        public bool AddResourceOption(CardRuntime rt, Card card, Card playing, List<ResourceOption> opts)
        {
            Game g = rt.Game;
            if (g.IsTextBlanked(card) || card.Exhausted) return false;
            if (g.Identity == null || !g.HasTrait(g.Identity, "X-Men")) return false;
            opts.Add(new ResourceOption
            {
                Id = "w6xjet:" + card.Uid,
                Label = card.Name + " (만능 1)",
                Type = "wild",
                Value = 1,
                Card = card,
                Source = "w6xjet"
            });
            return true;
        }
    }

    /// <summary>32049 엑스맨션 — 일상 행동: 소진 → [[뮤턴트]]·[[엑스맨]] 캐릭터 피해 1 치료.</summary>
    [CardHandler("32049", Trigger = CardTrigger.Activate)]
    [CardHandler("36025", Trigger = CardTrigger.Activate)]   // v3.13 엑스맨션(스톰 팩 재판)
    public sealed class XMansionHandler : IActivateHandler
    {
        public void Activate(CardRuntime rt, Card card)
        {
            Game g = rt.Game;
            if (g.IsTextBlanked(card)) { rt.Say($"{card.Name}: 본문이 무효입니다."); return; }
            if (card.Exhausted)
            {
                rt.Say($"{Josa.Iga(card.Name)} 이미 소진되었습니다.");
                rt.Sound(SoundKind.Deny);
                return;
            }
            // 일상 형태가 [[뮤턴트]] 특성을 가진 플레이어라면 누구든 발동할 수 있다.
            bool allowed = g.Form == Form.AlterEgo && g.HasTrait(g.Identity, "Mutant");
            if (!allowed)
            {
                rt.Say($"{Josa.Eun(card.Name)} 일상 형태가 [[뮤턴트]] 특성을 가진 플레이어만 발동할 수 있습니다.");
                rt.Sound(SoundKind.Deny);
                return;
            }
            // 웨이브6 검수 A — 대상은 전 플레이어의 [[뮤턴트]]·[[엑스맨]] 캐릭터다.
            var chars = new List<Card>();
            foreach (PlayerState pl in g.PlayersInPlayerOrder())
            {
                if (pl.Defeated || pl.Identity == null) continue;
                using (g.As(pl))
                {
                    if (g.Identity.Damage > 0 &&
                        (g.HasTrait(g.Identity, "Mutant") || g.HasTrait(g.Identity, "X-Men") ||
                         (g.AlterDef != null && Game.TraitsContain(g.AlterDef.Traits ?? "", "Mutant"))))
                        chars.Add(g.Identity);
                    chars.AddRange(g.Play.Where(c => c.Def != null && c.Def.Kind == CardType.Ally && c.Damage > 0 &&
                        (g.HasTrait(c, "Mutant") || g.HasTrait(c, "X-Men"))).ToList());
                }
            }
            if (chars.Count == 0)
            {
                rt.Say($"{card.Name}: 치료할 피해가 있는 [[뮤턴트]]·[[엑스맨]] 캐릭터가 없습니다.");
                return;
            }
            Card target = chars.Count == 1 ? chars[0] : rt.PickCharacter("엑스맨션 — 치료할 캐릭터", chars);
            if (target == null) return;
            card.Exhausted = true;
            rt.Say($"엑스맨션: {target.Name}의 피해 1점을 치료합니다.");
            rt.Heal(target, 1);
            rt.Refresh();
        }
    }

    /// <summary>32021·32050 그림자와 강철 — 팀업(콜로서스와 섀도우캣). 두 영웅 중 하나여야 한다.</summary>
    [CardHandler("32021", Trigger = CardTrigger.PlayBlock)]
    [CardHandler("32050", Trigger = CardTrigger.PlayBlock)]
    public sealed class ShadowAndSteelBlockHandler : IPlayBlockHandler
    {
        public string BlockReason(CardRuntime rt, Card card)
        {
            Game g = rt.Game;
            if (g.IsColossus || g.IsShadowcat) return null;
            return "그림자와 강철: 팀업 — 콜로서스 또는 섀도우캣으로만 플레이할 수 있습니다.";
        }
    }
}
