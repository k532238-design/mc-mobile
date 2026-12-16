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
    /// v2.1 — 카드 단위 회귀 그물(카드 골든).
    ///
    /// 카드 한 장씩 "정해진 상태에서 플레이(+발동)"하고 상태·로그 해시를 남긴다.
    /// 이관 전 엔진으로 만든 기준 파일과 대조하면, 12개 1인 골든 시나리오가 지나가지 않는
    /// 카드까지 포함해 **918장 전부의 동작이 1비트도 안 바뀌었는지** 확인할 수 있다.
    ///
    /// 실행:
    ///   dotnet build/out/MarvelChampionsPC.Engine.Tests.dll --card-golden [출력경로]
    ///   python3 compare_card_golden.py 기준 새결과
    ///
    /// 테스트 개수(Check)에는 아무 것도 더하지 않는다.
    /// </summary>
    public static class CardGolden
    {
        private const int Seed = 4242;

        public static int Run(string[] args)
        {
            string outPath = Path.Combine("build", "card_golden.json");
            bool includeHero = false;
            foreach (string a in args)
            {
                if (a == "--hero") includeHero = true;
                else if (a != "--card-golden" && a != "--card-golden-hero") outPath = a;
            }
            // v2.1 3단계 — 영웅 전용 카드(시그니처)까지 포함해 대조하려면 --hero.
            // (기본 765장 기준 파일은 그대로 두고, 영웅 카드는 별도 기준 파일로 대조한다.)

            var codes = CardDatabase.All.Values
                .Where(d => d.Faction != Faction.Encounter && d.Faction != Faction.Campaign && !d.CampaignOnly)
                .Where(d => includeHero || d.Faction != Faction.Hero)
                .Where(d => d.Kind == CardType.Ally || d.Kind == CardType.Event || d.Kind == CardType.Upgrade ||
                            d.Kind == CardType.Support || d.Kind == CardType.Resource)
                .Select(d => d.Code)
                .Distinct()
                .OrderBy(c => c, StringComparer.Ordinal)
                .ToList();

            var results = new List<Result>();
            int errors = 0;
            foreach (string code in codes)
            {
                foreach (string variant in new[] { "hero", "alter", "duo" })
                {
                    Result r = RunOne(code, variant);
                    if (r.Error != null) errors++;
                    results.Add(r);
                    if (r.Error != null) Console.WriteLine("  ✗ " + r.Id + "  " + r.Error);
                }
            }

            string dir = Path.GetDirectoryName(Path.GetFullPath(outPath));
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
            var sb = new StringBuilder();
            sb.Append("{\n  \"kind\": \"card_golden\",\n  \"cards\": ").Append(codes.Count.ToString(CultureInfo.InvariantCulture)).Append(",\n  \"runs\": [\n");
            for (int i = 0; i < results.Count; i++)
            {
                Result r = results[i];
                sb.Append("    {\"id\": \"").Append(r.Id).Append("\", \"state\": \"").Append(r.StateHash)
                  .Append("\", \"log\": \"").Append(r.LogHash).Append("\"}")
                  .Append(i + 1 < results.Count ? ",\n" : "\n");
            }
            sb.Append("  ]\n}\n");
            File.WriteAllText(outPath, sb.ToString(), new UTF8Encoding(false));

            string logDir = Path.Combine(dir ?? ".", "card_golden_logs");
            Directory.CreateDirectory(logDir);
            foreach (Result r in results)
                File.WriteAllText(Path.Combine(logDir, r.Id.Replace('/', '_') + ".log"), r.LogText ?? "", new UTF8Encoding(false));

            Console.WriteLine();
            Console.WriteLine("card_golden → " + outPath + "  (" + results.Count + " runs, " + errors + " errors)");
            Console.WriteLine("logs → " + logDir);
            return 0;
        }

        private sealed class Result
        {
            public string Id, StateHash, LogHash, Error, LogText;
        }

        private static Result RunOne(string code, string variant)
        {
            var r = new Result { Id = code + "/" + variant };
            var ui = new StubUi();
            try
            {
                var g = new Game(ui, Seed);
                if (variant == "duo")
                    g.NewGame(new GameSetup("rhino", Difficulty.Normal, "bomb_scare", "spider-man", "captain-marvel"));
                else
                    g.NewGame(new GameSetup("rhino", Difficulty.Normal, "bomb_scare", "spider-man"));
                g.Form = variant == "alter" ? Form.AlterEgo : Form.Hero;
                g.Threat = 5;
                g.Play.Clear();

                // 대상이 필요한 카드가 고를 것이 있도록 하수인 하나를 둔다.
                Card minion = g.NewCard("01101");
                minion.MaxHp = minion.Def.Hp;
                g.PutMinion(minion);

                // 손패를 비우고 대상 카드 + 자원 8장
                foreach (Card c in g.Hand.ToList()) g.DiscardFromHand(c);
                Card card = g.NewCard(code);
                card.Zone = Zone.Hand;
                g.Hand.Add(card);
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

                g.PlayCard(card);

                // 업그레이드·서포트·동료는 이어서 발동까지 해 본다(카운터·소진 효과 포함).
                if (card.Def.Kind == CardType.Upgrade || card.Def.Kind == CardType.Support || card.Def.Kind == CardType.Ally)
                {
                    bool inPlay = g.Play.Contains(card) || g.Play.Any(c => c.Attachments.Contains(card)) ||
                                  (g.Identity != null && g.Identity.Attachments.Contains(card));
                    if (inPlay) g.ActivateCard(card);
                }

                r.StateHash = Hash(Canonical(g));
                r.LogText = string.Join("\n", g.Log);
                r.LogHash = Hash(r.LogText);
            }
            catch (Exception ex)
            {
                r.Error = ex.GetType().Name + ": " + ex.Message;
                r.StateHash = "error";
                r.LogHash = "error";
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
            sb.Append("flags=")
              .Append(g.AerialTemp).Append(',').Append(g.LeadFromTheFront).Append(',').Append(g.HelicarrierBonus)
              .Append(',').Append(g.AvengerAllyDiscount).Append(',').Append(g.EventDamageBonus)
              .Append(',').Append(g.EventThreatBonus).Append('\n');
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
