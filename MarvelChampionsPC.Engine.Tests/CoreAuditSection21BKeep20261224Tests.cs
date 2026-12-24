using System;
using System.Linq;
using MarvelChampionsPC.Engine;
using MarvelChampionsPC.Engine.Cards;
using MarvelChampionsPC.Engine.Cards.Handlers;

namespace MarvelChampionsPC.EngineTests
{
    public static partial class Program
    {
        // 전수조사 구간21 덩어리 B — E4·E5·E6·P2·P3 (2026-12-24 킵)
        private static void CoreAuditSection21BKeep20261224(StubUi ui)
        {
            Section("전수조사 구간21 덩어리 B 킵 (2026-12-24)");
            ui.MultiChooser = null; ui.PayOverride = null;
            ui.Chooser = p => 0;

            // E4 전사한 전사(21153): 덱·버린 더미에 동료가 없으면 버려지고
            // 빌런에게 폴백 장착되지 않는다.
            {
                Game g = NewSetup(ui, "hela", Difficulty.Normal, "legions_of_hel", "spectrum", 21);
                g.Deck.RemoveAll(c => c.Def != null && c.Def.Kind == CardType.Ally);
                g.Discard.RemoveAll(c => c.Def != null && c.Def.Kind == CardType.Ally);
                Card fw = g.NewCard("21153");
                g.AttachEncounter(fw);
                Check(g.EncounterDiscard.Contains(fw), "E4 전사한 전사 — 동료 없으면 버려진다");
                Check(!g.Villain.Attachments.Contains(fw), "E4 전사한 전사 — 빌런에게 폴백 장착 없음");
            }

            // E5 매혹(21178): 최고 비용 동률 선택은 강제라 취소 응답이 와도
            // 쇄도로 빠지지 않고 동료에게 장착된다.
            {
                Game g = NewSetup(ui, "loki", Difficulty.Normal, "enchantress", "spectrum", 21);
                PutPlay(g, "01083");
                PutPlay(g, "01083");
                var allies = g.Play.Where(c => c.Def.Code == "01083").ToList();
                foreach (Card a in allies) a.MaxHp = a.Def.Hp;
                int facedownBefore = g.Active.FacedownEncounters.Count;
                ChoicePrompt begPrompt = null;
                ui.Chooser = p =>
                {
                    if (p.Title.Contains("매혹")) { begPrompt = p; return -1; }   // 취소 응답 누수 흉내
                    return 0;
                };
                Card beg = g.NewCard("21178");
                g.AttachEncounter(beg);
                ui.Chooser = p => 0;
                Check(begPrompt != null && !begPrompt.Cancelable, "E5 매혹 동률 선택 — 취소 버튼 없음");
                Check(allies.Any(a => a.AsMinion && a.Attachments.Contains(beg)),
                    "E5 매혹 — 취소해도 동료에게 장착된다");
                Check(g.Active.FacedownEncounters.Count == facedownBefore,
                    "E5 매혹 — 취소로 쇄도를 얻지 않는다");
                Check(!g.EncounterDiscard.Contains(beg), "E5 매혹 — 버려지지 않는다");
            }

            // E6 요르문간드(21189b): 로키 격파 강제 효과 순서를 어느 쪽으로
            // 골라도 새 로키 최대 체력에 +4가 남지 않는다.
            foreach (bool advanceFirst in new[] { true, false })
            {
                Game g = NewSetup(ui, "loki", Difficulty.Normal, "enchantress", "spectrum", 21);
                Card jorm = g.NewCard("21189b");
                jorm.Zone = Zone.Play;
                jorm.Host = g.Villain;
                g.Villain.Attachments.Add(jorm);
                g.Villain.MaxHp += 4 * g.PlayerCount;
                bool advanced = false;
                ui.Chooser = p =>
                {
                    if (p.Title.Contains("강제 효과 순서"))
                    {
                        string want = advanceFirst && !advanced ? "다음 로키로 진행" : "요르문간드";
                        for (int i = 0; i < p.Options.Count; i++)
                            if (p.Options[i].Label.Contains(want))
                            {
                                if (want.Contains("진행")) advanced = true;
                                return i;
                            }
                        return 0;
                    }
                    return 0;
                };
                g.MtsLokiDefeated(g.Villain);
                ui.Chooser = p => 0;
                string order = advanceFirst ? "진행 먼저" : "제거 먼저";
                Check(g.Villain.MaxHp == g.Villain.Def.Hp * g.PlayerCount,
                    "E6 요르문간드 — " + order + "여도 새 로키 체력 +4 없음",
                    g.Villain.MaxHp + " vs " + g.Villain.Def.Hp * g.PlayerCount);
                Check(jorm.Zone == Zone.Removed && !g.Villain.Attachments.Contains(jorm),
                    "E6 요르문간드 — " + order + "여도 게임에서 제거된다");
            }

            // P2 오딘(21139a): 메인 음모 밖이면 카드를 장착할 수 없다.
            // 영감(01074) 장착 후보에서 빠지고 다른 동료에게 붙는다.
            {
                Game g = NewSetup(ui, "hela", Difficulty.Normal, "legions_of_hel", "spectrum", 21);
                Card odin = g.MtsOdin;
                Check(odin != null && !g.MtsCannotHaveCardsAttached(odin),
                    "P2 오딘 — 메인 음모에 붙은 포로 상태에서는 장착 금지 문장 없음");
                g.MainScheme.Attachments.Remove(odin);
                odin.Host = null;
                odin.Zone = Zone.Play;
                odin.MaxHp = odin.Def.Hp;
                g.Play.Add(odin);
                Check(g.MtsCannotHaveCardsAttached(odin),
                    "P2 오딘 — 풀려나면 카드 장착 불가");
                PutPlay(g, "01083");
                Card mock = g.Play.First(c => c.Def.Code == "01083");
                mock.MaxHp = mock.Def.Hp;
                g.Form = Form.Hero;
                Card inspire = GiveCard(g, "01074");
                ChoicePrompt inspirePrompt = null;
                ui.Chooser = p => { if (p.Title == "영감") inspirePrompt = p; return 0; };
                g.PlayCard(inspire);
                ui.Chooser = p => 0;
                Check(inspirePrompt != null &&
                      !inspirePrompt.Options.Any(o => o.Label.Contains("오딘")),
                    "P2 오딘 — 영감 장착 후보에 오딘이 없다");
                Check(mock.Attachments.Any(a => a.Def.Code == "01074") &&
                      !odin.Attachments.Any(a => a.Def.Code == "01074"),
                    "P2 오딘 — 영감은 다른 동료에게 장착된다");
            }

            // P3 생크추어리 컴퓨터 해킹(21184a): 강제 탐색이라 취소할 수 없고,
            // 취소 응답이 와도 카드 1장을 손에 넣는다.
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spectrum", 21);
                Card scheme = g.NewCard("21184a");
                scheme.Zone = Zone.Play;
                g.SideSchemes.Add(scheme);
                int handBefore = g.Hand.Count;
                ChoicePrompt hackPrompt = null;
                ui.Chooser = p =>
                {
                    if (p.Title.Contains("생크추어리")) { hackPrompt = p; return -1; }
                    return 0;
                };
                new HackSanctuaryHandler().OnSideSchemeDefeated(CardSystem.Runtime(g), scheme);
                ui.Chooser = p => 0;
                Check(hackPrompt != null && !hackPrompt.Cancelable,
                    "P3 생크추어리 컴퓨터 해킹 — 찾기 선택 취소 버튼 없음");
                Check(g.Hand.Count == handBefore + 1,
                    "P3 생크추어리 컴퓨터 해킹 — 취소해도 카드 1장을 손에 넣는다",
                    g.Hand.Count + " vs " + (handBefore + 1));
            }
        }
    }
}
