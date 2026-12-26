using System;
using System.Collections.Generic;
using System.Linq;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>
    /// v3.8.2 — (1) Wave 2(11~15) 해금 잠금 누락 수정, (2) 조우 카드 인쇄 아이콘 4종
    /// (수렁·위기·가속·증폭) 전수 반영과 증폭(Amplify) 엔진 연동 검증.
    /// </summary>
    public static partial class Program
    {
        private static void V382Patch(StubUi ui)
        {
            // ══════════════════════════════════════════ 1. Wave 2 해금
            Section("v3.8.2 — Wave 2(11~15) 해금 잠금 (9)");
            Progress fresh = Progress.CreateNew();
            Check(fresh != null && fresh.IsScenarioUnlocked("rhino"), "새 진행도 — 라이노만 해금");

            // 해금 규칙 — 동봉 영웅은 박스 첫 시나리오, 단독 팩은 웨이브 익스 택1 보상.
            Check(new[] { "cable", "domino", "iceman", "bishop", "magik", "black-panther-shuri", "silk" }
                    .All(h => !fresh.IsHeroUnlocked(h)),
                "새 진행도 — 케이블·도미노·아이스맨·비숍·매직·블랙 팬서(슈리)·실크 잠김");
            var bundled = Progress.CreateNew();
            bundled.Data.UnlockedScenarios.Add("morlock_siege");
            bundled.Data.UnlockedScenarios.Add("unus");
            bundled.UnlockCampaignBundledHeroes();
            Check(bundled.IsHeroUnlocked("cable") && bundled.IsHeroUnlocked("domino") &&
                  bundled.IsHeroUnlocked("bishop") && bundled.IsHeroUnlocked("magik") &&
                  !bundled.IsHeroUnlocked("iceman"),
                "박스 첫 시나리오 해금 시 동봉 영웅만 함께 해금");
            var choice = Progress.CreateNew();
            choice.GrantHeroChoice(Progress.Wave8Pack, 1);
            choice.GrantHeroChoice(Progress.Wave9Pack, 1);
            Check(choice.ChooseWave8Hero("iceman") && choice.ChooseWave9Hero("silk"),
                "Wave 8·9 택1 보상으로 아이스맨·실크 해금");

            foreach (string key in new[] { "temporal", "anachronauts", "mot" })
            {
                ModuleInfo m = CardDatabase.Modules.FirstOrDefault(x => x.Key == key);
                Check(m != null && !ModuleCatalog.Unlocked(m, fresh),
                    "캉 모듈러 '" + key + "' 은 진행도 0 에서 잠겨 있다",
                    m == null ? "모듈러 없음" : ModuleCatalog.PackOf(m));
            }

            int wave2Total = 0, wave2Locked = 0;
            var wave2Open = new List<string>();
            foreach (var kv in CardDatabase.All)
            {
                string code = kv.Key;
                if (string.IsNullOrEmpty(code) || code.Length < 2) continue;
                string prefix = code.Substring(0, 2);
                if (prefix != "12" && prefix != "13" && prefix != "14" && prefix != "15") continue;
                if (!string.IsNullOrEmpty(kv.Value.Set)) continue;   // 세트 표기가 있으면 세트로 팩을 찾는다
                wave2Total++;
                if (fresh.IsCardAvailable(code)) wave2Open.Add(code);
                else wave2Locked++;
            }
            Check(wave2Total == 70, "세트 표기가 없는 Wave 2 카드가 70장", "실제 " + wave2Total);
            // 70장 중 17장은 코어 카드의 재판(에너지·천재·힘·응급처치 등)이라 원래 사용 가능하다.
            // 나머지 53장이 실제로 잠겨야 한다.
            var notReprint = wave2Open.Where(c => CardDatabase.PackOwner(c) != "core").ToList();
            Check(wave2Locked == 53 && notReprint.Count == 0,
                "Wave 2 플레이어 카드가 진행도 0 에서 잠겨 있다(재판 17장 제외 53장)",
                "잠금 " + wave2Locked + " / 재판 아닌데 열림: " + string.Join(", ", notReprint.Take(12)));

            var leaked = new List<string>();
            foreach (var kv in CardDatabase.All)
            {
                string code = kv.Key;
                if (string.IsNullOrEmpty(code) || code.Length < 2) continue;
                if (code.Substring(0, 2) == "01") continue;          // 코어
                if (!fresh.IsCardAvailable(code)) continue;
                if (CardDatabase.PackOwner(code) == "core") continue;   // 다른 팩에 든 코어 카드 재판
                leaked.Add(code);
            }
            Check(leaked.Count == 0, "진행도 0 에서 코어 외 팩 카드가 열려 있지 않다(전수)",
                leaked.Count + "장: " + string.Join(", ", leaked.Take(15)));

            var openModules = CardDatabase.Modules
                .Where(m => ModuleCatalog.PackOf(m) != "core" && ModuleCatalog.Unlocked(m, fresh))
                .Select(m => m.Key).ToList();
            Check(openModules.Count == 0, "진행도 0 에서 코어 모듈러 외가 열려 있지 않다(전수)",
                string.Join(", ", openModules));

            // 해금되면 열리는지도 확인 — 규칙이 '항상 잠금'으로 뒤집히지 않았는지.
            var unlockedKang = new Progress(new ProgressData
            {
                UnlockedScenarios = { "rhino", "kang" },
                UnlockedHeroes = { "spider-man", "captain-marvel", "she-hulk", "iron-man", "black-panther" }
            });
            Check(unlockedKang.IsCardAvailable("11030") && unlockedKang.IsCardAvailable("11001"),
                "캉을 해금하면 11번 카드(캉·모듈러)가 열린다");

            // ══════════════════════════════════════════ 2. 인쇄 아이콘 데이터
            Section("v3.8.2 — 조우 카드 인쇄 아이콘 4종 (11)");
            Check(CardDatabase.Get("02005b").Hazard == 1, "02005b 기업 인수 (2B) — 수렁");
            Check(CardDatabase.Get("04071").Crisis, "04071 몰린 직원들 — 위기");
            Check(CardDatabase.Get("04028").Accel == 1, "04028 죽음의 표적 — 가속");
            Check(CardDatabase.Get("16054").Amplify == 1, "16054 복수극 — 증폭");
            Check(CardDatabase.Get("16124").Amplify == 1, "16124 비욘더의 블레이저(장착) — 증폭");
            Check(CardDatabase.Get("16182b").Amplify == 1 && CardDatabase.Get("16182b").Hazard == 1 &&
                  CardDatabase.Get("16182b").Accel == 1, "16182b 크리의 패권 (전문가) — 증폭·수렁·가속 3개");
            Check(CardDatabase.Get("27190").Hazard == 1 && CardDatabase.Get("27191").Hazard == 1,
                "27190 베놈 동료 · 27191 심비오트 슈트 — 플레이어 카드지만 수렁 아이콘이 인쇄되어 있다");

            int hazard = CardDatabase.All.Values.Count(d => d.Hazard > 0);
            int crisis = CardDatabase.All.Values.Count(d => d.Crisis);
            int accel = CardDatabase.All.Values.Count(d => d.Accel > 0);
            int amplify = CardDatabase.All.Values.Count(d => d.Amplify > 0);
            Check(hazard == 93, "수렁 아이콘 카드 93장(Wave 11까지, 39064·50180 데이터 수정 포함)", "실제 " + hazard);
            Check(crisis == 64, "위기 아이콘 카드 64장(Wave 11까지, 구간39 40146 추가)", "실제 " + crisis);
            Check(accel == 116, "가속 아이콘 카드 116장(Wave 11까지, 구간36 39008·구간63 60184 데이터 수정 포함)", "실제 " + accel);
            Check(amplify == 59, "증폭 아이콘 카드 59장(Wave 11까지, 39041·50061·56077·56104·56111 데이터 수정 포함)", "실제 " + amplify);

            // ══════════════════════════════════════════ 3. 증폭 엔진 연동
            Section("v3.8.2 — 증폭(Amplify) 부스트 아이콘 +1 (5)");
            ui.Chooser = p => p.Options.Count > 0 ? 0 : -1;
            Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
            g.TestFreePlay = true;
            g.Form = Form.Hero;
            Check(g.AmplifyIconsInPlay() == 0, "증폭 카드가 없으면 0");

            Card amp = g.NewCard("16054");   // 부가 음모 · 증폭 1
            amp.Zone = Zone.Play;
            g.SideSchemes.Add(amp);
            Check(g.AmplifyIconsInPlay() == 1, "부가 음모 복수극이 플레이에 있으면 1");

            Card amp2 = g.NewCard("16124");  // 장착 · 증폭 1
            amp2.Zone = Zone.Play;
            g.Villain.Attachments.Add(amp2);
            amp2.Host = g.Villain;
            Check(g.AmplifyIconsInPlay() == 2, "장착 카드의 증폭도 센다(2)");

            g.ClearBoostState();
            int icons = g.DrawBoostCards(1, "증폭 테스트", BoostKind.Attack, g.VillainAtk);
            Card boost = g.BoostCards.Count > 0 ? g.BoostCards[0] : null;
            Check(boost != null && icons == boost.Def.Boost + 2,
                "부스트 카드 아이콘 + 증폭 2 = 부스트 아이콘 합",
                boost == null ? "부스트 카드 없음" : boost.Def.Code + " " + boost.Def.Boost + " + 2 = " + icons);
            Check(g.BoostIcons == icons, "BoostIcons 에도 같은 값이 반영된다");

            // ══════════════════════════════════════════ 4. 위기 판정 연동
            Section("v3.8.2 — 위기(Crisis) 판정 연동 (2)");
            Game g2 = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
            g2.TestFreePlay = true;
            Check(!g2.CrisisInPlay, "위기 음모가 없으면 메인 음모 저지 가능");
            Card cri = g2.NewCard("04071");   // 몰린 직원들 · 위기
            cri.Zone = Zone.Play;
            g2.SideSchemes.Add(cri);
            Check(g2.CrisisInPlay, "위기 아이콘이 있는 부가 음모가 있으면 CrisisInPlay");
        }
    }
}
