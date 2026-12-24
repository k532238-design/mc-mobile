using System;
using System.Linq;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.EngineTests
{
    public static partial class Program
    {
        // 구간11 재검수 구멍 수정 묶음 A(헐크) — 2026-12-24
        private static int PickOffer(ChoicePrompt p, string code, string name)
        {
            if (p.PreviewCode == code) return 0;
            for (int i = 0; i < p.Options.Count; i++)
                if (p.Options[i].Enabled &&
                    (p.Options[i].CardCode == code ||
                     (p.Options[i].Label != null && p.Options[i].Label.Contains(name)) ||
                     (p.Options[i].Detail != null && p.Options[i].Detail.Contains(name))))
                    return i;
            return -2;
        }

        private static bool PromptOffers(ChoicePrompt p, string code, string name)
        {
            return PickOffer(p, code, name) != -2;
        }

        private static int Decline(ChoicePrompt p)
        {
            if (p.Mode == ChoiceMode.Defense)
            {
                int none = p.Options.FindIndex(o => (o.Tag as string) == "none");
                if (none >= 0) return none;
            }
            return p.Cancelable ? -1 : 0;
        }

        private static void CoreAuditSection11Verify20261224A(StubUi ui)
        {
            Section("전수조사 구간11 재검수 묶음 A(헐크) (2026-12-24)");
            ui.MultiChooser = null; ui.PayOverride = null;
            ui.Chooser = Decline;

            // ── 1. 위협 제거 후보 필터 동기화 ──
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "hlk");
                g.Form = Form.Hero;
                g.SideSchemes.Clear();
                g.MainScheme = g.NewCard("01139b");
                g.Threat = 3;
                Check(g.ThreatRemovalBlockedForCandidate(g.MainScheme, ThreatRemovalSource.Direct),
                    "후보 동기화: 종말의 카운트다운 3B(01139b) 후보 제외");
                ui.Prompts.Clear(); ui.Chooser = Decline;
                Check(g.PickSchemeForThreatRemoval(1) == null,
                    "후보 동기화: 01139b만 있으면 고를 음모 없음");
            }
            {
                Game g = NewSetup(ui, "sinister_six", Difficulty.Normal, "", "spider-man", 26);
                g.Form = Form.Hero;
                Card light = g.NewCard("27102b"); light.Zone = Zone.Play; light.Threat = 5;
                g.SideSchemes.Add(light);
                Card aura = g.NewCard("27104"); aura.Zone = Zone.Play;
                aura.Host = g.CrewVillains[0]; g.CrewVillains[0].Attachments.Add(aura);
                Check(g.ThreatRemovalBlockedForCandidate(light, ThreatRemovalSource.Direct),
                    "후보 동기화: 도발적인 위압(27104) 중 끝의 빛(27102) 후보 제외");
                Card wall = g.NewCard("27107"); wall.Zone = Zone.Play; wall.Threat = 3;
                Card other = g.NewCard("01109"); other.Zone = Zone.Play; other.Threat = 3;
                g.SideSchemes.Add(wall); g.SideSchemes.Add(other);
                Check(g.ThreatRemovalBlockedForCandidate(other, ThreatRemovalSource.Direct) &&
                      !g.ThreatRemovalBlockedForCandidate(wall, ThreatRemovalSource.Direct),
                    "후보 동기화: 무력 돌격 방벽(27107)이 다른 부가 음모 후보 제외");
            }
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "hlk");
                g.Form = Form.Hero;
                Card theft = g.NewCard("31030"); theft.Zone = Zone.Play; theft.Threat = 5;
                g.SideSchemes.Add(theft);
                Card criminal = g.NewCard("01103"); criminal.Zone = Zone.Play;
                criminal.EngagedWith = g.Active; g.Minions.Add(criminal);
                Check(g.ThreatRemovalBlockedForCandidate(theft, ThreatRemovalSource.Direct),
                    "후보 동기화: 대규모 절도(31030, W5F) 후보 제외");
                Card order = g.NewCard("21087"); order.Zone = Zone.Play; order.Threat = 5;
                g.SideSchemes.Add(order);
                Card blackOrder = g.NewCard("21085"); blackOrder.Zone = Zone.Play;
                blackOrder.EngagedWith = g.Active; g.Minions.Add(blackOrder);
                Check(g.ThreatRemovalBlockedForCandidate(order, ThreatRemovalSource.Direct),
                    "후보 동기화: 블랙 오더(21087, Mts) 후보 제외");
            }
            {
                Game g = NewSetup(ui, "ronan", Difficulty.Normal, "kree_militant", "star-lord");
                g.Form = Form.Hero;
                g.MainScheme = g.NewCard("16107b");
                g.Threat = 3;
                Card stone = g.NewCard("16149"); stone.Zone = Zone.Play;
                stone.Host = g.Villain; g.Villain.Attachments.Add(stone);
                Check(g.ThreatRemovalBlockedForCandidate(g.MainScheme, ThreatRemovalSource.Direct),
                    "후보 동기화: 파워 스톤 로난(Gmw) 메인 음모 후보 제외");
            }
            {
                // 전면 파괴 본문 무효면 RemoveThreat가 막지 않는다
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "hlk");
                g.Form = Form.Hero; g.Threat = 0;
                Card total = g.NewCard("10027"); total.Zone = Zone.Play; total.Threat = 3;
                g.SideSchemes.Add(total);
                Card ab = g.NewCard("10026"); ab.Zone = Zone.Play; ab.EngagedWith = g.Active;
                g.Minions.Add(ab);
                Check(g.ThreatRemovalBlockedForCandidate(total, ThreatRemovalSource.Direct),
                    "전면 파괴: 어보미네이션 있으면 후보 제외");
                g.Wave1BlankTextThisPhase(total);
                Check(!g.ThreatRemovalBlockedForCandidate(total, ThreatRemovalSource.Direct),
                    "전면 파괴: 본문 무효면 후보 포함");
                g.RemoveThreat(total, 2, "테스트");
                Check(total.Threat == 1, "전면 파괴: 본문 무효면 위협 제거 가능", total.Threat.ToString());
            }
            {
                // 그 값 치를 거야(10016): 2026-12-24 결정7 — 제거할 음모 후보가
                // 없어도 반응을 제시한다(옛 "후보 없으면 제시 없음" 기대값 교체).
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "hlk");
                g.Form = Form.Hero; g.Threat = 0;
                g.SideSchemes.Clear();
                GiveCard(g, "10016");
                ui.Prompts.Clear();
                ui.Chooser = p => { int i = PickOffer(p, "10016", "그 값"); return i != -2 ? i : Decline(p); };
                g.AfterWave1BEnemyAttack(g.Villain, 3, true, 3);
                Check(ui.Prompts.Any(p => PromptOffers(p, "10016", "그 값")),
                    "그 값 치를 거야: 후보 없어도 반응 제시(결정7)");
                // 후보가 있으면 제시된다(위에서 카드를 썼으므로 다시 준다)
                g.Threat = 3;
                GiveCard(g, "10016");
                ui.Prompts.Clear();
                g.AfterWave1BEnemyAttack(g.Villain, 3, true, 3);
                Check(ui.Prompts.Any(p => PromptOffers(p, "10016", "그 값")),
                    "그 값 치를 거야: 후보 있으면 반응 제시");
            }

            // ── 2. 정전기 갑옷(10031) 방어 라벨 수명 ──
            {
                // (a) 급속 냉동(36012, 방어 창 전 제시) 뒤 방어한 뒤 반응
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "storm");
                g.Form = Form.Hero;
                g.Play.RemoveAll(c => c.Def.Code.StartsWith("3600"));   // 날씨(허리케인 보복 등) 제거
                Card armor = g.NewCard("10031"); armor.Zone = Zone.Play; g.Play.Add(armor);
                GiveCard(g, "36012");
                int villainDmg = g.Villain.Damage;
                ui.Chooser = p =>
                {
                    if (p.Title.Contains("급속 냉동")) return 0;
                    int i = PickOffer(p, "10031", "정전기 갑옷");
                    return i != -2 ? i : Decline(p);
                };
                g.AttackPlayer(4, false, false, "테스트 공격", true, g.Villain);
                Check(g.Villain.Damage == villainDmg + 1,
                    "정전기 갑옷: 급속 냉동 뒤 방어한 뒤 반응으로 피해 1",
                    g.Villain.Damage.ToString());
            }
            {
                // (b) 급속 냉동(방어 라벨) 뒤 동료가 방어하면 뜨지 않는다
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "storm");
                g.Form = Form.Hero;
                g.Play.RemoveAll(c => c.Def.Code.StartsWith("3600"));
                Card armor = g.NewCard("10031"); armor.Zone = Zone.Play; g.Play.Add(armor);
                Card ally = g.NewCard("01011"); ally.Zone = Zone.Play; ally.MaxHp = 20;
                g.Play.Add(ally);
                GiveCard(g, "36012");
                int villainDmg = g.Villain.Damage;
                bool armorOffered = false;
                ui.Chooser = p =>
                {
                    if (PromptOffers(p, "10031", "정전기 갑옷")) armorOffered = true;
                    if (p.Title.Contains("급속 냉동")) return 0;
                    if (p.Mode == ChoiceMode.Defense)
                    {
                        int a = p.Options.FindIndex(o => (o.Tag as string) == "ally");
                        if (a >= 0) return a;
                    }
                    int allyPick = p.Options.FindIndex(o => o.Tag == ally);
                    if (allyPick >= 0) return allyPick;
                    return Decline(p);
                };
                g.AttackPlayer(5, false, false, "테스트 공격", true, g.Villain);
                Check(!armorOffered && g.Villain.Damage == villainDmg && ally.Damage > 0,
                    "정전기 갑옷: 급속 냉동 뒤 동료 방어면 반응 없음",
                    g.Villain.Damage + "/" + ally.Damage);
            }
            {
                // (c) 비공격 피해(HitIdentity)에서 쓴 방어 라벨이 다음 공격으로 새지 않는다
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
                g.Form = Form.Hero;
                Card armor = g.NewCard("10031"); armor.Zone = Zone.Play; g.Play.Add(armor);
                GiveCard(g, "14015");
                ui.Chooser = p =>
                {
                    int side = PickOffer(p, "14015", "사이드 스텝");
                    if (side != -2) return side;
                    int enemy = p.Options.FindIndex(o => o.Tag == g.Villain);
                    if (enemy >= 0) return enemy;
                    return Decline(p);
                };
                g.HitIdentity(5, "테스트 비공격 피해");
                int villainDmg = g.Villain.Damage;
                bool armorOffered = false;
                ui.Chooser = p =>
                {
                    if (PromptOffers(p, "10031", "정전기 갑옷")) armorOffered = true;
                    return Decline(p);
                };
                g.AttackPlayer(3, false, false, "테스트 공격", true, g.Villain);
                Check(!armorOffered && g.Villain.Damage == villainDmg,
                    "정전기 갑옷: 비공격 피해의 방어 라벨이 다음 공격으로 새지 않음");
            }

            // ── 3. 브론(10011) 보복 격파 ──
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "hlk");
                g.Form = Form.Hero; g.Threat = 2;
                Card brawn = g.NewCard("10011"); brawn.Zone = Zone.Play; brawn.MaxHp = 1;
                g.Play.Add(brawn);
                Card whiplash = g.NewCard("01172"); whiplash.Zone = Zone.Play;
                whiplash.EngagedWith = g.Active; g.Minions.Add(whiplash);
                ui.Chooser = p => p.Title == "브론" ? 0 : Decline(p);
                g.AllyAttack(brawn, whiplash);
                Check(!g.Play.Contains(brawn) && g.Threat == 1,
                    "브론: 보복으로 격파돼도 공격한 뒤 반응 제시·위협 1 제거",
                    g.Threat.ToString());
            }

            // ── 4. 썬더클랩(10005) 단계 전환 재선택 금지 ──
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "hlk");
                g.Form = Form.Hero;
                Card stage1 = g.Villain;
                stage1.Damage = stage1.MaxHp - 2;
                Card tc = GiveCard(g, "10005");
                int picks = 0;
                bool newStageOffered = false;
                ui.Chooser = p =>
                {
                    if (!p.Title.Contains("썬더클랩")) return Decline(p);
                    picks++;
                    if (picks == 1)
                    {
                        int i = p.Options.FindIndex(o => o.Tag == stage1);
                        return i >= 0 ? i : Decline(p);
                    }
                    if (p.Options.Any(o => o.Tag == g.Villain && g.Villain != stage1))
                        newStageOffered = true;
                    return -1;
                };
                g.PlayCard(tc);
                Check(g.Villain != stage1 && !newStageOffered && g.Villain.Damage == 0,
                    "썬더클랩: 단계 전환한 같은 빌런 재선택 불가");
            }

            // ── 5. 헐크(10001a) 격노 시점 ──
            {
                // 먼저 턴 끝낸 헐크는 페이즈 끝 루프에서 또 버리지 않는다
                Game g = NewDuo(ui, "rhino", Difficulty.Normal, "bomb_scare", "hlk", "spider-man");
                PlayerState hulk = g.Players.First(p => p.HeroDef.Code == "10001a");
                g.ActiveIndex = hulk.Index;   // 선 플레이어 무작위 배치와 무관하게 헐크부터
                using (g.As(hulk)) g.Form = Form.Hero;
                ui.Chooser = Decline;
                g.EndPlayerPhase();   // 헐크 턴 종료 → 손패 버림, 다음 플레이어
                Check(hulk.Hand.Count == 0, "헐크 격노: 자기 턴 종료에 손패 버림", hulk.Hand.Count + "장 active=" + g.ActiveIndex + " " + string.Join(",", hulk.Hand.Select(c => c.Def.Code)));
                Card kept = g.NewCard("01088"); kept.Zone = Zone.Hand; hulk.Hand.Add(kept);
                g.EndOfPlayerPhase();
                Check(hulk.Hand.Contains(kept),
                    "헐크 격노: 페이즈 끝 루프에서 다시 버리지 않음(턴 뒤 얻은 카드 유지)");
            }
            {
                // 마지막 플레이어 헐크도 자기 턴 종료 시점에 버린다
                Game g = NewDuo(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man", "hlk");
                PlayerState hulk = g.Players.First(p => p.HeroDef.Code == "10001a");
                g.ActiveIndex = g.Players.First(p => p != hulk).Index;   // 헐크가 마지막
                using (g.As(hulk)) g.Form = Form.Hero;
                ui.Chooser = Decline;
                g.EndPlayerPhase();   // P1 종료 → 헐크 턴
                Card original = hulk.Hand.FirstOrDefault();
                Check(original != null, "헐크 격노(마지막): 손패 확인");
                g.EndPlayerPhase();   // 헐크 턴 종료 → 페이즈 끝 + 빌런 페이즈
                Check(original == null || (hulk.Discard.Contains(original) && !hulk.Hand.Contains(original)),
                    "헐크 격노(마지막): 자기 턴 종료에 손패 버림");
            }

            // ── 6. 어보미네이션(10026) ──
            {
                // 친절한 행인이 대신 맞으면 강제 반응 미발동
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "hlk");
                g.Form = Form.Hero;
                Card ab = g.NewCard("10026"); ab.Zone = Zone.Play; ab.EngagedWith = g.Active;
                g.Minions.Add(ab);
                Card bystander = g.NewCard("64013"); bystander.Zone = Zone.Play; bystander.MaxHp = 20;
                g.Play.Add(bystander);
                Card phys = g.NewCard("01090"); phys.Zone = Zone.Deck; g.Deck.Insert(0, phys);
                ui.Chooser = Decline;
                g.MinionAttack(ab, false, false);
                Check(g.Deck.Contains(phys) && bystander.Damage > 0,
                    "어보미네이션: 친절한 행인이 대신 맞으면 강제 반응 없음");
            }
            {
                // 간접 공격 분기에서도 아마데우스 조 리다이렉트
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "hlk");
                g.Form = Form.Hero;
                Card ab = g.NewCard("10026"); ab.Zone = Zone.Play; ab.EngagedWith = g.Active;
                g.Minions.Add(ab);
                Card flame = g.NewCard("24037"); flame.Zone = Zone.Play; flame.Host = ab;
                ab.Attachments.Add(flame);
                Card cho = g.NewCard("59008"); cho.Zone = Zone.Play; cho.MaxHp = 20;
                g.Play.Add(cho);
                Card phys = g.NewCard("01090"); phys.Zone = Zone.Deck; g.Deck.Insert(0, phys);
                int identityDmg = g.Identity.Damage;
                ui.Chooser = Decline;
                g.MinionAttack(ab, false, false);
                Check(g.Deck.Contains(phys) && cho.Damage > 0 && g.Identity.Damage == identityDmg,
                    "어보미네이션: 간접 공격도 아마데우스 조로 돌려지고 강제 반응 없음",
                    cho.Damage + "/" + g.Identity.Damage);
            }

            // ── 7. 다중 빌런 비활성 빌런 공격 ──
            {
                // 정면 승부(10015): 크루 비활성 빌런이 공격한다
                Game g = NewSetup(ui, "wrecking_crew", Difficulty.Normal, "", "hlk");
                g.Form = Form.Hero;
                Card prevActive = g.Villain;
                Card target = g.CrewVillains.First(v => v != prevActive);
                int identityDmg = g.Identity.Damage;
                Card face = GiveCard(g, "10015");
                ui.Chooser = p =>
                {
                    int i = p.Options.FindIndex(o => o.Tag == target);
                    if (p.Title.Contains("정면 승부") && i >= 0) return i;
                    return Decline(p);
                };
                g.PlayCard(face);
                Check(g.Identity.Damage > identityDmg && target.Damage >= 5 && g.Villain == prevActive,
                    "정면 승부: 크루 비활성 빌런이 공격하고 활성 빌런 복원",
                    g.Identity.Damage + "/" + target.Damage);
            }
            {
                // 타이탄들의 충돌(10028): 크루 비활성 빌런(최고 공격력)이 공격한다
                Game g = NewSetup(ui, "wrecking_crew", Difficulty.Normal, "", "hlk");
                g.Form = Form.Hero;
                Card prevActive = g.Villain;
                Card attacker = g.CrewVillains.First(v => v != prevActive);
                attacker.TempAtk += 10;
                int identityDmg = g.Identity.Damage;
                int facedown = g.Active.FacedownEncounters.Count;
                ui.Chooser = Decline;
                Card clash = g.NewCard("10028"); clash.Zone = Zone.Play;
                new MarvelChampionsPC.Engine.Cards.Handlers.Wave1BTreachery_10028()
                    .ResolveWhenRevealed(MarvelChampionsPC.Engine.Cards.CardSystem.Runtime(g), clash);
                Check(g.Identity.Damage > identityDmg && g.Villain == prevActive &&
                      g.Active.FacedownEncounters.Count == facedown,
                    "타이탄들의 충돌: 크루 비활성 빌런이 공격(쇄도 없음)·활성 복원",
                    g.Identity.Damage.ToString());
            }
            {
                // 타이탄들의 충돌(10028): 시니스터 식스 비활성 빌런도 빌런 공격 경로(교체/복원)
                Game g = NewSetup(ui, "sinister_six", Difficulty.Normal, "", "spider-man", 26);
                g.Form = Form.Hero;
                Card prevActive = g.Villain;
                Card attacker = g.CrewVillains.FirstOrDefault(v => v != prevActive);
                Check(attacker != null, "타이탄들의 충돌(시니스터 식스): 비활성 빌런 존재");
                if (attacker != null)
                {
                    attacker.TempAtk += 10;
                    int identityDmg = g.Identity.Damage;
                    ui.Chooser = Decline;
                    Card clash = g.NewCard("10028"); clash.Zone = Zone.Play;
                    new MarvelChampionsPC.Engine.Cards.Handlers.Wave1BTreachery_10028()
                        .ResolveWhenRevealed(MarvelChampionsPC.Engine.Cards.CardSystem.Runtime(g), clash);
                    Check(g.Identity.Damage > identityDmg && g.Villain == prevActive,
                        "타이탄들의 충돌: 시니스터 식스 비활성 빌런이 공격하고 활성 복원",
                        g.Identity.Damage.ToString());
                }
            }

            ui.Chooser = p => p.Cancelable ? -1 : 0;
        }
    }
}
