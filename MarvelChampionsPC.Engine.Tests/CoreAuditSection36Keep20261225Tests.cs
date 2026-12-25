using System;
using System.Collections.Generic;
using System.Linq;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.EngineTests
{
    public static partial class Program
    {
        private static Card S36Side(Game g, string code, int threat)
        {
            Card c = g.NewCard(code);
            c.Zone = Zone.Play;
            c.Threat = threat;
            g.SideSchemes.Add(c);
            return c;
        }

        private static void CoreAuditSection36Keep20261225(StubUi ui)
        {
            Section("전수조사 구간36 확정·판단·근사 킵 (2026-12-25)");
            ui.MultiChooser = null; ui.PayOverride = null; ui.Chooser = p => p.Cancelable ? -1 : 0;

            // 데이터: 실물 아이콘·수치
            Check(CardDatabase.Get("39006").Atk == 1 && CardDatabase.Get("39006").Sch == 1
               && CardDatabase.Get("39027").Atk == 1 && CardDatabase.Get("39027").Sch == 1,
                "데이터 39006·39027 atk/sch 1/1");
            Check(CardDatabase.Get("39008").Accel == 2 && CardDatabase.Get("39036").Accel == 1
               && CardDatabase.Get("39031").Crisis,
                "데이터 39008 가속2 · 39036 가속1 · 39031 위기");
            Check(CardDatabase.Get("39016").TextEn.Contains("Forced Response"),
                "데이터 39016 Forced Response");

            // E1 궁지에 몰리다! 취소 불가 — 내 뒤로! 제시 없음
            {
                Game g = NewSetup(ui, "spiral", Difficulty.Normal, "crime", "spider-man", 36);
                g.Form = Form.Hero;
                Card gb = g.NewCard("26020"); gb.Zone = Zone.Hand; g.Hand.Add(gb);
                Card res = g.NewCard("01014"); res.Zone = Zone.Hand; g.Hand.Add(res);
                g.EncounterDeck.Clear();
                Card cornered = g.NewCard("39017"); cornered.Zone = Zone.EncounterDeck;
                g.EncounterDeck.Add(cornered);
                for (int i = 0; i < 4; i++) { Card f = g.NewCard("39032"); f.Zone = Zone.EncounterDeck; g.EncounterDeck.Add(f); }
                ui.Prompts.Clear();
                ui.Chooser = p => p.Cancelable ? -1 : 0;
                g.RevealEncounterCard("테스트");
                Check(!ui.Prompts.Any(p => p.Options.Any(o => o.Label != null && o.Label.Contains("내 뒤로"))),
                    "E1 39017 — 취소 카드 제시 없음");
                Check(g.W66SpiralCornered, "E1 39017 — 궁지 면으로 뒤집힘");
            }

            // E2 모조는 기본이지 — 39037이 도는 동안 다른 음모 위협 이동 불가, 39037 자신은 허용
            {
                Game g = NewSetup(ui, "mojo", Difficulty.Normal, "crime", "spider-man", 36);
                g.SideSchemes.Clear();
                Card csi = S36Side(g, "39037", 5);
                Card crowd = S36Side(g, "39008", 3);
                int main0 = g.Threat;
                ui.Chooser = p => 0;
                g.W66Elementary(g.NewCard("39040"));
                Check(crowd.Threat == 3 && g.SideSchemes.Contains(crowd),
                    "E2 39040 — 39037 중 다른 음모(39008) 위협 이동·격파 없음");
                Check(g.Threat == main0 + 5 && !g.SideSchemes.Contains(csi),
                    "E2 39040 — 39037 자신은 옮겨 격파 가능", g.Threat + "/" + (main0 + 5));
            }

            // E3 선동 — 스파이럴 뒤집힘
            {
                Game g = NewSetup(ui, "spiral", Difficulty.Normal, "crime", "spider-man", 36);
                Card env = g.NewCard("39035"); env.Zone = Zone.Play; g.Play.Add(env);
                int main0 = g.Threat;
                g.W66SpiralFlip(true);
                Check(g.Threat == main0 + 1, "E3 39035 — 스파이럴 뒤집힘 선동 1", g.Threat + "/" + (main0 + 1));
            }
            // E3 선동 — 빌런 단계 공개 (한 번만)
            {
                Game g = NewSetup(ui, "mojo", Difficulty.Normal, "crime", "spider-man", 36);
                Card env = g.NewCard("39035"); env.Zone = Zone.Play; g.Play.Add(env);
                Card v2 = g.NewCard("39023"); v2.Zone = Zone.Play; v2.MaxHp = v2.Def.Hp * g.PlayerCount;
                g.Villain = v2;
                int main0 = g.Threat;
                g.OnVillainRevealed(null);
                g.OnVillainRevealed(null);
                Check(g.Threat == main0 + 1, "E3 39035 — 모조 (II) 공개 선동 1, 중복 없음",
                    g.Threat + "/" + (main0 + 1));
            }

            // E4 파파라치 — 소유자만 발동
            {
                Game g = NewDuo(ui, "mojo", Difficulty.Normal, "crime", "spider-man", "bwid");
                var p1 = g.Players[0]; var p2 = g.Players[1];
                Card pap = PutPlayFor(g, p1, "39030");
                pap.Threat = 10;
                ui.Chooser = p => 0;
                using (g.As(p2)) g.W66ObligationAction(pap);
                Check(pap.Threat == 10, "E4 39030 — 다른 플레이어는 발동 불가");
                using (g.As(p1)) g.W66ObligationAction(pap);
                Check(pap.Threat < 10, "E4 39030 — 소유자는 발동 가능", pap.Threat.ToString());
            }

            // P1 잠입 모조 부분 대체
            {
                Game g = NewSetup(ui, "mojo", Difficulty.Normal, "crime", "spider-man", 36);
                g.SideSchemes.Clear();
                Card mole = S36Side(g, "39031", 1);
                int hp0 = g.Villain.Damage;
                g.DealDamage(g.Villain, 3, false, "테스트");
                Check(g.Villain.Damage == hp0 + 2 && !g.SideSchemes.Contains(mole),
                    "P1 39031 — 위협 1 제거 + 남은 피해 2", g.Villain.Damage.ToString());
            }

            // P3 커튼 콜 동률 강제 선택
            {
                Game g = NewSetup(ui, "mojo", Difficulty.Normal, "crime", "spider-man", 36);
                g.Identity.Threat = 2;
                Card ally = g.NewCard("01075"); ally.Zone = Zone.Play; ally.MaxHp = ally.Def.Hp;
                ally.Threat = 2; g.Play.Add(ally);
                bool sawMandatory = false;
                ui.Chooser = p =>
                {
                    if (p.Title != null && p.Title.Contains("커튼 콜")) { sawMandatory = !p.Cancelable; return 0; }
                    return p.Cancelable ? -1 : 0;
                };
                int main0 = g.Threat;
                g.W66CurtainCall(g.NewCard("39032"));
                Check(sawMandatory && g.Threat == main0 + 2,
                    "P3 39032 — 동률 선택 취소 불가, 위협 이동", g.Threat + "/" + (main0 + 2));
            }

            // P4 감독의 지시 — 같은 종류로 고르면 다시 고르기, 다중 자원 카드 한 장만으로는 비활성
            {
                Game g = NewSetup(ui, "mojo", Difficulty.Normal, "crime", "spider-man", 36);
                g.Hand.Clear();
                Card e = g.NewCard("01014"); e.Zone = Zone.Hand; g.Hand.Add(e);   // 에너지 x3
                Card m = g.NewCard("01089"); m.Zone = Zone.Hand; g.Hand.Add(m);   // 정신 x2
                int payCalls = 0;
                ui.Chooser = p => 0;
                ui.PayOverride = req =>
                {
                    payCalls++;
                    var res = new PaymentResult();
                    if (payCalls == 1)
                        res.Used.Add(req.Options.First(o => o.Type == "energy"));
                    else
                    {
                        res.Used.Add(req.Options.First(o => o.Type == "energy"));
                        res.Used.Add(req.Options.First(o => o.Type == "mental"));
                    }
                    return res;
                };
                int main0 = g.Threat;
                g.W66DirectorsDirections(g.NewCard("39033"));
                ui.PayOverride = null;
                Check(payCalls == 2 && g.Threat == main0,
                    "P4 39033 — 같은 종류 선택 시 재요청, 암약 없음", payCalls + "/" + g.Threat);
            }

            // A3 모조는 기본이지 선택지2 — 덱 소진 뒤 재섞기+가속
            {
                Game g = NewSetup(ui, "mojo", Difficulty.Normal, "crime", "spider-man", 36);
                g.EncounterDeck.Clear();
                g.EncounterDiscard.Clear();
                Card t = g.NewCard("39032"); t.Zone = Zone.EncounterDeck; g.EncounterDeck.Add(t);
                Card d = g.NewCard("39034"); d.Zone = Zone.EncounterDiscard; g.EncounterDiscard.Add(d);
                int accel0 = g.MainAccel;
                ui.Chooser = p => p.Title == "모조는 기본이지" ? 1 : (p.Cancelable ? -1 : 0);
                g.W66Elementary(g.NewCard("39040"));
                Check(g.EncounterDeck.Count > 0 && g.MainAccel == accel0 + 1,
                    "A3 39040 — 덱 소진 뒤 재섞기+가속 토큰", g.EncounterDeck.Count + "/" + g.MainAccel);
            }

            // A4 방지 불가 피해에도 포위망 면역
            {
                Game g = NewSetup(ui, "mojo", Difficulty.Normal, "crime", "spider-man", 36);
                g.SideSchemes.Clear();
                S36Side(g, "39039", 5);
                int hp0 = g.Villain.Damage;
                g.W115UnpreventableGuard = true;
                try { g.DealDamage(g.Villain, 3, false, "테스트"); }
                finally { g.W115UnpreventableGuard = false; }
                Check(g.Villain.Damage == hp0, "A4 39039 — 방지 불가 피해에도 포위망 면역");
            }

            // A5 메인 음모 본문 무효 — 모조 1B 위협 이동 없음
            {
                Game g = NewSetup(ui, "mojo", Difficulty.Normal, "crime", "spider-man", 36);
                g.Identity.Threat = 3;
                int main0 = g.Threat;
                g.VivianBlankedCards.Add(g.MainScheme);
                g.W66MoveCharacterThreat(g.Identity);
                Check(g.Threat == main0 && g.Identity.Threat == 3,
                    "A5 39025b — 메인 음모 본문 무효면 위협 이동 없음");
                g.VivianBlankedCards.Remove(g.MainScheme);
                g.W66MoveCharacterThreat(g.Identity);
                Check(g.Threat == main0 + 3 && g.Identity.Threat == 0,
                    "A5 39025b — 정상 경로에서는 위협 이동");
            }

            // A1 2인 아이덴티티 격파 — 위협 메인 음모로 이동
            {
                Game g = NewDuo(ui, "mojo", Difficulty.Normal, "crime", "spider-man", "bwid");
                var p1 = g.Players[0];
                p1.Identity.Threat = 4;
                int main0 = g.Threat;
                ui.Chooser = p => p.Cancelable ? -1 : 0;
                g.DefeatPlayer(p1, "테스트");
                Check(g.Threat == main0 + 4 && p1.Identity.Threat == 0,
                    "A1 39025b — 탈락 아이덴티티 위협 이동", g.Threat + "/" + (main0 + 4));
            }

            // A6 관중 열기 고조 추가 위협 PlaceThreat 경로 (위협 수치)
            {
                Game g = NewSetup(ui, "magog", Difficulty.Normal, "crime", "spider-man", 36);
                g.W66AddRatings(g.W66Champion, 5, "테스트");
                Card crowd = S36Side(g, "39008", 4);
                g.W66PumpUpCrowdEnter(crowd);
                Check(crowd.Threat == 4 + g.PlayerCount, "A6 39008 — 환호 면 추가 위협", crowd.Threat.ToString());
                Check(g.AccelIconsInPlay() >= 2, "데이터 39008 — 가속 아이콘 2 집계", g.AccelIconsInPlay().ToString());
            }
        }
    }
}
