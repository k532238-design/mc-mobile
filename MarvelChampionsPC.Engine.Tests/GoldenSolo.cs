using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>
    /// v2.0 Phase 0 — 1인용 골든 해시(회귀 안전망).
    ///
    /// 12개 (시나리오 × 영웅 × 시드) 조합을 **시드 고정 그리디 봇**으로 같은 방식으로 굴리고
    /// 최종 상태 + 로그 해시를 JSON(`build/golden_solo.json`)으로 남긴다.
    /// 구조 리팩터(PlayerState 분리) 전후로 이 파일을 대조하면 "1인 동작이 1비트도 안 바뀌었다"를 증명할 수 있다.
    ///
    /// 실행:
    ///   dotnet build/out/MarvelChampionsPC.Engine.Tests.dll --golden-solo [출력경로]
    ///   dotnet build/out/MarvelChampionsPC.Engine.Tests.dll --golden-solo --compare 기준파일 [출력경로]
    ///   python3 compare_golden_solo.py build/golden_solo.json
    ///
    /// 이 클래스는 테스트 개수(2,059)에 아무 것도 더하지 않는다 — Check() 를 쓰지 않는다.
    /// </summary>
    public static class GoldenSolo
    {
        public sealed class RunSpec
        {
            public string Scenario;
            public string Hero;
            public int Seed;
            public string Id { get { return Scenario + "/" + Hero + "/" + Seed.ToString(CultureInfo.InvariantCulture); } }
        }

        /// <summary>12개 시나리오 전부 — 시나리오마다 그 팩의 영웅을 하나씩 붙였다.</summary>
        public static readonly RunSpec[] Specs =
        {
            new RunSpec { Scenario = "rhino",           Hero = "spider-man",   Seed = 1001 },
            new RunSpec { Scenario = "klaw",            Hero = "captain-marvel", Seed = 1002 },
            new RunSpec { Scenario = "ultron",          Hero = "iron-man",     Seed = 1003 },
            new RunSpec { Scenario = "risky_business",  Hero = "captain-america", Seed = 1004 },
            new RunSpec { Scenario = "mutagen_formula", Hero = "ms-marvel",    Seed = 1005 },
            new RunSpec { Scenario = "wrecking_crew",   Hero = "thor",         Seed = 1006 },
            new RunSpec { Scenario = "crossbones",      Hero = "bwid",         Seed = 1007 },
            new RunSpec { Scenario = "absorbing_man",   Hero = "drs",          Seed = 1008 },
            new RunSpec { Scenario = "taskmaster",      Hero = "hlk",          Seed = 1009 },
            new RunSpec { Scenario = "zola",            Hero = "hawkeye",      Seed = 1010 },
            new RunSpec { Scenario = "red_skull",       Hero = "spider-woman", Seed = 1011 },
            new RunSpec { Scenario = "kang",            Hero = "ant-man",      Seed = 1012 },
        };

        private const int MaxRounds = 60;

        public static int Run(string[] args)
        {
            // args: --golden-solo [--compare 기준파일] [출력경로]
            string comparePath = null;
            string outPath = Path.Combine("build", "golden_solo.json");
            bool sawOut = false;
            for (int i = 1; i < args.Length; i++)
            {
                if (args[i] == "--compare" && i + 1 < args.Length) { comparePath = args[++i]; }
                else if (!sawOut) { outPath = args[i]; sawOut = true; }
            }

            var results = new List<RunResult>();
            int errors = 0;
            foreach (RunSpec spec in Specs)
            {
                RunResult r = PlayOne(spec);
                if (r.Error != null) errors++;
                results.Add(r);
                Console.WriteLine((r.Error == null ? "  · " : "  ✗ ") + r.Id +
                                  "  round=" + r.Round + "  ended=" + r.Ended +
                                  "  state=" + Short(r.StateHash) + "  log=" + Short(r.LogHash) +
                                  (r.Error != null ? "  ERROR: " + r.Error : ""));
            }

            var sb = new StringBuilder();
            sb.Append("{\n");
            sb.Append("  \"kind\": \"golden_solo\",\n");
            sb.Append("  \"version\": \"1.9.14\",\n");
            sb.Append("  \"player_count\": 1,\n");
            sb.Append("  \"max_rounds\": ").Append(MaxRounds).Append(",\n");
            sb.Append("  \"runs\": [\n");
            for (int i = 0; i < results.Count; i++)
            {
                RunResult r = results[i];
                sb.Append("    {");
                sb.Append("\"id\": ").Append(Q(r.Id));
                sb.Append(", \"scenario\": ").Append(Q(r.Scenario));
                sb.Append(", \"hero\": ").Append(Q(r.Hero));
                sb.Append(", \"seed\": ").Append(r.Seed.ToString(CultureInfo.InvariantCulture));
                sb.Append(", \"round\": ").Append(r.Round.ToString(CultureInfo.InvariantCulture));
                sb.Append(", \"ended\": ").Append(r.Ended ? "true" : "false");
                sb.Append(", \"won\": ").Append(r.Won ? "true" : "false");
                sb.Append(", \"threat\": ").Append(r.Threat.ToString(CultureInfo.InvariantCulture));
                sb.Append(", \"identity_damage\": ").Append(r.IdentityDamage.ToString(CultureInfo.InvariantCulture));
                sb.Append(", \"log_lines\": ").Append(r.LogLines.ToString(CultureInfo.InvariantCulture));
                sb.Append(", \"log_hash\": ").Append(Q(r.LogHash));
                sb.Append(", \"state_hash\": ").Append(Q(r.StateHash));
                sb.Append(", \"round_hashes\": [");
                for (int k = 0; k < r.RoundHashes.Count; k++)
                    sb.Append(k > 0 ? ", " : "").Append(Q(r.RoundHashes[k]));
                sb.Append("]");
                if (r.Error != null) sb.Append(", \"error\": ").Append(Q(r.Error));
                sb.Append("}").Append(i + 1 < results.Count ? ",\n" : "\n");
            }
            sb.Append("  ]\n}\n");

            string dir = Path.GetDirectoryName(Path.GetFullPath(outPath));
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
            File.WriteAllText(outPath, sb.ToString(), new UTF8Encoding(false));

            // 실행 로그를 파일로도 남긴다 — 해시가 갈라졌을 때 어느 문장에서 갈라졌는지 눈으로 보기 위해.
            string logDir = Path.Combine(dir ?? ".", "golden_solo_logs");
            Directory.CreateDirectory(logDir);
            foreach (RunResult r in results)
                File.WriteAllText(Path.Combine(logDir, r.Id.Replace('/', '_') + ".log"),
                                  r.LogText ?? "", new UTF8Encoding(false));
            Console.WriteLine("logs → " + logDir);
            Console.WriteLine();
            Console.WriteLine("golden_solo → " + outPath + "  (" + results.Count + " runs, " + errors + " errors)");

            if (comparePath != null) return Compare(comparePath, results);

            return errors == 0 ? 0 : 1;
        }

        private static int Compare(string path, List<RunResult> fresh)
        {
            string text = File.ReadAllText(path);
            var expected = new Dictionary<string, RunResult>();
            foreach (string line in text.Split('\n'))
            {
                string t = line.Trim();
                if (!t.StartsWith("{")) continue;
                var e = new RunResult();
                e.Id = Field(t, "id");
                e.StateHash = Field(t, "state_hash");
                e.LogHash = Field(t, "log_hash");
                e.RoundHashJoined = FieldArray(t, "round_hashes");
                if (e.Id != null && !expected.ContainsKey(e.Id)) expected[e.Id] = e;
            }

            int same = 0, diff = 0, missing = 0;
            Console.WriteLine();
            Console.WriteLine("── 골든 해시 대조: " + path);
            foreach (RunResult r in fresh)
            {
                RunResult e;
                if (!expected.TryGetValue(r.Id, out e)) { missing++; Console.WriteLine("  ? 기준 없음: " + r.Id); continue; }
                string freshRounds = string.Join(",", r.RoundHashes);
                bool ok = e.StateHash == r.StateHash && e.LogHash == r.LogHash && e.RoundHashJoined == freshRounds;
                if (ok) same++;
                else
                {
                    diff++;
                    Console.WriteLine("  ✗ 다름: " + r.Id);
                    if (e.StateHash != r.StateHash) Console.WriteLine("      state " + Short(e.StateHash) + " → " + Short(r.StateHash));
                    if (e.LogHash != r.LogHash) Console.WriteLine("      log   " + Short(e.LogHash) + " → " + Short(r.LogHash));
                    if (e.RoundHashJoined != freshRounds)
                    {
                        string[] a = (e.RoundHashJoined ?? "").Split(',');
                        string[] b = freshRounds.Split(',');
                        for (int k = 0; k < Math.Max(a.Length, b.Length); k++)
                        {
                            string x = k < a.Length ? a[k] : "-";
                            string y = k < b.Length ? b[k] : "-";
                            if (x != y) { Console.WriteLine("      round " + (k + 1) + "에서 갈라짐: " + Short(x) + " → " + Short(y)); break; }
                        }
                    }
                }
            }
            Console.WriteLine("── 일치 " + same + " / " + fresh.Count + "  (다름 " + diff + ", 기준 없음 " + missing + ")");
            return diff == 0 && missing == 0 ? 0 : 1;
        }

        public sealed class RunResult
        {
            public string Scenario, Hero, Id, StateHash, LogHash, Error, RoundHashJoined;
            public int Seed, Round, Threat, IdentityDamage, LogLines;
            public bool Ended, Won;
            public string LogText;
            public readonly List<string> RoundHashes = new List<string>();
        }

        private static RunResult PlayOne(RunSpec spec)
        {
            var r = new RunResult { Scenario = spec.Scenario, Hero = spec.Hero, Seed = spec.Seed, Id = spec.Id };
            var ui = new StubUi();
            try
            {
                var g = new Game(ui, spec.Seed);
                g.NewGame(new GameSetup(spec.Scenario, Difficulty.Normal, null, spec.Hero));
                ui.Chooser = p =>
                {
                    if (p.Title == "방어 선택")
                    {
                        int dmg = g.VillainAtk + 2;
                        if (dmg >= 3 && g.Form == Form.Hero && g.Identity != null)
                            for (int k = 0; k < p.Options.Count; k++)
                                if (p.Options[k].Enabled && (p.Options[k].Tag as string) == "hero") return k;
                        if (dmg >= 2)
                            for (int k = 0; k < p.Options.Count; k++)
                                if (p.Options[k].Enabled && p.Options[k].Label.StartsWith("동료가 방어")) return k;
                        return 0;
                    }
                    if (p.Title == "난입 기회") return p.Options.Count - 1;
                    for (int i = 0; i < p.Options.Count; i++) if (p.Options[i].Enabled) return i;
                    return p.Options.Count > 0 ? 0 : -1;
                };

                int guard = 0;
                int lastRound = -1;
                while (!g.GameEnded && guard++ < MaxRounds)
                {
                    if (g.Phase != Phase.Player) break;
                    if (g.Round != lastRound)
                    {
                        lastRound = g.Round;
                        r.RoundHashes.Add(Hash(Canonical(g)));
                    }

                    // 형태 — 히어로로 싸우고, 위험하면 일상으로 돌아가 회복한다.
                    if (g.Form == Form.AlterEgo && !g.FormChangedThisRound && g.Identity.Damage <= 3) g.FlipForm();
                    if (g.Form == Form.Hero && !g.FormChangedThisRound && g.Identity.Damage >= 7) g.FlipForm();
                    if (g.Form == Form.AlterEgo && !g.Identity.Exhausted && g.Identity.Damage > 0) g.Recover();

                    foreach (Card c in g.Hand.ToList())
                    {
                        if (g.GameEnded || g.Phase != Phase.Player) break;
                        if (c.Def.Kind == CardType.Resource) continue;
                        if (!g.Hand.Contains(c)) continue;
                        g.PlayCard(c);
                    }
                    foreach (Card a in g.Play.Where(x => x.Def.Kind == CardType.Ally && !x.Exhausted).ToList())
                    {
                        if (g.GameEnded || g.Phase != Phase.Player) break;
                        if (g.Threat >= 4) g.AllyThwart(a); else g.AllyAttack(a);
                    }
                    if (!g.GameEnded && g.Phase == Phase.Player && !g.Identity.Exhausted)
                    {
                        if (g.Form == Form.Hero)
                        {
                            // 빌런 공격이 세면 다음 빌런 단계의 방어를 위해 히어로를 남겨 둔다.
                            bool keepGuard = g.Villain != null && g.VillainAtk >= 4 && g.Identity.Damage >= 3;
                            if (g.Threat >= 6) g.HeroBasicThwart();
                            else if (!keepGuard) g.HeroBasicAttack();
                        }
                        else g.Recover();
                    }
                    if (!g.GameEnded && g.Phase == Phase.Player) g.EndPlayerPhase();
                }

                r.Round = g.Round;
                r.Ended = g.GameEnded;
                r.Won = g.PlayerWon;
                r.Threat = g.Threat;
                r.IdentityDamage = g.Identity != null ? g.Identity.Damage : -1;
                r.LogLines = g.Log.Count;
                r.StateHash = Hash(Canonical(g));
                r.RoundHashes.Add(r.StateHash);
                r.LogText = string.Join("\n", g.Log);
                r.LogHash = Hash(r.LogText);
            }
            catch (Exception ex)
            {
                r.Error = ex.GetType().Name + ": " + ex.Message;
                r.StateHash = "error";
                r.LogHash = "error";
                r.Round = -1;
                r.IdentityDamage = -1;
            }
            return r;
        }

        /// <summary>최종 상태를 정규 문자열로 — 목록 순서까지 포함해 아주 민감하게 만든다.</summary>
        internal static string Canonical(Game g)
        {
            var sb = new StringBuilder();
            sb.Append("scenario=").Append(g.Setup != null ? g.Setup.ScenarioKey : "?").Append('\n');
            sb.Append("hero=").Append(g.Setup != null ? g.Setup.HeroKey : "?").Append('\n');
            sb.Append("round=").Append(g.Round).Append(" phase=").Append(g.Phase).Append('\n');
            sb.Append("ended=").Append(g.GameEnded).Append(" won=").Append(g.PlayerWon)
              .Append(" reason=").Append(g.EndReason ?? "").Append('\n');
            sb.Append("threat=").Append(g.Threat).Append(" mainStage=").Append(g.MainStageIndex)
              .Append(" mainAccel=").Append(g.MainAccel).Append(" villainStage=").Append(g.VillainStage).Append('\n');
            sb.Append("identity=").Append(g.Identity != null ? g.Identity.Def.Code : "-")
              .Append(" dmg=").Append(g.Identity != null ? g.Identity.Damage : -1)
              .Append(" hp=").Append(g.Identity != null ? g.Identity.MaxHp : -1)
              .Append(" exhausted=").Append(g.Identity != null && g.Identity.Exhausted)
              .Append(" form=").Append(g.Form).Append(" size=").Append(g.Size)
              .Append(" atk=").Append(g.Identity != null ? g.HeroAtk : -1)
              .Append(" thw=").Append(g.Identity != null ? g.HeroThw : -1)
              .Append(" def=").Append(g.Identity != null ? g.HeroDef_ : -1)
              .Append(" handSize=").Append(g.Identity != null ? g.MaxHandSize : -1).Append('\n');
            sb.Append("villain=").Append(g.Villain != null ? g.Villain.Def.Code : "-")
              .Append(" dmg=").Append(g.Villain != null ? g.Villain.Damage : -1)
              .Append(" hp=").Append(g.Villain != null ? g.Villain.MaxHp : -1).Append('\n');
            sb.Append("deck=").Append(Join(g.Deck)).Append('\n');
            sb.Append("hand=").Append(Join(g.Hand)).Append('\n');
            sb.Append("discard=").Append(Join(g.Discard)).Append('\n');
            sb.Append("play=").Append(JoinState(g.Play)).Append('\n');
            sb.Append("encounter=").Append(Join(g.EncounterDeck)).Append('\n');
            sb.Append("encounterDiscard=").Append(Join(g.EncounterDiscard)).Append('\n');
            sb.Append("sideSchemes=").Append(JoinState(g.SideSchemes)).Append('\n');
            sb.Append("minions=").Append(JoinState(g.Minions)).Append('\n');
            sb.Append("setAside=").Append(Join(g.SetAside)).Append('\n');
            sb.Append("flags=")
              .Append(g.FormChangedThisRound).Append(',')
              .Append(g.ScientistUsed).Append(',')
              .Append(g.HeroAbilityUsed).Append(',')
              .Append(g.FuturistUsed).Append(',')
              .Append(g.ObjectUsed).Append(',')
              .Append(g.AerialTemp).Append(',')
              .Append(g.LeadFromTheFront).Append(',')
              .Append(g.HelicarrierBonus).Append(',')
              .Append(g.AllyDiscountUsed).Append(',')
              .Append(g.AvengerAllyDiscount).Append(',')
              .Append(g.AvengersAssembleUsed).Append(',')
              .Append(g.Wave1BPhaseUsed).Append(',')
              .Append(g.DesperateDefenseUsed).Append(',')
              .Append(g.OdinsonUsed).Append(',')
              .Append(g.BannerResearchUsed).Append(',')
              .Append(g.MissionPrepUsed).Append(',')
              .Append(g.V192PhaseUsed).Append(',')
              .Append(g.V192RoundUsed).Append(',')
              .Append(g.V192HandBonus).Append(',')
              .Append(g.V192RoundAtk).Append(',').Append(g.V192RoundThw).Append(',').Append(g.V192RoundDef).Append(',')
              .Append(g.V192TurnAtk).Append(',').Append(g.V192TurnThw).Append(',')
              .Append(g.V193LastStandUsed).Append(',')
              .Append(g.V193SpeedReadyUsed).Append(',')
              .Append(g.Wave2PhaseUsed).Append(',')
              .Append(g.EventDamageBonus).Append(',').Append(g.EventThreatBonus).Append(',')
              .Append(g.EventCostPenalty).Append(',')
              .Append(g.VillainTempAtkBonus).Append(',')
              .Append(g.V192NoDamageStun).Append('\n');
            sb.Append("goliath=").Append(g.GoliathBoosted != null ? g.GoliathBoosted.Def.Code : "-")
              .Append(" inv=").Append(g.InvocationDeck.Count).Append('/').Append(g.InvocationDiscard.Count).Append('\n');
            return sb.ToString();
        }

        private static string Join(List<Card> list)
        {
            return string.Join(",", list.Select(c => c.Def.Code));
        }

        private static string JoinState(List<Card> list)
        {
            return string.Join(",", list.Select(c => c.Def.Code + ":" + c.Damage + ":" + (c.Exhausted ? 1 : 0)));
        }

        public static string Hash(string text)
        {
            using (var sha = SHA256.Create())
            {
                byte[] h = sha.ComputeHash(Encoding.UTF8.GetBytes(text ?? ""));
                var sb = new StringBuilder(h.Length * 2);
                foreach (byte b in h) sb.Append(b.ToString("x2", CultureInfo.InvariantCulture));
                return sb.ToString();
            }
        }

        private static string Short(string hash)
        {
            if (string.IsNullOrEmpty(hash)) return "-";
            return hash.Length <= 12 ? hash : hash.Substring(0, 12);
        }

        private static string Q(string s)
        {
            if (s == null) return "null";
            var sb = new StringBuilder("\"");
            foreach (char ch in s)
            {
                if (ch == '"' || ch == '\\') sb.Append('\\').Append(ch);
                else if (ch == '\n') sb.Append("\\n");
                else if (ch == '\r') sb.Append("\\r");
                else if (ch == '\t') sb.Append("\\t");
                else if (ch < ' ') sb.Append("\\u").Append(((int)ch).ToString("x4", CultureInfo.InvariantCulture));
                else sb.Append(ch);
            }
            sb.Append('"');
            return sb.ToString();
        }

        /// <summary>한 줄짜리 JSON 객체에서 문자열 배열 필드를 "a,b,c" 로 꺼낸다(비교용 최소 파서).</summary>
        private static string FieldArray(string line, string key)
        {
            string k = "\"" + key + "\": [";
            int i = line.IndexOf(k, StringComparison.Ordinal);
            if (i < 0) return null;
            i += k.Length;
            int end = line.IndexOf(']', i);
            if (end < 0) end = line.Length;
            var parts = new List<string>();
            int p = i;
            while (p < end)
            {
                int q1 = line.IndexOf('"', p);
                if (q1 < 0 || q1 >= end) break;
                int q2 = line.IndexOf('"', q1 + 1);
                if (q2 < 0 || q2 > end) break;
                parts.Add(line.Substring(q1 + 1, q2 - q1 - 1));
                p = q2 + 1;
            }
            return string.Join(",", parts);
        }

        /// <summary>한 줄짜리 JSON 객체에서 문자열 필드를 꺼낸다(비교용 최소 파서).</summary>
        private static string Field(string line, string key)
        {
            string k = "\"" + key + "\": ";
            int i = line.IndexOf(k, StringComparison.Ordinal);
            if (i < 0) return null;
            i += k.Length;
            if (i >= line.Length || line[i] != '"') return null;
            i++;
            var sb = new StringBuilder();
            while (i < line.Length && line[i] != '"')
            {
                if (line[i] == '\\' && i + 1 < line.Length)
                {
                    i++;
                    char c = line[i];
                    if (c == 'n') sb.Append('\n');
                    else if (c == 'r') sb.Append('\r');
                    else if (c == 't') sb.Append('\t');
                    else sb.Append(c);
                }
                else sb.Append(line[i]);
                i++;
            }
            return sb.ToString();
        }
    }
}
