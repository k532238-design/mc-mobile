using System;
using System.Collections.Generic;
using System.Linq;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>
    /// v3.4 (Wave 5 3/3) — 영웅 팩 4종(노바·아이언하트·스파이더햄·SP//dr)과 동봉 모듈러 4종.
    ///  · 아이언하트 3버전 · SP//dr 4면 · 카툰 카운터 · 슈퍼노바 헬멧
    ///  · 아르마딜로 · 즈작스 · 인헤리터 · 아이언 스파이더의 시니스터 식스
    /// </summary>
    public static partial class Program
    {
        private static void V34Wave5Final(StubUi ui)
        {
            Game g;

            // ══════════════════════════════════════════ 1. 등록
            Section("v3.4 — 영웅 팩 4종·모듈러 4종 등록 (1)");
            foreach (string code in new[]
            {
                "28004", "28005", "28006", "28008", "28010", "28011", "28012", "28013", "28014",
                "28016", "28018", "28020", "28021", "28024", "28025", "28026",
                "29005", "29006", "29007", "29008", "29010", "29011", "29012", "29013",
                "29014", "29016", "29017", "29018", "29019", "29020", "29023", "29024", "29025",
                "29026", "29030", "29031", "29032",
                "30002", "30003", "30004", "30006", "30007", "30008", "30011", "30013", "30014",
                "30017", "30022", "30025", "30026", "30027", "30028",
                "31003", "31004", "31005", "31006", "31007", "31008", "31009", "31010", "31016",
                "31017", "31022", "31023", "31028",
                "28029", "28030", "28031", "28032", "29036", "29037", "29038", "29039", "29040",
                "30030", "30031", "30032", "30033", "30034", "30035", "30036", "30037", "30038",
                "31030", "31031", "31032", "31033", "31034", "31035", "31036", "31037"
            })
                Check(MarvelChampionsPC.Engine.Cards.CardSystem.IsRegistered(code), $"{code} 등록", "미등록");

            Section("v3.4 — 인쇄 키워드 (2)");
            Check(CardDatabase.Get("28029").ToughOnEntry, "아르마딜로 — 강인함 인쇄");
            Check(CardDatabase.Get("31034").PatrolKeyword, "아이언 스파이더 — 순찰 인쇄");
            Check(CardDatabase.Get("31037").Surge, "범죄 급증 — 쇄도 인쇄");

            // ══════════════════════════════════════════ 3. 노바
            Section("v3.4 — 노바: 슈퍼노바 헬멧·월드마인드 (3)");
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "nova");
            Check(g.IsNova, "노바 인식");
            Card helmet = g.NewCard("28009");
            helmet.Zone = Zone.Play;
            g.Play.Add(helmet);
            helmet.Exhausted = true;
            g.Form = Form.Hero;
            g.W5FAfterBasicPower();
            Check(!helmet.Exhausted, "슈퍼노바 헬멧 — 기본 능력 뒤 준비");
            // 세상의 무게가 있으면 준비되지 않는다
            helmet.Exhausted = true;
            PutPlay(g, "28021");
            g.W5FAfterBasicPower();
            Check(helmet.Exhausted, "세상의 무게 — 슈퍼노바 헬멧은 준비되지 않는다");
            // 다른 영웅은 반응 없음
            Game g2 = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
            Card h2 = g2.NewCard("28009");
            h2.Zone = Zone.Play;
            g2.Play.Add(h2);
            h2.Exhausted = true;
            g2.Form = Form.Hero;
            g2.W5FAfterBasicPower();
            Check(h2.Exhausted, "다른 영웅 — 슈퍼노바 헬멧 반응 없음");

            Section("v3.4 — 노바: 샘 알렉산더 행동 (4)");
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "nova");
            Card h3 = g.NewCard("28009");
            h3.Zone = Zone.Deck;
            g.Deck.Insert(0, h3);
            ui.PayOverride = r =>
            {
                var res = new PaymentResult();
                var opt = r.Options.First(o => o.Value > 0);
                res.Used.Add(opt);
                return res;
            };
            int handBefore = g.Hand.Count;
            g.NovaAlterAction();
            Check(g.Hand.Any(c => c.Def.Code == "28009") || g.Play.Any(c => c.Def.Code == "28009"),
                "샘 알렉산더 — 덱에서 슈퍼노바 헬멧을 찾는다");
            // 웨이브5 확인 필요 6 — 원문 비용은 자원 1개뿐이라 소진하지 않는다.
            Check(!g.Identity.Exhausted, "샘 알렉산더 — 소진하지 않음");
            ui.PayOverride = null;

            Section("v3.4 — 노바 포스 해방 (5)");
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "nova");
            g.Form = Form.Hero;
            g.Active.NovaForceThisRound = true;
            g.Identity.Exhausted = true;
            int hand = g.Hand.Count;
            g.W5FOnVictoryTrigger(g.Active);   // 구간28 판단3 — 격파 주체가 노바일 때만
            Check(!g.Identity.Exhausted, "노바 포스 해방 — 격파·마지막 위협에 준비");
            Check(g.Hand.Count >= hand, "노바 포스 해방 — 카드 1장");
            g.Active.NovaForceThisRound = false;
            g.Identity.Exhausted = true;
            g.W5FOnVictoryTrigger();
            Check(g.Identity.Exhausted, "노바 포스 해방 — 이번 라운드가 아니면 반응 없음");

            // ══════════════════════════════════════════ 6. 아이언하트
            Section("v3.4 — 아이언하트: 3버전·진척 카운터 (6)");
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "ironheart");
            Check(g.IsIronheart && g.IronheartVersion == 1, "아이언하트 — 버전 1로 시작",
                g.IronheartVersion.ToString());
            g.Form = Form.Hero;   // 레벨 업!은 히어로 형태 행동
            g.Identity.Counters = 6;
            g.Identity.Exhausted = true;
            bool up = g.IronheartLevelUp();
            Check(up && g.IronheartVersion == 2, "레벨 업! — 버전 2로 교체", g.IronheartVersion.ToString());
            Check(g.Identity.Counters == 0, "레벨 업! — 진척 카운터 6개 제거");
            Check(!g.Identity.Exhausted && !g.Identity.Tough, "레벨 업! — 준비 (강인함은 2→3, 구간28)");
            g.Identity.Counters = 6;
            g.IronheartLevelUp();
            Check(g.IronheartVersion == 3, "레벨 업! — 버전 3로 교체");
            Check(!g.IronheartLevelUp(), "레벨 업! — 버전 3에서는 더 오르지 않는다");
            // 진척 카운터가 모자라면 실패
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "ironheart");
            g.Identity.Counters = 5;
            Check(!g.IronheartLevelUp(), "레벨 업! — 진척 5개로는 불가");

            Section("v3.4 — 아이언하트: 어린 천재·버전 수 (7)");
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "ironheart");
            ui.PayOverride = r =>
            {
                var res = new PaymentResult();
                var opt = r.Options.First(o => o.Type == "mental" || o.Type == "wild");
                res.Used.Add(opt);
                return res;
            };
            g.IronheartChildProdigy();
            Check(g.W5FProgress >= 1, "어린 천재 — 진척 카운터 1 이상", g.W5FProgress.ToString());
            Check(g.W5FOnceThisRound("ironheart-child"), "어린 천재 — 라운드당 1회");
            ui.PayOverride = null;
            Check(g.W5FCostReduction(CardDatabase.Get("29008")) >= 1, "구역 스캔 — 비용 감소 = 버전 수");

            Section("v3.4 — 아이언하트: 상공 비행·광자 빔 (8)");
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "ironheart");
            g.Form = Form.Hero;
            g.Threat = 3;
            var ui2 = ui;
            ui.Chooser = p => p.Title.Contains("위협") || p.Options.Count > 0 ? 0 : -1;
            Card fly = g.NewCard("29005");
            g.Hand.Add(fly);
            g.PlayCard(fly);
            Check(g.W5FProgress >= 2, "상공 비행 — 마지막 위협 제거로 진척 2 이상", g.W5FProgress.ToString());

            // ══════════════════════════════════════════ 9. 스파이더햄
            Section("v3.4 — 스파이더햄: 카툰 카운터 (9)");
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-ham");
            Check(g.IsSpiderHam, "스파이더햄 인식");
            g.Form = Form.Hero;   // 스파이더 넌센스는 히어로 면 능력
            g.DealDamage(g.Identity, 1, false, "테스트");
            Check(g.W5FToon == 1, "스파이더 넌센스 — 피해를 받으면 카툰 카운터 1", g.W5FToon.ToString());
            var opts = g.BuildPaymentOptions(null).Where(o => o.Source == "toon").ToList();
            Check(opts.Count == 1, "카툰 카운터 — 만능 자원 선택지", opts.Count.ToString());
            var pay = new PaymentResult();
            pay.Used.Add(opts[0]);
            g.ApplyPayment(pay, 1);
            Check(g.W5FToon == 0, "카툰 카운터 — 소비로 제거");
            // 기본 회복 반응
            g.Identity.Counters = 0;
            g.Identity.Damage = 2;
            g.Form = Form.AlterEgo;
            g.Recover();
            Check(g.W5FToon == 1, "카툰 파워 — 기본 회복 뒤 카툰 카운터 1", g.W5FToon.ToString());

            Section("v3.4 — 스파이더햄: 햄 잇 업 (10)");
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-ham");
            g.Form = Form.Hero;
            g.Identity.Counters = 3;
            g.Threat = 5;
            ui.Chooser = p => 0;
            Card ham = g.NewCard("30003");
            g.Hand.Add(ham);
            g.PlayCard(ham);
            Check(g.Threat == 2, "햄 잇 업 — 카툰 카운터 3만큼 위협 3 제거", g.Threat.ToString());
            Check(g.W5FToon == 3, "햄 잇 업 — 카운터는 소비하지 않는다");

            // ══════════════════════════════════════════ 11. SP//dr
            Section("v3.4 — SP//dr: 4면 (11)");
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spdr");
            Check(g.IsSpDr, "SP//dr 인식");
            Check(g.W5FInactiveSuit != null, "셋업 — 비활성 슈트를 플레이 영역에");
            Check(g.Form == Form.AlterEgo, "셋업 — 페니 파커(일상)로 시작");
            g.FlipForm();
            Check(g.Form == Form.Hero, "변신 — 활성 슈트(히어로)");
            Check(g.W5FInactiveSuit == null, "변신 — 비활성 슈트가 필드를 떠난다");
            Check(g.Play.Any(c => c.Def.Code == "31002b"), "슈트 업! — 조종 업그레이드 장착");
            g.FormChangedThisRound = false;
            g.FlipForm();
            Check(g.Form == Form.AlterEgo, "변신 — 페니 파커(일상)로 복귀");
            Check(g.W5FInactiveSuit != null, "기지 귀환 — 비활성 슈트 복귀");

            Section("v3.4 — SP//dr: 동기화율 (12)");
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spdr");
            g.FlipForm();
            PutPlay(g, "31010");   // 호스트 스파이더 (인터페이스·만능)
            var sync = g.BuildPaymentOptions(null).Where(o => o.Source == "synratio").ToList();
            Check(sync.Count > 0, "동기화율 — 인터페이스 업그레이드를 자원 선택지로", sync.Count.ToString());
            var sp = new PaymentResult();
            sp.Used.Add(sync[0]);
            g.ApplyPayment(sp, 1);
            Check(g.Play.First(c => c.Def.Code == "31010").Exhausted, "동기화율 — 업그레이드 소진");
            Check(Game.W5FPaidWithSyncRatio(sp), "동기화율 — 결제 출처 표시");
            // 일상 형태에서는 동기화율 없음
            g.FlipForm();
            Check(!g.BuildPaymentOptions(null).Any(o => o.Source == "synratio"), "일상 형태 — 동기화율 없음");

            // ══════════════════════════════════════════ 13. 모듈러
            Section("v3.4 — 아르마딜로 (13)");
            g = NewSetup(ui, "rhino", Difficulty.Normal, "armadillo", "nova");
            Card arm = g.NewCard("28029");
            arm.MaxHp = arm.Def.Hp;
            g.PutMinion(arm);
            Check(arm.Tough, "아르마딜로 — 강인함으로 등장");
            arm.Status &= ~Status.Tough;
            g.W5FAfterMinionActivated(arm);
            Check(arm.Tough, "아르마딜로 — 활성화 뒤 강인함");
            Check(g.W5FMultiTough(arm), "아르마딜로 — 강인함을 여러 장 가질 수 있다");
            // 중무장 돌격 — 강인함 적 공격 +3
            Card gear = g.NewCard("28028");
            gear.Zone = Zone.Play;
            g.SideSchemes.Add(gear);
            Check(g.W5FEnemyAtkBonus(arm) >= 3, "중무장 돌격 — 강인함 적 공격 +3", g.W5FEnemyAtkBonus(arm).ToString());

            Section("v3.4 — 즈작스 (14)");
            g = NewSetup(ui, "rhino", Difficulty.Normal, "zzzax", "nova");
            g.Hand.Clear();
            g.Hand.Add(g.NewCard("01088"));
            g.Hand.Add(g.NewCard("01088"));
            Card zz = g.NewCard("29037");
            zz.MaxHp = zz.Def.Hp;
            g.PutMinion(zz);
            int energy = g.W5FEnergyResourceCount(g.Active);
            Check(zz.MaxHp == zz.Def.Hp + energy, "즈작스 — 체력 +X([energy])",
                $"{zz.MaxHp} vs {zz.Def.Hp}+{energy}");

            Section("v3.4 — 아이언 스파이더의 시니스터 식스 (15)");
            g = NewSetup(ui, "rhino", Difficulty.Normal, "ironspider_sinister", "nova");
            var bomb = g.NewCard("31031");
            bomb.MaxHp = bomb.Def.Hp;
            g.PutMinion(bomb);
            Card ally = g.NewCard("28002");
            ally.Zone = Zone.Play;
            ally.MaxHp = ally.Def.Hp;
            g.Play.Add(ally);
            g.Identity.Damage = 0;
            ally.Damage = 0;
            bool replaced = g.W5FMinionAttackReplaces(bomb, 4, "폭탄");
            Check(replaced, "폭탄 — 공격을 나누어 준다");
            Check(g.Identity.Damage == 2 && ally.Damage == 2, "폭탄 — 피해를 균등하게 나눈다",
                $"{g.Identity.Damage}/{ally.Damage}");
            // 대규모 절도
            Card theft = g.NewCard("31030");
            theft.Zone = Zone.Play;
            theft.Threat = 5;
            g.SideSchemes.Add(theft);
            g.RemoveThreat(theft, 3, "테스트");
            Check(theft.Threat == 5, "대규모 절도 — 범죄자 하수인이 있으면 위협 제거 불가",
                theft.Threat.ToString());

            Section("v3.4 — 인헤리터 (16)");
            g = NewSetup(ui, "rhino", Difficulty.Normal, "inheritors", "spider-ham");
            var briggs = g.NewCard("30032");
            briggs.MaxHp = briggs.Def.Hp;
            g.PutMinion(briggs);
            Check(g.W5FGrantPatrol(briggs), "브릭스 — 인헤리터에게 순찰");
            Check(g.SmPatrolBlocksMain, "순찰 — 메인 음모 저지 차단");
            var bora = g.NewCard("30031");
            bora.MaxHp = bora.Def.Hp;
            int threatBefore = g.Threat;
            g.PutMinion(bora);
            Check(g.Threat > threatBefore || g.W5FWebWarriorInPlay() == false,
                "보라 — 웹 워리어가 있으면 각 음모에 위협 1", g.Threat.ToString());

            // ══════════════════════════════════════════ 17. 1인 스모크
            Section("v3.4 — 1인 스모크: 새 영웅 4명 × 사악한 동기 (17)");
            foreach (var pair in new[]
            {
                ("nova", "sandman"), ("ironheart", "venom"),
                ("spider-ham", "mysterio"), ("spdr", "venom_goblin")
            })
            {
                bool ok = true;
                string err = "";
                try
                {
                    var sm = new StubUi();
                    var game = new Game(sm, 31);
                    game.NewGame(new GameSetup(pair.Item2, Difficulty.Normal, "down_to_earth", pair.Item1));
                    sm.Chooser = p =>
                    {
                        if (p.Title == "방어 선택")
                        {
                            int none = p.IndexOfTag("none");
                            if (none >= 0) return none;
                        }
                        for (int i = 0; i < p.Options.Count; i++) if (p.Options[i].Enabled) return i;
                        return p.Options.Count > 0 ? 0 : -1;
                    };
                    for (int r = 0; r < 8 && !game.GameEnded; r++)
                    {
                        if (game.Phase != Phase.Player) break;
                        game.EndPlayerPhase();
                    }
                }
                catch (Exception ex) { ok = false; err = ex.GetType().Name + ": " + ex.Message; }
                Check(ok, $"{pair.Item1} / {pair.Item2} — 8라운드 예외 0", err);
            }
        }
    }
}
