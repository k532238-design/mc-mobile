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
    /// v2.1 3단계 — 조우 카드 회귀 그물(조우 골든).
    ///
    /// `--card-golden` 은 플레이어 카드 255장만 본다(영웅 전용·조우 카드는 대상 밖).
    /// 이 러너는 조우 카드(배반·하수인·부가 음모·장착·의무)를 한 장씩 **정해진 상태에서**
    /// 그 시점의 효과를 해결하고 상태·로그 해시를 남긴다. 이관 전(v2.0.0) 엔진으로 만든
    /// 기준 파일과 대조하면 조우 카드 이관도 1비트도 바뀌지 않았음을 보일 수 있다.
    ///
    /// 실행:
    ///   dotnet build/out/MarvelChampionsPC.Engine.Tests.dll --encounter-golden [출력경로]
    ///   python3 compare_card_golden.py 기준 새결과
    ///
    /// 테스트 개수(Check)에는 아무 것도 더하지 않는다.
    /// </summary>
    public static class EncounterGolden
    {
        private const int Seed = 4242;

        public static int Run(string[] args)
        {
            string outPath = Path.Combine("build", "encounter_golden.json");
            if (args.Length > 1) outPath = args[1];

            var codes = CardDatabase.All.Values
                .Where(d => d.Faction == Faction.Encounter)
                .Where(d => d.Kind == CardType.Treachery || d.Kind == CardType.Minion ||
                            d.Kind == CardType.SideScheme || d.Kind == CardType.Attachment ||
                            d.Kind == CardType.Obligation)
                .Select(d => d.Code)
                .Distinct()
                .OrderBy(c => c, StringComparer.Ordinal)
                .ToList();

            var results = new List<Result>();
            int errors = 0;
            foreach (string code in codes)
            {
                foreach (string variant in VariantsFor(code))
                {
                    Result r = RunOne(code, variant);
                    if (r.Error != null)
                    {
                        errors++;
                        Console.WriteLine("  ERR " + r.Id + " — " + r.Error);
                    }
                    results.Add(r);
                }
            }

            string dir = Path.GetDirectoryName(Path.GetFullPath(outPath));
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
            var sb = new StringBuilder();
            sb.Append("{\n  \"kind\": \"encounter_golden\",\n  \"cards\": ").Append(codes.Count.ToString(CultureInfo.InvariantCulture)).Append(",\n  \"runs\": [\n");
            for (int i = 0; i < results.Count; i++)
            {
                Result r = results[i];
                sb.Append("    {\"id\": \"").Append(r.Id).Append("\", \"state\": \"").Append(r.StateHash)
                  .Append("\", \"log\": \"").Append(r.LogHash).Append("\"}")
                  .Append(i + 1 < results.Count ? ",\n" : "\n");
            }
            sb.Append("  ]\n}\n");
            File.WriteAllText(outPath, sb.ToString(), new UTF8Encoding(false));

            Console.WriteLine();
            Console.WriteLine("encounter_golden → " + outPath + "  (" + results.Count + " runs, " + errors + " errors)");
            return 0;
        }

        private static IEnumerable<string> VariantsFor(string code)
        {
            CardDef d;
            if (!CardDatabase.All.TryGetValue(code, out d)) yield break;
            switch (d.Kind)
            {
                case CardType.Treachery:
                    yield return "reveal";
                    yield return "boost";
                    break;
                case CardType.Minion:
                    yield return "enter";
                    yield return "defeat";
                    yield return "boost";
                    break;
                case CardType.SideScheme:
                    yield return "enter";
                    yield return "defeat";
                    break;
                case CardType.Attachment:
                    yield return "attach";
                    yield return "boost";
                    break;
                case CardType.Obligation:
                    yield return "obligation";
                    break;
            }
        }

        private sealed class Result
        {
            public string Id, StateHash, LogHash, Error;
        }

        private static Result RunOne(string code, string variant)
        {
            var r = new Result { Id = code + "/" + variant };
            var ui = new StubUi();
            try
            {
                CardDef def = CardDatabase.Get(code);
                string scenario = (def.Set ?? "").StartsWith("02", StringComparison.Ordinal) ? "risky_business" : "rhino";
                var g = new Game(ui, Seed);
                g.NewGame(new GameSetup(scenario, Difficulty.Normal, "goblin_gimmicks", "spider-man"));
                g.Form = Form.Hero;
                g.Threat = 5;
                g.Play.Clear();

                // 대상·교전 상대가 있도록 하수인 하나.
                Card witness = g.NewCard("01101");
                witness.MaxHp = witness.Def.Hp;
                g.PutMinion(witness);

                // 손패를 비우고 자원 8장(지불을 요구하는 카드가 고를 것이 있도록).
                foreach (Card c in g.Hand.ToList()) g.DiscardFromHand(c);
                for (int i = 0; i < 8; i++)
                {
                    Card res = g.NewCard("01088");
                    res.Zone = Zone.Hand;
                    g.Hand.Add(res);
                }

                ui.Chooser = p =>
                {
                    if (p.Title == "방어 선택")
                    {
                        int none = p.IndexOfTag("none");
                        return none >= 0 ? none : 0;
                    }
                    if (p.Title == "난입 기회") return p.Options.Count - 1;
                    for (int i = 0; i < p.Options.Count; i++) if (p.Options[i].Enabled) return i;
                    return p.Options.Count > 0 ? 0 : -1;
                };

                Card card = g.NewCard(code);
                switch (variant)
                {
                    case "reveal":
                        g.ResolveTreachery(card);
                        break;
                    case "enter":
                        card.MaxHp = card.Def.Hp;
                        g.PutMinion(card);
                        break;
                    case "defeat":
                        card.MaxHp = card.Def.Hp;
                        g.PutMinion(card);
                        g.OnWave1MinionDefeated(card);
                        break;
                    case "boost":
                        g.ResolveWave1Boost(card, true);
                        break;
                    case "attach":
                        g.AttachEncounter(card);
                        break;
                    case "obligation":
                        g.ResolveObligation(card);
                        break;
                }

                r.StateHash = Hash(Canonical(g));
                r.LogHash = Hash(string.Join("\n", g.Log));
            }
            catch (Exception ex)
            {
                r.Error = ex.GetType().Name + ": " + ex.Message;
                r.StateHash = Hash("error:" + r.Error);
                r.LogHash = Hash("error");
            }
            return r;
        }

        private static string Canonical(Game g)
        {
            var sb = new StringBuilder();
            sb.Append("round=").Append(g.Round).Append(" phase=").Append(g.Phase).Append(" ended=").Append(g.GameEnded).Append('\n');
            sb.Append("threat=").Append(g.Threat).Append(" stage=").Append(g.MainStageIndex).Append(" villainStage=").Append(g.VillainStage).Append('\n');
            sb.Append("identity=").Append(g.Identity != null ? g.Identity.Def.Code : "-")
              .Append(" dmg=").Append(g.Identity != null ? g.Identity.Damage : -1)
              .Append(" exhausted=").Append(g.Identity != null && g.Identity.Exhausted)
              .Append(" atk=").Append(g.HeroAtk).Append(" thw=").Append(g.HeroThw)
              .Append(" form=").Append(g.Form).Append('\n');
            sb.Append("villain=").Append(g.Villain != null ? g.Villain.Def.Code : "-")
              .Append(" dmg=").Append(g.Villain != null ? g.Villain.Damage : -1)
              .Append(" hp=").Append(g.Villain != null ? g.Villain.MaxHp : -1).Append('\n');
            sb.Append("deck=").Append(Join(g.Deck)).Append('\n');
            sb.Append("hand=").Append(Join(g.Hand)).Append('\n');
            sb.Append("discard=").Append(Join(g.Discard)).Append('\n');
            sb.Append("play=").Append(JoinState(g.Play)).Append('\n');
            sb.Append("minions=").Append(JoinState(g.Minions)).Append('\n');
            sb.Append("sideSchemes=").Append(JoinState(g.SideSchemes)).Append('\n');
            sb.Append("encounter=").Append(Join(g.EncounterDeck)).Append('\n');
            sb.Append("encounterDiscard=").Append(Join(g.EncounterDiscard)).Append('\n');
            sb.Append("flags=")
              .Append(g.AerialTemp).Append(',').Append(g.LeadFromTheFront).Append(',').Append(g.HelicarrierBonus)
              .Append(',').Append(g.AvengerAllyDiscount).Append(',').Append(g.EventDamageBonus)
              .Append(',').Append(g.EventThreatBonus).Append(',').Append(g.VillainExtraBoostCards).Append('\n');
            return sb.ToString();
        }

        private static string Join(List<Card> list) { return string.Join(",", list.Select(c => c.Def.Code)); }

        private static string JoinState(List<Card> list)
        {
            return string.Join(",", list.Select(c => c.Def.Code + ":" + c.Damage + ":" + (c.Exhausted ? 1 : 0) + ":" + c.Counters));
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
    }
}
