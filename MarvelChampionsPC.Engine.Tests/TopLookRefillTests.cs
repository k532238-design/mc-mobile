using System;
using System.Collections.Generic;
using System.Linq;
using MarvelChampionsPC.Engine;
using MarvelChampionsPC.Engine.Cards;
using MarvelChampionsPC.Engine.Cards.Handlers;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>
    /// 덱 맨 위 N장 보기·탐색 (2026-12-15 오상님 결정 — 제시카 드류의 아파트).
    /// 덱이 N장보다 적으면 있는 카드를 먼저 보고, 덱이 빈 시점에 버린 더미를 섞어
    /// 새 덱을 만든 뒤(뒷면 조우 카드 포함) 모자란 만큼 마저 본다.
    /// </summary>
    public static partial class Program
    {
        private static Card TlrPlay(Game g, string code)
        {
            Card c = g.NewCard(code);
            c.Zone = Zone.Play;
            if (c.Def.Kind == CardType.Ally) c.MaxHp = c.Def.Hp;
            g.Play.Add(c);
            return c;
        }

        private static void TlrFill(Game g, List<Card> zone, Zone z, string code, int n)
        {
            for (int i = 0; i < n; i++)
            {
                Card c = g.NewCard(code);
                c.Zone = z;
                zone.Add(c);
            }
        }

        private static Game TlrSetup(StubUi ui, string hero, Form form)
        {
            Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", hero);
            g.Form = form;
            g.Play.Clear(); g.Discard.Clear(); g.Deck.Clear(); g.Hand.Clear(); g.Minions.Clear();
            return g;
        }

        private static void TopLookRefill(StubUi ui)
        {
            Game g;
            ui.Chooser = p => 0;

            // ── 04034 제시카 드류의 아파트: 덱 2장 + 버린 더미 성향 카드 → 섞고 마저 본다
            Section("덱 맨 위 보기 재순환 — 04034 제시카 드류의 아파트");
            g = TlrSetup(ui, "spider-woman", Form.AlterEgo);
            Card apt = TlrPlay(g, "04034");
            TlrFill(g, g.Deck, Zone.Deck, "01083", 2);          // 기본 카드(성향 아님)
            TlrFill(g, g.Discard, Zone.Discard, "01071", 5);    // 리더십 카드
            int facedown0 = g.Active.FacedownEncounters.Count;
            ui.Chooser = p => Math.Max(0, p.Options.FindIndex(o => o.Enabled));
            g.ActivateCard(apt);
            Check(g.Hand.Any(c => c.Def.Code == "01071"),
                "04034: 덱 2장이어도 버린 더미를 섞어 5장을 보고 성향 카드를 찾음",
                "hand=" + string.Join(",", g.Hand.Select(c => c.Def.Code)));
            Check(g.Active.FacedownEncounters.Count == facedown0 + 1,
                "04034: 재순환으로 뒷면 조우 카드 1장 받음");
            Check(g.Deck.Count == 6 && g.Discard.Count == 0,
                "04034: 찾지 않은 카드는 덱으로, 버린 더미는 비워짐",
                $"deck={g.Deck.Count}, discard={g.Discard.Count}");

            // ── 04034: 덱+버린 더미 합쳐도 5장 미만이면 있는 만큼만 본다
            g = TlrSetup(ui, "spider-woman", Form.AlterEgo);
            apt = TlrPlay(g, "04034");
            TlrFill(g, g.Deck, Zone.Deck, "01083", 3);
            TlrFill(g, g.Discard, Zone.Discard, "01083", 1);
            facedown0 = g.Active.FacedownEncounters.Count;
            ui.Chooser = p => 0;
            g.ActivateCard(apt);
            Check(g.Deck.Count == 4 && g.Discard.Count == 0 && g.Hand.Count == 0,
                "04034: 합쳐 4장이면 4장만 보고 끝남(무한 반복 없음)",
                $"deck={g.Deck.Count}, discard={g.Discard.Count}, hand={g.Hand.Count}");
            Check(g.Active.FacedownEncounters.Count == facedown0 + 1,
                "04034: 덱이 비는 시점에 재순환해 뒷면 조우 카드 받음");

            // ── 04034: 성향 카드가 없어도 본 5장은 카드 창으로 보여 준다(실기 제보 — 덱 14장)
            g = TlrSetup(ui, "spider-woman", Form.AlterEgo);
            apt = TlrPlay(g, "04034");
            TlrFill(g, g.Deck, Zone.Deck, "01083", 14);         // 전부 기본 카드(성향 아님)
            int prompts0 = ui.Prompts.Count;
            ui.Chooser = p => -1;                               // [확인]
            g.ActivateCard(apt);
            ChoicePrompt aptPrompt = ui.Prompts.Skip(prompts0)
                .FirstOrDefault(p => p.Title.Contains("제시카 드류의 아파트"));
            Check(aptPrompt != null && aptPrompt.Options.Count == 5 &&
                  aptPrompt.Options.All(o => !o.Enabled) && aptPrompt.ForceCardChoice &&
                  aptPrompt.CancelLabel == "확인",
                "04034: 성향 카드가 없어도 본 5장을 비활성 카드 창으로 보여 줌",
                aptPrompt == null ? "prompt 없음"
                    : $"options={aptPrompt.Options.Count}, force={aptPrompt.ForceCardChoice}, cancel={aptPrompt.CancelLabel}");
            Check(g.Hand.Count == 0 && g.Deck.Count == 14 && apt.Exhausted,
                "04034: 찾지 못하면 손패 변화 없이 본 카드는 덱으로, 아파트는 소진",
                $"hand={g.Hand.Count}, deck={g.Deck.Count}");

            // ── 01029b 퓨처리스트: 덱 1장 + 버린 더미 → 3장 중 1장 손에, 나머지 버림
            Section("덱 맨 위 보기 재순환 — 01029b 퓨처리스트");
            g = TlrSetup(ui, "iron-man", Form.AlterEgo);
            TlrFill(g, g.Deck, Zone.Deck, "01083", 1);
            TlrFill(g, g.Discard, Zone.Discard, "01083", 4);
            facedown0 = g.Active.FacedownEncounters.Count;
            ui.Chooser = p => 0;
            g.Futurist();
            Check(g.Hand.Count == 1 && g.Discard.Count == 2 && g.Deck.Count == 2,
                "01029b: 덱 1장이어도 3장을 봐서 1장 손에·2장 버림",
                $"hand={g.Hand.Count}, discard={g.Discard.Count}, deck={g.Deck.Count}");
            Check(g.Active.FacedownEncounters.Count == facedown0 + 1,
                "01029b: 재순환으로 뒷면 조우 카드 1장 받음");

            // ── 15007 아가사 하크니스: 덱 1장 + 버린 더미 → 3장 중 1장 손에, 나머지 맨 아래
            Section("덱 맨 위 보기 재순환 — 15007 아가사 하크니스");
            g = TlrSetup(ui, "scarlet-witch", Form.AlterEgo);
            Card agatha = TlrPlay(g, "15007");
            TlrFill(g, g.Deck, Zone.Deck, "01083", 1);
            TlrFill(g, g.Discard, Zone.Discard, "01083", 4);
            facedown0 = g.Active.FacedownEncounters.Count;
            ui.Chooser = p => 0;
            g.ActivateCard(agatha);
            Check(g.Hand.Count == 1 && g.Deck.Count == 4 && g.Discard.Count == 0,
                "15007: 덱 1장이어도 3장을 봐서 1장 손에·나머지 덱 맨 아래",
                $"hand={g.Hand.Count}, deck={g.Deck.Count}, discard={g.Discard.Count}");
            Check(g.Active.FacedownEncounters.Count == facedown0 + 1,
                "15007: 재순환으로 뒷면 조우 카드 1장 받음");

            // ── 27043 전 세계 물류(플레이어 덱): 덱 2장 + 버린 더미 → 4장 본다
            Section("덱 맨 위 보기 재순환 — 27043 전 세계 물류");
            g = TlrSetup(ui, "spider-man", Form.Hero);
            TlrPlay(g, "01083");                                // 모킹버드 [[S.H.I.E.L.D.]]
            TlrFill(g, g.Deck, Zone.Deck, "01083", 2);
            TlrFill(g, g.Discard, Zone.Discard, "01083", 4);
            facedown0 = g.Active.FacedownEncounters.Count;
            // 덱 선택(내 덱=0), 이후 각 카드 "맨 위에 놓는다"(1), 순서 선택은 0
            ui.Chooser = p => p.Title.Contains("전 세계 물류 —") && p.Options.Count == 3 ? 1 : 0;
            new GlobalLogisticsHandler().ResolveEvent(CardSystem.Runtime(g), g.NewCard("27043"), null);
            Check(g.Deck.Count == 6 && g.Discard.Count == 0,
                "27043 플레이어 덱: 덱 2장이어도 4장을 봐서 전부 덱에 돌려놓음",
                $"deck={g.Deck.Count}, discard={g.Discard.Count}");
            Check(g.Active.FacedownEncounters.Count == facedown0 + 1,
                "27043 플레이어 덱: 재순환으로 뒷면 조우 카드 1장 받음");

            // ── 27043 전 세계 물류(조우 덱): 조우 덱 2장 + 조우 버린 더미 → 4장, 가속 토큰
            g = TlrSetup(ui, "spider-man", Form.Hero);
            TlrPlay(g, "01083");
            g.EncounterDeck.Clear(); g.EncounterDiscard.Clear();
            TlrFill(g, g.EncounterDeck, Zone.EncounterDeck, "01182", 2);
            TlrFill(g, g.EncounterDiscard, Zone.EncounterDiscard, "01182", 4);
            int accel0 = g.MainAccel;
            // 덱 선택에서 조우 덱(마지막), 각 카드 "맨 위에 놓는다"(1), 순서 선택은 0
            ui.Chooser = p =>
            {
                if (p.Options.Any(o => (o.Tag as string) == "encounter")) return p.Options.Count - 1;
                if (p.Title.Contains("전 세계 물류 —") && p.Options.Count == 3) return 1;
                return 0;
            };
            new GlobalLogisticsHandler().ResolveEvent(CardSystem.Runtime(g), g.NewCard("27043"), null);
            Check(g.EncounterDeck.Count == 6 && g.EncounterDiscard.Count == 0,
                "27043 조우 덱: 2장이어도 버린 더미를 섞어 4장을 봄",
                $"encDeck={g.EncounterDeck.Count}, encDiscard={g.EncounterDiscard.Count}");
            Check(g.MainAccel == accel0 + 1,
                "27043 조우 덱: 재순환으로 가속 토큰 1개",
                $"accel {accel0}->{g.MainAccel}");

            // ── 41023 엑스 벙커: 승리 영역 부가 음모 3장(X=3), 덱 1장 + 버린 더미
            Section("덱 맨 위 보기 재순환 — 41023 엑스 벙커");
            g = TlrSetup(ui, "cyclops", Form.AlterEgo);
            Card bunker = TlrPlay(g, "41023");
            g.VictoryDisplay.Clear();
            for (int i = 0; i < 3; i++) g.VictoryDisplay.Add(g.NewCard("01107"));
            // X = 승리 영역 부가 음모 수
            int x = g.W71VictorySideSchemeCount;
            TlrFill(g, g.Deck, Zone.Deck, "01083", 1);
            TlrFill(g, g.Discard, Zone.Discard, "01083", 4);
            facedown0 = g.Active.FacedownEncounters.Count;
            ui.Chooser = p => 0;
            g.W73XBunker(bunker);
            if (x == 3)
            {
                Check(g.Hand.Count == 1 && g.Deck.Count == 4 && g.Discard.Count == 0,
                    "41023: 덱 1장이어도 원래 맨 위 포함 3장을 봐서 1장 손에",
                    $"hand={g.Hand.Count}, deck={g.Deck.Count}, discard={g.Discard.Count}");
                Check(g.Active.FacedownEncounters.Count == facedown0 + 1,
                    "41023: 재순환으로 뒷면 조우 카드 1장 받음(종전 사전 합병 방식은 안 받았음)");
            }
            else
            {
                Check(false, "41023 테스트 전제: 승리 영역 부가 음모 3장", "x=" + x);
            }

            // ── 55066 즈작스 동료: 덱 2장 + 버린 더미의 [energy] 카드
            Section("덱 맨 위 보기 재순환 — 55066 즈작스 · W101 탐색 헬퍼");
            g = TlrSetup(ui, "spider-man", Form.Hero);
            Card zzzax = TlrPlay(g, "55066");
            TlrFill(g, g.Deck, Zone.Deck, "01083", 2);
            TlrFill(g, g.Discard, Zone.Discard, "01085", 4);    // 비상사태 [energy]
            facedown0 = g.Active.FacedownEncounters.Count;
            ui.Chooser = p => 0;
            g.W99ZzzaxAllyEnter(zzzax);
            Check(g.Hand.Any(c => c.Def.Code == "01085"),
                "55066: 덱 2장이어도 섞어 5장을 보고 [energy] 카드를 찾음",
                "hand=" + string.Join(",", g.Hand.Select(c => c.Def.Code)));
            Check(g.Active.FacedownEncounters.Count == facedown0 + 1 && g.Deck.Count == 5,
                "55066: 재순환 뒷면 조우 카드 + 나머지 덱으로",
                $"deck={g.Deck.Count}");

            // ── W101SearchTopToHand (56019 옐로재킷·56042 브라더 부두 공용)
            g = TlrSetup(ui, "spider-man", Form.Hero);
            TlrFill(g, g.Deck, Zone.Deck, "01083", 1);
            TlrFill(g, g.Discard, Zone.Discard, "01071", 4);
            facedown0 = g.Active.FacedownEncounters.Count;
            // 본 카드 전부가 선택지로 뜨므로 조건에 맞는(활성) 카드를 고른다.
            ui.Chooser = p => Math.Max(0, p.Options.FindIndex(o => o.Enabled));
            Card found = g.W101SearchTopToHand(g.Active, 3, c => c.Def.Code == "01071", "테스트 탐색", "56019");
            Check(found != null && g.Hand.Contains(found),
                "W101 탐색: 덱 1장이어도 섞어 3장을 보고 찾음");
            Check(g.Active.FacedownEncounters.Count == facedown0 + 1 && g.Deck.Count == 4,
                "W101 탐색: 재순환 뒷면 조우 카드 + 나머지 덱으로",
                $"deck={g.Deck.Count}");

            // ── W101 탐색: 조건에 맞는 카드가 없어도 본 카드는 보여 준다
            g = TlrSetup(ui, "spider-man", Form.Hero);
            TlrFill(g, g.Deck, Zone.Deck, "01083", 5);
            prompts0 = ui.Prompts.Count;
            ui.Chooser = p => -1;                               // [확인]
            found = g.W101SearchTopToHand(g.Active, 5, c => c.Def.Code == "01071", "테스트 탐색", "56019");
            ChoicePrompt w101Prompt = ui.Prompts.Skip(prompts0)
                .FirstOrDefault(p => p.Title == "테스트 탐색");
            Check(found == null && w101Prompt != null && w101Prompt.Options.Count == 5 &&
                  w101Prompt.Options.All(o => !o.Enabled) && w101Prompt.ForceCardChoice &&
                  w101Prompt.CancelLabel == "확인" && g.Deck.Count == 5 && g.Hand.Count == 0,
                "W101 탐색: 맞는 카드가 없어도 본 5장을 비활성 카드 창으로 보여 줌",
                w101Prompt == null ? "prompt 없음"
                    : $"options={w101Prompt.Options.Count}, force={w101Prompt.ForceCardChoice}, deck={g.Deck.Count}");

            // ── 34022 세레브로 사이오닉 전체 탐색: 덱 0장 + 버린 더미의 [[엑스맨]] 동료
            Section("덱 맨 위 보기 재순환 — 34022 세레브로 전체 탐색");
            g = TlrSetup(ui, "phoenix", Form.AlterEgo);
            Card cerebro = TlrPlay(g, "34022");
            TlrFill(g, g.Discard, Zone.Discard, "32002", 1);    // 섀도우캣 [[엑스맨]] 동료
            TlrFill(g, g.Discard, Zone.Discard, "01083", 3);
            facedown0 = g.Active.FacedownEncounters.Count;
            ui.Chooser = p => 0;
            g.ActivateCard(cerebro);
            Check(g.Hand.Any(c => c.Def.Code == "32002"),
                "34022: 덱이 비어 있으면 버린 더미를 섞어 전체 탐색",
                "hand=" + string.Join(",", g.Hand.Select(c => c.Def.Code)));
            Check(g.Active.FacedownEncounters.Count == facedown0 + 1 && g.Deck.Count == 3,
                "34022: 재순환 뒷면 조우 카드 + 나머지 덱 유지",
                $"deck={g.Deck.Count}");

            // ── 04053 불확실한 충성심: 히어로 형태에서 일상 전환 선택지가 뜬다
            Section("의무 일상 전환 — 04053 불확실한 충성심");
            g = TlrSetup(ui, "spider-woman", Form.Hero);
            Card obl = g.NewCard("04053");
            int threat0 = g.Threat;
            // 전환한다(0) → 제시카 드류 소진 제거(0)
            ui.Chooser = p => 0;
            bool handled = CardSystem.TryObligation(g, obl, "wave2");
            Check(handled && g.Form == Form.AlterEgo,
                "04053: 히어로 형태에서 일상 형태 전환 선택지가 뜸",
                "form=" + g.Form);
            Check(obl.Zone == Zone.Removed && g.Identity.Exhausted,
                "04053: 전환 뒤 제시카 드류 소진 → 게임에서 제거",
                "zone=" + obl.Zone);
            Check(g.Threat == threat0,
                "04053: 위협 선택지를 고르지 않았으므로 위협 증가 없음");

            // 전환 거부 → 위협 3 + 버림
            g = TlrSetup(ui, "spider-woman", Form.Hero);
            obl = g.NewCard("04053");
            threat0 = g.Threat;
            ui.Chooser = p => p.Options.Count - 1;   // 유지한다 → 위협 선택지
            CardSystem.TryObligation(g, obl, "wave2");
            Check(g.Form == Form.Hero && obl.Zone == Zone.EncounterDiscard,
                "04053: 전환 거부 시 히어로 형태 유지 + 의무 버림",
                "form=" + g.Form + ", zone=" + obl.Zone);
            Check(g.Threat == threat0 + 3,
                "04053: 메인 음모 위협 +3",
                "threat=" + g.Threat);
        }
    }
}
