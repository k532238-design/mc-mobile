using System.Linq;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>전수조사 구간 23 E1-E4 킵 (2026-12-24).</summary>
    public static partial class Program
    {
        private static void CoreAuditSection23E1E4Keep20261224(StubUi ui)
        {
            Section("전수조사 구간23 E1-E4 킵 (2026-12-24)");
            ui.MultiChooser = null; ui.PayOverride = null;
            ui.Chooser = p => p.Cancelable ? -1 : 0;

            // E1 — 미스터 피어(24027): 플레이어 페이즈 끝 자연 준비에도 [mental]
            //      추가 비용이 붙고, 못 내거나 안 내면 히어로·동료가 소진 상태로 남는다.
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man", 23);
                g.Form = Form.Hero;
                g.Minions.Clear();
                PutMinionForTest(g, "24027");
                foreach (Card c in g.Hand.ToList()) g.DiscardFromHand(c);
                Card ally = g.NewCard("01083"); ally.Zone = Zone.Play; g.Play.Add(ally);
                g.Identity.Exhausted = true; ally.Exhausted = true;
                g.EndOfPlayerPhase();
                Check(g.Identity.Exhausted && ally.Exhausted,
                    "E1 미스터 피어 — 정신 자원 없으면 자연 준비도 안 됨");
            }
            {
                // 낼 수 있어도 안 내기로 하면 준비되지 않는다(FFG 재정 2025-04-08).
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man", 23);
                g.Form = Form.Hero;
                g.Minions.Clear();
                PutMinionForTest(g, "24027");
                foreach (Card c in g.Hand.ToList()) g.DiscardFromHand(c);
                Card genius = g.NewCard("01089"); genius.Zone = Zone.Hand; g.Hand.Add(genius);
                g.Identity.Exhausted = true;
                ui.Chooser = p => p.Title == "미스터 피어" ? -1 : (p.Cancelable ? -1 : 0);
                g.EndOfPlayerPhase();
                Check(g.Identity.Exhausted,
                    "E1 미스터 피어 — 추가 비용을 안 내면 자연 준비를 건너뜀");
                ui.Chooser = p => p.Cancelable ? -1 : 0;
            }
            {
                // 정신 자원을 내면 자연 준비된다.
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man", 23);
                g.Form = Form.Hero;
                g.Minions.Clear();
                PutMinionForTest(g, "24027");
                foreach (Card c in g.Hand.ToList()) g.DiscardFromHand(c);
                Card genius = g.NewCard("01089"); genius.Zone = Zone.Hand; g.Hand.Add(genius);
                g.Identity.Exhausted = true;
                ui.Chooser = p => p.Title == "미스터 피어" ? 0 : (p.Cancelable ? -1 : 0);
                ui.PayOverride = r =>
                {
                    var res = new PaymentResult();
                    var opt = r.Options.FirstOrDefault(o => o.Type == "mental" || o.Type == "wild");
                    if (opt != null) res.Used.Add(opt);
                    return res;
                };
                g.EndOfPlayerPhase();
                ui.PayOverride = null;
                ui.Chooser = p => p.Cancelable ? -1 : 0;
                Check(!g.Identity.Exhausted && !g.Hand.Contains(genius),
                    "E1 미스터 피어 — 정신 자원을 내면 자연 준비됨");
            }
            {
                // 같은 루프의 지원 기반 약화(50174): 서포트 자연 준비에도 자원 1개.
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man", 23);
                g.Form = Form.Hero;
                g.Minions.Clear();
                Card scheme = g.NewCard("50174"); scheme.Zone = Zone.Play; scheme.Threat = 3;
                g.SideSchemes.Add(scheme);
                foreach (Card c in g.Hand.ToList()) g.DiscardFromHand(c);
                Card support = g.NewCard("01073"); support.Zone = Zone.Play; g.Play.Add(support);
                support.Exhausted = true;
                g.EndOfPlayerPhase();
                Check(support.Exhausted,
                    "E1 지원 기반 약화 — 자원 없으면 서포트 자연 준비도 안 됨");
            }

            // E2 — 어두운 거래(24050): 빌런 암약 +1이 정식 활성화 경로를 타
            //      부스트 카드를 뽑고, 혼란이면 암약이 취소되며 혼란만 제거된다.
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man", 23);
                g.Form = Form.AlterEgo;
                g.Minions.Clear();
                foreach (Card c in g.Hand.ToList()) g.DiscardFromHand(c);
                g.EncounterDeck.Clear();
                g.EncounterDeck.Add(g.NewCard("01098"));   // 부스트 0
                int th0 = g.Threat;
                ui.BoostDetails.Clear();
                g.ResolveTreachery(g.NewCard("24050"));
                Check(g.Threat == th0 + g.VillainScheme + 1 && ui.BoostDetails.Count == 1,
                    "E2 어두운 거래 — 암약 +1에 부스트 카드 1장",
                    th0 + "→" + g.Threat + " boost=" + ui.BoostDetails.Count);
            }
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man", 23);
                g.Form = Form.AlterEgo;
                g.Minions.Clear();
                foreach (Card c in g.Hand.ToList()) g.DiscardFromHand(c);
                g.AddStatus(g.Villain, Status.Confused, "혼란");
                int th0 = g.Threat;
                ui.BoostDetails.Clear();
                g.ResolveTreachery(g.NewCard("24050"));
                Check(g.Threat == th0 && !g.Villain.Confused && ui.BoostDetails.Count == 0,
                    "E2 어두운 거래 — 혼란이면 암약 취소·혼란 제거·부스트 없음",
                    th0 + "→" + g.Threat);
            }

            // E3 — 사악한 맹습(24048): [[범죄자]] 빌런(라이노)·하수인(비틀) 각각이
            //      정식 경로로 암약/공격한다. 빌런 부스트 1장, 아무도 못 하면 쇄도.
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man", 23);
                g.Form = Form.AlterEgo;
                g.Minions.Clear();
                Card beetle = PutMinionForTest(g, "24043");
                foreach (Card c in g.Hand.ToList()) g.DiscardFromHand(c);
                g.EncounterDeck.Clear();
                g.EncounterDeck.Add(g.NewCard("01098"));   // 부스트 0
                int th0 = g.Threat;
                int facedown0 = g.Active.FacedownEncounters.Count;
                ui.BoostDetails.Clear();
                g.ResolveTreachery(g.NewCard("24048"));
                Check(g.Threat == th0 + 2 && ui.BoostDetails.Count == 1
                        && g.Active.FacedownEncounters.Count == facedown0,
                    "E3 사악한 맹습(일상) — 범죄자 빌런·하수인 암약, 빌런 부스트 1장, 쇄도 없음",
                    th0 + "→" + g.Threat + " boost=" + ui.BoostDetails.Count);
            }
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man", 23);
                g.Form = Form.Hero;
                g.Minions.Clear();
                Card beetle = PutMinionForTest(g, "24043");
                beetle.EngagedWith = g.Active;
                foreach (Card c in g.Hand.ToList()) g.DiscardFromHand(c);
                g.EncounterDeck.Clear();
                g.EncounterDeck.Add(g.NewCard("01098"));   // 부스트 0
                int dmg0 = g.Identity.Damage;
                int facedown0 = g.Active.FacedownEncounters.Count;
                ui.BoostDetails.Clear();
                ui.Chooser = p => p.Mode == ChoiceMode.Defense ? p.IndexOfTag("none") : 0;
                g.ResolveTreachery(g.NewCard("24048"));
                ui.Chooser = p => p.Cancelable ? -1 : 0;
                Check(g.Identity.Damage == dmg0 + 4 && ui.BoostDetails.Count == 1
                        && g.Active.FacedownEncounters.Count == facedown0,
                    "E3 사악한 맹습(히어로) — 범죄자 빌런·하수인 공격, 빌런 부스트 1장, 쇄도 없음",
                    dmg0 + "→" + g.Identity.Damage + " boost=" + ui.BoostDetails.Count);
            }
            {
                // 전부 혼란이면 아무도 암약하지 않아 쇄도를 얻는다.
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man", 23);
                g.Form = Form.AlterEgo;
                g.Minions.Clear();
                Card beetle = PutMinionForTest(g, "24043");
                foreach (Card c in g.Hand.ToList()) g.DiscardFromHand(c);
                g.AddStatus(g.Villain, Status.Confused, "혼란");
                g.AddStatus(beetle, Status.Confused, "혼란");
                int th0 = g.Threat;
                int facedown0 = g.Active.FacedownEncounters.Count;
                ui.BoostDetails.Clear();
                g.ResolveTreachery(g.NewCard("24048"));
                Check(g.Threat == th0 && !g.Villain.Confused && !beetle.Confused
                        && ui.BoostDetails.Count == 0
                        && g.Active.FacedownEncounters.Count == facedown0 + 1,
                    "E3 사악한 맹습 — 전부 혼란이면 암약 없이 쇄도",
                    th0 + "→" + g.Threat);
            }

            // E4 — 군중 심리(24051) 히어로: 빌런·교전 하수인이 정식 경로로 공격해
            //      빌런 부스트와 악당(레커) 부스트가 각각 붙고, 쇄도는 그대로다.
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man", 23);
                g.Form = Form.Hero;
                g.Minions.Clear();
                Card wrecker = PutMinionForTest(g, "24065");   // 악당, 방어 안 하면 +2
                wrecker.EngagedWith = g.Active;
                foreach (Card c in g.Hand.ToList()) g.DiscardFromHand(c);
                g.EncounterDeck.Clear();
                g.EncounterDeck.Add(g.NewCard("01098"));   // 부스트 0 (빌런)
                g.EncounterDeck.Add(g.NewCard("01098"));   // 부스트 0 (레커)
                g.EncounterDeck.Add(g.NewCard("01098"));
                int dmg0 = g.Identity.Damage;
                int facedown0 = g.Active.FacedownEncounters.Count;
                ui.BoostDetails.Clear();
                ui.Chooser = p => p.Mode == ChoiceMode.Defense ? p.IndexOfTag("none") : 0;
                g.ResolveTreachery(g.NewCard("24051"));
                ui.Chooser = p => p.Cancelable ? -1 : 0;
                Check(ui.BoostDetails.Count == 2
                        && g.Identity.Damage == dmg0 + 2 + 4
                        && g.Active.FacedownEncounters.Count == facedown0 + 1,
                    "E4 군중 심리 — 빌런·악당 하수인 부스트 각 1장, 피해 2+4, 쇄도",
                    dmg0 + "→" + g.Identity.Damage + " boost=" + ui.BoostDetails.Count);
            }

            // 번역·데이터 — 24027·24050 textEn ★부스트 줄 복원.
            Check(CardDatabase.Get("24027").TextEn.Contains("[star] <b>Boost</b>: Discard cards from the top of your deck until you discard an ally."),
                "데이터 24027 textEn ★부스트 줄");
            Check(CardDatabase.Get("24050").TextEn.Contains("[star] <b>Boost</b>: Give the villain 1 additional boost card for this activation."),
                "데이터 24050 textEn ★부스트 줄");
        }
    }
}
