using System;
using System.Collections.Generic;
using System.Linq;

namespace MarvelChampionsPC.Engine
{
    /// <summary>모듈러 정렬 순위.</summary>
    public enum ModuleTier
    {
        /// <summary>① 그 시나리오의 ★ 추천 모듈러 — 목록 최상단.</summary>
        Recommended = 0,
        /// <summary>② 그 시나리오 팩에 동봉된 모듈러(선택 제한 아님, 정렬 2순위).</summary>
        Scenario = 1,
        /// <summary>③ 역대 나머지 모듈러.</summary>
        Other = 2
    }

    /// <summary>정렬된 모듈러 한 칸.</summary>
    public sealed class ModuleOrderEntry
    {
        public ModuleInfo Module { get; set; }
        public ModuleTier Tier { get; set; }
        public int Index { get; set; }

        public ModuleOrderEntry() { }
        public ModuleOrderEntry(ModuleInfo module, ModuleTier tier, int index)
        {
            Module = module; Tier = tier; Index = index;
        }

        public string TierName
        {
            get
            {
                switch (Tier)
                {
                    case ModuleTier.Recommended: return "★ 추천";
                    case ModuleTier.Scenario: return "팩 동봉";
                    default: return "";
                }
            }
        }
    }

    /// <summary>
    /// 모듈러 세트 정렬 — ① 추천(★) → ② 팩 동봉 → ③ 역대 나머지.
    /// 같은 순위 안에서는 데이터 순서를 지킨다.
    /// 캠페인 전용 모듈러(결정 사안 18), 개수 밖 추가 세트 호프·롱샷(결정 사안 4),
    /// 대체 세트 표준 II·전문가 II(결정 사안 13)는 일반 시나리오 선택 풀에서
    /// 제외한다(추가·대체 세트는 모듈러 목록 맨 밑 별도 토글로 넣는다).
    /// 캠페인 셋업이 직접 섞는 경로는 이 목록을 거치지 않으므로 그대로 동작한다.
    /// </summary>
    public static class ModuleCatalog
    {
        /// <summary>캠페인 안에서만 쓰는 모듈러 — 일반 시나리오 선택 풀에서 제외(결정 사안 18).</summary>
        public static readonly HashSet<string> CampaignOnlyKeys = new HashSet<string>(StringComparer.Ordinal)
        {
            "age_of_apocalypse",   // 아포칼립스의 시대 — AoA 캠페인 셋업에서만 섞는다
            "prelates",            // 프렐레이트 — AoA 캠페인 셋업 카드
            "overseer"             // 감독관 — AoA 캠페인 셋업 카드
        };

        public static bool IsCampaignOnly(string key) =>
            !string.IsNullOrEmpty(key) && CampaignOnlyKeys.Contains(key);

        /// <summary>요구 모듈러 개수 밖으로 따로 추가할 수 있는 세트(결정 사안 4).</summary>
        public static readonly HashSet<string> ExtraKeys = new HashSet<string>(StringComparer.Ordinal)
        {
            "hope_summers",   // 호프 서머스 — 요구 개수에 세지 않는다
            "longshot"        // 롱샷 — 요구 개수에 세지 않는다(마고그에서도 추가 가능)
        };

        public static bool IsExtra(string key) =>
            !string.IsNullOrEmpty(key) && ExtraKeys.Contains(key);

        /// <summary>표준·전문가 세트를 대신하는 대체 세트 — 더 후드 7종 풀에서 제외(결정 사안 10).</summary>
        public static bool IsReplacementSet(string key) =>
            key == "standard_ii" || key == "expert_ii" ||
            (!string.IsNullOrEmpty(key) && key.StartsWith("standard_pvp", StringComparison.Ordinal));

        /// <summary>
        /// 결정 사안 13 — 모듈러 목록 맨 밑 토글로 따로 고르는 대체 세트(표준 II·전문가 II).
        /// 일반 모듈러로 골라 얹는 방식은 없앴다.
        /// </summary>
        public static bool IsReplacementToggle(string key) =>
            key == "standard_ii" || key == "expert_ii";

        /// <summary>더 후드 7종으로 고를 수 있는 모듈러인가(결정 사안 10) —
        /// 전체 모듈러 중 캠페인 전용 3종·대체 세트·개수 밖 추가 세트(호프·롱샷)를 뺀 것.</summary>
        public static bool IsHoodEligible(string key) =>
            !string.IsNullOrEmpty(key) && !IsCampaignOnly(key) && !IsExtra(key) && !IsReplacementSet(key);

        /// <summary>더 후드 선택 풀(데이터 순서 유지).</summary>
        public static List<ModuleInfo> HoodPool(IEnumerable<ModuleInfo> modules) =>
            modules == null ? new List<ModuleInfo>()
                : modules.Where(m => m != null && IsHoodEligible(m.Key)).ToList();

        public static List<ModuleOrderEntry> Order(ScenarioInfo scenario, IEnumerable<ModuleInfo> modules)
        {
            var list = new List<ModuleOrderEntry>();
            if (modules == null) return list;
            List<ModuleInfo> all = modules.Where(m => m != null && !IsCampaignOnly(m.Key) && !IsExtra(m.Key) && !IsReplacementToggle(m.Key)).ToList();
            HashSet<string> extra = new HashSet<string>(StringComparer.Ordinal);
            if (scenario != null && scenario.Modules != null)
                foreach (string k in scenario.Modules) if (!string.IsNullOrEmpty(k)) extra.Add(k);
            string recommend = scenario != null ? scenario.Recommend : "";

            for (int i = 0; i < all.Count; i++)
            {
                ModuleInfo m = all[i];
                ModuleTier tier;
                if (!string.IsNullOrEmpty(recommend) && m.Key == recommend) tier = ModuleTier.Recommended;
                else if (extra.Contains(m.Key)) tier = ModuleTier.Scenario;
                else tier = ModuleTier.Other;
                list.Add(new ModuleOrderEntry(m, tier, i));
            }
            return list
                .OrderBy(e => (int)e.Tier)
                .ThenBy(e => e.Index)
                .ToList();
        }

        /// <summary>모듈러가 속한 팩 — 카드 소유 팩에서 정한다(코어 = "core").</summary>
        public static string PackOf(ModuleInfo m)
        {
            if (m == null) return "core";
            foreach (string code in m.Cards)
            {
                string pack = PackOfOwner(CardDatabase.PackOwner(code));
                if (!string.IsNullOrEmpty(pack) && pack != "core") return pack;
            }
            return "core";
        }

        /// <summary>카드 소유 표기(시나리오 키/영웅 키)를 상품 팩 키로 맞춘다.</summary>
        private static string PackOfOwner(string owner)
        {
            if (string.IsNullOrEmpty(owner)) return "";
            foreach (ScenarioInfo s in CardDatabase.Scenarios)
                if (s.Key == owner) return s.Pack;
            return owner;
        }

        /// <summary>
        /// 모듈러 해금 — 코어 세트 모듈러만 기본 오픈. 시나리오팩·캠페인팩·영웅팩에서 추가된 모듈러는
        /// 그 팩을 해금해야 쓸 수 있다(v1.8.2).
        /// </summary>
        public static bool Unlocked(ModuleInfo m, Progress progress)
        {
            string pack = PackOf(m);
            if (string.IsNullOrEmpty(pack) || pack == "core" || progress == null) return true;
            foreach (ScenarioInfo s in CardDatabase.Scenarios)
                if (s.Pack == pack && progress.IsScenarioUnlocked(s.Key)) return true;
            return progress.IsHeroUnlocked(pack);
        }

        /// <summary>
        /// 🎲 랜덤 모듈 — 지금 고른 것을 빼고 하나 고른다(연속 클릭 시 다른 모듈).
        /// 후보가 하나뿐이면 그 하나.
        /// </summary>
        public static ModuleInfo RandomPick(Random rng, IReadOnlyList<ModuleOrderEntry> ordered, string currentKey)
        {
            if (ordered == null || ordered.Count == 0) return null;
            var candidates = ordered.Where(e => e.Module != null && e.Module.Key != currentKey).Select(e => e.Module).ToList();
            if (candidates.Count == 0) candidates = ordered.Where(e => e.Module != null).Select(e => e.Module).ToList();
            if (candidates.Count == 0) return null;
            if (rng == null) return candidates[0];
            return candidates[rng.Next(candidates.Count)];
        }
    }

    /// <summary>메뉴 화면 식별자.</summary>
    public enum MenuScreen
    {
        MainMenu,
        GameSetup,
        DeckSetup,
        DeckBuilder
    }

    /// <summary>
    /// 메뉴 네비게이션 스택 — 덱 선택에서 덱 빌딩으로 들어갔다 나오면 덱 선택으로 돌아오고,
    /// 메인 메뉴에서 들어갔다 나오면 메인 메뉴로 돌아온다.
    /// </summary>
    public sealed class MenuNavigation
    {
        private readonly List<MenuScreen> _stack = new List<MenuScreen>();

        public MenuNavigation()
        {
            _stack.Add(MenuScreen.MainMenu);
        }

        public MenuNavigation(MenuScreen start)
        {
            _stack.Add(start);
        }

        public MenuScreen Current => _stack.Count > 0 ? _stack[_stack.Count - 1] : MenuScreen.MainMenu;

        public IReadOnlyList<MenuScreen> Stack => _stack;

        public bool CanGoBack => _stack.Count > 1;

        /// <summary>처음 상태로 되돌린다(메인 메뉴).</summary>
        public void Reset(MenuScreen screen = MenuScreen.MainMenu)
        {
            _stack.Clear();
            _stack.Add(screen);
        }

        /// <summary>화면으로 이동한다. 지금 화면과 같으면 스택을 늘리지 않는다(다시 그리기).</summary>
        public void Go(MenuScreen screen)
        {
            if (Current == screen) return;
            _stack.Add(screen);
        }

        /// <summary>한 단계 뒤로 — 돌아갈 곳이 없으면 메인 메뉴를 돌려준다.</summary>
        public MenuScreen Back()
        {
            if (_stack.Count > 1) _stack.RemoveAt(_stack.Count - 1);
            return Current;
        }

        /// <summary>한 단계 뒤로 갈 화면(스택은 그대로).</summary>
        public MenuScreen BackTarget => _stack.Count > 1 ? _stack[_stack.Count - 2] : MenuScreen.MainMenu;

        /// <summary>이 화면에서 '뒤로'가 갈 곳 — 덱 빌딩은 들어온 출발점으로 돌아간다.</summary>
        public MenuScreen ReturnOf(MenuScreen screen)
        {
            if (Current == screen) return BackTarget;
            return MenuScreen.MainMenu;
        }
    }
}
