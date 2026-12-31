using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json.Nodes;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.Mobile.Bridge
{
    /// <summary>
    /// 모바일 저장소 — 진행도(progress.json)와 내 덱(decks/*.json)을 iOS 에서도 쓸 수 있는 곳에 둔다.
    ///
    /// PC판은 실행 파일 옆(AppContext.BaseDirectory)에 저장하지만, iOS 앱 번들은 읽기 전용이라
    /// 그 자리에 쓸 수 없다. 그래서 모바일은 같은 파일 형식 그대로 쓰기 가능한 앱 데이터 폴더에 둔다
    /// (파일 이름·내용은 PC판과 같아서 나중에 주고받아도 그대로 읽힌다).
    /// </summary>
    public static class MobileStore
    {
        private static string _root;

        /// <summary>앱 데이터 폴더 — 실패하면 실행 폴더/모바일데이터 로 되돌아간다.</summary>
        public static string Root
        {
            get
            {
                if (_root != null) return _root;
                // 검증 하네스(tools/mobile_bridge)는 자기 임시 폴더를 쓰게 한다.
                string forced = null;
                try { forced = Environment.GetEnvironmentVariable("MC_DATA_DIR"); } catch { }
                if (!string.IsNullOrEmpty(forced))
                {
                    _root = forced;
                    return _root;
                }
                string dir = "";
                try { dir = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData); }
                catch { }
                if (string.IsNullOrEmpty(dir))
                {
                    try { dir = Path.Combine(AppContext.BaseDirectory, "MobileData"); }
                    catch { dir = "."; }
                }
                _root = Path.Combine(dir, "MarvelChampionsPC");
                return _root;
            }
        }

        public static string DeckDir => Path.Combine(Root, "decks");

        public static string ProgressPath => Path.Combine(Root, "progress.json");

        /// <summary>진행도 불러오기 — 파일이 없거나 깨졌으면 최초 상태(코어만 해금).</summary>
        public static Progress LoadProgress()
        {
            try
            {
                Progress p = ProgressStore.Load(ProgressPath);
                // 모바일 브릿지가 직접 저장한다(엔진의 자동 저장은 앱 번들 경로라 실패한다).
                p.AutoSave = false;
                // 2026-12-26 — 불러올 때 보정된 상태(완료 캠페인 자동 초기화 등)를 파일에도 남긴다.
                if (p.ReconciledOnLoad) SaveProgress(p);
                return p;
            }
            catch
            {
                Progress p = Progress.CreateNew();
                p.AutoSave = false;
                return p;
            }
        }

        private static readonly object _saveLock = new object();

        public static bool SaveProgress(Progress progress)
        {
            if (progress == null) return false;
            // 메뉴 스레드와 엔진(게임) 스레드가 동시에 저장할 수 있다 — 파일이 겹치지 않게 한 번에 하나만.
            lock (_saveLock)
            {
                try
                {
                    ProgressStore.Save(progress, ProgressPath);
                    return true;
                }
                catch { return false; }
            }
        }

        public static List<SavedDeck> Decks()
        {
            try { return DeckStore.List(DeckDir); }
            catch { return new List<SavedDeck>(); }
        }

        /// <summary>진행도 파일을 지우고 최초 상태로.</summary>
        public static void DeleteProgress()
        {
            try { if (File.Exists(ProgressPath)) File.Delete(ProgressPath); } catch { }
        }
    }

    /// <summary>
    /// 모바일 메뉴·덱 빌딩 화면이 쓰는 JSON.
    ///
    /// PC판 <c>Ui/Menu.cs</c> · <c>Ui/DeckBuilder.cs</c> 가 화면을 그릴 때 읽는 것과 같은 엔진 API
    /// (Progress 해금·클리어 기록·캠페인 단계, ModuleCatalog 정렬, DeckRules 검증)를 그대로 읽어
    /// 폰 화면이 바로 그릴 수 있는 JSON 한 덩어리로 만든다. 값은 전부 실제 진행도에서 나온다.
    /// </summary>
    public static class MenuState
    {
        // ────────────────────────────────────────── 메뉴(타이틀 → 영웅·시나리오·모듈러)

        /// <summary>
        /// 메인 메뉴·새 게임 화면용 상태. heroKey 는 '지금 고른 영웅' — 캠페인 단계 해금이
        /// 영웅마다 다르기 때문에 시나리오 잠금 상태를 그 영웅 기준으로 계산한다(PC판과 같다).
        /// </summary>
        public static JsonObject Menu(Progress progress, string heroKey)
        {
            JsonObject o = new JsonObject();
            o["t"] = "menu";
            if (progress == null) progress = Progress.CreateNew();
            if (string.IsNullOrEmpty(heroKey)) heroKey = FirstUnlockedHero(progress);
            HeroDeckInfo hero = SafeHero(heroKey);

            o["hero"] = hero != null ? hero.Key : "";
            o["heroKo"] = hero != null ? hero.Ko : "";
            // 'Pool 성향 탭은 데드풀 해금 후에만 보여 준다(PC판 DeckBuilder 와 같다).
            try { o["poolUnlocked"] = progress.IsHeroUnlocked("deadpool"); } catch { o["poolUnlocked"] = false; }
            o["cardCount"] = SafeCount(() => CardDatabase.All.Count);
            o["appVersion"] = AppVersion.Display;
            o["protocolVersion"] = AppVersion.Protocol;
            o["progress"] = ProgressInfo(progress);
            o["heroes"] = Heroes(progress);
            o["scenarios"] = Scenarios(progress, hero != null ? hero.Key : "");
            o["modules"] = Modules(progress);
            o["packs"] = PackOrder();
            o["decks"] = Decks(progress);
            return o;
        }

        private static int SafeCount(Func<int> f)
        {
            try { return f(); } catch { return 0; }
        }

        public static HeroDeckInfo SafeHero(string key)
        {
            try { return CardDatabase.HeroDeck(key); } catch { return null; }
        }

        /// <summary>해금된 첫 영웅(없으면 목록 첫 영웅) — PC판 EnsureSetupValid 와 같은 기본값.</summary>
        public static string FirstUnlockedHero(Progress progress)
        {
            try
            {
                foreach (HeroDeckInfo h in CardDatabase.HeroDecks)
                    if (progress == null || progress.IsHeroUnlocked(h.Key)) return h.Key;
                return CardDatabase.HeroDecks.Count > 0 ? CardDatabase.HeroDecks[0].Key : "spider-man";
            }
            catch { return "spider-man"; }
        }

        private static JsonObject ProgressInfo(Progress p)
        {
            JsonObject o = new JsonObject();
            int heroes = 0, allHeroes = 0, scenarios = 0, allScenarios = 0;
            try
            {
                foreach (HeroDeckInfo h in CardDatabase.HeroDecks)
                {
                    allHeroes++;
                    if (p.IsHeroUnlocked(h.Key)) heroes++;
                }
                foreach (ScenarioInfo s in CardDatabase.Scenarios)
                {
                    allScenarios++;
                    if (p.IsScenarioUnlocked(s.Key)) scenarios++;
                }
            }
            catch { }
            o["heroes"] = heroes;
            o["heroesTotal"] = allHeroes;
            o["scenarios"] = scenarios;
            o["scenariosTotal"] = allScenarios;
            o["pendingChoices"] = PendingChoices(p);
            return o;
        }

        /// <summary>
        /// 영웅 해금 택1 보상(PC판 메인 메뉴의 '영웅 해금!' 팝업) — 팩마다 남은 횟수와 후보 영웅.
        /// </summary>
        private static JsonArray PendingChoices(Progress p)
        {
            JsonArray a = new JsonArray();
            string[] packs =
            {
                "wave1", "wave1b", "wave2", "wave3", "wave4", "wave5",
                "wave6", "wave7", "wave8", "wave9", "wave10", "wave11"
            };
            foreach (string pack in packs)
            {
                int left = 0;
                try { left = p.PendingHeroChoices(pack); } catch { }
                if (left <= 0) continue;
                JsonArray cand = new JsonArray();
                List<string> keys = new List<string>();
                try { keys = p.LockedChoiceHeroes(pack); } catch { }
                foreach (string key in keys)
                {
                    if (p.IsHeroUnlocked(key)) continue;
                    HeroDeckInfo h = SafeHero(key);
                    cand.Add(new JsonObject
                    {
                        ["key"] = key,
                        ["ko"] = h != null ? h.Ko : key,
                        ["sub"] = h != null ? h.Sub : "",
                        // 해금 창에서 영웅 카드 커팅을 보여 주기 위한 히어로 면 코드.
                        ["code"] = h != null ? (h.Hero ?? "") : ""
                    });
                }
                if (cand.Count == 0) continue;
                a.Add(new JsonObject
                {
                    ["pack"] = pack,
                    ["name"] = PackName(pack),
                    ["count"] = left,
                    ["heroes"] = cand
                });
            }
            return a;
        }

        private static JsonArray Heroes(Progress p)
        {
            JsonArray a = new JsonArray();
            try
            {
                foreach (HeroDeckInfo h in CardDatabase.HeroDecks)
                {
                    // 영웅 선택·덱 빌더 상세 — 일상·히어로 두 면을 모두 활성으로 보여 주기 위한 양면 정보.
                    CardDef hd = null, ad = null;
                    try { hd = CardDatabase.Get(h.Hero); } catch { }
                    try { ad = CardDatabase.Get(h.Alter); } catch { }
                    a.Add(new JsonObject
                    {
                        ["key"] = h.Key,
                        ["ko"] = h.Ko,
                        ["sub"] = h.Sub,
                        ["faction"] = h.Faction,
                        ["pack"] = string.IsNullOrEmpty(h.Pack) ? "core" : h.Pack,
                        ["packName"] = PackName(string.IsNullOrEmpty(h.Pack) ? "core" : h.Pack),
                        // v3 — 초상화 파일 이름(Assets/Portraits/{code}.webp). 히어로 면 코드.
                        ["code"] = h.Hero ?? "",
                        ["alterCode"] = h.Alter ?? "",
                        ["unlocked"] = p.IsHeroUnlocked(h.Key),
                        ["heroName"] = hd != null ? hd.Ko : h.Ko,
                        ["alterName"] = ad != null ? ad.Ko : h.Ko,
                        ["heroStats"] = hd != null ? $"공격 {hd.Atk} · 저지 {hd.Thw} · 방어 {hd.Def} · 손패 {hd.Hand}" : "",
                        ["alterStats"] = ad != null ? $"회복 {ad.Rec} · 손패 {ad.Hand}" : "",
                        ["heroText"] = hd != null ? (hd.Text ?? "") : "",
                        ["alterText"] = ad != null ? (ad.Text ?? "") : "",
                        ["heroTraits"] = BoardSnapshot.TraitsKo(hd),
                        ["alterTraits"] = BoardSnapshot.TraitsKo(ad)
                    });
                }
            }
            catch { }
            return a;
        }

        /// <summary>영웅을 바꿀 때 그 영웅 기준의 시나리오 잠금 상태만 다시 계산한다(가벼운 응답).</summary>
        public static JsonArray ScenariosFor(Progress p, string heroKey)
        {
            return Scenarios(p, heroKey);
        }

        private static JsonArray Scenarios(Progress p, string heroKey)
        {
            JsonArray a = new JsonArray();
            try
            {
                foreach (ScenarioInfo sc in CardDatabase.Scenarios)
                {
                    bool visible = true;
                    try { visible = p.IsScenarioVisible(sc); } catch { }
                    bool open;
                    if (sc.IsCampaign)
                    {
                        open = false;
                        try { open = p.IsCampaignScenarioOpen(heroKey, sc); } catch { }
                    }
                    else
                    {
                        open = false;
                        try { open = p.IsScenarioUnlocked(sc.Key); } catch { }
                    }
                    bool visibleNow = visible || p.IsScenarioUnlocked(sc.Key) || sc.IsCampaign;
                    if (!visibleNow) continue;

                    JsonObject so = new JsonObject
                    {
                        ["key"] = sc.Key,
                        ["ko"] = sc.Ko,
                        ["en"] = sc.En,
                        ["pack"] = string.IsNullOrEmpty(sc.Pack) ? "core" : sc.Pack,
                        ["packName"] = PackName(string.IsNullOrEmpty(sc.Pack) ? "core" : sc.Pack),
                        ["campaign"] = sc.IsCampaign,
                        ["campKey"] = sc.CampaignKey ?? "",
                        ["order"] = sc.CampaignOrder,
                        ["open"] = open,
                        ["recommend"] = sc.Recommend ?? "",
                        ["noMods"] = sc.NoModules,
                        ["standard3"] = sc.Standard3,
                        ["pick"] = sc.ModulesPick,
                        ["hood"] = sc.Pack == "hood",
                        ["why"] = open ? "" : Why(p, heroKey, sc)
                    };
                    JsonArray mods = new JsonArray();
                    foreach (string mk in sc.Modules) mods.Add(mk);
                    so["mods"] = mods;
                    // 모조매니아 캠페인 — 체크된 장르 세트(선택 화면에서 막는다).
                    if (sc.Pack == "mojo")
                    {
                        JsonArray checkedMods = new JsonArray();
                        try
                        {
                            MojoCampaign mc0 = p.FindMojo(heroKey);
                            if (mc0 != null) foreach (string mk in mc0.CheckedModules) checkedMods.Add(mk);
                        }
                        catch { }
                        so["mojoChecked"] = checkedMods;
                    }
                    JsonArray fixedMods = new JsonArray();
                    JsonArray fixedKeys = new JsonArray();
                    foreach (string mk in sc.FixedModules)
                    {
                        ModuleInfo m = null;
                        try { m = CardDatabase.Module(mk); } catch { }
                        fixedMods.Add(m != null ? m.Ko : mk);
                        fixedKeys.Add(mk);
                    }
                    so["fixed"] = fixedMods;
                    so["fixedKeys"] = fixedKeys;

                    // 시빌 워 리더 — 메인 음모 1단계/2단계 선택 목록(사전 구성 항목에 rec 표시).
                    if (CivilWarMainSchemes.IsLeaderScenario(sc.Key))
                    {
                        JsonArray CwStage(string[] codes, string recCode)
                        {
                            JsonArray arr = new JsonArray();
                            foreach (string code in codes)
                            {
                                CardDef cd = null;
                                try { cd = CardDatabase.Get(code); } catch { }
                                arr.Add(new JsonObject
                                {
                                    ["code"] = code,
                                    ["ko"] = cd != null ? cd.Ko : code,
                                    ["rec"] = code == recCode
                                });
                            }
                            return arr;
                        }
                        so["cwMain"] = new JsonObject
                        {
                            ["stage1"] = CwStage(CivilWarMainSchemes.Stage1Options(sc.Key),
                                sc.Main.Count > 0 ? sc.Main[0].Code : ""),
                            ["stage2"] = CwStage(CivilWarMainSchemes.Stage2Options(sc.Key),
                                sc.Main.Count > 1 ? sc.Main[1].Code : "")
                        };
                    }

                    // 결정 사안 10 — 더 후드는 전체 모듈러 풀에서 7종(목록은 모듈러 플래그로 거른다).
                    // 장르 6종/썬더볼트 10종은 pickMods 로 내려준다.
                    if (sc.ModulesPick > 0)
                    {
                        JsonArray pickMods = new JsonArray();
                        List<string> pool = sc.Key == "thunderbolts"
                            ? new List<string>(Game.W93ThunderboltModuleKeys)
                            : new List<string>(Game.W66ModularKeys);
                        foreach (string mk in pool) pickMods.Add(mk);
                        so["pickMods"] = pickMods;
                    }

                    // 클리어 기록(영웅별) — 상위 2개 난이도만 내려준다(결정 사안 5·6 공통).
                    try
                    {
                        ScenarioClearRecord rec = p.FindRecord(heroKey, sc.Key);
                        if (rec != null)
                        {
                            so["recN"] = rec.Normal;
                            so["recE"] = rec.Expert;
                            so["recNT"] = rec.NormalBestTurns;
                            so["recET"] = rec.ExpertBestTurns;
                            var recTop = new JsonArray();
                            foreach (var top in rec.TopTwoRecords())
                                recTop.Add(new JsonObject
                                {
                                    ["d"] = DifficultyRules.Key(top.Difficulty),
                                    ["t"] = top.BestTurns
                                });
                            so["recTop"] = recTop;
                        }
                    }
                    catch { }

                    // 캠페인 — 단계·완료·모드·난이도 고정·모드 충돌(PC판 캠페인 창·시작 검사).
                    if (sc.IsCampaign)
                    {
                        JsonObject camp = new JsonObject();
                        try { camp["stage"] = p.CampaignStageFor(heroKey, sc.CampaignKey); } catch { camp["stage"] = 0; }
                        try { camp["done"] = p.IsCampaignCompleted(heroKey, sc.CampaignKey); } catch { camp["done"] = false; }
                        try { camp["duo"] = p.IsCampaignDuo(heroKey, sc.CampaignKey); } catch { camp["duo"] = false; }
                        try { camp["cleared"] = p.IsCampaignStageCleared(heroKey, sc); } catch { camp["cleared"] = false; }
                        // v3.17.21 (2026-12-31) — 저장된 "실패" 기록(잠금 조건은 아니지만 기록용). 캠페인
                        // 초기화 버튼을 진행 중·완료·실패한 캠페인에 보여 주는 데 쓴다.
                        try { camp["failed"] = CampaignFailedFlag(p, heroKey, sc.CampaignKey); } catch { camp["failed"] = false; }
                        try
                        {
                            bool? vx = p.CampaignVillainExpert(heroKey, sc.CampaignKey);
                            if (vx.HasValue) camp["villainExpert"] = vx.Value ? "expert" : "normal";
                        }
                        catch { }
                        try
                        {
                            bool? ex = p.CampaignExpert(heroKey, sc.CampaignKey);
                            if (ex.HasValue) camp["campaignExpert"] = ex.Value;
                        }
                        catch { }
                        try
                        {
                            camp["conflictSolo"] = p.CampaignModeConflict(heroKey, sc, false);
                            camp["conflictDuo"] = p.CampaignModeConflict(heroKey, sc, true);
                        }
                        catch { }
                        so["camp"] = camp;
                        // 멀티 M-5a — 호스트 진행도에 저장된 듀오 캠페인 영웅 쌍.
                        // campHeroes는 지금 메뉴 영웅 기준, campHeroesByHero는 호스트 영웅별 전체다.
                        try
                        {
                            List<string> pair = p.CampaignDuoHeroPair(sc.CampaignKey, heroKey);
                            if (pair != null && pair.Count == 2)
                            {
                                JsonArray campHeroes = new JsonArray();
                                foreach (string h in pair) campHeroes.Add(h);
                                so["campHeroes"] = campHeroes;
                            }
                            Dictionary<string, List<string>> pairs = p.CampaignDuoHeroPairs(sc.CampaignKey);
                            if (pairs.Count > 0)
                            {
                                JsonObject byHero = new JsonObject();
                                foreach (KeyValuePair<string, List<string>> kv in pairs)
                                {
                                    JsonArray arr = new JsonArray();
                                    foreach (string h in kv.Value) arr.Add(h);
                                    byHero[kv.Key] = arr;
                                }
                                so["campHeroesByHero"] = byHero;
                            }
                        }
                        catch { }
                    }

                    JsonArray villains = new JsonArray();
                    try { foreach (string v in sc.Villains(Difficulty.Normal)) villains.Add(v); } catch { }
                    so["villains"] = villains;
                    // v3 — 시나리오 타일 그림: 첫 빌런 초상화(카드 이미지에서 커팅), 첫 메인 음모 카드(cards/{code}.webp).
                    try { so["villain"] = sc.Villains(Difficulty.Normal).Count > 0 ? sc.Villains(Difficulty.Normal)[0] : ""; } catch { so["villain"] = ""; }
                    try { so["scheme"] = sc.Main.Count > 0 ? sc.Main[0].Code : ""; } catch { so["scheme"] = ""; }
                    a.Add(so);
                }
            }
            catch { }
            return a;
        }

        private static string Why(Progress p, string heroKey, ScenarioInfo sc)
        {
            return LockReason(p, heroKey, sc);
        }

        /// <summary>v3.17.21 (2026-12-31) — 캠페인 슬롯에 저장된 실패 기록 읽기(잠금 판정에는 쓰지 않는다).</summary>
        private static bool CampaignFailedFlag(Progress p, string heroKey, string campaignKey)
        {
            if (p == null || string.IsNullOrEmpty(campaignKey)) return false;
            if (campaignKey == Progress.GmwCampaignKey) { GmwCampaign c = p.FindGmw(heroKey); return c != null && c.Failed; }
            if (campaignKey == Progress.MtsCampaignKey) { MtsCampaign c = p.FindMts(heroKey); return c != null && c.Failed; }
            if (campaignKey == Progress.SmCampaignKey) { SmCampaign c = p.FindSm(heroKey); return c != null && c.Failed; }
            if (campaignKey == Progress.W6CampaignKey) { W6Campaign c = p.FindW6(heroKey); return c != null && c.Failed; }
            if (campaignKey == Progress.NeCampaignKey) { W72Campaign c = p.FindNe(heroKey); return c != null && c.Failed; }
            if (campaignKey == Progress.AoACampaignKey) { AoACampaign c = p.FindAoA(heroKey); return c != null && c.Failed; }
            if (campaignKey == Progress.AoSCampaignKey) { AoSCampaign c = p.FindAoS(heroKey); return c != null && c.Failed; }
            if (campaignKey == Progress.FneCampaignKey) { FneCampaign c = p.FindFne(heroKey); return c != null && c.Failed; }
            if (campaignKey == Progress.MojoCampaignKey) { MojoCampaign c = p.FindMojo(heroKey); return c != null && c.Failed; }
            CampaignSave s = p.FindCampaign(heroKey);
            return s != null && s.Failed;
        }

        /// <summary>잠긴 까닭 한 줄 — PC판 CampaignLockText · UnlockRequirementText 와 같은 문구.</summary>
        public static string LockReason(Progress p, string heroKey, ScenarioInfo sc)
        {
            if (sc == null) return "";
            try
            {
                if (sc.IsCampaign)
                {
                    if (p.IsCampaignStageCleared(heroKey, sc))
                        return "이미 클리어한 단계입니다 (초기화 후 재도전).";
                    if (p.IsCampaignCompleted(heroKey, sc.CampaignKey))
                        return "이미 클리어한 캠페인입니다.";
                    return "캠페인 " + sc.CampaignOrder + "번째 — " + (sc.CampaignOrder - 1) + "번째 시나리오를 먼저 클리어해야 열립니다.";
                }
                return p.UnlockRequirementText(sc.Key);
            }
            catch { return ""; }
        }

        private static JsonArray Modules(Progress p)
        {
            JsonArray a = new JsonArray();
            try
            {
                foreach (ModuleInfo m in CardDatabase.Modules)
                {
                    bool unlocked = true;
                    string pack = "core";
                    try { unlocked = ModuleCatalog.Unlocked(m, p); } catch { }
                    try { pack = ModuleCatalog.PackOf(m); } catch { }
                    // 대표 카드 코드 — 모듈러 타일에 그림(cards/{code}.webp)을 입힌다.
                    string rep = "";
                    try
                    {
                        foreach (string code in m.Cards)
                            if (CardDatabase.All.ContainsKey(code)) { rep = code; break; }
                    }
                    catch { }
                    a.Add(new JsonObject
                    {
                        ["key"] = m.Key,
                        ["ko"] = m.Ko,
                        ["en"] = m.En,
                        ["pack"] = pack,
                        ["rep"] = rep,
                        ["unlocked"] = unlocked,
                        // 결정 사안 18 — 캠페인 전용 모듈러는 일반 선택 풀에서 제외한다.
                        ["campaignOnly"] = ModuleCatalog.IsCampaignOnly(m.Key),
                        // 결정 사안 4 — 호프·롱샷은 개수 밖 추가 토글 전용.
                        ["extra"] = ModuleCatalog.IsExtra(m.Key),
                        // 결정 사안 13 — 표준 II·전문가 II는 모듈러 목록 맨 밑 대체 세트 토글 전용.
                        ["replacement"] = ModuleCatalog.IsReplacementToggle(m.Key),
                        // 결정 사안 10 — 더 후드 7종 풀에 들어가는가.
                        ["hoodEligible"] = ModuleCatalog.IsHoodEligible(m.Key)
                    });
                }
            }
            catch { }
            return a;
        }

        private static JsonArray PackOrder()
        {
            var order = new List<string> { "core", "gob", "twc", "trors" };
            try
            {
                foreach (ScenarioInfo s in CardDatabase.Scenarios)
                {
                    string p = string.IsNullOrEmpty(s.Pack) ? "core" : s.Pack;
                    if (!order.Contains(p)) order.Add(p);
                }
            }
            catch { }
            JsonArray a = new JsonArray();
            foreach (string p in order) a.Add(new JsonObject { ["key"] = p, ["name"] = PackName(p) });
            return a;
        }

        /// <summary>상품 팩 이름 — PC판 Menu.PackName 과 같은 표기.</summary>
        public static string PackName(string pack)
        {
            switch (pack)
            {
                case null:
                case "":
                case "core": return "코어";
                case "gob": return "그린 고블린";
                case "twc": return "렉킹 크루";
                case "trors": return "레드 스컬의 부상";
                case "toafk": return "과거와 미래의 캉";
                case "gmw": return "갤럭시의 수배자들";
                case "mts": return "매드 타이탄의 그림자";
                case "hood": return "더 후드";
                case "sm": return "사악한 동기";
                case "wave1b": return "Wave 1 영웅";
                case "wave1": return "Wave 1";
                case "wave2": return "Wave 2";
                case "wave3": return "Wave 3";
                case "wave4": return "Wave 4";
                case "wave5": return "Wave 5";
                case "wave6": return "Wave 6";
                case "wave7": return "Wave 7";
                case "wave8": return "Wave 8";
                case "wave9": return "Wave 9";
                case "wave10": return "Wave 10";
                case "wave11": return "Wave 11";
                case "ant": return "앤트맨";
                case "wsp": return "와스프";
                case "qsv": return "퀵실버";
                case "scw": return "스칼렛 위치";
                case "stld": return "스타로드";
                case "gam": return "가모라";
                case "drax": return "드랙스";
                case "vnm": return "베놈";
                case "nebu": return "네뷸라";
                case "warm": return "워 머신";
                case "valk": return "발키리";
                case "vision": return "비전";
                case "nova": return "노바";
                case "ironheart": return "아이언하트";
                case "spiderham": return "스파이더햄";
                case "spdr": return "SP//dr";
                case "mut_gen": return "뮤턴트 제네시스";
                case "cyclops": return "사이클롭스";
                case "phoenix": return "피닉스";
                case "wolverine": return "울버린";
                case "storm": return "스톰";
                case "gambit": return "갬빗";
                case "rogue": return "로그";
                case "mojo": return "모조매니아";
                case "next_evol": return "넥스트 에볼루션";
                case "psylocke": return "사일록";
                case "angel": return "엔젤";
                case "x23": return "X-23";
                case "deadpool": return "데드풀";
                case "iceman": return "아이스맨";
                case "aoa": return "에이지 오브 아포칼립스";
                case "bishop": return "비숍";
                case "magik": return "매직";
                case "jubilee": return "주빌리";
                case "ncrawler": return "나이트크롤러";
                case "magneto": return "매그니토";
                case "aos": return "에이전트 오브 S.H.I.E.L.D.";
                case "bp":
                case "black-panther-shuri": return "블랙 팬서 (슈리)";
                case "silk": return "실크";
                case "falcon": return "팔콘";
                case "winter":
                case "winter-soldier": return "윈터 솔저";
                case "tt": return "트릭스터 테이크오버";
                case "cw": return "시빌 워";
                case "synthezoid": return "신서조이드 스맥다운";
                case "wonder_man":
                case "wonder-man": return "원더맨";
                case "hercules": return "헤라클레스";
                case "fne": return "악을 두려워 말라";
                case "daredevil": return "데어데블";
                case "echo": return "에코";
                case "jessica_jones":
                case "jessica-jones": return "제시카 존스";
                case "luke_cage":
                case "luke-cage": return "루크 케이지";
                case "elektra": return "엘렉트라";
                case "iron_fist":
                case "iron-fist": return "아이언 피스트";
                case "tigra": return "티그라";
                case "hulkling": return "헐클링";
                case "maria-hill": return "마리아 힐";
                case "nick-fury": return "닉 퓨리";
                default: return pack;
            }
        }

        // ────────────────────────────────────────── 내 덱 목록

        public static JsonArray Decks(Progress progress)
        {
            JsonArray a = new JsonArray();
            foreach (SavedDeck sd in MobileStore.Decks())
            {
                if (sd == null || sd.Deck == null) continue;
                JsonObject o = new JsonObject
                {
                    ["path"] = sd.Path ?? "",
                    ["name"] = string.IsNullOrWhiteSpace(sd.Name) ? "내 덱" : sd.Name,
                    ["hero"] = sd.Deck.HeroKey ?? "",
                    ["heroKo"] = DeckStore.HeroName(sd.Deck.HeroKey),
                    ["total"] = sd.Deck.Total,
                    ["aspect"] = SafeAspect(sd.Deck),
                    ["aspectKey"] = sd.Deck.AspectKey ?? ""
                };
                DeckCheck chk = null;
                try { chk = DeckRules.Check(sd.Deck, progress); } catch { }
                o["valid"] = chk != null && chk.Valid;
                o["summary"] = chk != null ? chk.Summary : "";
                a.Add(o);
            }
            return a;
        }

        private static string SafeAspect(DeckDefinition deck)
        {
            try { return deck.AspectName; } catch { return "공용"; }
        }

        // ────────────────────────────────────────── 덱 빌딩(편집기)

        /// <summary>덱 편집 화면의 필터 — PC판 DeckBuilder 의 성향 탭·종류·비용·자원·검색과 같다.</summary>
        public sealed class DeckFilter
        {
            public string Aspect = "justice";   // justice / leadership / aggression / protection / pool / basic
            public string Type = "전체";         // 전체 / 동료 / 업그레이드 / 서포트 / 이벤트 / 자원
            public string Cost = "전체";         // 전체 / 0 / 1 / 2 / 3+
            public string Res = "전체";          // 전체 / 정신 / 육체 / 에너지 / 만능
            public string Wave = "전체";         // 전체 / Wave1 ~ Wave11 (카드팩 코드 기준)
            public string Query = "";
            public string View = "pool";        // deck(추가한 카드만) / pool(공용 풀) / signature(고유 카드 보기) / nemesis(숙적 세트 보기)
        }

        /// <summary>덱 편집 화면 전체 상태 — 내 덱 카드 목록 + 고를 수 있는 카드 풀 + 검증 결과.</summary>
        public static JsonObject DeckState(DeckDefinition deck, string savedPath, Progress progress, DeckFilter f)
        {
            JsonObject o = new JsonObject();
            o["t"] = "deck";
            o["saved"] = savedPath ?? "";
            try { o["poolUnlocked"] = progress != null && progress.IsHeroUnlocked("deadpool"); } catch { o["poolUnlocked"] = false; }
            // 웨이브 필터는 해금된 웨이브까지만 보여 준다(PC판 DeckBuilder와 같다).
            // 진행도 초기화 등으로 잠긴 웨이브가 선택돼 있으면 전체로 되돌린다.
            List<int> unlockedWaves = DeckRules.UnlockedWaves(progress);
            if (f != null && !string.IsNullOrEmpty(f.Wave) && f.Wave != "전체" &&
                (!f.Wave.StartsWith("Wave") ||
                 !int.TryParse(f.Wave.Substring(4), out int selectedWave) ||
                 !unlockedWaves.Contains(selectedWave)))
                f.Wave = "전체";
            JsonArray waves = new JsonArray();
            foreach (int wave in unlockedWaves) waves.Add(wave);
            o["waves"] = waves;
            o["deck"] = DeckDetail(deck, progress);
            o["view"] = f != null ? f.View : "pool";
            JsonObject filter = new JsonObject();
            if (f != null)
            {
                filter["aspect"] = f.Aspect;
                filter["type"] = f.Type;
                filter["cost"] = f.Cost;
                filter["res"] = f.Res;
                filter["wave"] = f.Wave;
                filter["q"] = f.Query;
            }
            o["filter"] = filter;
            o["pool"] = Pool(deck, progress, f);
            return o;
        }

        /// <summary>덱 한 벌 — 이름·영웅·성향·장수 + 담긴 카드 + 검증.</summary>
        public static JsonObject DeckDetail(DeckDefinition deck, Progress progress)
        {
            JsonObject o = new JsonObject();
            if (deck == null)
            {
                o["empty"] = true;
                return o;
            }
            o["empty"] = false;
            o["name"] = string.IsNullOrWhiteSpace(deck.Name) ? "새 덱" : deck.Name;
            o["hero"] = deck.HeroKey ?? "";
            o["heroKo"] = DeckStore.HeroName(deck.HeroKey);
            o["heroChosen"] = !string.IsNullOrEmpty(deck.HeroKey) && SafeHero(deck.HeroKey) != null;
            o["aspect"] = SafeAspect(deck);
            o["aspectKey"] = deck.AspectKey ?? "";
            // 다른 성향 탭을 눌렀을 때 확인창이 필요한지(빠지는 장수) — PC판과 같은 판정.
            var switchRemoves = new JsonObject();
            foreach (Faction f in DeckRules.Aspects)
                switchRemoves[DeckDefinition.AspectKeyOf(f)] = DeckRules.AspectSwitchRemoveCount(deck, f);
            o["aspectSwitchRemoves"] = switchRemoves;
            o["total"] = deck.Total;
            o["entries"] = deck.EntryTotal;

            JsonArray cards = new JsonArray();
            foreach (DeckEntry e in deck.Cards)
            {
                if (e == null || e.Count <= 0) continue;
                CardDef d = null;
                try { d = CardDatabase.Get(e.Code); } catch { }
                if (d == null) continue;
                cards.Add(CardBrief(d, e.Count));
            }
            o["cards"] = cards;

            JsonArray sig = new JsonArray();
            try
            {
                foreach (DeckEntry e in DeckRules.Signature(deck.HeroKey))
                {
                    CardDef d = CardDatabase.Get(e.Code);
                    if (d == null) continue;
                    sig.Add(CardBrief(d, e.Count));
                }
            }
            catch { }
            o["signature"] = sig;

            DeckCheck chk = null;
            try { chk = DeckRules.Check(deck, progress); } catch { }
            o["valid"] = chk != null && chk.Valid;
            o["summary"] = chk != null ? chk.Summary : "";
            JsonArray problems = new JsonArray();
            if (chk != null) foreach (string p in chk.Problems) problems.Add(p);
            o["problems"] = problems;
            return o;
        }

        private static JsonObject CardBrief(CardDef d, int count)
        {
            JsonObject co = new JsonObject
            {
                ["code"] = d.Code,
                ["name"] = d.Ko,
                ["sub"] = string.IsNullOrEmpty(d.Subname) ? d.Stage : Game.SubnameKo(d.Subname),
                ["type"] = d.TypeName,
                ["faction"] = d.FactionName,
                ["cost"] = d.Cost,
                ["count"] = count,
                // 상세(롱프레스/탭)에 본문 전체와 키워드 설명을 붙이려면 잘린 문구로는
                // 뒤쪽 키워드를 놓친다 — 덱/고유 카드도 본문을 그대로 보낸다(2026-12-17).
                ["text"] = d.Text ?? "",
                ["traits"] = BoardSnapshot.TraitsKo(d),
                ["atkBonus"] = BoardSnapshot.AtkBonusOf(d),
                ["schBonus"] = BoardSnapshot.SchBonusOf(d),
                // v3.17.20 — 카드 상세의 아이콘 이름·키워드 설명(덱 빌더·마켓)이 카드 실물 아이콘을 읽게 싣는다.
                ["hazard"] = CardIcons.Hazard(d),
                ["crisis"] = CardIcons.Crisis(d) > 0,
                ["accel"] = CardIcons.Accel(d),
                ["amplify"] = CardIcons.Amplify(d)
            };
            JsonArray res = new JsonArray();
            if (d.Res != null) foreach (string r in d.Res) res.Add(r);
            co["res"] = res;
            co["unique"] = d.Unique;
            co["limit"] = SafeLimit(d);
            return co;
        }

        private static int SafeLimit(CardDef d)
        {
            try { return DeckRules.LimitOf(d); } catch { return d.Unique ? 1 : 3; }
        }

        /// <summary>
        /// 고를 수 있는 카드 풀 — PC판 DeckBuilder.RefreshPool 과 같은 규칙:
        /// 해금된 팩 카드만 · 영웅 고유 카드 제외 · 성향 탭 ·
        /// 종류·비용·자원·검색 필터. '고유'·'숙적' 보기는 그 영웅의 카드만 보여 준다.
        /// </summary>
        private static JsonArray Pool(DeckDefinition deck, Progress progress, DeckFilter f)
        {
            JsonArray a = new JsonArray();
            if (deck == null || string.IsNullOrEmpty(deck.HeroKey) || SafeHero(deck.HeroKey) == null) return a;
            if (f == null) f = new DeckFilter();

            try
            {
                // 평상시 보기는 덱에 추가한 카드만 — 풀 카드는 내려보내지 않는다(화면이 덱 목록으로 그린다).
                if (f.View == "deck") return a;
                // 고유 카드 보기 — PC판 DeckBuilder 고유카드 보기와 같이 그 영웅의 고유 카드만, 읽기 전용.
                if (f.View == "signature")
                {
                    foreach (DeckEntry e in DeckRules.Signature(deck.HeroKey))
                    {
                        CardDef d = CardDatabase.Get(e.Code);
                        if (d == null) continue;
                        a.Add(PoolCard(deck, d, e.Count, true));
                    }
                    return a;
                }
                // 숙적 세트 보기 — PC판 NemesisEntries 순서(의무 → 숙적 하수인 → 부가 음모 → 배신), 읽기 전용.
                if (f.View == "nemesis")
                {
                    HeroDeckInfo h = SafeHero(deck.HeroKey);
                    var codes = new List<string>();
                    if (h != null && !string.IsNullOrEmpty(h.Obligation)) codes.Add(h.Obligation);
                    foreach (string code in CardDatabase.NemesisSet(deck.HeroKey))
                        if (!codes.Contains(code)) codes.Add(code);
                    int Rank(string code)
                    {
                        if (h != null && code == h.Obligation) return 0;
                        if (!CardDatabase.All.TryGetValue(code, out CardDef cd)) return 9;
                        if (code == h.NemesisMinion) return 1;
                        if (cd.Kind == CardType.Obligation) return 2;
                        if (cd.Kind == CardType.Minion) return 3;
                        if (code == h.NemesisScheme) return 4;
                        if (cd.Kind == CardType.SideScheme) return 5;
                        if (cd.Kind == CardType.Treachery) return 6;
                        if (cd.Kind == CardType.Attachment) return 7;
                        return 8;
                    }
                    foreach (string code in codes.OrderBy(Rank).ThenBy(c => c, StringComparer.Ordinal))
                    {
                        CardDef d = null;
                        try { d = CardDatabase.Get(code); } catch { }
                        if (d == null) continue;
                        a.Add(PoolCard(deck, d, 0, true));
                    }
                    return a;
                }

                // 데드풀 미해금이면 'Pool 성향 카드는 내려보내지 않는다(탭 자체를 숨기는 PC판과 같다).
                if (f.Aspect == "pool" && (progress == null || !progress.IsHeroUnlocked("deadpool"))) return a;
                Faction tab = DeckDefinition.AspectFromKey(f.Aspect);
                if (tab == Faction.Basic && !string.IsNullOrEmpty(f.Aspect) && f.Aspect != "basic")
                    tab = Faction.Justice;
                string q = (f.Query ?? "").Trim();

                List<CardDef> pool = DeckRules.Pool(progress);
                pool.Sort((x, y) =>
                {
                    int cx = x.Cost < 0 ? 99 : x.Cost, cy = y.Cost < 0 ? 99 : y.Cost;
                    if (cx != cy) return cx.CompareTo(cy);
                    return string.CompareOrdinal(x.Ko ?? "", y.Ko ?? "");
                });
                foreach (CardDef d in pool)
                {
                    if (DeckRules.IsIdentitySpecific(d)) continue;
                    bool cyclopsXM = false;
                    try { cyclopsXM = DeckRules.IsCyclops(deck.HeroKey) && DeckRules.IsAnyAspectXMenAlly(d); } catch { }
                    if (d.Faction != tab && !cyclopsXM) continue;
                    if (f.Type != "전체" && d.TypeName != f.Type) continue;
                    if (f.Cost != "전체")
                    {
                        if (d.Cost < 0) continue;
                        if (f.Cost == "0" && d.Cost != 0) continue;
                        if (f.Cost == "1" && d.Cost != 1) continue;
                        if (f.Cost == "2" && d.Cost != 2) continue;
                        if (f.Cost == "3+" && d.Cost < 3) continue;
                    }
                    if (f.Res != "전체")
                    {
                        string want = f.Res == "정신" ? "mental" : f.Res == "육체" ? "physical"
                            : f.Res == "에너지" ? "energy" : "wild";
                        if (d.Res == null || !d.Res.Contains(want)) continue;
                    }
                    // PC판 DeckBuilder — Wave1~Wave11 필터(카드팩 코드 기준).
                    if (!string.IsNullOrEmpty(f.Wave) && f.Wave != "전체" && f.Wave.Length > 4)
                    {
                        int wave = 1, wantWave;
                        try { wave = DeckRules.WaveOf(d); } catch { }
                        if (int.TryParse(f.Wave.Substring(4), out wantWave) && wave != wantWave) continue;
                    }
                    // 검색은 이름·본문뿐 아니라 특성(테크/Tech)·키워드까지 본다(2026-12-26).
                    if (q.Length > 0 && !DeckRules.SearchMatches(d, q)) continue;
                    a.Add(PoolCard(deck, d, deck.CountOf(d.Code), false));
                }
            }
            catch { }
            return a;
        }

        private static JsonObject PoolCard(DeckDefinition deck, CardDef d, int inDeck, bool readOnly)
        {
            JsonObject o = CardBrief(d, 1);
            o["inDeck"] = inDeck;
            o["readOnly"] = readOnly;
            // 성향 때문에 못 넣는 카드는 화면에서 흑백으로 보여 준다(실제 차단과 같은 판정).
            try { o["aspectBlocked"] = !readOnly && DeckRules.AspectBlockReason(deck, d) != null; }
            catch { o["aspectBlocked"] = false; }
            int w = 1;
            try { w = DeckRules.WaveOf(d); } catch { }
            o["wave"] = w;
            JsonArray res = new JsonArray();
            if (d.Res != null) foreach (string r in d.Res) res.Add(r);
            o["res"] = res;
            return o;
        }

        // ────────────────────────────────────────── 캠페인 정보 창

        /// <summary>PC판 ShowCampaignPanel 의 요약 — 단계·완료·모드·기록(마켓·평판·역할).</summary>
        public static JsonObject Campaign(string progressHero, string scenarioKey, Progress p, string hero2 = "")
        {
            JsonObject o = new JsonObject();
            o["t"] = "campaign";
            ScenarioInfo sc = null;
            try { sc = CardDatabase.Scenario(scenarioKey); } catch { }
            if (sc == null || !sc.IsCampaign) { o["ok"] = false; return o; }
            o["ok"] = true;
            o["scenario"] = sc.Ko;
            o["campaign"] = sc.CampaignKey;
            o["order"] = sc.CampaignOrder;
            JsonArray stages = new JsonArray();
            try
            {
                for (int i = 1; i <= 6; i++)
                {
                    ScenarioInfo step = Progress.CampaignScenario(sc.CampaignKey, i);
                    if (step == null) continue;
                    JsonObject so = new JsonObject
                    {
                        ["key"] = step.Key,
                        ["ko"] = step.Ko,
                        ["order"] = step.CampaignOrder,
                        ["open"] = p.IsCampaignScenarioOpen(progressHero, step),
                        ["cleared"] = p.IsCampaignStageCleared(progressHero, step)
                    };
                    stages.Add(so);
                }
            }
            catch { }
            o["stages"] = stages;
            try { o["stage"] = p.CampaignStageFor(progressHero, sc.CampaignKey); } catch { }
            try { o["done"] = p.IsCampaignCompleted(progressHero, sc.CampaignKey); } catch { }
            try { o["duo"] = p.IsCampaignDuo(progressHero, sc.CampaignKey); } catch { }
            try
            {
                bool? ex = p.CampaignExpert(progressHero, sc.CampaignKey);
                o["campaignExpert"] = ex.HasValue ? (ex.Value ? "expert" : "normal") : "";
            }
            catch { }
            try
            {
                bool? vx = p.CampaignVillainExpert(progressHero, sc.CampaignKey);
                o["villainExpert"] = vx.HasValue ? (vx.Value ? "expert" : "normal") : "";
            }
            catch { }
            try { CampaignDetails(o, p, progressHero, hero2, sc); }
            catch (Exception ex) { o["detailError"] = ex.Message; }
            return o;
        }

        /// <summary>
        /// 캠페인마다 다른 진행 내용 — PC판 ShowCampaignPanel 이 보여 주는 것 중 모바일에 옮긴 것.
        ///   · 갤럭시의 수배자들: 유닛·보유 마켓 카드·구매 가능한 마켓(유닛 소비)
        ///   · 사악한 동기: 평판·S.H.I.E.L.D. 기술·오스본 기술·성향 우대/Planning Ahead
        ///   · 뮤턴트 제네시스: 플레이어 역할 선택
        ///   · 그 밖의 캠페인: 단계·완료·실패·캠페인 덱 카드 요약
        /// </summary>
        private static void CampaignDetails(JsonObject o, Progress p, string heroKey, string hero2, ScenarioInfo sc)
        {
            string ck = sc.CampaignKey;
            if (ck == Progress.GmwCampaignKey)
            {
                GmwCampaign g = p.FindGmw(heroKey);
                if (g == null) { o["note"] = "진행 기록 없음"; return; }
                o["units"] = g.Units;
                JsonArray bought = new JsonArray();
                try { foreach (string code in g.Market) bought.Add(CardName(code)); } catch { }
                o["owned"] = bought;
                // 플레이어별 유닛·보유(듀오면 2인분)
                JsonArray seats = new JsonArray();
                string[] keys = string.IsNullOrEmpty(hero2) ? new[] { heroKey } : new[] { heroKey, hero2 };
                for (int i = 0; i < keys.Length; i++)
                {
                    string pk = keys[i];
                    if (i == 1 && keys[1] == keys[0]) pk = keys[1] + "#2";
                    GmwPlayerRecord rec = null;
                    try { rec = g.FindRecord(pk); } catch { }
                    JsonObject so = new JsonObject
                    {
                        ["i"] = i,
                        ["label"] = (i + 1) + "P",
                        ["hero"] = DeckStore.HeroName(keys[i]),
                        ["units"] = rec != null ? rec.Units : (i == 0 ? g.Units : 0),
                        ["playerKey"] = pk
                    };
                    JsonArray own = new JsonArray();
                    try
                    {
                        foreach (string code in (rec != null ? rec.Market : (i == 0 ? g.Market : new List<string>())))
                        {
                            CardDef od = null;
                            try { od = CardDatabase.Get(code); } catch { }
                            bool refundable = rec != null && rec.MarketStages != null
                                && rec.MarketStages.TryGetValue(code, out int bs) && bs == g.Stage;
                            own.Add(new JsonObject
                            {
                                ["code"] = code, ["name"] = CardName(code),
                                ["cost"] = Progress.GmwMarketCost(code),
                                ["type"] = od != null ? od.TypeName : "",
                                ["text"] = od != null ? (od.Text ?? "") : "",
                                ["traits"] = BoardSnapshot.TraitsKo(od),
                                ["atkBonus"] = BoardSnapshot.AtkBonusOf(od),
                                ["schBonus"] = BoardSnapshot.SchBonusOf(od),
                                ["hazard"] = CardIcons.Hazard(od),
                                ["crisis"] = CardIcons.Crisis(od) > 0,
                                ["accel"] = CardIcons.Accel(od),
                                ["amplify"] = CardIcons.Amplify(od),
                                ["refundable"] = refundable
                            });
                        }
                    }
                    catch { }
                    so["owned"] = own;
                    seats.Add(so);
                }
                o["seats"] = seats;

                // 구매 목록 — 캠페인 그룹이 이미 가진 카드는 뺀다(PC판과 같다).
                HashSet<string> ownedAll = new HashSet<string>();
                try { foreach (string code in g.Market) ownedAll.Add(code); } catch { }
                try { foreach (GmwPlayerRecord r in g.Players.Values) if (r != null && r.Market != null) foreach (string code in r.Market) ownedAll.Add(code); } catch { }
                JsonArray market = new JsonArray();
                try
                {
                    foreach (string code in Progress.GmwMarketPool())
                    {
                        int cost = Progress.GmwMarketCost(code);
                        if (cost <= 0 || ownedAll.Contains(code)) continue;
                        CardDef md = null;
                        try { md = CardDatabase.Get(code); } catch { }
                        market.Add(new JsonObject
                        {
                            ["code"] = code,
                            ["name"] = CardName(code),
                            ["cost"] = cost,
                            ["type"] = md != null ? md.TypeName : "",
                            ["text"] = md != null ? (md.Text ?? "") : "",
                            ["traits"] = BoardSnapshot.TraitsKo(md),
                            ["atkBonus"] = BoardSnapshot.AtkBonusOf(md),
                            ["schBonus"] = BoardSnapshot.SchBonusOf(md),
                            ["hazard"] = CardIcons.Hazard(md),
                            ["crisis"] = CardIcons.Crisis(md) > 0,
                            ["accel"] = CardIcons.Accel(md),
                            ["amplify"] = CardIcons.Amplify(md)
                        });
                    }
                }
                catch { }
                o["market"] = market;
            }
            else if (ck == Progress.SmCampaignKey)
            {
                SmCampaign sm = p.FindSm(heroKey);
                if (sm == null) { o["note"] = "진행 기록 없음"; return; }
                try { sm.LoadReputationRecords(); } catch { }
                o["reputation"] = sm.Reputation;
                JsonArray tech = new JsonArray();
                for (int i = 0; i < 2; i++)
                {
                    if (i == 1 && string.IsNullOrEmpty(hero2)) break;
                    string cur = null;
                    try { sm.ShieldTech.TryGetValue(i, out cur); } catch { }
                    JsonObject so = new JsonObject
                    {
                        ["i"] = i,
                        ["label"] = (i + 1) + "P " + DeckStore.HeroName(i == 0 ? heroKey : hero2),
                        ["tech"] = !string.IsNullOrEmpty(cur) ? CardName(cur) : (sm.Reputation >= 1 ? "다음 셋업에서 무작위 3장 중 선택" : "평판 1 노드 도달 후 선택")
                    };
                    string aspect = null, plan = null;
                    try { if (i < sm.AspectFavor.Count) aspect = sm.AspectFavor[i]; } catch { }
                    try { if (i < sm.PlanningAhead.Count) plan = sm.PlanningAhead[i]; } catch { }
                    if (!string.IsNullOrEmpty(aspect)) so["aspectFavor"] = CardName(aspect);
                    if (!string.IsNullOrEmpty(plan)) so["planningAhead"] = CardName(plan);
                    tech.Add(so);
                }
                o["tech"] = tech;
                JsonArray osborn = new JsonArray();
                try { foreach (string code in sm.OsbornTech) osborn.Add(CardName(code)); } catch { }
                o["osborn"] = osborn;
                o["track"] = "평판 트랙: 1 S.H.I.E.L.D. 기술 · 5 추가 멀리건 · 9 성향 우대 · 13 기술 개량 · 17 Planning Ahead · 21 헬리캐리어 · 25 심비오트 슈트";
            }
            else if (ck == Progress.W6CampaignKey)
            {
                W6Campaign w6 = p.FindW6(heroKey);
                if (w6 == null) { o["note"] = "진행 기록 없음"; return; }
                JsonArray roles = new JsonArray();
                for (int i = 0; i < 2; i++)
                {
                    if (i == 1 && string.IsNullOrEmpty(hero2)) break;
                    string cur = null;
                    try { w6.Roles.TryGetValue(i, out cur); } catch { }
                    JsonObject so = new JsonObject
                    {
                        ["i"] = i,
                        ["label"] = (i + 1) + "P " + DeckStore.HeroName(i == 0 ? heroKey : hero2),
                        ["role"] = cur ?? "",
                        ["roleName"] = string.IsNullOrEmpty(cur) ? "정하지 않음" : Progress.W6RoleName(cur)
                    };
                    JsonArray opts = new JsonArray();
                    foreach (string rk in Progress.W6RoleKeys)
                        opts.Add(new JsonObject { ["key"] = rk, ["name"] = Progress.W6RoleName(rk) });
                    so["options"] = opts;
                    roles.Add(so);
                }
                o["roles"] = roles;
                JsonArray log = new JsonArray();
                try { foreach (string key in w6.SideSchemesDefeated) { ScenarioInfo sk = CardDatabase.Scenario(key); log.Add((sk != null ? sk.Ko : key) + " 격파"); } } catch { }
                try { if (w6.Jubilee) log.Add("쥬빌리"); } catch { }
                try { if (w6.Captives.Count > 0) { var names = new List<string>(); foreach (string c in w6.Captives) names.Add(CardName(c)); log.Add("포로: " + string.Join(", ", names)); } } catch { }
                o["log"] = log;
            }
            else if (ck == Progress.MojoCampaignKey)
            {
                MojoCampaign mc = p.FindMojo(heroKey);
                if (mc == null) { o["note"] = "진행 기록 없음"; return; }
                o["summaryStage"] = mc.Stage;
                o["summaryDone"] = mc.Completed;
                JsonArray log = new JsonArray();
                log.Add("롱샷: " + (mc.Stage == 0 ? "마고그 셋업 때 조우 덱에 섞습니다"
                    : mc.LongshotInPlay ? "지난 시나리오 끝에 플레이 영역에 있었습니다 (공개 가능)"
                    : "지난 시나리오 끝에 플레이 영역에 없었습니다 (조우 덱에 섞음)"));
                var genreNames = new List<string>();
                foreach (string k in mc.CheckedModules)
                {
                    ModuleInfo mi = null;
                    try { mi = CardDatabase.Module(k); } catch { }
                    genreNames.Add(mi != null ? mi.Ko : k);
                }
                log.Add("체크된 장르: " + (genreNames.Count > 0 ? string.Join(", ", genreNames) : "없음"));
                foreach (var kv in mc.RecordedCards)
                    if (kv.Value != null && kv.Value.Count > 0)
                    {
                        var names = new List<string>();
                        foreach (string code in kv.Value) names.Add(CardName(code));
                        log.Add((kv.Key + 1) + "P 기록: " + string.Join(", ", names));
                    }
                if (mc.PartyHp.Count > 0) log.Add("이월 체력: " + string.Join(" · ", mc.PartyHp));
                o["log"] = log;
            }
            else
            {
                // 그 밖의 캠페인 — 단계·완료·실패만 요약한다.
                int stage = 0;
                bool done = false, failed = false;
                try { stage = p.CampaignStageFor(heroKey, ck); } catch { }
                try { done = p.IsCampaignCompleted(heroKey, ck); } catch { }
                try
                {
                    switch (ck)
                    {
                        case Progress.MtsCampaignKey: { MtsCampaign c = p.FindMts(heroKey); if (c != null) { failed = c.Failed; done = done || c.Completed; } break; }
                        case Progress.NeCampaignKey: { W72Campaign c = p.FindNe(heroKey); if (c != null) { failed = c.Failed; done = done || c.Completed; } break; }
                        case Progress.AoACampaignKey: { AoACampaign c = p.FindAoA(heroKey); if (c != null) { failed = c.Failed; done = done || c.Completed; } break; }
                        case Progress.AoSCampaignKey: { AoSCampaign c = p.FindAoS(heroKey); if (c != null) { failed = c.Failed; done = done || c.Completed; } break; }
                        case Progress.FneCampaignKey: { FneCampaign c = p.FindFne(heroKey); if (c != null) { failed = c.Failed; done = done || c.Completed; } break; }
                    }
                }
                catch { }
                o["summaryStage"] = stage;
                o["summaryDone"] = done;
                if (failed) o["summaryFailed"] = true;
            }
        }

        private static string CardName(string code)
        {
            try
            {
                CardDef d = CardDatabase.Get(code);
                return d != null ? d.Ko : code;
            }
            catch { return code; }
        }
    }
}
