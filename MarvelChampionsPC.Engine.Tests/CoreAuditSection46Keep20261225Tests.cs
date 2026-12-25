using System;
using System.Collections.Generic;
using System.Linq;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>전수조사 구간46 — 아이스맨·주빌리 팩 + 사우론·아케이드 (2026-12-25).</summary>
    public static partial class Program
    {
        private static Game S46Game(StubUi ui, string hero)
        {
            ui.MultiChooser = null; ui.PayOverride = null; ui.Chooser = p => 0;
            Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", hero, 46);
            g.Form = Form.Hero;
            g.RecalcIdentity();
            return g;
        }

        private static Card S46Play(Game g, string code)
        {
            Card c = g.NewCard(code);
            c.Zone = Zone.Play;
            if (c.Def.Kind == CardType.Ally) c.MaxHp = Math.Max(1, c.Def.Hp);
            g.Play.Add(c);
            return c;
        }

        private static Card S46Minion(Game g, string code)
        {
            Card c = g.NewCard(code);
            c.Zone = Zone.Play;
            c.MaxHp = Math.Max(1, c.Def.Hp);
            c.EngagedWith = g.Active;
            g.Minions.Add(c);
            return c;
        }

        private static void CoreAuditSection46Keep20261225(StubUi ui)
        {
            Section("전수조사 구간46 (2026-12-25)");

            // E1 허스크 — [energy] 소비 시 이번 사용 +1 (Tag 전달)
            {
                Game g = S46Game(ui, "jubilee");
                Card husk = S46Play(g, "47012");
                g.Hand.Clear();
                Card res = g.NewCard("47010a"); res.Zone = Zone.Hand; g.Hand.Add(res); // energy+mental
                int calls = 0;
                ui.Chooser = p => p.Title == "허스크" ? (calls++ == 0 ? 0 : -1) : 0;
                int bonus = g.W84OfferHusk(husk);
                Check(bonus == 1, "E1 허스크 [energy] → +1", "bonus=" + bonus);
                Check(g.W84HuskReadyPending == null, "E1 허스크 [energy]가 준비로 새지 않음");
            }

            // E2 주빌리 자원 — 결제에 쓰면 소진
            {
                Game g = S46Game(ui, "jubilee");
                var opts = new List<ResourceOption>();
                g.W84AddResourceOptions(opts, null);
                ResourceOption opt = opts.FirstOrDefault(o => o.Source == "w84jubilee");
                Check(opt != null, "E2 주빌리 자원 옵션 제시");
                if (opt != null)
                {
                    var pay = new PaymentResult();
                    pay.Used.Add(opt);
                    g.ApplyPayment(pay, 1);
                    Check(g.Identity.Exhausted, "E2 주빌리 자원 사용 시 소진");
                }
            }

            // E3 극저온 지각 — 기본 공격 소진 뒤 준비가 남는다
            {
                Game g = S46Game(ui, "iceman");
                S46Play(g, "46005");
                g.Deck.Clear();
                Card ice = g.NewCard("46006"); ice.Zone = Zone.Deck; g.Deck.Add(ice); // [[얼음]]
                ui.Chooser = p => 0; // 얼어붙어라 장착 + 극저온 지각 사용
                int hp = g.Villain.MaxHp - g.Villain.Damage;
                g.HeroBasicAttack();
                Check(g.Villain.MaxHp - g.Villain.Damage < hp, "E3 기본 공격 피해");
                Check(!g.Identity.Exhausted, "E3 극저온 지각 준비가 공격 뒤에도 유지",
                    "exh=" + g.Identity.Exhausted);
            }

            // E4 싱크 — 동료 기본 공격/저지에도 +1
            {
                Game g = S46Game(ui, "jubilee");
                S46Play(g, "47018");
                Card ally = S46Play(g, "47002"); // 울버린 공격 3
                ui.Chooser = p => 0;
                int hp = g.Villain.MaxHp - g.Villain.Damage;
                g.AllyAttack(ally, g.Villain);
                Check(hp - (g.Villain.MaxHp - g.Villain.Damage) == 4, "E4 싱크 동료 기본 공격 3+1",
                    "dealt=" + (hp - (g.Villain.MaxHp - g.Villain.Damage)));
            }
            {
                Game g = S46Game(ui, "jubilee");
                S46Play(g, "47018");
                Card ally = S46Play(g, "47011"); // 체임버 저지 2
                g.Threat = 10;
                ui.Chooser = p => 0;
                g.AllyThwart(ally, g.MainScheme);
                Check(g.Threat == 7, "E4 싱크 동료 기본 저지 2+1", "threat=" + g.Threat);
            }

            // E5 휴대전화 — 눈 클론 저지 불가(소모 없음), 샤크걸 +1, 싱크 동료
            {
                Game g = S46Game(ui, "jubilee");
                Card phone = S46Play(g, "47019"); phone.Counters = 3;
                S46Play(g, "46003"); // 눈 클론
                ui.Chooser = p => p.Title == "휴대전화" && p.Options.Count == 2 ? 1 : 0; // 기본 저지
                g.W84CellPhoneAction(phone);
                Check(phone.Counters == 3 && !phone.Exhausted, "E5 휴대전화 눈 클론 저지 차단·미소모");
            }
            {
                Game g = S46Game(ui, "jubilee");
                Card phone = S46Play(g, "47019"); phone.Counters = 3;
                S46Play(g, "46012"); // 샤크걸 공격 2
                Card att = g.NewCard("46014"); att.Zone = Zone.Play; att.Host = g.Villain;
                g.Villain.Attachments.Add(att); // 대상 업그레이드 1장
                ui.Chooser = p => p.Title.Contains("캐릭터") ? p.Options.Count - 1 : 0;
                int hp = g.Villain.MaxHp - g.Villain.Damage;
                g.W84CellPhoneAction(phone);
                Check(hp - (g.Villain.MaxHp - g.Villain.Damage) == 4,
                    "E5 휴대전화 샤크걸 2+1(전화)+1(샤크걸)=4",
                    "dealt=" + (hp - (g.Villain.MaxHp - g.Villain.Damage)));
            }

            // E6 장착 대상 없음 — 쇄도 후 버림, 빌런 미장착
            foreach (string code in new[] { "46027", "47026", "47027" })
            {
                Game g = S46Game(ui, "jubilee");
                ui.Chooser = p => 0;
                int facedown = g.Active.FacedownEncounters.Count;
                g.ResolveEncounter(g.NewCard(code));
                Check(!g.Villain.Attachments.Any(a => a.Def.Code == code),
                    "E6 " + code + " 대상 없으면 빌런에 붙지 않음");
                Check(g.Active.FacedownEncounters.Count > facedown, "E6 " + code + " 쇄도");
            }

            // E7 매복 — 이전 격파 기록이 다음 저지 이벤트로 새지 않음
            {
                Game g = S46Game(ui, "jubilee");
                g.W84HeroThwartClearedPending = true; // 오염된 기록
                Card waylay = g.NewCard("47014"); waylay.Zone = Zone.Hand; g.Hand.Add(waylay);
                Card flash = g.NewCard("47008a"); flash.Zone = Zone.Hand; g.Hand.Add(flash);
                for (int i = 0; i < 4; i++) { Card r = g.NewCard("47010a"); r.Zone = Zone.Hand; g.Hand.Add(r); }
                g.Threat = 20;
                ui.Chooser = p => 0; // 매복 사용까지 수락
                int hp = g.Villain.MaxHp - g.Villain.Damage;
                g.PlayCard(flash);
                Check(hp - (g.Villain.MaxHp - g.Villain.Damage) == 4,
                    "E7 매복 4점(오염 기록으로 7점 아님)",
                    "dealt=" + (hp - (g.Villain.MaxHp - g.Villain.Damage)));
            }

            // E8 제압 사격 — 비공격 격파에는 치료 없음
            {
                Game g = S46Game(ui, "iceman");
                g.Identity.Damage = 4;
                Card minion = S46Minion(g, "46025"); minion.MaxHp = 2; minion.Damage = 0;
                Card sup = g.NewCard("46014"); sup.Zone = Zone.Play; sup.Host = minion; sup.Owner = g.Active;
                minion.Attachments.Add(sup);
                ui.Chooser = p => 0;
                g.DealDamage(minion, 3, false, "테스트 효과");
                Check(g.Identity.Damage == 4, "E8 제압 사격 비공격 격파 치료 없음",
                    "dmg=" + g.Identity.Damage);
            }

            // E9 눈부신 섬광 — 서로 다른 적
            {
                Game g = S46Game(ui, "jubilee");
                Card m1 = S46Minion(g, "46025");
                Card m2 = S46Minion(g, "46029");
                var pay = new PaymentResult();
                pay.Used.Add(new ResourceOption { Type = "energy", Value = 1 });
                pay.Used.Add(new ResourceOption { Type = "mental", Value = 1 });
                pay.Used.Add(new ResourceOption { Type = "physical", Value = 1 });
                ui.Chooser = p => 0; // 항상 첫 후보
                g.W84BlindingFlash(pay);
                Check(g.Villain.Stunned && m1.Stunned && m2.Stunned,
                    "E9 눈부신 섬광 3종류 → 서로 다른 적 3명 기절");
            }

            // E10 사우론 뒷면 조우
            {
                Game g = S46Game(ui, "iceman");
                Card sauron = g.NewCard("46029"); sauron.Zone = Zone.EncounterDeck;
                g.EncounterDeck.Add(sauron);
                g.W81SauronLivesDefeat(g.Active);
                Check(sauron.FaceDown && g.Active.FacedownEncounters.Contains(sauron),
                    "E10 사우론 FaceDown=true로 뒷면 조우");
            }

            // E11 몰 타운 — AlterEgoSpecial(모바일) 경로
            {
                Game g = S46Game(ui, "jubilee");
                g.Form = Form.AlterEgo;
                g.RecalcIdentity();
                Card shop = g.NewCard("47003"); shop.Zone = Zone.Deck; g.Deck.Add(shop);
                ui.Chooser = p => 0;
                g.AlterEgoSpecial();
                Check(g.SideSchemes.Any(c => c.Def.Code == "47003"),
                    "E11 몰 타운 모바일 경로로 쇼핑 삼매경 플레이");
            }

            // E12 아케이드 — 덱이 비면 멈추고 재섞기(확정 판정), 상한 없음
            {
                Game g = S46Game(ui, "jubilee");
                g.EncounterDeck.Clear();
                Card trap = g.NewCard("47031"); trap.Zone = Zone.EncounterDiscard;
                g.EncounterDiscard.Add(trap);
                Card other = g.NewCard("47028"); other.Zone = Zone.EncounterDeck;
                g.EncounterDeck.Add(other);
                ui.Chooser = p => 0;
                g.W84ArcadeRevealed();
                Check(!g.SideSchemes.Any(c => c.Def.Code == "47031"),
                    "E12 아케이드 덱 소진 시 멈춤(재섞은 덱에서 이어 찾지 않음)");
                Check(g.EncounterDeck.Count > 0, "E12 아케이드 재섞기 수행");
            }

            // P2 뮤턴트 소동 — 손에서 플레이한 뒤 반응(섀도우캣)
            {
                Game g = S46Game(ui, "jubilee");
                Card xf = S46Play(g, "47002"); // 울버린 [[엑스맨]] — 엑스포스 대용 확인용 아래 교체
                xf.Def = CardDatabase.Get("47002");
                Card shadow = S46Play(g, "46019"); // 섀도우캣 [[엑스맨]]
                // 울버린에 엑스포스 특성 부여해 두 자리 성립
                if (!xf.GrantedTraits.Contains("X-Force")) xf.GrantedTraits.Add("X-Force");
                Card scheme = g.NewCard("47025"); scheme.Zone = Zone.Play; scheme.Threat = 2;
                g.SideSchemes.Add(scheme);
                ui.Chooser = p => 0;
                g.W84MutantMayhem();
                Check(g.Play.Contains(shadow), "P2 뮤턴트 소동 섀도우캣 재플레이");
                Check(ui.Prompts.Any(p => p.Title.Contains("섀도우캣")),
                    "P2 뮤턴트 소동 손에서 플레이한 뒤 반응 제시");
            }

            // P3 동상 — 하수인 효과 버림 시 따로 빼기
            {
                Game g = S46Game(ui, "iceman");
                Card minion = S46Minion(g, "46025");
                Card frost = g.NewCard("46002"); frost.Zone = Zone.Play; frost.Host = minion;
                minion.Attachments.Add(frost);
                int aside = g.SetAside.Count(c => c.Def.Code == "46002");
                g.DiscardFromPlay(minion, "테스트");
                Check(g.SetAside.Count(c => c.Def.Code == "46002") == aside + 1,
                    "P3 동상 하수인 버림 시 따로 빼기 복귀");
            }

            // P4 승리 0 플래그
            Check(CardDatabase.Get("46018").HasVictory && CardDatabase.Get("47016").HasVictory,
                "P4 압박 유지·제너레이션 X HasVictory");

            // A1 전투 슈트 동적 체력
            {
                Game g = S46Game(ui, "jubilee");
                Card minion = S46Minion(g, "46025");
                int baseHp = minion.MaxHp;
                ui.Chooser = p => 0;
                g.ResolveEncounter(g.NewCard("47026"));
                Check(minion.MaxHp == baseHp + 3, "A1 전투 슈트 체력 +3", "hp=" + minion.MaxHp);
                Card suit = minion.Attachments.FirstOrDefault(a => a.Def.Code == "47026");
                if (suit != null) g.DiscardFromPlay(suit, "테스트");
                Check(minion.MaxHp == baseHp, "A1 전투 슈트 이탈 시 체력 환원", "hp=" + minion.MaxHp);
            }

            // P1 자원 종류 — 만능은 한 종류
            {
                var pay = new PaymentResult();
                pay.Used.Add(new ResourceOption { Type = "wild", Value = 1 });
                pay.Used.Add(new ResourceOption { Type = "wild", Value = 1 });
                Check(Game.W84DistinctTypes(pay) == 1, "P1 만능 2장 = 1종류 현행 유지");
            }
        }
    }
}
