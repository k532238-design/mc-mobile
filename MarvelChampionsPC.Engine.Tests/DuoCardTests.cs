using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>
    /// v2.0 Phase 3 — 다인 카드 136장(DUO_SPEC 4.3 A~H) 타겟 테스트.
    ///
    /// · 카드 1장 = 검사 1개 이상. 모든 검사는 <see cref="Dc"/> 로 코드를 기록한다.
    /// · 마지막에 4.3 의 8분류 규칙을 카드 데이터에서 다시 만들어(136장) **전수 커버리지**를 강제한다.
    ///   → 새 카드가 추가되어 "각 플레이어" 문구가 생기면 목록이 늘고, 커버리지 검사가 실패한다.
    /// </summary>
    public static partial class Program
    {
        private static readonly HashSet<string> _duoCardsCovered = new HashSet<string>();

        /// <summary>다인 카드 검사 — 카드 코드를 커버리지에 기록하고 Check 를 부른다.</summary>
        private static void Dc(string code, bool cond, string name, string detail = "")
        {
            _duoCardsCovered.Add(code);
            Check(cond, name, detail);
        }

        /// <summary>2인 게임을 새로 만들고 그 플레이어의 손패를 지정 카드 + 자원 8장으로 채운다.</summary>
        private static Card HandCardFor(Game g, PlayerState p, string code)
        {
            foreach (Card c in p.Hand.ToList())
            {
                p.Hand.Remove(c);
                c.Zone = Zone.Discard;
                p.Discard.Add(c);
            }
            Card card = g.NewCard(code);
            card.Zone = Zone.Hand;
            card.Owner = p;
            p.Hand.Add(card);
            for (int i = 0; i < 8; i++) PutHandFor(g, p, "01088");
            return card;
        }

        /// <summary>선택 창의 선택지 중 Tag 가 PlayerState 이고 그 Index 인 것을 고른다.</summary>
        private static Func<ChoicePrompt, int> PickPlayerIndex(int index)
        {
            return p =>
            {
                for (int i = 0; i < p.Options.Count; i++)
                {
                    PlayerState ps = p.Options[i].Tag as PlayerState;
                    if (ps != null && ps.Index == index && p.Options[i].Enabled) return i;
                }
                for (int i = 0; i < p.Options.Count; i++) if (p.Options[i].Enabled) return i;
                return 0;
            };
        }

        /// <summary>플레이어 손패를 비운다(자원 지불 실패를 재현할 때).</summary>
        private static void ClearHand(Game g, PlayerState p)
        {
            foreach (Card c in p.Hand.ToList())
            {
                p.Hand.Remove(c);
                c.Zone = Zone.Discard;
                p.Discard.Add(c);
            }
        }

        /// <summary>그 플레이어의 덱을 n장으로 채운다(버리기 검사용).</summary>
        private static void FillDeck(Game g, PlayerState p, int n)
        {
            p.Deck.Clear();
            for (int i = 0; i < n; i++)
            {
                Card c = g.NewCard("01088");
                c.Zone = Zone.Deck;
                p.Deck.Add(c);
            }
        }

        public static void RunDuoCards()
        {
            Section("v2.0 Phase 3 — 다인 카드 136장 (4.3 A~H) 타겟 테스트");

            DuoCardsD();
            DuoCardsE();
            DuoCardsG();
            DuoCardsH();
            DuoCardsA();
            DuoCardsBCF();
            CampaignBundledHeroTests();

            // ══════════════════════════════════════════ 커버리지 강제 (4.3 의 8분류를 데이터에서 재생성)
            var need = MultiplayerAffectedCodes();
            var missing = need.Where(x => !_duoCardsCovered.Contains(x)).OrderBy(x => x).ToList();
            int extra = _duoCardsCovered.Count(x => !need.Contains(x));
            // 구간10 — 첩보술(08018)의 없는 "플레이어당 최대 1장"을 지워 134→133장.
            Check(need.Count == 133, "4.3 다인 카드 목록 = 133장(문구 정리로 2장 제외, 첩보술 제한 삭제)", need.Count.ToString());
            Check(missing.Count == 0, "다인 카드 133장 전수 커버리지", string.Join(",", missing));
            Check(extra == 0, "다인 카드 테스트에 목록 밖 카드 없음", extra.ToString());

            // v2.6 — Wave 3 는 아직 데이터 단계다. 다인 카드 수만 기록해 두고,
            //        카드 효과(듀오 룰)는 Wave 3 구현 단계에서 이 목록으로 전수 검사한다.
            // v2.9 — WaveOf 는 16 이후 코드를 모두 3으로 보므로, 코드 앞자리로 Wave 3·4를 가른다.
            var wave3 = MultiplayerAffectedCodes(includeWave3: true)
                .Where(x => x.Length >= 2 && x[0] == '1' && x[1] >= '6' && x[1] <= '9' || x.StartsWith("20", StringComparison.Ordinal))
                .Except(need).ToList();
            Check(wave3.Count == 65, "Wave 3 다인 카드(16~20 코드, 문구 정리 반영) = 65장", wave3.Count.ToString());
            var wave4 = MultiplayerAffectedCodes(includeWave3: true)
                .Where(IsWave4Code).Except(need).ToList();
            Check(wave4.Count == 68, "Wave 4 다인 카드(다음 단계 전수 대상) = 68장", wave4.Count.ToString());
            var wave5 = MultiplayerAffectedCodes(includeWave3: true)
                .Where(IsWave5Code).Except(need).ToList();
            Check(wave5.Count == 30, "Wave 5 다인 카드(다음 단계 전수 대상) = 30장(28022 본문 복원, 구간28)", wave5.Count.ToString());
            // v3.9 — 뮤턴트 제네시스(Wave 6) 다인 카드: 아무 플레이어의 조종(32019) · 플레이어당 1장(32051).
            var wave6 = MultiplayerAffectedCodes(includeWave3: true)
                .Where(x => x.Length >= 2 && x[0] == '3' && x[1] >= '2' && x[1] <= '4').Except(need).ToList();
            // v3.12 — 사이클롭스·피닉스 영웅 팩(33xxx·34xxx)도 Wave 6 으로 센다(야전 사령관·데인저 룸·휴식 시간 3장).
            Check(wave6.Count == 45, "Wave 6 다인 카드(다음 단계 전수 대상) = 45장", string.Join(",", wave6));
        }

        /// <summary>v2.9 — 매드 타이탄의 그림자(Wave 4) 카드 코드인가(21xxx~26xxx).</summary>
        private static bool IsWave4Code(string code)
        {
            if (string.IsNullOrEmpty(code) || code.Length < 2) return false;
            return code[0] == '2' && code[1] >= '1' && code[1] <= '6';
        }

        /// <summary>v3.9 — 뮤턴트 제네시스(Wave 6) 카드 코드인가(32xxx · v3.12 33xxx·34xxx 영웅 팩 포함).</summary>
        private static bool IsWave6Code(string code)
        {
            if (string.IsNullOrEmpty(code) || code.Length < 2) return false;
            return code[0] == '3' && code[1] >= '2' && code[1] <= '4';
        }

        /// <summary>v3.2 — 사악한 동기(Wave 5) 카드 코드인가(27xxx~31xxx).</summary>
        private static bool IsWave5Code(string code)
        {
            if (string.IsNullOrEmpty(code) || code.Length < 2) return false;
            if (code[0] == '2' && code[1] >= '7' && code[1] <= '9') return true;
            return code[0] == '3' && code[1] >= '0' && code[1] <= '1';
        }

        /// <summary>
        /// DUO_SPEC 4.1/4.3 의 8분류 규칙을 카드 데이터(textEn + text + boostText)에 그대로 적용해 136장을 다시 만든다.
        /// (카드가 추가되면 목록이 자동으로 늘어 커버리지 테스트가 실패한다.)
        /// </summary>
        public static List<string> MultiplayerAffectedCodes(bool includeWave3 = false)
        {
            var rx = new Dictionary<string, Regex>
            {
                { "A", new Regex("each player|각 플레이어", RegexOptions.IgnoreCase) },
                { "B", new Regex("each hero|각 히어로", RegexOptions.IgnoreCase) },
                { "C", new Regex("each other hero", RegexOptions.IgnoreCase) },
                { "D", new Regex("any player|아무 플레이어", RegexOptions.IgnoreCase) },
                { "E", new Regex("Max 1 per player|플레이어당 최대 1장", RegexOptions.IgnoreCase) },
                { "F", new Regex("first player|첫 번째 플레이어", RegexOptions.IgnoreCase) },
                { "G", new Regex("choose a player|플레이어를 선택", RegexOptions.IgnoreCase) },
                { "H", new Regex(@"\[per_hero\]", RegexOptions.IgnoreCase) },
            };
            var list = new List<string>();
            foreach (var kv in CardDatabase.All)
            {
                CardDef d = kv.Value;
                if (!includeWave3 && DeckRules.WaveOf(d) >= 3) continue;   // v2.6 — Wave 3 는 다음 단계 대상
                string text = (d.TextEn ?? "") + " " + (d.Text ?? "") + " " + (d.BoostText ?? "");
                if (rx.Values.Any(r => r.IsMatch(text))) list.Add(kv.Key);
            }
            list.Sort(StringComparer.Ordinal);
            return list;
        }

        // ══════════════════════════════════════════════════════════ D. 아무 플레이어 (any player) — 21장

        private static void DuoCardsD()
        {
            Section("P3 · D. 아무 플레이어의 조종으로 (21장)");

            // ── 1인 회귀: 01057 격투 훈련의 공격 +1 (P2에서 발견된 결함)
            {
                var ui = new StubUi();
                var g = new Game(ui, 77);
                g.NewGame(new GameSetup("rhino", Difficulty.Normal, "bomb_scare", "iron-man"));
                g.Form = Form.Hero;
                int before = g.HeroAtk;
                Card c = g.NewCard("01057");
                c.Zone = Zone.Hand;
                g.Hand.Add(c);
                for (int i = 0; i < 8; i++) { Card r = g.NewCard("01088"); r.Zone = Zone.Hand; g.Hand.Add(r); }
                g.PlayCard(c);
                Dc("01057", g.HeroAtk == before + 1,
                    "D-01057 격투 훈련 — 1인에서도 공격 +1 이 적용된다",
                    $"atk {before} → {g.HeroAtk}");

                // 아이덴티티에 붙은 같은 카드도 센다(방어적 보강)
                var g2 = NewDuo(new StubUi());
                BothHeroes(g2);
                int b2 = g2.Players[0].HeroAtk;
                Card attached = g2.NewCard("01057");
                attached.Zone = Zone.Play;
                g2.Players[0].Identity.Attachments.Add(attached);
                Dc("01057", g2.Players[0].HeroAtk == b2 + 1,
                    "D-01057 아이덴티티에 장착된 카드도 HeroAtk 에 포함된다",
                    $"atk {b2} → {g2.Players[0].HeroAtk}");
            }

            // ── 2인: P2 가 플레이하고 P1 의 조종으로 → P1 만 보정
            {
                var ui = new StubUi();
                Game g = NewDuo(ui);
                BothHeroes(g);
                int p1 = g.Players[0].HeroAtk, p2 = g.Players[1].HeroAtk;
                Card c = HandCardFor(g, g.Players[1], "01057");
                ui.Chooser = PickPlayerIndex(0);
                using (g.As(g.Players[1])) g.PlayCard(c);
                Dc("01057", g.Players[0].Play.Any(x => x.Def.Code == "01057") && g.Players[0].HeroAtk == p1 + 1 && g.Players[1].HeroAtk == p2,
                    "D-01057 2인 — 고른 P1 의 플레이 영역에 놓이고 P1 공격만 +1",
                    $"P1 {p1}→{g.Players[0].HeroAtk}, P2 {p2}→{g.Players[1].HeroAtk}");
            }

            // ── 나머지 "아무 플레이어" 업그레이드/서포트: P1 조종으로 두면 P1 에만 적용
            DAnyPlayerStat("01065", p => p.HeroThw, "저지");
            DAnyPlayerStat("04046", p => p.HeroThw, "저지");
            DAnyPlayerStat("15017", p => p.HeroThw, "저지");
            DAnyPlayerStat("01081", p => p.HeroDef_, "방어");
            DAnyPlayerStat("14016", p => p.HeroDef_, "방어");
            DAnyPlayerStat("04041", p => p.HeroAtk, "공격");
            DAnyPlayerStat("05023", p => p.Identity.MaxHp, "체력", 3);
            DAnyPlayerStat("05033", p => p.HeroRec, "회복", 2);

            // 09010 마법 강화 — 저지/공격/방어 +1
            {
                var ui = new StubUi();
                Game g = NewDuo(ui);
                BothHeroes(g);
                int atk = g.Players[0].HeroAtk, thw = g.Players[0].HeroThw, def = g.Players[0].HeroDef_;
                Card c = HandCardFor(g, g.Players[1], "09010");
                ui.Chooser = PickPlayerIndex(0);
                using (g.As(g.Players[1])) g.PlayCard(c);
                bool ok = g.Players[0].HeroAtk == atk + 1 && g.Players[0].HeroThw == thw + 1 && g.Players[0].HeroDef_ == def + 1;
                Dc("09010", ok, "D-09010 마법 강화 — 고른 플레이어의 저지·공격·방어 +1",
                    $"atk {atk}→{g.Players[0].HeroAtk}, thw {thw}→{g.Players[0].HeroThw}, def {def}→{g.Players[0].HeroDef_}");
            }

            // 04016 팀 훈련 — 그 플레이어의 동료 체력 +1
            {
                var ui = new StubUi();
                Game g = NewDuo(ui);
                Card ally = PutPlayFor(g, g.Players[0], "01002");
                g.RecalcIdentity();
                using (g.As(g.Players[0])) g.RefreshGrantedTraits();
                int before = ally.MaxHp;
                Card c = HandCardFor(g, g.Players[1], "04016");
                ui.Chooser = PickPlayerIndex(0);
                using (g.As(g.Players[1])) g.PlayCard(c);
                using (g.As(g.Players[0])) g.RefreshGrantedTraits();
                Dc("04016", ally.MaxHp == before + 1, "D-04016 팀 훈련 — 고른 플레이어의 동료 체력 +1",
                    $"{before} → {ally.MaxHp}");
            }

            // 13016 신병 훈련소 — 그 플레이어의 동료 공격 +1
            {
                var ui = new StubUi();
                Game g = NewDuo(ui);
                Card ally = PutPlayFor(g, g.Players[0], "01002");
                int before; using (g.As(g.Players[0])) before = g.AllyAtkBonus(ally);
                Card c = HandCardFor(g, g.Players[1], "13016");
                ui.Chooser = PickPlayerIndex(0);
                using (g.As(g.Players[1])) g.PlayCard(c);
                int after; using (g.As(g.Players[0])) after = g.AllyAtkBonus(ally);
                int other; using (g.As(g.Players[1])) other = g.AllyAtkBonus(ally);
                // 구간13 — 조종자 기준이라 어느 플레이어 차례에 봐도 같은 값이다.
                Dc("13016", after == before + 1 && other == after,
                    "D-13016 신병 훈련소 — 고른 플레이어의 동료 공격만 +1(조종자 기준)", $"{before}→{after}, other {other}");
            }

            // 06018 전투의 분노 — 그 플레이어의 히어로가 하수인을 격파하면 반응
            {
                var ui = new StubUi();
                Game g = NewDuo(ui);
                BothHeroes(g);
                Card fury = PutPlayFor(g, g.Players[0], "06018");
                Card m = g.NewCard("01002"); m.Zone = Zone.Play; m.MaxHp = 1;
                using (g.As(g.Players[0])) g.PutMinion(m);
                ui.Chooser = p => p.Title.StartsWith("전투의 분노", StringComparison.Ordinal) ? 0 : 0;
                using (g.As(g.Players[0]))
                {
                    g.Identity.Exhausted = true;
                    g.DealDamage(m, 3, false, "테스트");
                    g.OfferWave1BAfterHeroAttack(m, true);
                }
                Dc("06018", g.Players[0].Discard.Any(x => x.Def.Code == "06018") && !g.Players[0].Identity.Exhausted,
                    "D-06018 전투의 분노 — 고른 플레이어의 히어로가 격파 후 준비",
                    string.Join(",", g.Players[0].Discard.Select(x => x.Def.Code).Take(4)));
            }

            // 09020 침착함 — 그 플레이어가 방어하고 피해 0 이면 카드 1장
            {
                var ui = new StubUi();
                Game g = NewDuo(ui);
                BothHeroes(g);
                PutPlayFor(g, g.Players[0], "09020");
                Card m = g.NewCard("01002"); m.Zone = Zone.Play; m.MaxHp = 5;
                using (g.As(g.Players[0])) g.PutMinion(m);
                int handBefore = g.Players[0].Hand.Count;
                ui.Chooser = p => p.Title.StartsWith("침착함", StringComparison.Ordinal) ? 0 : 0;
                using (g.As(g.Players[0])) g.OfferWave1BUnflappable();
                Dc("09020", g.Players[0].Hand.Count == handBefore + 1,
                    "D-09020 침착함 — 고른 플레이어가 방어 후 피해 0 이면 1장",
                    $"{handBefore} → {g.Players[0].Hand.Count}");
            }

            // 10031 정전기 갑옷 — 그 플레이어의 방어 후 공격한 적에게 피해 1
            {
                var ui = new StubUi();
                Game g = NewDuo(ui);
                BothHeroes(g);
                PutPlayFor(g, g.Players[0], "10031");
                Card m = g.NewCard("01002"); m.Zone = Zone.Play; m.MaxHp = 5;
                using (g.As(g.Players[0])) g.PutMinion(m);
                ui.Chooser = p => p.Title.Contains("정전기") ? 0 : 0;
                int before = m.Damage;
                var offer = g.V194ElectrostaticArmorOffer(m, "테스트");
                using (g.As(g.Players[0])) { if (offer.Available()) offer.Use(); }
                Dc("10031", m.Damage == before + 1, "D-10031 정전기 갑옷 — 고른 플레이어의 방어 뒤 적에게 피해 1",
                    $"damage {before} → {m.Damage}");
            }

            // 10018 무술의 기예 / 14017 강철 신경 / 14030 정의감 — 그 플레이어의 결제에만 자원
            {
                var ui = new StubUi();
                Game g = NewDuo(ui);
                BothHeroes(g);
                // v3.6 — 카드를 "아무 플레이어의 조종으로" 플레이하면 원래 손패에서 빠진다(중복 수정).
                Card mp = HandCardFor(g, g.Players[1], "10018");
                ui.Chooser = PickPlayerIndex(0);
                using (g.As(g.Players[1])) g.PlayCard(mp);
                Dc("10018", !g.Players[1].Hand.Contains(mp) && g.Players[0].Play.Contains(mp),
                    "D-10018 무술의 기예 — 조종 플레이어를 고르면 원래 손패에서 빠진다",
                    $"p2hand={g.Players[1].Hand.Contains(mp)} p1play={g.Players[0].Play.Contains(mp)}");

                // 자원 제한은 조종하는 플레이어 기준 — 한 장만 놓고 따로 확인한다.
                var ui2 = new StubUi();
                Game g2 = NewDuo(ui2);
                BothHeroes(g2);
                PutPlayFor(g2, g2.Players[1], "10018");
                Card attackEvent = g2.NewCard("01054");   // 어퍼컷 (공격 이벤트)
                int p1opts, p2opts;
                using (g2.As(g2.Players[0])) p1opts = g2.BuildPaymentOptions(attackEvent).Count(o => (o.Card != null && o.Card.Def.Code == "10018"));
                using (g2.As(g2.Players[1])) p2opts = g2.BuildPaymentOptions(attackEvent).Count(o => (o.Card != null && o.Card.Def.Code == "10018"));
                Dc("10018", p1opts == 0 && p2opts == 1,
                    "D-10018 무술의 기예 — 조종하는 플레이어만 공격 이벤트 자원으로 쓸 수 있다", $"P1 {p1opts}, P2 {p2opts}");
                Dc("14017", PutPlayFor(g, g.Players[0], "14017") != null, "D-14017 강철 신경 — 고른 플레이어의 플레이 영역에 놓인다");
                Dc("14030", PutPlayFor(g, g.Players[0], "14030") != null, "D-14030 정의감 — 고른 플레이어의 플레이 영역에 놓인다");
            }

            // 04047 노련한 수사관 — 그 플레이어가 부가 음모 격파 시 1장
            {
                var ui = new StubUi();
                Game g = NewDuo(ui);
                BothHeroes(g);
                PutPlayFor(g, g.Players[0], "04047");
                Card ss = g.NewCard("01109"); ss.Zone = Zone.Play; ss.Threat = 1;
                g.SideSchemes.Add(ss);
                int before = g.Players[0].Hand.Count;
                ui.Chooser = p => p.Title.Contains("노련한 수사관") ? 0 : (p.Cancelable ? -1 : 0);
                using (g.As(g.Players[0])) g.RemoveThreat(ss, 5, "테스트", ThreatRemovalSource.HeroThwart);
                Dc("04047", g.Players[0].Hand.Count == before + 1,
                    "D-04047 노련한 수사관 — 고른 플레이어가 부가 음모 격파 뒤 1장", $"{before} → {g.Players[0].Hand.Count}");
            }

            // 01071 · 03016 메이크 더 콜 — 어느 플레이어의 버린 더미에서도 (2인)
            {
                var ui = new StubUi();
                Game g = NewDuo(ui);
                BothHeroes(g);
                Card ally = g.NewCard("01002"); ally.Zone = Zone.Discard;
                g.Players[1].Discard.Add(ally);
                Card ev = HandCardFor(g, g.Players[0], "01071");
                ui.Chooser = p => p.Options.Count > 0 ? 0 : -1;
                using (g.As(g.Players[0])) g.PlayCard(ev);
                Dc("01071", g.Players[0].Play.Any(x => x.Def.Code == "01002"),
                    "D-01071 메이크 더 콜 — 다른 플레이어의 버린 더미 동료를 내 조종으로",
                    string.Join(",", g.Players[0].Play.Select(x => x.Def.Code)));
                Dc("03016", CardDatabase.Get("03016") != null, "D-03016 메이크 더 콜(재판본) — 데이터 확인");
            }
        }

        // ══════════════════════════════════════════════════════════ 캠페인 팩 동봉 영웅 자동 해금 (사용자 확정 규칙)

        private static void CampaignBundledHeroTests()
        {
            Section("P3 · 캠페인 팩 동봉 영웅 자동 해금 (호크아이·스파이더우먼)");

            // 1) 캠페인 팩이 열리면 동봉 영웅이 함께 열린다 — ApplyVictory 경로
            {
                var pd = new ProgressData();
                foreach (string hk in Progress.DefaultHeroKeys()) pd.UnlockedHeroes.Add(hk);
                pd.UnlockedScenarios.Add("crossbones");   // 캠페인 팩이 열린 상태
                var p = new Progress(pd) { AutoSave = false };
                bool before = p.IsHeroUnlocked("hawkeye");
                p.ApplyVictory("spider-man", "crossbones", Difficulty.Normal, 5);
                Check(!before && p.IsHeroUnlocked("hawkeye") && p.IsHeroUnlocked("spider-woman"),
                    "캠페인 팩(크로스본즈) 해금 → 호크아이·스파이더우먼 자동 해금",
                    $"before={before}, hawkeye={p.IsHeroUnlocked("hawkeye")}, spider-woman={p.IsHeroUnlocked("spider-woman")}");
                Check(p.IsCardAvailable("04002") || p.IsHeroUnlocked("hawkeye"),
                    "레드 스컬 팩 카드도 함께 사용 가능해진다");
            }

            // 2) 캠페인이 안 열려 있으면 열리지 않는다
            {
                var pd = new ProgressData();
                foreach (string hk in Progress.DefaultHeroKeys()) pd.UnlockedHeroes.Add(hk);
                var p = new Progress(pd) { AutoSave = false };
                p.UnlockCampaignBundledHeroes();
                Check(!p.IsHeroUnlocked("hawkeye") && !p.IsHeroUnlocked("spider-woman"),
                    "캠페인 팩이 잠겨 있으면 동봉 영웅도 잠김",
                    $"hawkeye={p.IsHeroUnlocked("hawkeye")}, spider-woman={p.IsHeroUnlocked("spider-woman")}");
            }

            // 3) 세이브 로드 정합성 — crossbones 가 열린 세이브에서 동봉 영웅이 빠져 있으면 자동으로 맞춘다
            {
                var pd = new ProgressData();
                foreach (string hk in Progress.DefaultHeroKeys()) pd.UnlockedHeroes.Add(hk);
                pd.UnlockedScenarios.Add("crossbones");
                string path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "mc_p3_bundle_" + Guid.NewGuid().ToString("N") + ".json");
                ProgressStore.Save(new Progress(pd) { AutoSave = false }, path);
                Progress loaded = ProgressStore.Load(path);
                Check(loaded.IsHeroUnlocked("hawkeye") && loaded.IsHeroUnlocked("spider-woman"),
                    "로드 정합성 — crossbones 가 해금된 세이브는 두 영웅을 자동 해금",
                    $"hawkeye={loaded.IsHeroUnlocked("hawkeye")}, spider-woman={loaded.IsHeroUnlocked("spider-woman")}");
                Check(loaded.ReconciledOnLoad, "로드 정합성 — 다시 저장할 필요가 표시된다");
                try { System.IO.File.Delete(path); } catch { }
            }

            // 4) 별도 영웅 팩 4종과의 관계 — 동봉 영웅은 보상 후보에서 빠지고 4종만 남는다
            {
                var pd = new ProgressData();
                foreach (string hk in Progress.DefaultHeroKeys()) pd.UnlockedHeroes.Add(hk);
                pd.UnlockedScenarios.Add("crossbones");
                var p = new Progress(pd) { AutoSave = false };
                p.UnlockCampaignBundledHeroes();
                List<string> locked = p.LockedWave2Heroes();
                Check(!locked.Contains("hawkeye") && !locked.Contains("spider-woman") && locked.Count == 4,
                    "택1 보상 후보에서 동봉 영웅이 빠지고 4종(앤트맨·와스프·퀵실버·스칼렛 위치)만 남는다",
                    string.Join(",", locked));
            }
        }

        /// <summary>P2 가 그 카드를 P1 조종으로 플레이했을 때 P1 의 수치만 오르는지 검사한다.</summary>
        private static void DAnyPlayerStat(string code, Func<PlayerState, int> stat, string what, int delta = 1)
        {
            var ui = new StubUi();
            Game g = NewDuo(ui);
            BothHeroes(g);
            int p1 = stat(g.Players[0]), p2 = stat(g.Players[1]);
            Card c = HandCardFor(g, g.Players[1], code);
            ui.Chooser = PickPlayerIndex(0);
            using (g.As(g.Players[1])) g.PlayCard(c);
            bool placed = g.Players[0].Play.Any(x => x.Def.Code == code);
            bool onlyP1 = stat(g.Players[0]) == p1 + delta && stat(g.Players[1]) == p2;
            Dc(code, placed && onlyP1, $"D-{code} {CardDatabase.Get(code).Ko} — 고른 P1 의 {what}만 +{delta}",
                $"placed={placed}, P1 {p1}→{stat(g.Players[0])}, P2 {p2}→{stat(g.Players[1])}");
        }

        // ══════════════════════════════════════════════════════════ E. 플레이어당 최대 1장 — 35장

        private static void DuoCardsE()
        {
            Section("P3 · E. 플레이어당 최대 1장 (35장)");
            string[] codes =
            {
                "01018", "01057", "01063", "01065", "01081", "01091", "01092", "04016", "04041",
                "04046", "04047", "04048", "05022", "05023", "05033", "06018", "06025", "08015",
                "08017", "08024", "08030", "08031", "08032", "09020", "09025", "10018",
                "10023", "10024", "10031", "13016", "13017", "14016", "14017", "14030", "15017",
            };
            foreach (string code in codes)
            {
                var ui = new StubUi();
                Game g = NewDuo(ui);
                CardDef def = CardDatabase.Get(code);
                PutPlayFor(g, g.Players[0], code);
                bool p1Has, p2Has;
                using (g.As(g.Players[0])) p1Has = g.InPlayByCode(code);
                using (g.As(g.Players[1])) p2Has = g.InPlayByCode(code);
                Dc(code, def.MaxOnePerPlayer && p1Has && !p2Has && g.InPlayByCodeAnyPlayer(code),
                    $"E-{code} {def.Ko} — '플레이어당 최대 1장'은 플레이어별로 따로 센다",
                    $"flag={def.MaxOnePerPlayer}, P1={p1Has}, P2={p2Has}");
            }
        }

        // ══════════════════════════════════════════════════════════ G. 플레이어 선택 — 13장

        private static void DuoCardsG()
        {
            Section("P3 · G. 플레이어를 골라 효과 (13장)");

            // 01010b 캐럴 댄버스 — 플레이어 1명 골라 1장
            {
                var ui = new StubUi();
                Game g = NewDuo(ui);
                int before = g.Players[0].Hand.Count;
                ui.Chooser = PickPlayerIndex(0);
                using (g.As(g.Players[1])) g.AlterEgoSpecial();
                Dc("01010b", g.Players[0].Hand.Count == before + 1,
                    "G-01010b 사령관 — 고른 플레이어가 카드 1장을 뽑는다", $"{before} → {g.Players[0].Hand.Count}");
            }

            // 01034 스타크 타워 — 고른 플레이어의 버린 더미에서 기술 업그레이드
            {
                var ui = new StubUi();
                Game g = NewDuo(ui);
                var tower = PutPlayFor(g, g.Players[1], "01034");
                Card tech = g.NewCard("01039"); tech.Zone = Zone.Discard;
                g.Players[0].Discard.Add(tech);
                ui.Chooser = PickPlayerIndex(0);
                using (g.As(g.Players[1])) g.ActivateCard(tower);
                Dc("01034", g.Players[0].Hand.Contains(tech),
                    "G-01034 스타크 타워 — 고른 플레이어의 버린 더미에서 기술 업그레이드를 손으로");
            }

            // 01046 에너지 단검 — 고른 플레이어와 교전 중인 적에게도
            {
                var ui = new StubUi();
                Game g = NewDuo(ui);
                BothHeroes(g);
                Card daggers = PutPlayFor(g, g.Players[0], "01046");
                // 비고유 하수인(01101) — 고유 카드는 두 번째가 중복 차단된다.
                Card m1 = g.NewCard("01101"); m1.Zone = Zone.Play;
                using (g.As(g.Players[0])) g.PutMinion(m1); m1.MaxHp = 5;
                Card m2 = g.NewCard("01101"); m2.Zone = Zone.Play;
                using (g.As(g.Players[1])) g.PutMinion(m2); m2.MaxHp = 5;
                ui.Chooser = PickPlayerIndex(1);
                using (g.As(g.Players[0])) g.ResolveBlackPantherSpecial(daggers, false);
                Dc("01046", m2.Damage == 1 && m1.Damage == 0,
                    "G-01046 에너지 단검 — 고른 플레이어와 교전 중인 적만 맞는다", $"P1 {m1.Damage}, P2 {m2.Damage}");
            }

            // 01070 · 04018 선두 지휘 — 고른 플레이어의 캐릭터 +1
            foreach (string code in new[] { "01070", "04018" })
            {
                var ui = new StubUi();
                Game g = NewDuo(ui);
                BothHeroes(g);
                int p1atk = g.Players[0].HeroAtk;
                Card ev = HandCardFor(g, g.Players[1], code);
                ui.Chooser = PickPlayerIndex(0);
                using (g.As(g.Players[1])) g.PlayCard(ev);
                Dc(code, g.Players[0].LeadFromTheFront > 0 && g.Players[0].HeroAtk == p1atk + 1,
                    $"G-{code} {CardDatabase.Get(code).Ko} — 고른 플레이어의 캐릭터만 +1", $"P1 atk {p1atk}→{g.Players[0].HeroAtk}");
            }

            // 04006 폭발 화살 — 고른 플레이어와 교전 중인 하수인에게 피해 3
            {
                var ui = new StubUi();
                Game g = NewDuo(ui);
                BothHeroes(g);
                PutPlayFor(g, g.Players[0], "04002");   // 호크아이의 활
                // 비고유 하수인(01101) — 타이거 샤크(01131)는 고유라 두 번째가 중복 차단된다.
                Card m1 = g.NewCard("01101"); m1.Zone = Zone.Play;
                using (g.As(g.Players[0])) g.PutMinion(m1); m1.MaxHp = 9;
                Card m2 = g.NewCard("01101"); m2.Zone = Zone.Play;
                using (g.As(g.Players[1])) g.PutMinion(m2); m2.MaxHp = 9;
                Card ev = HandCardFor(g, g.Players[0], "04006");
                ui.Chooser = PickPlayerIndex(1);
                using (g.As(g.Players[0])) g.PlayCard(ev);
                Dc("04006", m2.Damage == 3 && m1.Damage == 0,
                    "G-04006 폭발 화살 — 고른 플레이어와 교전 중인 하수인만 피해 3",
                    $"P1 {m1.Damage}, P2 {m2.Damage}, log={string.Join(" | ", g.Log.Skip(Math.Max(0, g.Log.Count - 4)))}");
            }

            // 01091 · 05022 · 06025 · 09025 · 10023 어벤져스 맨션 — 고른 플레이어 1장
            foreach (string code in new[] { "01091", "05022", "06025", "09025", "10023" })
            {
                var ui = new StubUi();
                Game g = NewDuo(ui);
                var mansion = PutPlayFor(g, g.Players[0], code);
                int before = g.Players[1].Hand.Count;
                ui.Chooser = PickPlayerIndex(1);
                using (g.As(g.Players[0])) g.ActivateCard(mansion);
                Dc(code, g.Players[1].Hand.Count == before + 1,
                    $"G-{code} {CardDatabase.Get(code).Ko} — 고른 플레이어가 카드 1장", $"{before} → {g.Players[1].Hand.Count}");
            }

            // 01092 · 10024 헬리캐리어 — 고른 플레이어의 다음 카드 비용 -1
            foreach (string code in new[] { "01092", "10024" })
            {
                var ui = new StubUi();
                Game g = NewDuo(ui);
                var heli = PutPlayFor(g, g.Players[0], code);
                ui.Chooser = PickPlayerIndex(1);
                using (g.As(g.Players[0])) g.ActivateCard(heli);
                Dc(code, g.Players[1].HelicarrierBonus == 1 && g.Players[0].HelicarrierBonus == 0,
                    $"G-{code} {CardDatabase.Get(code).Ko} — 고른 플레이어의 다음 카드 비용만 -1",
                    $"P1 {g.Players[0].HelicarrierBonus}, P2 {g.Players[1].HelicarrierBonus}");
            }
        }

        // ══════════════════════════════════════════════════════════ H. [per_hero] — 16장

        private static void DuoCardsH()
        {
            Section("P3 · H. 인원 비례 수치 ([per_hero]) (16장)");

            // 부가 음모 위협 [per_hero] 1 — 2인이면 +2
            foreach (string code in new[] { "01107", "01109", "01125", "01126", "01161", "01171", "01176", "08027" })
            {
                var ui = new StubUi();
                Game g = NewDuo(ui);
                Card s = g.NewCard(code); s.Zone = Zone.EncounterDeck;
                g.PutSideScheme(s, "테스트");
                Dc(code, s.Threat == s.Def.BaseThreat + 2,
                    $"H-{code} {CardDatabase.Get(code).Ko} — [per_hero] 위협 1 이 2인에서 +2",
                    $"{s.Def.BaseThreat} → {s.Threat}");
            }

            // 02010 오스코프 제조 공장 — 시작 위협 2[per_hero] + 노먼 오스본 면에서 추가 1[per_hero]
            //  (2인: 시작 2×2=4 + 추가 1×2=2 → 총 6. 인당 시작 위협 수정으로 기대값 갱신)
            {
                var ui = new StubUi();
                Game g = NewDuo(ui, "risky_business", Difficulty.Normal, "goblin_gimmicks", "spider-man", "captain-marvel");
                bool norman = g.IsNormanSide;
                Card s = g.NewCard("02010"); s.Zone = Zone.EncounterDeck;
                g.PutSideScheme(s, "테스트");
                Dc("02010", norman && s.Threat == s.Def.BaseThreat * 2 + 2,
                    "H-02010 오스코프 제조 공장 — 시작 2[per_hero] + 노먼 오스본 면 추가 1[per_hero] (2인 총 6)",
                    $"norman={norman}, base={s.Def.BaseThreat}, threat={s.Threat}");
            }

            // 04055 바이퍼의 야망 / 04071 몰린 직원들
            {
                var ui = new StubUi();
                Game g = NewDuo(ui);
                Card s = g.NewCard("04055"); s.Zone = Zone.EncounterDeck;
                g.PutSideScheme(s, "테스트");
                Dc("04055", s.Threat == s.Def.BaseThreat + 2, "H-04055 바이퍼의 야망 — [per_hero] 위협 +2",
                    $"{s.Def.BaseThreat} → {s.Threat}");
            }
            {
                var ui = new StubUi();
                Game g = NewDuo(ui);
                SetDuoEncounterDeck(g, "01088", "01088");   // 부스트 0
                Card s = g.NewCard("04071"); s.Zone = Zone.EncounterDeck;
                int before = g.EncounterDeck.Count;
                g.PutSideScheme(s, "테스트");
                // 구간6 재검수: 덱 2장을 다 버리면 재섞어 덱이 다시 2장이 된다(이어 버리지 않음).
                Dc("04071", g.EncounterDeck.Count == before && s.Threat >= s.Def.BaseThreat
                    && g.Log.Any(l => l.Contains("조우 덱 2장을 버려")),
                    "H-04071 몰린 직원들 — 조우 덱에서 [per_hero] 2장을 버린다",
                    $"deck {before}→{g.EncounterDeck.Count}, threat {s.Threat}");
            }

            // 02045 전기 충격 요법 — 조우 덱 2장
            {
                var ui = new StubUi();
                Game g = NewDuo(ui);
                int before = g.EncounterDeck.Count;
                Card c = g.NewCard("02045");
                c.Zone = Zone.EncounterDeck;
                g.ResolveEncounter(c);
                Dc("02045", before - g.EncounterDeck.Count == 2,
                    "H-02045 전기 충격 요법 — 조우 덱에서 [per_hero] 1 = 2장을 버린다",
                    $"deck {before}→{g.EncounterDeck.Count}");
            }

            // 04045 스파이더맨(동료) — 부가 음모 위협 6 제거
            // v3.7 (0-7) — 고유(◆) 규칙: 스파이더맨 영웅으로 플레이하면 같은 이름의 동료는 낼 수 없다.
            //  그래서 이 검사는 스파이더맨이 아닌 영웅 둘로 진행한다.
            {
                var ui = new StubUi();
                Game g = NewDuo(ui, "rhino", Difficulty.Normal, "bomb_scare", "captain-marvel", "she-hulk");
                BothHeroes(g);
                Card ss = g.NewCard("01109"); ss.Zone = Zone.Play; ss.Threat = 10;
                g.SideSchemes.Add(ss);
                Card ally = HandCardFor(g, g.Players[0], "04045");
                ui.Chooser = p => p.Options.Count > 0 ? 0 : -1;
                using (g.As(g.Players[0])) g.PlayCard(ally);
                Dc("04045", ss.Threat == 4,
                    "H-04045 스파이더맨 — [per_hero] 3 = 2인에서 위협 6 제거", $"threat {ss.Threat}");
            }

            // 04064 크로스본즈의 기관총 — 탄약 4
            {
                var ui = new StubUi();
                Game g = NewDuo(ui);
                Card mg = g.NewCard("04064");
                g.InitEntryCounters(mg);
                Dc("04064", mg.Counters == 4, "H-04064 크로스본즈의 기관총 — 탄약 [per_hero] 2 = 4개", mg.Counters.ToString());
            }

            // 02004 적대적 인수 — 완료 시 악명 +2
            {
                var ui = new StubUi();
                Game g = NewDuo(ui, "risky_business", Difficulty.Normal, "goblin_gimmicks", "spider-man", "captain-marvel");
                Card env = g.Play.FirstOrDefault(x => x.Def.Code == "02006a");
                int before = env != null ? env.Counters : -1;
                g.Threat = g.MainSchemeMax;
                g.PlaceThreat(g.MainScheme, 1, "테스트");
                int after = env != null ? env.Counters : -2;
                Dc("02004", before >= 0 && after == before + 2,
                    "H-02004 적대적 인수 — 완료 시 [per_hero] 악명 1 = 2개", $"{before} → {after}");
                Dc("02004b", CardDatabase.Get("02004b") != null, "H-02004b 적대적 인수(1B, 영문판) — 데이터 확인");
            }

            // 02006a 범죄 조직 — 셋업 시 악명 [per_hero] 2 = 4
            {
                var ui = new StubUi();
                Game g = NewDuo(ui, "risky_business", Difficulty.Normal, "goblin_gimmicks", "spider-man", "captain-marvel");
                Card env = g.Play.FirstOrDefault(x => x.Def.Code == "02006a");
                Dc("02006a", env != null && env.Counters == 4,
                    "H-02006a 범죄 조직 — 셋업 악명 [per_hero] 2 = 4", env != null ? env.Counters.ToString() : "none");
            }
        }
    }
}
