using System;
using System.Collections.Generic;
using System.Linq;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>전수조사 구간 22 재검수 구멍 수정 묶음 C (2026-12-24) — P2·P3·A5·A7.</summary>
    public static partial class Program
    {
        private static void CoreAuditSection22Verify20261224C(StubUi ui)
        {
            Section("전수조사 구간22 재검수 묶음 C (2026-12-24)");
            ui.MultiChooser = null; ui.PayOverride = null;
            ui.Chooser = p => p.Cancelable ? -1 : 0;

            // ── P2 — 47028 뮤턴트 소동: 첫 선택 후보에서 유일한 [[엑스맨]]인 겸용 동료를 뺀다.
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
                g.Form = Form.Hero;
                Card dual = g.NewCard("47011"); dual.GrantedTraits.Add("X-Force");   // [[엑스맨]]+[[엑스포스]]
                Card xf1 = g.NewCard("40050"); Card xf2 = g.NewCard("41013");        // [[엑스포스]]만
                foreach (Card c in new[] { dual, xf1, xf2 })
                { c.Zone = Zone.Play; c.Owner = g.Active; g.Play.Add(c); }
                ui.Prompts.Clear(); ui.Chooser = p => 0;
                g.W84MutantMayhem();
                ChoicePrompt first = ui.Prompts.FirstOrDefault(p => p.Title.Contains("뮤턴트 소동"));
                Check(first != null && first.Options.Count == 2
                        && !first.Options.Any(o => (o.Tag as Card) == dual),
                    "구간22C P2 47028 — 첫 선택 후보에 유일한 엑스맨 겸용 동료 없음");
                Check(g.Play.Contains(dual) && g.Play.Contains(xf1) && g.Play.Contains(xf2),
                    "구간22C P2 47028 — 서로 다른 2명이 되돌아와 다시 플레이됨");
            }

            // ── P2 — 47029 봉사와 보호: 같은 막다른 선택 방지, 서로 다른 2명 소진 유지.
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
                g.Form = Form.Hero;
                Card dual = g.NewCard("47011"); dual.GrantedTraits.Add("X-Force");
                Card xf1 = g.NewCard("40050"); Card xf2 = g.NewCard("41013");
                foreach (Card c in new[] { dual, xf1, xf2 })
                { c.Zone = Zone.Play; c.Owner = g.Active; g.Play.Add(c); }
                g.Hand.Clear();
                g.Hand.Add(g.NewCard("47029"));
                g.Hand.Add(g.NewCard("47028")); g.Hand.Add(g.NewCard("47028"));   // 비용 자원
                ui.Prompts.Clear(); ui.Chooser = p => 0;
                int left = g.W84ServeAndProtect(2);
                ChoicePrompt pick = ui.Prompts.FirstOrDefault(p => p.Title.Contains("봉사와 보호 —"));
                Check(pick != null && pick.Options.Count == 2
                        && !pick.Options.Any(o => (o.Tag as Card) == dual),
                    "구간22C P2 47029 — 첫 선택 후보에 유일한 엑스맨 겸용 캐릭터 없음");
                Check(left == 0 && dual.Exhausted && dual.Tough
                        && xf1.Exhausted && xf1.Tough && !xf2.Exhausted,
                    "구간22C P2 47029 — 위협 방지 + 서로 다른 2명 소진·강인함");
            }

            // ── P3 — 40007 그레이몰킨: 서포트 준비 추가 비용(50174)을 거친다.
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
                Card gray = g.NewCard("40007");
                gray.Zone = Zone.Play; gray.Owner = g.Active; gray.Exhausted = true; g.Play.Add(gray);
                Card undermine = g.NewCard("50174");
                undermine.Zone = Zone.Play; g.SideSchemes.Add(undermine);
                g.Hand.Clear();
                ui.Chooser = p => 0;
                // 추가 비용 지불을 거부하면 준비되지 않는다(반응 창은 지나간다).
                ui.PayOverride = r => new PaymentResult { Cancelled = true };
                g.W71AfterSideSchemeDefeated(g.NewCard("01125"));
                Check(gray.Exhausted,
                    "구간22C P3 40007 — 추가 비용 거부하면 그레이몰킨 준비 안 됨");
                ui.PayOverride = null;
                g.SideSchemes.Remove(undermine);
                g.W71AfterSideSchemeDefeated(g.NewCard("01125"));
                Check(!gray.Exhausted,
                    "구간22C P3 40007 — 차단·추가 비용 없으면 준비됨");
            }

            // ── P3 — 14009 마찰 저항: TryReady 경유(준비 차단 적용).
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "quicksilver");
                g.Form = Form.Hero;
                Card fr = g.NewCard("14009");
                fr.Zone = Zone.Play; fr.Owner = g.Active; fr.Exhausted = true; g.Play.Add(fr);
                ui.Chooser = p => 0;
                g.Identity.Exhausted = true;
                g.TryReady(g.Identity, "테스트");
                Check(!fr.Exhausted,
                    "구간22C P3 14009 — 퀵실버 준비 뒤 마찰 저항 준비됨");
                fr.Exhausted = true; fr.CannotReady = true;
                g.Identity.Exhausted = true;
                g.TryReady(g.Identity, "테스트");
                Check(fr.Exhausted,
                    "구간22C P3 14009 — 준비 차단이면 마찰 저항 준비 안 됨");
            }

            // ── A5 — 장착물 체력 보정은 본문 무효면 사라진다(동료 기준).
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
                foreach (var (code, bonus) in new[] { ("22035", 1), ("42032", 1), ("45015", 2), ("45176", 1), ("62037", 1) })
                {
                    Card ally = g.NewCard("04032");   // 체력 3
                    Card att = g.NewCard(code);
                    att.Host = ally; ally.Attachments.Add(att);
                    Check(ally.MaxHp == 3 + bonus,
                        $"구간22C A5 {code} — 장착 체력 +{bonus}");
                    g.VivianBlankedCards.Add(att);
                    Check(ally.MaxHp == 3,
                        $"구간22C A5 {code} — 본문 무효면 체력 보정 없음");
                    g.VivianBlankedCards.Clear();
                }
                // 뒷면 장착물도 보정 없음(자리 통일).
                Card ally2 = g.NewCard("04032");
                Card facedown = g.NewCard("22035"); facedown.FaceDown = true;
                facedown.Host = ally2; ally2.Attachments.Add(facedown);
                Check(ally2.MaxHp == 3,
                    "구간22C A5 22035 — 뒷면이면 체력 보정 없음");
            }

            // ── A5 — 소유자 없는 조우 장착물(45066·인쇄 Hp 13029)도 본문 무효면 보정 없음.
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
                Card minion = g.NewCard("01130");   // 체력 6, 소유자 없음
                Card att = g.NewCard("45066");
                att.Host = minion; minion.Attachments.Add(att);
                Check(minion.Owner == null && att.Owner == null && minion.MaxHp == 8,
                    "구간22C A5 45066 — 소유자 없어도 체력 +2");
                g.VivianBlankedCards.Add(att);
                Check(minion.MaxHp == 6,
                    "구간22C A5 45066 — 본문 무효면 체력 보정 없음");
                g.VivianBlankedCards.Clear();

                int villainBase = g.Villain.MaxHp;
                Card armor = g.NewCard("13029");   // 인쇄 Hp +4
                armor.Host = g.Villain; g.Villain.Attachments.Add(armor);
                Check(armor.Owner == null && g.Villain.MaxHp == villainBase + 4,
                    "구간22C A5 13029 — 인쇄 Hp 장착물 체력 +4");
                g.VivianBlankedCards.Add(armor);
                Check(g.Villain.MaxHp == villainBase,
                    "구간22C A5 13029 — 본문 무효면 인쇄 Hp 보정 없음");
                g.VivianBlankedCards.Clear();
            }

            // ── A5 — 아이덴티티: RecalcIdentity와 게터 이중 계산 없음 + 유효 최대치 판정.
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
                g.RecalcIdentity();
                int before = g.Identity.MaxHp;
                Card att = g.NewCard("22035");
                att.Host = g.Identity; att.Owner = g.Active; g.Identity.Attachments.Add(att);
                g.RecalcIdentity();
                Check(g.Identity.MaxHp == before + 1,
                    "구간22C A5 22035 아이덴티티 — 재계산해도 +1만(이중 없음)");
                g.Identity.Damage = before;   // 기본값과 같지만 유효 최대치는 before+1
                g.RecalcIdentity();
                Check(!g.GameEnded && g.Identity.Damage == before,
                    "구간22C A5 아이덴티티 — 유효 최대치 기준이라 쓰러지지 않음");
                g.Identity.Damage = 0;
                g.VivianBlankedCards.Add(att);
                g.RecalcIdentity();
                Check(g.Identity.MaxHp == before,
                    "구간22C A5 22035 아이덴티티 — 본문 무효면 재계산에서도 보정 없음");
                g.VivianBlankedCards.Clear();
                g.Identity.Attachments.Remove(att);

                Card belt = g.NewCard("62037");
                belt.Host = g.Identity; belt.Owner = g.Active; g.Identity.Attachments.Add(belt);
                g.RecalcIdentity();
                Check(g.Identity.MaxHp == before + 1,
                    "구간22C A5 62037 아이덴티티 — RecalcIdentity 몫 +1만(이중 없음)");
                g.VivianBlankedCards.Add(belt);
                g.RecalcIdentity();
                Check(g.Identity.MaxHp == before,
                    "구간22C A5 62037 아이덴티티 — 본문 무효면 보정 없음");
                g.VivianBlankedCards.Clear();
            }

            // ── A5 — 동료 재계산 격파 판정도 게터 보정 포함 유효 최대치 기준.
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
                ui.Chooser = p => p.Cancelable ? -1 : 0;
                Card ally = g.NewCard("04032");   // 체력 3
                ally.Zone = Zone.Play; ally.Owner = g.Active; g.Play.Add(ally);
                Card att = g.NewCard("22035");
                att.Host = ally; att.Owner = g.Active; ally.Attachments.Add(att);
                ally.Damage = 3;   // 유효 최대치 4 — 살아 있어야 한다
                g.RefreshGrantedTraits();
                Check(g.Play.Contains(ally) && ally.Damage == 3,
                    "구간22C A5 동료 재계산 — 게터 보정 포함 유효 최대치라 격파 안 됨");
                g.VivianBlankedCards.Add(att);   // 유효 최대치 3으로 줄어 격파
                g.RefreshGrantedTraits();
                Check(!g.Play.Contains(ally),
                    "구간22C A5 동료 재계산 — 본문 무효로 최대치가 줄면 격파");
                g.VivianBlankedCards.Clear();
            }

            // ── A7 — 코스모: 환경·플레이어 부가 음모 선택지 + 덱 창 미리보기 코드.
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "nebula");
                Card cosmo = g.NewCard("22020");
                cosmo.Zone = Zone.Play; cosmo.Owner = g.Active; g.Play.Add(cosmo);
                Card env = g.NewCard("01140");   // 환경
                env.Zone = Zone.EncounterDeck; g.EncounterDeck.Insert(0, env);
                ui.Prompts.Clear();
                ui.Chooser = p =>
                {
                    int i = p.Options.FindIndex(o => o.Label == "환경");
                    if (i >= 0) return i;
                    i = p.Options.FindIndex(o => o.Label.Contains("조우 덱"));
                    return i >= 0 ? i : 0;
                };
                bool prevented = g.Wave3OfferCosmo(cosmo);
                Check(ui.Prompts.Count >= 1
                        && ui.Prompts[0].Options.Any(o => o.Label == "환경")
                        && ui.Prompts[0].Options.Any(o => o.Label == "플레이어 부가 음모"),
                    "구간22C A7 코스모 — 환경·플레이어 부가 음모 선택지 있음");
                Check(prevented,
                    "구간22C A7 코스모 22020 — 환경이라 맞혀 결과 피해 방지");
                Check(ui.Prompts.Count >= 2 && ui.Prompts[1].PreviewCode == "22020",
                    "구간22C A7 코스모 22020 — 덱 선택 창 미리보기가 실제 코드");
            }
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "star-lord");
                Card cosmo = g.NewCard("17020");
                cosmo.Zone = Zone.Play; cosmo.Owner = g.Active; g.Play.Add(cosmo);
                Card pss = g.NewCard("47003");   // 플레이어 부가 음모
                pss.Zone = Zone.Deck; g.Deck.Insert(0, pss);
                ui.Prompts.Clear();
                ui.Chooser = p =>
                {
                    int i = p.Options.FindIndex(o => o.Label == "플레이어 부가 음모");
                    return i >= 0 ? i : 0;   // 덱 창은 첫 옵션(플레이어 덱)
                };
                bool prevented = g.Wave3OfferCosmo(cosmo);
                Check(prevented,
                    "구간22C A7 코스모 17020 — 플레이어 부가 음모라 맞혀 결과 피해 방지");
                Check(ui.Prompts.Count >= 2 && ui.Prompts[1].PreviewCode == "17020",
                    "구간22C A7 코스모 17020 — 덱 선택 창 미리보기가 실제 코드");
            }

            ui.Chooser = p => p.Cancelable ? -1 : 0;
        }
    }
}
