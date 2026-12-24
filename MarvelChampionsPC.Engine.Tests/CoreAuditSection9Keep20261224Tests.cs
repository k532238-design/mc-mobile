using System;
using System.Linq;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>
    /// 2026-12-24 전수조사 구간 9(렉킹 크루) 확정 오류 6묶음 킵 수정 회귀 테스트.
    /// </summary>
    public static partial class Program
    {
        private static void CoreAuditSection9Keep20261224(StubUi ui)
        {
            Section("전수조사 구간9 후속 킵 (2026-12-24)");
            ui.MultiChooser = null;
            ui.PayOverride = null;

            // 1. 감옥의 혼란(07011) — 마지막 업그레이드를 버리면 쇄도(공식 재정)
            {
                Game g = NewSetup(ui, "wrecking_crew", Difficulty.Normal, "", "spider-man");
                g.Play.Clear();
                Card up = g.NewCard("03009"); up.Zone = Zone.Play; g.Play.Add(up);
                int facedown = g.Active.FacedownEncounters.Count;
                ui.Chooser = p => 0;   // 업그레이드 버리기 선택
                g.ResolveEncounter(g.NewCard("07011"));
                Check(!g.Play.Contains(up) && g.Active.FacedownEncounters.Count == facedown + 1,
                    "감옥의 혼란: 마지막 업그레이드를 버리면 쇄도",
                    facedown + "→" + g.Active.FacedownEncounters.Count);

                // 업그레이드가 남아 있으면 쇄도 없음
                Game g2 = NewSetup(ui, "wrecking_crew", Difficulty.Normal, "", "spider-man");
                g2.Play.Clear();
                foreach (string code in new[] { "03009", "01017" })
                {
                    Card u = g2.NewCard(code); u.Zone = Zone.Play; g2.Play.Add(u);
                }
                int facedown2 = g2.Active.FacedownEncounters.Count;
                ui.Chooser = p => 0;
                g2.ResolveEncounter(g2.NewCard("07011"));
                Check(g2.Active.FacedownEncounters.Count == facedown2,
                    "감옥의 혼란: 업그레이드가 남으면 쇄도 없음");
            }

            // 2. 경호(07008) — 보드 직접 클릭으로 비활성 빌런도 공격 불가(공식 재정)
            {
                Game g = NewSetup(ui, "wrecking_crew", Difficulty.Normal, "", "spider-man");
                g.Form = Form.Hero;
                Card guard = g.NewCard("07008");
                guard.Zone = Zone.Play; guard.EngagedWith = g.Active; guard.MaxHp = guard.Def.Hp;
                g.Minions.Add(guard);
                Card nonActive = g.CrewVillains[3];   // 불도저(비활성)
                ui.Chooser = p => 0;
                g.HeroAttackTarget(nonActive);
                Check(nonActive.Damage == 0 && !g.Identity.Exhausted,
                    "경호: 히어로 직접 클릭으로 비활성 빌런 공격 불가");

                Card ally = g.NewCard("01083");
                ally.Zone = Zone.Play; ally.MaxHp = ally.Def.Hp; g.Play.Add(ally);
                g.AllyAttack(ally, nonActive);
                Check(nonActive.Damage == 0 && !ally.Exhausted,
                    "경호: 동료 직접 클릭으로 비활성 빌런 공격 불가");
            }

            // 3. 크루 부가 음모 — 위협 0이어도 격파 훅(미행) 미발동(공식 재정)
            {
                Game g = NewSetup(ui, "wrecking_crew", Difficulty.Normal, "", "spider-man");
                Card scheme = g.CrewSchemes[0];
                Card followed = g.NewCard("03032");
                followed.Host = scheme;
                scheme.Attachments.Add(followed);
                scheme.Threat = 1;
                ui.Chooser = p => 0;
                g.RemoveThreat(scheme, 1, "테스트");
                Check(scheme.Threat == 0 && g.SideSchemes.Contains(scheme) &&
                      scheme.Attachments.Contains(followed),
                    "크루 부가 음모: 위협 0이어도 격파되지 않고 미행도 발동하지 않음");
            }

            // 4. 탈옥 셋업 — 영웅 의무 카드는 조우 덱에 섞이지 않음(삽입물)
            {
                Game g = NewSetup(ui, "wrecking_crew", Difficulty.Normal, "", "thor");
                var allEncounter = g.EncounterDeck.Concat(g.CrewInactiveDeckCards()).ToList();
                Check(!allEncounter.Any(c => c.Def.Kind == CardType.Obligation) &&
                      g.SetAside.Any(c => c.Def.Code == "06026") && allEncounter.Count == 60,
                    "탈옥 셋업: 의무 카드 제외, 조우 덱 총 60장",
                    "encounter=" + allEncounter.Count);

                Game g2 = NewDuo(ui, "wrecking_crew", Difficulty.Normal, "", "thor", "she-hulk");
                var all2 = g2.EncounterDeck.Concat(g2.CrewInactiveDeckCards()).ToList();
                Check(!all2.Any(c => c.Def.Kind == CardType.Obligation) && all2.Count == 60,
                    "탈옥 셋업(2인): 의무 카드 2장 모두 제외, 조우 덱 총 60장",
                    "encounter=" + all2.Count);
            }

            // 5. 번개 폭발(07030) — "이 공격"의 방어 여부만 본다
            {
                // 기절이라 공격이 없으면 이전 공격의 잔존 값으로 위협을 놓지 않는다
                Game g = NewSetup(ui, "wrecking_crew", Difficulty.Normal, "", "spider-man");
                g.Form = Form.Hero;
                Card thunder = g.CrewVillains[1];
                thunder.Status |= Status.Stunned;
                g.LastAttackUndefended = true;   // 이전 공격 잔존 값
                int threat = g.CrewSchemes[1].Threat;
                ui.Chooser = p => 0;
                g.ResolveEncounter(g.NewCard("07030"));
                Check(g.CrewSchemes[1].Threat == threat,
                    "번개 폭발: 기절로 공격이 없으면 위협 없음");

                // 본 공격은 방어했는데 탈옥수(07024) 부스트 후속 공격이 무방비여도 위협 없음
                Game g2 = NewSetup(ui, "wrecking_crew", Difficulty.Normal, "", "spider-man");
                g2.Form = Form.Hero;
                g2.SetActiveCrew(1, "테스트");
                g2.EncounterDeck[0] = g2.NewCard("07024");   // 탈옥수 ★부스트 → 후속 공격
                int threat2 = g2.CrewSchemes[1].Threat;
                int defensePrompts = 0;
                ui.Chooser = p =>
                {
                    if (p.Mode == ChoiceMode.Defense)
                    {
                        defensePrompts++;
                        return p.IndexOfTag(defensePrompts == 1 ? "hero" : "none");
                    }
                    return -1;   // 스파이더센스 등 공격 취소 난입 거절
                };
                g2.ResolveEncounter(g2.NewCard("07030"));
                Check(g2.CrewSchemes[1].Threat == threat2 && defensePrompts >= 2,
                    "번개 폭발: 본 공격을 방어했으면 후속 공격이 무방비여도 위협 없음",
                    threat2 + "→" + g2.CrewSchemes[1].Threat + ", defensePrompts=" + defensePrompts);

                // 본 공격이 방어되지 않으면 위협 3
                Game g3 = NewSetup(ui, "wrecking_crew", Difficulty.Normal, "", "spider-man");
                g3.Form = Form.Hero;
                g3.SetActiveCrew(1, "테스트");
                g3.EncounterDeck[0] = g3.NewCard("07027");   // 에너지 발사체 부스트(방어자 없음 → 무효)
                int threat3 = g3.CrewSchemes[1].Threat;
                ui.Chooser = p => p.Mode == ChoiceMode.Defense ? p.IndexOfTag("none") : -1;
                g3.ResolveEncounter(g3.NewCard("07030"));
                Check(g3.CrewSchemes[1].Threat == threat3 + 3,
                    "번개 폭발: 방어되지 않은 공격이면 부가 음모 위협 3",
                    threat3 + "→" + g3.CrewSchemes[1].Threat);
            }

            // 6. 도발(07035) — (attack) 능력으로 파일드라이버를 공격한 뒤에도 반응 제시
            {
                Game g = NewSetup(ui, "wrecking_crew", Difficulty.Normal, "", "spider-man");
                g.Form = Form.Hero;
                Card taunt = g.NewCard("07035");
                g.AttachWreckingCrew(taunt);
                Card pile = g.CrewVillains.First(v => v.Attachments.Any(a => a.Def.Code == "07035"));
                foreach (Card c in g.Hand.ToList()) g.DiscardFromHand(c);
                for (int i = 0; i < 2; i++)
                {
                    Card phys = g.NewCard("01083");   // 육체 자원 1개
                    phys.Zone = Zone.Hand; g.Hand.Add(phys);
                }
                Card channel = g.NewCard("01018");   // 에너지 채널 — Hero Action (attack)
                channel.Zone = Zone.Play; channel.Counters = 1; g.Play.Add(channel);
                ui.Prompts.Clear();
                ui.Pays.Clear();
                ui.Chooser = p =>
                {
                    if (p.Title == "에너지 채널") return 1;   // 방출
                    int idx = p.Options.FindIndex(o => ReferenceEquals(o.Tag, pile));
                    return idx >= 0 ? idx : 0;
                };
                g.ActivateCard(channel);
                Check(ui.Prompts.Count(p => p.PreviewCode == "07035") == 1 &&
                      !pile.Attachments.Any(a => a.Def.Code == "07035"),
                    "도발: (attack) 능력 공격 뒤 반응 창이 한 번 뜨고 버려진다",
                    "prompts=" + ui.Prompts.Count(p => p.PreviewCode == "07035"));
            }

            // 7. 기다리고 있었어!(07014) ★부스트 — 공격 피해 계산 전에 암약까지 해결
            {
                Game g = NewSetup(ui, "wrecking_crew", Difficulty.Normal, "", "spider-man");
                g.Form = Form.Hero;
                g.SetActiveCrew(0, "테스트");
                g.CrewSchemes[0].Threat = 5;
                g.CrewSchemes[1].Threat = 1;   // 썬더볼이 위협 최소
                g.CrewSchemes[2].Threat = 4;
                g.CrewSchemes[3].Threat = 4;
                g.EncounterDeck[0] = g.NewCard("07014");
                int logBefore = g.Log.Count;
                ui.Chooser = p => p.Mode == ChoiceMode.Defense ? p.IndexOfTag("none") : -1;
                g.CrewAttackFrom(0, "테스트");
                var tail = g.Log.Skip(logBefore).ToList();
                int schemeAt = tail.FindIndex(s => s.Contains("천둥벼락에 위협"));
                int damageAt = tail.FindIndex(s => s.Contains("에게 피해"));
                Check(g.ActiveCrewIndex == 1 && g.CrewSchemes[1].Threat > 1 &&
                      schemeAt >= 0 && damageAt > schemeAt,
                    "기다리고 있었어! 부스트: 피해 전에 활성 이동·암약 해결",
                    "active=" + g.ActiveCrewIndex + " threat=" + g.CrewSchemes[1].Threat +
                    " schemeAt=" + schemeAt + " damageAt=" + damageAt);
            }

            // 8. 도발(07035) 중 공중 곡예(08006) — 다른 빌런 부스트에는 사용 불가(공식 재정)
            {
                Game g = NewSetup(ui, "wrecking_crew", Difficulty.Normal, "", "bwid");
                g.Form = Form.Hero;
                g.Play.Clear();
                PutPlay(g, "08006");
                g.AttachWreckingCrew(g.NewCard("07035"));
                Card pile = g.CrewVillains.First(v => v.Attachments.Any(a => a.Def.Code == "07035"));
                int pileIndex = g.CrewVillains.IndexOf(pile);
                ui.Chooser = p => 0;

                g.SetActiveCrew(0, "테스트");   // 레커(다른 빌런)
                g.EncounterDeck[0] = g.NewCard("07035");   // 부스트 아이콘 2
                int icons = g.DrawBoostCards(1, "테스트", BoostKind.Attack, 0);
                Check(icons == 2 && g.CrewVillains[0].Damage == 0,
                    "도발 중 공중 곡예: 다른 빌런 부스트에는 제시되지 않음",
                    "icons=" + icons + " damage=" + g.CrewVillains[0].Damage);

                g.SetActiveCrew(pileIndex, "테스트");   // 파일드라이버 본인
                g.EncounterDeck[0] = g.NewCard("07035");
                int icons2 = g.DrawBoostCards(1, "테스트", BoostKind.Attack, 0);
                Check(icons2 == 0 && pile.Damage >= 2,
                    "도발 중 공중 곡예: 파일드라이버 부스트에는 사용 가능",
                    "icons=" + icons2 + " damage=" + pile.Damage);
            }
        }

        private static void CoreAuditSection9ApproxKeep20261224(StubUi ui)
        {
            Section("전수조사 구간9 근사 후속 킵 (2026-12-24)");
            ui.MultiChooser = null;
            ui.PayOverride = null;

            // 1. 탈옥·신비한 연결 — "각 부가 음모"는 크루 음모만이 아니라 전부
            {
                Game g = NewSetup(ui, "wrecking_crew", Difficulty.Normal, "", "spider-man");
                foreach (Card s in g.CrewSchemes) s.Threat = 1;
                Card extra = g.NewCard("01180");   // 하이드라 군단(크루 밖 부가 음모)
                extra.Zone = Zone.Play; extra.Threat = 0;
                g.SideSchemes.Add(extra);
                ui.Chooser = p => -1;
                g.ResolveEncounter(g.NewCard("07015"));   // 신비한 연결: 각 부가 음모 위협 2
                Check(g.CrewSchemes.All(s => s.Threat == 3) && extra.Threat == 2,
                    "신비한 연결: 크루 밖 부가 음모에도 위협 2",
                    "extra=" + extra.Threat);
                g.PlaceThreatOnEachSideScheme(1, "탈옥");
                Check(g.CrewSchemes.All(s => s.Threat == 4) && extra.Threat == 3,
                    "탈옥: 각 부가 음모 전부에 위협 1",
                    "extra=" + extra.Threat);
            }

            // 2. 황소 돌진(07055) — 방지 난입으로 줄어든 만큼만 덱 위를 버린다
            {
                Game g = NewSetup(ui, "wrecking_crew", Difficulty.Normal, "", "she-hulk");
                g.Form = Form.AlterEgo;   // 제니퍼 월터스 "이의 있습니다!" — 위협 1 방지
                g.Hand.Clear();
                int bull = g.CrewVillains.FindIndex(v => v.Def.Set == "bulldozer");
                g.SetActiveCrew(bull, "테스트");
                g.EncounterDeck[0] = g.NewCard("07008");   // 부스트 아이콘 0
                int schemeThreat = g.CrewSchemes[bull].Threat;
                ui.Chooser = p => p.PreviewCode == "01019b" ? 0 : -1;
                int placed = g.CrewSchemeOnly(bull, "황소 돌진", 2);   // 암약 1+2=3, 방지 1
                Check(placed == 2 && g.CrewSchemes[bull].Threat == schemeThreat + 2,
                    "황소 돌진: 실제로 놓인 위협 수만 돌려준다",
                    "placed=" + placed);

                Game g2 = NewSetup(ui, "wrecking_crew", Difficulty.Normal, "", "she-hulk");
                g2.Form = Form.AlterEgo;
                g2.Hand.Clear();
                int bull2 = g2.CrewVillains.FindIndex(v => v.Def.Set == "bulldozer");
                g2.SetActiveCrew(bull2, "테스트");
                g2.EncounterDeck[0] = g2.NewCard("07008");
                int discardBefore = g2.Discard.Count;
                ui.Chooser = p => p.PreviewCode == "01019b" ? 0 : -1;
                g2.ResolveEncounter(g2.NewCard("07055"));   // 암약 1, 방지 1 → 놓인 위협 0
                Check(g2.Discard.Count == discardBefore,
                    "황소 돌진: 위협이 전부 방지되면 덱 위를 버리지 않음",
                    discardBefore + "→" + g2.Discard.Count);
            }

            // 3. 일반 암약 경로 — 크루 빌런 암약 위협은 자기 부가 음모로
            {
                Game g = NewSetup(ui, "wrecking_crew", Difficulty.Normal, "", "spider-man");
                g.Hand.Clear();
                g.SetActiveCrew(0, "테스트");   // 레커 암약 2
                g.EncounterDeck[0] = g.NewCard("07008");   // 부스트 아이콘 0
                int mainThreat = g.Threat;
                g.CrewSchemes[0].Threat = 1;   // 강타자(10) 회피
                int schemeThreat = g.CrewSchemes[0].Threat;
                ui.Chooser = p => -1;
                g.W6VillainSchemesByEffect("관찰하기", 0);
                Check(g.Threat == mainThreat && g.CrewSchemes[0].Threat == schemeThreat + 2,
                    "관찰하기 등 일반 암약: 메인 음모가 아니라 자기 부가 음모로",
                    "main " + mainThreat + "→" + g.Threat +
                    ", scheme " + schemeThreat + "→" + g.CrewSchemes[0].Threat);

                g.EncounterDeck[0] = g.NewCard("07008");
                g.VillainScheming("전진");
                Check(g.Threat == mainThreat && g.CrewSchemes[0].Threat == schemeThreat + 4,
                    "전진 등 카드 효과 암약도 자기 부가 음모로",
                    "main " + mainThreat + "→" + g.Threat + ", scheme " + schemeThreat + "→" + g.CrewSchemes[0].Threat +
                    ", active=" + g.ActiveCrewIndex + ", villain=" + (g.Villain == null ? "null" : g.Villain.Def.Code));
            }

            // 4. 크루 카드 본문 무효 검사
            {
                Game g = NewSetup(ui, "wrecking_crew", Difficulty.Normal, "", "spider-man");
                g.Form = Form.Hero;
                ui.Chooser = p => -1;

                // 장착물 수치 보정·공격 뒤 반응·히어로 행동
                Card crowbar = g.NewCard("07006");
                g.AttachWreckingCrew(crowbar);
                Card wrecker = g.CrewVillains[0];
                Check(g.CrewAtk(wrecker) == wrecker.Def.Atk + 1, "쇠지렛대: 본문이 살아 있으면 공격 +1");
                g.VivianBlankedCards.Add(crowbar);
                Check(g.CrewAtk(wrecker) == wrecker.Def.Atk,
                    "쇠지렛대: 본문이 무효면 공격 보정 없음");
                g.ActivateAttachment(crowbar);
                Check(wrecker.Attachments.Contains(crowbar) && !g.Identity.Exhausted,
                    "쇠지렛대: 본문이 무효면 히어로 행동 사용 불가");
                int leastThreat = g.CrewSchemes.Min(s => s.Threat);
                g.EncounterDeck[0] = g.NewCard("07008");
                ui.Chooser = p => p.Mode == ChoiceMode.Defense ? p.IndexOfTag("none") : -1;
                g.CrewAttackFrom(0, "테스트");
                Check(g.CrewSchemes.Min(s => s.Threat) == leastThreat,
                    "쇠지렛대: 본문이 무효면 공격 뒤 위협 반응 없음");

                // 레커의 명령 암약 보정
                Card orders = g.NewCard("07007");
                g.AttachWreckingCrew(orders);
                g.VivianBlankedCards.Add(orders);
                Check(g.CrewSch(wrecker) == wrecker.Def.Sch,
                    "레커의 명령: 본문이 무효면 암약 보정 없음");

                // 부가 음모 강타자 강제 반응
                Card scheme = g.CrewSchemes[0];
                scheme.Threat = 9;
                int identityDamage = g.Identity.Damage;
                g.VivianBlankedCards.Add(scheme);
                ui.Chooser = p => -1;   // 위협 방지 난입 거절
                g.AddCrewThreat(0, 1, "테스트");
                Check(scheme.Threat == 10 && g.Identity.Damage == identityDamage,
                    "심판의 날: 본문이 무효면 강타자 강제 반응 없음",
                    "threat=" + scheme.Threat);

                // 경호 키워드
                Card guard = g.NewCard("07008");
                guard.Zone = Zone.Play; guard.EngagedWith = g.Active; guard.MaxHp = guard.Def.Hp;
                g.Minions.Add(guard);
                Check(g.MinionHasGuard(guard), "타락한 교도관: 본문이 살아 있으면 경호");
                g.VivianBlankedCards.Add(guard);
                Check(!g.MinionHasGuard(guard), "타락한 교도관: 본문이 무효면 경호 없음");

                // 도발 공격 제한·반응
                Card taunt = g.NewCard("07035");
                g.AttachWreckingCrew(taunt);
                Card pile = g.CrewVillains.First(v => v.Attachments.Any(a => a.Def.Code == "07035"));
                Check(g.CrewAttackBlocked(g.CrewVillains[0], true),
                    "도발: 본문이 살아 있으면 다른 빌런 공격 불가");
                g.VivianBlankedCards.Add(taunt);
                Check(!g.CrewAttackBlocked(g.CrewVillains[0], true) &&
                      !g.OfferCrewTauntsResponse(new System.Collections.Generic.List<Card> { pile }),
                    "도발: 본문이 무효면 공격 제한·반응 없음");

                // 인질 저지 차단
                Game g2 = NewSetup(ui, "wrecking_crew", Difficulty.Normal, "", "spider-man");
                Card hostage = g2.NewCard("07005");
                g2.AttachWreckingCrew(hostage);
                Card hostScheme = g2.CrewSchemes[g2.ActiveCrewIndex];
                hostScheme.Threat = 3;
                ui.Chooser = p => -1;
                g2.RemoveThreat(hostScheme, 1, "테스트", ThreatRemovalSource.HeroThwart);
                Check(hostScheme.Threat == 3, "인질: 본문이 살아 있으면 저지로 제거 불가");
                g2.VivianBlankedCards.Add(hostage);
                g2.RemoveThreat(hostScheme, 1, "테스트", ThreatRemovalSource.HeroThwart);
                Check(hostScheme.Threat == 2, "인질: 본문이 무효면 저지로 제거 가능");
            }

            // 5. 익스트림 난이도 — A 아래 B, A 격파 후 B 등장, 부가 음모 유지, 기록 제외
            {
                Game g = NewSetup(ui, "wrecking_crew", Difficulty.Extreme, "", "spider-man");
                Check(g.CrewVillains.Select(v => v.Def.Code).SequenceEqual(
                        new[] { "07002", "07017", "07032", "07046" }) &&
                      g.CrewUnderVillains.Select(v => v == null ? "" : v.Def.Code).SequenceEqual(
                        new[] { "07003", "07018", "07033", "07047" }),
                    "익스트림: A 빌런 아래 B 빌런이 놓인다");
                Card scheme = g.CrewSchemes[0];
                scheme.Threat = 5;
                Card a = g.CrewVillains[0];
                g.CrewVillainDefeated(a);
                Check(!g.GameEnded && g.CrewVillains.Count == 4 &&
                      g.CrewVillains[0].Def.Code == "07003" && g.Villain == g.CrewVillains[0] &&
                      g.CrewUnderVillains[0] == null &&
                      g.CrewSchemes[0] == scheme && scheme.Threat == 5 && g.SideSchemes.Contains(scheme),
                    "익스트림: A 격파 후 B 등장, 부가 음모·위협 유지");
                g.CrewVillainDefeated(g.CrewVillains[0]);
                Check(g.CrewVillains.Count == 3 && !g.SideSchemes.Contains(scheme),
                    "익스트림: B까지 격파하면 부가 음모 제거");
                int guard = 0;
                while (!g.GameEnded && g.CrewVillains.Count > 0 && guard++ < 12)
                    g.CrewVillainDefeated(g.CrewVillains[0]);
                Check(g.PlayerWon, "익스트림: 여덟 명 모두 격파하면 승리");

                var prog = new Progress(new ProgressData()) { AutoSave = false };
                prog.ApplyVictory("spider-man", "wrecking_crew", Difficulty.Extreme, 7);
                prog.RecordClearOnly("captain-marvel", "wrecking_crew", Difficulty.Extreme, 7);
                ScenarioClearRecord rec = prog.FindRecord("spider-man", "wrecking_crew");
                ScenarioClearRecord rec2 = prog.FindRecord("captain-marvel", "wrecking_crew");
                Check((rec == null || (!rec.Normal && !rec.Expert && rec.NormalBestTurns == 0 && rec.ExpertBestTurns == 0)) &&
                      (rec2 == null || (!rec2.Normal && !rec2.Expert)),
                    "익스트림: 클리어 기록에서 제외");
            }
        }
    }
}
