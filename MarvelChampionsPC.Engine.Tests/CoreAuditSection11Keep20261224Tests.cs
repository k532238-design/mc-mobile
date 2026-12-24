using System;
using System.Linq;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.EngineTests
{
    public static partial class Program
    {
        private static void CoreAuditSection11Keep20261224(StubUi ui)
        {
            Section("전수조사 구간11 확정 오류 킵 (2026-12-24)");
            ui.MultiChooser = null; ui.PayOverride = null;
            ui.Chooser = p => p.Cancelable ? -1 : 0;

            // 1 드롭 킥: 대상 격파돼도 뽑기
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "hulk");
                g.Form = Form.Hero;
                Card m = g.NewCard("01121"); m.Zone = Zone.Play; m.MaxHp = 3; g.Minions.Add(m);
                Card dk = GiveCard(g, "10014");
                // 육체 자원으로 지불: 손패 자원을 육체 카드로 교체
                foreach (Card c in g.Hand.Where(c => c != dk).ToList()) g.DiscardFromHand(c);
                for (int i = 0; i < 3; i++) { Card r = g.NewCard("01090"); r.Zone = Zone.Hand; g.Hand.Add(r); }
                ui.Chooser = p => { int i = p.Options.FindIndex(o => o.Tag == m); return i >= 0 ? i : (p.Cancelable ? -1 : 0); };
                int deck = g.Deck.Count;
                g.PlayCard(dk);
                Check(!g.Minions.Contains(m) && g.Deck.Count == deck - 1, "드롭 킥: 대상 격파돼도 카드 1장 뽑기", g.Deck.Count + "/" + deck);
            }
            // 2 저지 필터: 순찰 중 메인 음모 후보 제외 (10016 경로 포함 공용)
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "hulk");
                g.Form = Form.Hero; g.Threat = 3;
                Card patrol = g.NewCard("01121"); patrol.Zone = Zone.Play; patrol.EngagedWith = g.Active;
                // 순찰 특성 부여 카드가 없어 데이터 순찰 하수인 탐색
                var def = CardDatabase.All.Values.FirstOrDefault(d => d.TextEn != null && d.TextEn.Contains("Patrol") && d.Kind == CardType.Minion);
                Check(def != null, "순찰 하수인 데이터 존재");
                if (def != null)
                {
                    Card pm = g.NewCard(def.Code); pm.Zone = Zone.Play; pm.EngagedWith = g.Active; g.Minions.Add(pm);
                    ui.Prompts.Clear();
                    ui.Chooser = p => p.Cancelable ? -1 : 0;
                    g.PickSchemeForThreatRemoval(1, true);
                    Check(ui.Prompts.All(p => p.Options.All(o => o.Tag != g.MainScheme)), "저지: 순찰 중 메인 음모 후보 제외");
                }
            }
            // 3 정면 승부 경호
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "hulk");
                g.Form = Form.Hero;
                Card guard = g.NewCard("01101"); guard.Zone = Zone.Play; guard.EngagedWith = g.Active; g.Minions.Add(guard);
                Card tt = GiveCard(g, "10015");
                ui.Prompts.Clear(); ui.Chooser = p => p.Cancelable ? -1 : 0;
                g.PlayCard(tt);
                Check(ui.Prompts.Any(p => p.Title.Contains("정면 승부") && p.Options.All(o => o.Tag != g.Villain)), "정면 승부: 경호 중 빌런 후보 제외");
            }
            // 5 배너 연구소 본문 무효 자원
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "hulk");
                g.Form = Form.AlterEgo;
                Card lab = g.NewCard("10008"); lab.Zone = Zone.Play; g.Play.Add(lab);
                int rec = g.HeroRec;
                g.Wave1BlankTextThisPhase(lab);
                Check(g.HeroRec == rec - 2, "배너 연구소: 본문 무효면 REC +2 해제");
            }
            // 6 브론 선택 반응
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "hulk");
                g.Form = Form.Hero; g.Threat = 2;
                Card brawn = g.NewCard("10011"); brawn.Zone = Zone.Play; g.Play.Add(brawn);
                ui.Chooser = p => p.Title == "브론" ? 1 : (p.Cancelable ? -1 : 0);
                g.AllyAttack(brawn);
                Check(g.Threat == 2, "브론: 반응 거절 가능", g.Threat.ToString());
            }
            // 7 썬더클랩 1명만
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "hulk");
                g.Form = Form.Hero;
                for (int i = 0; i < 3; i++) { Card m = g.NewCard("01121"); m.Zone = Zone.Play; m.MaxHp = 10; g.Minions.Add(m); }
                Card tc = GiveCard(g, "10005");
                int picks = 0;
                ui.Chooser = p => { if (p.Title.Contains("썬더클랩")) { picks++; return picks == 1 ? p.Options.FindIndex(o => g.Minions.Contains(o.Tag as Card)) : -1; } return p.Cancelable ? -1 : 0; };
                g.PlayCard(tc);
                Check(g.Minions.Count(m => m.Damage == 3) == 1 && !g.Hand.Contains(tc), "썬더클랩: 1명만 고르고 종료(롤백 없음)");
            }
            // 10-15 캉 셋업·단계 끝·2B·뒷면·의무 제거
            {
                Game g = NewSetup(ui, "kang", Difficulty.Normal, "temporal", "spider-man");
                Check(!g.EncounterDeck.Any(c => c.Def.Code == g.Players[0].HeroDeck.Obligation)
                      && new[] { "11018", "11019", "11020", "11021" }.All(code =>
                          g.EncounterDeck.Concat(g.Active.FacedownEncounters).Count(c => c.Def.Code == code) == 2),
                      "캉 셋업: 영웅 의무만 제거, 캉 세트 의무 11018~11021은 조우 덱에 남음");
                Check(g.Active.FacedownEncounters.Count >= 1, "캉 1B: 조우 카드 뒷면 지급", g.Active.FacedownEncounters.Count.ToString());
                Check(g.Villain.Tough, "캉 I 강인함");
                g.Villain.Status |= Status.Stunned;
                Card att = g.NewCard("11014"); att.Zone = Zone.Play; att.Host = g.Villain; g.Villain.Attachments.Add(att);
                g.Villain.Damage = g.Villain.MaxHp; g.VillainDefeated();
                Check(g.KangDefeatPending && g.VillainStage == 0, "캉 I: 단계 끝까지 진행 대기");
                g.KangProcessPendingPhaseEnd();
                Check(g.VillainStage == 1 && !g.Villain.Stunned && g.Villain.Attachments.Count == 0, "캉 I→II: 상태·장착 승계 없음");
                Check(g.Kang2BInPlay && g.AccelTotal() == 0, "캉 2B: 가속 토큰이 3B 위협에 안 더해짐", g.AccelTotal().ToString());
                Check(g.Active.FacedownEncounters.Count >= 2, "캉 3A: 조우 카드 뒷면 지급");
            }
            // 번역 로그 이름
            Check(!System.IO.File.ReadAllText("MarvelChampionsPC.Engine/Cards/Handlers/Wave1BHandlers.cs").Contains("영감감"), "고무적인 존재감 로그 이름");

            // ── 구간11 판단 필요 8건 (2026-12-24 사용자 결정) ──
            // 판단1 고무적인 존재감: 동료 없으면 플레이 불가
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "captain-america");
                g.Form = Form.Hero;
                Card ip = GiveCard(g, "10030");
                Check(g.PlayBlockReason(ip) != null, "고무적인 존재감: 동료 없으면 플레이 불가");
                Card ally = g.NewCard("01011"); ally.Zone = Zone.Play; g.Play.Add(ally);
                Check(g.PlayBlockReason(ip) == null, "고무적인 존재감: 동료 있으면 플레이 가능");
            }
            // 판단2 어보미네이션: 간접 전환돼도 발동, 동료로 돌려지면 미발동
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "hulk");
                g.Form = Form.Hero;
                Card ab = g.NewCard("10026"); ab.Zone = Zone.Play; ab.EngagedWith = g.Active; g.Minions.Add(ab);
                Card flame = g.NewCard("24037"); flame.Zone = Zone.Play; flame.Host = ab; ab.Attachments.Add(flame);
                // 덱 맨 위를 육체 자원 카드로
                Card phys = g.NewCard("01090"); phys.Zone = Zone.Deck; g.Deck.Insert(0, phys);
                ui.Chooser = p => 0;
                int dmg = g.Identity.Damage;
                g.MinionAttack(ab, false, false);
                Check(g.Identity.Damage > dmg + 3, "어보미네이션: 간접 공격이어도 강제 반응(피해+2)", g.Identity.Damage.ToString());
            }
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "hulk");
                g.Form = Form.Hero;
                Card ab = g.NewCard("10026"); ab.Zone = Zone.Play; ab.EngagedWith = g.Active; g.Minions.Add(ab);
                Card cho = g.NewCard("59008"); cho.Zone = Zone.Play; cho.MaxHp = 20; g.Play.Add(cho);
                Card phys = g.NewCard("01090"); phys.Zone = Zone.Deck; g.Deck.Insert(0, phys);
                ui.Chooser = p => p.Cancelable ? -1 : 0;
                g.MinionAttack(ab, false, false);
                Check(g.Deck.Contains(phys), "어보미네이션: 아마데우스 조로 돌려지면 강제 반응 없음");
            }
            // 판단3 타이탄들의 충돌: 거미줄 포획으로 취소되면 쇄도
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "hulk");
                g.Form = Form.Hero;
                Card trap = g.NewCard("01009"); trap.Zone = Zone.Play; trap.Host = g.Villain; g.Villain.Attachments.Add(trap);
                g.Villain.Damage = 0;
                int facedown = g.Active.FacedownEncounters.Count;
                ui.Chooser = p => p.Cancelable ? -1 : 0;
                Card clash = g.NewCard("10028"); clash.Zone = Zone.Play;
                // 핸들러 직접 해결 (공개 경유 없이)
                new MarvelChampionsPC.Engine.Cards.Handlers.Wave1BTreachery_10028()
                    .ResolveWhenRevealed(MarvelChampionsPC.Engine.Cards.CardSystem.Runtime(g), clash);
                Check(g.Active.FacedownEncounters.Count == facedown + 1,
                    "타이탄들의 충돌: 공격 취소되면 쇄도", g.Active.FacedownEncounters.Count.ToString());
            }
            // 판단4 센트리: 조종자 기준
            {
                Game g = NewDuo(ui);
                Card sentry = g.NewCard("10012"); sentry.Zone = Zone.Play;
                g.Players[1].Play.Add(sentry);
                int p1 = g.Players[0].FacedownEncounters.Count;
                int p2 = g.Players[1].FacedownEncounters.Count;
                using (g.As(g.Players[0]))
                    new MarvelChampionsPC.Engine.Cards.Handlers.Wave1BAlly_10012()
                        .OnEnterPlay(MarvelChampionsPC.Engine.Cards.CardSystem.Runtime(g), sentry);
                Check(g.Players[0].FacedownEncounters.Count == p1 &&
                      g.Players[1].FacedownEncounters.Count == p2 + 1,
                    "센트리: 조종자(P2)가 뒷면 조우 카드 수령");
            }
            // 판단5 순경: 전면 파괴 후보 제외
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "hulk");
                g.Form = Form.Hero; g.Threat = 0;
                Card total = g.NewCard("10027"); total.Zone = Zone.Play; total.Threat = 3; g.SideSchemes.Add(total);
                Card ab = g.NewCard("10026"); ab.Zone = Zone.Play; ab.EngagedWith = g.Active; g.Minions.Add(ab);
                ui.Prompts.Clear(); ui.Chooser = p => p.Cancelable ? -1 : 0;
                Card pick = g.PickSchemeForThreatRemoval(1);
                Check(pick == null && ui.Prompts.All(p => p.Options.All(o => o.Tag != total)),
                    "순경: 어보미네이션 있으면 전면 파괴 후보 제외");
            }
            // 판단6+7 캉 2A 통일·제거 영역
            {
                Game g = NewDuo(ui);
                Card s = g.NewCard("01109"); s.Zone = Zone.Play; s.Threat = 1; g.SideSchemes.Add(s);
                g.MainAccel = 2;
                g.DuoEachPlayerMainSchemeRevealed(g.NewCard("11008a"));
                Check(g.Kang2BInPlay && g.Kang2BAccel == 3 && g.MainAccel == 0 && g.SideSchemes.Count == 0,
                    "캉 2A: 부가 음모 수만큼 2B 가속(기존 메인 가속 포함)", g.Kang2BAccel.ToString());
            }
            {
                Game g = NewSetup(ui, "kang", Difficulty.Normal, "temporal", "spider-man");
                Card kang1 = g.Villain;
                g.Villain.Damage = g.Villain.MaxHp; g.VillainDefeated(); g.KangProcessPendingPhaseEnd();
                Check(kang1.Zone == Zone.Removed && g.RemovedFromGame.Contains(kang1),
                    "캉 I: 게임에서 제거 영역(SetAside 아님)");
            }
            // 근사6 캉 3B 음모 목록 + 근사5 제거 영역
            {
                Game g = NewDuo(ui, "kang", Difficulty.Normal, "temporal", "ant-man", "ws");
                g.Villain.Damage = g.Villain.MaxHp; g.VillainDefeated(); g.KangProcessPendingPhaseEnd();
                Check(g.KangTimeSplit && g.SideSchemes.Contains(g.KangZones[0].Scheme) &&
                      g.SideSchemes.Contains(g.KangZones[1].Scheme),
                    "캉 3B: 두 시간대 모두 음모 목록에 들어감");
                // 자기 시간대 3B 중복 후보·다른 시간대 3B 후보 제외
                g.KangZones[0].Scheme.Threat = 3; g.KangZones[0].Threat = 3;
                g.KangZones[1].Scheme.Threat = 3; g.KangZones[1].Threat = 3;
                ui.Prompts.Clear(); ui.Chooser = p => p.Cancelable ? -1 : 0;
                using (g.As(g.Players[0])) g.PickSchemeForThreatRemoval(1);
                var tags = ui.Prompts.SelectMany(p => p.Options).Select(o => o.Tag).ToList();
                Check(tags.Count(t => t == g.KangZones[0].Scheme) == 1 &&
                      !tags.Contains(g.KangZones[1].Scheme),
                    "캉 3B: 자기 시간대만 후보 1회, 다른 시간대 제외");
                // 저지로 위협 0이 돼도 3B는 격파·버려지지 않는다
                using (g.As(g.Players[0])) g.RemoveThreat(g.KangZones[0].Scheme, 99, "테스트");
                Check(g.SideSchemes.Contains(g.KangZones[0].Scheme) &&
                      g.KangZones[0].Scheme.Zone == Zone.Play,
                    "캉 3B: 위협 0이어도 음모 목록에 남음");
                // 제거 영역
                Card gone = g.KangZones[1].Villain;
                g.MoveToRemovedArea(gone, "테스트");
                Check(gone.Zone == Zone.Removed && g.RemovedFromGame.Contains(gone),
                    "제거 영역: 카드가 제거 영역으로 이동");
            }
            // 판단8 헐크·브루스 배너 본문 무효
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "hulk");
                g.Form = Form.Hero;
                Card collar = g.NewCard("40092"); collar.Zone = Zone.Play; collar.Host = g.Identity;
                g.Identity.Attachments.Add(collar);
                int hand = g.Hand.Count;
                g.Wave1BEndOfPlayerPhase();
                Check(g.Hand.Count == hand, "헐크 격노: 본문 무효면 손패 안 버림");
                g.Form = Form.AlterEgo;
                int deck = g.Deck.Count;
                g.AlterEgoSpecial();
                Check(g.Deck.Count == deck, "실험 연구: 본문 무효면 사용 불가");
            }
        }
    }
}
