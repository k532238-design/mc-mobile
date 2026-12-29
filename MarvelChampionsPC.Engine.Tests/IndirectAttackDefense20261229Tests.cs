using System;
using System.Collections.Generic;
using System.Linq;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>
    /// 2026-12-29 — 스타샤크(16137) 등 간접 피해 하수인 공격이 방어 선언을 건너뛰던 버그 수정.
    ///
    /// RRG Indirect Damage — "If an enemy's attack deals indirect damage, the indirect damage is
    /// dealt during step four of the enemy activation (after players have the opportunity to defend
    /// against the attack)." / "Only the defending character, or the attacked player's identity if
    /// the attack was undefended, is considered to have been attacked."
    ///
    /// → 일반 하수인 공격과 똑같이 방어 선언(영웅 기본 방어·동료 방어·방어 이벤트) → 부스트 공개 →
    ///   피해 계산(영웅 기본 방어면 방어자 DEF만큼 감소) → 남은 피해만 간접 피해로 배정.
    ///   무방어일 때만 24065 레커가 공격 +2.
    /// </summary>
    public static partial class Program
    {
        // 방어 선택(태그)·간접 배정 대상만 고르고 나머지는 넘어가는 선택기.
        private static Func<ChoicePrompt, int> IADChooser(string defenseTag, Card assignTo, Card defenderCard = null)
        {
            return p =>
            {
                if (p.Mode == ChoiceMode.Defense)
                {
                    int i = p.Options.FindIndex(o => (o.Tag as string) == defenseTag && o.Enabled);
                    if (i >= 0)
                    {
                        if (defenseTag == "ally" && defenderCard != null) p.PickedCard = defenderCard;
                        return i;
                    }
                }
                if (p.Mode == ChoiceMode.TargetCharacter && assignTo != null)
                {
                    int i = p.Options.FindIndex(o => ReferenceEquals(o.Tag, assignTo));
                    if (i >= 0) return i;
                }
                int skip = p.Options.FindIndex(o => o.Label == "넘어간다");
                if (skip >= 0) return skip;
                return p.Cancelable ? -1 : 0;
            };
        }

        private static Game IADGame(StubUi ui, string hero, int seed)
        {
            Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", hero, seed);
            g.Form = Form.Hero;
            g.Play.Clear(); g.Minions.Clear(); g.Hand.Clear();
            g.Identity.Exhausted = false;
            g.Identity.Damage = 0;
            g.Identity.Status = 0;
            return g;
        }

        private static Card IADMinion(Game g, string code)
        {
            Card m = g.NewCard(code);
            m.Zone = Zone.Play;
            m.MaxHp = m.Def.Hp;
            m.EngagedWith = g.Active;
            g.Minions.Add(m);
            return m;
        }

        private static void IndirectAttackDefense20261229(StubUi ui)
        {
            Section("2026-12-29 — 간접 피해 하수인 공격의 방어 선언 (스타샤크 16137)");
            ui.MultiChooser = null; ui.PayOverride = null; ui.OptionalDiscardChooser = null;

            // ── 1) 영웅 방어 (DEF 2, 공격 3) → 남은 간접 피해 1점만 배정, 방어 성립
            {
                Game g = IADGame(ui, "captain-america", 62901);   // 캡틴 아메리카 DEF 2
                Card shark = IADMinion(g, "16137");               // 스타샤크 ATK 3 · 간접 피해
                ui.Prompts.Clear();
                ui.Chooser = IADChooser("hero", g.Identity);
                g.MinionAttack(shark);
                var defense = ui.Prompts.FirstOrDefault(p => p.Mode == ChoiceMode.Defense);
                Check(defense != null, "1) 영웅 방어: 방어 선택 창이 열린다");
                var assign = ui.Prompts.FirstOrDefault(p => p.Mode == ChoiceMode.TargetCharacter);
                Check(assign != null && assign.Message.Contains("남은 피해 1점"),
                    "1) 영웅 방어: 남은 간접 피해 1점만 배정 창", assign == null ? "없음" : assign.Message);
                Check(g.Identity.Damage == 1, "1) 영웅 방어: 간접 피해 1점만 들어온다 (3-2)", "damage=" + g.Identity.Damage);
                Check(!g.LastAttackUndefended, "1) 영웅 방어: LastAttackUndefended == false");
                Check(g.Identity.Exhausted, "1) 영웅 방어: 기본 방어로 소진");
            }

            // ── 2) 영웅 방어 (DEF 3 ≥ 공격 3) → 남은 간접 피해 0점, 배정 창 없음
            {
                Game g = IADGame(ui, "spider-man", 62902);         // 스파이더맨 DEF 3
                Card shark = IADMinion(g, "16137");               // 스타샤크 ATK 3
                ui.Prompts.Clear();
                ui.Chooser = IADChooser("hero", g.Identity);
                g.MinionAttack(shark);
                Check(ui.Prompts.Any(p => p.Mode == ChoiceMode.Defense), "2) 영웅 방어: 방어 선택 창이 열린다");
                Check(!ui.Prompts.Any(p => p.Mode == ChoiceMode.TargetCharacter),
                    "2) 영웅 방어: 남은 피해 0 — 피해 배정 창이 열리지 않는다");
                Check(g.Identity.Damage == 0, "2) 영웅 방어: 피해 0 (3-3)", "damage=" + g.Identity.Damage);
                Check(!g.LastAttackUndefended, "2) 영웅 방어: LastAttackUndefended == false");
                Check(g.Identity.Exhausted, "2) 영웅 방어: 기본 방어로 소진");
            }

            // ── 3) 무방어 → 전체 공격력 3점이 간접 피해로 배정, LastAttackUndefended == true
            {
                Game g = IADGame(ui, "captain-america", 62903);
                Card shark = IADMinion(g, "16137");
                ui.Prompts.Clear();
                ui.Chooser = IADChooser("none", g.Identity);
                g.MinionAttack(shark);
                Check(ui.Prompts.Any(p => p.Mode == ChoiceMode.Defense), "3) 무방어: 방어 선택 창이 열린다");
                var assigns = ui.Prompts.Where(p => p.Mode == ChoiceMode.TargetCharacter).ToList();
                Check(assigns.Count == 3 && assigns[0].Message.Contains("남은 피해 3점"),
                    "3) 무방어: 전체 공격력 3점이 간접 피해로 배정",
                    assigns.Count == 0 ? "배정 창 없음" : assigns.Count + " / " + assigns[0].Message);
                Check(g.Identity.Damage == 3, "3) 무방어: 간접 피해 3점", "damage=" + g.Identity.Damage);
                Check(g.LastAttackUndefended, "3) 무방어: LastAttackUndefended == true");
                Check(!g.Identity.Exhausted, "3) 무방어: 히어로 소진 없음");
            }

            // ── 4) 동료 방어 → 동료는 소진, 동료에는 DEF가 없으므로 남은 간접 피해 3점을
            //      간접 피해 규칙대로 아군 캐릭터들에게 나눠 배정(동료에게 자동으로 들어가지 않는다)
            {
                Game g = IADGame(ui, "captain-america", 62904);
                Card ally = g.NewCard("01083");                    // 모킹버드 동료 HP 3
                ally.Zone = Zone.Play; ally.Owner = g.Active; ally.MaxHp = ally.Def.Hp;
                g.Play.Add(ally);
                Card shark = IADMinion(g, "16137");
                ui.Prompts.Clear();
                ui.Chooser = IADChooser("ally", g.Identity, ally);
                g.MinionAttack(shark);
                var assign = ui.Prompts.FirstOrDefault(p => p.Mode == ChoiceMode.TargetCharacter);
                Check(assign != null && assign.Message.Contains("남은 피해 3점"),
                    "4) 동료 방어: 남은 간접 피해 3점 배정 창", assign == null ? "없음" : assign.Message);
                Check(g.Identity.Damage == 3 && ally.Damage == 0,
                    "4) 동료 방어: 간접 피해 3점은 고른 캐릭터(아이덴티티)에 배정, 동료 피해 0",
                    $"hero={g.Identity.Damage} ally={ally.Damage}");
                Check(ally.Exhausted, "4) 동료 방어: 방어 동료 소진");
                Check(!g.LastAttackUndefended, "4) 동료 방어: LastAttackUndefended == false");
            }

            // ── 5) 24065 레커 + 24037 화염방사기(간접 피해) — 방어 시 +2 없음, 무방어 시 +2
            {
                Game g = IADGame(ui, "captain-america", 62905);   // DEF 2
                Card wrecker = IADMinion(g, "24065");             // 레커 ATK 2 · 악당(부스트 1장)
                Card flame = g.NewCard("24037");
                flame.Zone = Zone.Play; flame.Host = wrecker;
                wrecker.Attachments.Add(flame);
                g.EncounterDeck.Clear();
                g.EncounterDeck.Add(g.NewCard("01186"));          // 부스트 아이콘 0
                ui.Prompts.Clear();
                ui.Chooser = IADChooser("hero", g.Identity);
                g.MinionAttack(wrecker);
                Check(ui.Prompts.Any(p => p.Mode == ChoiceMode.Defense), "5) 레커(간접): 방어 선택 창이 열린다");
                var assign5 = ui.Prompts.FirstOrDefault(p => p.Mode == ChoiceMode.TargetCharacter);
                Check(assign5 != null && assign5.Message.Contains("남은 피해 3점"),
                    "5) 레커(간접): 영웅 방어로 남은 간접 피해 3점만 배정 (2+3 화염방사기-2, +2 없음)",
                    assign5 == null ? "없음" : assign5.Message);
                Check(g.Identity.Damage == 3 && !g.LastAttackUndefended,
                    "5) 레커(간접): 방어 시 +2 없이 5-2=3",
                    $"damage={g.Identity.Damage} undef={g.LastAttackUndefended}");
            }
            {
                Game g = IADGame(ui, "captain-america", 62906);
                Card wrecker = IADMinion(g, "24065");
                Card flame = g.NewCard("24037");
                flame.Zone = Zone.Play; flame.Host = wrecker;
                wrecker.Attachments.Add(flame);
                g.EncounterDeck.Clear();
                g.EncounterDeck.Add(g.NewCard("01186"));
                ui.Prompts.Clear();
                ui.Chooser = IADChooser("none", g.Identity);
                g.MinionAttack(wrecker);
                var assign = ui.Prompts.FirstOrDefault(p => p.Mode == ChoiceMode.TargetCharacter);
                Check(assign != null && assign.Message.Contains("남은 피해 7점"),
                    "5) 레커(간접) 무방어: 2+3+2 = 간접 피해 7점 배정", assign == null ? "없음" : assign.Message);
                Check(g.Identity.Damage == 7 && g.LastAttackUndefended,
                    "5) 레커(간접) 무방어: 간접 피해 7점 · LastAttackUndefended true",
                    $"damage={g.Identity.Damage} undef={g.LastAttackUndefended}");
            }

            // ── 6) 16137 부스트 효과(공격이 아니라 부스트 ★)는 그대로 — 각 캐릭터에게 피해 1
            {
                Game g = IADGame(ui, "captain-america", 62907);
                Card ally = g.NewCard("01083");                    // 모킹버드 동료 HP 3
                ally.Zone = Zone.Play; ally.Owner = g.Active; ally.MaxHp = ally.Def.Hp;
                g.Play.Add(ally);
                Card boost = g.NewCard("16137");
                boost.Zone = Zone.EncounterDeck;
                g.EncounterDeck.Insert(0, boost);
                g.DrawBoostCards(1, "부스트 확인", BoostKind.Attack, 0);
                int idDmg = g.Identity.Damage;
                g.ResolveBoostEffects(false);
                Check(g.Identity.Damage == idDmg + 1 && ally.Damage == 1,
                    "6) 스타샤크 부스트 ★: 당신이 조종하는 각 캐릭터에게 피해 1 (기존 그대로)",
                    $"hero+={g.Identity.Damage - idDmg} ally={ally.Damage}");
            }
        }
    }
}
