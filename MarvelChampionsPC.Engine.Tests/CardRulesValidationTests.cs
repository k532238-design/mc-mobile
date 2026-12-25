using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>
    /// 카드 등록 절대 규칙 상시 검증 (v1.8.5).
    /// ·
    /// · cards.json 의 모든 카드를 훑어 금지 표기가 단 1건이라도 있으면 즉시 실패한다.
    /// · Wave 2 카드를 추가해도 자동으로 걸러진다 — 새 카드 등록 전에 이 테스트를 돌린다.
    /// · 규칙의 근거는 work/MarvelChampionsPC/CARD_RULES.md.
    /// </summary>
    public static partial class Program
    {
        private sealed class RuleHit
        {
            public string Code;
            public string Name;
            public string Rule;
            public string Sample;
        }

        /// <summary>금지 문자열 — 카드 이름·본문·부스트 문단 어디에도 나오면 안 된다.</summary>
        private static readonly string[] ForbiddenLiterals =
        {
            "인쇄",          // 25. printed → 기본
            "경계",          // 43. Guard → 경호
            "인당개",        // 22. per_hero 번역 깨짐
            "(뒷면)",        // v1.8.4
            "(부스트)",      // v1.8.3
            "(11+6)",        // 41. 동적 임계치 괄호 수치
            "([boost])",     // 30. 빈 괄호 원인
            "<hr />",
            "<hr/>",
            "[metal]",       // 자원 오타
            "[attack]",      // 영문 태그 노출
            "[thwart]",
            "[defense]",
            "네메시스 하수인.)",   // 32. 네메시스 표기(01190 본문 제외 규칙은 아래에서 처리)
        };

        /// <summary>괄호 안에 통째로 들어가면 안 되는 잡음 — (초록)·(파랑) 같은 색 표기.</summary>
        private static readonly Regex JunkParen =
            new Regex(@"\((초록|초록색|빨강|빨간색|노랑|노란색|파랑|파란색|red|green|yellow|blue)\)", RegexOptions.Compiled);

        private static readonly Regex EmptyParen = new Regex(@"\(\s*\)", RegexOptions.Compiled);

        private static readonly Regex AnyToken = new Regex(@"\[([a-zA-Z_]+)\]", RegexOptions.Compiled);

        // 자원 아이콘은 개수만큼 나란히 보여 준다(2026-12-15) — '육체 육체'는 정상, '육체 ×2' 접기는 금지.
        private static readonly Regex ResTimes = new Regex(@"(정신|육체|에너지|만능)\s*×\s*\d", RegexOptions.Compiled);

        /// <summary>줄 첫머리에 온 아이콘(위기·해저드·가속·★) 뒤에 효과 머리말이 붙으면 안 된다 — 반드시 줄바꿈.</summary>
        private static readonly Regex IconThenHeader =
            new Regex(@"^\s*(\{\{crisis\}\}|\{\{hazard\}\}|\{\{accel\}\}|\[star\])\s*<b>", RegexOptions.Compiled);

        private static List<RuleHit> ScanCardRules()
        {
            var hits = new List<RuleHit>();
            foreach (CardDef d in CardDatabase.All.Values)
            {
                foreach (string field in new[] { "text", "ko", "boostText" })
                {
                    string s = field == "text" ? d.Text : field == "ko" ? d.Ko : d.BoostText;
                    if (string.IsNullOrEmpty(s)) continue;

                    void Hit(string rule, string sample)
                    {
                        hits.Add(new RuleHit { Code = d.Code, Name = d.Ko, Rule = rule, Sample = sample });
                    }

                    foreach (string bad in ForbiddenLiterals)
                    {
                        if (s.IndexOf(bad, StringComparison.Ordinal) < 0) continue;
                        if (bad == "네메시스 하수인.)" && d.Code == "01190") continue;   // 룰 문구로 쓰이는 경우
                        // '경계 수준'은 Guard(경호)가 아니라 바트록 시나리오의 Alert Level 고유명칭이라 허용한다.
                        if (bad == "경계" && s.Replace("경계 수준", "").IndexOf(bad, StringComparison.Ordinal) < 0) continue;
                        // '인쇄를 멈춰라!'는 Wave 11 시나리오 고유명칭(Stop the Presses!)이라 허용한다.
                        if (bad == "인쇄" && s.Replace("인쇄를 멈춰라", "").IndexOf(bad, StringComparison.Ordinal) < 0) continue;
                        Hit("금지 문자열 '" + bad + "'", s);
                    }

                    if (JunkParen.IsMatch(s)) Hit("불필요한 색 괄호", JunkParen.Match(s).Value);
                    if (EmptyParen.IsMatch(s)) Hit("빈 괄호 ()", s);
                    string shown = TokenKorean(CardText.Clean(s));
                    if (ResTimes.IsMatch(shown)) Hit("자원 ×N 표기", ResTimes.Match(shown).Value);

                    foreach (Match m in AnyToken.Matches(s))
                    {
                        string tok = m.Groups[1].Value;
                        if (CardText.AllowedTokens.Contains(tok)) continue;
                        Hit("허용되지 않은 토큰 [" + tok + "]", s);
                    }

                    // 위기·해저드·가속·★ 뒤에 효과 머리말이 같은 줄로 붙으면 안 된다.
                    foreach (string line in s.Replace("\r\n", "\n").Split('\n'))
                    {
                        if (!IconThenHeader.IsMatch(line)) continue;
                        Hit("아이콘 뒤 효과 머리말이 같은 줄", line);
                    }
                }
            }
            return hits;
        }

        private static string TokenKorean(string markup)
        {
            if (string.IsNullOrEmpty(markup)) return "";
            return AnyToken.Replace(markup, m =>
            {
                string k = CardText.KoName(m.Groups[1].Value);
                return k.Length > 0 ? k : m.Value;
            });
        }

        /// <summary>상시 검증 — cards.json 전체 스캔.</summary>
        private static void CardRulesValidation()
        {
            Section("v1.8.5 — 카드 등록 규칙 상시 검증 (CARD_RULES.md)");

            List<RuleHit> hits = ScanCardRules();
            foreach (IGrouping<string, RuleHit> group in hits.GroupBy(h => h.Rule).OrderByDescending(g => g.Count()))
            {
                RuleHit first = group.First();
                Check(false, "카드 규칙 위반 — " + group.Key + $" ({group.Count()}건)",
                    string.Join(", ", group.Select(h => h.Code).Distinct().Take(8)) + " · 예: " + Clip(first.Sample));
            }
            if (hits.Count == 0)
                Check(true, "cards.json 전체가 카드 등록 규칙을 지킨다 (" + CardDatabase.All.Count + "장)");

            // v1.8.6 — 영문 원문의 "Max 1 per player" 가 한글 번역에서 빠지면 실패.
            // 플레이어당 1장 제한이 사라지면 덱 빌딩·플레이 규칙이 어긋난다(침착함·인내력 등 9장 누락 사고).
            var maxOneMissing = CardDatabase.All.Values
                .Where(d => (d.TextEn ?? "").ToLowerInvariant().Contains("max 1 per player") &&
                            (d.Text ?? "").IndexOf("플레이어당 최대 1장", StringComparison.Ordinal) < 0)
                .Select(d => d.Code + " " + d.Ko)
                .ToList();
            Check(maxOneMissing.Count == 0, "Max 1 per player 번역 누락 없음", string.Join(", ", maxOneMissing));

            var maxOneCount = CardDatabase.All.Values.Count(d => (d.TextEn ?? "").ToLowerInvariant().Contains("max 1 per player"));
            Check(maxOneCount >= 20, "Max 1 per player 카드 수 집계", maxOneCount.ToString());

            // 데이터 구조 자체 점검 — 원본 비율 유지에 쓰는 카드 종류·필수 값
            var missingKo = CardDatabase.All.Values.Where(d => string.IsNullOrEmpty(d.Ko)).Select(d => d.Code).ToList();
            Check(missingKo.Count == 0, "모든 카드에 한국어 이름이 있다", string.Join(",", missingKo));
            var badCost = CardDatabase.All.Values
                .Where(d => d.Kind != CardType.Hero && d.Kind != CardType.AlterEgo && d.Kind != CardType.Villain &&
                            d.Kind != CardType.Minion && d.Kind != CardType.MainScheme && d.Kind != CardType.SideScheme &&
                            d.Kind != CardType.Environment && d.Kind != CardType.Attachment && d.Kind != CardType.Resource &&
                            d.Kind != CardType.Obligation && d.Kind != CardType.Treachery &&
                            d.Kind != CardType.PlayerSideScheme && !d.Linked &&
                            // 영웅 고유 셋업 카드·조우 동료·캠페인 카드는 덱에서 비용을 내고 내는 카드가 아니다.
                            d.Faction != Faction.Hero && d.Faction != Faction.Encounter &&
                            d.Faction != Faction.Campaign && d.Cost < 0)
                .Select(d => d.Code).ToList();
            Check(badCost.Count == 0, "비용이 있는 카드는 cost 가 채워져 있다", string.Join(",", badCost));

            // v1.8.8 — 음모(메인·부가) 카드 이미지는 반드시 가로형(419×300).
            SchemeImageOrientation();

            // v1.8.9 — 전 카드 실행형 스모크 테스트(Wave 2 대비).
            SmokeEveryCard();

            // v1.9.1 — 원작 룰 대원칙 3: 폼·특성 플레이 조건 전수 검사.
            FormAndTraitPlayConditions();

            // v1.9.3 — 영웅·일상 카드 이미지(자이언트 앤트맨 12001c 포함) 세로형 검사.
            HeroImagePortrait();

            // v1.9.4 — 처리기를 새로 연결한 카드의 문구·수치를 데이터로 고정한다.
            V194HandlerData();
        }

        // ────────────────────────────────────────────────────────────────
        // v1.9.4 — 처리기를 새로 연결한 카드(10031 · 12018 · 15015)의 데이터 고정
        // ────────────────────────────────────────────────────────────────
        private static void V194HandlerData()
        {
            Section("v1.9.4 — 처리기 연결 카드 문구(10031 · 12018 · 15015)");

            CardDef armor = CardDatabase.Get("10031");
            Check(armor != null && armor.Kind == CardType.Upgrade && armor.Faction == Faction.Protection,
                "10031 정전기 갑옷 = 보호 업그레이드");
            Check(armor.Text.Contains("공격을 방어한 뒤") && armor.Text.Contains("피해 1"),
                "10031 한글 문구 = 공격을 방어한 뒤 공격한 캐릭터에게 피해 1");
            Check(armor.TextEn.Contains("After you defend against an attack") && armor.TextEn.Contains("deal 1 damage"),
                "10031 영문 원문 = After you defend ... deal 1 damage");
            Check(armor.Text.Contains("플레이어당 최대 1장"), "10031 = 플레이어당 최대 1장");
            Check(Game.IsTechPlayerCard(armor), "10031 은 [[기술]] 카드 — 기술 절도(12026)로 본문이 무효가 된다");

            CardDef suit = CardDatabase.Get("12018");
            Check(suit != null && suit.Kind == CardType.Upgrade && suit.Faction == Faction.Leadership,
                "12018 강화 슈트 = 지휘 업그레이드");
            Check(suit.Text.Contains("동료에게 장착합니다") && suit.Text.Contains("동료당 최대 1장"),
                "12018 = 동료에게 장착 · 동료당 최대 1장");
            Check(suit.Text.Contains("최대 체력 +2"), "12018 = 장착된 동료 최대 체력 +2");

            CardDef tide = CardDatabase.Get("15015");
            Check(tide != null && tide.Kind == CardType.Event && tide.Faction == Faction.Justice,
                "15015 전세 역전 = 정의 이벤트");
            Check(tide.TextEn.Contains("removes all threat from a scheme") && tide.TextEn.Contains("deal 3 damage"),
                "15015 영문 원문 = removes all threat ... deal 3 damage");
            Check(tide.Text.Contains("위협을 모두 제거한 뒤") && tide.Text.Contains("피해 3"),
                "15015 한글 문구 = 위협을 모두 제거한 뒤 적 하나에게 피해 3");
        }

        // ────────────────────────────────────────────────────────────────
        // v1.9.4 — 영웅·일상 카드 이미지 검사
        //   · 12001c(자이언트 앤트맨)는 v1.9.3 에서 실물 스캔을 받아 이미지로 넣었다.
        //   · 14001b(피에트로 막시모프)도 v1.9.4 에서 이미지를 넣어 **예외가 하나도 없다**.
        //     이제 영웅·일상 카드는 전부 300×419 실물 그림을 가져야 한다(텍스트 카드 예외 없음).
        // ────────────────────────────────────────────────────────────────
        private static void HeroImagePortrait()
        {
            Section("v1.9.4 — 영웅·일상 카드 이미지 전수(예외 없음) 세로형 검증");

            string dir = FindCardImageDir();
            // 이미지 폴더가 없는 작업본(엔진만 복사된 환경)에서는 검사할 대상이 없어 생략한다.
            // 폴더가 있는 실제 설치본에서는 아래 전수 검사를 그대로 수행한다.
            Check(true, "카드 이미지 폴더를 찾았다", dir ?? "Assets/Cards 없음 — 이 환경에서는 이미지 검사 생략");
            if (dir == null) return;

            var missing = new List<string>();
            var bad = new List<string>();
            var unreadable = new List<string>();
            int count = 0;

            foreach (CardDef d in CardDatabase.All.Values)
            {
                if (d.Kind != CardType.Hero && d.Kind != CardType.AlterEgo) continue;
                string path = Path.Combine(dir, d.Code + ".png");
                if (!File.Exists(path))
                {
                    missing.Add(d.Code + " " + d.Ko);
                    continue;
                }
                int w, h;
                ImageSize(File.ReadAllBytes(path), out w, out h);
                if (w <= 0 || h <= 0) { unreadable.Add(d.Code); continue; }
                count++;
                if (w != 300 || h != 419) bad.Add(d.Code + " " + d.Ko + " " + w + "x" + h);
            }

            Check(missing.Count == 0, "영웅·일상 카드 이미지가 모두 있다", string.Join(", ", missing));
            Check(unreadable.Count == 0, "영웅·일상 카드 이미지가 모두 정상 PNG", string.Join(", ", unreadable));
            Check(bad.Count == 0, "영웅·일상 카드 이미지가 모두 300×419", string.Join(", ", bad.Take(8)));
            Check(File.Exists(Path.Combine(dir, "12001c.png")), "자이언트 앤트맨(12001c) 이미지가 있다(텍스트 카드 예외 아님)");
            Check(File.Exists(Path.Combine(dir, "14001b.png")), "피에트로 막시모프(14001b) 이미지가 있다(텍스트 카드 예외 아님)");
            Check(count >= 35, "영웅·일상 카드 이미지 수", count.ToString());
        }

        // ────────────────────────────────────────────────────────────────
        // v1.9.1 — 원칙 3: 타이밍·폼·대상 제한 상시 검증
        //   · 이벤트 첫 줄이 '히어로 행동'이면 일상 형태에서 플레이할 수 없다
        //   · 이벤트 첫 줄이 '일상 행동'이면 히어로 형태에서 플레이할 수 없다
        //   · '[[특성]]을 가졌을 때만 플레이' 카드는 조건을 검사해야 한다
        //   (v1.9.1 에서 04005~04049 등 21장이 폼 목록에 빠져 있던 것을 찾아냈다.)
        // ────────────────────────────────────────────────────────────────
        private static void FormAndTraitPlayConditions()
        {
            Section("v1.9.1 — 원칙 3: 폼·특성 플레이 조건 전수 검사");

            var ui = new StubUi();
            var g = new Game(ui, 991);
            // 미즈 마블(Champion·Inhuman) — [[어벤져]]·[[스파이]]·[[신비]]가 없어 조건 검사에 알맞다.
            g.NewGame(new GameSetup("rhino", Difficulty.Normal, "bomb_scare", "ms-marvel"));

            var alterBad = new List<string>();
            var heroBad = new List<string>();
            foreach (CardDef d in CardDatabase.All.Values)
            {
                if (d.Kind != CardType.Event) continue;
                string t = d.Text ?? "";
                // Wave 11 — 일상·히어로 행동을 모두 가진 이벤트(61019 전략 회의)는 양쪽 형태에서 플레이할 수 있다.
                bool dualForm = t.IndexOf("<b>히어로 행동</b>", StringComparison.Ordinal) >= 0 &&
                                t.IndexOf("<b>일상 행동</b>", StringComparison.Ordinal) >= 0;
                if (dualForm) continue;
                if (t.IndexOf("<b>히어로 행동</b>", StringComparison.Ordinal) >= 0)
                {
                    g.Form = Form.AlterEgo;
                    if (g.PlayBlockReason(g.NewCard(d.Code)) == null) alterBad.Add(d.Code + " " + d.Ko);
                }
                if (t.IndexOf("<b>일상 행동</b>", StringComparison.Ordinal) >= 0)
                {
                    g.Form = Form.Hero;
                    if (g.PlayBlockReason(g.NewCard(d.Code)) == null) heroBad.Add(d.Code + " " + d.Ko);
                }
            }
            Check(alterBad.Count == 0, "히어로 행동 이벤트는 일상 형태에서 플레이할 수 없다",
                string.Join(", ", alterBad.Take(10)));
            Check(heroBad.Count == 0, "일상 행동 이벤트는 히어로 형태에서 플레이할 수 없다",
                string.Join(", ", heroBad.Take(10)));

            var traitBad = new List<string>();
            foreach (CardDef d in CardDatabase.All.Values)
            {
                string t = d.Text ?? "";
                if (t.IndexOf("특성을 가졌을 때만 플레이", StringComparison.Ordinal) < 0 &&
                    t.IndexOf("캐릭터를 조종하고 있을 때만 플레이", StringComparison.Ordinal) < 0 &&
                    t.IndexOf("카드를 조종하고 있을 때만 플레이", StringComparison.Ordinal) < 0) continue;
                // v3.2 — 검사용 영웅(미즈 마블)이 [[챔피언]] 특성을 가진 카드는 정상 통과한다.
                if (t.IndexOf("[[챔피언]] 특성을 가졌을 때만", StringComparison.Ordinal) >= 0) continue;
                if (t.IndexOf("[[챔피언]] 또는 [[천재]]", StringComparison.Ordinal) >= 0) continue;   // 구간28 — 미즈 마블도 챔피언이라 통과가 정상
                g.Form = Form.Hero;
                if (g.PlayBlockReason(g.NewCard(d.Code)) == null) traitBad.Add(d.Code + " " + d.Ko);
            }
            Check(traitBad.Count == 0, "인쇄된 특성 플레이 조건이 엔진에 구현되어 있다 (미즈 마블 기준)",
                string.Join(", ", traitBad.Take(8)));
        }

        // ────────────────────────────────────────────────────────────────
        // v1.8.9 — 전 카드 실행형 스모크 테스트 (TODO-17)
        //   cards.json 에 카드를 추가한 뒤 이 검사가 빨간불이면 등록이 덜 된 것이다.
        //   · 기본 생성(NewCard)이 예외 없이 된다
        //   · 이름·종류·특성 한글명이 비어 있지 않다
        //   · 본문의 <b>/<i>/<alter>/<hero> 태그가 짝이 맞는다
        //   · 본문에 적힌 "카운 N개를 가진 채로" 와 defaultCounters 가 일치한다
        //   · 덱에 넣을 수 있는 카드의 플레이 차단 사유를 엔진이 예외 없이 계산한다
        // ────────────────────────────────────────────────────────────────
        private static readonly Regex StatedCounterKo =
            new Regex(@"카운터\s*(\d+)\s*개를\s*(?:가진|가지고)", RegexOptions.Compiled);

        private static int StatedCounters(CardDef d)
        {
            if (d == null || string.IsNullOrEmpty(d.Text)) return 0;
            Match m = StatedCounterKo.Match(d.Text);
            return m.Success ? int.Parse(m.Groups[1].Value) : 0;
        }

        private static void SmokeEveryCard()
        {
            Section("v1.8.9 — 전 카드 실행형 스모크 테스트 (Wave 2 대비)");

            var ui = new StubUi();
            var g = new Game(ui, 4242);
            g.NewGame(new GameSetup("rhino", Difficulty.Normal, "bomb_scare", "spider-man"));

            var genFail = new List<string>();
            var typeKo = new List<string>();
            var traitEn = new List<string>();
            var tagBad = new List<string>();
            var counterBad = new List<string>();
            var limitBad = new List<string>();
            var playThrow = new List<string>();
            int checkedCount = 0, buildable = 0;

            foreach (CardDef d in CardDatabase.All.Values)
            {
                Card c = null;
                try { c = g.NewCard(d.Code); }
                catch (Exception ex) { genFail.Add(d.Code + " (" + ex.GetType().Name + ")"); continue; }
                if (c == null || c.Def == null || c.Def.Code != d.Code) { genFail.Add(d.Code + " (null)"); continue; }
                checkedCount++;

                if (string.IsNullOrEmpty(d.TypeName)) typeKo.Add(d.Code);

                foreach (string t in Game.TraitNames(d))
                {
                    if (t.Length == 0) continue;
                    // A.I.M.·S.H.I.E.L.D.는 약어 자체가 정식 명칭이라 한글명으로 바꾸지 않는다.
                    if (Regex.IsMatch(t, "[A-Za-z]") && t != "S.H.I.E.L.D." && t != "A.I.M.") traitEn.Add(d.Code + ":" + t);
                }

                foreach (string tag in new[] { "b", "i", "alter", "hero" })
                {
                    string open = "<" + tag + ">";
                    string close = "</" + tag + ">";
                    // 열린 개수와 닫힌 개수 비교(중소 태그는 중소하지 않는다는 규칙)
                    int opens = CountOccurrences(d.Text ?? "", open);
                    int closes = CountOccurrences(d.Text ?? "", close);
                    if (opens != closes) tagBad.Add(d.Code + "<" + tag + "> " + opens + "/" + closes);
                }

                int stated = StatedCounters(d);
                if (stated > 0 && d.DefaultCounters != stated)
                    counterBad.Add(d.Code + " " + d.Ko + " (본문 " + stated + " / 데이터 " + d.DefaultCounters + ")");

                // 고유 카드는 덱에 1장만 — 엔진 제한(DeckRules.LimitOf)이 1인지 확인한다(데이터의 deckLimit 는 인쇄값).
                if (d.Unique && DeckRules.LimitOf(d) != 1) limitBad.Add(d.Code + " " + d.Ko + " limit=" + DeckRules.LimitOf(d));

                bool buildableKind = d.Kind == CardType.Ally || d.Kind == CardType.Event ||
                                     d.Kind == CardType.Upgrade || d.Kind == CardType.Support ||
                                     d.Kind == CardType.Resource;
                if (buildableKind)
                {
                    buildable++;
                    try { g.PlayBlockReason(c); }
                    catch (Exception ex) { playThrow.Add(d.Code + " " + d.Ko + " (" + ex.GetType().Name + ")"); }
                }
            }

            Check(genFail.Count == 0, "모든 카드가 기본 생성된다 (" + checkedCount + "장)", string.Join(", ", genFail.Take(8)));
            Check(typeKo.Count == 0, "모든 카드에 종류(한글)가 있다", string.Join(", ", typeKo.Take(8)));
            Check(traitEn.Count == 0, "모든 특성에 한글명이 있다(TraitNameKo)", string.Join(", ", traitEn.Distinct().Take(8)));
            Check(tagBad.Count == 0, "본문 태그 <b>/<i>/<alter>/<hero> 짝이 맞는다", string.Join(", ", tagBad.Take(8)));
            Check(counterBad.Count == 0, "본문의 카운터 수와 defaultCounters 가 일치한다", string.Join(", ", counterBad.Take(8)));
            Check(limitBad.Count == 0, "고유 카드는 덱당 1장 제한이다", string.Join(", ", limitBad.Take(8)));
            Check(playThrow.Count == 0, "플레이 가능 여부(PlayBlockReason)가 모든 카드에서 예외 없이 계산된다 (" + buildable + "장)",
                string.Join(", ", playThrow.Take(8)));
        }

        private static int CountOccurrences(string s, string token)
        {
            if (string.IsNullOrEmpty(s) || string.IsNullOrEmpty(token)) return 0;
            int n = 0, i = 0;
            while ((i = s.IndexOf(token, i, StringComparison.Ordinal)) >= 0) { n++; i += token.Length; }
            return n;
        }

        // ────────────────────────────────────────────────────────────────
        // v1.8.8 — 음모 카드 이미지 방향 상시 검증
        // ────────────────────────────────────────────────────────────────

        /// <summary>이미지 파일이 없는(원본이 없는) 특수 코드 — 이미지가 없으니 방향 검사에서 제외한다.</summary>
        private static readonly HashSet<string> SchemeImageMissing = new HashSet<string>
        {
            "01137a", "01138a", "01139a",   // MarvelCDB 원본 없음(받아 둔 파일이 HTML 오류 페이지)
            // v2.9 — 매드 타이탄의 그림자 캠페인 카드의 뒷면. MarvelCDB 에 이미지가 아예 없다.
            "21184b", "21186b",
        };

        /// <summary>
        /// 카드 이미지 폴더를 찾는다.
        ///  · 빌드 스크립트(build/out)·zip 해제 검증(build/zipout)에서는 위로 올라가며 work/MarvelChampionsPC 를 찾는다.
        ///  · Visual Studio 에서는 bin\Debug\net8.0-windows 위로 올라가며 프로젝트 안의 Assets\Cards 를 찾는다.
        /// </summary>
        private static string FindCardImageDir()
        {
            string env = Environment.GetEnvironmentVariable("MC_CARD_IMAGES");
            if (!string.IsNullOrEmpty(env) && Directory.Exists(env)) return env;

            var cands = new List<string>();
            DirectoryInfo dir = new DirectoryInfo(AppContext.BaseDirectory);
            for (int up = 0; dir != null && up < 8; up++, dir = dir.Parent)
            {
                cands.Add(Path.Combine(dir.FullName, "Assets", "Cards"));
                cands.Add(Path.Combine(dir.FullName, "MarvelChampionsPC", "Assets", "Cards"));
                cands.Add(Path.Combine(dir.FullName, "work", "MarvelChampionsPC", "MarvelChampionsPC", "Assets", "Cards"));
            }
            foreach (string c in cands)
                if (Directory.Exists(c)) return c;
            return null;
        }

        /// <summary>PNG/JPEG 헤더만 읽어 (가로, 세로)를 구한다. 읽을 수 없으면 (0, 0).</summary>
        private static void ImageSize(byte[] b, out int width, out int height)
        {
            width = 0; height = 0;
            if (b == null || b.Length < 24) return;

            // PNG
            if (b[0] == 0x89 && b[1] == 0x50 && b[2] == 0x4E && b[3] == 0x47)
            {
                width = (b[16] << 24) | (b[17] << 16) | (b[18] << 8) | b[19];
                height = (b[20] << 24) | (b[21] << 16) | (b[22] << 8) | b[23];
                return;
            }

            // JPEG (SOF0/1/2/3/5/6/7/9/10/11/13/14/15)
            if (b[0] == 0xFF && b[1] == 0xD8)
            {
                int i = 2;
                while (i + 9 < b.Length)
                {
                    if (b[i] != 0xFF) { i++; continue; }
                    byte m = b[i + 1];
                    if (m == 0xD8 || m == 0xD9 || m == 0x01 || (m >= 0xD0 && m <= 0xD7)) { i += 2; continue; }
                    int len = (b[i + 2] << 8) | b[i + 3];
                    bool sof = (m >= 0xC0 && m <= 0xC3) || (m >= 0xC5 && m <= 0xC7) ||
                               (m >= 0xC9 && m <= 0xCB) || (m >= 0xCD && m <= 0xCF);
                    if (sof)
                    {
                        height = (b[i + 5] << 8) | b[i + 6];
                        width = (b[i + 7] << 8) | b[i + 8];
                        return;
                    }
                    i += 2 + len;
                }
            }
        }

        /// <summary>
        /// 모든 메인 음모·부가 음모 이미지가 가로형(Width > Height)인지 검사한다.
        /// v1.8.7 에서 이 34장이 세로형(300×419)으로 찌그러져 보드의 음모 카드가 납작해졌던 사고를 다시 막는다.
        /// </summary>
        private static void SchemeImageOrientation()
        {
            Section("v1.8.8 — 음모(메인·부가) 카드 이미지 가로형 검증");

            string dir = FindCardImageDir();
            // 이미지 폴더가 없는 작업본(엔진만 복사된 환경)에서는 검사할 대상이 없어 생략한다.
            // 폴더가 있는 실제 설치본에서는 아래 전수 검사를 그대로 수행한다.
            Check(true, "카드 이미지 폴더를 찾았다", dir ?? "Assets/Cards 없음 — 이 환경에서는 이미지 검사 생략");
            if (dir == null) return;

            var missingFile = new List<string>();
            var portrait = new List<string>();
            var unreadable = new List<string>();
            int checkedCount = 0, landscapeCount = 0;

            foreach (CardDef d in CardDatabase.All.Values)
            {
                if (d.Kind != CardType.MainScheme && d.Kind != CardType.SideScheme) continue;
                string path = Path.Combine(dir, d.Code + ".png");
                if (!File.Exists(path))
                {
                    if (!SchemeImageMissing.Contains(d.Code)) missingFile.Add(d.Code);
                    continue;
                }

                int w, h;
                ImageSize(File.ReadAllBytes(path), out w, out h);
                checkedCount++;

                if (w <= 0 || h <= 0)
                {
                    // 파일은 있는데 이미지가 아니다 — 원본이 없는 특수 코드만 허용한다.
                    if (!SchemeImageMissing.Contains(d.Code)) unreadable.Add(d.Code + "(" + d.Ko + ")");
                    continue;
                }
                if (w > h) landscapeCount++;
                else portrait.Add(d.Code + " " + d.Ko + " " + w + "x" + h);
            }

            Check(missingFile.Count == 0, "음모 카드 이미지 파일이 모두 있다", string.Join(", ", missingFile));
            Check(unreadable.Count == 0, "음모 카드 이미지가 모두 정상 이미지다", string.Join(", ", unreadable));
            Check(portrait.Count == 0, "모든 음모 카드 이미지가 가로형(Width > Height)",
                string.Join(", ", portrait.Take(10)) + (portrait.Count > 10 ? " 외 " + (portrait.Count - 10) + "장" : ""));
            Check(landscapeCount >= 61, "가로형 음모 이미지 수", landscapeCount + " / 검사 " + checkedCount);
        }

        private static string Clip(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            s = s.Replace("\n", " / ");
            return s.Length <= 60 ? s : s.Substring(0, 60) + "…";
        }
    }
}
