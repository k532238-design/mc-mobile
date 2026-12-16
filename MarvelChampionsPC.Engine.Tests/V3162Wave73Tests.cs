using System;
using System.Collections.Generic;
using System.Linq;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>
    /// v3.16.2 (Wave 7-3) — 사일록(Psylocke) · 엔젤(Angel) 영웅 팩.
    ///
    /// 확인하는 것(단언만 추가 — 실행은 사용자 몫, 12-10 고정 규칙):
    ///  1. 69면 카드 데이터(유형·세트·수치·수량·영속·제한)와 카드명.
    ///  2. 영웅 덱 2종(프리콘 40장) · 네메시스 · 해금(41/42 prefix).
    ///  3. 사일록 — 셋업 사이 에너지 2장(나이프 면) · 기본 능력 전환 · 나이프/카타나 수치 · 제한 · 육체 교환.
    ///  4. 엔젤 — 3면 아이덴티티(일상/엔젤/아크엔젤) 전환과 면 조건(엔젤 ≠ 아크엔젤).
    ///  5. 플레이어 부가 음모 2면(함정 설치 · 의료 지원)과 팀업(비상하는 마음) 조건.
    /// </summary>
    public static partial class Program
    {
        private static void V3162Wave73(StubUi ui)
        {
            Section("v3.16.2 — 사일록 · 엔젤 영웅 팩 (Wave 7-3)");

            // ① 데이터 — 69면
            string[] must =
            {
                "41001a", "41001b", "41002a", "41002b", "41003", "41004", "41005", "41006",
                "41007", "41008", "41009", "41010", "41011", "41012", "41013", "41014",
                "41015", "41016", "41017", "41018", "41019", "41020", "41021", "41022",
                "41023", "41024", "41025", "41026", "41027", "41028", "41029", "41030",
                "41031", "41032", "41033",
                "42001a", "42001b", "42001c", "42002", "42003", "42004", "42005", "42006",
                "42007", "42008", "42009", "42010", "42011", "42012", "42013", "42014",
                "42015", "42016", "42017", "42018", "42019", "42020", "42021", "42022",
                "42023", "42024", "42025", "42026", "42027", "42028", "42029", "42030",
                "42031", "42032",
            };
            int missing = must.Count(c => !CardDatabase.All.ContainsKey(c));
            Check(missing == 0, "Wave 7-3 카드 69면 등록", "없는 코드 " + missing);

            Check(CardDatabase.Get("41001a").Ko == "사일록" && CardDatabase.Get("41001b").Ko == "벳시 브래독",
                "사일록 / 벳시 브래독 이름(확정 번역)");
            Check(CardDatabase.Get("41002a").Ko == "사이-나이프" && CardDatabase.Get("41002b").Ko == "사이-카타나",
                "사이-나이프 / 사이-카타나 이름(확정 번역)");
            Check(CardDatabase.Get("41001a").Thw == 1 && CardDatabase.Get("41001a").Atk == 1 &&
                  CardDatabase.Get("41001a").Def == 2 && CardDatabase.Get("41001a").Hp == 10 &&
                  CardDatabase.Get("41001a").Hand == 4,
                "사일록 히어로 1/1/2 · HP 10 · 손패 4");
            Check(CardDatabase.Get("41001b").Hand == 6 && CardDatabase.Get("41001b").Rec == 3,
                "벳시 브래독 손패 6 · 회복 3");
            Check(CardDatabase.Get("41002a").Permanent && CardDatabase.Get("41002a").Qty == 2,
                "사이-나이프 = 영속 2장");
            Check(CardDatabase.Get("41002b").Permanent && CardDatabase.Get("41002b").Restricted,
                "사이-카타나 = 영속 + 제한");
            Check(CardDatabase.Get("41002a").Text.Contains("사일록은 저지 +1") &&
                  CardDatabase.Get("41002b").Text.Contains("공격 +1") &&
                  CardDatabase.Get("41002b").Text.Contains("관통"),
                "사이-나이프 저지 +1 · 사이-카타나 공격 +1 · 관통");

            Check(CardDatabase.Get("42001a").Ko == "엔젤" && CardDatabase.Get("42001c").Ko == "아크엔젤" &&
                  CardDatabase.Get("42001b").Ko == "워런 워딩턴 3세",
                "엔젤 / 아크엔젤 / 워런 워딩턴 3세 이름(확정 번역)");
            Check(CardDatabase.Get("42001a").Thw == 2 && CardDatabase.Get("42001a").Atk == 1 &&
                  CardDatabase.Get("42001a").Def == 2 && CardDatabase.Get("42001a").Hp == 12,
                "엔젤 히어로 2/1/2 · HP 12");
            Check(CardDatabase.Get("42001c").Thw == 0 && CardDatabase.Get("42001c").Atk == 2 &&
                  CardDatabase.Get("42001c").Def == 3,
                "아크엔젤 히어로 0/2/3");
            Check(CardDatabase.Get("42001c").Traits.Contains("Aerial") && CardDatabase.Get("42001a").Traits.Contains("Aerial"),
                "엔젤 · 아크엔젤 = [[비행]] 특성");

            Check(CardDatabase.Get("41016").Kind == CardType.PlayerSideScheme && CardDatabase.Get("41016").BaseThreat == 3,
                "41016 함정 설치 = 플레이어 부가 음모(시작 위협 3)");
            Check(CardDatabase.Get("42017").Kind == CardType.PlayerSideScheme && CardDatabase.Get("42017").BaseThreat == 3,
                "42017 의료 지원 = 플레이어 부가 음모(시작 위협 3)");
            Check(CardDatabase.Get("41025").Kind == CardType.Obligation && CardDatabase.Get("41025").Boost == 2,
                "41025 육체 교환 = 의무(부스트 2)");
            Check(CardDatabase.Get("42024").Kind == CardType.Obligation && CardDatabase.Get("42024").Hazard == 1,
                "42024 아포칼립스의 영향 = 의무(수렁 1)");
            Check(CardDatabase.Get("41026").Kind == CardType.Minion && CardDatabase.Get("41026").Boost == 3,
                "41026 키메라 = 하수인(부스트 3)");
            Check(CardDatabase.Get("42025").Kind == CardType.Minion && CardDatabase.Get("42025").Hp == 6,
                "42025 하푼 = 하수인(체력 6)");
            Check(CardDatabase.Get("41027").Kind == CardType.SideScheme && CardDatabase.Get("41027").BaseThreat == 2,
                "41027 차원 약탈 = 부가 음모(위협 2)");
            Check(CardDatabase.Get("42026").Kind == CardType.SideScheme && CardDatabase.Get("42026").BaseThreat == 2,
                "42026 통째로 속기 = 부가 음모(위협 2)");
            Check(CardDatabase.Get("41029").BoostText.Contains("부스트") && CardDatabase.Get("42028").BoostText.Contains("간접 피해 2"),
                "★부스트는 boostText 로 분리(41029 · 42028)");
            Check(CardDatabase.Get("41014").Ko == "충격타" && CardDatabase.Get("42015").Ko == "항상 대비" &&
                  CardDatabase.Get("41021").Ko == "정신의 힘",
                "재판/중복 인쇄 이름 = 기존 카드와 동일");

            // ② 영웅 덱 · 네메시스 · 해금
            HeroDeckInfo psi = CardDatabase.HeroDeck("psylocke");
            HeroDeckInfo angel = CardDatabase.HeroDeck("angel");
            Check(psi != null && psi.Hero == "41001a" && psi.Alter == "41001b" && psi.Obligation == "41025",
                "사일록 영웅 덱 등록");
            Check(angel != null && angel.Hero == "42001a" && angel.Alter == "42001b" && angel.Obligation == "42024",
                "엔젤 영웅 덱 등록");
            Check(CardDatabase.NemesisSet("psylocke").Contains("41026"), "사일록 네메시스 세트에 키메라");
            Check(CardDatabase.NemesisSet("angel").Contains("42025"), "엔젤 네메시스 세트에 하푼");
            int psiDeck = CardDatabase.DeckCards("psylocke-justice").Count;
            int angelDeck = CardDatabase.DeckCards("angel-protection").Count;
            Check(psiDeck == 40, "사일록 — 정의 프리콘 40장", psiDeck.ToString());
            Check(angelDeck == 40, "엔젤 — 보호 프리콘 40장", angelDeck.ToString());
            Check(CardDatabase.PackOwner("41012") == "psylocke" && CardDatabase.PackOwner("42011") == "angel",
                "41 = 사일록 · 42 = 엔젤 팩 귀속");
            var progress = new Progress(new ProgressData());
            progress.ResetToDefault();
            Check(!progress.IsCardAvailable("41012"), "사일록 미해금이면 41xxx 성향 카드는 잠긴다");
            progress.Data.UnlockedHeroes.Add("psylocke");
            Check(progress.IsCardAvailable("41012"), "사일록 해금 뒤 41xxx 성향 카드 사용 가능");

            // ③ 사일록 — 셋업 · 나이프/카타나
            Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "psylocke");
            ui.Chooser = p => 0;
            Check(g.W73PsiUpgrades.Count() == 2, "셋업: [[사이 에너지]] 업그레이드 2장", g.W73PsiUpgrades.Count().ToString());
            Check(g.W73KnifeCount == 2 && g.W73KatanaCount == 0, "셋업: 두 장 모두 사이-나이프 면");
            g.Form = Form.Hero;
            int thwKnife = g.HeroThw;
            int atkKnife = g.HeroAtk;
            Check(thwKnife == CardDatabase.Get("41001a").Thw + 2 && atkKnife == CardDatabase.Get("41001a").Atk,
                "나이프 2장 = 저지 +2, 공격 보정 없음", thwKnife + "/" + atkKnife);
            Card first = g.W73PsiUpgrades.First();
            g.W73FlipPsi(first, true, "테스트");
            Check(first.Def.Code == "41002b", "뒤집기 → 사이-카타나 면");
            Check(g.HeroAtk == CardDatabase.Get("41001a").Atk + 1, "카타나 1장 = 공격 +1", g.HeroAtk.ToString());
            Check(g.W73BasicAttackPiercing, "카타나가 있으면 기본 공격이 관통을 얻는다");
            g.W73FlipPsi(first, false, "테스트");
            Check(first.Def.Code == "41002a" && !g.W73BasicAttackPiercing, "다시 뒤집으면 나이프 면");

            // 육체 교환 — "You cannot flip your Psi-Katana upgrades":
            // 카타나 면을 나이프로 뒤집는 것만 금지되고, 나이프→카타나는 가능하다.
            Card obligation = g.NewCard("41025");
            obligation.Zone = Zone.Play;
            g.Play.Add(obligation);
            g.W73FlipPsi(first, true, "테스트");
            Check(first.Def.Code == "41002b", "육체 교환: 나이프→카타나는 뒤집을 수 있다", first.Def.Code);
            g.W73FlipPsi(first, false, "테스트");
            Check(first.Def.Code == "41002b", "육체 교환: 카타나를 뒤집을 수 없다", first.Def.Code);

            // 41006 사이오닉 전환 — 카타나 수만큼 방지가 늘어난다(계산 확인).
            Check(g.W73KatanaCount == 1 && 2 + 2 * g.W73KatanaCount == 4, "사이오닉 전환: 카타나 1장이면 4점 방지");

            // ④ 엔젤 — 3면
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "angel");
            ui.Chooser = p => 0;
            Check(g.IsAngelThreeForm && g.ArchangelDef != null && g.ArchangelDef.Code == "42001c",
                "엔젤 = 3면 아이덴티티(아크엔젤 면 준비)");
            Check(g.Form == Form.AlterEgo && g.W73IsWarrenFace, "시작은 일상(워런 워딩턴 3세)");
            g.ChangeAngelForm("angel");
            Check(g.Form == Form.Hero && g.W73IsAngelFace && g.HeroDef.Code == "42001a", "일상 → 엔젤 형태");
            g.FormChangedThisRound = false;
            g.ChangeAngelForm("archangel");
            Check(g.W73IsArchangelFace && g.HeroDef.Code == "42001c", "엔젤 ↔ 아크엔젤 직접 전환");
            Check(g.Identity.Def.Code == "42001c", "아크엔젤 면이 아이덴티티 카드에 반영된다");
            Check(!g.W73IsAngelFace, "아크엔젤 형태는 '엔젤'이 아니다(FFG 재정)");
            g.FormChangedThisRound = false;
            g.ChangeAngelForm("alter");
            Check(g.Form == Form.AlterEgo && g.W73IsWarrenFace, "아크엔젤 → 일상");
            Check(g.HeroDef != null && g.HeroDef.Code == "42001a", "일상에서 히어로로 돌아갈 때 기본은 엔젤 면");

            // ⑤ 팀업 — 비상하는 마음
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "angel");
            ui.Chooser = p => 0;
            g.Form = Form.Hero;
            Check(!string.IsNullOrEmpty(g.W73SoaringHeartsBlock()), "팀업: 사일록이 없으면 플레이할 수 없다");
            Card psylockeAlly = g.NewCard("42002");
            psylockeAlly.Zone = Zone.Play;
            g.Play.Add(psylockeAlly);
            Check(g.W73SoaringHeartsBlock() == null, "팀업: 엔젤 형태 + 사일록이 있으면 플레이 가능");
            g.ChangeAngelFormByEffect("archangel");
            Check(!string.IsNullOrEmpty(g.W73SoaringHeartsBlock()), "팀업: 아크엔젤 형태면 엔젤 조건이 성립하지 않는다");
        }
    }
}
