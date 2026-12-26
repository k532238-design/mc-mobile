using System;
using System.Linq;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>
    /// 결정 2건(2026-12-25).
    /// 1. 부스트 금지 시 기존 뒷면 부스트 공개 — 금지는 새로 주는 단계만 막고,
    ///    이미 주어진 뒷면 부스트는 이번 활성화의 뒤집기 단계에서 공개된다
    ///    (RRG v1.8 공격 해결 1단계 Give boost card / 3단계 Flip boost cards,
    ///    Boost 항목의 활성화 밖 부스트). 빌런 위에 미리 쌓인 뒷면 부스트가
    ///    있는 상태에서 부스트 금지 활성화가 일어나는 경우를 경로별로 고정한다.
    /// 2. 사이오닉 방패(37034)와 다른 "대신" 효과의 순서 — 겹치면 플레이어가
    ///    먼저 해결할 것을 고른다(RRG 동시 해결·대체 효과). 하나만 있으면
    ///    종전처럼 바로 해결하고, StubUi 기본값(첫 선택지)은 종전 고정 순서와 같다.
    /// </summary>
    public static partial class Program
    {
        private static Card D2Minion(Game g, string code, int damage = 0)
        {
            Card m = g.NewCard(code);
            m.Zone = Zone.Play;
            m.MaxHp = m.Def.Hp;
            m.Damage = damage;
            m.EngagedWith = g.Active;
            g.Minions.Add(m);
            return m;
        }

        private static Card D2Attach(Game g, Card host, string code)
        {
            Card a = g.NewCard(code);
            a.Zone = Zone.Play;
            a.Host = host;
            host.Attachments.Add(a);
            return a;
        }

        /// <summary>적 위에 뒷면 부스트 1장(01122, 부스트 아이콘 1·★ 없음)을 쌓는다.</summary>
        private static Card D2FacedownBoost(Game g, Card enemy)
        {
            Card b = g.NewCard("01122");
            b.Zone = Zone.SetAside;
            b.FaceDown = true;
            b.Host = enemy;
            enemy.FacedownBoosts.Add(b);
            return b;
        }

        private static Game D2Rhino(StubUi ui, bool hero)
        {
            Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man", 61225);
            g.Form = hero ? Form.Hero : Form.AlterEgo;
            g.RecalcIdentity();
            g.Hand.Clear();
            g.Play.Clear();
            g.Minions.Clear();
            g.Identity.Damage = 0;
            g.Threat = 0;
            ui.Prompts.Clear();
            // 방어하지 않고, 순서 창에서는 첫 선택지(종전 고정 순서), 나머지는 취소.
            ui.Chooser = p => p.Title == "방어 선택" ? p.IndexOfTag("none")
                : p.Title == "격파 대신 효과 순서" ? 0 : -1;
            return g;
        }

        private static int D2OrderPrompts(StubUi ui) =>
            ui.Prompts.Count(p => p.Title == "격파 대신 효과 순서");

        private static void Decisions2_20261225(StubUi ui)
        {
            Section("결정 2건 — 부스트 금지와 뒷면 부스트 / 대신 효과 순서 (2026-12-25)");
            ui.MultiChooser = null; ui.PayOverride = null;

            // ══════════ 결정1 — 부스트 금지 활성화에서도 뒷면 부스트는 공개된다

            // 1-1. 카드 효과 공격 금지(Wave2SkipBoostForAttack) + 빌런 위 뒷면 부스트
            {
                Game g = D2Rhino(ui, hero: true);
                Card facedown = D2FacedownBoost(g, g.Villain);
                int deck = g.EncounterDeck.Count;
                g.Wave2SkipBoostForAttack = true;
                g.VillainAttacks("결정1 테스트");
                Check(g.Identity.Damage == 3,
                    "결정1 공격 금지 — 새 부스트 없이 뒷면 아이콘 1만 더해 피해 3 (공격 2+1)",
                    g.Identity.Damage.ToString());
                Check(g.Villain.FacedownBoosts.Count == 0 && g.EncounterDiscard.Contains(facedown),
                    "결정1 공격 금지 — 뒷면 부스트가 공개돼 버린 더미로 감");
                Check(g.EncounterDeck.Count == deck,
                    "결정1 공격 금지 — 조우 덱에서 새 부스트를 주지 않음",
                    deck + "→" + g.EncounterDeck.Count);
            }

            // 1-2. 카드 효과 암약 금지(SkipBoostForScheme) + 뒷면 부스트
            {
                Game g = D2Rhino(ui, hero: false);
                Card facedown = D2FacedownBoost(g, g.Villain);
                int deck = g.EncounterDeck.Count;
                g.SkipBoostForScheme = true;
                g.VillainScheming("결정1 테스트");
                Check(g.Threat == 2,
                    "결정1 암약 금지 — 뒷면 아이콘 1만 더해 위협 2 (암약 1+1)",
                    g.Threat.ToString());
                Check(g.Villain.FacedownBoosts.Count == 0 && g.EncounterDiscard.Contains(facedown)
                      && g.EncounterDeck.Count == deck,
                    "결정1 암약 금지 — 뒷면 공개·새 부스트 없음");
            }

            // 1-3. 빌런 페이즈 암약 금지(W84SkipVillainSchemeBoost) + 뒷면 부스트
            {
                Game g = D2Rhino(ui, hero: false);
                D2FacedownBoost(g, g.Villain);
                int deck = g.EncounterDeck.Count;
                g.W84SkipVillainSchemeBoost = true;
                g.VillainActivation();
                Check(g.Threat == 2 && g.Villain.FacedownBoosts.Count == 0
                      && g.EncounterDeck.Count == deck,
                    "결정1 빌런 페이즈 암약 금지 — 뒷면 공개로 위협 2·새 부스트 없음",
                    "위협 " + g.Threat);
            }

            // 1-4. 빌런 페이즈 공격 금지(W83SkipBoostNextActivation) + 뒷면 부스트
            {
                Game g = D2Rhino(ui, hero: true);
                D2FacedownBoost(g, g.Villain);
                int deck = g.EncounterDeck.Count;
                g.W83SkipBoostNextActivation = true;
                g.VillainActivation();
                g.W83SkipBoostNextActivation = false;
                Check(g.Identity.Damage == 3 && g.Villain.FacedownBoosts.Count == 0
                      && g.EncounterDeck.Count == deck,
                    "결정1 빌런 페이즈 공격 금지 — 뒷면 공개로 피해 3·새 부스트 없음",
                    "피해 " + g.Identity.Damage);
            }

            // 1-5. 하수인 부스트 금지(W84SkipMinionBoost) — 공격·암약 모두 뒷면 공개
            {
                Game g = D2Rhino(ui, hero: true);
                Card m = D2Minion(g, "01182");   // 하이드라 병사 공격 2·암약 1
                Card facedown = D2FacedownBoost(g, m);
                int deck = g.EncounterDeck.Count;
                g.W84SkipMinionBoost = m;
                g.MinionActivation(m);
                Check(g.Identity.Damage == 3 && m.FacedownBoosts.Count == 0
                      && g.EncounterDiscard.Contains(facedown) && g.EncounterDeck.Count == deck,
                    "결정1 하수인 공격 금지 — 뒷면 공개로 피해 3·새 부스트 없음",
                    "피해 " + g.Identity.Damage);

                Game g2 = D2Rhino(ui, hero: false);
                Card m2 = D2Minion(g2, "01182");
                D2FacedownBoost(g2, m2);
                int deck2 = g2.EncounterDeck.Count;
                g2.W84SkipMinionBoost = m2;
                g2.MinionActivation(m2);
                Check(g2.Threat == 2 && m2.FacedownBoosts.Count == 0
                      && g2.EncounterDeck.Count == deck2,
                    "결정1 하수인 암약 금지 — 뒷면 공개로 위협 2·새 부스트 없음",
                    "위협 " + g2.Threat);
            }

            // 1-6. 리더 동료 대상 공격 금지(W102LeaderAttacksCharacter skipBoost)
            //      — 종전에는 지연 공개 등록 자체를 건너뛰어 뒷면이 남던 경로
            {
                Game g = D2Rhino(ui, hero: true);
                Card ally = g.NewCard("01083");
                ally.Zone = Zone.Play; ally.MaxHp = 10; ally.Owner = g.Active;
                g.Play.Add(ally);
                Card facedown = D2FacedownBoost(g, g.Villain);
                int deck = g.EncounterDeck.Count;
                g.W102LeaderAttacksCharacter(ally, "결정1 테스트", overkill: false, skipBoost: true);
                Check(ally.Damage == 3,
                    "결정1 리더 동료 공격 금지 — 뒷면 아이콘까지 피해 3",
                    ally.Damage.ToString());
                Check(g.Villain.FacedownBoosts.Count == 0 && g.EncounterDeck.Count == deck,
                    "결정1 리더 동료 공격 금지 — 뒷면 공개·새 부스트 없음");
                Check(g.BoostCards.Contains(facedown) || g.EncounterDiscard.Contains(facedown),
                    "결정1 리더 동료 공격 금지 — 공개된 뒷면이 부스트 더미/버린 더미에 있음");
            }

            // 1-7. 렉킹 크루 noBoost 공격(탈옥수 후속) + 뒷면 부스트
            {
                Game g = NewSetup(ui, "wrecking_crew", Difficulty.Normal, "", "spider-man", 61225);
                g.Form = Form.Hero; g.RecalcIdentity();
                g.Hand.Clear(); g.Play.Clear(); g.Minions.Clear();
                g.Identity.Damage = 0;
                ui.Prompts.Clear();
                ui.Chooser = p => p.Title == "방어 선택" ? p.IndexOfTag("none") : -1;
                Card v = g.CrewVillains[g.ActiveCrewIndex];
                int atk = g.CrewAtk(v);
                Card facedown = D2FacedownBoost(g, v);
                int deck = g.EncounterDeck.Count;
                g.CrewAttackFrom(g.ActiveCrewIndex, "결정1 테스트", 0, noBoost: true);
                // 활성 빌런 레커는 방어되지 않은 공격 +2가 따로 붙는다.
                Check(g.Identity.Damage == atk + 1 + 2,
                    "결정1 크루 noBoost 공격 — 뒷면 아이콘 1까지 피해 (레커 미방어 +2 포함)",
                    "공격 " + atk + " 피해 " + g.Identity.Damage);
                Check(v.FacedownBoosts.Count == 0 && g.EncounterDiscard.Contains(facedown)
                      && g.EncounterDeck.Count == deck,
                    "결정1 크루 noBoost 공격 — 뒷면 공개·해결·새 부스트 없음");
            }

            // 1-8. 네가 보인다(02030) 일상 형태 — 부스트 없이 공격 + 뒷면 부스트
            {
                Game g = NewSetup(ui, "risky_business", Difficulty.Normal, "goblin_gimmicks", "spider-man", 61225);
                g.Form = Form.AlterEgo; g.RecalcIdentity();
                g.Hand.Clear(); g.Play.Clear(); g.Minions.Clear();
                g.Identity.Damage = 0;
                ui.Prompts.Clear();
                ui.Chooser = p => p.Title == "방어 선택" ? p.IndexOfTag("none") : -1;
                int atk = g.VillainAtk;
                Card facedown = D2FacedownBoost(g, g.Villain);
                int deck = g.EncounterDeck.Count;
                g.ResolveEncounter(g.NewCard("02030"));
                Check(g.Identity.Damage == atk + 1,
                    "결정1 네가 보인다 일상 — 뒷면 아이콘 1까지 피해",
                    "공격 " + atk + " 피해 " + g.Identity.Damage);
                Check(g.Villain.FacedownBoosts.Count == 0 && g.EncounterDiscard.Contains(facedown)
                      && g.EncounterDeck.Count == deck,
                    "결정1 네가 보인다 일상 — 뒷면 공개·해결·새 부스트 없음");
            }

            // 1-9. 기절로 활성화가 대체되면 뒷면 부스트는 공개되지 않고 남는다
            {
                Game g = D2Rhino(ui, hero: true);
                D2FacedownBoost(g, g.Villain);
                g.Villain.Status |= Status.Stunned;
                g.Wave2SkipBoostForAttack = true;
                g.VillainAttacks("결정1 테스트");
                Check(g.Identity.Damage == 0 && g.Villain.FacedownBoosts.Count == 1,
                    "결정1 기절 대체 — 공격이 없어 뒷면 부스트는 그대로 남음");
            }

            // ══════════ 결정2 — 대신 효과 순서 선택

            // 2-1. 방패+생체 역학 개조 겹침 — 개조를 고르면 방패는 남는다
            {
                Game g = D2Rhino(ui, hero: true);
                Card m = D2Minion(g, "01182", damage: 3);
                Card shield = D2Attach(g, m, "37034");
                Card bio = D2Attach(g, m, "01185");
                ui.Chooser = p => p.Title == "격파 대신 효과 순서"
                    ? p.Options.FindIndex(o => (o.Tag as string) == "biomechanical") : -1;
                g.DefeatMinion(m);
                Check(D2OrderPrompts(ui) == 1,
                    "결정2 방패+개조 — 순서 선택 창이 한 번 열림");
                Check(g.Minions.Contains(m) && m.Damage == 0
                      && m.Attachments.Contains(shield) && !m.Attachments.Contains(bio)
                      && g.EncounterDiscard.Contains(bio),
                    "결정2 방패+개조 — 개조를 골라 개조만 소모되고 방패는 남음");
            }

            // 2-2. 같은 겹침에서 기본값(첫 선택지) — 종전 고정 순서대로 방패 먼저
            {
                Game g = D2Rhino(ui, hero: true);
                Card m = D2Minion(g, "01182", damage: 3);
                Card shield = D2Attach(g, m, "37034");
                Card bio = D2Attach(g, m, "01185");
                g.DefeatMinion(m);   // D2Rhino 기본 Chooser = 순서 창 첫 선택지
                Check(g.Minions.Contains(m) && m.Damage == 0
                      && !m.Attachments.Contains(shield) && m.Attachments.Contains(bio),
                    "결정2 방패+개조 기본값 — 종전처럼 방패가 먼저 소모됨");
            }

            // 2-3. 치명 피해 경로에서도 겹치면 고른다(개조 선판정이 가로채지 않음)
            {
                Game g = D2Rhino(ui, hero: true);
                Card m = D2Minion(g, "01182", damage: 3);
                Card shield = D2Attach(g, m, "37034");
                Card bio = D2Attach(g, m, "01185");
                ui.Chooser = p => p.Title == "격파 대신 효과 순서"
                    ? p.Options.FindIndex(o => (o.Tag as string) == "biomechanical") : -1;
                g.DealDamage(m, 2, false, "결정2 테스트");
                Check(D2OrderPrompts(ui) == 1 && g.Minions.Contains(m) && m.Damage == 0
                      && m.Attachments.Contains(shield) && !m.Attachments.Contains(bio),
                    "결정2 치명 피해 방패+개조 — 순서 창에서 개조를 골라 방패 유지");
            }

            // 2-4. 로키+방패 — 로키를 고르고 배반이 나오면 방패는 남는다
            {
                Game g = D2Rhino(ui, hero: true);
                Card m = D2Minion(g, "06028", damage: 3);
                Card shield = D2Attach(g, m, "37034");
                Card top = g.NewCard("01122");   // 배반
                g.EncounterDeck.Insert(0, top);
                ui.Chooser = p => p.Title == "격파 대신 효과 순서"
                    ? p.Options.FindIndex(o => (o.Tag as string) == "loki") : -1;
                g.DefeatMinion(m);
                Check(g.Minions.Contains(m) && m.Damage == 0
                      && m.Attachments.Contains(shield) && g.EncounterDiscard.Contains(top),
                    "결정2 로키+방패 배반 — 로키가 대신해 방패는 남음");
            }

            // 2-5. 로키+방패 — 로키가 실패하면 남은 방패가 이어서 대신한다
            {
                Game g = D2Rhino(ui, hero: true);
                Card m = D2Minion(g, "06028", damage: 3);
                Card shield = D2Attach(g, m, "37034");
                Card top = g.NewCard("01182");   // 하수인 — 배반 아님
                g.EncounterDeck.Insert(0, top);
                ui.Chooser = p => p.Title == "격파 대신 효과 순서"
                    ? p.Options.FindIndex(o => (o.Tag as string) == "loki") : -1;
                g.DefeatMinion(m);
                Check(D2OrderPrompts(ui) == 1,
                    "결정2 로키 실패 뒤 — 남은 방패 하나라 순서 창은 다시 열리지 않음");
                Check(g.Minions.Contains(m) && m.Damage == 0
                      && !m.Attachments.Contains(shield) && g.EncounterDiscard.Contains(top),
                    "결정2 로키+방패 비배반 — 로키 실패 뒤 방패가 대신함");
            }

            // 2-6. 늑대인간+방패 — 늑대인간을 고르면 아래 동료만 버리고 방패는 남는다
            {
                Game g = D2Rhino(ui, hero: true);
                Card m = D2Minion(g, "39052", damage: 3);
                Card shield = D2Attach(g, m, "37034");
                Card under = g.NewCard("01083");
                under.Zone = Zone.SetAside; under.FaceDown = true;
                under.Host = m; under.Owner = g.Active;
                m.Attachments.Add(under);
                ui.Chooser = p => p.Title == "격파 대신 효과 순서"
                    ? p.Options.FindIndex(o => (o.Tag as string) == "werewolf") : -1;
                g.DefeatMinion(m);
                Check(g.Minions.Contains(m) && m.Damage == 0
                      && m.Attachments.Contains(shield) && g.Active.Discard.Contains(under),
                    "결정2 늑대인간+방패 — 늑대인간을 골라 아래 동료만 버리고 방패 유지");
            }

            // 2-7. 하나만 있으면 순서 창 없이 바로 해결한다
            {
                Game g = D2Rhino(ui, hero: true);
                Card m = D2Minion(g, "01182", damage: 3);
                Card shield = D2Attach(g, m, "37034");
                g.DefeatMinion(m);
                Check(D2OrderPrompts(ui) == 0 && g.Minions.Contains(m) && m.Damage == 0
                      && !m.Attachments.Contains(shield),
                    "결정2 방패 하나 — 순서 창 없이 바로 대신함");

                Game g2 = D2Rhino(ui, hero: true);
                Card m2 = D2Minion(g2, "01182", damage: 3);
                Card bio2 = D2Attach(g2, m2, "01185");
                int dealt = g2.DealDamage(m2, 2, false, "결정2 테스트");
                Check(D2OrderPrompts(ui) == 0 && dealt == 0
                      && g2.Minions.Contains(m2) && m2.Damage == 0
                      && !m2.Attachments.Contains(bio2),
                    "결정2 개조 하나 치명 피해 — 종전 선판정 그대로 피해 없이 치료");
            }

            // 2-8. 격파될 수 없는 오메가 레드 — 대신 효과를 소모하지 않는다
            {
                Game g = D2Rhino(ui, hero: true);
                Card m = D2Minion(g, "35028", damage: 8);
                Card shield = D2Attach(g, m, "37034");
                Card synth = g.NewCard("35029");
                synth.Zone = Zone.Play; synth.Threat = 1;
                g.SideSchemes.Add(synth);
                g.DefeatMinion(m);
                Check(D2OrderPrompts(ui) == 0 && g.Minions.Contains(m)
                      && m.Damage == m.MaxHp - 1 && m.Attachments.Contains(shield),
                    "결정2 오메가 레드 — 격파 불가라 방패를 소모하지 않고 피해만 상한");
            }

            // 2-9. 마지못한 적은 "격파될 때"라 대신 목록에 없다
            {
                Game g = D2Rhino(ui, hero: true);
                Card m = g.NewCard("01083");
                m.Zone = Zone.Play; m.MaxHp = m.Def.Hp; m.Damage = m.MaxHp;
                m.AsMinion = true; m.EngagedWith = g.Active; m.Owner = g.Active;
                g.Minions.Add(m);
                D2Attach(g, m, "50171");
                Card shield = D2Attach(g, m, "37034");
                g.DefeatMinion(m);
                Check(D2OrderPrompts(ui) == 0 && g.Minions.Contains(m) && m.Damage == 0
                      && !m.Attachments.Contains(shield),
                    "결정2 마지못한 적+방패 — 방패 하나만 대신이라 순서 창 없음");

                Game g2 = D2Rhino(ui, hero: true);
                Card m2 = g2.NewCard("01083");
                m2.Zone = Zone.Play; m2.MaxHp = m2.Def.Hp; m2.Damage = m2.MaxHp;
                m2.AsMinion = true; m2.EngagedWith = g2.Active; m2.Owner = g2.Active;
                g2.Minions.Add(m2);
                D2Attach(g2, m2, "50171");
                g2.DefeatMinion(m2);
                Check(!g2.Minions.Contains(m2) && m2.Zone == Zone.Removed,
                    "결정2 마지못한 적 단독 — 격파될 때 게임에서 제거");
            }

            // 2-10. 격파가 아닌 이탈(버리기·조우 버림) — 개조는 격파 전용이라
            //       방패 하나만 대신하고 순서 창은 열리지 않는다
            {
                Game g = D2Rhino(ui, hero: true);
                Card m = D2Minion(g, "01182", damage: 2);
                Card shield = D2Attach(g, m, "37034");
                Card bio = D2Attach(g, m, "01185");
                g.DiscardFromPlay(m, "결정2 테스트");
                Check(D2OrderPrompts(ui) == 0 && g.Minions.Contains(m) && m.Damage == 0
                      && !m.Attachments.Contains(shield) && m.Attachments.Contains(bio),
                    "결정2 버리기 이탈 방패+개조 — 방패만 대신하고 개조는 남음");

                Game g2 = D2Rhino(ui, hero: true);
                Card m2 = D2Minion(g2, "01182", damage: 2);
                Card shield2 = D2Attach(g2, m2, "37034");
                Card bio2 = D2Attach(g2, m2, "01185");
                g2.ToEncounterDiscard(m2);
                Check(D2OrderPrompts(ui) == 0 && g2.Minions.Contains(m2) && m2.Damage == 0
                      && !m2.Attachments.Contains(shield2) && m2.Attachments.Contains(bio2),
                    "결정2 조우 버림 이탈 방패+개조 — 방패만 대신하고 개조는 남음");
            }
        }
    }
}
