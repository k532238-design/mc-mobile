using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;

namespace MarvelChampionsPC.Multi
{
    /// <summary>
    /// 릴레이 전송 통로 — RelayWsClient 가 구현한다(테스트에서는 가짜 구현도 가능).
    /// 반환값은 모바일 relay.send 와 같은 뜻: Sent(보냄) / Queued(재접속 중 outbox) / Failed.
    /// </summary>
    public interface IMultiRelay
    {
        MultiSendResult Send(string type, JsonObject payload);
        void FlushOutbox();
        void OpenConn(string kind, string roomId, string version, string seatToken);
        void AttachSession(string roomId, string version, string seatToken);
        void CloseRelay();
        void DeleteRoom(string code, string seatToken);
        bool Ping();
        event Action<string, JsonObject> OutboxSent;
    }

    // ══════════════════════════════════════════════════════════════════════════
    //  메뉴 데이터(카탈로그) — 엔진·WPF 비의존 순수 표현.
    //  WPF 쪽 MultiMenuUi 가 CardDatabase/Progress 에서 채우고, 테스트는 JSON 에서 만든다.
    // ══════════════════════════════════════════════════════════════════════════

    public sealed class MultiHero
    {
        public string Key = "";
        public string Ko = "";
        public bool Unlocked = true;
    }

    public sealed class MultiModule
    {
        public string Key = "";
        public string Ko = "";
        public bool Unlocked = true;
        public bool CampaignOnly;
        public bool Extra;
        public bool Replacement;
        public bool? HoodEligible;
    }

    public sealed class MultiDeck
    {
        public string Path = "";
        public string HeroKey = "";
        public string Name = "";
        /// <summary>W-4 — 저장 덱 본문({name,hero,aspectKey,cards:[{code,n}]}).
        /// 게스트가 자기 덱을 고르면 경로만으로는 호스트가 읽을 수 없어 이 JSON을 릴레이로 보낸다.</summary>
        public JsonObject DeckJson;
    }

    public sealed class MultiCwOption
    {
        public string Code = "";
        public bool Rec;
    }

    public sealed class MultiScenario
    {
        public string Key = "";
        public string Ko = "";
        public string Pack = "";
        public string PackName = "";
        public bool Open = true;
        public bool Campaign;
        public bool CampDone;
        public bool CampDuo;
        public string VillainExpert = "";
        public string Recommend = "";
        public List<string> Mods = new List<string>();
        public List<string> PickMods = new List<string>();
        public int Pick;
        public bool Hood;
        public List<string> Fixed = new List<string>();
        public bool NoMods;
        public string CampKey = "";
        public string CampPack = "";
        /// <summary>캠페인 안 순서(모바일 sc.order) — CampStageText 표시용.</summary>
        public int Order;
        public List<string> CampHeroes = new List<string>();
        public List<MultiCwOption> CwStage1 = new List<MultiCwOption>();
        public List<MultiCwOption> CwStage2 = new List<MultiCwOption>();
        public List<string> Difficulties = new List<string>();

        public bool HasCwMain { get { return CwStage1.Count > 0 || CwStage2.Count > 0; } }
    }

    public sealed class MultiCatalog
    {
        public string AppVersion = MultiRules.AppVersionDefault;
        public List<MultiScenario> Scenarios = new List<MultiScenario>();
        public List<MultiHero> Heroes = new List<MultiHero>();
        public List<MultiModule> Modules = new List<MultiModule>();
        public List<MultiDeck> Decks = new List<MultiDeck>();

        /// <summary>호스트 진행도에서 내려오는 캠페인 2P 영웅 목록 (모바일 hooks.getCampHeroes 자리). 없으면 시나리오의 campHeroes.</summary>
        public Func<string, string, List<string>> GetCampHeroes;

        public MultiScenario ScenarioOf(string key)
        {
            if (string.IsNullOrEmpty(key)) return null;
            for (int i = 0; i < Scenarios.Count; i++) if (Scenarios[i].Key == key) return Scenarios[i];
            return null;
        }

        public MultiHero HeroOf(string key)
        {
            if (string.IsNullOrEmpty(key)) return null;
            for (int i = 0; i < Heroes.Count; i++) if (Heroes[i].Key == key) return Heroes[i];
            return null;
        }

        public static MultiCatalog FromJson(JsonObject o)
        {
            var d = new MultiCatalog();
            if (o == null) return d;
            d.AppVersion = J.Str(o, "appVersion", MultiRules.AppVersionDefault);
            if (d.AppVersion == "") d.AppVersion = MultiRules.AppVersionDefault;
            JsonArray hs = J.Arr(o, "heroes");
            if (hs != null)
            {
                foreach (JsonNode n in hs)
                {
                    JsonObject h = n as JsonObject;
                    if (h == null) continue;
                    d.Heroes.Add(new MultiHero { Key = J.Str(h, "key"), Ko = J.Str(h, "ko"), Unlocked = J.Bool(h, "unlocked", true) });
                }
            }
            JsonArray ms = J.Arr(o, "modules");
            if (ms != null)
            {
                foreach (JsonNode n in ms)
                {
                    JsonObject m = n as JsonObject;
                    if (m == null) continue;
                    var mm = new MultiModule
                    {
                        Key = J.Str(m, "key"), Ko = J.Str(m, "ko"), Unlocked = J.Bool(m, "unlocked", true),
                        CampaignOnly = J.Bool(m, "campaignOnly"), Extra = J.Bool(m, "extra"), Replacement = J.Bool(m, "replacement"),
                    };
                    if (J.HasBool(m, "hoodEligible")) mm.HoodEligible = J.Bool(m, "hoodEligible");
                    d.Modules.Add(mm);
                }
            }
            JsonArray ds = J.Arr(o, "decks");
            if (ds != null)
            {
                foreach (JsonNode n in ds)
                {
                    JsonObject x = n as JsonObject;
                    if (x == null) continue;
                    d.Decks.Add(new MultiDeck { Path = J.Str(x, "path"), HeroKey = J.Str(x, "hero"), Name = J.Str(x, "name"), DeckJson = J.Clone(J.Obj(x, "deckJson")) });
                }
            }
            JsonArray ss = J.Arr(o, "scenarios");
            if (ss != null)
            {
                foreach (JsonNode n in ss)
                {
                    JsonObject s = n as JsonObject;
                    if (s == null) continue;
                    var sc = new MultiScenario
                    {
                        Key = J.Str(s, "key"), Ko = J.Str(s, "ko"), Pack = J.Str(s, "pack"), PackName = J.Str(s, "packName"),
                        Open = J.Bool(s, "open", true), Campaign = J.Bool(s, "campaign"),
                        Recommend = J.Str(s, "recommend"), Mods = J.StrList(J.Arr(s, "mods")),
                        PickMods = J.StrList(J.Arr(s, "pickMods")), Pick = J.Int(s, "pick"),
                        Hood = J.Bool(s, "hood"), Fixed = J.StrList(J.Arr(s, "fixed")), NoMods = J.Bool(s, "noMods"),
                        CampKey = J.Str(s, "campKey"), CampPack = J.Str(s, "campPack"),
                        Order = J.Int(s, "order") > 0 ? J.Int(s, "order") : J.Int(s, "campaignOrder"),
                        CampHeroes = J.StrList(J.Arr(s, "campHeroes")), Difficulties = J.StrList(J.Arr(s, "difficulties")),
                    };
                    JsonObject camp = J.Obj(s, "camp");
                    if (camp != null)
                    {
                        sc.CampDone = J.Bool(camp, "done");
                        sc.CampDuo = J.Bool(camp, "duo");
                        sc.VillainExpert = J.Str(camp, "villainExpert");
                    }
                    sc.CampDone = J.Bool(s, "campDone", sc.CampDone);
                    sc.CampDuo = J.Bool(s, "campDuo", sc.CampDuo);
                    if (J.Str(s, "villainExpert") != "") sc.VillainExpert = J.Str(s, "villainExpert");
                    JsonObject cw = J.Obj(s, "cwMain");
                    if (cw != null)
                    {
                        AddCw(sc.CwStage1, J.Arr(cw, "stage1"));
                        AddCw(sc.CwStage2, J.Arr(cw, "stage2"));
                    }
                    d.Scenarios.Add(sc);
                }
            }
            // 호스트 진행도 훅(hooks.getCampHeroes 자리) — 시나리오 키별 캠페인 2P 영웅 목록
            JsonObject chm = J.Obj(o, "campHeroMap");
            if (chm != null)
            {
                d.GetCampHeroes = (key, hostHero) => J.StrList(J.Arr(chm, key));
            }
            return d;
        }

        private static void AddCw(List<MultiCwOption> list, JsonArray arr)
        {
            if (arr == null) return;
            foreach (JsonNode n in arr)
            {
                JsonObject o = n as JsonObject;
                if (o == null) continue;
                list.Add(new MultiCwOption { Code = J.Str(o, "code"), Rec = J.Bool(o, "rec") });
            }
        }
    }

    // ══════════════════════════════════════════════════════════════════════════
    //  셋업 상태 (4단계 상태 기계 — M-16 · M-18 · M-19 · M-17 · M-5a · M-4)
    // ══════════════════════════════════════════════════════════════════════════

    public sealed class MultiSetupSeat
    {
        public string HeroKey = "";
        public string DeckPath = "";
        /// <summary>W-4 — 게스트 좌석(1)의 저장 덱 본문. 호스트 좌석은 로컬 경로로 읽으므로 싣지 않는다
        /// (로비 스냅샷으로 호스트 덱 내용이 게스트에게 새지 않게).</summary>
        public JsonObject DeckJson;
        public bool Ready;
        public string Role = "";

        public MultiSetupSeat Clone() { return new MultiSetupSeat { HeroKey = HeroKey, DeckPath = DeckPath, DeckJson = J.Clone(DeckJson), Ready = Ready, Role = Role }; }

        public JsonObject ToJson()
        {
            var o = new JsonObject { ["heroKey"] = HeroKey, ["deckPath"] = DeckPath, ["ready"] = Ready, ["role"] = Role };
            if (DeckJson != null) o["deckJson"] = J.Clone(DeckJson);
            return o;
        }

        public static MultiSetupSeat FromJson(JsonObject o)
        {
            if (o == null) return new MultiSetupSeat();
            return new MultiSetupSeat
            {
                HeroKey = J.Str(o, "heroKey"), DeckPath = J.Str(o, "deckPath"),
                DeckJson = J.Clone(J.Obj(o, "deckJson")),
                Ready = J.Bool(o, "ready"), Role = J.Str(o, "role"),
            };
        }
    }

    public sealed class MultiSetup
    {
        public int Version = 1;
        public string ScenarioKey = "";
        public string Difficulty = "normal";
        public string Module = "";
        public List<string> Modules = new List<string>();
        public string MainScheme1 = "";
        public string MainScheme2 = "";
        public MultiSetupSeat[] Seats = new[] { new MultiSetupSeat(), new MultiSetupSeat() };
        public int RoleTurn = -1;
        /// <summary>6단계 — 캠페인 모드(호스트 토글 setup.campaign). 모바일 setup.campaign 과 같은 필드.</summary>
        public bool Campaign;
        /// <summary>W-13 — 화면 단계. 첫 셋업은 "deck"(모바일 게스트 DECK 화면),
        /// 종료 뒤 [시나리오 선택]이면 "scenario" 로 내려간다(2026-12-28 확정).</summary>
        public string Stage = "deck";
        public string[] CampHeroAuto = new[] { "", "" };
        public List<string> CampHeroes = new List<string>();

        public MultiSetup Clone()
        {
            return new MultiSetup
            {
                Version = Version, ScenarioKey = ScenarioKey, Difficulty = Difficulty, Module = Module,
                Modules = new List<string>(Modules ?? new List<string>()),
                MainScheme1 = MainScheme1, MainScheme2 = MainScheme2,
                Seats = new[] { (Seats != null && Seats[0] != null) ? Seats[0].Clone() : new MultiSetupSeat(), (Seats != null && Seats[1] != null) ? Seats[1].Clone() : new MultiSetupSeat() },
                RoleTurn = RoleTurn, Campaign = Campaign, Stage = string.IsNullOrEmpty(Stage) ? "deck" : Stage,
                CampHeroAuto = new[] { CampHeroAuto != null && CampHeroAuto.Length > 0 ? CampHeroAuto[0] ?? "" : "", CampHeroAuto != null && CampHeroAuto.Length > 1 ? CampHeroAuto[1] ?? "" : "" },
                CampHeroes = new List<string>(CampHeroes ?? new List<string>()),
            };
        }

        public JsonObject ToJson()
        {
            var seats = new JsonArray();
            seats.Add(Seats[0].ToJson());
            seats.Add(Seats[1].ToJson());
            var mods = new JsonArray();
            foreach (string m in Modules) mods.Add(m);
            var cha = new JsonArray(CampHeroAuto[0], CampHeroAuto[1]);
            var ch = new JsonArray();
            foreach (string h in CampHeroes) ch.Add(h);
            return new JsonObject
            {
                ["version"] = Version,
                ["scenarioKey"] = ScenarioKey,
                ["difficulty"] = Difficulty,
                ["module"] = Module,
                ["modules"] = mods,
                ["mainScheme1"] = MainScheme1,
                ["mainScheme2"] = MainScheme2,
                ["seats"] = seats,
                ["roleTurn"] = RoleTurn,
                ["campaign"] = Campaign,
                // W-13 — 첫 셋업은 deck(모바일 게스트 DECK 화면). 종료 뒤 [시나리오 선택]이면
                // stage:"scenario" 가 그대로 실려 게스트도 SCENARIO 화면으로 합류한다(2026-12-28 확정).
                ["stage"] = string.IsNullOrEmpty(Stage) ? "deck" : Stage,
                ["campHeroAuto"] = cha,
                ["campHeroes"] = ch,
            };
        }

        public static MultiSetup FromJson(JsonObject o)
        {
            if (o == null) return null;
            var st = new MultiSetup
            {
                Version = J.Int(o, "version", 1),
                ScenarioKey = J.Str(o, "scenarioKey"),
                Difficulty = J.Str(o, "difficulty", "normal"),
                Module = J.Str(o, "module"),
                Modules = J.StrList(J.Arr(o, "modules")),
                MainScheme1 = J.Str(o, "mainScheme1"),
                MainScheme2 = J.Str(o, "mainScheme2"),
                RoleTurn = J.Int(o, "roleTurn", -1),
                Campaign = J.Bool(o, "campaign"),
                Stage = J.Str(o, "stage") == "" ? "deck" : J.Str(o, "stage"),
                CampHeroes = J.StrList(J.Arr(o, "campHeroes")),
            };
            if (st.Difficulty == "") st.Difficulty = "normal";
            JsonArray seats = J.Arr(o, "seats");
            if (seats != null)
            {
                if (seats.Count > 0) st.Seats[0] = MultiSetupSeat.FromJson(seats[0] as JsonObject);
                if (seats.Count > 1) st.Seats[1] = MultiSetupSeat.FromJson(seats[1] as JsonObject);
            }
            JsonArray cha = J.Arr(o, "campHeroAuto");
            if (cha != null)
            {
                st.CampHeroAuto[0] = ArrayStr(cha, 0);
                st.CampHeroAuto[1] = ArrayStr(cha, 1);
            }
            return st;
        }

        private static string ArrayStr(JsonArray a, int i)
        {
            if (a == null || i >= a.Count) return "";
            JsonValue v = a[i] as JsonValue;
            if (v == null) return "";
            string s;
            return v.TryGetValue<string>(out s) && s != null ? s : "";
        }
    }

    public sealed class MultiSetupEvent
    {
        public string T = "";
        public string Key;
        public string D;
        public string Path;
        /// <summary>W-4 — 게스트 저장 덱 본문(setup.deck 에만). null 이면 추천 기본 덱/경로만.</summary>
        public JsonObject DeckJson;
        public string Code;
        public bool? Value;
        /// <summary>setup.campaign 의 모바일 필드명 v (ready/stage 는 value).</summary>
        public bool? V;
        /// <summary>setup.stage 의 값("scenario"|"deck").</summary>
        public string ValueText;
        public int? Stage;
        public int? Seat;
    }

    public sealed class MultiSetupCtx
    {
        public int Seat = -1;
        public string Role = "";
        public MultiCatalog Catalog;
        public bool SkipUnlock;
    }

    public sealed class MultiSetupResult
    {
        public bool Ok;
        public string Error = "";
        public string Toast = "";
        public MultiSetup Setup;
    }

    /// <summary>셋업 순수 규칙 — mobile multi-lobby.js 159~462행의 C# 이식.</summary>
    public static class MultiSetupRules
    {
        public const string ToastTaken = "이미 선택됨";
        public const string ToastLocked = "잠김";
        public const string ToastCampaignFixed = "캠페인 고정";
        /// <summary>6단계 — 캠페인 자동 영웅 좌석에 붙는 유지 라벨(모바일 menu.js ml-campkeep).</summary>
        public const string CampaignKeepLabel = "캠페인 추가 카드 유지";
        /// <summary>6단계 — 캠페인 재시작 문구(모바일 restartLabel).</summary>
        public const string CampaignRestartLabel = "현재 스테이지 재시작";
        public const string RestartLabelText = "재시작";

        /// <summary>캠페인 여부에 따른 재시작 라벨 — 모바일 deriveOverlay.restartLabel.</summary>
        public static string RestartLabel(bool campaign)
        {
            return campaign ? CampaignRestartLabel : RestartLabelText;
        }

        /// <summary>6단계 — 대납 help 계약 정규화: phase 4단계(idle|requested|helperTurn|resolved).</summary>
        public static string HelpStageOf(string ph)
        {
            if (ph == "requested" || ph == "helperTurn") return ph;
            if (ph == "returned" || ph == "settled" || ph == "cancelled" || ph == "resolved") return "resolved";
            return "idle";
        }

        /// <summary>6단계 — 대납 help.result 정규화(return|some|all, 그 외 빈 문자열).</summary>
        public static string NormalizeHelpResult(string r)
        {
            return (r == "return" || r == "some" || r == "all") ? r : "";
        }

        /// <summary>같은 캠페인 팩의 캠페인 시나리오 수 — 모바일 campTotalOf.</summary>
        public static int CampTotalOf(MultiScenario sc, MultiCatalog d)
        {
            if (sc == null || !sc.Campaign || d == null) return 0;
            int n = 0;
            for (int i = 0; i < d.Scenarios.Count; i++)
                if (d.Scenarios[i] != null && d.Scenarios[i].Campaign && d.Scenarios[i].Pack == sc.Pack) n++;
            return n;
        }

        /// <summary>캠페인 스테이지 문구("팩 이름 · 1/5") — 모바일 campStageText/multiCampText.</summary>
        public static string CampStageText(MultiSetup setup, MultiScenario sc, MultiCatalog d)
        {
            if (setup == null || !setup.Campaign || sc == null || !sc.Campaign) return "";
            int total = CampTotalOf(sc, d);
            int order = sc.Order > 0 ? sc.Order : 1;
            string nm = !string.IsNullOrEmpty(sc.PackName) ? sc.PackName : (sc.Ko ?? "");
            return (nm != "" ? nm + " · " : "") + order + (total > 1 ? "/" + total : "");
        }

        /// <summary>CampStageText 의 별칭(보고서 표기 CampStateText).</summary>
        public static string CampStateText(MultiSetup setup, MultiScenario sc, MultiCatalog d)
        {
            return CampStageText(setup, sc, d);
        }

        public static string ToastOf(string error)
        {
            if (error == "TAKEN") return ToastTaken;
            if (error == "LOCKED") return ToastLocked;
            if (error == "CAMPAIGN_FIXED") return ToastCampaignFixed;
            return "";
        }

        private static MultiSetupResult Fail(string code)
        {
            return new MultiSetupResult { Ok = false, Error = code, Toast = ToastOf(code) };
        }

        public static bool IsMutGen(MultiScenario sc)
        {
            if (sc == null) return false;
            return sc.CampKey == "mut_gen" || sc.CampPack == "mut_gen" || (sc.PackName ?? "").StartsWith("뮤턴트 제네시스", StringComparison.Ordinal);
        }

        public static List<string> DiffOptions(MultiScenario sc)
        {
            if (sc != null && sc.Difficulties != null && sc.Difficulties.Count > 0) return new List<string>(sc.Difficulties);
            string key = sc != null ? sc.Key : "";
            if (key == "mansion_attack" || key == "loki") return new List<string> { "low", "normal", "expert", "heroic" };
            if (key == "wrecking_crew") return new List<string> { "normal", "expert", "extreme" };
            return new List<string> { "normal", "expert" };
        }

        public static bool IsExpertBase(string d) { return d == "expert" || d == "heroic"; }

        public static bool IsExtraMod(MultiModule m)
        {
            return m != null && (m.Extra || m.Key == "hope_summers" || m.Key == "longshot");
        }

        public static bool IsReplacementMod(MultiModule m)
        {
            return m != null && (m.Replacement || m.Key == "standard_ii" || m.Key == "expert_ii");
        }

        public static bool IsMultiMod(MultiScenario sc)
        {
            return sc != null && (sc.Hood || sc.Pick > 0);
        }

        public static int MultiNeed(MultiScenario sc, int players)
        {
            if (sc == null) return 0;
            if (sc.Hood) return 7;
            if (sc.Key == "mojo" || sc.Key == "thunderbolts") return 1 + Math.Max(1, players <= 0 ? 2 : players);
            return sc.Pick;
        }

        public static bool HoodEligible(MultiModule m)
        {
            if (m == null || !m.Unlocked || m.CampaignOnly || IsExtraMod(m)) return false;
            if (m.HoodEligible.HasValue) return m.HoodEligible.Value;
            return m.Key != "standard_ii" && m.Key != "expert_ii" && !(m.Key ?? "").StartsWith("standard_pvp", StringComparison.Ordinal);
        }

        public static List<MultiModule> ModulesFor(MultiScenario sc, MultiCatalog d)
        {
            d = d ?? new MultiCatalog();
            if (sc == null) return new List<MultiModule>();
            var list = d.Modules.Where(m => m.Unlocked && !m.CampaignOnly && !IsExtraMod(m) && !IsReplacementMod(m)).ToList();
            string rec = sc.Recommend ?? "";
            var extra = sc.Mods ?? new List<string>();
            return list.Select((m, i) => new { m, t = m.Key == rec ? 0 : (extra.Contains(m.Key) ? 1 : 2), i })
                       .OrderBy(x => x.t).ThenBy(x => x.i).Select(x => x.m).ToList();
        }

        public static List<MultiModule> MultiPool(MultiScenario sc, MultiCatalog d)
        {
            d = d ?? new MultiCatalog();
            if (sc == null) return new List<MultiModule>();
            if (sc.Hood) return d.Modules.Where(HoodEligible).ToList();
            var keys = sc.PickMods ?? new List<string>();
            var outp = new List<MultiModule>();
            foreach (string k in keys)
            {
                for (int i = 0; i < d.Modules.Count; i++)
                {
                    if (d.Modules[i].Key == k && d.Modules[i].Unlocked)
                    {
                        outp.Add(d.Modules[i]);
                        break;
                    }
                }
            }
            return outp;
        }

        public static List<string> PickRandomModules(MultiScenario sc, MultiCatalog d, int need)
        {
            var keys = MultiPool(sc, d).Select(m => m.Key).ToList();
            for (int i = keys.Count - 1; i > 0; i--)
            {
                int j = UnityEngine_free_Rand(i + 1);
                string t = keys[i]; keys[i] = keys[j]; keys[j] = t;
            }
            return keys.Take(Math.Max(0, need)).ToList();
        }

        private static int UnityEngine_free_Rand(int maxExclusive)
        {
            if (maxExclusive <= 1) return 0;
            return NextRandom.Next(maxExclusive);
        }

        private static readonly Random NextRandom = new Random();

        public static string RecCode(List<MultiCwOption> list)
        {
            string rec = "";
            if (list != null)
            {
                for (int i = 0; i < list.Count; i++) if (list[i].Rec) rec = list[i].Code;
                if (rec == "" && list.Count > 0) rec = list[0].Code;
            }
            return rec;
        }

        /// <summary>시나리오를 바꾸면 그 시나리오의 기본값으로 맞춘다(난이도·추천 모듈러·시빌 워 메인 음모·역할·캠페인 자동 영웅).</summary>
        public static MultiSetup ApplyScenarioDefaults(MultiSetup st, MultiScenario sc, MultiCatalog d)
        {
            st.Difficulty = "normal";
            List<string> opts = DiffOptions(sc);
            if (sc.Campaign && IsExpertBase(sc.VillainExpert)) st.Difficulty = sc.VillainExpert;
            if (!opts.Contains(st.Difficulty)) st.Difficulty = opts.Count > 0 ? opts[0] : "normal";
            st.Module = sc.Recommend ?? "";
            st.Modules = new List<string>();
            if (IsMultiMod(sc))
            {
                st.Modules = PickRandomModules(sc, d, MultiNeed(sc, 2));
                st.Module = st.Modules.Count > 0 ? st.Modules[0] : "";
            }
            st.MainScheme1 = "";
            st.MainScheme2 = "";
            if (sc.HasCwMain)
            {
                st.MainScheme1 = RecCode(sc.CwStage1);
                st.MainScheme2 = RecCode(sc.CwStage2);
            }
            st.Seats[0].Role = "";
            st.Seats[1].Role = "";
            st.Seats[1].Ready = false;
            st.RoleTurn = IsMutGen(sc) ? 0 : -1;
            // 6단계 — 캠페인 모드: 캠페인 시나리오를 고르면 켜지고, 보통 시나리오면 꺼진다(호스트 토글 setup.campaign)
            st.Campaign = sc.Campaign;
            if (string.IsNullOrEmpty(st.Stage)) st.Stage = "deck";
            st.CampHeroes = new List<string>();
            st.CampHeroAuto = new[] { "", "" };
            if (st.Campaign)
            {
                List<string> ch = null;
                if (d != null && d.GetCampHeroes != null)
                {
                    try { ch = d.GetCampHeroes(sc.Key, st.Seats[0].HeroKey); } catch { ch = null; }
                }
                if (ch == null || ch.Count == 0) ch = sc.CampHeroes;
                if (ch != null && ch.Count == 2)
                {
                    st.CampHeroes = new List<string> { ch[0] ?? "", ch[1] ?? "" };
                    st.CampHeroAuto = new[] { ch[0] ?? "", ch[1] ?? "" };
                    if (!string.IsNullOrEmpty(st.CampHeroAuto[0])) { st.Seats[0].HeroKey = st.CampHeroAuto[0]; st.Seats[0].DeckPath = ""; st.Seats[0].DeckJson = null; }
                    if (!string.IsNullOrEmpty(st.CampHeroAuto[1])) { st.Seats[1].HeroKey = st.CampHeroAuto[1]; st.Seats[1].DeckPath = ""; st.Seats[1].DeckJson = null; }
                }
            }
            return st;
        }

        /// <summary>호스트가 방을 만들 때의 첫 셋업 — 해금 영웅 하나 + 열린 시나리오 하나.</summary>
        public static MultiSetup CreateHostSetup(MultiCatalog d, string preferHeroKey = "")
        {
            d = d ?? new MultiCatalog();
            var st = new MultiSetup();
            string hk = "";
            if (!string.IsNullOrEmpty(preferHeroKey))
            {
                MultiHero pref = d.HeroOf(preferHeroKey);
                if (pref != null && pref.Unlocked) hk = preferHeroKey;
            }
            if (hk == "") { for (int i = 0; i < d.Heroes.Count; i++) if (d.Heroes[i].Unlocked) { hk = d.Heroes[i].Key; break; } }
            st.Seats[0].HeroKey = hk;
            MultiScenario pick = d.Scenarios.FirstOrDefault(s => s.Open && !s.CampDone);
            if (pick == null && d.Scenarios.Count > 0) pick = d.Scenarios[0];
            if (pick != null)
            {
                st.ScenarioKey = pick.Key;
                ApplyScenarioDefaults(st, pick, d);
            }
            st.Stage = "scenario";   // 2026-12-28 — 모바일과 같은 흐름: 접속 즉시 SCENARIO 화면부터, [다음 →] 후 DECK
            st.Version = 1;
            return st;
        }

        /// <summary>셋업 이벤트 적용(순수 함수). host = 시나리오·난이도·모듈러, 참가자 = 자기 영웅·덱·준비.</summary>
        public static MultiSetupResult Apply(MultiSetup prev, MultiSetupEvent ev, MultiSetupCtx ctx)
        {
            ctx = ctx ?? new MultiSetupCtx();
            MultiCatalog data = ctx.Catalog ?? new MultiCatalog();
            int seat = ctx.Seat;
            string t = ev != null ? ev.T : "";
            if (prev == null) return Fail("INVALID");
            MultiSetup n = prev.Clone();
            MultiScenario sc = data.ScenarioOf(n.ScenarioKey);
            bool host = seat == 0;
            Func<MultiSetupResult> done = () => { n.Version = prev.Version + 1; return new MultiSetupResult { Ok = true, Setup = n }; };

            if (string.IsNullOrEmpty(n.Stage)) n.Stage = "deck";
            switch (t)
            {
                case "setup.stage":
                    {
                        if (!host) return Fail("NOT_ALLOWED");
                        string wantStage = ev.ValueText == "deck" ? "deck" : "scenario";
                        if ((string.IsNullOrEmpty(n.Stage) ? "deck" : n.Stage) == wantStage) return Fail("SAME");
                        if (wantStage == "deck" && !CanProceedScenario(n, data)) return Fail("INVALID");
                        n.Stage = wantStage;
                        n.Seats[1].Ready = false;   // 화면이 바뀌면 게스트는 새 화면에서 다시 준비
                        return done();
                    }
                case "setup.campaign":
                    {
                        // 6단계 — 호스트 캠페인 모드 토글(모바일 setup.campaign 과 같은 규칙)
                        if (!host) return Fail("NOT_ALLOWED");
                        bool wantCamp = (ev.V.HasValue ? ev.V.Value : (ev.Value.HasValue ? ev.Value.Value : true)) != false;
                        if (n.Campaign == wantCamp) return Fail("SAME");
                        if (wantCamp)
                        {
                            MultiScenario cpick = null;
                            if (sc != null && sc.Campaign && sc.Open && !sc.CampDone) cpick = sc;
                            if (cpick == null)
                            {
                                for (int ci = 0; ci < data.Scenarios.Count; ci++)
                                {
                                    MultiScenario csc = data.Scenarios[ci];
                                    if (csc != null && csc.Campaign && csc.Open && !csc.CampDone) { cpick = csc; break; }
                                }
                            }
                            if (cpick == null) return Fail("INVALID");
                            n.ScenarioKey = cpick.Key;
                            ApplyScenarioDefaults(n, cpick, data);   // campaign=true · campHeroes/campHeroAuto 채움
                            n.Seats[1].Ready = false;
                            return done();
                        }
                        n.Campaign = false;
                        n.CampHeroes = new List<string>();
                        n.CampHeroAuto = new[] { "", "" };
                        n.Seats[1].Ready = false;
                        return done();
                    }
                case "setup.scenario":
                    {
                        if (!host) return Fail("NOT_ALLOWED");
                        MultiScenario s2 = data.ScenarioOf(ev.Key);
                        if (s2 == null || !s2.Open || s2.CampDone) return Fail("INVALID");
                        n.ScenarioKey = ev.Key;
                        ApplyScenarioDefaults(n, s2, data);
                        return done();
                    }
                case "setup.difficulty":
                    {
                        if (!host) return Fail("NOT_ALLOWED");
                        if (sc == null || !DiffOptions(sc).Contains(ev.D)) return Fail("INVALID");
                        string lockedD = sc.Campaign ? (sc.VillainExpert ?? "") : "";
                        if (lockedD != "" && IsExpertBase(ev.D) != (lockedD == "expert")) return Fail("INVALID");
                        n.Difficulty = ev.D;
                        n.Seats[1].Ready = false;
                        return done();
                    }
                case "setup.module":
                    {
                        if (!host) return Fail("NOT_ALLOWED");
                        if (sc == null || (sc.Fixed != null && sc.Fixed.Count > 0) || sc.NoMods || IsMultiMod(sc)) return Fail("INVALID");
                        bool okMod = ModulesFor(sc, data).Any(m => m.Key == ev.Key);
                        if (!okMod) return Fail("INVALID");
                        n.Module = ev.Key;
                        n.Seats[1].Ready = false;
                        return done();
                    }
                case "setup.modToggle":
                    {
                        if (!host) return Fail("NOT_ALLOWED");
                        if (sc == null || !IsMultiMod(sc)) return Fail("INVALID");
                        var pool = MultiPool(sc, data).Select(m => m.Key).ToList();
                        if (!pool.Contains(ev.Key)) return Fail("INVALID");
                        int need = MultiNeed(sc, 2);
                        int idx = n.Modules.IndexOf(ev.Key);
                        if (idx >= 0)
                        {
                            if (!sc.Hood && n.Modules.Count <= need) return Fail("MIN");
                            n.Modules.RemoveAt(idx);
                        }
                        else
                        {
                            if (n.Modules.Count >= need) return Fail("MAX");
                            n.Modules.Add(ev.Key);
                        }
                        n.Module = n.Modules.Count > 0 ? n.Modules[0] : "";
                        n.Seats[1].Ready = false;
                        return done();
                    }
                case "setup.mainscheme":
                    {
                        if (!host) return Fail("NOT_ALLOWED");
                        if (sc == null || !sc.HasCwMain) return Fail("INVALID");
                        int stage = (ev.Stage ?? 1) == 2 ? 2 : 1;
                        List<MultiCwOption> list = stage == 1 ? sc.CwStage1 : sc.CwStage2;
                        if (!list.Any(x => x.Code == ev.Code)) return Fail("INVALID");
                        if (stage == 1) n.MainScheme1 = ev.Code; else n.MainScheme2 = ev.Code;
                        n.Seats[1].Ready = false;
                        return done();
                    }
                case "setup.hero":
                    {
                        if (seat != 0 && seat != 1) return Fail("NOT_ALLOWED");
                        if (ev.Seat.HasValue && ev.Seat.Value != seat) return Fail("NOT_ALLOWED");   // 각자 자기 영웅만
                        MultiHero h = data.HeroOf(ev.Key);
                        if (h == null) return Fail("INVALID");
                        if (n.CampHeroAuto != null && seat >= 0 && seat < 2 && !string.IsNullOrEmpty(n.CampHeroAuto[seat])) return Fail("CAMPAIGN_FIXED");
                        if (!h.Unlocked && !ctx.SkipUnlock) return Fail("LOCKED");
                        if (n.Seats[1 - seat].HeroKey == ev.Key) return Fail("TAKEN");
                        if (n.Seats[seat].HeroKey == ev.Key) return Fail("SAME");
                        n.Seats[seat].HeroKey = ev.Key;
                        n.Seats[seat].DeckPath = "";
                        n.Seats[seat].DeckJson = null;
                        n.Seats[seat].Ready = false;
                        return done();
                    }
                case "setup.deck":
                    {
                        if (seat != 0 && seat != 1) return Fail("NOT_ALLOWED");
                        if (ev.Seat.HasValue && ev.Seat.Value != seat) return Fail("NOT_ALLOWED");
                        string myHero = n.Seats[seat].HeroKey;
                        if (string.IsNullOrEmpty(myHero)) return Fail("NO_HERO");
                        string path = ev.Path ?? "";
                        // W-4 — 게스트 자기 덱 JSON: 호스트 기기에 없는 게스트 덱 경로도 허용한다.
                        // 모양·영웅만 여기서 보고, 덱 규칙 엄격 검증은 시작 때 엔진(ParseGuestDeckJson)이 한다.
                        JsonObject dj = ev.DeckJson;
                        if (dj != null && !IsGuestDeckJsonShape(dj, myHero)) return Fail("INVALID");
                        if (path == "") dj = null;   // 추천 기본 덱 — 본문은 버린다
                        if (path != "")
                        {
                            bool found = data.Decks.Any(x => x.Path == path && x.HeroKey == myHero);
                            if (!found && dj == null) return Fail("INVALID");
                        }
                        n.Seats[seat].DeckPath = path;
                        // 호스트 좌석은 로컬 경로로 읽으므로 본문을 보관하지 않는다(로비 스냅샷 유출 방지).
                        n.Seats[seat].DeckJson = seat == 1 ? J.Clone(dj) : null;
                        n.Seats[seat].Ready = false;
                        return done();
                    }
                case "setup.ready":
                    {
                        if (seat != 1) return Fail("NOT_ALLOWED");   // 준비는 게스트만
                        bool want = ev.Value != false;
                        if (want)
                        {
                            if (string.IsNullOrEmpty(n.ScenarioKey)) return Fail("NO_SCENARIO");
                            if (string.IsNullOrEmpty(n.Seats[1].HeroKey)) return Fail("NO_HERO");
                        }
                        if (n.Seats[1].Ready == want) return Fail("SAME");
                        n.Seats[1].Ready = want;
                        return done();
                    }
                case "setup.role":
                    {
                        if (!IsMutGen(sc)) return Fail("INVALID");
                        if (seat != 0 && seat != 1) return Fail("NOT_ALLOWED");
                        string[] roleKeys = { "brawler", "commander", "defender", "peacekeeper" };
                        if (ev.Key == null || !roleKeys.Contains(ev.Key)) return Fail("INVALID");
                        if (!string.IsNullOrEmpty(n.Seats[seat].Role)) return Fail("ROLE_LOCKED");   // 선택 즉시 잠금
                        if (n.RoleTurn != seat) return Fail("ROLE_TURN");                            // 차례대로(M-17)
                        if (n.Seats[1 - seat].Role == ev.Key) return Fail("TAKEN");
                        n.Seats[seat].Role = ev.Key;
                        n.Seats[1 - seat].Ready = false;
                        n.RoleTurn = !string.IsNullOrEmpty(n.Seats[1 - seat].Role) ? -1 : (1 - seat);
                        return done();
                    }
            }
            return Fail("INVALID");
        }

        /// <summary>W-4 — 게스트 덱 JSON 최소 모양({hero,cards:[{code,n}]})·영웅 일치 확인.</summary>
        public static bool IsGuestDeckJsonShape(JsonObject dj, string heroKey)
        {
            if (dj == null) return false;
            if (J.Str(dj, "hero") != (heroKey ?? "")) return false;
            JsonArray cards = J.Arr(dj, "cards");
            if (cards == null || cards.Count == 0) return false;
            foreach (JsonNode node in cards)
            {
                JsonObject c = node as JsonObject;
                if (c == null || J.Str(c, "code") == "") return false;
                // 코드로 만든 JsonValue(int)는 TryGetValue<double> 가 실패하므로 정수형으로 본다.
                JsonValue nv = J.Node(c, "n") as JsonValue;
                int n;
                if (nv == null || !nv.TryGetValue<int>(out n) || n <= 0) return false;
            }
            return true;
        }

        /// <summary>SCENARIO 단계 구성이 시작 가능한가 — 모바일 canProceedScenario.
        /// PC CanStart 는 한 화면이라 stage 를 요구하지 않지만 구성 검사는 같다.</summary>
        public static bool CanProceedScenario(MultiSetup setup, MultiCatalog d)
        {
            return CanStartCore(setup, d, false);
        }

        public static bool CanStart(MultiSetup setup, MultiCatalog d)
        {
            return CanStartCore(setup, d, true);
        }

        private static bool CanStartCore(MultiSetup setup, MultiCatalog d, bool needReady)
        {
            d = d ?? new MultiCatalog();
            if (setup == null) return false;
            MultiScenario sc = d.ScenarioOf(setup.ScenarioKey);
            if (sc == null || !sc.Open || sc.CampDone) return false;
            if (setup.Campaign && !sc.Campaign) return false;   // 6단계 — 캠페인 모드면 캠페인 시나리오여야 한다
            if (!DiffOptions(sc).Contains(setup.Difficulty)) return false;
            if (sc.Fixed != null && sc.Fixed.Count > 0) { /* 원작 고정 구성 */ }
            else if (sc.NoMods) { /* 모듈러 사용 X */ }
            else if (IsMultiMod(sc))
            {
                if ((setup.Modules ?? new List<string>()).Count != MultiNeed(sc, 2)) return false;
            }
            else
            {
                var keys = ModulesFor(sc, d).Select(m => m.Key).ToList();
                if (string.IsNullOrEmpty(setup.Module) || !keys.Contains(setup.Module)) return false;
            }
            string h0 = setup.Seats[0].HeroKey, h1 = setup.Seats[1].HeroKey;
            if (string.IsNullOrEmpty(h0) || string.IsNullOrEmpty(h1) || h0 == h1) return false;
            if (needReady && !setup.Seats[1].Ready) return false;
            if (IsMutGen(sc))
            {
                if (string.IsNullOrEmpty(setup.Seats[0].Role) || string.IsNullOrEmpty(setup.Seats[1].Role) || setup.Seats[0].Role == setup.Seats[1].Role) return false;
            }
            if (sc.HasCwMain)
            {
                var s1 = sc.CwStage1.Select(x => x.Code).ToList();
                var s2 = sc.CwStage2.Select(x => x.Code).ToList();
                if (!s1.Contains(setup.MainScheme1) || !s2.Contains(setup.MainScheme2)) return false;
            }
            return true;
        }
    }

    // ══════════════════════════════════════════════════════════════════════════
    //  세션 상태 블록
    // ══════════════════════════════════════════════════════════════════════════

    public sealed class MultiSeatInfo
    {
        public int Seat;
        public string Role = "";
        public bool Connected;
        public bool Occupied;
        public string Version;
        public int? Protocol;
        public long? JoinedAt;
        public long? ConnectedAt;
        public long? LastSeenAt;

        public JsonObject ToJson()
        {
            return new JsonObject
            {
                ["seat"] = Seat, ["role"] = Role, ["connected"] = Connected, ["occupied"] = Occupied,
                ["version"] = Version == null ? null : JsonValue.Create(Version),
                ["protocol"] = Protocol.HasValue ? (JsonNode)JsonValue.Create(Protocol.Value) : null,
                ["joinedAt"] = JoinedAt.HasValue ? (JsonNode)JsonValue.Create(JoinedAt.Value) : null,
                ["connectedAt"] = ConnectedAt.HasValue ? (JsonNode)JsonValue.Create(ConnectedAt.Value) : null,
                ["lastSeenAt"] = LastSeenAt.HasValue ? (JsonNode)JsonValue.Create(LastSeenAt.Value) : null,
            };
        }

        public static MultiSeatInfo FromJson(JsonObject o, int fallbackSeat)
        {
            if (o == null) return null;
            return new MultiSeatInfo
            {
                Seat = J.Int(o, "seat", fallbackSeat),
                Role = J.Str(o, "role"),
                Connected = J.Bool(o, "connected"),
                Occupied = J.Bool(o, "occupied"),
                Version = J.Has(o, "version") && J.Node(o, "version") is JsonValue ? J.Str(o, "version", null) : null,
                Protocol = J.HasNumber(o, "protocol") ? (int?)J.Int(o, "protocol") : null,
                JoinedAt = J.HasNumber(o, "joinedAt") ? (long?)J.Long(o, "joinedAt") : null,
                ConnectedAt = J.HasNumber(o, "connectedAt") ? (long?)J.Long(o, "connectedAt") : null,
                LastSeenAt = J.HasNumber(o, "lastSeenAt") ? (long?)J.Long(o, "lastSeenAt") : null,
            };
        }

        public static List<MultiSeatInfo> ParseList(JsonArray arr)
        {
            var list = new List<MultiSeatInfo>();
            if (arr == null) return list;
            int idx = 0;
            foreach (JsonNode n in arr)
            {
                MultiSeatInfo info = FromJson(n as JsonObject, idx);
                if (info != null) list.Add(info);
                idx++;
            }
            return list;
        }
    }

    public sealed class MultiTimers
    {
        public int HostGraceSeconds = 300;
        public int IdleCloseSeconds = 600;
        public int PingIntervalSeconds = 20;
        public int AuthTimeoutSeconds = 10;
        public int HostFirstConnectGraceSeconds = 180;
        public int RoomTtlSeconds = 43200;
        public int SeatCount = 2;

        public static MultiTimers Parse(JsonObject o)
        {
            if (o == null) return null;
            var t = new MultiTimers();
            t.HostGraceSeconds = J.Int(o, "hostGraceSeconds", t.HostGraceSeconds);
            t.IdleCloseSeconds = J.Int(o, "idleCloseSeconds", t.IdleCloseSeconds);
            t.PingIntervalSeconds = J.Int(o, "pingIntervalSeconds", t.PingIntervalSeconds);
            t.AuthTimeoutSeconds = J.Int(o, "authTimeoutSeconds", t.AuthTimeoutSeconds);
            t.HostFirstConnectGraceSeconds = J.Int(o, "hostFirstConnectGraceSeconds", t.HostFirstConnectGraceSeconds);
            t.RoomTtlSeconds = J.Int(o, "roomTtlSeconds", t.RoomTtlSeconds);
            t.SeatCount = J.Int(o, "seatCount", t.SeatCount);
            return t;
        }

        public JsonObject ToJson()
        {
            return new JsonObject
            {
                ["hostGraceSeconds"] = HostGraceSeconds, ["idleCloseSeconds"] = IdleCloseSeconds,
                ["pingIntervalSeconds"] = PingIntervalSeconds, ["authTimeoutSeconds"] = AuthTimeoutSeconds,
                ["hostFirstConnectGraceSeconds"] = HostFirstConnectGraceSeconds, ["roomTtlSeconds"] = RoomTtlSeconds,
                ["seatCount"] = SeatCount,
            };
        }
    }

    public sealed class MultiModal
    {
        public string Kind = "";
        public string Mine = "";
        public string Theirs = "";
        public int Done;
        public int Total;
        public int GraceLeftSec;

        public JsonObject ToJson()
        {
            var o = new JsonObject { ["kind"] = Kind };
            if (Kind == "versionMismatch") { o["mine"] = Mine; o["theirs"] = Theirs; }
            if (Kind == "replay") { o["done"] = Done; o["total"] = Total; }
            if (Kind == "peerOfflineGrace") { o["graceLeftSec"] = GraceLeftSec; }
            return o;
        }
    }

    public sealed class MultiActionPending
    {
        public string ActionId = "";
        public string Kind = "";
        public string Cmd = "";
        public int Id = -1;
        public int StateVersion;
        public string State = "waiting";   // "sending" | "waiting"
        public long At;

        public JsonObject ToJson()
        {
            return new JsonObject
            {
                ["actionId"] = ActionId, ["kind"] = Kind, ["cmd"] = Cmd, ["id"] = Id,
                ["stateVersion"] = StateVersion, ["state"] = State,
            };
        }
    }

    public sealed class MultiHelpOption
    {
        public int I;
        public string Uid = "";
        public string Code = "";
        public string Name = "";
        public string Type = "";
        public int Value;
        public string Source = "";

        public JsonObject ToJson()
        {
            return new JsonObject { ["i"] = I, ["uid"] = Uid, ["code"] = Code, ["name"] = Name, ["type"] = Type, ["value"] = Value, ["source"] = Source };
        }
    }

    public sealed class MultiLastWelcome
    {
        public bool Reconnected;
        public int Seat;
        public List<MultiSeatInfo> Seats;
        public long At;
    }

    /// <summary>스냅샷에서 파생한 표시 상태 — multi-lobby.js deriveOverlay 의 C# 판.</summary>
    public sealed class MultiOverlay
    {
        public bool Multi;
        public string Role = "";
        public int ViewerIndex;
        public int OpponentSeat = 1;
        public JsonObject Net;
        public JsonObject Pending;
        public JsonObject Help;
        public JsonObject Restart;
        public JsonObject BreakTimer;
        public JsonObject Kang;
        public JsonObject Opponent;
        public int ActivePlayer;
        public int ViewedSeat;
        public bool ViewingOpp;
        public bool CanViewOpp;
        public MultiActionPending ActionPending;
        public MultiModal Modal;
        public string NetBadge = "";
        public bool BreakActive;
        public bool HelpHelperTurn;
        public bool HelpLocked;
        public bool HelpCanRequest;
        public bool KangSplit;
        public bool CrossBlocked;
        public bool OverMulti;
        public bool RestartMine;
        /// <summary>6단계 — 캠페인 진행 중인가(복구·재시작 문구).</summary>
        public bool Campaign;
        /// <summary>6단계 — 재시작 라벨(캠페인이면 "현재 스테이지 재시작").</summary>
        public string RestartLabel = "재시작";
        public string ModalRaw = "";
        public string ModalMuted = "";
        public string HelpPhaseRaw = "idle";
        public string HelpStage = "idle";
        public bool HelpAvailable = true;
        public string HelpResultNorm = "";
        public bool HelpResolved;

        // 자주 쓰는 값의 평면화
        public bool HelpPresent;
        public string HelpPhase = "idle";
        public int HelpRequester = -1;
        public int HelpHelper = -1;
        public string HelpTitle = "";
        public int HelpNeed;
        public int HelpPaid;
        public int HelpSeq;
        public string HelpResult = "";
        public int[] HelpPicked = new int[0];
        public List<MultiHelpOption> HelpOptions = new List<MultiHelpOption>();
        public string PendingKind = "none";
        public int PendingOwner = -1;
        public int PendingId = -1;
        public string PendingTitle = "";
        public string BreakBy = "";
        public int BreakBySeat = -1;
        public int BreakElapsedSec;
        public string RestartState = "none";
        public int RestartFrom = -1;
        public int RestartSeq;
        public bool NetPeerOnline = true;
        public int NetGraceLeftSec;
        public bool NetReconnecting;
        public bool ReplayActive;
        public int ReplayDone;
        public int ReplayTotal;
        public bool ReplayError;
    }

    // ══════════════════════════════════════════════════════════════════════════
    //  멀티 로비·게스트 상태 기계 (multi-lobby.js 5단계의 C# 이식 · WPF 비의존)
    // ══════════════════════════════════════════════════════════════════════════

    public sealed class MultiLobbyState
    {
        public const string PhaseTitle = "title";
        public const string PhaseLobbyMenu = "lobby.menu";
        public const string PhaseCreateConnecting = "lobby.create.connecting";
        public const string PhaseCreateWaiting = "lobby.create.waiting";
        public const string PhaseCreateExpired = "lobby.create.expired";
        public const string PhaseJoinInput = "lobby.join.input";
        public const string PhaseJoinConnecting = "lobby.join.connecting";
        public const string PhaseJoinError = "lobby.join.error";
        public const string PhaseRoom = "room";
        public const string PhaseStarting = "starting";
        public const string PhasePlaying = "playing";
        public const string PhaseEnded = "ended";

        private readonly object _sync = new object();
        private readonly IMultiRelay _relay;

        public MultiCatalog Catalog { get; private set; }

        // ── 세션
        public string Phase { get; private set; } = PhaseTitle;
        public string Role { get; private set; } = "";
        public string RoomId { get; private set; } = "";
        public int Seat { get; private set; } = -1;
        public string SeatToken { get; private set; } = "";
        public string Version { get; private set; } = "";
        public int Protocol { get; private set; } = MultiRules.Protocol;
        public List<MultiSeatInfo> Seats { get; private set; }
        public long? GraceDeadline { get; private set; }
        public MultiTimers Timers { get; private set; }
        public string JoinInput { get; private set; } = "";
        public string JoinError { get; private set; } = "";
        public string ErrorCode { get; private set; } = "";
        public MultiModal StateModal { get; private set; }
        public MultiSetup Setup { get; private set; }
        public int SetupVersion { get; private set; }
        public int? ViewedSeat { get; private set; }
        public JsonObject Snapshot { get; private set; }
        public MultiOverlay Overlay { get; private set; }
        public bool Reconnecting { get; private set; }
        public MultiLastWelcome LastWelcome { get; private set; }
        public MultiActionPending ActionPending { get; private set; }
        public JsonObject PendingPrompt { get; private set; }
        public int PromptSeq { get; private set; }
        public bool NetModalDismissed { get; private set; }
        /// <summary>6단계 — '대기' 로 접은 모달 종류(같은 상태가 이어지는 동안만 숨김). 모바일 modalMuteKind.</summary>
        public string ModalMuteKind { get; private set; } = "";
        public HashSet<int> HelpSel { get; private set; } = new HashSet<int>();
        public int? BreakPromptId { get; private set; }
        public long BreakStartedAt { get; private set; }
        public long BreakBase { get; private set; }
        public long BreakAt { get; private set; }
        public long GraceBase { get; private set; }
        public long GraceAt { get; private set; }
        public string LastToast { get; private set; } = "";
        public int ToastSeq { get; private set; }
        public bool IsHostStartSent { get; private set; }
        /// <summary>2026-12-28 확정 — 종료 화면 [시나리오 선택] 뒤 새 판을 기다리는 중(옛 판 종료 스냅샷 무시). 모바일 awaitStart.</summary>
        public bool AwaitStart { get; private set; }

        private int _actionSeq;

        // ── 바깥(UI·테스트)과 잇는 자리
        /// <summary>상태가 바뀔 때마다(잠금 안에서) 호출된다. UI 는 Dispatcher.BeginInvoke 로 마샬링한다.</summary>
        public event Action Changed;
        public event Action<string> ToastEvent;
        /// <summary>호스트일 때 게스트 action(게임 행동) 수신.</summary>
        public Action<JsonObject> OnGuestAction;
        /// <summary>호스트일 때 게스트 resync 수신.</summary>
        public Action<JsonObject> OnResync;
        public Action<JsonObject> OnHostReconnected;
        /// <summary>호스트가 시작을 눌렀을 때(ui.start).</summary>
        public Action<JsonObject> OnStart;
        // ── W-1 PC 호스트(2026-12-28) — 이 기기가 호스트 엔진을 직접 돌릴 때의 연결 자리.
        //    IsLocalHost 면 본인 화면 명령·대납·재시작이 릴레이가 아니라 로컬 엔진으로 간다.
        public bool IsLocalHost { get; private set; }
        /// <summary>본인 화면 엔진 명령(cmd JSON) — 호스트 브리지 SendCommand 로.</summary>
        public Action<JsonObject> OnLocalHostCommand;
        /// <summary>본인 화면 help/restart 프레임 — 호스트 브리지 OnMultiFrame(좌석 0)으로.</summary>
        public Action<string, JsonObject> OnLocalHostFrame;
        /// <summary>게스트 help/restart 프레임 수신(호스트일 때) — 호스트 브리지 OnMultiFrame(좌석 1)으로.</summary>
        public Action<string, JsonObject> OnGuestFrame;

        public void SetLocalHost(bool on)
        {
            lock (_sync) { IsLocalHost = on; }
        }

        private bool LocalHostActive { get { return IsLocalHost && Role == "host"; } }

        /// <summary>호스트 시작이 엔진 검사에서 막혔을 때 — 방 화면으로 되돌린다.</summary>
        public void StartFailed(string message)
        {
            lock (_sync)
            {
                if (Phase == PhaseStarting) Phase = PhaseRoom;
                if (!string.IsNullOrEmpty(message)) Toast(message);
                RefreshOverlayLocked();
            }
        }

        /// <summary>로컬 호스트 엔진이 만든 본인 시점(HostLocal) 스냅샷 반영.</summary>
        public void ApplyLocalHostSnapshot(JsonObject snapshot)
        {
            if (snapshot == null) return;
            lock (_sync) { ApplyGameSnapshot(J.Clone(snapshot)); }
        }

        /// <summary>로컬 호스트 엔진이 본인에게 띄운 창(prompt/pay/부스트 확인) 반영.</summary>
        public void ApplyLocalHostPrompt(JsonObject prompt)
        {
            if (prompt == null) return;
            lock (_sync) { DeliverPromptPayload(J.Clone(prompt)); }
        }

        /// <summary>로컬 호스트 엔진이 본인 화면으로 보낸 help/restart 프레임 반영.</summary>
        public void ApplyLocalHostFrame(string type, JsonObject payload)
        {
            if (payload == null) return;
            lock (_sync)
            {
                if (type == MultiMsg.Help) ApplyHelpFrame(J.Clone(payload));
                else if (type == MultiMsg.Restart) ApplyRestartFrame(J.Clone(payload));
            }
        }

        public MultiLobbyState(IMultiRelay relay = null, MultiCatalog catalog = null)
        {
            _relay = relay;
            Catalog = catalog ?? new MultiCatalog();
            if (_relay != null) _relay.OutboxSent += OnOutboxSentInternal;
        }

        public void SetCatalog(MultiCatalog catalog)
        {
            lock (_sync) { Catalog = catalog ?? new MultiCatalog(); }
        }

        public string MyVersion { get { return Catalog != null && !string.IsNullOrEmpty(Catalog.AppVersion) ? Catalog.AppVersion : MultiRules.AppVersionDefault; } }

        // ────────────────────────────────────────── 작은 도우미

        private void RaiseChanged()
        {
            Action h = Changed;
            if (h != null) { try { h(); } catch { } }
        }

        private void Toast(string msg)
        {
            if (string.IsNullOrEmpty(msg)) return;
            LastToast = msg; ToastSeq++;
            Action<string> h = ToastEvent;
            if (h != null) { try { h(msg); } catch { } }
        }

        private MultiSendResult SendFrame(string type, JsonObject payload)
        {
            if (_relay == null) return MultiSendResult.Failed;
            return _relay.Send(type, payload ?? new JsonObject());
        }

        private string NextActionId() { _actionSeq++; return "a-" + _actionSeq; }

        private static List<MultiSeatInfo> MakeSeats(int connectedSeat)
        {
            var list = new List<MultiSeatInfo>();
            for (int i = 0; i < 2; i++)
            {
                list.Add(new MultiSeatInfo
                {
                    Seat = i, Role = i == 0 ? "host" : "guest",
                    Connected = i == connectedSeat, Occupied = i == connectedSeat,
                });
            }
            return list;
        }

        private static string FirstNonEmpty(params string[] values)
        {
            foreach (string v in values) if (!string.IsNullOrEmpty(v)) return v;
            return "";
        }

        // ────────────────────────────────────────── 화면 이동 (ui.*)

        public void UiOpenMulti()
        {
            lock (_sync)
            {
                if (Phase == PhaseTitle || Phase == PhaseLobbyMenu)
                {
                    Phase = PhaseLobbyMenu; JoinInput = ""; JoinError = ""; StateModal = null; ErrorCode = ""; Role = "";
                }
                RaiseChanged();
            }
        }

        /// <summary>모바일 openMulti(mode) 자리 — 남은 방 상태를 정리하고 로비로 들어간다.</summary>
        public void OpenMultiFromMenu(string mode = "")
        {
            lock (_sync)
            {
                if (Phase == PhaseRoom || Phase == PhaseStarting || Phase == PhasePlaying || Phase == PhaseEnded) DoLeaveRoom();
                else if (Phase == PhaseCreateConnecting || Phase == PhaseCreateWaiting || Phase == PhaseCreateExpired) DoCancelCreate();
                else if (Phase == PhaseJoinInput || Phase == PhaseJoinConnecting || Phase == PhaseJoinError) DoBackLobby();
                if (Phase == PhaseTitle || Phase == PhaseLobbyMenu)
                {
                    Phase = PhaseLobbyMenu; JoinInput = ""; JoinError = ""; StateModal = null; ErrorCode = ""; Role = "";
                }
                if (mode == "create") DoCreate();
                else if (mode == "join") DoJoinOpen();
                RaiseChanged();
            }
        }

        public void UiBackTitle()
        {
            lock (_sync)
            {
                if (Phase == PhaseLobbyMenu) { Phase = PhaseTitle; JoinInput = ""; JoinError = ""; StateModal = null; ErrorCode = ""; }
                RaiseChanged();
            }
        }

        public void UiCreate()
        {
            lock (_sync) { DoCreate(); RaiseChanged(); }
        }

        private void DoCreate()
        {
            if (Phase != PhaseLobbyMenu && Phase != PhaseCreateExpired) return;
            Phase = PhaseCreateConnecting; JoinError = ""; StateModal = null; ErrorCode = "";
            Role = "host"; RoomId = ""; Seat = -1; SeatToken = ""; Seats = null; GraceDeadline = null; Reconnecting = false;
            if (_relay != null) _relay.OpenConn(MultiMsg.Create, "", MyVersion, "");
        }

        public void UiCancelCreate()
        {
            lock (_sync) { DoCancelCreate(); RaiseChanged(); }
        }

        private void DoCancelCreate()
        {
            if (Phase != PhaseCreateConnecting && Phase != PhaseCreateWaiting && Phase != PhaseCreateExpired) return;
            string code = RoomId, token = SeatToken; string beforeRole = Role;
            Phase = PhaseLobbyMenu; Role = ""; RoomId = ""; Seat = -1; SeatToken = ""; Seats = null; ErrorCode = ""; GraceDeadline = null; StateModal = null; Reconnecting = false;
            if (_relay != null) _relay.CloseRelay();
            if (beforeRole == "host" && !string.IsNullOrEmpty(code) && _relay != null) _relay.DeleteRoom(code, token);
        }

        public void UiJoinOpen()
        {
            lock (_sync) { DoJoinOpen(); RaiseChanged(); }
        }

        private void DoJoinOpen()
        {
            if (Phase != PhaseLobbyMenu) return;
            Phase = PhaseJoinInput; JoinInput = ""; JoinError = ""; ErrorCode = ""; StateModal = null;
        }

        public void UiJoinInput(string value)
        {
            lock (_sync)
            {
                if (Phase == PhaseJoinInput || Phase == PhaseJoinError)
                {
                    JoinInput = MultiRules.SanitizeRoomCode(value);
                    JoinError = ""; Phase = PhaseJoinInput; ErrorCode = "";
                }
                RaiseChanged();
            }
        }

        public void UiJoin()
        {
            lock (_sync)
            {
                if ((Phase == PhaseJoinInput || Phase == PhaseJoinError) && JoinInput.Length >= MultiRules.CodeMin)
                {
                    Phase = PhaseJoinConnecting; JoinError = ""; ErrorCode = ""; Role = "guest";
                    if (_relay != null) _relay.OpenConn(MultiMsg.Join, JoinInput, MyVersion, "");
                }
                RaiseChanged();
            }
        }

        public void UiBackLobby()
        {
            lock (_sync) { DoBackLobby(); RaiseChanged(); }
        }

        private void DoBackLobby()
        {
            if (Phase == PhaseJoinInput || Phase == PhaseJoinConnecting || Phase == PhaseJoinError)
            {
                Phase = PhaseLobbyMenu; JoinInput = ""; JoinError = ""; StateModal = null; ErrorCode = ""; Role = "";
                if (_relay != null) _relay.CloseRelay();
            }
        }

        public void UiModalClose()
        {
            lock (_sync)
            {
                StateModal = null;
                if (Phase == PhaseJoinError && JoinError == "버전 불일치") { Phase = PhaseJoinInput; JoinError = ""; }
                RaiseChanged();
            }
        }

        public bool CanStartNow()
        {
            lock (_sync) { return Setup != null && MultiSetupRules.CanStart(Setup, Catalog); }
        }

        /// <summary>
        /// 방 셋업(Setup.ToJson) → 호스트 엔진 시작 요청(cmd:"start").
        /// 모바일 multi-lobby.js hostStartRequest 와 같은 계약이다(W-1).
        /// </summary>
        public static JsonObject HostStartRequest(JsonObject setup)
        {
            if (setup == null) return null;
            JsonArray seats = J.Arr(setup, "seats");
            JsonObject s0 = seats != null && seats.Count > 0 ? seats[0] as JsonObject : null;
            JsonObject s1 = seats != null && seats.Count > 1 ? seats[1] as JsonObject : null;
            var req = new JsonObject
            {
                ["cmd"] = "start",
                ["multi"] = true,
                ["players"] = 2,
                ["scenario"] = J.Str(setup, "scenarioKey"),
                ["hero"] = s0 != null ? J.Str(s0, "heroKey") : "",
                ["hero2"] = s1 != null ? J.Str(s1, "heroKey") : "",
                ["difficulty"] = J.Str(setup, "difficulty", "normal"),
                ["module"] = J.Str(setup, "module"),
                ["decks"] = new JsonArray(
                    s0 != null ? J.Str(s0, "deckPath") : "",
                    s1 != null ? J.Str(s1, "deckPath") : ""),
            };
            if (J.Str(req, "difficulty") == "") req["difficulty"] = "normal";
            // W-4 — 게스트 저장 덱 본문. 엔진 브리지가 ParseGuestDeckJson 엄격 검증 후 주입한다.
            JsonObject guestDeck = s1 != null ? J.Obj(s1, "deckJson") : null;
            if (guestDeck != null && J.Arr(guestDeck, "cards") != null && J.Arr(guestDeck, "cards").Count > 0)
                req["guestDeckJson"] = J.Clone(guestDeck);
            JsonArray modules = J.Arr(setup, "modules");
            if (modules != null && modules.Count > 0) req["modules"] = modules.DeepClone();
            string ms1 = J.Str(setup, "mainScheme1"), ms2 = J.Str(setup, "mainScheme2");
            if (ms1 != "" || ms2 != "") { req["mainScheme1"] = ms1; req["mainScheme2"] = ms2; }
            return req;
        }

        public void UiStart()
        {
            lock (_sync)
            {
                if (Phase == PhaseRoom && Setup != null && MultiSetupRules.CanStart(Setup, Catalog))
                {
                    Phase = PhaseStarting;
                    if (OnStart != null) { try { OnStart(J.Clone(Setup.ToJson())); } catch { } }
                }
                RaiseChanged();
            }
        }

        public void UiLeaveRoom()
        {
            lock (_sync) { DoLeaveRoom(); RaiseChanged(); }
        }

        /// <summary>2026-12-28 확정 — 종료 화면 [나가기]: 방을 나가고 타이틀로 돌아간다.</summary>
        public void UiLeaveRoomToTitle()
        {
            lock (_sync) { DoLeaveRoom(true); RaiseChanged(); }
        }

        /// <summary>2026-12-28 확정 — 종료 화면 [시나리오 선택]: 방은 유지한 채 셋업으로 돌아간다.
        /// 호스트는 setup.stage:"scenario" 로비 스냅샷을 보내 게스트도 같은 화면으로 합류시키고,
        /// 게스트는 먼저 셋업 화면으로 가서 호스트 스냅샷을 기다린다(모바일 selectScenario 와 같은 흐름).</summary>
        public void UiSelectScenario()
        {
            lock (_sync)
            {
                if (Phase != PhaseEnded) return;
                if (Role != "host" && Role != "guest") return;
                if (Setup == null && Role == "host") Setup = MultiSetupRules.CreateHostSetup(Catalog);
                if (Setup != null)
                {
                    Setup.Stage = "scenario";
                    Setup.Version++;
                    SetupVersion = Setup.Version;
                    if (Setup.Seats != null && Setup.Seats.Length > 1) Setup.Seats[1].Ready = false;
                }
                Phase = PhaseRoom;
                AwaitStart = true;
                Snapshot = null; Overlay = null; ViewedSeat = null; PendingPrompt = null; ActionPending = null;
                HelpSel.Clear(); NetModalDismissed = false; ModalMuteKind = "";
                if (Role == "host") PushLobbySnapshot();
                RaiseChanged();
            }
        }

        private void DoLeaveRoom(bool toTitle = false)
        {
            // 2026-12-28 — 상대 나감(peerGone)·만료/삭제/방 없음 등 어떤 상태에서도 [방 나가기]가
            //  확실히 동작하도록 early return 을 없앤다. 타이틀에 아무 상태도 없을 때만 아무 일도 안 한다.
            bool peerGone = (StateModal != null && StateModal.Kind == "peerGone")
                || (Overlay != null && Overlay.Modal != null && Overlay.Modal.Kind == "peerGone")
                || (Overlay != null && Overlay.ModalRaw == "peerGone");
            bool nothing = Phase == PhaseTitle && StateModal == null && string.IsNullOrEmpty(RoomId) && string.IsNullOrEmpty(Role);
            if (nothing) return;
            IsLocalHost = false;
            AwaitStart = false;
            string code = RoomId, token = SeatToken, beforeRole = Role;
            // 상대 나감에서 나가는 것은 확실히 타이틀(PhaseTitle)로 복귀한다.
            Phase = (toTitle || peerGone) ? PhaseTitle : PhaseLobbyMenu; Role = ""; RoomId = ""; Seat = -1; SeatToken = ""; Seats = null; Setup = null; SetupVersion = 0;
            GraceDeadline = null; StateModal = null; ErrorCode = ""; ViewedSeat = null; Snapshot = null; Overlay = null;
            HelpSel.Clear(); NetModalDismissed = false; ModalMuteKind = ""; ActionPending = null; PendingPrompt = null; Reconnecting = false; LastWelcome = null;
            BreakPromptId = null; BreakStartedAt = 0; BreakBase = 0; BreakAt = 0;
            if (_relay != null) _relay.CloseRelay();
            if (beforeRole == "host" && !string.IsNullOrEmpty(code) && _relay != null) _relay.DeleteRoom(code, token);
        }

        // ────────────────────────────────────────── 셋업 (방 화면)

        private MultiSetupResult ApplySetupEvent(MultiSetupEvent ev)
        {
            if (Setup == null || (Phase != PhaseRoom && Phase != PhaseStarting))
                return new MultiSetupResult { Ok = false, Error = "INVALID" };
            var ctx = new MultiSetupCtx { Seat = Seat, Role = Role, Catalog = Catalog };
            MultiSetupResult res = MultiSetupRules.Apply(Setup, ev, ctx);
            if (!res.Ok) { if (!string.IsNullOrEmpty(res.Toast)) Toast(res.Toast); return res; }
            Setup = res.Setup;
            SetupVersion = Setup.Version;
            AfterSetupChange(ev);
            return res;
        }

        private void AfterSetupChange(MultiSetupEvent ev)
        {
            if (Role == "host") PushLobbySnapshot();
            else if (Role == "guest")
            {
                string type = ev.T != null && ev.T.StartsWith("setup.", StringComparison.Ordinal) ? ev.T.Substring(6) : ev.T;
                var ap = new JsonObject
                {
                    ["kind"] = "setup", ["actionId"] = NextActionId(), ["type"] = type, ["baseSetupVersion"] = Setup.Version,
                };
                if (ev.Key != null) ap["key"] = ev.Key;
                if (ev.D != null) ap["d"] = ev.D;
                if (ev.Path != null) ap["path"] = ev.Path;
                if (ev.T == "setup.deck") ap["deckJson"] = ev.DeckJson != null ? (JsonNode)J.Clone(ev.DeckJson) : null;
                if (ev.Value.HasValue) ap["value"] = ev.Value.Value;
                if (ev.V.HasValue) ap["v"] = ev.V.Value;
                if (ev.ValueText != null) ap["value"] = ev.ValueText;
                if (ev.Code != null) ap["code"] = ev.Code;
                if (ev.Stage.HasValue) ap["stage"] = ev.Stage.Value;
                SendFrame(MultiMsg.Action, ap);
            }
            RaiseChanged();
        }

        public MultiSetupResult SetupScenario(string key) { lock (_sync) { return ApplySetupEvent(new MultiSetupEvent { T = "setup.scenario", Key = key }); } }
        public MultiSetupResult SetupDifficulty(string d) { lock (_sync) { return ApplySetupEvent(new MultiSetupEvent { T = "setup.difficulty", D = d }); } }
        public MultiSetupResult SetupModule(string key) { lock (_sync) { return ApplySetupEvent(new MultiSetupEvent { T = "setup.module", Key = key }); } }
        public MultiSetupResult SetupModToggle(string key) { lock (_sync) { return ApplySetupEvent(new MultiSetupEvent { T = "setup.modToggle", Key = key }); } }
        public MultiSetupResult SetupMainScheme(int stage, string code) { lock (_sync) { return ApplySetupEvent(new MultiSetupEvent { T = "setup.mainscheme", Stage = stage, Code = code }); } }
        public MultiSetupResult SetupHero(string key, int seat = -1) { lock (_sync) { return ApplySetupEvent(new MultiSetupEvent { T = "setup.hero", Key = key, Seat = seat >= 0 ? (int?)seat : null }); } }
        public MultiSetupResult SetupDeck(string path, int seat = -1)
        {
            lock (_sync)
            {
                // W-4 — 내 기기의 저장 덱을 고르면 본문 JSON도 함께 보낸다(게스트일 때 호스트가 읽을 수 있게).
                JsonObject dj = null;
                if (!string.IsNullOrEmpty(path) && Catalog != null)
                {
                    MultiDeck found = Catalog.Decks.FirstOrDefault(x => x.Path == path);
                    if (found != null) dj = J.Clone(found.DeckJson);
                }
                return ApplySetupEvent(new MultiSetupEvent { T = "setup.deck", Path = path ?? "", DeckJson = dj, Seat = seat >= 0 ? (int?)seat : null });
            }
        }
        public MultiSetupResult SetupDeck(string path, JsonObject deckJson, int seat = -1)
        {
            lock (_sync) { return ApplySetupEvent(new MultiSetupEvent { T = "setup.deck", Path = path ?? "", DeckJson = J.Clone(deckJson), Seat = seat >= 0 ? (int?)seat : null }); }
        }
        public MultiSetupResult SetupReady(bool want) { lock (_sync) { return ApplySetupEvent(new MultiSetupEvent { T = "setup.ready", Value = want }); } }
        public MultiSetupResult SetupRole(string key) { lock (_sync) { return ApplySetupEvent(new MultiSetupEvent { T = "setup.role", Key = key }); } }
        /// <summary>6단계 — 호스트 캠페인 모드 토글(자동 검사 드라이버가 부르는 이름). 모바일 setupToggleCampaign.</summary>
        public MultiSetupResult SetupCampaign(bool want) { lock (_sync) { return ApplySetupEvent(new MultiSetupEvent { T = "setup.campaign", V = want, Value = want }); } }
        public MultiSetupResult SetupToggleCampaign() { lock (_sync) { return ApplySetupEvent(new MultiSetupEvent { T = "setup.campaign", V = !(Setup != null && Setup.Campaign), Value = !(Setup != null && Setup.Campaign) }); } }
        public MultiSetupResult SetupStage(string stage) { lock (_sync) { return ApplySetupEvent(new MultiSetupEvent { T = "setup.stage", ValueText = stage ?? "" }); } }

        /// <summary>6단계 — 이 방이 캠페인 모드인가(모바일 isCampaignMode).</summary>
        public bool IsCampaignMode() { lock (_sync) { return IsCampaignModeLocked(); } }

        private bool IsCampaignModeLocked()
        {
            if (Setup != null && Setup.Campaign) return true;
            if (Snapshot != null)
            {
                if (J.Bool(Snapshot, "campaign")) return true;
                if (J.Obj(Snapshot, "campaign") != null) return true;
            }
            return false;
        }

        /// <summary>캠페인 스테이지 문구(방 화면 표시용).</summary>
        public string CampStageText()
        {
            lock (_sync)
            {
                if (Setup == null || Catalog == null) return "";
                return MultiSetupRules.CampStageText(Setup, Catalog.ScenarioOf(Setup.ScenarioKey), Catalog);
            }
        }

        private void PushLobbySnapshot()
        {
            if (Role != "host" || Setup == null) return;
            SendFrame(MultiMsg.Snapshot, new JsonObject { ["kind"] = "lobby", ["setup"] = Setup.ToJson() });
        }

        private void ApplyLobbySnapshot(JsonObject p)
        {
            if ((Phase == PhaseRoom || Phase == PhaseStarting || Phase == PhaseEnded) && p != null && J.Obj(p, "setup") != null)
            {
                // 2026-12-28 — 호스트가 종료 화면 [시나리오 선택]으로 돌아가 보낸 로비 스냅샷:
                // 게스트도 종료 화면에서 셋업(room)으로 합류한다(모바일 relay.lobbySnapshot).
                bool fromEnded = Phase == PhaseEnded;
                Setup = MultiSetup.FromJson(J.Obj(p, "setup"));
                SetupVersion = Setup != null ? Setup.Version : 0;
                if (fromEnded)
                {
                    Phase = PhaseRoom;
                    AwaitStart = true;
                    Snapshot = null; Overlay = null; ViewedSeat = null; PendingPrompt = null; ActionPending = null;
                    HelpSel.Clear(); NetModalDismissed = false; ModalMuteKind = "";
                }
            }
            RefreshOverlay();
        }

        // ────────────────────────────────────────── 릴레이 이벤트 (스레드는 호출자 책임 — 잠금 안)

        /// <summary>릴레이 프레임 수신. RelayWsClient.Frame 이벤트에서 부른다(UI 는 Dispatcher 로 마샬링).</summary>
        public void OnFrame(RelayFrame frame)
        {
            if (frame == null) return;
            lock (_sync)
            {
                string t = frame.Type ?? "";
                JsonObject p = frame.Payload ?? new JsonObject();
                if (t == MultiMsg.Pong) { return; }
                if (t == MultiMsg.Created) { ApplyCreated(p); return; }
                if (t == MultiMsg.Welcome) { ApplyWelcome(p); return; }
                if (t == MultiMsg.Seat) { ApplySeat(p); return; }
                if (t == MultiMsg.Error)
                {
                    if (ActionPending != null) { ActionPending = null; }
                    ApplyError(p);
                    return;
                }
                if (t == MultiMsg.Snapshot)
                {
                    string kind = J.Str(p, "kind");
                    if (kind == "lobby") { ApplyLobbySnapshot(p); return; }
                    if (kind == "start" || kind == "state")
                    {
                        if (J.Obj(p, "setup") != null) ApplyLobbySnapshot(p);
                        JsonObject st = J.Obj(p, "state") ?? J.Obj(p, "snapshot");
                        if (st == null && J.Str(p, "t") == "snapshot") st = p;
                        if (st != null) ApplyGameSnapshot(st);
                        else RaiseChanged();
                        return;
                    }
                    ApplyGameSnapshot(p);
                    return;
                }
                if (t == MultiMsg.Prompt) { DeliverPromptPayload(p); return; }
                if (t == MultiMsg.Action)
                {
                    string kind = J.Str(p, "kind");
                    if (kind == "setup" && Role == "host" && Setup != null) { ApplyGuestAction(p); return; }
                    if (kind == "action_ack")
                    {
                        string id = FirstNonEmpty(J.Str(p, "actionId"), J.Str(p, "ackActionId"), J.Str(p, "ackOf"), J.Str(p, "of"));
                        ClearActionPending(id);
                        return;
                    }
                    if (kind == "ack" && Role != "host")
                    {
                        // 게스트 쪽 ack 는 내 action 확인 대기 해제용이다. 호스트 쪽 ack 는
                        // 게스트의 부스트 확인(M-13)이라 아래 OnGuestAction 으로 엔진에 넘긴다.
                        string id = FirstNonEmpty(J.Str(p, "actionId"), J.Str(p, "ackActionId"), J.Str(p, "ackOf"), J.Str(p, "of"));
                        ClearActionPending(id);
                        return;
                    }
                    if (Role == "host" && OnGuestAction != null)
                    {
                        try { OnGuestAction(J.Clone(p)); } catch { }
                    }
                    return;
                }
                if (t == MultiMsg.Resync)
                {
                    if (Role == "host" && OnResync != null) { try { OnResync(J.Clone(p)); } catch { } }
                    return;
                }
                if (t == MultiMsg.Restart)
                {
                    ApplyRestartFrame(p);
                    // W-1 — PC 호스트면 게스트 재시작 요청을 로컬 엔진에도 넘긴다(동의 처리 주체).
                    if (Role == "host" && OnGuestFrame != null) { try { OnGuestFrame(t, J.Clone(p)); } catch { } }
                    return;
                }
                if (t == MultiMsg.BreakTimer) { ApplyBreakTimerFrame(p); return; }
                if (t == MultiMsg.Help)
                {
                    ApplyHelpFrame(p);
                    // W-1 — PC 호스트면 게스트 대납 요청/반환을 로컬 엔진에도 넘긴다.
                    if (Role == "host" && OnGuestFrame != null) { try { OnGuestFrame(t, J.Clone(p)); } catch { } }
                    return;
                }
            }
        }

        /// <summary>전송이 끝내 끊겼을 때(초기 접속 실패) 또는 fatal error 뒤 소켓이 닫혔을 때 — RelayWsClient.Closed.</summary>
        public void OnTransportClosed(int code, bool fatal = false)
        {
            lock (_sync)
            {
                if (fatal)
                {
                    // fatal error(REPLACED·ROOM_EXPIRED 등) — error 프레임이 modal 을 이미 세웠다. 재접속하지 않는다.
                    Reconnecting = false;
                    if (Phase == PhaseCreateConnecting) { Phase = PhaseCreateExpired; ErrorCode = "CONNECTION_FAILED"; }
                    else if (Phase == PhaseJoinConnecting) { Phase = PhaseJoinError; JoinError = "연결 실패"; ErrorCode = "CONNECTION_FAILED"; }
                    RaiseChanged();
                    return;
                }
                if (Phase == PhaseCreateConnecting) { Phase = PhaseCreateExpired; ErrorCode = "CONNECTION_FAILED"; }
                else if (Phase == PhaseJoinConnecting) { Phase = PhaseJoinError; JoinError = "연결 실패"; ErrorCode = "CONNECTION_FAILED"; }
                else if (Phase == PhaseRoom || Phase == PhaseStarting || Phase == PhasePlaying || Phase == PhaseEnded)
                {
                    Reconnecting = true;
                    if (StateModal == null) StateModal = new MultiModal { Kind = "reconnecting" };
                }
                RaiseChanged();
            }
        }

        /// <summary>방 안에서 소켓이 끊겨 자동 재접속이 시작됐다 — RelayWsClient.ReconnectScheduled.</summary>
        public void OnReconnectScheduled()
        {
            lock (_sync)
            {
                if (Phase == PhaseRoom || Phase == PhaseStarting || Phase == PhasePlaying || Phase == PhaseEnded || Phase == PhaseCreateWaiting)
                {
                    Reconnecting = true;
                    if (StateModal == null) StateModal = new MultiModal { Kind = "reconnecting" };
                }
                RaiseChanged();
            }
        }

        private void ApplyCreated(JsonObject p)
        {
            if (Phase == PhaseCreateConnecting)
            {
                Phase = PhaseCreateWaiting;
                Role = "host"; Seat = 0;
                RoomId = J.Str(p, "roomId"); SeatToken = J.Str(p, "seatToken");
                Version = J.Str(p, "version"); if (Version == "") Version = MyVersion;
                Protocol = J.HasNumber(p, "protocol") ? J.Int(p, "protocol", MultiRules.Protocol) : MultiRules.Protocol;
                Seats = MultiSeatInfo.ParseList(J.Arr(p, "seats")); if (Seats.Count == 0) Seats = MakeSeats(0);
                Timers = MultiTimers.Parse(J.Obj(p, "timers"));
                GraceDeadline = J.HasNumber(p, "graceDeadline") ? (long?)J.Long(p, "graceDeadline") : null;
                Reconnecting = false;
                if (StateModal != null && StateModal.Kind == "reconnecting") StateModal = null;
                ModalMuteKind = "";
                if (_relay != null) _relay.AttachSession(RoomId, Version, SeatToken);
            }
            RefreshOverlay();
        }

        private void ApplyWelcome(JsonObject p)
        {
            if (Phase == PhaseJoinConnecting)
            {
                Phase = PhaseRoom;
                Role = J.Str(p, "role"); if (Role == "") Role = "guest";
                Seat = J.HasNumber(p, "seat") ? J.Int(p, "seat", 1) : 1;
                RoomId = J.Str(p, "roomId"); if (RoomId == "") RoomId = JoinInput;
                SeatToken = J.Str(p, "seatToken");
                Version = J.Str(p, "version"); if (Version == "") Version = MyVersion;
                Protocol = J.HasNumber(p, "protocol") ? J.Int(p, "protocol", MultiRules.Protocol) : MultiRules.Protocol;
                Seats = MultiSeatInfo.ParseList(J.Arr(p, "seats")); if (Seats.Count == 0) Seats = MakeSeats(1);
                Timers = MultiTimers.Parse(J.Obj(p, "timers"));
                GraceDeadline = J.HasNumber(p, "graceDeadline") ? (long?)J.Long(p, "graceDeadline") : null;
                Setup = null; JoinError = ""; ErrorCode = "";
                Reconnecting = false;
                LastWelcome = new MultiLastWelcome { Reconnected = J.Bool(p, "reconnected"), Seat = Seat, Seats = Seats, At = MultiRules.NowMs() };
                if (StateModal != null && StateModal.Kind == "reconnecting") StateModal = null;
                ModalMuteKind = "";
                if (_relay != null) _relay.AttachSession(RoomId, Version, SeatToken);
                RefreshOverlay();
                return;
            }
            if (Phase == PhaseRoom || Phase == PhaseStarting || Phase == PhasePlaying || Phase == PhaseEnded || Phase == PhaseCreateWaiting)
            {
                // 재접속 복구 — welcome.seats[] 가 좌석 상태의 진실의 원천이다
                bool wasInRoom = true;
                List<MultiSeatInfo> seats = MultiSeatInfo.ParseList(J.Arr(p, "seats"));
                if (seats.Count > 0) Seats = seats;
                GraceDeadline = J.HasNumber(p, "graceDeadline") ? (long?)J.Long(p, "graceDeadline") : null;
                MultiTimers tm = MultiTimers.Parse(J.Obj(p, "timers"));
                if (tm != null) Timers = tm;
                if (J.Str(p, "seatToken") != "" && SeatToken == "") SeatToken = J.Str(p, "seatToken");
                if (J.HasNumber(p, "seat") && (Seat < 0 || Phase == PhaseCreateWaiting)) Seat = J.Int(p, "seat", Seat);
                if (J.Str(p, "role") != "") Role = J.Str(p, "role");
                Reconnecting = false;
                LastWelcome = new MultiLastWelcome { Reconnected = J.Bool(p, "reconnected"), Seat = Seat, Seats = Seats, At = MultiRules.NowMs() };
                if (StateModal != null && StateModal.Kind == "reconnecting") StateModal = null;
                ModalMuteKind = "";
                if (_relay != null) _relay.AttachSession(RoomId, Version, SeatToken);
                if (wasInRoom)
                {
                    if (Role == "guest" && (Phase == PhaseRoom || Phase == PhaseStarting || Phase == PhasePlaying || Phase == PhaseEnded))
                        SendFrame(MultiMsg.Resync, new JsonObject { ["reason"] = "reconnect", ["stateVersion"] = CurrentStateVersion() });
                    if (Role == "host")
                    {
                        PushLobbySnapshot();
                        if (OnHostReconnected != null) { try { OnHostReconnected(J.Clone(p)); } catch { } }
                    }
                    NetModalDismissed = false;
                    Toast("재접속");
                    if (_relay != null) _relay.FlushOutbox();
                }
                RefreshOverlay();
            }
        }

        private void ApplySeat(JsonObject p)
        {
            JsonArray seatArr = J.Arr(p, "seats");
            if (seatArr == null) return;
            int changed = J.Int(p, "changedSeat", -1);
            bool connected = J.Bool(p, "connected");
            string reason = J.Str(p, "reason");
            List<MultiSeatInfo> parsed = MultiSeatInfo.ParseList(seatArr);

            if (Phase == PhaseCreateWaiting)
            {
                if (changed == 1 && connected && parsed.Count > 1 && parsed[1].Occupied)
                {
                    Seats = parsed;
                    GraceDeadline = J.HasNumber(p, "graceDeadline") ? (long?)J.Long(p, "graceDeadline") : null;
                    Phase = PhaseRoom; Seat = 0; Role = "host";
                }
            }
            if (Phase == PhaseRoom || Phase == PhaseStarting || Phase == PhasePlaying || Phase == PhaseEnded)
            {
                if (parsed.Count > 0) Seats = parsed;
                GraceDeadline = J.HasNumber(p, "graceDeadline") ? (long?)J.Long(p, "graceDeadline") : null;
                if (changed == 1 && !connected && Setup != null)
                {
                    // 게스트 이탈 — 준비 해제(호스트는 시작 불가)
                    Setup.Seats[1].Ready = false;
                    Setup.Version = Setup.Version + 1;
                    SetupVersion = Setup.Version;
                }
                if (Phase == PhaseRoom && Role == "host")
                {
                    if (Setup == null)
                    {
                        Setup = MultiSetupRules.CreateHostSetup(Catalog);
                        SetupVersion = Setup.Version;
                        PushLobbySnapshot();
                    }
                    else if (changed == 1 && connected)
                    {
                        PushLobbySnapshot();
                    }
                }
                if (Role == "host" && changed == 1)
                {
                    if (connected) Toast(reason == "reconnected" ? "P2 재접속" : "P2 입장");
                    else Toast("P2 연결 끊김");
                }
                else if (Role == "guest" && changed == 0)
                {
                    Toast(connected ? "P1 재접속" : "P1 연결 끊김");
                }
            }
            RefreshOverlay();
        }

        private void ApplyError(JsonObject p)
        {
            string code = J.Str(p, "code");
            bool fatal = !(p != null && J.HasBool(p, "fatal") && !J.Bool(p, "fatal"));
            if (Phase == PhaseCreateConnecting)
            {
                ErrorCode = code; Phase = PhaseCreateExpired;
                if (code == MultiErr.VersionMismatch)
                    StateModal = new MultiModal { Kind = "versionMismatch", Mine = FirstNonEmpty(J.Str(p, "actual"), J.Str(p, "mine"), MyVersion), Theirs = J.Str(p, "expected") };
            }
            else if (Phase == PhaseCreateWaiting)
            {
                // 2026-12-28 — 모바일과 같게: 방 코드 대기 중 받은 치명적 오류(방 소실 등)는 '만료' 팝업([다시]/[취소])으로 바꾼다.
                if (fatal) { ErrorCode = code; Phase = PhaseCreateExpired; }
            }
            else if (Phase == PhaseJoinConnecting)
            {
                ErrorCode = code;
                if (code == MultiErr.RoomNotFound || code == MultiErr.RoomExpired) JoinError = "방 없음";
                else if (code == MultiErr.RoomFull) JoinError = "정원 초과";
                else if (code == MultiErr.VersionMismatch)
                {
                    JoinError = "버전 불일치";
                    StateModal = new MultiModal { Kind = "versionMismatch", Mine = FirstNonEmpty(J.Str(p, "actual"), J.Str(p, "mine"), MyVersion), Theirs = J.Str(p, "expected") };
                }
                else if (code == MultiErr.ProtocolMismatch) JoinError = "버전 불일치";
                else JoinError = "연결 실패";
                Phase = PhaseJoinError;
            }
            else if (Phase == PhaseRoom || Phase == PhaseStarting || Phase == PhasePlaying || Phase == PhaseEnded)
            {
                ErrorCode = code;
                if (code == MultiErr.RoomExpired || code == MultiErr.RoomDeleted) { StateModal = new MultiModal { Kind = "peerGone" }; Overlay = null; }
                else if (code == MultiErr.Replaced) { StateModal = new MultiModal { Kind = "replaced" }; }
                else if (code == MultiErr.PeerOffline) Toast("상대 연결 끊김");
            }
            if (fatal)
            {
                // 릴레이가 곧 이 error 를 보낸 소켓을 close code 로 닫는다 — RelayWsClient 가 fatal 을 보고 재접속하지 않는다.
                Reconnecting = false;
            }
            RefreshOverlay();
        }

        private void ApplyGuestAction(JsonObject ap)
        {
            var ev = new MultiSetupEvent { T = "setup." + J.Str(ap, "type") };
            if (J.Has(ap, "key")) ev.Key = J.Str(ap, "key");
            if (J.Has(ap, "d")) ev.D = J.Str(ap, "d");
            if (J.Has(ap, "path")) ev.Path = J.Str(ap, "path");
            if (J.Has(ap, "deckJson")) ev.DeckJson = J.Clone(J.Obj(ap, "deckJson"));   // W-4 — null 이면 추천 기본 덱으로 초기화
            if (J.HasBool(ap, "value")) ev.Value = J.Bool(ap, "value");
            if (J.Has(ap, "value") && J.Str(ap, "value") != "") ev.ValueText = J.Str(ap, "value");
            if (J.HasBool(ap, "v")) ev.V = J.Bool(ap, "v");
            if (J.Has(ap, "code")) ev.Code = J.Str(ap, "code");
            if (J.HasNumber(ap, "stage")) ev.Stage = J.Int(ap, "stage");
            var ctx = new MultiSetupCtx { Seat = 1, Role = "guest", Catalog = Catalog, SkipUnlock = true };
            MultiSetupResult res = MultiSetupRules.Apply(Setup, ev, ctx);
            if (!res.Ok) return;
            Setup = res.Setup;
            SetupVersion = Setup.Version;
            PushLobbySnapshot();
            RefreshOverlay();
        }

        // ────────────────────────────────────────── 스냅샷 · 오버레이

        public int CurrentStateVersion()
        {
            return Snapshot != null ? J.Int(Snapshot, "stateVersion") : 0;
        }

        private void ApplyGameSnapshot(JsonObject m)
        {
            if (m == null) return;
            // 2026-12-28 — [시나리오 선택] 뒤 늦게 온 옛 판 종료 스냅샷은 무시한다(모바일 onState awaitStart).
            if (AwaitStart && J.Bool(m, "gameOver")) return;
            if (!J.Bool(m, "gameOver")) AwaitStart = false;
            Snapshot = m;
            int sv = J.Int(m, "stateVersion");
            if (ActionPending != null)
            {
                // 확인 대기 해제: state(stateVersion 증가) 또는 action_ack(actionId) 수신
                string ackId = FirstNonEmpty(J.Str(m, "ackActionId"), J.Str(m, "lastActionId"), J.Str(m, "lastAckActionId"));
                if (ackId == "") { JsonObject ack = J.Obj(m, "ack"); if (ack != null) ackId = J.Str(ack, "actionId"); }
                if ((ackId != "" && ackId == ActionPending.ActionId) || sv > ActionPending.StateVersion) ActionPending = null;
            }
            int pendingId = J.Int(m, "pendingId", -1);
            if (BreakPromptId.HasValue && pendingId != BreakPromptId.Value)
            {
                // 쉬는 시간 프롬프트가 닫히면(스냅샷 pendingId 변경) breakTimer stop 송신 (M-21)
                int el = (int)Math.Max(0, Math.Round((MultiRules.NowMs() - (BreakStartedAt > 0 ? BreakStartedAt : MultiRules.NowMs())) / 1000.0));
                BreakPromptId = null; BreakStartedAt = 0;
                ToastStopBreakTimer(el);
            }
            if (PendingPrompt != null && !J.HasNumber(PendingPrompt, "boostId"))
            {
                // 부스트 확인 창(boostId)은 스냅샷 pendingId 와 무관하다 — [확인] 클릭으로만 닫는다.
                int pid = J.Int(PendingPrompt, "id", -2);
                JsonObject pending = J.Obj(m, "pending");
                int pOwner = pending != null ? J.Int(pending, "owner", -1) : -1;
                if (pendingId != pid) PendingPrompt = null;
                else if (pOwner >= 0 && Overlay != null && pOwner != Overlay.ViewerIndex) PendingPrompt = null;
            }
            RefreshOverlay();
        }

        private void ToastStopBreakTimer(int elapsedSec)
        {
            SendBreakTimer("stop", elapsedSec);
        }

        private void DeliverPromptPayload(JsonObject p)
        {
            JsonObject m = PromptMessageOf(p);
            if (m == null) return;
            if (J.Str(m, "t") == "prompt" && J.Bool(m, "breakTimer") && Overlay != null && Overlay.Multi)
            {
                BreakPromptId = J.Int(m, "id");
                BreakStartedAt = MultiRules.NowMs();
                SendBreakTimer("start", 0);
            }
            PendingPrompt = m;
            PromptSeq++;
            RefreshOverlay();
        }

        /// <summary>릴레이 prompt payload → prompt/pay 메시지 (모바일 promptMessageOf 와 동일).</summary>
        public static JsonObject PromptMessageOf(JsonObject p)
        {
            if (p == null) return null;
            string t = J.Str(p, "t");
            if (t == "prompt" || t == "pay") return J.Clone(p);
            // 부스트·공개 확인 창(bigcard/reveal + boostId) — [확인]을 눌러야 엔진이 진행한다(M-13).
            if (J.HasNumber(p, "boostId")) return J.Clone(p);
            string kind = J.Str(p, "kind");
            JsonObject pay = J.Obj(p, "pay");
            if (kind == "pay" && pay != null) { JsonObject o = J.Clone(pay); o["t"] = "pay"; return o; }
            JsonObject pr = J.Obj(p, "prompt");
            if (pr != null) { JsonObject o = J.Clone(pr); o["t"] = "prompt"; return o; }
            if (J.HasNumber(p, "id")) { JsonObject o = J.Clone(p); o["t"] = kind == "pay" ? "pay" : "prompt"; return o; }
            return null;
        }

        /// <summary>오버레이·파생 표시 상태를 다시 계산한다 (mobile refreshOverlay + deriveOverlay).</summary>
        public void RefreshOverlay()
        {
            lock (_sync) { RefreshOverlayLocked(); }
        }

        private void RefreshOverlayLocked()
        {
            Overlay = DeriveOverlay();
            // 6단계 — '대기' 로 접은 모달은 그 상태가 바뀌면(다른 kind·해소) 스스로 풀린다
            if (!string.IsNullOrEmpty(ModalMuteKind) && Overlay.Multi && Overlay.ModalRaw != ModalMuteKind)
            {
                ModalMuteKind = "";
                Overlay = DeriveOverlay();
            }
            if (Overlay.Multi && Overlay.HelpHelperTurn && ViewedSeat.HasValue)
            {
                // 대납 지원 차례 — 내 손패·보드 카드를 골라야 하므로 내 매트로 되돌린다
                ViewedSeat = null;
                Overlay = DeriveOverlay();
            }
            if (Overlay.Multi)
            {
                bool gameOver = Snapshot != null && J.Bool(Snapshot, "gameOver");
                if (Phase == PhasePlaying && gameOver) Phase = PhaseEnded;
                if (Phase == PhaseEnded && !gameOver) Phase = PhasePlaying;
                if (Overlay.BreakActive) { BreakBase = Overlay.BreakElapsedSec; BreakAt = MultiRules.NowMs(); }
                else { BreakBase = 0; BreakAt = MultiRules.NowMs(); }
                if (!Overlay.NetPeerOnline && Snapshot != null) { GraceBase = Overlay.NetGraceLeftSec; GraceAt = MultiRules.NowMs(); }
                if (!Overlay.ReplayError) NetModalDismissed = false;
                if (Phase == PhaseRoom || Phase == PhaseStarting) Phase = PhasePlaying;
            }
            else
            {
                NetModalDismissed = false;
            }
            RaiseChanged();
        }

        private MultiOverlay DeriveOverlay()
        {
            var o = new MultiOverlay();
            JsonObject m = Snapshot;
            JsonObject net = m != null ? J.Obj(m, "net") : null;
            if (net == null) { o.Multi = false; return o; }
            string netRole = J.Str(net, "role");
            if (netRole != "host" && netRole != "guest") { o.Multi = false; return o; }
            o.Multi = true;
            o.Role = netRole;
            JsonObject viewer = J.Obj(m, "viewer");
            int viewerIndex = (viewer != null && J.HasNumber(viewer, "index")) ? J.Int(viewer, "index") : (netRole == "host" ? 0 : 1);
            o.ViewerIndex = viewerIndex;
            o.OpponentSeat = 1 - viewerIndex;
            o.Net = J.Clone(net);
            o.Pending = J.Clone(J.Obj(m, "pending"));
            o.Help = J.Clone(J.Obj(m, "help"));
            o.Restart = J.Clone(J.Obj(m, "restartRequest"));
            o.BreakTimer = J.Clone(J.Obj(m, "breakTimer"));
            o.Kang = J.Clone(J.Obj(m, "kang"));
            o.Opponent = J.Clone(J.Obj(m, "opponent"));
            o.ActivePlayer = J.Int(m, "activePlayer");

            // 릴레이 좌석 상태(seats[])로 상대 오프라인을 즉시 안다
            if (Seats != null)
            {
                MultiSeatInfo opp = Seats.FirstOrDefault(s => s.Seat == 1 - viewerIndex);
                if (opp != null && opp.Occupied && !opp.Connected)
                {
                    long glLeft = GraceDeadline.HasValue ? Math.Max(0, (GraceDeadline.Value - MultiRules.NowMs()) / 1000) : 0;
                    o.Net["peerOnline"] = false;
                    o.Net["graceLeftSec"] = (int)glLeft;
                }
            }

            o.NetPeerOnline = J.Bool(o.Net, "peerOnline", true);
            o.NetGraceLeftSec = J.Int(o.Net, "graceLeftSec");
            o.NetReconnecting = J.Bool(o.Net, "reconnecting");
            JsonObject replay = J.Obj(o.Net, "replay");
            o.ReplayActive = replay != null && J.Bool(replay, "active");
            o.ReplayDone = replay != null ? J.Int(replay, "done") : 0;
            o.ReplayTotal = replay != null ? J.Int(replay, "total") : 0;
            o.ReplayError = replay != null && J.Bool(replay, "error");

            o.ActionPending = ActionPending;
            // 6단계 — 캠페인 진행(복구 문구·재시작 문구)
            o.Campaign = IsCampaignModeLocked();
            o.RestartLabel = MultiSetupRules.RestartLabel(o.Campaign);
            int vs = (ViewedSeat.HasValue && ViewedSeat.Value != viewerIndex) ? ViewedSeat.Value : viewerIndex;
            o.ViewedSeat = vs;
            o.ViewingOpp = vs != viewerIndex;

            // 대납 (help)
            if (o.Help != null)
            {
                o.HelpPresent = true;
                o.HelpPhase = J.Str(o.Help, "phase", "idle"); if (o.HelpPhase == "") o.HelpPhase = "idle";
                o.HelpRequester = J.Int(o.Help, "requester", -1);
                o.HelpHelper = J.Int(o.Help, "helper", -1);
                o.HelpTitle = J.Str(o.Help, "title");
                o.HelpNeed = J.Int(o.Help, "need");
                o.HelpPaid = J.Int(o.Help, "paid");
                o.HelpSeq = J.Int(o.Help, "seq");
                o.HelpResult = J.Str(o.Help, "result");
                o.HelpPicked = J.IntList(J.Arr(o.Help, "picked"));
                JsonArray opts = J.Arr(o.Help, "options");
                if (opts != null)
                {
                    for (int i = 0; i < opts.Count; i++)
                    {
                        JsonObject op = opts[i] as JsonObject;
                        if (op == null) continue;
                        o.HelpOptions.Add(new MultiHelpOption
                        {
                            I = J.Int(op, "i", i), Uid = J.Str(op, "uid"), Code = J.Str(op, "code"), Name = J.Str(op, "name"),
                            Type = J.Str(op, "type"), Value = J.Int(op, "value"), Source = J.Str(op, "source"),
                        });
                    }
                }
            }

            // 6단계 — 대납 help 계약 정규화
            o.HelpPhaseRaw = o.Help != null && J.Str(o.Help, "phase") != "" ? J.Str(o.Help, "phase") : "idle";
            o.HelpStage = MultiSetupRules.HelpStageOf(o.HelpPhaseRaw);
            o.HelpAvailable = !(o.Help != null && J.HasBool(o.Help, "available") && !J.Bool(o.Help, "available", true));
            o.HelpResultNorm = MultiSetupRules.NormalizeHelpResult(o.Help != null ? J.Str(o.Help, "result") : "");
            o.HelpResolved = o.HelpStage == "resolved";

            // pending
            if (o.Pending != null)
            {
                o.PendingKind = J.Str(o.Pending, "kind", "none"); if (o.PendingKind == "") o.PendingKind = "none";
                o.PendingOwner = J.Int(o.Pending, "owner", -1);
                o.PendingId = J.Int(o.Pending, "id", -1);
                o.PendingTitle = J.Str(o.Pending, "title");
            }

            // breakTimer
            if (o.BreakTimer != null)
            {
                o.BreakActive = J.Bool(o.BreakTimer, "active");
                o.BreakBySeat = J.Int(o.BreakTimer, "by", -1);
                o.BreakBy = o.BreakBySeat.ToString();
                o.BreakElapsedSec = J.Int(o.BreakTimer, "elapsedSec");
            }

            // restartRequest
            if (o.Restart != null)
            {
                o.RestartState = J.Str(o.Restart, "state", "none"); if (o.RestartState == "") o.RestartState = "none";
                o.RestartFrom = J.Int(o.Restart, "from", -1);
                o.RestartSeq = J.Int(o.Restart, "seq");
            }

            // 모달 우선순위: 재시작 요청 > 재접속 중 > 리플레이 복구 > 복구 실패 > 상대 오프라인(유예/나감)
            MultiModal modal = null;
            if (o.RestartState == "asked")
                modal = o.RestartFrom == viewerIndex ? new MultiModal { Kind = "restartMine" } : new MultiModal { Kind = "restartAsked" };
            else if (Reconnecting || o.NetReconnecting)
                modal = new MultiModal { Kind = "reconnecting" };
            else if (o.ReplayActive)
                modal = new MultiModal { Kind = "replay", Done = o.ReplayDone, Total = o.ReplayTotal };
            else if (o.ReplayError)
                modal = new MultiModal { Kind = "replayFail" };
            else if (!o.NetPeerOnline)
                modal = o.NetGraceLeftSec > 0
                    ? new MultiModal { Kind = "peerOfflineGrace", GraceLeftSec = o.NetGraceLeftSec }
                    : new MultiModal { Kind = "peerGone" };
            o.ModalRaw = modal != null ? modal.Kind : "";
            // 6단계 — '대기' 로 접은 모달: 같은 상태(같은 kind)가 이어지는 동안만 숨긴다
            o.ModalMuted = "";
            if (modal != null && !string.IsNullOrEmpty(ModalMuteKind) && modal.Kind == ModalMuteKind)
            {
                o.ModalMuted = ModalMuteKind;
                modal = null;
            }
            o.Modal = modal;

            // 상단 대기 배지 (비차단)
            string badge = "";
            if (o.HelpPhase == "helperTurn" && o.HelpRequester == viewerIndex) badge = "지원 대기";
            else if (o.Pending != null && o.PendingKind != "" && o.PendingKind != "none" && o.PendingOwner != viewerIndex) badge = "상대 확인";
            else if (!o.NetPeerOnline) badge = "연결 끊김";
            o.BreakActive = o.BreakTimer != null && J.Bool(o.BreakTimer, "active");
            if (o.BreakActive) badge = "";
            o.NetBadge = badge;

            o.HelpHelperTurn = o.HelpPhase == "helperTurn" && o.HelpHelper == viewerIndex;
            // 2026-12-28 — 스냅샷 help.options 가 비어 있어도 지원자에게 온 엔진 pay 프롬프트(source:"help" 옵션)의
            //  uid/value 로 손패·보드 카드를 직접 클릭해 고를 수 있게 폴백 후보로 채운다(모바일 helpPromptOptions).
            if (o.HelpHelperTurn && (o.HelpOptions == null || o.HelpOptions.Count == 0) && PendingPrompt != null && J.Str(PendingPrompt, "t") == "pay")
            {
                JsonArray popts = J.Arr(PendingPrompt, "options");
                if (popts != null)
                {
                    bool hasHelp = false;
                    for (int i = 0; i < popts.Count; i++)
                    {
                        JsonObject po = popts[i] as JsonObject;
                        if (po != null && J.Str(po, "source") == "help") { hasHelp = true; break; }
                    }
                    if (hasHelp)
                    {
                        for (int i = 0; i < popts.Count; i++)
                        {
                            JsonObject po = popts[i] as JsonObject;
                            if (po == null) continue;
                            o.HelpOptions.Add(new MultiHelpOption
                            {
                                I = J.Int(po, "i", i), Uid = J.Str(po, "uid"), Code = J.Str(po, "code"), Name = J.Str(po, "name"),
                                Type = J.Str(po, "type"), Value = J.Int(po, "value"), Source = J.Str(po, "source"),
                            });
                        }
                    }
                }
            }
            o.HelpLocked = (o.HelpPhase == "requested" || o.HelpPhase == "helperTurn") && o.HelpRequester == viewerIndex;
            bool helpAvailable = o.Help != null && !(J.HasBool(o.Help, "available") && !J.Bool(o.Help, "available", true));
            o.HelpCanRequest = o.Help != null && (o.HelpPhase == "" || o.HelpPhase == "idle") && helpAvailable
                && !(o.Opponent != null && J.Bool(o.Opponent, "defeated"));
            o.HelpPresent = o.Help != null;

            // 캉 시간대 (M-10)
            o.KangSplit = o.Kang != null && J.Bool(o.Kang, "split");
            o.CrossBlocked = o.KangSplit && J.Bool(o.Kang, "crossBlocked") && o.ViewedSeat == o.OpponentSeat;
            if (o.CrossBlocked && !o.BreakActive) o.NetBadge = "교차 차단";
            // 게스트 행동 전송 중/확인 대기 배지 (action_ack · state · error 수신 시 해제)
            if (o.ActionPending != null && !o.BreakActive) o.NetBadge = o.ActionPending.State == "sending" ? "전송 중" : "확인 대기";
            // 6단계 — '대기' 로 접은 재접속 중엔 상단 배지로 상태를 남긴다
            if (o.ModalMuted == "reconnecting" && !o.BreakActive && string.IsNullOrEmpty(o.NetBadge)) o.NetBadge = "복구 중";
            o.CanViewOpp = o.Opponent != null && !(viewer != null && J.Bool(viewer, "spectating"));
            o.OverMulti = J.Bool(m, "gameOver");
            o.RestartMine = o.RestartState == "asked" && o.RestartFrom == viewerIndex;
            return o;
        }

        /// <summary>지금 화면에 띄울 모달 — 오버레이 모달 우선, 없으면 세션 모달(버전 불일치·재접속·대체됨 등).</summary>
        public MultiModal CurrentModal()
        {
            lock (_sync)
            {
                if (NetModalDismissed) return null;
                if (Overlay != null && Overlay.Modal != null) return Overlay.Modal;
                // 6단계 — '대기' 로 접은 세션 모달(reconnecting 포함)은 같은 kind 가 이어지는 동안 숨긴다
                if (StateModal != null && !string.IsNullOrEmpty(ModalMuteKind) && StateModal.Kind == ModalMuteKind) return null;
                if (StateModal != null && Overlay != null && !string.IsNullOrEmpty(Overlay.ModalMuted) && Overlay.ModalMuted == StateModal.Kind) return null;
                return StateModal;
            }
        }

        public int BreakSeconds()
        {
            lock (_sync) { return (int)(BreakBase + Math.Max(0, (MultiRules.NowMs() - BreakAt) / 1000)); }
        }

        public int GraceRemaining()
        {
            lock (_sync) { return (int)Math.Max(0, GraceBase - (MultiRules.NowMs() - GraceAt) / 1000); }
        }

        // ────────────────────────────────────────── 게스트 행동 전송

        private void SetActionPending(JsonObject ap, string state)
        {
            ActionPending = new MultiActionPending
            {
                ActionId = J.Str(ap, "actionId"), Kind = J.Str(ap, "kind"), Cmd = J.Str(ap, "cmd"),
                Id = J.Int(ap, "id", -1), StateVersion = J.Int(ap, "stateVersion"), State = state, At = MultiRules.NowMs(),
            };
            RefreshOverlayLocked();
        }

        private void ClearActionPending(string actionId)
        {
            if (ActionPending == null) return;
            if (!string.IsNullOrEmpty(actionId) && ActionPending.ActionId != actionId) return;
            ActionPending = null;
            RefreshOverlayLocked();
        }

        /// <summary>게스트 행동 하나를 릴레이 action{actionId, stateVersion, baseVersion, ...extra} 으로 보낸다.</summary>
        public JsonObject SendGuestAction(string kind, JsonObject extra = null)
        {
            lock (_sync)
            {
                int sv = CurrentStateVersion();
                var ap = new JsonObject { ["kind"] = kind, ["actionId"] = NextActionId(), ["stateVersion"] = sv, ["baseVersion"] = sv };
                if (extra != null)
                {
                    foreach (KeyValuePair<string, JsonNode> kv in extra)
                    {
                        if (kv.Key == "kind" || kv.Key == "actionId") continue;
                        ap[kv.Key] = kv.Value == null ? null : kv.Value.DeepClone();
                    }
                    ap["baseVersion"] = sv;
                }
                MultiSendResult r = SendFrame(MultiMsg.Action, ap);
                if (r == MultiSendResult.Queued) { SetActionPending(ap, "sending"); return ap; }
                if (r == MultiSendResult.Sent) { SetActionPending(ap, "waiting"); return ap; }
                Toast("연결 끊김");
                return null;
            }
        }

        private static void CopyIf(JsonObject dst, JsonObject src, string key)
        {
            if (src == null) return;
            if (J.Has(src, key)) dst[key] = src[key] == null ? null : src[key].DeepClone();
        }

        /// <summary>엔진 명령(cmd) → 게스트 릴레이 action (모바일 sendGuestCmd 와 동일).</summary>
        public JsonObject SendGuestCmd(string cmd, JsonObject args = null)
        {
            lock (_sync)
            {
                if (string.IsNullOrEmpty(cmd)) return null;
                args = args ?? new JsonObject();
                if (cmd == "restart") { RequestRestartLocked(); return null; }
                if (cmd == "quit") { DoLeaveRoom(); RaiseChanged(); return null; }
                if (cmd == "boostAck" && PendingPrompt != null && J.HasNumber(PendingPrompt, "boostId"))
                    PendingPrompt = null;   // 확인 창은 클릭으로 닫힌다(스냅샷 pendingId 와 무관)
                if (LocalHostActive)
                {
                    // W-1 — PC 호스트 본인 명령은 릴레이 action 이 아니라 로컬 엔진 명령으로 간다.
                    var local = new JsonObject { ["cmd"] = cmd };
                    foreach (KeyValuePair<string, JsonNode> kv in args)
                    {
                        if (kv.Key == "cmd") continue;
                        local[kv.Key] = kv.Value == null ? null : kv.Value.DeepClone();
                    }
                    if (OnLocalHostCommand != null) { try { OnLocalHostCommand(local); } catch { } }
                    RefreshOverlayLocked();
                    return local;
                }
                if (cmd == "answer" || cmd == "choose")
                {
                    var e = new JsonObject(); CopyIf(e, args, "id"); CopyIf(e, args, "index");
                    return SendGuestAction("answer", e);
                }
                if (cmd == "answerMulti")
                {
                    var e = new JsonObject(); CopyIf(e, args, "id"); CopyIf(e, args, "indexes");
                    return SendGuestAction("answer", e);
                }
                if (cmd == "pay")
                {
                    var e = new JsonObject(); CopyIf(e, args, "id"); CopyIf(e, args, "indexes");
                    return SendGuestAction("pay", e);
                }
                if (cmd == "payAuto")
                {
                    var e = new JsonObject(); CopyIf(e, args, "id"); e["auto"] = true;
                    return SendGuestAction("pay", e);
                }
                if (cmd == "cancel")
                {
                    var e = new JsonObject(); CopyIf(e, args, "id");
                    return SendGuestAction("cancel", e);
                }
                if (cmd == "boostAck")
                {
                    var e = new JsonObject(); CopyIf(e, args, "id");
                    return SendGuestAction("ack", e);
                }
                if (cmd == "mulligan")
                {
                    var e = new JsonObject { ["cmd"] = "mulligan" };
                    if (J.Arr(args, "picks") != null) e["picks"] = J.Arr(args, "picks").DeepClone(); else e["picks"] = new JsonArray();
                    return SendGuestAction("action", e);
                }
                // 행동 명령 — play · playFromDiscard · activate · allyAttack · allyThwart · attack · attackTarget ·
                //            thwart · thwartTarget · recover · flip · heroAbility · alterAbility · endTurn · start …
                var o = new JsonObject { ["cmd"] = cmd };
                foreach (KeyValuePair<string, JsonNode> kv in args)
                {
                    if (kv.Key == "cmd") continue;
                    o[kv.Key] = kv.Value == null ? null : kv.Value.DeepClone();
                }
                return SendGuestAction("action", o);
            }
        }

        private void OnOutboxSentInternal(string type, JsonObject payload)
        {
            lock (_sync)
            {
                if (type == MultiMsg.Action && ActionPending != null && payload != null
                    && ActionPending.ActionId == J.Str(payload, "actionId") && ActionPending.State == "sending")
                {
                    ActionPending.State = "waiting";
                }
                RefreshOverlayLocked();
            }
        }

        // ────────────────────────────────────────── 대납 (M-7)

        public List<MultiHelpOption> HelpEntries()
        {
            var list = new List<MultiHelpOption>();
            if (Overlay != null && Overlay.HelpOptions != null) list.AddRange(Overlay.HelpOptions);
            return list;
        }

        public int HelpHave()
        {
            lock (_sync)
            {
                int have = 0;
                foreach (MultiHelpOption e in HelpEntries()) if (HelpSel.Contains(e.I)) have += e.Value;
                return have;
            }
        }

        public void ToggleHelpOpt(int key)
        {
            lock (_sync) { ToggleHelpOptLocked(key); }
        }

        private void ToggleHelpOptLocked(int key)
        {
            List<MultiHelpOption> entries = HelpEntries();
            MultiHelpOption hit = entries.FirstOrDefault(e => e.I == key);
            if (hit == null || hit.Value <= 0) return;
            bool next = !HelpSel.Contains(hit.I);
            foreach (MultiHelpOption e in entries)
            {
                bool same = !string.IsNullOrEmpty(hit.Uid) ? (e.Uid == hit.Uid && e.Value > 0) : e.I == hit.I;
                if (!same) continue;
                if (next) HelpSel.Add(e.I); else HelpSel.Remove(e.I);
            }
            RefreshOverlayLocked();
        }

        public void ToggleHelpByUid(string uid)
        {
            lock (_sync)
            {
                if (string.IsNullOrEmpty(uid)) return;
                MultiHelpOption hit = HelpEntries().FirstOrDefault(e => e.Uid == uid);
                if (hit == null) return;
                ToggleHelpOptLocked(hit.I);
            }
        }

        public void RequestHelp()
        {
            lock (_sync)
            {
                if (Snapshot == null) return;
                int viewer = ViewerIndexLocked();
                JsonObject h = J.Obj(Snapshot, "help");
                int seq = (h != null ? J.Int(h, "seq") : 0) + 1;
                var payload = new JsonObject
                {
                    ["phase"] = "requested", ["requester"] = viewer, ["helper"] = 1 - viewer,
                    ["need"] = h != null ? J.Int(h, "need") : 0, ["title"] = h != null ? J.Str(h, "title") : "", ["seq"] = seq,
                };
                int pendingId = J.Int(Snapshot, "pendingId", -1);
                if (pendingId > 0) payload["id"] = pendingId;
                if (LocalHostActive)
                {
                    if (OnLocalHostFrame != null) { try { OnLocalHostFrame(MultiMsg.Help, payload); } catch { } }
                }
                else SendFrame(MultiMsg.Help, payload);
                if (h != null)
                {
                    h["phase"] = "requested"; h["requester"] = viewer; h["helper"] = 1 - viewer; h["seq"] = seq;
                }
                RefreshOverlayLocked();
            }
        }

        /// <summary>[지원]/[반환] — help.result 통일(return | some | all).</summary>
        public void SendHelpResult(bool forceReturn = false)
        {
            lock (_sync)
            {
                MultiOverlay ov = Overlay ?? new MultiOverlay();
                List<MultiHelpOption> entries = HelpEntries();
                var picked = new List<int>();
                foreach (MultiHelpOption e in entries) if (HelpSel.Contains(e.I)) picked.Add(e.I);
                string result;
                if (forceReturn || picked.Count == 0) { result = "return"; picked.Clear(); }
                else if (picked.Count >= entries.Count) result = "all";
                else result = "some";
                var pickedArr = new JsonArray();
                foreach (int p in picked) pickedArr.Add(p);
                var payload = new JsonObject
                {
                    ["phase"] = "returned", ["requester"] = ov.HelpRequester, ["helper"] = ov.HelpHelper,
                    ["result"] = result, ["picked"] = pickedArr, ["need"] = ov.HelpNeed, ["title"] = ov.HelpTitle ?? "",
                };
                if (LocalHostActive)
                {
                    if (OnLocalHostFrame != null) { try { OnLocalHostFrame(MultiMsg.Help, payload); } catch { } }
                }
                else SendFrame(MultiMsg.Help, payload);
                JsonObject h = Snapshot != null ? J.Obj(Snapshot, "help") : null;
                if (h != null) { h["phase"] = "returned"; h["result"] = result; }
                HelpSel.Clear();
                RefreshOverlayLocked();
            }
        }

        private void ApplyHelpFrame(JsonObject p)
        {
            if (Snapshot == null) return;
            int viewer = ViewerIndexLocked();
            JsonObject h = J.Obj(Snapshot, "help");
            if (h == null) { h = new JsonObject(); Snapshot["help"] = h; }
            if (!J.Has(h, "phase")) h["phase"] = "idle";
            if (!J.Has(h, "requester")) h["requester"] = -1;
            if (!J.Has(h, "helper")) h["helper"] = -1;
            if (!J.Has(h, "title")) h["title"] = "";
            if (!J.Has(h, "need")) h["need"] = 0;
            if (!J.Has(h, "paid")) h["paid"] = 0;
            if (!J.Has(h, "seq")) h["seq"] = 0;
            string phase = J.Str(p, "phase");
            int requester = J.Int(h, "requester", -1), helper = J.Int(h, "helper", -1);
            if (J.HasBool(p, "available")) h["available"] = J.Bool(p, "available", true);
            if (phase == "returned" || phase == "resolved")
            {
                h["phase"] = phase == "resolved" ? "settled" : "returned";
                string result = MultiSetupRules.NormalizeHelpResult(J.Str(p, "result"));
                if (result == "") result = "return";
                h["result"] = result;
                if (J.Arr(p, "picked") != null) { h["picked"] = J.Arr(p, "picked").DeepClone(); h["paid"] = J.Arr(p, "picked").Count; }
                if (result == "all") h["paid"] = J.Int(h, "need");
                if (requester == viewer) Toast(result == "all" ? "전부 지원" : (result == "some" ? "일부 지원" : "반환"));
                else if (helper == viewer) Toast(result == "all" ? "전부 지원됨" : (result == "some" ? "일부 지원됨" : "반환됨"));
            }
            else if (phase == "requested")
            {
                int rq = J.Int(p, "requester", -1), hp = J.Int(p, "helper", -1);
                h["phase"] = "requested"; h["requester"] = rq; h["helper"] = hp;
                h["need"] = J.Int(p, "need"); string t = J.Str(p, "title"); if (t != "") h["title"] = t;
                h["seq"] = J.Int(h, "seq") + 1;
                if (hp == viewer) Toast("지원 요청");
            }
            else if (phase == "helperTurn")
            {
                int rq = J.Int(p, "requester", -1), hp = J.Int(p, "helper", -1);
                h["phase"] = "helperTurn"; h["requester"] = rq; h["helper"] = hp;
                if (J.HasNumber(p, "need")) h["need"] = J.Int(p, "need");
                if (J.Arr(p, "options") != null) h["options"] = J.Arr(p, "options").DeepClone();
                string t = J.Str(p, "title"); if (t != "") h["title"] = t;
                h["seq"] = J.Int(h, "seq") + 1;
                if (hp == viewer) Toast("지원 요청");
            }
            else if (phase == "settled") { h["phase"] = "settled"; }
            else if (phase == "cancelled") { h["phase"] = "cancelled"; }
            RefreshOverlayLocked();
        }

        // ────────────────────────────────────────── 쉬는 시간 (M-21) · 재시작 (M-14)

        public void SendBreakTimer(string action, int elapsedSec)
        {
            lock (_sync)
            {
                int viewer = (Overlay != null && Overlay.Multi) ? Overlay.ViewerIndex : (Seat >= 0 ? Seat : 0);
                SendFrame(MultiMsg.BreakTimer, new JsonObject { ["action"] = action, ["by"] = viewer, ["elapsedSec"] = Math.Max(0, elapsedSec) });
            }
        }

        private void ApplyBreakTimerFrame(JsonObject p)
        {
            if (Snapshot == null) return;
            JsonObject bt = J.Obj(Snapshot, "breakTimer");
            if (bt == null) { bt = new JsonObject(); Snapshot["breakTimer"] = bt; }
            if (!J.Has(bt, "active")) bt["active"] = false;
            if (!J.Has(bt, "by")) bt["by"] = -1;
            if (!J.Has(bt, "elapsedSec")) bt["elapsedSec"] = 0;
            if (!J.Has(bt, "healPerMinute")) bt["healPerMinute"] = 1;
            if (J.Str(p, "action") == "stop") { bt["active"] = false; bt["elapsedSec"] = J.Int(p, "elapsedSec"); }
            else { bt["active"] = true; bt["by"] = J.Int(p, "by"); bt["elapsedSec"] = J.Int(p, "elapsedSec"); }
            RefreshOverlayLocked();
        }

        private void ApplyRestartFrame(JsonObject p)
        {
            if (Snapshot == null) return;
            int viewer = ViewerIndexLocked();
            JsonObject rr = J.Obj(Snapshot, "restartRequest");
            if (rr == null) { rr = new JsonObject(); Snapshot["restartRequest"] = rr; }
            if (!J.Has(rr, "state")) rr["state"] = "none";
            if (!J.Has(rr, "from")) rr["from"] = -1;
            if (!J.Has(rr, "seq")) rr["seq"] = 0;
            int from = J.Int(rr, "from", -1);
            string d = J.Str(p, "decision");
            if (d == "request")
            {
                rr["state"] = "asked";
                rr["from"] = J.HasNumber(p, "by") ? J.Int(p, "by") : 1 - viewer;
                rr["seq"] = J.Int(rr, "seq") + 1;
                string rid = J.Str(p, "requestId"); if (rid != "") rr["requestId"] = rid;
            }
            else if (d == "accept") rr["state"] = "accepted";
            else if (d == "decline") { rr["state"] = "declined"; Toast(from == viewer ? "재시작 거절" : "유지"); }
            else if (d == "cancel" || d == "ack") { rr["state"] = "none"; rr["from"] = -1; }
            RefreshOverlayLocked();
        }

        /// <summary>재시작 결정 전송 — PC 호스트면 로컬 엔진이 동의 처리 주체라 그쪽으로 간다.</summary>
        private void SendRestartDecision(JsonObject payload)
        {
            if (LocalHostActive)
            {
                if (OnLocalHostFrame != null) { try { OnLocalHostFrame(MultiMsg.Restart, payload); } catch { } }
            }
            else SendFrame(MultiMsg.Restart, payload);
        }

        public void RequestRestart()
        {
            lock (_sync) { RequestRestartLocked(); }
        }

        private void RequestRestartLocked()
        {
            if (Snapshot == null) return;
            int viewer = ViewerIndexLocked();
            SendRestartDecision(new JsonObject { ["requestId"] = "r-" + MultiRules.NowMs(), ["decision"] = "request" });
            JsonObject rr = J.Obj(Snapshot, "restartRequest");
            if (rr == null) { rr = new JsonObject(); Snapshot["restartRequest"] = rr; }
            rr["state"] = "asked"; rr["from"] = viewer; rr["seq"] = J.Int(rr, "seq") + 1;
            RefreshOverlayLocked();
        }

        public void CancelRestart()
        {
            lock (_sync)
            {
                SendRestartDecision(new JsonObject { ["decision"] = "cancel" });
                if (Snapshot != null)
                {
                    JsonObject rr = J.Obj(Snapshot, "restartRequest");
                    if (rr == null) { rr = new JsonObject(); Snapshot["restartRequest"] = rr; }
                    rr["state"] = "none"; rr["from"] = 0; rr["seq"] = 0;
                }
                RefreshOverlayLocked();
            }
        }

        public void AcceptRestart()
        {
            lock (_sync)
            {
                SendRestartDecision(new JsonObject { ["decision"] = "accept" });
                if (Snapshot != null)
                {
                    JsonObject rr = J.Obj(Snapshot, "restartRequest");
                    if (rr != null) rr["state"] = "accepted";
                }
                RefreshOverlayLocked();
            }
        }

        public void DeclineRestart()
        {
            lock (_sync)
            {
                SendRestartDecision(new JsonObject { ["decision"] = "decline" });
                if (Snapshot != null)
                {
                    JsonObject rr = J.Obj(Snapshot, "restartRequest");
                    if (rr != null) rr["state"] = "declined";
                }
                Toast("유지");
                RefreshOverlayLocked();
            }
        }

        /// <summary>상대 매트 전환(◀/▶) — 읽기 전용. 어떤 action 도 보내지 않는다.</summary>
        public bool SwitchMat(int dir)
        {
            lock (_sync)
            {
                if (Overlay == null || !Overlay.Multi || !CanViewOppMat()) return false;
                int viewer = ViewerIndexLocked();
                int cur = (ViewedSeat.HasValue && ViewedSeat.Value != viewer) ? ViewedSeat.Value : viewer;
                int next = (((cur + dir) % 2) + 2) % 2;
                ViewedSeat = (next == viewer) ? (int?)null : next;
                RefreshOverlayLocked();
                return true;
            }
        }

        public bool CanViewOppMat()
        {
            return Snapshot != null && J.Obj(Snapshot, "opponent") != null
                && !(J.Obj(Snapshot, "viewer") != null && J.Bool(J.Obj(Snapshot, "viewer"), "spectating"));
        }

        public void ToggleViewMat()
        {
            lock (_sync)
            {
                if (Overlay == null || !Overlay.Multi) return;
                SwitchMat(ViewedSeat.HasValue ? -1 : 1);
            }
        }

        public void HandleNetAction(string n)
        {
            lock (_sync)
            {
                if (n == "close")
                {
                    if (StateModal != null) UiModalCloseLocked();
                    else { NetModalDismissed = true; RefreshOverlayLocked(); }
                    return;
                }
                if (n == "restartAccept") { AcceptRestartLocked(); return; }
                if (n == "restartDecline") { DeclineRestartLocked(); return; }
                if (n == "restartCancel") { CancelRestartLocked(); return; }
                if (n == "wait")
                {
                    // 6단계 — '대기': 지금 뜬 모달만 접고 재접속·유예는 계속 흐른다
                    string mk = Overlay != null && !string.IsNullOrEmpty(Overlay.ModalRaw) ? Overlay.ModalRaw
                        : (StateModal != null ? StateModal.Kind : "");
                    if (string.IsNullOrEmpty(mk))
                    {
                        MultiModal cm = null;
                        if (!NetModalDismissed) cm = (Overlay != null && Overlay.Modal != null) ? Overlay.Modal : StateModal;
                        mk = cm != null ? cm.Kind : "";
                    }
                    if (!string.IsNullOrEmpty(mk)) ModalMuteKind = mk;
                    RefreshOverlayLocked();
                    return;
                }
                if (n == "leave" || n == "cancelConnect") { DoLeaveRoom(); RaiseChanged(); return; }
            }
        }

        private void AcceptRestartLocked()
        {
            SendRestartDecision(new JsonObject { ["decision"] = "accept" });
            if (Snapshot != null) { JsonObject rr = J.Obj(Snapshot, "restartRequest"); if (rr != null) rr["state"] = "accepted"; }
            RefreshOverlayLocked();
        }

        private void DeclineRestartLocked()
        {
            SendRestartDecision(new JsonObject { ["decision"] = "decline" });
            if (Snapshot != null) { JsonObject rr = J.Obj(Snapshot, "restartRequest"); if (rr != null) rr["state"] = "declined"; }
            Toast("유지");
            RefreshOverlayLocked();
        }

        private void CancelRestartLocked()
        {
            SendRestartDecision(new JsonObject { ["decision"] = "cancel" });
            if (Snapshot != null)
            {
                JsonObject rr = J.Obj(Snapshot, "restartRequest");
                if (rr == null) { rr = new JsonObject(); Snapshot["restartRequest"] = rr; }
                rr["state"] = "none"; rr["from"] = 0; rr["seq"] = 0;
            }
            RefreshOverlayLocked();
        }

        private void UiModalCloseLocked()
        {
            StateModal = null;
            if (Phase == PhaseJoinError && JoinError == "버전 불일치") { Phase = PhaseJoinInput; JoinError = ""; }
            RefreshOverlayLocked();
        }

        private int ViewerIndexLocked()
        {
            if (Overlay != null && Overlay.Multi) return Overlay.ViewerIndex;
            if (Snapshot != null)
            {
                JsonObject viewer = J.Obj(Snapshot, "viewer");
                if (viewer != null && J.HasNumber(viewer, "index")) return J.Int(viewer, "index");
            }
            return Seat >= 0 ? Seat : (Role == "host" ? 0 : 1);
        }

        // ────────────────────────────────────────── 드라이버·테스트용 요약

        /// <summary>현재 상태 요약(테스트 드라이버 stdout · 진단용).</summary>
        public JsonObject Dump()
        {
            lock (_sync)
            {
                var o = new JsonObject
                {
                    ["phase"] = Phase, ["role"] = Role, ["roomId"] = RoomId, ["seat"] = Seat,
                    ["seatToken"] = SeatToken, ["version"] = Version, ["protocol"] = Protocol,
                    ["joinInput"] = JoinInput, ["joinError"] = JoinError, ["errorCode"] = ErrorCode,
                    ["setupVersion"] = SetupVersion, ["viewedSeat"] = ViewedSeat.HasValue ? (JsonNode)JsonValue.Create(ViewedSeat.Value) : null,
                    ["reconnecting"] = Reconnecting, ["lastToast"] = LastToast, ["toastSeq"] = ToastSeq,
                    ["netModalDismissed"] = NetModalDismissed, ["modalMuteKind"] = ModalMuteKind, ["campaign"] = IsCampaignModeLocked(), ["actionSeq"] = _actionSeq,
                    ["breakBase"] = BreakBase, ["breakSeconds"] = BreakSeconds(), ["graceRemaining"] = GraceRemaining(),
                    ["helpSelCount"] = HelpSel.Count, ["promptSeq"] = PromptSeq,
                };
                var seats = new JsonArray();
                if (Seats != null) foreach (MultiSeatInfo s in Seats) seats.Add(s.ToJson());
                o["seats"] = seats;
                o["graceDeadline"] = GraceDeadline.HasValue ? (JsonNode)JsonValue.Create(GraceDeadline.Value) : null;
                o["timers"] = Timers != null ? Timers.ToJson() : null;
                o["setup"] = Setup != null ? Setup.ToJson() : null;
                o["canStart"] = Setup != null && MultiSetupRules.CanStart(Setup, Catalog);
                MultiModal modal = null;
                if (!NetModalDismissed) modal = (Overlay != null && Overlay.Modal != null) ? Overlay.Modal : StateModal;
                if (modal != null && !string.IsNullOrEmpty(ModalMuteKind) && modal.Kind == ModalMuteKind) modal = null;
                o["modalKind"] = modal != null ? modal.Kind : "";
                o["modal"] = modal != null ? modal.ToJson() : null;
                o["stateModalKind"] = StateModal != null ? StateModal.Kind : "";
                o["actionPending"] = ActionPending != null ? ActionPending.ToJson() : null;
                o["pendingPrompt"] = PendingPrompt != null ? PendingPrompt.DeepClone() : null;
                o["breakPromptId"] = BreakPromptId.HasValue ? (JsonNode)JsonValue.Create(BreakPromptId.Value) : null;
                o["lastWelcome"] = LastWelcome != null
                    ? new JsonObject { ["reconnected"] = LastWelcome.Reconnected, ["seat"] = LastWelcome.Seat, ["seatsCount"] = LastWelcome.Seats != null ? LastWelcome.Seats.Count : 0 }
                    : null;
                if (Overlay != null)
                {
                    o["overlay"] = new JsonObject
                    {
                        ["multi"] = Overlay.Multi, ["role"] = Overlay.Role, ["viewerIndex"] = Overlay.ViewerIndex,
                        ["opponentSeat"] = Overlay.OpponentSeat, ["viewedSeat"] = Overlay.ViewedSeat, ["viewingOpp"] = Overlay.ViewingOpp,
                        ["canViewOpp"] = Overlay.CanViewOpp, ["badge"] = Overlay.NetBadge, ["breakActive"] = Overlay.BreakActive,
                        ["helpPhase"] = Overlay.HelpPhase, ["helpRequester"] = Overlay.HelpRequester, ["helpHelper"] = Overlay.HelpHelper,
                        ["helpNeed"] = Overlay.HelpNeed, ["helpPaid"] = Overlay.HelpPaid, ["helpResult"] = Overlay.HelpResult,
                        ["helpOptions"] = Overlay.HelpOptions.Count, ["helpHelperTurn"] = Overlay.HelpHelperTurn,
                        ["helpLocked"] = Overlay.HelpLocked, ["helpCanRequest"] = Overlay.HelpCanRequest,
                        ["pendingKind"] = Overlay.PendingKind, ["pendingOwner"] = Overlay.PendingOwner, ["pendingId"] = Overlay.PendingId,
                        ["restartState"] = Overlay.RestartState, ["restartFrom"] = Overlay.RestartFrom,
                        ["netPeerOnline"] = Overlay.NetPeerOnline, ["netGraceLeftSec"] = Overlay.NetGraceLeftSec,
                        ["replayActive"] = Overlay.ReplayActive, ["replayDone"] = Overlay.ReplayDone, ["replayTotal"] = Overlay.ReplayTotal,
                        ["replayError"] = Overlay.ReplayError, ["overMulti"] = Overlay.OverMulti, ["restartMine"] = Overlay.RestartMine,
                        ["crossBlocked"] = Overlay.CrossBlocked, ["kangSplit"] = Overlay.KangSplit,
                        ["campaign"] = Overlay.Campaign, ["restartLabel"] = Overlay.RestartLabel,
                        ["modalRaw"] = Overlay.ModalRaw, ["modalMuted"] = Overlay.ModalMuted,
                        ["helpStage"] = Overlay.HelpStage, ["helpResultNorm"] = Overlay.HelpResultNorm,
                    };
                }
                else
                {
                    o["overlay"] = null;
                }
                // 스냅샷 요약 (GuestNet state JSON)
                if (Snapshot != null)
                {
                    JsonObject hero = J.Obj(Snapshot, "hero");
                    JsonObject opp = J.Obj(Snapshot, "opponent");
                    JsonObject oppHero = opp != null ? J.Obj(opp, "hero") : null;
                    JsonObject pending = J.Obj(Snapshot, "pending");
                    JsonArray hand = J.Arr(Snapshot, "hand");
                    o["snap"] = new JsonObject
                    {
                        ["stateVersion"] = J.Int(Snapshot, "stateVersion"),
                        ["round"] = J.Int(Snapshot, "round"),
                        ["phase"] = J.Str(Snapshot, "phase"),
                        ["gameOver"] = J.Bool(Snapshot, "gameOver"),
                        ["win"] = J.Bool(Snapshot, "win"),
                        ["mulligan"] = J.Bool(Snapshot, "mulligan"),
                        ["myTurn"] = J.Bool(Snapshot, "myTurn"),
                        ["activePlayer"] = J.Int(Snapshot, "activePlayer"),
                        ["myHeroCode"] = hero != null ? J.Str(hero, "code") : "",
                        ["myHeroHp"] = hero != null ? J.Int(hero, "hp") : 0,
                        ["myHeroMaxHp"] = hero != null ? J.Int(hero, "maxHp") : 0,
                        ["myHandCount"] = hand != null ? hand.Count : 0,
                        ["myDeckCount"] = J.Int(Snapshot, "deckCount"),
                        ["myDiscardCount"] = J.Int(Snapshot, "discardCount"),
                        ["opponentHeroCode"] = oppHero != null ? J.Str(oppHero, "code") : "",
                        ["opponentHp"] = opp != null ? J.Int(opp, "hp") : 0,
                        ["opponentMaxHp"] = opp != null ? J.Int(opp, "maxHp") : 0,
                        ["opponentHandCount"] = opp != null ? J.Int(opp, "handCount") : 0,
                        ["opponentHasHandArray"] = opp != null && J.Arr(opp, "hand") != null,
                        ["opponentAllies"] = opp != null && J.Arr(opp, "allies") != null ? J.Arr(opp, "allies").Count : 0,
                        ["opponentUpgrades"] = opp != null && J.Arr(opp, "upgrades") != null ? J.Arr(opp, "upgrades").Count : 0,
                        ["opponentSupports"] = opp != null && J.Arr(opp, "supports") != null ? J.Arr(opp, "supports").Count : 0,
                        ["villainCode"] = J.Obj(Snapshot, "villain") != null ? J.Str(J.Obj(Snapshot, "villain"), "code") : "",
                        ["mainThreat"] = J.Int(Snapshot, "mainThreat"),
                        ["mainMax"] = J.Int(Snapshot, "mainMax"),
                        ["pendingId"] = J.Int(Snapshot, "pendingId", -1),
                        ["pendingKind"] = pending != null ? J.Str(pending, "kind") : "",
                        ["pendingOwner"] = pending != null ? J.Int(pending, "owner", -1) : -1,
                        ["helpPhase"] = J.Obj(Snapshot, "help") != null ? J.Str(J.Obj(Snapshot, "help"), "phase") : "",
                        ["helpResult"] = J.Obj(Snapshot, "help") != null ? J.Str(J.Obj(Snapshot, "help"), "result") : "",
                        ["breakActive"] = J.Obj(Snapshot, "breakTimer") != null && J.Bool(J.Obj(Snapshot, "breakTimer"), "active"),
                        ["restartState"] = J.Obj(Snapshot, "restartRequest") != null ? J.Str(J.Obj(Snapshot, "restartRequest"), "state") : "",
                        ["net"] = J.Obj(Snapshot, "net") != null ? J.Obj(Snapshot, "net").DeepClone() : null,
                    };
                }
                else o["snap"] = null;
                return o;
            }
        }
    }
}
