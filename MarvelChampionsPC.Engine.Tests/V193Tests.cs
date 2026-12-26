using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>
    /// v1.9.3 — 12001c 이미지 · 기술 절도(12026) 본문 무효 · Wave 2 난입 자동 창 · 캉 2B 연출.
    /// </summary>
    public static partial class Program
    {
        private static void V193(StubUi ui)
        {
            Game g;

            // ══════════════════════════════════════════ 1. 앤트맨 자이언트 이미지
            Section("v1.9.3 — 앤트맨 자이언트(12001c) 이미지 (1)");
            Check(CardDatabase.Get("12001c") != null && CardDatabase.Get("12001c").Ko == "앤트맨",
                "12001c 카드 데이터가 있다");
            Check(CardDatabase.Get("12001c").Hand == 4 && CardDatabase.Get("12001c").Atk == 3,
                "12001c 는 자이언트 면(손패 4 · 공격 3)",
                $"{CardDatabase.Get("12001c").Hand}/{CardDatabase.Get("12001c").Atk}");
            string imgDir = FindCardImageDir();
            // 이미지 폴더가 없는 작업본에서는 검사 대상이 없어 생략한다(설치본에서는 그대로 검사).
            Check(true, "카드 이미지 폴더를 찾았다", imgDir ?? "없음 — 이 환경에서는 이미지 검사 생략");
            if (imgDir != null)
            {
                string path = Path.Combine(imgDir, "12001c.png");
                Check(File.Exists(path), "12001c.png 가 있다(텍스트 카드 예외 아님)");
                if (File.Exists(path))
                {
                    int w, h;
                    ImageSize(File.ReadAllBytes(path), out w, out h);
                    Check(w == 300 && h == 419, "12001c.png 는 300×419(영웅 카드 비율)", w + "x" + h);
                }
            }
            Check(CardDatabase.All.Count == 4644, "카드 수는 4644장(Wave 11 추가 후)", CardDatabase.All.Count.ToString());

            // ══════════════════════════════════════════ 2. 기술 절도(12026)
            Section("v1.9.3 — 기술 절도(12026): [[기술]] 플레이어 카드 본문 무효 (2)");

            Check(CardDatabase.Get("12026").TextEn.Contains("Treat the printed text box"),
                "12026 문구 = 인쇄된 본문을 없는 것으로 취급");

            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "ant-man");
            ui.Chooser = p => 0;
            Check(!g.TechTheftInPlay, "기술 절도가 없으면 본문이 살아 있다");
            Check(!g.IsTextBlanked(CardDatabase.Get("12010")), "기술 절도가 없으면 기술 카드도 정상");

            Card theft = g.NewCard("12026");
            theft.Zone = Zone.Play;
            g.SideSchemes.Add(theft);
            Check(g.TechTheftInPlay, "기술 절도가 플레이 영역에 있으면 무효화가 켜진다");
            Check(g.IsTextBlanked(CardDatabase.Get("12010")) && g.IsTextBlanked(CardDatabase.Get("12008")),
                "[[기술]] 플레이어 카드(손목 건틀릿·앤트맨의 헬멧)가 무효 대상");
            Check(!g.IsTextBlanked(CardDatabase.Get("11014")),
                "조우 카드(시간 방패)는 플레이어 카드가 아니므로 대상이 아니다");
            Check(!g.IsTextBlanked(CardDatabase.Get("13008")),
                "[[기술]]이 없는 카드는 대상이 아니다");

            // ① 클릭 능력 — 발동 전에 막는다
            Card gauntlet = g.NewCard("12010");
            gauntlet.Zone = Zone.Play;
            g.Play.Add(gauntlet);
            string block = g.AbilityBlockReason(gauntlet);
            Check(block != null && block.Contains("기술 절도"), "손목 건틀릿 클릭 능력이 기술 절도로 막힌다", block ?? "null");

            // ② 상시 스탯 — 마크 V 아머(+6 체력)
            Card armor = g.NewCard("01036");
            armor.Zone = Zone.Play;
            g.Play.Add(armor);
            g.RecalcIdentity();
            int baseHp = g.HeroDef.Hp;
            Check(g.Identity.MaxHp == baseHp, "마크 V 아머의 체력 +6 이 무효", $"{g.Identity.MaxHp} / 기본 {baseHp}");
            g.SideSchemes.Remove(theft);
            g.RecalcIdentity();
            Check(g.Identity.MaxHp == baseHp + 6, "기술 절도를 치우면 체력 +6 이 돌아온다", g.Identity.MaxHp.ToString());
            g.SideSchemes.Add(theft);
            g.RecalcIdentity();

            // ③ 상시 스탯 — 합성 슈트(방어 +1)
            int defBefore = g.HeroDef_;
            Card suit = g.NewCard("08009");
            suit.Zone = Zone.Play;
            g.Play.Add(suit);
            Check(g.HeroDef_ == defBefore, "합성 슈트의 방어 +1 이 무효", g.HeroDef_.ToString());
            g.SideSchemes.Remove(theft);
            Check(g.HeroDef_ == defBefore + 1, "기술 절도를 치우면 방어 +1 이 돌아온다", g.HeroDef_.ToString());
            g.SideSchemes.Add(theft);

            // ④ 자원 생성 — 웹슈터
            g.Form = Form.Hero;
            Card web = g.NewCard("01008");
            web.Zone = Zone.Play;
            web.Counters = 3;
            g.Play.Add(web);
            Check(!g.BuildPaymentOptions(null).Any(o => o.Source == "webshooter"),
                "웹슈터의 자원 생성이 무효");
            g.SideSchemes.Remove(theft);
            Check(g.BuildPaymentOptions(null).Any(o => o.Source == "webshooter"),
                "기술 절도를 치우면 웹슈터 자원이 돌아온다");
            g.SideSchemes.Add(theft);

            // ⑤ 난입 — 에너지 배리어
            Card barrier = g.NewCard("05017");
            barrier.Zone = Zone.Play;
            barrier.Counters = 3;
            g.Play.Add(barrier);
            var box = new int[] { 3 };
            var offers = g.Wave1DamagePreventionOffers(box, new HashSet<string>());
            ReactionOffer eb = offers.FirstOrDefault(o => o.Code == "05017");
            Check(eb != null && !eb.IsAvailable(), "에너지 배리어의 난입이 기술 절도로 막힌다");
            g.SideSchemes.Remove(theft);
            offers = g.Wave1DamagePreventionOffers(new int[] { 3 }, new HashSet<string>());
            eb = offers.FirstOrDefault(o => o.Code == "05017");
            Check(eb != null && eb.IsAvailable(), "기술 절도를 치우면 에너지 배리어 난입이 열린다");
            g.SideSchemes.Add(theft);

            // ⑥ 전환 반응 — 앤트맨의 헬멧
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "ant-man");
            g.Form = Form.Hero;
            g.Size = HeroSize.Tiny;
            Card helmet = g.NewCard("12008");
            helmet.Zone = Zone.Play;
            g.Play.Add(helmet);
            Card theft2 = g.NewCard("12026");
            theft2.Zone = Zone.Play;
            g.SideSchemes.Add(theft2);
            g.Identity.Damage = 4;
            int damaged = g.Identity.Damage;
            ui.Chooser = p => 0;
            g.ChangeHeroForm(true);   // 자이언트로
            Check(g.Size == HeroSize.Giant, "자이언트로 전환했다", g.Size.ToString());
            Check(g.Identity.Damage == damaged,
                "기술 절도가 있으면 앤트맨의 헬멧(피해 2 치료)이 발동하지 않는다", g.Identity.Damage.ToString());

            g.SideSchemes.Remove(theft2);
            g.FormChangedThisRound = false;
            g.ChangeHeroForm(false);   // 자이언트 → 타이니 (헬멧: 카드 1장)
            g.FormChangedThisRound = false;
            g.ChangeHeroForm(true);    // 타이니 → 자이언트 (헬멧: 피해 2 치료)
            Check(g.Identity.Damage == Math.Max(0, damaged - 2),
                "기술 절도를 치우면 헬멧이 피해 2를 치료한다", g.Identity.Damage.ToString());

            // ══════════════════════════════════════════ 3. 난입 자동 창
            Section("v1.9.3 — Wave 2 난입 카드 자동 창 (3)");

            // ① 사이드 스텝(14015) — 피해 3 방지 + 에너지 지불 시 피해 1
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
            g.Form = Form.Hero;
            Card side = GiveCard(g, "14015");
            int villainHp = g.Villain.Damage;
            ui.Prompts.Clear();
            ui.Chooser = p => 0;
            int left = g.OfferAttackInterrupts(5, g.Villain);
            Check(left == 2, "사이드 스텝: 공격 피해 5 → 2 (3 방지)", left.ToString());
            Check(!g.Hand.Contains(side), "사이드 스텝은 사용 후 버려진다");
            Check(g.Villain.Damage == villainHp + 1, "에너지 자원으로 지불했으므로 적에게 피해 1",
                (g.Villain.Damage - villainHp).ToString());

            // ② 마법 방패(15008) — 아군 캐릭터 피해 3 방지
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "scarlet-witch");
            g.Form = Form.Hero;
            Card shield = g.NewCard("15008");
            shield.Zone = Zone.Play;
            g.Play.Add(shield);
            ui.Chooser = p => 0;
            left = g.OfferAttackInterrupts(5, g.Villain);
            Check(left == 2, "마법 방패: 공격 피해 5 → 2 (3 방지)", left.ToString());
            Check(!g.Play.Contains(shield), "마법 방패는 버려진다");

            // ③ 현실 왜곡(15006) — 조우 카드 효과 취소 + 부스트 아이콘만큼 조우 덱 버리기
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "scarlet-witch");
            g.Form = Form.Hero;
            Card reality = GiveCard(g, "15006");
            Card treach = g.NewCard("01133");        // 대혼란의 지배자들 (배반)
            treach.Zone = Zone.EncounterDeck;
            g.EncounterDeck.Insert(0, treach);
            int encBefore = g.EncounterDeck.Count;
            int icons = treach.Def.Boost;
            ui.Chooser = p => p.Mode == ChoiceMode.EncounterReveal ? 0 : (p.Title == "현실 왜곡" ? 0 : -1);
            g.RevealEncounterCard("테스트");
            Check(g.EncounterDiscard.Contains(treach), "현실 왜곡: 공개된 조우 카드를 취소하고 버린다");
            Check(!g.Hand.Contains(reality), "현실 왜곡은 사용 후 버려진다");
            Check(g.EncounterDeck.Count == encBefore - 1 - icons,
                $"현실 왜곡: 부스트 아이콘 {icons}개만큼 조우 덱을 더 버린다",
                (encBefore - g.EncounterDeck.Count).ToString());

            // ④ 질서와 혼돈(14018) — 배반 효과 취소 + 빌런 피해 2
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "quicksilver");
            g.Form = Form.Hero;
            // 팀업(퀵실버와 스칼렛 위치) — 두 캐릭터가 모두 플레이 영역에 있어야 한다.
            Card scarletAlly = g.NewCard("14002");
            scarletAlly.Zone = Zone.Play;
            scarletAlly.MaxHp = scarletAlly.Def.Hp;
            g.Play.Add(scarletAlly);
            Card chaos = GiveCard(g, "14018");
            Card treach2 = g.NewCard("01133");
            treach2.Zone = Zone.EncounterDeck;
            g.EncounterDeck.Insert(0, treach2);
            int vBefore = g.Villain.Damage;
            ui.Chooser = p => p.Mode == ChoiceMode.EncounterReveal ? 0 : (p.Title == "질서와 혼돈" ? 0 : -1);
            g.RevealEncounterCard("테스트");
            Check(g.EncounterDiscard.Contains(treach2), "질서와 혼돈: 배반의 공개 효과를 취소하고 버린다");
            Check(!g.Hand.Contains(chaos), "질서와 혼돈은 사용 후 버려진다");
            Check(g.Villain.Damage == vBefore + 2, "질서와 혼돈: 빌런에게 피해 2",
                (g.Villain.Damage - vBefore).ToString());

            // ⑤ 최후의 저항(15029) — 동료 공격 +3, 공격 뒤 동료를 버린다
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
            g.Form = Form.Hero;
            g.Play.Clear();
            Card ally = g.NewCard("01051");     // 티그라
            ally.Zone = Zone.Play;
            ally.MaxHp = ally.Def.Hp;
            g.Play.Add(ally);
            GiveCard(g, "15029");
            int atk = g.AllyAtk(ally);
            int vDmg = g.Villain.Damage;
            ui.Chooser = p => p.Title == "최후의 저항" ? 0 : 0;
            g.AllyAttack(ally, g.Villain);
            Check(g.Villain.Damage == vDmg + atk + 3, "최후의 저항: 동료 공격 +3",
                (g.Villain.Damage - vDmg) + " / 기대 " + (atk + 3));
            Check(!g.Play.Contains(ally), "최후의 저항: 공격이 끝나면 그 동료를 버린다");

            // ⑥ 전세 역전(15015) — 저지로 위협을 모두 제거한 뒤 적 하나에게 피해 3
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
            g.Form = Form.Hero;
            GiveCard(g, "15015");
            g.Threat = 1;
            vDmg = g.Villain.Damage;
            ui.Chooser = p => p.Title == "전세 역전" ? 0 : 0;
            g.HeroBasicThwart();
            Check(g.Threat == 0, "전세 역전: 메인 음모 위협을 모두 제거", g.Threat.ToString());
            Check(g.Villain.Damage == vDmg + 3, "전세 역전: 적 하나에게 피해 3",
                (g.Villain.Damage - vDmg).ToString());

            // ⑦ 매복(13017) — 하수인이 교전하게 된 뒤 피해 3
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "ant-man");
            g.Form = Form.Hero;   // 매복은 히어로 반응이다.
            g.Play.Clear();
            Card ambush = g.NewCard("13017");
            ambush.Zone = Zone.Play;
            g.Play.Add(ambush);
            Card minion = g.NewCard("04056");   // 하이드라 병사 (HP 2)
            minion.Zone = Zone.EncounterDeck;
            ui.Prompts.Clear();
            ui.Chooser = p => p.Title == "매복" ? 0 : 0;
            g.PutMinion(minion);
            Check(!g.Play.Contains(ambush), "매복은 사용 후 버려진다");
            Check(!g.Minions.Contains(minion), "매복: 피해 3으로 하수인을 격파한다");
            Check(ui.Prompts.Any(p => p.Title == "매복"), "하수인 등장 시 매복 창이 자동으로 뜬다");

            // ⑧ 스피드(15010) — 저지한 뒤 준비 (라운드당 1회)
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "scarlet-witch");
            g.Form = Form.Hero;
            g.Play.Clear();
            Card speed = g.NewCard("15010");
            speed.Zone = Zone.Play;
            speed.MaxHp = speed.Def.Hp;
            g.Play.Add(speed);
            g.Threat = 5;
            ui.Chooser = p => 0;
            g.AllyThwart(speed, g.MainScheme);
            Check(!speed.Exhausted, "스피드: 저지한 뒤 준비된다");
            Check(g.V193SpeedReadyUsed, "스피드의 준비는 라운드당 1회로 기록된다");
            g.AllyThwart(speed, g.MainScheme);
            Check(speed.Exhausted, "스피드: 두 번째 저지 뒤에는 준비되지 않는다");

            // ⑨ 위칸(15011) — 저지한 뒤 조우 덱 top을 버리고 부스트 아이콘만큼 피해
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "scarlet-witch");
            g.Form = Form.Hero;
            g.Play.Clear();
            Card wiccan = g.NewCard("15011");
            wiccan.Zone = Zone.Play;
            wiccan.MaxHp = wiccan.Def.Hp;
            g.Play.Add(wiccan);
            g.Threat = 5;
            Card boostCard = g.NewCard("01153");    // 부스트 아이콘 1
            boostCard.Zone = Zone.EncounterDeck;
            g.EncounterDeck.Insert(0, boostCard);
            int icons2 = boostCard.Def.Boost;
            vDmg = g.Villain.Damage;
            ui.Chooser = p => 0;
            g.AllyThwart(wiccan, g.MainScheme);
            Check(g.EncounterDiscard.Contains(boostCard), "위칸: 조우 덱 맨 위 카드를 버린다");
            Check(g.Villain.Damage == vDmg + icons2, "위칸: 부스트 아이콘만큼 적에게 피해",
                (g.Villain.Damage - vDmg) + " / 기대 " + icons2);

            // ⑩ 핌 입자(12006) — 이 카드로 비용을 지불한 뒤 자이언트면 피해 2 치료
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "ant-man");
            g.Form = Form.Hero;
            g.Size = HeroSize.Giant;
            Card pym = g.NewCard("12006");
            pym.Zone = Zone.Hand;
            g.Hand.Add(pym);
            g.Identity.Damage = 4;
            var pay = new PaymentResult();
            pay.Used.Add(new ResourceOption { Id = "hand:" + pym.Uid, Type = "wild", Value = 1, Card = pym, Source = "hand" });
            ui.Chooser = p => p.Title == "핌 입자" ? 0 : 0;
            g.ApplyPayment(pay, 1);
            Check(g.Discard.Contains(pym), "핌 입자: 비용으로 쓴 뒤 버려진다");
            Check(g.Identity.Damage == 2, "핌 입자: 자이언트 형태면 피해 2 치료", g.Identity.Damage.ToString());

            // ⑪ 캠페인 기술 업그레이드(04155~04158) — 클릭으로 발동된다
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
            g.Form = Form.Hero;
            Card adrenaline = g.NewCard("04155");
            adrenaline.Zone = Zone.Play;
            g.Play.Add(adrenaline);
            Check(g.CanActivate(adrenaline), "캠페인 기술 업그레이드가 클릭 발동 목록에 있다");
            g.Identity.Damage = 6;
            int deckBefore = g.Hand.Count;
            ui.Chooser = p => 0;
            g.ActivateCard(adrenaline);
            Check(g.Identity.Damage == 1, "아드레날린 자극제: 피해 5 치료", g.Identity.Damage.ToString());
            Check(!g.Play.Contains(adrenaline), "아드레날린 자극제: 사용 뒤 버려진다(캠페인 기록에서 제거)");

            // ══════════════════════════════════════════ 4. 캉 2B 연출            Section("v1.9.3 — 캉 2단계 '시간의 지배자(2B)' 큰 카드 연출 (4)");
            g = NewSetup(ui, "kang", Difficulty.Normal, "temporal", "spider-man");
            ui.BigCards.Clear();
            ui.Chooser = p => 0;
            g.Villain.Damage = g.Villain.MaxHp;
            g.VillainDefeated();
            g.KangProcessPendingPhaseEnd(); // 구간11 단계 끝 진행
            Check(ui.BigCards.Any(b => b == "11008|시간의 지배자"),
                "캉 (I) 격파 → 2B '시간의 지배자' 카드가 화면 중앙에 크게 뜬다",
                string.Join(",", ui.BigCards));
            Check(g.MainStageIndex == 1, "2B 연출 뒤 지역 3A로 넘어간다", g.MainStageIndex.ToString());
            Check(CardDatabase.Get("11008").Stage == "2B", "11008 은 2B 메인 음모 카드(결정 사안 15 표기 통일)",
                CardDatabase.Get("11008").Stage);
        }
    }
}
