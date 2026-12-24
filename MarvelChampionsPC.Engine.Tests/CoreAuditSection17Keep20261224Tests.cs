using System;
using System.Collections.Generic;
using System.Linq;
using MarvelChampionsPC.Engine;
using MarvelChampionsPC.Engine.Cards;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>전수조사 구간17 킵(2026-12-24): E1~E7 + P1·P2·P4·P5·P6·P7·P9 (P3·P8 제외).</summary>
    public static partial class Program
    {
        private static void CoreAuditSection17Keep20261224(StubUi ui)
        {
            Section("전수조사 구간17 킵 (2026-12-24)");
            ui.MultiChooser = null; ui.PayOverride = null;
            ui.Chooser = p => 0;

            // E1 장착 표
            Check(CardLookup.HasHostPick("17019") && CardLookup.HasHostPick("18030"),
                "E1 레이저 블래스터·통신 이식 장치 장착 대상 표 등록");

            // E7 재판 지휘의 힘
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "star-lord", 17);
                foreach (string code in new[] { "01072", "03018", "04019", "45019", "17018" })
                {
                    Card c = g.NewCard(code);
                    var opts = new List<ResourceOption> {
                        new ResourceOption { Source = "hand", Card = c, Type = "wild", Value = 1 } };
                    g.W5FDoubleWildForPlaying(opts, g.NewCard("17016")); // 지휘 성향
                    Check(opts[0].Value == 2, $"E7 지휘의 힘 재판 {code} 자원 2배", opts[0].Value.ToString());
                }
            }

            // E4 기교 대상 취소 — 공격 이벤트 피해 유지
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "gamora", 17);
                g.TestFreePlay = true; g.ChangeHeroForm(false);
                int hp = g.Villain.MaxHp - g.Villain.Damage;
                ui.Chooser = p =>
                {
                    if (p.Title == "기교") return 0;
                    if (p.Title == "음모 선택") return -1;
                    return 0;
                };
                Card ev = g.TestAddToHand("18003"); // 곡예 동작 피해 2
                g.PlayCard(ev);
                Check(g.Villain.MaxHp - g.Villain.Damage == hp - 2,
                    "E4 기교 대상 취소해도 공격 이벤트 피해 유지",
                    (g.Villain.MaxHp - g.Villain.Damage).ToString());
            }

            // E5 공중 우위 한 명만 골라 중단
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "star-lord", 17);
                g.TestFreePlay = true; g.ChangeHeroForm(false);
                g.StarLordDiscountUsed = true; g.AerialTemp = true;
                Card ally = g.NewCard("17013"); ally.Zone = Zone.Play; g.Play.Add(ally);
                ally.GrantedTraits.Add("Aerial");
                int hp = g.Villain.MaxHp - g.Villain.Damage;
                int picks = 0;
                ui.Chooser = p => p.Title != null && p.Title.StartsWith("공중 우위") ? (picks++ == 0 ? 0 : -1) : 0;
                Card ev = g.TestAddToHand("17014");
                g.PlayCard(ev);
                Check(g.Villain.MaxHp - g.Villain.Damage == hp - 3,
                    "E5 공중 우위 1명만 골라 중단해도 피해 유지",
                    (g.Villain.MaxHp - g.Villain.Damage).ToString());
            }

            // E6 민첩한 비행 1만 제거하고 중단
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "star-lord", 17);
                g.TestFreePlay = true; g.ChangeHeroForm(false);
                g.StarLordDiscountUsed = true; g.AerialTemp = true;
                g.Threat = 5;
                int picks = 0;
                ui.Chooser = p =>
                {
                    if (p.Title == "음모 선택") return picks++ == 0 ? 0 : -1;
                    if (p.Title == "민첩한 비행") return 0; // 위협 1 제거
                    return 0;
                };
                Card ev = g.TestAddToHand("17029");
                g.PlayCard(ev);
                Check(g.Threat == 4, "E6 민첩한 비행 총 5까지 — 1만 제거하고 중단", g.Threat.ToString());
            }

            // P6 준비하라 취소 롤백
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "star-lord", 17);
                g.TestFreePlay = true; g.ChangeHeroForm(false);
                g.StarLordDiscountUsed = true;
                foreach (string code in new[] { "17002", "17013" })
                { Card a = g.NewCard(code); a.Zone = Zone.Play; a.Exhausted = true; g.Play.Add(a); }
                ui.Chooser = p => p.Title != null && p.Title.StartsWith("준비하라") ? -1 : 0;
                Card ev = g.TestAddToHand("17016");
                g.PlayCard(ev);
                Check(g.Hand.Contains(ev), "P6 준비하라 대상 취소 시 카드 손으로 롤백");
            }

            // 번역·데이터
            Check(CardDatabase.All["17013"].TextEn.Contains("(Ranged attacks ignore retaliate.)"),
                "번역 17013 textEn 괄호 복원");
            Check(!CardDatabase.All["18027"].TextEn.Contains(")</i>)."),
                "번역 18027 textEn 닫는 괄호 중복 제거");
            Check(CardDatabase.All["17026"].Text.Contains("네메시스 하수인") &&
                  CardDatabase.All["18026"].Text.Contains("네메시스 하수인"),
                "번역 17026·18026 네메시스 표기");
            ui.Chooser = p => 0;
        }
    }
}
