using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>
    /// v1.9.4 — 완성도 보강: 피에트로 막시모프(14001b) 이미지 · 정전기 갑옷(10031) · 강화 슈트(12018) ·
    /// 전세 역전(15015) — 원작 문구대로 당신의 히어로가 저지했을 때만 반응(동료 저지·직접 제거/격파 제외).
    /// </summary>
    public static partial class Program
    {
        private static void V194(StubUi ui)
        {
            Game g;

            // ══════════════════════════════════════════ 1. 피에트로 막시모프(14001b) 이미지
            Section("v1.9.4 — 피에트로 막시모프(14001b) 이미지 (1)");
            CardDef pietro = CardDatabase.Get("14001b");
            Check(pietro != null && pietro.Ko == "피에트로 막시모프", "14001b 카드 데이터가 있다");
            Check(pietro.Kind == CardType.AlterEgo && pietro.Hand == 6 && pietro.Hp == 9,
                "14001b 는 일상 면(손패 6 · 체력 9)", pietro.Kind + " " + pietro.Hand + "/" + pietro.Hp);
            Check(CardDatabase.All.Count == 4644, "카드 수는 4644장(현행 전체)", CardDatabase.All.Count.ToString());

            string imgDir = FindCardImageDir();
            // 이미지 폴더가 없는 환경(VM 등)에서는 이미지 검사만 생략한다(있으면 전수 검사).
            if (imgDir != null)
            {
                string path = Path.Combine(imgDir, "14001b.png");
                Check(File.Exists(path), "14001b.png 가 있다(텍스트 카드 예외 아님)");
                if (File.Exists(path))
                {
                    int w, h;
                    ImageSize(File.ReadAllBytes(path), out w, out h);
                    Check(w == 300 && h == 419, "14001b.png 는 300×419(영웅 카드 비율)", w + "x" + h);
                }
                // 영웅·일상 카드 이미지에 예외가 하나도 없다 — 전수 확인
                var missing = new List<string>();
                int total = 0;
                foreach (CardDef d in CardDatabase.All.Values)
                {
                    if (d.Kind != CardType.Hero && d.Kind != CardType.AlterEgo) continue;
                    total++;
                    if (!File.Exists(Path.Combine(imgDir, d.Code + ".png"))) missing.Add(d.Code + " " + d.Ko);
                }
                Check(missing.Count == 0, "모든 영웅·일상 카드에 이미지가 있다(예외 없음)", string.Join(", ", missing));
                Check(total >= 35, "영웅·일상 카드 수", total.ToString());
            }

            // ══════════════════════════════════════════ 2. 정전기 갑옷(10031)
            Section("v1.9.4 — 정전기 갑옷(10031): 방어한 뒤 공격한 적에게 피해 1 (2)");

            Check(CardDatabase.Get("10031").Text.Contains("공격을 방어한 뒤"),
                "10031 문구 = 공격을 방어한 뒤 공격한 캐릭터에게 피해 1");

            // ① 히어로가 방어하면 창이 뜨고 공격한 적이 피해 1
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
            g.Form = Form.Hero;
            g.Play.Clear();
            foreach (Card c in g.Hand.ToList()) g.DiscardFromHand(c);
            Card armor = g.NewCard("10031");
            armor.Zone = Zone.Play;
            g.Play.Add(armor);
            ui.Prompts.Clear();
            ui.Chooser = p =>
            {
                if (p.Mode == ChoiceMode.Defense) return p.IndexOfTag("hero");
                if (p.Title == "정전기 갑옷") return 0;
                return 0;
            };
            int vDmg = g.Villain.Damage;
            g.AttackPlayer(2, false, false, "빌런 공격");   // 방어력 3 → 피해 0
            Check(ui.Prompts.Any(p => p.Title == "정전기 갑옷"), "방어한 뒤 정전기 갑옷 창이 뜬다");
            Check(g.Villain.Damage == vDmg + 1, "공격한 빌런에게 피해 1",
                (g.Villain.Damage - vDmg).ToString());
            Check(g.Play.Contains(armor), "정전기 갑옷은 필드에 남는다(버려지지 않는다)");

            // ② 하수인 공격을 방어해도 공격한 하수인이 피해 1
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
            g.Form = Form.Hero;
            g.Play.Clear();
            foreach (Card c in g.Hand.ToList()) g.DiscardFromHand(c);
            g.Play.Add(g.NewCard("10031"));
            g.Play.Last().Zone = Zone.Play;
            Card minion = g.NewCard("04056");   // 하이드라 병사 HP 2
            minion.Zone = Zone.Play;
            minion.MaxHp = minion.Def.Hp;
            g.Minions.Add(minion);
            ui.Prompts.Clear();
            ui.Chooser = p =>
            {
                if (p.Mode == ChoiceMode.Defense) return p.IndexOfTag("hero");
                if (p.Title == "정전기 갑옷") return 0;
                return 0;
            };
            g.AttackPlayer(1, false, false, minion.Name, true, minion);
            Check(minion.Damage == 1 || !g.Minions.Contains(minion),
                "방어한 뒤 공격한 하수인에게 피해 1", minion.Damage + "/" + minion.MaxHp);

            // ③ 기술 절도(12026)가 깔리면 [[기술]] 카드라 본문이 무효 — 창이 뜨지 않는다
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
            g.Form = Form.Hero;
            g.Play.Clear();
            foreach (Card c in g.Hand.ToList()) g.DiscardFromHand(c);
            Card armor2 = g.NewCard("10031");
            armor2.Zone = Zone.Play;
            g.Play.Add(armor2);
            Card theft = g.NewCard("12026");
            theft.Zone = Zone.Play;
            g.SideSchemes.Add(theft);
            Check(g.IsTextBlanked(CardDatabase.Get("10031")), "10031 은 [[기술]] 플레이어 카드라 기술 절도 대상");
            ui.Prompts.Clear();
            ui.Chooser = p => p.Mode == ChoiceMode.Defense ? p.IndexOfTag("hero") : 0;
            vDmg = g.Villain.Damage;
            g.AttackPlayer(2, false, false, "빌런 공격");
            Check(!ui.Prompts.Any(p => p.Title == "정전기 갑옷"), "기술 절도가 있으면 정전기 갑옷 창이 뜨지 않는다");
            Check(g.Villain.Damage == vDmg, "기술 절도가 있으면 피해도 주지 않는다",
                (g.Villain.Damage - vDmg).ToString());
            g.SideSchemes.Remove(theft);
            ui.Prompts.Clear();
            ui.Chooser = p => p.Mode == ChoiceMode.Defense ? p.IndexOfTag("hero") : 0;
            g.AttackPlayer(2, false, false, "빌런 공격");
            Check(ui.Prompts.Any(p => p.Title == "정전기 갑옷"), "기술 절도를 치우면 다시 창이 뜬다");

            // ④ 동료가 방어하면 히어로가 방어한 것이 아니다 — 창이 뜨지 않는다
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
            g.Form = Form.Hero;
            g.Play.Clear();
            foreach (Card c in g.Hand.ToList()) g.DiscardFromHand(c);
            Card armor3 = g.NewCard("10031");
            armor3.Zone = Zone.Play;
            g.Play.Add(armor3);
            Card tigra = g.NewCard("01051");    // 티그라
            tigra.Zone = Zone.Play;
            tigra.MaxHp = tigra.Def.Hp;
            g.Play.Add(tigra);
            ui.Prompts.Clear();
            ui.Chooser = p => p.Mode == ChoiceMode.Defense ? p.IndexOfTag("ally") : 0;
            vDmg = g.Villain.Damage;
            g.AttackPlayer(2, false, false, "빌런 공격");
            Check(!ui.Prompts.Any(p => p.Title == "정전기 갑옷"), "동료가 방어했을 때는 창이 뜨지 않는다");
            Check(g.Villain.Damage == vDmg, "동료 방어 뒤에는 피해가 없다", (g.Villain.Damage - vDmg).ToString());

            // ⑤ 갑옷이 없으면 아무 일도 없다
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
            g.Form = Form.Hero;
            g.Play.Clear();
            foreach (Card c in g.Hand.ToList()) g.DiscardFromHand(c);
            ui.Prompts.Clear();
            ui.Chooser = p => p.Mode == ChoiceMode.Defense ? p.IndexOfTag("hero") : 0;
            g.AttackPlayer(2, false, false, "빌런 공격");
            Check(!ui.Prompts.Any(p => p.Title == "정전기 갑옷"), "갑옷이 없으면 창이 없다");

            // ══════════════════════════════════════════ 3. 강화 슈트(12018)
            Section("v1.9.4 — 강화 슈트(12018): 장착한 동료 최대 체력 +2 (3)");

            Check(CardDatabase.Get("12018").Text.Contains("최대 체력 +2"), "12018 문구 = 장착된 동료는 최대 체력 +2");

            // ① 장착하면 즉시 최대 체력 +2 (피해는 그대로)
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
            g.Form = Form.Hero;
            g.Play.Clear();
            foreach (Card c in g.Hand.ToList()) g.DiscardFromHand(c);
            Card ally = g.NewCard("01051");     // 티그라 (기본 체력 5)
            ally.Zone = Zone.Play;
            ally.MaxHp = ally.Def.Hp;
            ally.Damage = 1;
            g.Play.Add(ally);
            int baseHp = ally.Def.Hp;
            Card suit = GiveCard(g, "12018");
            ui.Prompts.Clear();
            ui.Chooser = p => 0;
            g.PlayCard(suit);
            Check(ally.Attachments.Contains(suit), "강화 슈트가 동료에게 장착된다");
            Check(suit.Host == ally, "장착 대상(Host)이 동료로 기록된다");
            Check(ally.MaxHp == baseHp + 2, "장착 즉시 최대 체력 +2",
                ally.MaxHp + " / 기대 " + (baseHp + 2));
            Check(ally.Damage == 1, "최대 체력 증가는 치료가 아니다(피해 그대로)", ally.Damage.ToString());

            // ② 동료가 없으면 비용을 내기 전에 막는다
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
            g.Form = Form.Hero;
            g.Play.Clear();
            Card suit2 = GiveCard(g, "12018");
            string block = g.PlayBlockReason(suit2);
            Check(block != null && block.Contains("강화 슈트"), "동료가 없으면 플레이 전에 막힌다", block ?? "막히지 않음");
            int handBefore = g.Hand.Count;
            ui.Chooser = p => 0;
            g.PlayCard(suit2);
            Check(g.Hand.Contains(suit2) && g.Hand.Count == handBefore, "막히면 카드도 비용도 그대로다");

            // ③ 동료당 최대 1장 — 이미 장착된 동료뿐이면 막는다
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
            g.Form = Form.Hero;
            g.Play.Clear();
            foreach (Card c in g.Hand.ToList()) g.DiscardFromHand(c);
            Card only = g.NewCard("01051");
            only.Zone = Zone.Play;
            only.MaxHp = only.Def.Hp;
            g.Play.Add(only);
            Card first = g.NewCard("12018");
            first.Zone = Zone.Play;
            first.Host = only;
            only.Attachments.Add(first);
            g.RecalcIdentity();
            Card suit3 = GiveCard(g, "12018");
            string block2 = g.PlayBlockReason(suit3);
            Check(block2 != null && block2.Contains("강화 슈트"), "동료당 최대 1장(이미 붙은 동료뿐이면 막힌다)", block2 ?? "막히지 않음");

            // ④ 부착이 해제되면 최대 체력이 원래대로 돌아온다
            int boosted = only.MaxHp;
            g.DiscardAnyInPlay(first, "테스트");
            Check(only.MaxHp == only.Def.Hp, "부착이 해제되면 최대 체력이 원래대로",
                only.MaxHp + " / 기대 " + only.Def.Hp + " (붙었을 때 " + boosted + ")");
            Check(first.Host == null && !only.Attachments.Contains(first), "장착 관계도 끊긴다");

            // ⑤ 동료가 필드를 떠나면 장착물도 함께 버려지고 체력이 초기화된다
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
            g.Form = Form.Hero;
            g.Play.Clear();
            foreach (Card c in g.Hand.ToList()) g.DiscardFromHand(c);
            Card doomed = g.NewCard("01051");
            doomed.Zone = Zone.Play;
            doomed.MaxHp = doomed.Def.Hp;
            g.Play.Add(doomed);
            Card worn = g.NewCard("12018");
            worn.Zone = Zone.Play;
            worn.Host = doomed;
            doomed.Attachments.Add(worn);
            g.RecalcIdentity();
            Check(doomed.MaxHp == doomed.Def.Hp + 2, "동료가 +2 를 얻은 상태", doomed.MaxHp.ToString());
            g.DiscardFromPlay(doomed, "테스트");
            Check(!g.Play.Contains(doomed) && g.Discard.Contains(doomed), "동료가 필드를 떠난다");
            Check(g.Discard.Contains(worn), "장착물(강화 슈트)도 함께 버려진다");
            Check(worn.Host == null && doomed.Attachments.Count == 0, "장착 관계가 남지 않는다");
            Check(doomed.MaxHp == doomed.Def.Hp, "떠난 동료의 최대 체력도 초기화된다", doomed.MaxHp.ToString());

            // ⑦ 최대 체력이 줄어 누적 피해가 최대 체력 이상이 되면 그 동료는 격파된다
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
            g.Form = Form.Hero;
            g.Play.Clear();
            foreach (Card c in g.Hand.ToList()) g.DiscardFromHand(c);
            Card fragile = g.NewCard("01051");     // 티그라 (기본 체력 5)
            fragile.Zone = Zone.Play;
            fragile.MaxHp = fragile.Def.Hp;
            g.Play.Add(fragile);
            Card fragileSuit = g.NewCard("12018");
            fragileSuit.Zone = Zone.Play;
            fragileSuit.Host = fragile;
            fragile.Attachments.Add(fragileSuit);
            g.RecalcIdentity();
            fragile.Damage = 5;                    // 최대 7 → 피해 5
            Check(g.Play.Contains(fragile), "최대 체력 7 · 피해 5 → 살아 있다", fragile.MaxHp + "/" + fragile.Damage);
            g.DiscardAnyInPlay(fragileSuit, "테스트");
            Check(!g.Play.Contains(fragile) && g.Discard.Contains(fragile),
                "부착이 떨어져 최대 체력 = 피해가 되면 그 동료는 격파된다",
                fragile.MaxHp + "/" + fragile.Damage);

            // ⑥ 핌 카운터 동료(12011)의 체력 계산이 재계산에 덮이지 않는다
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "ant-man");
            g.Form = Form.Hero;
            g.Play.Clear();
            Card pymAlly = g.NewCard("12011");
            pymAlly.Zone = Zone.Play;
            pymAlly.MaxHp = 0;
            pymAlly.Counters = 2;
            g.Play.Add(pymAlly);
            g.RecalcIdentity();
            Check(pymAlly.MaxHp == 2, "핌 카운터 2개 → 최대 체력 2", pymAlly.MaxHp.ToString());
            Card pymSuit = g.NewCard("12018");
            pymSuit.Zone = Zone.Play;
            pymSuit.Host = pymAlly;
            pymAlly.Attachments.Add(pymSuit);
            g.RecalcIdentity();
            Check(pymAlly.MaxHp == 4, "핌 카운터 2개 + 강화 슈트 = 최대 체력 4", pymAlly.MaxHp.ToString());

            // ══════════════════════════════════════════ 4. 전세 역전(15015) — 당신의 히어로가 저지했을 때만
            Section("v1.9.4 — 전세 역전(15015): 히어로 저지에만 반응 (4)");

            Check(CardDatabase.Get("15015").Text.Contains("당신의 히어로가 저지해"),
                "15015 문구 = 당신의 히어로가 저지해 음모의 위협을 모두 제거한 뒤");

            // ① 기본 저지(히어로) — 창은 한 번만 뜨고 피해 3
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
            g.Form = Form.Hero;
            GiveCard(g, "15015");
            g.Threat = 1;
            ui.Prompts.Clear();
            ui.Chooser = p => p.Title == "전세 역전" ? 0 : 0;
            vDmg = g.Villain.Damage;
            g.HeroBasicThwart();
            Check(g.Threat == 0, "기본 저지로 메인 음모 위협을 모두 제거", g.Threat.ToString());
            Check(ui.Prompts.Count(p => p.Title == "전세 역전") == 1, "히어로 기본 저지 — 창은 한 번만 뜬다(중복 없음)",
                ui.Prompts.Count(p => p.Title == "전세 역전").ToString());
            Check(g.Villain.Damage == vDmg + 3, "반응으로 적 하나에게 피해 3", (g.Villain.Damage - vDmg).ToString());

            // ② 기본 저지에서 넘어가면 창이 한 번 뜨고 끝난다(두 번째 창 없음)
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
            g.Form = Form.Hero;
            GiveCard(g, "15015");
            g.Threat = 1;
            ui.Prompts.Clear();
            ui.Chooser = p => p.Title == "전세 역전" ? -1 : 0;
            vDmg = g.Villain.Damage;
            g.HeroBasicThwart();
            Check(ui.Prompts.Count(p => p.Title == "전세 역전") == 1, "넘어가도 창이 두 번 뜨지 않는다",
                ui.Prompts.Count(p => p.Title == "전세 역전").ToString());
            Check(g.Villain.Damage == vDmg, "넘어가면 피해가 없다", (g.Villain.Damage - vDmg).ToString());

            // ③ (저지) 히어로 이벤트가 쓰는 공통 경로(HeroThwart) — 부가 음모가 0 이 되면 창이 뜬다
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
            g.Form = Form.Hero;
            GiveCard(g, "15015");
            Card side = g.NewCard("01125");     // 방어 네트워크(부가 음모)
            g.PutSideScheme(side, "테스트");
            side.Threat = 2;
            ui.Prompts.Clear();
            ui.Chooser = p => p.Title == "전세 역전" ? 0 : 0;
            vDmg = g.Villain.Damage;
            g.RemoveThreat(side, 2, "정의를 위해!", ThreatRemovalSource.HeroThwart);
            Check(ui.Prompts.Any(p => p.Title == "전세 역전"), "히어로 저지 이벤트로 0이 되어도 창이 뜬다");
            Check(g.Villain.Damage == vDmg + 3, "전세 역전: 적 하나에게 피해 3", (g.Villain.Damage - vDmg).ToString());
            Check(!g.SideSchemes.Contains(side), "위협이 0이 된 부가 음모는 격파된다");

            // ④ 실제 카드 — 정의를 위해!(01060) 를 플레이해 부가 음모의 마지막 위협을 지우면 창이 뜬다
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
            g.Form = Form.Hero;
            foreach (Card c in g.Hand.ToList()) g.DiscardFromHand(c);
            Card forJustice = g.NewCard("01060");
            forJustice.Zone = Zone.Hand;
            g.Hand.Add(forJustice);
            Card tideCard = g.NewCard("15015");
            tideCard.Zone = Zone.Hand;
            g.Hand.Add(tideCard);
            for (int i = 0; i < 8; i++) { Card r = g.NewCard("01088"); r.Zone = Zone.Hand; g.Hand.Add(r); }
            Card side2 = g.NewCard("01125");
            g.PutSideScheme(side2, "테스트");
            side2.Threat = 3;
            g.Threat = 0;
            ui.Prompts.Clear();
            ui.Chooser = p =>
            {
                if (p.Title == "음모 선택") return p.Options.FindIndex(o => ReferenceEquals(o.Tag, side2));
                if (p.Title == "전세 역전") return 0;
                return 0;
            };
            vDmg = g.Villain.Damage;
            g.PlayCard(forJustice);
            Check(side2.Threat == 0, "정의를 위해! 로 부가 음모 위협 3 제거", side2.Threat.ToString());
            Check(ui.Prompts.Count(p => p.Title == "전세 역전") == 1, "실제 히어로 저지 이벤트 플레이 — 창이 한 번 뜬다",
                ui.Prompts.Count(p => p.Title == "전세 역전").ToString());
            Check(g.Villain.Damage == vDmg + 3, "실제 이벤트 뒤 전세 역전: 피해 3", (g.Villain.Damage - vDmg).ToString());

            // ⑤ 동료 저지 — 히어로가 저지한 것이 아니므로 창이 뜨지 않는다
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
            g.Form = Form.Hero;
            g.Play.Clear();
            foreach (Card c in g.Hand.ToList()) g.DiscardFromHand(c);
            Card thwartAlly = g.NewCard("01059");    // 제시카 존스 (저지 1)
            thwartAlly.Zone = Zone.Play;
            thwartAlly.MaxHp = thwartAlly.Def.Hp;
            g.Play.Add(thwartAlly);
            Card tide = g.NewCard("15015");
            tide.Zone = Zone.Hand;
            g.Hand.Add(tide);
            for (int i = 0; i < 6; i++) { Card r = g.NewCard("01088"); r.Zone = Zone.Hand; g.Hand.Add(r); }
            g.Threat = 1;
            ui.Prompts.Clear();
            ui.Chooser = p => p.Title == "전세 역전" ? 0 : 0;
            vDmg = g.Villain.Damage;
            g.AllyThwart(thwartAlly, g.MainScheme);
            Check(g.Threat == 0, "동료 저지로 위협을 모두 제거", g.Threat.ToString());
            Check(!ui.Prompts.Any(p => p.Title == "전세 역전"), "동료 저지로 0이 되어도 창이 뜨지 않는다");
            Check(g.Villain.Damage == vDmg, "동료 저지 뒤에는 피해도 없다", (g.Villain.Damage - vDmg).ToString());

            // ⑥ 음모 직접 격파('격파' 경로) — 저지가 아니므로 창이 뜨지 않는다
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
            g.Form = Form.Hero;
            GiveCard(g, "15015");
            Card side3 = g.NewCard("01125");
            g.PutSideScheme(side3, "테스트");
            side3.Threat = 2;
            ui.Prompts.Clear();
            ui.Chooser = p => p.Title == "전세 역전" ? 0 : 0;
            vDmg = g.Villain.Damage;
            g.RemoveThreat(side3, side3.Threat, "격파");
            Check(!g.SideSchemes.Contains(side3), "부가 음모는 격파된다");
            Check(!ui.Prompts.Any(p => p.Title == "전세 역전"), "직접 격파로 0이 되면 창이 뜨지 않는다");
            Check(g.Villain.Damage == vDmg, "격파 뒤에는 피해도 없다", (g.Villain.Damage - vDmg).ToString());

            // ⑦ 저지 아이콘이 없는 능력(서포트 감시팀) — 저지가 아니므로 창이 없다
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
            g.Form = Form.Hero;
            GiveCard(g, "15015");
            g.Threat = 1;
            ui.Prompts.Clear();
            ui.Chooser = p => 0;
            g.RemoveThreat(g.MainScheme, 1, "감시팀");
            Check(g.Threat == 0, "감시팀으로 위협을 모두 제거", g.Threat.ToString());
            Check(!ui.Prompts.Any(p => p.Title == "전세 역전"), "서포트 능력(저지 아님)으로 0이 되면 창이 없다");

            // ⑧ 공격의 부수 효과(난전 속으로) — (공격) 카드가 지운 위협은 저지가 아니다
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
            g.Form = Form.Hero;
            GiveCard(g, "15015");
            g.Threat = 2;
            ui.Prompts.Clear();
            ui.Chooser = p => 0;
            g.RemoveThreat(g.MainScheme, 2, "난전 속으로");
            Check(g.Threat == 0, "난전 속으로로 위협을 모두 제거", g.Threat.ToString());
            Check(!ui.Prompts.Any(p => p.Title == "전세 역전"), "공격 부수 효과로 0이 되면 창이 없다");

            // ⑨ 일상 행동 저지 이벤트(법률 실무 01023) — 히어로가 저지한 것이 아니다
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
            GiveCard(g, "15015");
            g.Form = Form.AlterEgo;
            g.Threat = 1;
            ui.Prompts.Clear();
            ui.Chooser = p => 0;
            g.RemoveThreat(g.MainScheme, 1, "법률 실무");
            Check(g.Threat == 0, "법률 실무로 위협을 모두 제거", g.Threat.ToString());
            Check(!ui.Prompts.Any(p => p.Title == "전세 역전"), "일상 행동(저지)으로 0이 되면 창이 없다 — 히어로가 저지하지 않았다");

            // ⑩ (저지) 히어로 업그레이드 능력(마크 V 헬멧 01037) — 실제 클릭 경로로 창 + 피해 3
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
            g.Form = Form.Hero;
            GiveCard(g, "15015");
            Card helmet = g.NewCard("01037");
            helmet.Zone = Zone.Play;
            g.Play.Add(helmet);
            g.Threat = 1;
            ui.Prompts.Clear();
            ui.Chooser = p =>
            {
                if (p.Title == "음모 선택") return p.Options.FindIndex(o => ReferenceEquals(o.Tag, g.MainScheme));
                if (p.Title == "전세 역전") return 0;
                return 0;
            };
            vDmg = g.Villain.Damage;
            g.ActivateCard(helmet);
            Check(g.Threat == 0, "마크 V 헬멧으로 위협을 모두 제거", g.Threat.ToString());
            Check(ui.Prompts.Count(p => p.Title == "전세 역전") == 1, "히어로 업그레이드 (저지) 능력 — 창이 한 번 뜬다",
                ui.Prompts.Count(p => p.Title == "전세 역전").ToString());
            Check(g.Villain.Damage == vDmg + 3, "히어로 능력 뒤 전세 역전: 피해 3", (g.Villain.Damage - vDmg).ToString());

            // ⑪ 위협이 남으면 창이 뜨지 않는다
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
            g.Form = Form.Hero;
            GiveCard(g, "15015");
            g.Threat = 4;
            ui.Prompts.Clear();
            ui.Chooser = p => 0;
            g.HeroBasicThwart();
            Check(g.Threat > 0, "위협이 남는다", g.Threat.ToString());
            Check(!ui.Prompts.Any(p => p.Title == "전세 역전"), "위협이 남으면 창이 없다");

            // ⑫ 손에 전세 역전이 없으면 창이 없다
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
            g.Form = Form.Hero;
            foreach (Card c in g.Hand.ToList()) g.DiscardFromHand(c);
            for (int i = 0; i < 6; i++) { Card r = g.NewCard("01088"); r.Zone = Zone.Hand; g.Hand.Add(r); }
            g.Threat = 1;
            ui.Prompts.Clear();
            ui.Chooser = p => 0;
            g.HeroBasicThwart();
            Check(g.Threat == 0, "위협은 모두 제거", g.Threat.ToString());
            Check(!ui.Prompts.Any(p => p.Title == "전세 역전"), "카드가 없으면 창도 없다");

            // ⑬ 기술 절도와 무관한 카드임을 확인(15015 는 [[기술]] 이 아니다)
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
            g.SideSchemes.Add(g.NewCard("12026"));
            Check(!g.IsTextBlanked(CardDatabase.Get("15015")), "15015 는 [[기술]] 카드가 아니라 기술 절도 대상이 아니다");
        }
    }
}
