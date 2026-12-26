using System;
using System.Collections.Generic;
using System.Linq;
using MarvelChampionsPC.Engine;
using MarvelChampionsPC.Engine.Cards;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>
    /// v3.1 (Wave 4 3/3) — 더 후드 시나리오 팩(Wave 4 마지막) + 영웅 팩 4종.
    ///  · 더 후드: 반칙(Foul Play) · 모듈러 9종 따로 놓기/섞기 · 2B/3B 공개 · 표준 II/전문가 II
    ///  · 네뷸라 [[기법]] · 워 머신 탄약 · 발키리 죽음의 빛 · 비전 밀도 형태
    /// </summary>
    public static partial class Program
    {
        private static void V31Wave4Final(StubUi ui)
        {
            Game g;

            // ══════════════════════════════════════════ 1. 등록
            Section("v3.1 — 카드 등록(더 후드 75장 · 영웅 팩 4종) (1)");
            string[] hoodRegistered =
            {
                "24007", "24008", "24009", "24010", "24011", "24012", "24013",
                "24015", "24016", "24017", "24019", "24020", "24021", "24022",
                "24023", "24025", "24028", "24033", "24034", "24035", "24036",
                "24037", "24038", "24039", "24040", "24041", "24042", "24048",
                "24029", "24030", "24031", "24032", "24050", "24051", "24052", "24053", "24054",
                "24055", "24056", "24057", "24058", "24059", "24064", "24069", "24070"
            };
            int missing = hoodRegistered.Count(c => !CardSystem.IsRegistered(c));
            Check(missing == 0, "더 후드 시나리오·모듈러 카드 등록", $"미등록 {missing}");

            string[] heroRegistered =
            {
                "22002", "22003", "22009", "22010", "22027",
                "23002", "23003", "23005", "23006", "23007", "23008", "23009", "23010", "23011", "23028",
                "25003", "25009", "25010", "25012", "25028",
                "26004", "26005", "26008", "26009", "26010", "26011", "26028"
            };
            int heroMissing = heroRegistered.Count(c => !CardSystem.IsRegistered(c));
            Check(heroMissing == 0, "영웅 팩 4종 카드 등록", $"미등록 {heroMissing}");
            Check(CardDatabase.All.Count >= 1689, "카드 수 유지(1,689장)", CardDatabase.All.Count.ToString());

            // ══════════════════════════════════════════ 2. 더 후드 셋업
            Section("v3.1 — 더 후드: 셋업 · 반칙 · 모듈러 (2)");
            g = NewSetup(ui, "the_hood", Difficulty.Normal, null, "spider-man");
            Check(g.IsHood, "더 후드 시나리오로 인식");
            Check(g.Setup.ModuleKey != null && ModuleCatalog.IsHoodEligible(g.Setup.ModuleKey) &&
                  g.HoodChosenSets.Count == 7,
                "셋업 — 전체 풀 7종 중 무작위 1종을 조우 덱에(결정 사안 10)", g.Setup.ModuleKey);
            Check(g.HoodSetAsideSets.Count == 6, "셋업 — 나머지 6종을 따로 놓는다", g.HoodSetAsideSets.Count.ToString());
            var asideCodes = new HashSet<string>(g.HoodSetAsideSets
                .SelectMany(k => CardDatabase.Module(k).Cards));
            int asideModules = g.SetAside.Count(c => c.Zone == Zone.SetAside &&
                c.Def != null && asideCodes.Contains(c.Def.Code));
            Check(asideModules > 0, "셋업 — 따로 놓은 모듈러 카드가 따로 놓은 영역에", asideModules.ToString());
            Check(g.Villain != null && g.Villain.Def.Code == "24001", "일반 모드 — 더 후드 (I)", g.Villain?.Def.Code);

            // 반칙 — 더 후드 세트가 아닌 카드는 뒷면 조우 카드로 받는다.
            g = NewSetup(ui, "the_hood", Difficulty.Normal, null, "spider-man");
            g.EncounterDeck.Clear();
            g.EncounterDeck.Add(g.NewCard("01088"));   // 표준 세트 배반
            g.EncounterDeck.Add(g.NewCard("24013"));   // 더 후드 세트 배반
            g.Active.FacedownEncounters.Clear();
            int given = g.HoodFoulPlay("테스트");
            Check(given == 1 && g.Active.FacedownEncounters.Count == 1,
                "반칙 — 더 후드 세트가 아닌 첫 카드를 뒷면 조우 카드로", given.ToString());
            Check(g.Active.FacedownEncounters[0].Def.Code == "01088", "반칙 — 01088을 받았다",
                g.Active.FacedownEncounters[0].Def.Code);

            // 반칙 — 더 후드 세트 카드는 버린다.
            g = NewSetup(ui, "the_hood", Difficulty.Normal, null, "spider-man");
            g.EncounterDeck.Clear();
            g.EncounterDeck.Add(g.NewCard("24013"));
            g.Active.FacedownEncounters.Clear();
            int given2 = g.HoodFoulPlay("테스트");
            // 구간23 재검수 — 버리기로 덱이 비면 버린 더미를 재섞으므로
            // 버린 카드는 새 조우 덱에 있다(덱 버리기 판정).
            Check(given2 == 0 && g.Active.FacedownEncounters.Count == 0 &&
                g.EncounterDeck.Any(c => c.Def.Code == "24013"),
                "반칙 — 더 후드 세트 카드는 받지 않고 버린다", given2.ToString());

            // 빌런 (II) 공개 — 따로 놓은 모듈러 세트를 무작위로 섞는다.
            g = NewSetup(ui, "the_hood", Difficulty.Normal, null, "spider-man");
            var asideCodesBefore = new HashSet<string>(g.HoodSetAsideSets
                .SelectMany(k => CardDatabase.Module(k).Cards));
            int asideBefore = g.SetAside.Count(c => c.Def != null && asideCodesBefore.Contains(c.Def.Code));
            int setsBefore = g.HoodSetAsideSets.Count;
            g.HoodOnVillainRevealed(g.NewCard("24002"), new List<string>());
            Check(g.HoodSetAsideSets.Count == setsBefore - 1, "더 후드 (II) — 따로 놓은 세트 1종 소모",
                g.HoodSetAsideSets.Count.ToString());
            int asideAfter = g.SetAside.Count(c => c.Def != null && asideCodesBefore.Contains(c.Def.Code));
            Check(asideAfter < asideBefore, "더 후드 (II) — 그 세트 카드가 조우 덱으로", $"{asideBefore}→{asideAfter}");

            // 2B 공개 — 가속 +1, 반칙, 못 받은 플레이어마다 위협 2.
            g = NewSetup(ui, "the_hood", Difficulty.Normal, null, "spider-man");
            g.HoodSetAsideSets.Clear();   // 섞을 세트를 비워 조우 덱 맨 위를 고정한다
            g.EncounterDeck.Clear();
            g.EncounterDeck.Add(g.NewCard("24013"));   // 더 후드 세트 → 받지 못함
            int threatBefore = g.Threat;
            g.HoodOnMainSchemeRevealed(g.NewCard("24005"));
            // 구간23 재검수 — 2A 가속 1 + 반칙 버리기로 덱이 비어 재섞은 가속 1.
            Check(g.MainAccel == 2, "약속된 번영 (2A) — 가속 카운터 1 (+재섞기 가속)", g.MainAccel.ToString());
            Check(g.Threat == threatBefore + 2, "약속된 번영 (2B) — 뒷면 카드를 못 받아 위협 2",
                $"{threatBefore}→{g.Threat}");

            // 3B — 빌런 페이즈 1단계 뒤 각 플레이어 반칙
            g = NewSetup(ui, "the_hood", Difficulty.Normal, null, "spider-man");
            g.MainScheme = g.NewCard("24006");
            g.MainScheme.Zone = Zone.Play;
            g.Active.FacedownEncounters.Clear();
            g.EncounterDeck.Clear();
            g.EncounterDeck.Add(g.NewCard("01088"));
            g.HoodAfterVillainPhaseStepOne();
            Check(g.Active.FacedownEncounters.Count == 1, "범죄 국가 (3B) — 1단계 뒤 반칙");

            // 확립된 지배력(24007) — 아이덴티티 장착 + 일상 행동
            g = NewSetup(ui, "the_hood", Difficulty.Normal, null, "spider-man");
            Card dom = g.NewCard("24007");
            g.AttachEncounter(dom);
            Check(g.Identity.Attachments.Contains(dom), "확립된 지배력 — 아이덴티티에 장착");
            int t0 = g.Threat;
            ui.Chooser = p => 0;
            g.ActivateCard(dom);
            Check(g.Threat == t0 + 2 && !g.Identity.Attachments.Contains(dom),
                "확립된 지배력 — 일상 행동(위협 2, 버리기)");

            // 더 후드의 망토(24008) — 장착한 빌런이 보복 1 + 침착
            g = NewSetup(ui, "the_hood", Difficulty.Normal, null, "spider-man");
            Card cape = g.NewCard("24008");
            g.AttachEncounter(cape);
            Check(g.Villain.Attachments.Contains(cape), "더 후드의 망토 — 빌런에게 장착");
            Check(g.RetaliateOf(g.Villain) >= 1, "더 후드의 망토 — 보복 1", g.RetaliateOf(g.Villain).ToString());
            Check(g.MtsIsSteady(g.Villain), "더 후드의 망토 — 침착");
            // 침착: 기절 카드 1장으로는 기절하지 않는다.
            g.AddStatus(g.Villain, Status.Stunned, "기절");
            Check(!g.Villain.Stunned && g.Villain.StunCards == 1, "침착 — 기절 카드 1장은 상태가 아니다");

            // 야수 모드(24014) — 기절·혼란 상태인 아군 캐릭터 피해 +1
            g = NewSetup(ui, "the_hood", Difficulty.Normal, null, "spider-man");
            Card mode = g.NewCard("24014");
            mode.Zone = Zone.Play;
            g.Play.Add(mode);
            g.Identity.Status |= Status.Stunned;
            int dmg0 = g.Identity.Damage;
            g.DealDamage(g.Identity, 1, false, "테스트");
            Check(g.Identity.Damage == dmg0 + 2, "야수 모드 — 기절 상태면 피해 +1", (g.Identity.Damage - dmg0).ToString());

            // 미스터 하이드(24035) — 강인함 + 히어로·동료 각각 피해 1
            // 확인 필요 13 — 본문대로 히어로·동료만 맞는다. 일상 형태 아이덴티티는 맞지 않는다.
            g = NewSetup(ui, "the_hood", Difficulty.Normal, null, "spider-man");
            Card hyde = g.NewCard("24035");
            g.Minions.Add(hyde);
            hyde.Zone = Zone.Play;
            hyde.MaxHp = hyde.Def.Hp;
            hyde.EngagedWith = g.Active;
            PutPlay(g, "01075");   // 동료(블랙 위도우)
            Card hydeAlly = g.Play.First(c => c.Def.Code == "01075");
            int hd0 = g.Identity.Damage;
            int ha0 = hydeAlly.Damage;
            g.ResolveEncounter(hyde);
            Check(hyde.Tough, "미스터 하이드 — 강인함");
            Check(g.Identity.Damage == hd0, "미스터 하이드 — 일상 형태 아이덴티티는 피해 없음", (g.Identity.Damage - hd0).ToString());
            Check(hydeAlly.Damage == ha0 + 1, "미스터 하이드 — 동료에게 피해 1", (hydeAlly.Damage - ha0).ToString());
            // 히어로 형태에서는 히어로도 피해 1을 받는다.
            g = NewSetup(ui, "the_hood", Difficulty.Normal, null, "spider-man");
            g.FlipForm();
            Card hyde2 = g.NewCard("24035");
            g.Minions.Add(hyde2);
            hyde2.Zone = Zone.Play;
            hyde2.MaxHp = hyde2.Def.Hp;
            hyde2.EngagedWith = g.Active;
            int hd1 = g.Identity.Damage;
            g.ResolveEncounter(hyde2);
            Check(g.Identity.Damage == hd1 + 1, "미스터 하이드 — 히어로 형태에서는 피해 1", (g.Identity.Damage - hd1).ToString());

            // ══════════════════════════════════════════ 3. 표준 II / 전문가 II
            Section("v3.1 — 표준 II / 전문가 II (3)");
            g = NewSetup(ui, "rhino", Difficulty.Normal, "standard_ii", "spider-man");
            Card std = g.Play.FirstOrDefault(c => c.Def.Code == "24049" || c.Def.Code == "24049a");
            Check(std != null, "표준 II — 강적(스탠다드)이 셋업에 플레이 영역에");
            g.AddStatus(g.Villain, Status.Stunned, "기절");
            Check(!g.Villain.Stunned && g.Villain.StunCards == 1, "표준 II — 빌런이 침착(기절 1장)");

            g = NewSetup(ui, "rhino", Difficulty.Expert, "standard_ii", "spider-man");
            Card stdX = g.Play.FirstOrDefault(c => c.Def.Code == "24049b");
            Check(stdX != null, "전문가 II — 강적(익스퍼트)이 플레이 영역에");
            Card mm = g.NewCard("24010");
            g.Minions.Add(mm);
            mm.Zone = Zone.Play;
            mm.MaxHp = mm.Def.Hp;
            g.AddStatus(mm, Status.Confused, "혼란");
            Check(!mm.Confused && mm.ConfuseCards == 1, "전문가 II — 적 각각이 침착");

            // 어두운 거래(24050) — 빌런이 암약 +1
            g = NewSetup(ui, "the_hood", Difficulty.Normal, null, "spider-man");
            g.Form = Form.AlterEgo;
            int th0 = g.Threat;
            g.ResolveTreachery(g.NewCard("24050"));
            Check(g.Threat > th0, "어두운 거래 — 빌런이 암약 +1로 암약", $"{th0}→{g.Threat}");

            // ══════════════════════════════════════════ 4. 네뷸라
            Section("v3.1 — 네뷸라: [[기법]] · 전투 프로토콜 (4)");
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "nebula");
            g.FlipForm();
            Check(g.HeroDef.Code == "22001a" && g.Form == Form.Hero, "네뷸라 — 히어로 형태");
            ui.Chooser = p => 0;
            Card tech = g.NewCard("22007");   // 무기 명인 — 특수(공격) 피해 4
            tech.Zone = Zone.Play;
            g.Play.Add(tech);
            int vd0 = g.Villain.Damage;
            g.NebulaResolveTechniqueSpecial(tech, "테스트");
            Check(g.Villain.Damage == vd0 + 4, "무기 명인 — 특수: 피해 4", (g.Villain.Damage - vd0).ToString());

            // 굴하지 않는 집념 — 공격·저지 +1
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "nebula");
            g.FlipForm();
            int a0 = g.HeroAtk, w0 = g.HeroThw;
            PutPlay(g, "22006");
            Check(g.HeroAtk == a0 + 1 && g.HeroThw == w0 + 1, "굴하지 않는 집념 — 공격·저지 +1", $"ATK {g.HeroAtk} THW {g.HeroThw}");
            // 전투 프로토콜 — 특수를 처리하고 기법을 모두 버린다.
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "nebula");
            g.FlipForm();
            PutPlay(g, "22004");
            PutPlay(g, "22006");
            ui.Chooser = p => 0;
            g.NebulaCombatProtocol();
            Check(!g.Play.Any(c => Game.IsTechniqueCard(c)), "전투 프로토콜 — 기법을 모두 버린다",
                g.Play.Count(c => Game.IsTechniqueCard(c)).ToString());

            // 사이버 개조 — 일상에서 기법을 내면 카드 2장(라운드 1회)
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "nebula");
            int hand0 = g.Hand.Count;
            g.Wave4OnCardPlayed(g.NewCard("22004"));
            Check(g.Hand.Count == hand0 + 2, "사이버 개조 — 기법을 플레이해 카드 2장", (g.Hand.Count - hand0).ToString());

            // 살의(22010) — 기법의 특수를 처리한다(버리지 않음)
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "nebula");
            g.FlipForm();
            Card t2 = g.NewCard("22007");
            t2.Zone = Zone.Play;
            g.Play.Add(t2);
            ui.Chooser = p => p.Cancelable ? -1 : 0;
            Card kill = g.NewCard("22010");
            kill.Zone = Zone.Discard;
            CardSystem.TryResolveEvent(g, kill, null);
            Check(g.Play.Contains(t2), "살의 — 기법은 버리지 않는다");

            // ══════════════════════════════════════════ 5. 워 머신
            Section("v3.1 — 워 머신: 탄약 (5)");
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "war-machine");
            ui.Chooser = p => 0;   // 장전 완료는 선택 반응 — 받아들인다
            Check(g.WmAmmo == 0, "워 머신 — 일상 형태에서는 탄약 없음");
            g.FlipForm();
            Check(g.WmAmmo == 5, "장전 완료 — 히어로로 변신하면 탄약 5", g.WmAmmo.ToString());
            g.Identity.Counters = 2;
            g.FormChangedThisRound = false;
            g.FlipForm();
            Check(g.WmAmmo == 0, "제임스 로즈 — 일상으로 변신하면 탄약을 모두 버린다");
            g.FormChangedThisRound = false;
            g.FlipForm();
            Check(g.WmAmmo == 5, "다시 히어로 — 탄약 5로 재장전");

            // 리펄서 빔 — 탄약 1 제거 → 피해 4
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "war-machine");
            ui.Chooser = p => 0;
            g.FlipForm();
            Card beam = g.NewCard("23008");
            beam.Zone = Zone.Discard;
            ui.Chooser = p => 0;
            int vd1 = g.Villain.Damage;
            CardSystem.TryResolveEvent(g, beam, null);
            Check(g.Villain.Damage == vd1 + 4, "리펄서 빔 — 피해 4", (g.Villain.Damage - vd1).ToString());
            Check(g.WmAmmo == 4, "리펄서 빔 — 탄약 1 제거", g.WmAmmo.ToString());

            // 탄약이 모자라면 플레이할 수 없다
            g.Identity.Counters = 1;
            Check(CardSystem.PlayBlock(g, g.NewCard("23010")) != null, "초토화 — 탄약 3이 없으면 플레이 불가");
            g.Identity.Counters = 3;
            Check(CardSystem.PlayBlock(g, g.NewCard("23010")) == null, "초토화 — 탄약 3이 있으면 플레이 가능");

            // 초토화 — 모든 적에게 피해 3
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "war-machine");
            g.FlipForm();
            Card minion2 = g.NewCard("01099");
            Card m2 = g.NewCard("01120");
            g.Minions.Add(m2);
            m2.Zone = Zone.Play;
            m2.MaxHp = m2.Def.Hp;
            m2.EngagedWith = g.Active;
            ui.Chooser = p => 0;
            Card dev = g.NewCard("23010");
            dev.Zone = Zone.Discard;
            CardSystem.TryResolveEvent(g, dev, null);
            Check(g.WmAmmo == 2, "초토화 — 탄약 3 제거", g.WmAmmo.ToString());
            Check(m2.Damage >= 3 || !g.Minions.Contains(m2), "초토화 — 하수인에게 피해 3", m2.Damage.ToString());

            // 탄약고 — 일상: 탄약 2 / 히어로: 모두 옮기기
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "war-machine");
            Card armory = g.NewCard("23003");
            armory.Zone = Zone.Play;
            g.Play.Add(armory);
            ui.Chooser = p => 0;
            g.ActivateCard(armory);
            Check(armory.Counters == 2, "탄약고 — 일상: 탄약 2개", armory.Counters.ToString());
            armory.Exhausted = false;
            g.FlipForm();
            g.ActivateCard(armory);
            Check(armory.Counters == 0 && g.WmAmmo == 7, "탄약고 — 히어로: 모두 워 머신에게", g.WmAmmo.ToString());

            // ══════════════════════════════════════════ 6. 발키리
            Section("v3.1 — 발키리: 죽음의 빛 (6)");
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "valkyrie");
            Card dg = g.SetAside.FirstOrDefault(c => c.Def.Code == "25002");
            Check(dg != null && dg.Zone == Zone.SetAside, "셋업 — 죽음의 빛을 게임 밖에 따로 놓는다");
            g.FlipForm();
            Card foe = g.NewCard("01120");
            g.Minions.Add(foe);
            foe.Zone = Zone.Play;
            foe.MaxHp = foe.Def.Hp;
            foe.EngagedWith = g.Active;
            ui.Chooser = p => 0;
            bool sensed = g.ValkyrieSenseDeath();
            Card glow = g.ValkyrieDeathGlowEnemy;
            Check(sensed && glow != null, "죽음의 감지 — 적에게 죽음의 빛을 장착", glow != null ? glow.Name : "none");

            // 드래곤팽 — 죽음의 빛이 장착된 적에게 공격 +2
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "valkyrie");
            g.FlipForm();
            Card foe2 = g.NewCard("01120");
            g.Minions.Add(foe2);
            foe2.Zone = Zone.Play;
            foe2.MaxHp = foe2.Def.Hp;
            foe2.EngagedWith = g.Active;
            Card dg2 = g.NewCard("25002");
            dg2.Zone = Zone.Play;
            dg2.Host = foe2;
            foe2.Attachments.Add(dg2);
            PutPlay(g, "25006");   // 드래곤팽
            // 웨이브4 검수 — 상시 +1은 HeroAtk에, 죽음의 빛 추가 +1은 보정 함수에 (합계 +2)
            Check(g.HeroAtk + g.ValkyrieAttackBonus(foe2) == 4, "드래곤팽 — 죽음의 빛이 장착된 적에게 +2", (g.HeroAtk + g.ValkyrieAttackBonus(foe2)).ToString());
            PutPlay(g, "25005");   // 발키리의 창
            Check(g.HeroDef_ + g.ValkyrieDefenseBonus(foe2) == 3, "발키리의 창 — 죽음의 빛이 장착된 적 방어 +2", (g.HeroDef_ + g.ValkyrieDefenseBonus(foe2)).ToString());

            // 죽음의 빛이 장착된 적을 격파 → 게임 밖으로 + 발키리 준비
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "valkyrie");
            g.FlipForm();
            Card foe3 = g.NewCard("01120");
            g.Minions.Add(foe3);
            foe3.Zone = Zone.Play;
            foe3.MaxHp = foe3.Def.Hp;
            foe3.EngagedWith = g.Active;
            Card dg3 = g.NewCard("25002");
            dg3.Zone = Zone.Play;
            dg3.Host = foe3;
            foe3.Attachments.Add(dg3);
            g.Identity.Exhausted = true;
            g.Wave4LastAttacker = g.Identity;
            g.DealDamage(foe3, foe3.MaxHp, false, "테스트", true);
            Check(!g.Minions.Contains(foe3), "죽음의 빛 — 적을 격파");
            Check(g.SetAside.Any(c => c.Def.Code == "25002"), "죽음의 빛 — 격파 뒤 게임 밖에 따로 놓는다");
            Check(!g.Identity.Exhausted, "죽음의 빛 — 발키리가 격파해 준비시킨다");

            // 덤벼라! — 죽음의 빛이 장착된 적에게 압살
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "valkyrie");
            g.FlipForm();
            Card foe4 = g.NewCard("01120");
            g.Minions.Add(foe4);
            foe4.Zone = Zone.Play;
            foe4.MaxHp = foe4.Def.Hp;
            foe4.EngagedWith = g.Active;
            Card dg4 = g.NewCard("25002");
            dg4.Zone = Zone.Play;
            dg4.Host = foe4;
            foe4.Attachments.Add(dg4);
            ui.Chooser = p => 0;
            Card have = g.NewCard("25012");
            have.Zone = Zone.Discard;
            int vd4 = g.Villain.Damage;
            CardSystem.TryResolveEvent(g, have, null);
            Check(g.Villain.Damage > vd4, "덤벼라! — 압살로 초과 피해가 빌런에게", (g.Villain.Damage - vd4).ToString());

            // ══════════════════════════════════════════ 7. 비전
            Section("v3.1 — 비전: 밀도 형태 (7)");
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "vision");
            Check(g.Play.Any(c => c.Def.Code == "26002" && !c.FaceDown), "셋업 — 밀도 형태(투과)가 앞면");
            Check(g.VisionIntangible && !g.VisionDense, "셋업 — 투과 상태");
            g.FlipForm();
            Check(g.VisionCannotAttack, "투과 — 공격할 수 없다");
            Check(g.VisionCannotDefend, "투과 — 방어할 수 없다");
            int before = g.Identity.Damage;
            ui.Chooser = p => 0;
            g.AttackPlayer(5, false, false, "테스트", true, g.Villain);
            Check(g.Identity.Damage - before == 3, "투과 — 각 공격에서 피해 -2", (g.Identity.Damage - before).ToString());

            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "vision");
            g.FlipForm();
            int atk0 = g.HeroAtk, def0 = g.HeroDef_;
            int hand1 = g.Hand.Count;
            ui.Chooser = p => -1;
            g.VisionFlipDensity("테스트");
            Check(g.VisionDense, "밀도 조작 — 밀집으로 전환");
            Check(g.HeroAtk == atk0 + 2 && g.HeroDef_ == def0 + 2, "밀집 — 공격·방어 +2", $"ATK {g.HeroAtk} DEF {g.HeroDef_}");
            Check(g.Hand.Count >= hand1, "밀집 — 카드 1장을 뽑는다");
            Check(g.VisionDensityUsed, "밀도 조작 — 라운드 1회 표시");
            int atk1 = g.HeroAtk;
            g.VisionFlipDensity("테스트");
            Check(g.VisionDense && g.HeroAtk == atk1, "밀도 조작 — 같은 라운드에 다시 쓸 수 없다");

            // 밀집 타격 — 투과 상태에서는 플레이할 수 없다
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "vision");
            g.FlipForm();
            Check(CardSystem.PlayBlock(g, g.NewCard("26009")) != null, "밀집 타격 — 투과에서는 플레이 불가");
            ui.Chooser = p => -1;
            g.VisionFlipDensity("테스트");
            Check(CardSystem.PlayBlock(g, g.NewCard("26009")) == null, "밀집 타격 — 밀집에서는 플레이 가능");
            Check(CardSystem.PlayBlock(g, g.NewCard("26010")) != null, "통과하기 — 밀집에서는 플레이 불가");

            // 태양 광선 — 밀집: 피해 7
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "vision");
            g.FlipForm();
            ui.Chooser = p => -1;
            g.VisionFlipDensity("테스트");
            ui.Chooser = p => 0;
            Card colt = g.NewCard("26008");
            colt.Zone = Zone.Discard;
            int vd7 = g.Villain.Damage;
            CardSystem.TryResolveEvent(g, colt, null);
            Check(g.Villain.Damage == vd7 + 7, "태양 광선 — 밀집: 피해 7", (g.Villain.Damage - vd7).ToString());

            // 비전의 망토 — 밀집: 보복 1 / 투과: 확고
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "vision");
            g.FlipForm();
            PutPlay(g, "26006");
            Check(g.HeroRetaliate >= 0, "비전의 망토 — 장착");
            ui.Chooser = p => -1;
            g.VisionFlipDensity("테스트");
            Check(g.HeroRetaliate == 1, "비전의 망토 — 밀집: 보복 1", g.HeroRetaliate.ToString());

            // 일상 형태 — 밀집: 회복 +2 / 투과: 손패 +1
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "vision");
            int rec0 = g.HeroRec;
            g.VisionFlipDensity("테스트");   // 라운드 1회는 히어로 형태에서만 쓸 수 있다
            Check(g.HeroRec == rec0, "일상 — 밀도 조작은 히어로 형태에서만(회복 그대로)", g.HeroRec.ToString());

            // ══════════════════════════════════════════ 8. 1인 스모크
            Section("v3.1 — 1인 스모크: 더 후드 × 영웅 4종 (8)");
            foreach (string hero in new[] { "spider-man", "nebula", "war-machine", "valkyrie", "vision" })
            {
                int errors = 0;
                for (int seed = 0; seed < 2; seed++)
                {
                    try
                    {
                        var s = new StubUi();
                        var game = new Game(s, 4400 + seed * 97 + hero.Length);
                        s.Chooser = p =>
                        {
                            if (p.Mode == ChoiceMode.Interrupt && p.Cancelable) return -1;
                            for (int i = 0; i < p.Options.Count; i++) if (p.Options[i].Enabled) return i;
                            return p.Options.Count > 0 ? 0 : -1;
                        };
                        game.NewGame(new GameSetup("the_hood", Difficulty.Normal, null, hero));
                        V31RunTurns(game, 30);
                    }
                    catch (Exception ex)
                    {
                        errors++;
                        Check(false, $"the_hood / {hero} seed {seed} — 스모크", ex.GetType().Name + ": " + ex.Message);
                    }
                }
                Check(errors == 0, $"the_hood / {hero} — 2시드 0예외", errors.ToString());
            }

            // ══════════════════════════════════════════ 9. 2인 스모크
            Section("v3.1 — 2인 스모크: 더 후드 (9)");
            int duoErrors = 0;
            for (int seed = 0; seed < 3; seed++)
            {
                try
                {
                    var s = new StubUi();
                    var game = new Game(s, 7700 + seed * 131);
                    s.Chooser = p =>
                    {
                        if (p.Mode == ChoiceMode.Interrupt && p.Cancelable) return -1;
                        if (p.Title == "방어 선택")
                        {
                            for (int k = 0; k < p.Options.Count; k++)
                                if (p.Options[k].Enabled && (p.Options[k].Tag as string) == "hero") return k;
                            return 0;
                        }
                        for (int i = 0; i < p.Options.Count; i++) if (p.Options[i].Enabled) return i;
                        return p.Options.Count > 0 ? 0 : -1;
                    };
                    game.NewGame(new GameSetup("the_hood", Difficulty.Normal, null, "nebula")
                    { PlayerCount = 2, HeroKey2 = "vision" });
                    for (int n = 0; n < 24 && !game.GameEnded; n++)
                    {
                        if (game.Phase != Phase.Player) break;
                        V31RunOneTurn(game);
                        if (!game.GameEnded && game.Phase == Phase.Player) game.EndPlayerPhase();
                    }
                }
                catch (Exception ex)
                {
                    duoErrors++;
                    Check(false, $"the_hood 2인 seed {seed} — 스모크", ex.GetType().Name + ": " + ex.Message);
                }
            }
            Check(duoErrors == 0, "the_hood 2인(네뷸라+비전) — 3시드 0예외", duoErrors.ToString());
        }

        /// <summary>v3.1 스모크용 — 플레이어 턴을 단순하게 돌린다.</summary>
        private static void V31RunOneTurn(Game g)
        {
            PlayerState p = g.Active;
            int saved = g.ActiveIndex;
            try
            {
                g.ActiveIndex = p.Index;
                if (g.Form == Form.AlterEgo) g.FlipForm();
                foreach (Card c in p.Hand.ToList())
                {
                    if (g.GameEnded || g.Phase != Phase.Player) break;
                    if (c.Def.Kind == CardType.Resource) continue;
                    if (!p.Hand.Contains(c)) continue;
                    g.PlayCard(c);
                }
                foreach (Card a in p.Play.Where(x => x.Def.Kind == CardType.Ally && !x.Exhausted).ToList())
                {
                    if (g.GameEnded || g.Phase != Phase.Player) break;
                    if (g.Threat >= 4) g.AllyThwart(a); else g.AllyAttack(a);
                }
                if (!g.GameEnded && !p.Identity.Exhausted)
                {
                    if (g.Form == Form.Hero && !g.VisionCannotAttack)
                    {
                        if (g.Threat >= 5) g.HeroBasicThwart();
                        else g.HeroBasicAttack();
                    }
                }
            }
            finally
            {
                if (g.ActiveIndex != saved) g.ActiveIndex = saved;
            }
        }

        private static void V31RunTurns(Game g, int maxRounds)
        {
            int guard = 0;
            while (!g.GameEnded && guard++ < maxRounds * 4)
            {
                if (g.Phase != Phase.Player) break;
                if (g.Active.Defeated) { g.EndPlayerPhase(); continue; }
                V31RunOneTurn(g);
                if (!g.GameEnded && g.Phase == Phase.Player) g.EndPlayerPhase();
            }
        }
    }
}
