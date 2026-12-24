using System;
using System.Collections.Generic;
using System.Linq;
using MarvelChampionsPC.Engine;
using MarvelChampionsPC.Engine.Cards;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>전수조사 구간18 킵(2026-12-24): E1~E7 + P1~P4.</summary>
    public static partial class Program
    {
        private static void CoreAuditSection18Keep20261224(StubUi ui)
        {
            Section("전수조사 구간18 킵 (2026-12-24)");
            ui.MultiChooser = null; ui.PayOverride = null;
            ui.Chooser = p => 0;

            // E5 부스트 아이콘 데이터
            Check(CardDatabase.All["19026"].Boost == 2 && CardDatabase.All["19027"].Boost == 3 &&
                  CardDatabase.All["19028"].Boost == 1 && CardDatabase.All["19029"].Boost == 2,
                "E5 드랙스 네메시스 부스트 아이콘 2/3/1/2");
            // E6 아무 플레이어 조종 목록
            Check(Game.AnyPlayerControlCodes.Contains("20021") && Game.AnyPlayerControlCodes.Contains("20029"),
                "E6 사이드 홀스터·승무원 숙소 아무 플레이어 조종 등록");
            // 번역
            Check(CardDatabase.All["20016"].Text.Contains("당신은 뒷면 조우 카드 1장을 받습니다"),
                "번역 20016 당신 기준");
            Check(CardDatabase.All["19027"].Text.Contains("네메시스 하수인") &&
                  CardDatabase.All["20025"].Text.Contains("네메시스 하수인"),
                "번역 19027·20025 네메시스 표기");

            // E4 정의의 힘 — 공용 성향 자원 경로로 정의 카드 비용에서 2배
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "venom", 18);
                g.TestAddToHand("20014");
                var opts = g.BuildPaymentOptions(g.NewCard("01058")); // 정의 동료
                var o = opts.FirstOrDefault(x => x.Card != null && x.Card.Def.Code == "20014");
                Check(o != null && o.Value == 2, "E4 정의의 힘 정의 카드 비용에서 자원 2",
                    o == null ? "없음" : o.Value.ToString());
            }

            // E3 플라스마 권총 마지막 충전 사용 시 버림
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "venom", 18);
                g.ChangeHeroForm(false);
                Card gun = g.NewCard("20022"); gun.Zone = Zone.Play; gun.Counters = 1; g.Play.Add(gun);
                int hp = g.Villain.MaxHp - g.Villain.Damage;
                g.ActivateCard(gun);
                Check(g.Villain.MaxHp - g.Villain.Damage == hp - 1 && !g.Play.Contains(gun),
                    "E3 플라스마 권총 마지막 카운터 뒤 버림",
                    (g.Villain.MaxHp - g.Villain.Damage).ToString());
            }

            // P1 어서 타 — 전 플레이어에게 할인
            {
                Game g = NewDuo(ui, "rhino", Difficulty.Normal, "bomb_scare", "venom", "spider-man");
                g.TestFreePlay = true; g.ChangeHeroForm(false);
                Card ev = g.TestAddToHand("20027");
                g.PlayCard(ev);
                Check(g.Players.All(p => p.NextAllyDiscount == 2),
                    "P1 어서 타 전 플레이어 다음 동료 할인",
                    string.Join(",", g.Players.Select(p => p.NextAllyDiscount)));
            }

            // P3 맨티스 대상 취소 — 비용 없이 중단
            {
                Game g = NewDuo(ui, "rhino", Difficulty.Normal, "bomb_scare", "drax", "spider-man");
                Card mantis = g.NewCard("19002"); mantis.Zone = Zone.Play; g.Play.Add(mantis);
                ui.Chooser = p => p.Title != null && p.Title.StartsWith("맨티스") ? -1 : 0;
                g.ActivateCard(mantis);
                Check(!mantis.Exhausted && mantis.Damage == 0, "P3 맨티스 취소 시 소진·피해 없음");
                ui.Chooser = p => 0;
            }
        }
    }
}
