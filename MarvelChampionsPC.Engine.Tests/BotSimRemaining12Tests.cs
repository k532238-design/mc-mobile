using System.Linq;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>
    /// 봇 시뮬레이션 전 조합 재실행 잔여 이상 12건 회귀 테스트.
    /// ① 코스믹 존재 부스트 유실 ② 로버트 켈리 중복 ③ 포로 부착물 중복
    /// ④ 미스테리오 버린더미 오염 ⑤ 갬빗 길드 아머(드론 원본) 유실
    /// </summary>
    public static partial class Program
    {
        private static void BotSimRemaining12(StubUi ui)
        {
            Game g;
            ui.Chooser = p => 0;

            // ── ① 코스믹 존재가 부스트로 뽑히면 조우 버린 더미로 간다
            Section("봇 잔여 ① 코스믹 존재 부스트 — 유실 없음");
            g = NewSetup(ui, "ebony_maw", Difficulty.Normal, "black_order", "adam-warlock");
            g.Form = Form.Hero;
            Card cosmic = GiveCard(g, "21042");
            g.PlayCard(cosmic);   // 조우 덱에 섞어 넣는다 (Zone=EncounterDeck)
            g.EncounterDeck.Remove(cosmic);
            g.EncounterDeck.Insert(0, cosmic);
            g.DrawBoostCards(1, "테스트", BoostKind.Attack, 0);
            g.ResolveBoostEffects(false);
            Check(g.EncounterDiscard.Count(c => ReferenceEquals(c, cosmic)) == 1,
                "① 인비트위너 부스트: 조우 버린 더미에 정확히 1장");
            Check(BsrCountEverywhere(g, cosmic) == 1,
                "① 인비트위너 부스트: 카드가 정확히 한 곳에만 있음",
                BsrCountEverywhere(g, cosmic).ToString());

            // 부스트 능력이 취소돼도 부스트 카드는 버려진다.
            Card boostTop = g.EncounterDeck[0];
            g.DrawBoostCards(1, "테스트", BoostKind.Attack, 0);
            g.CancelBoostAbility = true;
            g.ResolveBoostEffects(false);
            Check(g.EncounterDiscard.Contains(boostTop) || g.Play.Contains(boostTop) ||
                  g.Minions.Contains(boostTop) || g.EncounterDeck.Contains(boostTop),
                "① 부스트 취소: 부스트 카드가 어느 구역엔가 남아 있음");

            // ── ② 로버트 켈리 — 붙은 동안 조종 불가, 격파 시 한 곳에만
            Section("봇 잔여 ② 로버트 켈리 — 조종 전 대상 불가·복제 없음");
            g = NewSetup(ui, "sabretooth", Difficulty.Expert, "brotherhood", "magneto");
            g.Form = Form.Hero;
            Card kelly = g.W6RobertKelly;
            Check(kelly != null && kelly.Host != null, "② 셋업: 켈리가 의원 찾기에 붙어 있음");
            g.AllyThwart(kelly);
            Check(!kelly.Exhausted, "② 붙은 켈리는 기본 저지를 할 수 없음");
            int dmgBefore = g.Identity.Damage;
            g.W84NobleSacrifice();   // 고귀한 희생 — 조종하는 동료가 켈리뿐이면 대상 없음
            Check(kelly.Host != null && g.AllPlay.Contains(kelly) && g.Identity.Damage == dmgBefore,
                "② 고귀한 희생: 붙은 켈리를 버릴 수 없음");
            Card beguiled = g.NewCard("25031");
            beguiled.Zone = Zone.EncounterDeck;
            g.ResolveEncounter(beguiled);   // 매혹 — 붙은 켈리는 대상이 아니다
            Check(!g.Minions.Contains(kelly) && kelly.Host != null,
                "② 매혹: 붙은 켈리가 하수인이 되지 않음");
            Card findScheme = g.SideSchemes.First(s => s.Def.Code == "32065a");
            g.CompleteSideSchemePublic(findScheme);
            Check(g.AllPlay.Count(c => ReferenceEquals(c, kelly)) == 1 &&
                  !g.EncounterDiscard.Contains(kelly) && kelly.Host == null,
                "② 의원 찾기 격파: 켈리가 플레이 영역에만 1장");
            Check(BsrCountEverywhere(g, kelly) == 1,
                "② 의원 찾기 격파: 켈리가 정확히 한 곳에만 있음",
                BsrCountEverywhere(g, kelly).ToString());

            // 켈리가 버려지면 즉시 패배한다 (되살아나지 않는다).
            g = NewSetup(ui, "sabretooth", Difficulty.Expert, "brotherhood", "magneto");
            g.Form = Form.Hero;
            g.DiscardPlayerCard(g.W6RobertKelly);
            Check(g.GameEnded && !g.PlayerWon,
                "② 켈리 버려짐: 플레이를 떠나 즉시 패배");

            // ── ③ 포로/끼워진 동료 — 뒷면이라 능력 사용 불가
            Section("봇 잔여 ③ 포로 부착물 — 뒷면 능력 발동 없음");
            g = NewSetup(ui, "zola", Difficulty.Expert, "hydra_patrol", "she-hulk");
            g.Form = Form.Hero;
            Card prison = BsrCard(g, "04122", Zone.Play, g.SideSchemes);
            prison.Threat = 4;
            Card hellcat = g.NewCard("01020");
            hellcat.Zone = Zone.Play;
            hellcat.FaceDown = true;
            hellcat.Host = prison;
            hellcat.Owner = g.Active;
            prison.Attachments.Add(hellcat);
            g.ActivateCard(hellcat);
            Check(prison.Attachments.Contains(hellcat) && !g.Hand.Contains(hellcat),
                "③ 헬캣: 하이드라 감옥 아래에서 손으로 돌아오지 않음");
            Check(BsrCountEverywhere(g, hellcat) == 1,
                "③ 헬캣: 정확히 한 곳에만 있음");

            g = NewSetup(ui, "black_widow_villain", Difficulty.Expert, "aim_abduction", "x23");
            g.Form = Form.Hero;
            Card abduct = BsrCard(g, "50081", Zone.Play, g.SideSchemes);
            abduct.Threat = 2;
            Card boom = BsrCard(g, "43013", Zone.Play, g.Play);
            g.W92TuckAllyUnderAbduct(boom, abduct);
            Check(boom.FaceDown && abduct.Attachments.Contains(boom) && !g.Play.Contains(boom),
                "③ 붐붐: 초인 유괴 아래 뒷면으로 끼워짐");
            g.ActivateCard(boom);
            Check(abduct.Attachments.Contains(boom) && !g.Discard.Contains(boom),
                "③ 붐붐: 끼워진 채 폭발 행동이 발동하지 않음");
            Check(BsrCountEverywhere(g, boom) == 1,
                "③ 붐붐: 정확히 한 곳에만 있음");
            g.W92AbductDefeated(abduct);
            Check(g.Play.Contains(boom) && !boom.FaceDown && BsrCountEverywhere(g, boom) == 1,
                "③ 초인 유괴 격파: 붐붐이 앞면으로 플레이 영역에 복귀");

            // ── ④ 미스테리오 — 비숍 에너지 흡수가 거울의 미로를 우회하지 않는다
            Section("봇 잔여 ④ 미스테리오 — 에너지 흡수 미로 난입");
            g = NewSetup(ui, "mysterio", Difficulty.Expert, "goblin_gear", "bishop");
            g.Form = Form.Hero;
            g.MainScheme = g.NewCard("27087");
            g.MainScheme.Zone = Zone.Play;
            g.Deck.Clear(); g.Discard.Clear();
            Card illusion = BsrCard(g, "27091", Zone.Deck, g.Deck);
            BsrCard(g, "01083", Zone.Deck, g.Deck);
            BsrCard(g, "01083", Zone.Deck, g.Deck);
            int facedown0 = g.Active.FacedownEncounters.Count;
            g.W82ResolveEnergyAbsorption(g.Active, 1);
            Check(g.Active.FacedownEncounters.Contains(illusion) &&
                  g.Active.FacedownEncounters.Count == facedown0 + 1,
                "④ 에너지 흡수: 덱 위 조우 카드가 뒷면 조우 카드로 전환됨");
            Check(!g.Discard.Contains(illusion),
                "④ 에너지 흡수: 조우 카드가 버린 더미로 직접 가지 않음");

            // ── ⑤ 드론 원본 — 카드 사용 취소 롤백이 원본 연결까지 되돌린다
            Section("봇 잔여 ⑤ 드론 원본 — 취소 롤백 유실 없음");
            g = NewSetup(ui, "ultron", Difficulty.Normal, "under_attack", "gambit");
            g.Form = Form.Hero;
            g.Minions.Clear();
            Card armor = g.NewCard("37005");
            armor.Zone = Zone.Deck;
            armor.Owner = g.Active;
            g.Deck.Insert(0, armor);
            Card drone = g.PutDroneIntoPlay("테스트");
            Check(drone != null && ReferenceEquals(drone.Origin, armor),
                "⑤ 드론: 원본 카드가 길드 아머");
            Card flush = GiveCard(g, "37007");   // 로열 플러시
            int targetPicks = 0;
            ui.Chooser = p =>
            {
                if (p.Title != null && p.Title.Contains("로열 플러시"))
                {
                    targetPicks++;
                    return targetPicks >= 2 ? -1 : 0;   // 2번째 피해 대상에서 취소
                }
                return 0;
            };
            g.PlayCard(flush);
            ui.Chooser = p => 0;
            Check(g.Minions.Contains(drone) && ReferenceEquals(drone.Origin, armor),
                "⑤ 취소 롤백: 드론과 원본 카드 연결이 복원됨");
            Check(!g.Discard.Contains(armor),
                "⑤ 취소 롤백: 원본 카드가 버린 더미에 중복으로 남지 않음");
        }
    }
}
