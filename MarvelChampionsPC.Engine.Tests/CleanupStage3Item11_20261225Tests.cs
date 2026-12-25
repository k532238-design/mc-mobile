using System;
using System.Collections.Generic;
using System.Linq;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>
    /// 정리 3단계 항목11(2026-12-25) — 근사3 헬라 부상 면 무한 체력.
    /// 종전에는 DealDamage의 NoHitPoints 분기가 일찍 반환해 피해 조정·
    /// would-take 난입·피해 후 반응·공격 기록·초과 피해 판정을 전부
    /// 건너뛰었다. 이제 일반 경로를 그대로 타고 체력 여유 계산만 무한으로
    /// 취급하며, 격파 판정 가드는 유지된다. 같은 분기를 타는 박물관 탈출
    /// 컬렉터 B면도 함께 확인한다.
    /// </summary>
    public static partial class Program
    {
        private static Card I11Attach(Game g, Card host, string code)
        {
            Card a = g.NewCard(code);
            a.Zone = Zone.Play;
            a.Host = host;
            host.Attachments.Add(a);
            return a;
        }

        private static Game I11WoundedHela(StubUi ui, string hero = "spectrum")
        {
            Game g = NewSetup(ui, "hela", Difficulty.Normal, "legions_of_hel", hero, 42);
            g.Villain.Damage = g.Villain.MaxHp;
            g.VillainDefeated();   // 오딘이 잡혀 있어 부상 면으로 뒤집힌다
            return g;
        }

        private static Game I11CollectorB(StubUi ui, string hero = "groot")
        {
            Game g = NewSetup(ui, "collector2", Difficulty.Normal, null, hero, 42);
            g.Threat = 5;   // 뒤집힐 때 위협 3 제거 뒤에도 단계 진행이 없게
            g.Villain.Damage = g.Villain.MaxHp - 1;
            g.DealDamage(g.Villain, 5, false, "항목11 테스트");
            return g;
        }

        private static void CleanupStage3Item11_20261225(StubUi ui)
        {
            Section("정리 3단계 항목11 — 헬라 무한 체력 조기 반환 제거 (2026-12-25)");
            ui.MultiChooser = null; ui.PayOverride = null;
            ui.Chooser = p => p.Title == "죽였어!" ? 0 : (p.Cancelable ? -1 : 0);

            // ── 기본: 피해 토큰은 쌓이고 격파되지 않으며, 방지 후 피해량이 기록된다
            {
                Game g = I11WoundedHela(ui);
                Check(g.MtsHelaWounded && g.Villain.NoHitPoints && g.Villain.MaxHp == 0,
                    "항목11 헬라 부상 면 셋업 — 인쇄 체력 없음", g.Villain.Def.Code);
                int before = g.Villain.Damage;
                int dealt = g.DealDamage(g.Villain, 5, false, "항목11 테스트");
                Check(dealt == 5 && g.Villain.Damage == before + 5 && !g.GameEnded,
                    "항목11 부상 면 피해 — 토큰 누적·격파 없음", "dealt=" + dealt);
                Check(g.LastDealDamagePostPrevention == 5,
                    "항목11 기록 — 방지 후 피해량 기록(종전 조기 반환은 0)",
                    g.LastDealDamagePostPrevention.ToString());
                dealt = g.DealDamage(g.Villain, 50, false, "항목11 테스트");
                Check(dealt == 50 && !g.GameEnded && g.Villain.Def.Code == "21136b",
                    "항목11 부상 면 대량 피해 — 그래도 격파되지 않음", "dealt=" + dealt);
            }

            // ── 피해 조정 훅: 티타늄 외골격(40091) 공격 최대 2점
            {
                Game g = I11WoundedHela(ui);
                I11Attach(g, g.Villain, "40091");
                int dealt = g.DealDamage(g.Villain, 5, false, "기본 공격");
                Check(dealt == 2 && g.Villain.Damage == 2,
                    "항목11 조정 훅 — 외골격 상한이 부상 면에도 적용", "dealt=" + dealt);
            }

            // ── would-take 난입: 사이오닉 역장(50117)이 대신 받는다
            {
                Game g = I11WoundedHela(ui);
                Card field = I11Attach(g, g.Villain, "50117");
                int dealt = g.DealDamage(g.Villain, 3, false, "항목11 테스트");
                Check(dealt == 0 && field.Damage == 3 && g.Villain.Damage == 0,
                    "항목11 would-take 난입 — 역장이 부상 면 피해를 대신 받음",
                    "dealt=" + dealt + " field=" + field.Damage);
            }

            // ── 피해 후 반응: 비브라늄 아머(01152) 강인함 획득 → 다음 피해는 강인함이 막음
            {
                Game g = I11WoundedHela(ui);
                I11Attach(g, g.Villain, "01152");
                int dealt = g.DealDamage(g.Villain, 3, false, "항목11 테스트");
                Check(dealt == 3 && g.Villain.Tough,
                    "항목11 피해 후 반응 — 비브라늄 아머로 강인함 획득");
                dealt = g.DealDamage(g.Villain, 4, false, "항목11 테스트");
                Check(dealt == 0 && !g.Villain.Tough && g.Villain.Damage == 3,
                    "항목11 강인함 — 정상 소모되고 피해 없음", "dealt=" + dealt);
            }

            // ── 공격 기록: [[Attack]] 이벤트 피해 대상 기록(야른비외른 판정용)
            {
                Game g = I11WoundedHela(ui);
                g.Form = Form.Hero;
                g.LastAttackEventTargets.Clear();
                g.ResolvingEventCard = g.NewCard("05031");   // 충격타 [[Attack]]
                int dealt = g.DealDamage(g.Villain, 3, false, "충격타");
                g.ResolvingEventCard = null;
                Check(dealt == 3 && g.LastAttackEventTargets.Contains(g.Villain),
                    "항목11 공격 기록 — 부상 면도 공격받은 적으로 기록", "dealt=" + dealt);
            }

            // ── 피해 후 반응(GmwAfterDamage): 쾌재(16032) 치료 + 초과 피해 아님
            {
                Game g = I11WoundedHela(ui, "rocket");
                g.Form = Form.Hero;
                g.Identity.Damage = 4;
                g.GmwSchadenfreude = true;
                int hand = g.Hand.Count;
                int dealt = g.DealDamage(g.Villain, 50, false, "항목11 테스트");
                Check(dealt == 50 && g.Identity.Damage == 2,
                    "항목11 쾌재 — 부상 면 피해 뒤 로켓 치료 2",
                    "identityDamage=" + g.Identity.Damage);
                Check(g.Hand.Count == hand && !g.GameEnded,
                    "항목11 초과 아님 — 무한 체력 대량 피해는 죽였어 드로우 없음",
                    hand + "→" + g.Hand.Count);
            }

            // ── 강인함으로 막힌 대량 피해도 초과 피해가 아니다
            {
                Game g = I11WoundedHela(ui, "rocket");
                g.Form = Form.Hero;
                g.AddStatus(g.Villain, Status.Tough, "강인함");
                int hand = g.Hand.Count;
                int dealt = g.DealDamage(g.Villain, 50, false, "항목11 테스트");
                Check(dealt == 0 && !g.Villain.Tough && g.Hand.Count == hand,
                    "항목11 강인함 초과 오발동 없음 — 막힌 피해로 죽였어 없음",
                    hand + "→" + g.Hand.Count);
            }

            // ── 박물관 탈출 컬렉터 B면 회귀: 같은 분기, 같은 훅
            {
                Game g = I11CollectorB(ui);
                Check(g.Villain.Def.Code == "16080b" && g.Villain.NoHitPoints && g.GmwInfiniteVillainHp,
                    "항목11 컬렉터 B면 셋업 — 무한 체력", g.Villain.Def.Code);
                I11Attach(g, g.Villain, "40091");
                int dealt = g.DealDamage(g.Villain, 5, false, "기본 공격");
                Check(dealt == 2 && g.Villain.Damage == 2,
                    "항목11 컬렉터 조정 훅 — 외골격 상한 적용", "dealt=" + dealt);
                g.Villain.Attachments.RemoveAll(a => a.Def.Code == "40091");
                I11Attach(g, g.Villain, "01152");
                dealt = g.DealDamage(g.Villain, 3, false, "항목11 테스트");
                Check(dealt == 3 && g.Villain.Tough,
                    "항목11 컬렉터 피해 후 반응 — 비브라늄 아머 강인함");
                dealt = g.DealDamage(g.Villain, 50, false, "항목11 테스트");
                Check(dealt == 0 && !g.Villain.Tough && !g.GameEnded,
                    "항목11 컬렉터 강인함 — 대량 피해를 막고 소모", "dealt=" + dealt);
                dealt = g.DealDamage(g.Villain, 50, false, "항목11 테스트");
                Check(dealt == 50 && g.Villain.Def.Code == "16080b" && !g.GameEnded,
                    "항목11 컬렉터 대량 피해 — 격파되지 않음", "dealt=" + dealt);
                g.EndOfVillainPhase();
                Check(g.Villain.Def.Code == "16080a" && g.Villain.Damage == 0 && !g.Villain.NoHitPoints,
                    "항목11 컬렉터 라운드 종료 — 앞면 복귀·체력 회복", g.Villain.Def.Code);
            }

            // ── 피해 이동(MoveDamage)도 무한 체력에 들어간다
            {
                Game g = I11WoundedHela(ui);
                int moved = g.MoveDamage(g.Villain, 3, "항목11 테스트");
                Check(moved == 3 && g.Villain.Damage == 3 && !g.GameEnded,
                    "항목11 피해 이동 — 부상 면이 이동 피해를 받음", "moved=" + moved);
                Game g2 = I11CollectorB(ui);
                moved = g2.MoveDamage(g2.Villain, 2, "항목11 테스트");
                Check(moved == 2 && g2.Villain.Damage == 2 && !g2.GameEnded &&
                      g2.Villain.Def.Code == "16080b",
                    "항목11 컬렉터 피해 이동 — B면이 이동 피해를 받음", "moved=" + moved);
            }

            ui.Chooser = p => p.Cancelable ? -1 : 0;
        }
    }
}
